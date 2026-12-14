using XTerminal.Core.Language;

namespace XTerminal.Core.Tests.Language;

// Fakes behind the synchronous, tri-state existence caches of §4.2 ("All lookups are
// synchronous reads of caches"; unknown existence counts as a possible collision). They
// implement the Core seams sketched at the top of LanguageGoldenTests.cs.

/// <summary>Windows path rules applied lexically, so the suite runs on Linux: never <see cref="System.IO.Path"/>.</summary>
internal static class WindowsPath
{
    private static readonly char[] Separators = ['\\', '/'];

    /// <summary>True for <c>C:\x</c>, <c>C:/x</c> and UNC paths.</summary>
    public static bool IsAbsolute(string path) =>
        path.StartsWith(@"\\", StringComparison.Ordinal)
        || (path.Length >= 3 && char.IsAsciiLetter(path[0]) && path[1] == ':' && Separators.Contains(path[2]));

    /// <summary>Resolves a path against a folder and normalises it: <c>\</c> separators, no <c>.</c> or <c>..</c>, no trailing separator.</summary>
    public static string Resolve(string folder, string path)
    {
        string full = IsAbsolute(path) ? path : folder.TrimEnd(Separators) + @"\" + path;
        bool unc = full.StartsWith(@"\\", StringComparison.Ordinal);
        var parts = new List<string>();
        foreach (string part in full.Split(Separators, StringSplitOptions.RemoveEmptyEntries))
        {
            if (part == ".")
            {
                continue;
            }

            if (part == "..")
            {
                int root = unc ? 2 : 1;   // never above the drive or \\server\share
                if (parts.Count > root)
                {
                    parts.RemoveAt(parts.Count - 1);
                }

                continue;
            }

            parts.Add(part);
        }

        return (unc ? @"\\" : string.Empty) + string.Join('\\', parts);
    }

    /// <summary>The parent folder, or null at a root.</summary>
    public static string? Parent(string normalized)
    {
        bool unc = normalized.StartsWith(@"\\", StringComparison.Ordinal);
        int segments = (unc ? normalized[2..] : normalized).Split('\\').Length;
        return segments <= (unc ? 2 : 1) ? null : normalized[..normalized.LastIndexOf('\\')];
    }

    /// <summary>True when <paramref name="path"/> equals <paramref name="prefix"/> or lies under it.</summary>
    public static bool IsUnder(string path, string prefix) =>
        path.Equals(prefix, StringComparison.OrdinalIgnoreCase)
        || path.StartsWith(prefix + @"\", StringComparison.OrdinalIgnoreCase);

    /// <summary>The last segment of a normalised path.</summary>
    public static string Name(string normalized) => normalized[(normalized.LastIndexOf('\\') + 1)..];
}

/// <summary>A fake file system: the fixture's entries, Here and Home with their ancestors, and unknown prefixes.</summary>
internal sealed class FakeFileSystem : IPathCache
{
    private static readonly string[] ProjectExtensions = [".csproj", ".fsproj", ".vbproj", ".sln", ".slnx"];

    private readonly string _here;
    private readonly HashSet<string> _folders = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _files = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<string> _unknown = [];

    public FakeFileSystem(GoldenFixture fixture)
    {
        ArgumentNullException.ThrowIfNull(fixture);
        _here = WindowsPath.Resolve(fixture.Here, ".");
        AddFolder(_here);
        AddFolder(WindowsPath.Resolve(fixture.Home, "."));
        foreach (string entry in fixture.Entries)
        {
            string full = WindowsPath.Resolve(_here, entry);
            if (entry.EndsWith('\\') || entry.EndsWith('/'))
            {
                AddFolder(full);
            }
            else
            {
                _files.Add(full);
                if (WindowsPath.Parent(full) is { } parent)
                {
                    AddFolder(parent);
                }
            }
        }

        foreach (string prefix in fixture.Unknown)
        {
            _unknown.Add(WindowsPath.Resolve(_here, prefix));
        }
    }

    public PathKind Probe(string path)
    {
        string full = WindowsPath.Resolve(_here, path);
        if (_unknown.Any(prefix => WindowsPath.IsUnder(full, prefix)))
        {
            return PathKind.Unknown;
        }

        return _folders.Contains(full) ? PathKind.Folder : _files.Contains(full) ? PathKind.File : PathKind.None;
    }

    public bool HoldsProject(string folder)
    {
        string full = WindowsPath.Resolve(_here, folder);
        return _files.Any(file =>
            string.Equals(WindowsPath.Parent(file), full, StringComparison.OrdinalIgnoreCase)
            && ProjectExtensions.Any(extension => file.EndsWith(extension, StringComparison.OrdinalIgnoreCase)));
    }

    public IReadOnlyList<string> ListFolders(string folder)
    {
        string full = WindowsPath.Resolve(_here, folder);
        return [.. _folders
            .Where(f => string.Equals(WindowsPath.Parent(f), full, StringComparison.OrdinalIgnoreCase))
            .Select(WindowsPath.Name)
            .Order(StringComparer.OrdinalIgnoreCase)];
    }

    private void AddFolder(string folder)
    {
        for (string? current = folder; current is not null && _folders.Add(current); current = WindowsPath.Parent(current))
        {
        }
    }
}

/// <summary>A fake git ref cache.</summary>
internal sealed class FakeGitState(GoldenFixture fixture) : IGitCache
{
    private readonly HashSet<string> _branches = new(fixture.Branches, StringComparer.Ordinal);

    public bool InRepository { get; } = fixture.Repository;

    public Existence BranchExists(string name) =>
        InRepository && _branches.Contains(name) ? Existence.Yes : Existence.No;
}

/// <summary>Programs on PATH; <c>app</c> stands for <c>app.exe</c>, <c>app.cmd</c> and so on.</summary>
internal sealed class FakePrograms(GoldenFixture fixture) : IProgramCache
{
    private static readonly string[] Extensions = [".exe", ".cmd", ".bat", ".ps1", ".com"];

    private readonly HashSet<string> _programs = new(fixture.Programs, StringComparer.OrdinalIgnoreCase);

    public Existence IsOnPath(string program)
    {
        string name = Extensions.FirstOrDefault(e => program.EndsWith(e, StringComparison.OrdinalIgnoreCase)) is { } extension
            ? program[..^extension.Length]
            : program;
        return _programs.Contains(name) ? Existence.Yes : Existence.No;
    }
}

/// <summary>The package references of Here's project.</summary>
internal sealed class FakePackages(GoldenFixture fixture) : IPackageCache
{
    private readonly HashSet<string> _packages = new(fixture.Packages, StringComparer.OrdinalIgnoreCase);

    public Existence IsReferenced(string packageId) => _packages.Contains(packageId) ? Existence.Yes : Existence.No;
}

/// <summary>The Console's blocks. <c>Last</c> is the newest completed block that produced items (§4.1).</summary>
internal sealed class FakeBlocks(GoldenFixture fixture) : IBlockCache
{
    private readonly BlockInfo[] _blocks = [.. fixture.Blocks.Select(b => new BlockInfo(
        b.Id,
        Enum.Parse<BlockState>(b.State, ignoreCase: true),
        b.Items,
        b.ItemType))];

    public BlockInfo? Last => _blocks
        .Where(b => b.State == BlockState.Completed && b.ItemCount > 0)
        .MaxBy(b => b.Id);

    public BlockInfo? Find(int id) => _blocks.FirstOrDefault(b => b.Id == id);
}
