using System.Globalization;
using XTerminal.Core.Data;
using XTerminal.Core.Engine;
using XTerminal.Extensibility;

namespace XTerminal.Core.Processes;

/// <summary>The host's process services (build plan 7.3): the launcher, the settings, the clock, the program cache and
/// resolver, the profiles and this run's block cache folder.</summary>
internal sealed class ProcessHost
{
    private static readonly TimeSpan CrashedRunAge = TimeSpan.FromHours(24);

    public ProcessHost(IProcessLauncher launcher, ProcessSettings settings, TimeProvider time, IFileQueries files,
        IReadOnlyDictionary<string, string> environment, IProgramProfiles profiles, DataFolder? data)
    {
        Launcher = launcher;
        Settings = settings;
        Time = time;
        Resolver = new ProgramResolver(files);
        Programs = new ProgramCache(files, environment, time, settings.ProgramCacheRecheck);
        Profiles = profiles;
        DateTimeOffset started = time.GetUtcNow();
        RunFolder = data is null ? null
            : Path.Combine(data.BlockCache, string.Create(CultureInfo.InvariantCulture, $"{started:yyyyMMdd-HHmmss}-{Environment.ProcessId}"));
        CacheRoot = data?.BlockCache;
    }

    public IProcessLauncher Launcher { get; }

    public ProcessSettings Settings { get; }

    public TimeProvider Time { get; }

    public ProgramResolver Resolver { get; }

    public ProgramCache Programs { get; }

    public IProgramProfiles Profiles { get; }

    /// <summary>This run's folder under <see cref="DataFolder.BlockCache"/>, or null without a data folder.</summary>
    public string? RunFolder { get; }

    private string? CacheRoot { get; }

    /// <summary>A file in this run's cache folder, or null without a data folder.</summary>
    /// <param name="name">The file's name; characters a file name can't hold become <c>_</c>.</param>
    public string? CachePath(string name)
    {
        if (RunFolder is null)
        {
            return null;
        }

        char[] invalid = ['\\', '/', ':', '*', '?', '"', '<', '>', '|'];
        string safe = string.Concat(name.Select(c => invalid.Contains(c) || char.IsControl(c) ? '_' : c));
        return Path.Combine(RunFolder, safe);
    }

    /// <summary>Deletes this run's cache folder: blocks aren't saved yet (S13).</summary>
    public void DeleteRunFolder()
    {
        if (RunFolder is null || !Directory.Exists(RunFolder))
        {
            return;
        }

        try
        {
            Directory.Delete(RunFolder, recursive: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // A file still open; the journal holder clears it after a day.
        }
    }

    /// <summary>Deletes run folders left unchanged for a day by a run that crashed. Only the instance that holds the journal
    /// does this, so a second instance never loses its files.</summary>
    public void DeleteCrashedRuns()
    {
        if (CacheRoot is null || !Directory.Exists(CacheRoot))
        {
            return;
        }

        try
        {
            foreach (string folder in Directory.EnumerateDirectories(CacheRoot))
            {
                if (string.Equals(folder, RunFolder, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                DateTime newest = Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories).Select(File.GetLastWriteTimeUtc)
                    .Append(Directory.GetLastWriteTimeUtc(folder)).Max();
                if (Time.GetUtcNow().UtcDateTime - newest > CrashedRunAge)
                {
                    Directory.Delete(folder, recursive: true);
                }
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Tried again at the next start.
        }
    }
}

/// <summary><see cref="CommandContext.Processes"/> and the effects' runs for one pass of one block (build plan 7.3).</summary>
/// <param name="host">The host's process services.</param>
/// <param name="block">The calling block, or null.</param>
/// <param name="consoleName">The Console's name, for cache file names.</param>
/// <param name="environment">The session's environment, as the line was bound.</param>
/// <param name="mode">Run or Preview.</param>
/// <param name="safety">The calling command's safety: a command that changes things may not start a program in a preview.</param>
internal sealed class ProcessRunner(ProcessHost host, Block? block, string consoleName, IReadOnlyDictionary<string, string> environment, RunMode mode,
    Safety safety)
    : IProcessRunner
{
    public ValueTask<IReadOnlyList<string>> FindProgramAsync(string program, string workingFolder, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(program);
        ArgumentException.ThrowIfNullOrEmpty(workingFolder);
        return host.Resolver.FindAsync(program, workingFolder, environment, cancellationToken);
    }

    public IRunningProcess StartCaptured(ProcessSpec spec, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(spec);
        cancellationToken.ThrowIfCancellationRequested();
        CheckEncoding(spec);
        if (mode == RunMode.Preview && safety != Safety.ReadOnly)
        {
            // A preview changes nothing (§3.5): a changing command's program runs through IEffects.RunChangingAsync, which
            // previews it. Starting it here would run it before it is approved (AGENTS.md rule 4).
            throw new CommandException("A command that changes things runs its programs through Effects, so a preview can show them.",
                "core.preview-run");
        }

        ResolvedProgram resolved = host.Resolver.ResolveAsync(spec.Program, spec.Arguments, spec.WorkingFolder, environment, cancellationToken)
            .AsTask().GetAwaiter().GetResult();
        CapturedRun run = Launch(spec, resolved, observer: null, captureOutput: true);
        cancellationToken.Register(run.RequestStop);
        return run;
    }

    /// <summary><see cref="IEffects.RunChangingAsync"/>: the Invocation preview, or the attached run.</summary>
    public async ValueTask<ProcessExit> RunChangingAsync(ProcessSpec spec, IProcessObserver? observer, IResultWriter? writer, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(spec);
        cancellationToken.ThrowIfCancellationRequested();
        CheckEncoding(spec);
        ResolvedProgram resolved = await host.Resolver.ResolveAsync(spec.Program, spec.Arguments, spec.WorkingFolder, environment, cancellationToken)
            .ConfigureAwait(false);
        if (mode == RunMode.Preview)
        {
            writer?.Write(new PlannedChange(PlannedChangeKind.Run, resolved.ProgramPath, Invocation(resolved, spec)));
            return new ProcessExit(0, ProcessOutcome.Previewed, null, TimeSpan.Zero, []);
        }

        CapturedRun run = Launch(spec, resolved, observer, captureOutput: false);
        ProcessExit exit;
        using (cancellationToken.Register(run.RequestStop))
        {
            exit = await run.Exited.ConfigureAwait(false);
        }

        if (exit.Lingering.Count == 0)
        {
            // Nothing left in the job: the handles can go. With lingering processes Stop still needs them.
            await run.DisposeAsync().ConfigureAwait(false);
        }

        if (exit.Outcome is ProcessOutcome.Stopped or ProcessOutcome.ForceStopped)
        {
            // The block ends Cancelled whatever the exit code (§7.3).
            block?.CancelAfterStop();
        }

        return exit;
    }

    /// <summary>The Invocation preview's detail: the command line, the folder and the variables set. The plan's digest
    /// covers it, so a changed command line asks again (§3.5).</summary>
    internal static string Invocation(ResolvedProgram resolved, ProcessSpec spec)
    {
        IEnumerable<string> names = (spec.Environment?.Keys ?? []).Concat(ProcessEnvironment.Added.Select(a => a.Key))
            .Distinct(StringComparer.OrdinalIgnoreCase);
        return $"{resolved.Display} in {spec.WorkingFolder} · sets {string.Join(", ", names)}";
    }

    /// <summary>The pipeline splits output at the bytes CR and LF before it decodes (build plan 7.3), so an encoding must
    /// write them as those single bytes: UTF-16 and UTF-32 can't be read this way, and are refused before anything starts.</summary>
    private static void CheckEncoding(ProcessSpec spec)
    {
        if (spec.Encoding is { } encoding && !encoding.GetBytes("\r\n").AsSpan().SequenceEqual("\r\n"u8))
        {
            throw new CommandException($"A program's output can't be read as {encoding.WebName}: its line ends must be single bytes, as in UTF-8 and the code pages.",
                "core.unsupported-encoding");
        }
    }

    private CapturedRun Launch(ProcessSpec spec, ResolvedProgram resolved, IProcessObserver? observer, bool captureOutput)
    {
        var request = new LaunchRequest(resolved.FileName, resolved.ArgumentList, resolved.RawArguments, spec.WorkingFolder,
            ProcessEnvironment.Build(environment, spec.Environment));
        ILaunchedProcess process;
        try
        {
            process = host.Launcher.Launch(request);
        }
        catch (ProcessLaunchException e)
        {
            string name = WindowsPathName(resolved.ProgramPath);
            string message = e.Code switch
            {
                "core.program-not-found" => $"{name} wasn't found.",
                "core.access-denied" => $"Access to {name} is denied.",
                "core.not-a-program" => $"{name} isn't a program Windows can run.",
                "core.needs-elevation" => "This program asks to run as administrator; that arrives in a later build.",
                _ => $"{name} couldn't be started: {e.Message}",
            };
            throw new CommandException(message, e.Code);
        }

        int number = block?.Number ?? 0;
        var options = new CapturedRunOptions(host.Settings, host.Time, host.Profiles.Find(resolved.ProgramPath), spec.Encoding, spec.AllowInput,
            stream => host.CachePath(string.Create(CultureInfo.InvariantCulture,
                $"{consoleName}-{number}-{(stream == OutputStream.Stderr ? "stderr" : "stdout")}.bin")));
        // A captured run's output is the command's to read: the block only gets the run's state, so Stop works on it.
        IRunSink? sink = block is null ? null : new BlockRunSink(block, showOutput: !captureOutput);
        CapturedRun run = CapturedRun.Start(process, options, sink, observer, captureOutput);
        block?.AttachRun(run, resolved.Display);
        return run;
    }

    private static string WindowsPathName(string path) => path[(path.LastIndexOfAny(['\\', '/']) + 1)..];
}

/// <summary>A captured run's reports, into its block (build plan 7.3).</summary>
/// <param name="block">The block.</param>
/// <param name="showOutput">True when the block shows the run's text (<c>Run</c>); false when the command reads it
/// (<see cref="IProcessRunner.StartCaptured"/>).</param>
internal sealed class BlockRunSink(Block block, bool showOutput) : IRunSink
{
    public void Output(IReadOnlyList<OutputChunk> chunks)
    {
        if (showOutput)
        {
            block.AddOutput(chunks);
        }
    }

    public void Progress(int? percent)
    {
        if (showOutput)
        {
            block.SetOutputProgress(percent);
        }
    }

    public void Hint(BlockHint hint) => block.SetHint(hint);

    public void Stopping() => block.MarkStopping();

    public void InputChanged() => block.RaiseRunChanged();

    public void Ended(ProcessExit exit, IReadOnlyList<BinaryOutput> binary)
    {
        if (!showOutput)
        {
            binary = [];
        }

        block.EndRunText();
        var messages = new List<object>();
        foreach (BinaryOutput output in binary)
        {
            string stream = output.Stream == OutputStream.Stderr ? " on standard error" : string.Empty;
            string kept = output.CachePath is null ? string.Empty
                : output.Kept < output.Bytes ? $"; the first {LiveText.Megabytes(output.Kept)} can be saved"
                : string.Empty;
            messages.Add(new MessageItem(Severity.Info, $"Binary output{stream}, {LiveText.Megabytes(output.Bytes)}{kept}"));
        }

        if (exit.Lingering.Count > 0)
        {
            string count = exit.Lingering.Count == 1 ? "1 background process" : $"{exit.Lingering.Count.ToString(CultureInfo.InvariantCulture)} background processes";
            string names = string.Join(", ", exit.Lingering.Select(p => p.Name).Distinct(StringComparer.OrdinalIgnoreCase));
            messages.Add(new MessageItem(Severity.Info,
                $"{count} still running: {names}. `Stop #{block.Number.ToString(CultureInfo.InvariantCulture)}` ends {(exit.Lingering.Count == 1 ? "it" : "them")}."));
        }

        if (messages.Count > 0)
        {
            block.Append(messages);
        }

        block.RaiseRunChanged();
    }

    public void LingeringEnded() => block.RaiseRunChanged();
}
