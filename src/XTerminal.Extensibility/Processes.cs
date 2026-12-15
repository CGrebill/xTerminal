using System.Text;

namespace XTerminal.Extensibility;

/// <summary>A program to start (architecture §7.2). Paths are full Windows paths, as the effects take them. Preview API
/// (D-032, AQ-34).</summary>
/// <param name="Program">The program: a full path, or a word looked up on PATH and PATHEXT.</param>
/// <param name="Arguments">The arguments, one string each; never a joined command line.</param>
/// <param name="WorkingFolder">The folder it runs in, a full path.</param>
/// <param name="Environment">Variables set on top of the session's environment; a null value removes a name. Null for none.</param>
/// <param name="Encoding">The encoding of its output and input, or null: each line is read as UTF-8 when it is valid UTF-8,
/// else in the console's OEM code page (§7.3, D-083 item 2).</param>
/// <param name="AllowInput">True when the block shows an input line for it.</param>
/// <param name="Purpose">What the run is for, shown in the Invocation preview and the block's header; or null.</param>
public sealed record ProcessSpec(
    string Program,
    IReadOnlyList<string> Arguments,
    string WorkingFolder,
    IReadOnlyDictionary<string, string?>? Environment = null,
    Encoding? Encoding = null,
    bool AllowInput = false,
    string? Purpose = null);

/// <summary>Starts programs (architecture §7.2). Commands reach it as <see cref="CommandContext.Processes"/>; changing
/// runs go through <see cref="IEffects.RunChangingAsync"/>. Preview API (D-032, AQ-34).</summary>
public interface IProcessRunner
{
    /// <summary>Every file a program name would start, in search order: PATH × PATHEXT for a word, or the explicit path.
    /// The first one is what <c>Run</c> starts. Read-only, so it runs in Preview too.</summary>
    /// <param name="program">A program word (<c>git</c>) or a path (<c>.\build.cmd</c>).</param>
    /// <param name="workingFolder">The folder a relative path is read against, a full path.</param>
    /// <param name="cancellationToken">Cancels the search.</param>
    /// <returns>The full paths, in search order; empty when nothing matches.</returns>
    ValueTask<IReadOnlyList<string>> FindProgramAsync(string program, string workingFolder, CancellationToken cancellationToken);

    /// <summary>Starts a program with the text pipeline, attached to the calling block so Stop works on it. For ReadOnly
    /// work; changing work goes through <see cref="IEffects.RunChangingAsync"/>.</summary>
    /// <param name="spec">What to start.</param>
    /// <param name="cancellationToken">Cancelling it is one press of Stop, never an immediate kill.</param>
    /// <returns>The running program.</returns>
    /// <exception cref="CommandException">The program can't be found or started.</exception>
    IRunningProcess StartCaptured(ProcessSpec spec, CancellationToken cancellationToken);
}

/// <summary>A program started by <see cref="IProcessRunner.StartCaptured"/> (architecture §7.2). Preview API (D-032, AQ-34).</summary>
public interface IRunningProcess : IAsyncDisposable
{
    /// <summary>The root process's id.</summary>
    int ProcessId { get; }

    /// <summary>Its output as text events, in arrival order, both streams: decoded, stripped of escape sequences and
    /// split into lines (§7.3). Enumerate it once.</summary>
    IAsyncEnumerable<OutputChunk> Output { get; }

    /// <summary>When the root process has exited and its output is drained (§7.3 Completion).</summary>
    Task<ProcessExit> Exited { get; }

    /// <summary>Writes a line to its input and adds the line end.</summary>
    /// <param name="line">The line, without its end.</param>
    /// <param name="secret">True for an answer that is never shown: the block echoes <c>‹hidden›</c>.</param>
    ValueTask WriteLineAsync(string line, bool secret = false);

    /// <summary>Closes its input, which programs read as the end of input.</summary>
    ValueTask CloseInputAsync();

    /// <summary>Asks it to stop.</summary>
    /// <param name="level">How firmly.</param>
    ValueTask StopAsync(StopLevel level);
}

/// <summary>How firmly <see cref="IRunningProcess.StopAsync"/> stops a program (§7.6, D-082 item 2). One press of Stop
/// sends <see cref="Graceful"/> and <see cref="Interrupt"/> together; <see cref="Kill"/> is the second press or the
/// 3 s deadline.</summary>
public enum StopLevel
{
    /// <summary>Closes its input.</summary>
    Graceful,

    /// <summary>Sends Ctrl+C to its console.</summary>
    Interrupt,

    /// <summary>Ends it, its children and everything they started.</summary>
    Kill,
}

/// <summary>Where a line of output came from (§7.3).</summary>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1711:Identifiers should not have incorrect suffix", Justification = "It names a program's standard streams, as §7.3 does.")]
public enum OutputStream
{
    /// <summary>Standard output.</summary>
    Stdout,

    /// <summary>Standard error. It isn't styled as an error: many programs write progress there.</summary>
    Stderr,

    /// <summary>The echo of a line typed into the block's input line.</summary>
    Input,
}

/// <summary>What an <see cref="OutputChunk"/> is.</summary>
public enum OutputChunkKind
{
    /// <summary>A finished line, without its line end.</summary>
    Line,

    /// <summary>The open line so far: a prompt or a progress bar. It replaces the previous partial of its stream.</summary>
    Partial,
}

/// <summary>One text event of a program's output (§7.3).</summary>
/// <param name="Stream">Where it came from.</param>
/// <param name="Kind">A finished line or the open line.</param>
/// <param name="Text">The text, with escape sequences removed.</param>
public sealed record OutputChunk(OutputStream Stream, OutputChunkKind Kind, string Text);

/// <summary>How a program's run ended (§7.3 Completion, OP-15).</summary>
public enum ProcessOutcome
{
    /// <summary>Its exit code means success.</summary>
    Succeeded,

    /// <summary>Its exit code means success with warnings (robocopy 4-7).</summary>
    Warnings,

    /// <summary>Its exit code means failure.</summary>
    Failed,

    /// <summary>The user stopped it and it ended on its own.</summary>
    Stopped,

    /// <summary>The user stopped it and it had to be ended.</summary>
    ForceStopped,

    /// <summary>Only previewed: nothing was started.</summary>
    Previewed,
}

/// <summary>A process still running after the program's root process exited: a build server, a watcher.</summary>
/// <param name="ProcessId">Its id.</param>
/// <param name="Name">Its name (<c>VBCSCompiler</c>).</param>
public sealed record LingeringProcess(int ProcessId, string Name);

/// <summary>How a program's run ended (§7.3).</summary>
/// <param name="ExitCode">The root process's exit code.</param>
/// <param name="Outcome">What the exit code means, or how the user stopped it.</param>
/// <param name="Label">What the exit code means in words (<c>Files copied</c>), or null.</param>
/// <param name="Duration">From the start to the root process's exit.</param>
/// <param name="Lingering">Processes it started that are still running.</param>
public sealed record ProcessExit(int ExitCode, ProcessOutcome Outcome, string? Label, TimeSpan Duration, IReadOnlyList<LingeringProcess> Lingering)
{
    /// <summary>How the user stopped it, in words (<c>Stopped by Ctrl+C after 2.1 s</c>), or null when nobody did.</summary>
    public string? StopSummary { get; init; }
}

/// <summary>A tap on a changing run's output, for wrappers that parse it. The block shows the text either way. Called
/// on a reader's thread, in arrival order. Preview API (D-032, AQ-34).</summary>
public interface IProcessObserver
{
    /// <summary>One text event.</summary>
    /// <param name="chunk">The event.</param>
    void OnOutput(OutputChunk chunk);
}
