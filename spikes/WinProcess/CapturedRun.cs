using System.Diagnostics;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace XTerminal.Spikes.WinProcess;

internal enum Launcher
{
    /// <summary>.NET 11 Process: StartSuspended + KillOnParentExit, then our per-command job, then Resume.</summary>
    DotNet,

    /// <summary>Our own CreateProcessW with CREATE_SUSPENDED, our own kill-on-close backstop job, then the per-command job.</summary>
    Native,
}

internal sealed record LaunchSpec
{
    public required string Program { get; init; }

    public IReadOnlyList<string> Arguments { get; init; } = [];

    /// <summary>The exact command-line tail; used for the cmd.exe route so ArgumentList doesn't re-quote it.</summary>
    public string? RawArguments { get; init; }

    public string? WorkingFolder { get; init; }

    /// <summary>Overrides on top of the harness environment; a null value removes the variable.</summary>
    public IReadOnlyDictionary<string, string?>? Environment { get; init; }

    /// <summary>False: the separate-window launch (no redirection, CreateNoWindow = false).</summary>
    public bool Capture { get; init; } = true;

    public bool NewProcessGroup { get; init; }

    public bool KillOnParentExit { get; init; } = true;

    public bool UseJob { get; init; } = true;

    public Launcher Launcher { get; init; } = Launcher.DotNet;

    /// <summary>
    /// A spec for a resolved program path. A .cmd or .bat runs as
    /// <c>cmd.exe /e:ON /v:OFF /d /c ""script" args"</c> with the batch escaping rule (§7.3).
    /// </summary>
    public static LaunchSpec For(string path, params IReadOnlyList<string> args)
    {
        if (OperatingSystem.IsWindows() && CmdLine.IsBatch(path))
        {
            return new LaunchSpec { Program = CmdExe, RawArguments = CmdLine.ForBatch(path, args) };
        }

        return new LaunchSpec { Program = path, Arguments = args };
    }

    public static string CmdExe => Path.Combine(System.Environment.SystemDirectory, "cmd.exe");

    public string Display()
    {
        string program = Path.GetFileName(Program);
        string args = RawArguments ?? string.Join(' ', Arguments.Select(a => a.Contains(' ', StringComparison.Ordinal) ? $"\"{a}\"" : a));
        return $"{program} {args}".Trim();
    }
}

/// <summary>
/// One captured (or separate-window) launch: pipes read concurrently as raw bytes on their own
/// threads, timestamps for every milestone, the per-command job, and cleanup.
/// </summary>
internal sealed class CapturedRun : IAsyncDisposable
{
    private static readonly Lock NativeLaunchGate = new();
    private static JobObject? _nativeBackstop;

    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly MemoryStream _out = new();
    private readonly MemoryStream _err = new();
    private readonly TaskCompletionSource _outEof = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource _errEof = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource<int> _exited = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private Process? _process;
    private IntPtr _nativeProcess;
    private Stream? _stdin;

    private CapturedRun(LaunchSpec spec) => Spec = spec;

    public LaunchSpec Spec { get; }

    public int Pid { get; private set; }

    public JobObject? Job { get; private set; }

    public string? StartError { get; private set; }

    public string? AssignError { get; private set; }

    /// <summary>How a suspended start was resumed.</summary>
    public string ResumeNote { get; private set; } = "";

    public bool InCommandJob { get; private set; }

    public bool InAnyJob { get; private set; }

    public double StartedMs { get; private set; } = -1;

    public double FirstOutputMs { get; private set; } = -1;

    public double RootExitMs { get; private set; } = -1;

    public double StdoutEofMs { get; private set; } = -1;

    public double StderrEofMs { get; private set; } = -1;

    public string LingeringAtExit { get; private set; } = "";

    public bool TimedOut { get; set; }

    public bool LeaveRunning { get; set; }

    public Task<int> Exited => _exited.Task;

    public int? ExitCode => _exited.Task.IsCompletedSuccessfully ? _exited.Task.Result : null;

    public double NowMs => _clock.Elapsed.TotalMilliseconds;

    public IntPtr ProcessHandle => _process?.SafeHandle.DangerousGetHandle() ?? _nativeProcess;

    public byte[] StdoutBytes
    {
        get
        {
            lock (_out)
            {
                return _out.ToArray();
            }
        }
    }

    public byte[] StderrBytes
    {
        get
        {
            lock (_err)
            {
                return _err.ToArray();
            }
        }
    }

    public string Stdout => Encoding.UTF8.GetString(StdoutBytes);

    public string Stderr => Encoding.UTF8.GetString(StderrBytes);

    public string AllText => Stdout + "\n" + Stderr;

    public string ExitText => TimedOut ? "timed out" : ExitCode is int code ? code.ToString(System.Globalization.CultureInfo.InvariantCulture) : StartError is null ? "running" : "not started";

    public static CapturedRun Start(LaunchSpec spec)
    {
        var run = new CapturedRun(spec);
        try
        {
            if (spec.Launcher == Launcher.Native)
            {
                run.StartNative();
            }
            else
            {
                run.StartDotNet();
            }
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or IOException or PlatformNotSupportedException or ArgumentException or UnauthorizedAccessException)
        {
            run.StartError = $"{ex.GetType().Name}: {ex.Message}";
            run._exited.TrySetResult(-1);
            run._outEof.TrySetResult();
            run._errEof.TrySetResult();
        }

        return run;
    }

    /// <summary>Starts, interacts, waits for the root to exit (or times out and kills the job), then drains.</summary>
    public static async Task<CapturedRun> RunAsync(LaunchSpec spec, int timeoutMs, Func<CapturedRun, Task>? interact = null, int drainMs = 250, int eofCapMs = 0)
    {
        CapturedRun run = Start(spec);
        if (run.StartError is not null)
        {
            return run;
        }

        if (interact is not null)
        {
            await interact(run).ConfigureAwait(false);
        }

        if (!await run.WaitExitAsync(timeoutMs).ConfigureAwait(false))
        {
            run.TimedOut = true;
            run.Kill();
            await run.WaitExitAsync(3000).ConfigureAwait(false);
        }

        await run.WaitEofAsync(drainMs).ConfigureAwait(false);
        if (eofCapMs > drainMs)
        {
            await run.WaitEofAsync(eofCapMs - drainMs).ConfigureAwait(false);
        }

        return run;
    }

    public Task<bool> WaitExitAsync(int timeoutMs) => WithinAsync(Exited, timeoutMs);

    public Task<bool> WaitEofAsync(int timeoutMs) => WithinAsync(Task.WhenAll(_outEof.Task, _errEof.Task), timeoutMs);

    private static async Task<bool> WithinAsync(Task task, int timeoutMs)
    {
        try
        {
            await task.WaitAsync(TimeSpan.FromMilliseconds(Math.Max(0, timeoutMs))).ConfigureAwait(false);
            return true;
        }
        catch (TimeoutException)
        {
            return false;
        }
    }

    public bool EofReached => _outEof.Task.IsCompleted && _errEof.Task.IsCompleted;

    /// <summary>Waits until stdout or stderr contains <paramref name="marker"/>.</summary>
    public async Task<bool> WaitForTextAsync(string marker, int timeoutMs)
    {
        var limit = Stopwatch.StartNew();
        while (limit.ElapsedMilliseconds < timeoutMs)
        {
            if (AllText.Contains(marker, StringComparison.Ordinal))
            {
                return true;
            }

            if (Exited.IsCompleted)
            {
                return AllText.Contains(marker, StringComparison.Ordinal);
            }

            await Task.Delay(5).ConfigureAwait(false);
        }

        return false;
    }

    /// <summary>Polls the job until no process is active; returns the time (run clock) or -1.</summary>
    public async Task<double> WaitJobEmptyAsync(int timeoutMs)
    {
        if (Job is null)
        {
            return await WaitExitAsync(timeoutMs).ConfigureAwait(false) ? RootExitMs : -1;
        }

        var limit = Stopwatch.StartNew();
        while (limit.ElapsedMilliseconds < timeoutMs)
        {
            if (Job.ActiveProcesses() == 0)
            {
                return NowMs;
            }

            await Task.Delay(2).ConfigureAwait(false);
        }

        return -1;
    }

    public async Task WriteLineAsync(string line, Encoding? encoding = null)
    {
        if (_stdin is null)
        {
            return;
        }

        byte[] bytes = (encoding ?? Encoding.UTF8).GetBytes(line + "\r\n");
        try
        {
            await _stdin.WriteAsync(bytes).ConfigureAwait(false);
            await _stdin.FlushAsync().ConfigureAwait(false);
        }
        catch (IOException)
        {
            // The program closed its end.
        }
    }

    public void CloseInput()
    {
        try
        {
            _stdin?.Dispose();
        }
        catch (IOException)
        {
        }

        _stdin = null;
    }

    /// <summary>
    /// Kills the whole tree: the job when the process is in it, and the process (tree) directly
    /// when it isn't or is still running, so a failed job assignment never leaves a live process.
    /// </summary>
    public void Kill()
    {
        if (Job is not null && InCommandJob)
        {
            Job.Terminate();
        }

        if (Exited.IsCompleted)
        {
            return;
        }

        try
        {
            _process?.Kill(entireProcessTree: true);
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or NotSupportedException)
        {
        }

        if (_nativeProcess != IntPtr.Zero && OperatingSystem.IsWindows())
        {
            Native.TerminateProcess(_nativeProcess, 1);
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (!LeaveRunning && StartError is null)
        {
            if (!Exited.IsCompleted || Job?.ActiveProcesses() > 0)
            {
                Kill();
            }

            await WaitExitAsync(3000).ConfigureAwait(false);
        }

        CloseInput();
        Job?.Dispose();
        if (Exited.IsCompleted)
        {
            _process?.Dispose();
            if (_nativeProcess != IntPtr.Zero)
            {
                Native.CloseHandle(_nativeProcess);
                _nativeProcess = IntPtr.Zero;
            }
        }
    }

    private void StartDotNet()
    {
        var psi = new ProcessStartInfo(Spec.Program)
        {
            UseShellExecute = false,
            CreateNoWindow = Spec.Capture,
            RedirectStandardInput = Spec.Capture,
            RedirectStandardOutput = Spec.Capture,
            RedirectStandardError = Spec.Capture,
            WorkingDirectory = Spec.WorkingFolder ?? "",
        };
        if (Spec.RawArguments is not null)
        {
            psi.Arguments = Spec.RawArguments;
        }
        else
        {
            foreach (string arg in Spec.Arguments)
            {
                psi.ArgumentList.Add(arg);
            }
        }

        foreach ((string key, string? value) in Spec.Environment ?? new Dictionary<string, string?>())
        {
            if (value is null)
            {
                psi.Environment.Remove(key);
            }
            else
            {
                psi.Environment[key] = value;
            }
        }

        bool windows = OperatingSystem.IsWindows();
        bool useJob = windows && Spec.UseJob;
        if (windows)
        {
            psi.CreateNewProcessGroup = Spec.NewProcessGroup;
            psi.StartSuspended = useJob;
            psi.KillOnParentExit = Spec.KillOnParentExit;
        }

        _process = Process.Start(psi) ?? throw new InvalidOperationException("Process.Start returned null.");
        Pid = _process.Id;
        if (useJob)
        {
            AttachJob(_process.SafeHandle.DangerousGetHandle());
            try
            {
                _process.SafeHandle.Resume();
                ResumeNote = "SafeProcessHandle.Resume()";
            }
            catch (Exception ex) when (ex is InvalidOperationException or NotSupportedException or System.ComponentModel.Win32Exception)
            {
                ResumeNote = $"Resume() failed ({ex.GetType().Name}: {ex.Message}); resumed {ResumeAllThreads(_process)} thread(s) with ResumeThread";
            }
        }

        StartedMs = NowMs;
        if (Spec.Capture)
        {
            _stdin = _process.StandardInput.BaseStream;
            StartReader(_process.StandardOutput.BaseStream, _out, _outEof);
            StartReader(_process.StandardError.BaseStream, _err, _errEof);
        }
        else
        {
            _outEof.TrySetResult();
            _errEof.TrySetResult();
        }

        Process process = _process;
        StartWaiter(() =>
        {
            process.WaitForExit();
            return process.ExitCode;
        });
    }

    private unsafe void StartNative()
    {
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException("The native launcher needs Windows.");
        }

        if (!Spec.Capture || Spec.Environment is not null)
        {
            throw new ArgumentException("The native launcher is only used for captured runs with the harness environment.");
        }

        var sa = new SecurityAttributes { Length = (uint)sizeof(SecurityAttributes), InheritHandle = 1 };
        IntPtr inRead, inWrite, outRead, outWrite, errRead, errWrite;
        ProcessInformation pi;
        lock (NativeLaunchGate)
        {
            if (!Native.CreatePipe(out inRead, out inWrite, ref sa, 0) || !Native.CreatePipe(out outRead, out outWrite, ref sa, 0) || !Native.CreatePipe(out errRead, out errWrite, ref sa, 0))
            {
                throw new InvalidOperationException("CreatePipe failed: " + Native.LastError());
            }

            Native.SetHandleInformation(inWrite, Native.HandleFlagInherit, 0);
            Native.SetHandleInformation(outRead, Native.HandleFlagInherit, 0);
            Native.SetHandleInformation(errRead, Native.HandleFlagInherit, 0);

            var si = new StartupInfoW
            {
                Cb = (uint)sizeof(StartupInfoW),
                Flags = Native.StartfUseStdHandles,
                StdInput = inRead,
                StdOutput = outWrite,
                StdError = errWrite,
            };
            string commandLine = Spec.RawArguments is null
                ? CmdLine.Join(Spec.Program, Spec.Arguments)
                : CmdLine.Join(Spec.Program, []) + " " + Spec.RawArguments;
            char[] buffer = new char[commandLine.Length + 1];
            commandLine.CopyTo(buffer);
            uint flags = Native.CreateSuspended | Native.CreateNoWindow | Native.CreateUnicodeEnvironment
                | (Spec.NewProcessGroup ? Native.CreateNewProcessGroup : 0);
            bool ok;
            fixed (char* cmd = buffer)
            {
                ok = Native.CreateProcessW(Spec.Program, cmd, IntPtr.Zero, IntPtr.Zero, 1, flags, IntPtr.Zero, Spec.WorkingFolder, ref si, out pi);
            }

            string error = ok ? "" : Native.LastError();
            Native.CloseHandle(inRead);
            Native.CloseHandle(outWrite);
            Native.CloseHandle(errWrite);
            if (!ok)
            {
                Native.CloseHandle(inWrite);
                Native.CloseHandle(outRead);
                Native.CloseHandle(errRead);
                throw new InvalidOperationException("CreateProcessW failed: " + error);
            }
        }

        _nativeProcess = pi.Process;
        Pid = (int)pi.ProcessId;
        if (Spec.KillOnParentExit)
        {
            lock (NativeLaunchGate)
            {
                _nativeBackstop ??= JobObject.Create(killOnClose: true);
            }

            string? backstopError = _nativeBackstop.Assign(pi.Process);
            if (backstopError is not null)
            {
                AssignError = "backstop: " + backstopError;
            }
        }

        if (Spec.UseJob)
        {
            AttachJob(pi.Process);
        }

        Native.ResumeThread(pi.Thread);
        Native.CloseHandle(pi.Thread);
        ResumeNote = "ResumeThread";
        StartedMs = NowMs;

        _stdin = new FileStream(new SafeFileHandle(inWrite, ownsHandle: true), FileAccess.Write, 1, isAsync: false);
        StartReader(new FileStream(new SafeFileHandle(outRead, ownsHandle: true), FileAccess.Read, 1, isAsync: false), _out, _outEof);
        StartReader(new FileStream(new SafeFileHandle(errRead, ownsHandle: true), FileAccess.Read, 1, isAsync: false), _err, _errEof);

        IntPtr handle = pi.Process;
        StartWaiter(() =>
        {
            Native.WaitForSingleObject(handle, uint.MaxValue);
            Native.GetExitCodeProcess(handle, out uint code);
            return unchecked((int)code);
        });
    }

    private static int ResumeAllThreads(Process process)
    {
        int resumed = 0;
        process.Refresh();
        foreach (ProcessThread thread in process.Threads)
        {
            IntPtr handle = Native.OpenThread(Native.ThreadSuspendResume, 0, (uint)thread.Id);
            if (handle != IntPtr.Zero)
            {
                if (Native.ResumeThread(handle) != uint.MaxValue)
                {
                    resumed++;
                }

                Native.CloseHandle(handle);
            }
        }

        return resumed;
    }

    private void AttachJob(IntPtr process)
    {
        Job = JobObject.Create();
        string? error = Job.Assign(process);
        AssignError = AssignError is null ? error : error is null ? AssignError : AssignError + "; " + error;
        InCommandJob = Job.Contains(process);
        InAnyJob = Native.IsProcessInJob(process, IntPtr.Zero, out int any) && any != 0;
    }

    private void StartReader(Stream stream, MemoryStream sink, TaskCompletionSource eof)
    {
        var thread = new Thread(() =>
        {
            byte[] buffer = new byte[16384];
            try
            {
                while (true)
                {
                    int n = stream.Read(buffer, 0, buffer.Length);
                    if (n == 0)
                    {
                        break;
                    }

                    lock (sink)
                    {
                        sink.Write(buffer, 0, n);
                    }

                    if (FirstOutputMs < 0)
                    {
                        FirstOutputMs = NowMs;
                    }
                }
            }
#pragma warning disable CA1031 // A reader thread must never take the harness down.
            catch (Exception)
#pragma warning restore CA1031
            {
                // Pipe broken or closed: treat as EOF.
            }

            if (sink == _out)
            {
                StdoutEofMs = NowMs;
            }
            else
            {
                StderrEofMs = NowMs;
            }

            eof.TrySetResult();
        })
        { IsBackground = true, Name = "pipe reader" };
        thread.Start();
    }

    private void StartWaiter(Func<int> wait)
    {
        var thread = new Thread(() =>
        {
            int code;
            try
            {
                code = wait();
            }
#pragma warning disable CA1031 // A waiter thread must never take the harness down.
            catch (Exception)
#pragma warning restore CA1031
            {
                code = -1;
            }

            RootExitMs = NowMs;
            if (Job is not null)
            {
                int[] ids = Job.ProcessIds();
                LingeringAtExit = string.Join(", ", ids.Where(id => id != Pid).Select(id => $"{JobObject.ProcessName(id)}({id})"));
            }

            _exited.TrySetResult(code);
        })
        { IsBackground = true, Name = "exit waiter" };
        thread.Start();
    }
}
