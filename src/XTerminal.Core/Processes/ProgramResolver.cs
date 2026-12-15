using System.Buffers.Binary;
using XTerminal.Core.Language;
using XTerminal.Extensibility;

namespace XTerminal.Core.Processes;

/// <summary>The environment a launch gets (§7.3): the session's, then the spec's variables on top (a null value removes a
/// name), then <c>NO_COLOR=1</c>. Nothing else until the program profiles (S5): <c>TERM</c> and <c>FORCE_COLOR</c> are
/// never set.</summary>
public static class ProcessEnvironment
{
    /// <summary>The variables every launch gets on top.</summary>
    public static IReadOnlyList<KeyValuePair<string, string>> Added { get; } = [new("NO_COLOR", "1")];

    /// <summary>The complete environment block.</summary>
    /// <param name="session">The session's environment.</param>
    /// <param name="spec">The spec's variables, or null.</param>
    public static IReadOnlyDictionary<string, string> Build(IReadOnlyDictionary<string, string> session, IReadOnlyDictionary<string, string?>? spec)
    {
        ArgumentNullException.ThrowIfNull(session);
        var environment = new Dictionary<string, string>(session, StringComparer.OrdinalIgnoreCase);
        foreach ((string name, string? value) in spec ?? new Dictionary<string, string?>())
        {
            if (value is null)
            {
                environment.Remove(name);
            }
            else
            {
                environment[name] = value;
            }
        }

        foreach ((string name, string value) in Added)
        {
            environment[name] = value;
        }

        return environment;
    }

    /// <summary>The folders of PATH that are full paths, in order. Empty entries and relative ones are skipped: a bare
    /// word never runs something from Here.</summary>
    /// <param name="environment">The environment.</param>
    public static IReadOnlyList<string> PathFolders(IReadOnlyDictionary<string, string> environment) =>
        [.. (Variable(environment, "PATH") ?? string.Empty).Split(';')
            .Select(folder => folder.Trim().Trim('"').Trim())
            .Where(folder => folder.Length > 0 && WindowsPath.IsAbsolute(folder))
            .Select(folder => WindowsPath.Full(folder, "."))
            .Distinct(StringComparer.OrdinalIgnoreCase)];

    /// <summary>The extensions of PATHEXT, in order, with their dots (<c>.EXE</c>).</summary>
    /// <param name="environment">The environment.</param>
    public static IReadOnlyList<string> PathExtensions(IReadOnlyDictionary<string, string> environment)
    {
        string[] extensions = [.. (Variable(environment, "PATHEXT") ?? string.Empty).Split(';')
            .Select(e => e.Trim())
            .Where(e => e.Length > 1 && e[0] == '.')];
        return extensions.Length > 0 ? extensions : [".COM", ".EXE", ".BAT", ".CMD"];
    }

    /// <summary>A variable, its name compared case-insensitively.</summary>
    /// <param name="environment">The environment.</param>
    /// <param name="name">The name.</param>
    public static string? Variable(IReadOnlyDictionary<string, string> environment, string name)
    {
        ArgumentNullException.ThrowIfNull(environment);
        return environment.TryGetValue(name, out string? value) ? value
            : environment.FirstOrDefault(pair => string.Equals(pair.Key, name, StringComparison.OrdinalIgnoreCase)).Value;
    }
}

/// <summary>What a run starts, once resolved.</summary>
/// <param name="ProgramPath">The program the user named, a full path (<c>C:\Tools\npm.cmd</c>).</param>
/// <param name="FileName">The file started: the program, or its host (<c>cmd.exe</c>, <c>pwsh.exe</c>).</param>
/// <param name="ArgumentList">The host's arguments, when <paramref name="RawArguments"/> is null.</param>
/// <param name="RawArguments">The batch command line, or null.</param>
/// <param name="Display">The command line as the user reads it: <c>npm.cmd install is-number@^7</c>.</param>
internal sealed record ResolvedProgram(string ProgramPath, string FileName, IReadOnlyList<string> ArgumentList, string? RawArguments, string Display);

/// <summary>Finds programs on the disk (§7.3 Resolving): never from the cache, so a stale cache never runs the wrong
/// file.</summary>
/// <param name="files">The file queries; the host's, not a command's guarded ones.</param>
internal sealed class ProgramResolver(IFileQueries files)
{
    private const int _headerSize = 4096;

    /// <summary>True when the value is a path rather than a word: it holds <c>\</c>, <c>/</c> or a drive.</summary>
    public static bool IsPath(string program) => program.AsSpan().IndexOfAny('\\', '/', ':') >= 0;

    /// <summary>Every file the program would start, in search order.</summary>
    public async ValueTask<IReadOnlyList<string>> FindAsync(string program, string workingFolder, IReadOnlyDictionary<string, string> environment,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(program);
        IReadOnlyList<string> extensions = ProcessEnvironment.PathExtensions(environment);
        var found = new List<string>();
        if (IsPath(program))
        {
            string full = WindowsPath.Full(workingFolder, program);
            foreach (string candidate in HasExtension(full) ? [full] : extensions.Select(e => full + e.ToLowerInvariant()))
            {
                if (await IsFileAsync(candidate, cancellationToken).ConfigureAwait(false) is { } path)
                {
                    found.Add(path);
                }
            }

            return found;
        }

        string[] names = Names(program, extensions);
        foreach (string folder in ProcessEnvironment.PathFolders(environment))
        {
            foreach (string name in names)
            {
                if (await IsFileAsync(WindowsPath.Full(folder, name), cancellationToken).ConfigureAwait(false) is { } path
                    && !found.Contains(path, StringComparer.OrdinalIgnoreCase))
                {
                    found.Add(path);
                }
            }
        }

        return found;
    }

    /// <summary>The names a bare word is looked up as: as written when it ends in a PATHEXT extension, else with each
    /// extension in order.</summary>
    public static string[] Names(string word, IReadOnlyList<string> extensions) =>
        extensions.Any(e => word.EndsWith(e, StringComparison.OrdinalIgnoreCase)) ? [word] : [.. extensions.Select(e => word + e.ToLowerInvariant())];

    /// <summary>Resolves a program and its arguments to what is started.</summary>
    /// <exception cref="CommandException">It isn't found, isn't a program, opens its own window, or is a batch file in a
    /// network folder.</exception>
    public async ValueTask<ResolvedProgram> ResolveAsync(string program, IReadOnlyList<string> arguments, string workingFolder,
        IReadOnlyDictionary<string, string> environment, CancellationToken cancellationToken)
    {
        IReadOnlyList<string> matches = await FindAsync(program, workingFolder, environment, cancellationToken).ConfigureAwait(false);
        if (matches.Count == 0)
        {
            throw await NotFoundAsync(program, workingFolder, environment, cancellationToken).ConfigureAwait(false);
        }

        string path = matches[0];
        string name = WindowsPath.Name(path);
        string extension = Extension(path);
        string display = WindowsCommandLine.Join([name, .. arguments]);
        switch (extension)
        {
            case ".exe" or ".com":
                if (await IsWindowedAsync(path, cancellationToken).ConfigureAwait(false))
                {
                    string? file = await FirstFileArgumentAsync(arguments, workingFolder, cancellationToken).ConfigureAwait(false);
                    throw new CommandException($"{Stem(name)} opens its own window; running windowed programs arrives in a later build.",
                        "core.windowed-program", file is null ? null : $"To open {file} in its default app: `Open {file}`");
                }

                return new ResolvedProgram(path, path, arguments, null, display);

            case ".cmd" or ".bat":
                if (workingFolder.StartsWith(@"\\", StringComparison.Ordinal) || workingFolder.StartsWith("//", StringComparison.Ordinal))
                {
                    throw new CommandException(@"cmd.exe can't run in a network folder (it would run in C:\Windows instead).", "core.unc-batch",
                        "Navigate to a folder on a drive first.");
                }

                string comspec = ProcessEnvironment.Variable(environment, "ComSpec") is { Length: > 0 } c && WindowsPath.IsAbsolute(c)
                    ? c
                    : WindowsPath.Full(ProcessEnvironment.Variable(environment, "SystemRoot") is { Length: > 0 } root && WindowsPath.IsAbsolute(root) ? root : @"C:\Windows",
                        @"System32\cmd.exe");
                return new ResolvedProgram(path, comspec, [], BatchCommandLine.Build(path, arguments), display);

            case ".ps1":
                IReadOnlyList<string> pwsh = await FindAsync("pwsh", workingFolder, environment, cancellationToken).ConfigureAwait(false);
                IReadOnlyList<string> powershell = pwsh.Count > 0 ? []
                    : await FindAsync("powershell", workingFolder, environment, cancellationToken).ConfigureAwait(false);
                string shell = pwsh.Count > 0 ? pwsh[0]
                    : powershell.Count > 0 ? powershell[0]
                    : WindowsPath.Full(ProcessEnvironment.Variable(environment, "SystemRoot") is { Length: > 0 } systemRoot && WindowsPath.IsAbsolute(systemRoot)
                        ? systemRoot : @"C:\Windows", @"System32\WindowsPowerShell\v1.0\powershell.exe");
                return new ResolvedProgram(path, shell, ["-NoProfile", "-File", path, .. arguments], null, display);

            default:
                string value = PathValue(path, workingFolder);
                throw new CommandException($"{name} isn't a program.", "core.not-a-program",
                    $"To open it in its default app: `Open {value}`");
        }
    }

    /// <summary>The "not found" error, with a hint when Here holds a match (a bare word never runs from Here).</summary>
    private async Task<CommandException> NotFoundAsync(string program, string workingFolder, IReadOnlyDictionary<string, string> environment,
        CancellationToken cancellationToken)
    {
        if (IsPath(program))
        {
            return new CommandException($"There is no program {program}.", "core.program-not-found");
        }

        foreach (string name in Names(program, ProcessEnvironment.PathExtensions(environment)))
        {
            if (await IsFileAsync(WindowsPath.Full(workingFolder, name), cancellationToken).ConfigureAwait(false) is { } local)
            {
                string value = PathValue(local, workingFolder);
                return new CommandException($"{program} isn't on PATH.", "core.program-not-found", $"To run the one in this folder: `Run {value}`",
                    [$"Run {value}"]);
            }
        }

        return new CommandException($"{program} isn't on PATH.", "core.program-not-found");
    }

    private async Task<string?> IsFileAsync(string path, CancellationToken cancellationToken)
    {
        try
        {
            return await files.GetAsync(path, cancellationToken).ConfigureAwait(false) is { IsFolder: false } entry ? entry.FullPath : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return null;
        }
    }

    /// <summary>True when the PE header says the Windows GUI subsystem. A header that is short or unreadable says no.</summary>
    private async Task<bool> IsWindowedAsync(string path, CancellationToken cancellationToken)
    {
        try
        {
            Stream stream = await files.OpenReadAsync(path, cancellationToken).ConfigureAwait(false);
            await using (stream.ConfigureAwait(false))
            {
                byte[] header = new byte[_headerSize];
                int length = 0;
                int read;
                while (length < header.Length && (read = await stream.ReadAsync(header.AsMemory(length), cancellationToken).ConfigureAwait(false)) > 0)
                {
                    length += read;
                }

                return IsGuiSubsystem(header.AsSpan(0, length));
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or CommandException or NotSupportedException)
        {
            return false;
        }
    }

    /// <summary>Reads the subsystem from a PE header: 2 is the Windows GUI.</summary>
    internal static bool IsGuiSubsystem(ReadOnlySpan<byte> header)
    {
        if (header.Length < 64 || header[0] != 'M' || header[1] != 'Z')
        {
            return false;
        }

        // The subsystem is 68 bytes into the optional header, which follows the 4-byte signature and the 20-byte file
        // header. The bound is checked on the offset alone, so a huge e_lfanew can't overflow it.
        const int subsystemOffset = 24 + 68;
        int pe = BinaryPrimitives.ReadInt32LittleEndian(header[0x3C..]);
        if (pe < 0 || pe > header.Length - (subsystemOffset + 2) || !header.Slice(pe, 4).SequenceEqual("PE\0\0"u8))
        {
            return false;
        }

        return BinaryPrimitives.ReadUInt16LittleEndian(header[(pe + subsystemOffset)..]) == 2;
    }

    private async Task<string?> FirstFileArgumentAsync(IReadOnlyList<string> arguments, string workingFolder, CancellationToken cancellationToken)
    {
        foreach (string argument in arguments.Where(a => a.Length > 0 && !a.StartsWith('-') && !a.StartsWith('/')))
        {
            if (await IsFileAsync(WindowsPath.Full(workingFolder, argument), cancellationToken).ConfigureAwait(false) is { } file)
            {
                return PathValue(file, workingFolder);
            }
        }

        return null;
    }

    private static readonly System.Buffers.SearchValues<char> NeedsQuotes = System.Buffers.SearchValues.Create(" \t\"#*?=;&|<>");

    /// <summary>A path as a value in a suggested line: <c>.\name</c> in the working folder, else the full path; quoted
    /// when needed.</summary>

    private static string PathValue(string path, string workingFolder)
    {
        string value = string.Equals(WindowsPath.Parent(path), workingFolder, StringComparison.OrdinalIgnoreCase) || string.Equals(WindowsPath.Parent(path)?.TrimEnd('\\'), workingFolder.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)
            ? @".\" + WindowsPath.Name(path)
            : path;
        return value.AsSpan().IndexOfAny(NeedsQuotes) >= 0 ? "\"" + value.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"" : value;
    }

    private static bool HasExtension(string path)
    {
        string name = WindowsPath.Name(path);
        return name.LastIndexOf('.') > 0;
    }

    private static string Extension(string path)
    {
        string name = WindowsPath.Name(path);
        int dot = name.LastIndexOf('.');
        return dot > 0 ? name[dot..].ToLowerInvariant() : string.Empty;
    }

    private static string Stem(string name)
    {
        int dot = name.LastIndexOf('.');
        return dot > 0 ? name[..dot] : name;
    }
}
