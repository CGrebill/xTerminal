using System.ComponentModel;
using System.Diagnostics;
using XTerminal.Core.Processes;
using XTerminal.Extensibility;

namespace XTerminal.Platform.Windows;

/// <summary>Starts captured programs on Windows (build plan 7.4; ported from the spike's <c>CapturedRun.StartDotNet</c>,
/// which ran on <c>windows-latest</c>). Every rule is in Core; this is the thin adapter: pipes and an invisible console of
/// the child's own (<c>CreateNoWindow</c>), a suspended start, a per-command job, then resume, so a process never runs
/// outside its job. No PTY or ConPTY (D-044): the child's console is never read.</summary>
/// <param name="bridge">Sends Ctrl+C; a client with no path makes every Stop end the job at once.</param>
public sealed class WindowsProcessLauncher(BridgeClient bridge) : IProcessLauncher
{
    /// <summary>A launcher that finds the bridge next to the app, else through <c>XTERMINAL_BRIDGE</c>.</summary>
    public WindowsProcessLauncher()
        : this(new BridgeClient(BridgeClient.Find()))
    {
    }

    /// <summary>The bridge client.</summary>
    public BridgeClient Bridge { get; } = bridge ?? throw new ArgumentNullException(nameof(bridge));

    /// <inheritdoc/>
    public ILaunchedProcess Launch(LaunchRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!OperatingSystem.IsWindows())
        {
            throw new CommandException("Running programs isn't available in this build.", "core.processes-unavailable");
        }

        var start = new ProcessStartInfo(request.FileName)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            WorkingDirectory = request.WorkingFolder,
            StartSuspended = true,
            KillOnParentExit = true,
        };
        if (request.RawArguments is { } raw)
        {
            start.Arguments = raw;
        }
        else
        {
            foreach (string argument in request.ArgumentList)
            {
                start.ArgumentList.Add(argument);
            }
        }

        start.Environment.Clear();
        foreach ((string name, string value) in request.Environment)
        {
            start.Environment[name] = value;
        }

        Process process;
        try
        {
            process = Process.Start(start) ?? throw new ProcessLaunchException("The program couldn't be started.");
        }
        catch (Win32Exception e)
        {
            throw new ProcessLaunchException(e.NativeErrorCode, e.Message);
        }

        JobObject? job = null;
        try
        {
            job = JobObject.Create();
            job.Assign(process.SafeHandle.DangerousGetHandle());
            process.SafeHandle.Resume();
        }
        catch (Exception e) when (e is Win32Exception or InvalidOperationException or NotSupportedException)
        {
            // A process never runs outside its job: the suspended process is ended before it ran a single instruction.
            try
            {
                process.Kill();
            }
            catch (Exception kill) when (kill is Win32Exception or InvalidOperationException)
            {
                // It is gone already.
            }

            job?.Dispose();
            process.Dispose();
            throw new ProcessLaunchException(e is Win32Exception w ? w.NativeErrorCode : 0, "The program couldn't be put in its job: " + e.Message);
        }

        return new WindowsLaunchedProcess(process, job, Bridge);
    }
}

/// <summary>A program started by <see cref="WindowsProcessLauncher"/>: its pipes as raw bytes, its job, and the bridge.
/// Disposing it closes handles; it never ends a process.</summary>
internal sealed class WindowsLaunchedProcess : ILaunchedProcess
{
    private readonly Process _process;
    private readonly JobObject _job;
    private readonly BridgeClient _bridge;

    public WindowsLaunchedProcess(Process process, JobObject job, BridgeClient bridge)
    {
        _process = process;
        _job = job;
        _bridge = bridge;
        ProcessId = process.Id;
        StandardInput = process.StandardInput.BaseStream;
        StandardOutput = process.StandardOutput.BaseStream;
        StandardError = process.StandardError.BaseStream;

        // A new console starts with the system's OEM code page (build plan 7.4).
        ConsoleCodePage = WindowsCodePages.Oem;
        RootExited = WaitAsync(process);
    }

    public int ProcessId { get; }

    public Stream StandardInput { get; }

    public Stream StandardOutput { get; }

    public Stream StandardError { get; }

    public int ConsoleCodePage { get; }

    public Task<int> RootExited { get; }

    /// <summary>The job, for the tests.</summary>
    internal JobObject Job => _job;

    public ValueTask<InterruptResult> InterruptAsync()
    {
        // The bridge is only ever pointed at a process of this job (§7.7).
        if (RootExited.IsCompleted || !_job.Contains(_process.SafeHandle.DangerousGetHandle()))
        {
            return ValueTask.FromResult(InterruptResult.Failed);
        }

        return _bridge.SendAsync(ProcessId);
    }

    public void Terminate() => _job.Terminate();

    public IReadOnlyList<LingeringProcess> ListJob()
    {
        var lingering = new List<LingeringProcess>();
        foreach (int id in _job.ProcessIds())
        {
            if (id == ProcessId || Name(id) is not { } name)
            {
                continue;
            }

            // The console hosts of the job's processes are not programs: each exits when its last client does.
            if (name.Equals("conhost", StringComparison.OrdinalIgnoreCase) || name.Equals("OpenConsole", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            lingering.Add(new LingeringProcess(id, name));
        }

        return lingering;
    }

    public void Dispose()
    {
        _job.Dispose();
        _process.Dispose();
    }

    private static async Task<int> WaitAsync(Process process)
    {
        await process.WaitForExitAsync().ConfigureAwait(false);
        return process.ExitCode;
    }

    /// <summary>A running process's name, or null when it is gone.</summary>
    private static string? Name(int processId)
    {
        try
        {
            using Process process = Process.GetProcessById(processId);
            return process.HasExited ? null : process.ProcessName;
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException or Win32Exception)
        {
            return null;
        }
    }
}
