using XTerminal.Extensibility;

namespace XTerminal.Core.Processes;

/// <summary>The one seam between Core and the operating system's processes (build plan 7.3). Platform.Windows implements
/// it with job objects and the bridge; tests use a scripted fake. Core never starts a process itself.</summary>
public interface IProcessLauncher
{
    /// <summary>Starts the process suspended, puts it in its own job, then resumes it. A process never runs outside a job.</summary>
    /// <param name="request">What to start.</param>
    /// <returns>The started process.</returns>
    /// <exception cref="ProcessLaunchException">It couldn't be started.</exception>
    /// <exception cref="CommandException">Starting processes isn't available (<c>core.processes-unavailable</c>).</exception>
    ILaunchedProcess Launch(LaunchRequest request);
}

/// <summary>What <see cref="IProcessLauncher.Launch"/> starts.</summary>
/// <param name="FileName">The file to start, a full path.</param>
/// <param name="ArgumentList">The arguments, used when <paramref name="RawArguments"/> is null.</param>
/// <param name="RawArguments">The whole command line after the file name, for <c>cmd.exe</c> running a batch file
/// (D-083 item 1), or null.</param>
/// <param name="WorkingFolder">The folder it runs in, a full path.</param>
/// <param name="Environment">The complete environment block, not a delta.</param>
/// <param name="Lifetime">How it lives next to xTerminal.</param>
public sealed record LaunchRequest(
    string FileName,
    IReadOnlyList<string> ArgumentList,
    string? RawArguments,
    string WorkingFolder,
    IReadOnlyDictionary<string, string> Environment,
    ProcessLifetime Lifetime = ProcessLifetime.Attached);

/// <summary>How a started process lives next to xTerminal (AQ-60). Detached and separate-window lifetimes arrive with
/// the program profiles (S5).</summary>
public enum ProcessLifetime
{
    /// <summary>In a job of its own, captured, ended by Stop and when xTerminal exits.</summary>
    Attached,
}

/// <summary>A process started by an <see cref="IProcessLauncher"/>. Disposing it closes handles; it never ends the
/// process, so lingering programs live on.</summary>
public interface ILaunchedProcess : IDisposable
{
    /// <summary>The root process's id.</summary>
    int ProcessId { get; }

    /// <summary>Its standard input.</summary>
    Stream StandardInput { get; }

    /// <summary>Its standard output, as raw bytes.</summary>
    Stream StandardOutput { get; }

    /// <summary>Its standard error, as raw bytes.</summary>
    Stream StandardError { get; }

    /// <summary>The OEM code page of its console, for the decoder (D-083 item 2).</summary>
    int ConsoleCodePage { get; }

    /// <summary>Completes with the root process's exit code when it exits.</summary>
    Task<int> RootExited { get; }

    /// <summary>Sends Ctrl+C to its console through <c>xterminal-bridge</c> (§7.7).</summary>
    ValueTask<InterruptResult> InterruptAsync();

    /// <summary>Ends the whole job: the root, its children and what they started. Idempotent.</summary>
    void Terminate();

    /// <summary>The processes still in the job, the root excluded.</summary>
    IReadOnlyList<LingeringProcess> ListJob();
}

/// <summary>What <see cref="ILaunchedProcess.InterruptAsync"/> did.</summary>
public enum InterruptResult
{
    /// <summary>Ctrl+C was sent.</summary>
    Sent,

    /// <summary><c>xterminal-bridge.exe</c> isn't there.</summary>
    BridgeMissing,

    /// <summary>It couldn't be sent.</summary>
    Failed,
}

/// <summary>A process couldn't be started (build plan 7.4): the launcher's error, mapped to an error code.</summary>
public sealed class ProcessLaunchException : Exception
{
    /// <summary>Creates the exception.</summary>
    public ProcessLaunchException()
        : this("The program couldn't be started.")
    {
    }

    /// <summary>Creates the exception.</summary>
    /// <param name="message">What went wrong, in plain words.</param>
    public ProcessLaunchException(string message)
        : this(0, message)
    {
    }

    /// <summary>Creates the exception.</summary>
    /// <param name="message">What went wrong, in plain words.</param>
    /// <param name="innerException">The cause.</param>
    public ProcessLaunchException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    /// <summary>Creates the exception.</summary>
    /// <param name="win32Error">The Windows error code, or 0.</param>
    /// <param name="message">What went wrong, in plain words.</param>
    public ProcessLaunchException(int win32Error, string message)
        : base(message) => Win32Error = win32Error;

    /// <summary>The Windows error code, or 0.</summary>
    public int Win32Error { get; }

    /// <summary>The error code a block shows (build plan 7.4): <c>core.program-not-found</c> for 2 and 3,
    /// <c>core.access-denied</c> for 5, <c>core.not-a-program</c> for the bad-image errors (11, 191, 193, 216),
    /// <c>core.needs-elevation</c> for 740, else
    /// <c>core.launch-failed</c>.</summary>
    public string Code => Win32Error switch
    {
        2 or 3 => "core.program-not-found",
        5 => "core.access-denied",
        11 or 191 or 193 or 216 => "core.not-a-program",
        740 => "core.needs-elevation",
        _ => "core.launch-failed",
    };
}

/// <summary>The launcher of a build that can't start programs (the default, and Linux): every launch fails with
/// <c>core.processes-unavailable</c>.</summary>
public sealed class NoProcessLauncher : IProcessLauncher
{
    /// <inheritdoc/>
    public ILaunchedProcess Launch(LaunchRequest request) =>
        throw new CommandException("Running programs isn't available in this build.", "core.processes-unavailable");
}
