using System.Diagnostics;
using System.Globalization;

namespace XTerminal.Spikes.WinProcess;

internal enum StopMethod
{
    /// <summary>Ladder step 1: close stdin (EOF).</summary>
    CloseInput,

    /// <summary>The ctrl-signal helper: CTRL_C to group 0 of the child's own console (§7.6, §7.7).</summary>
    CtrlCHelper,

    /// <summary>The same three calls made in the harness itself (it has no console of its own).</summary>
    CtrlCInProcess,

    /// <summary>Fallback: launched with CreateNewProcessGroup, CTRL_BREAK to that group via the helper.</summary>
    CtrlBreakGroup,

    /// <summary>TerminateJobObject on the per-command job.</summary>
    JobTerminate,

    /// <summary>The whole ladder with the default timings: close stdin, 500 ms, ctrl-signal, 3 s, job kill.</summary>
    Ladder,
}

internal sealed record StopResult(
    StopMethod Method,
    string Target,
    bool Stopped,
    double SignalMs,
    double RootExitMs,
    double JobEmptyMs,
    string EndedBy,
    string Detail);

/// <summary>Sends each step of the cancellation ladder and times it.</summary>
internal static class Stopper
{
    private static readonly Lock ConsoleGate = new();

    public static string HelperPath { get; set; } = "";

    /// <summary>Registers a process-wide handler that swallows ctrl events, for the in-process variant.</summary>
    public static unsafe void Init() => Native.SetConsoleCtrlHandler(&Native.SwallowCtrlEvent, 1);

    /// <summary>Runs the helper: `Child ctrl-signal pid c|break [group]`. Returns (ok, detail, helper ms).</summary>
    public static async Task<(bool Ok, string Detail, double Ms)> HelperAsync(int pid, bool ctrlBreak, uint group)
    {
        var clock = Stopwatch.StartNew();
        LaunchSpec spec = Workspace.ExeSpec(HelperPath, "ctrl-signal", pid.ToString(CultureInfo.InvariantCulture), ctrlBreak ? "break" : "c", group.ToString(CultureInfo.InvariantCulture))
            with
        { UseJob = false, KillOnParentExit = false };
        await using CapturedRun helper = await CapturedRun.RunAsync(spec, 5000).ConfigureAwait(false);
        double ms = clock.Elapsed.TotalMilliseconds;
        string detail = helper.StartError ?? $"helper exit {helper.ExitText}" + (helper.Stderr.Length > 0 ? ": " + helper.Stderr.Trim() : "");
        return (helper.ExitCode == 0, detail, ms);
    }

    /// <summary>The helper's three calls in this process: FreeConsole, AttachConsole(pid), GenerateConsoleCtrlEvent, FreeConsole.</summary>
    public static (bool Ok, string Detail) InProcess(int pid, bool ctrlBreak, uint group)
    {
        lock (ConsoleGate)
        {
            Native.FreeConsole();
            if (!Native.AttachConsole((uint)pid))
            {
                return (false, "AttachConsole: " + Native.LastError());
            }

            bool sent = Native.GenerateConsoleCtrlEvent(ctrlBreak ? Native.CtrlBreakEvent : Native.CtrlCEvent, group);
            string error = sent ? "" : Native.LastError();
            Native.FreeConsole();
            return sent ? (true, "sent") : (false, "GenerateConsoleCtrlEvent: " + error);
        }
    }

    /// <summary>
    /// Applies one method to a running command and measures signal, root exit and job empty, each
    /// from the moment Stop was requested. If the method doesn't stop it within
    /// <paramref name="capMs"/>, the job is killed and the row says so.
    /// </summary>
    public static async Task<StopResult> StopAsync(CapturedRun run, StopMethod method, string target, int capMs = 3000)
    {
        double t0 = run.NowMs;
        double signal = -1;
        string detail = "";
        string endedBy = method.ToString();

        switch (method)
        {
            case StopMethod.CloseInput:
                run.CloseInput();
                signal = run.NowMs - t0;
                break;
            case StopMethod.CtrlCHelper:
                {
                    (bool ok, string d, _) = await HelperAsync(run.Pid, ctrlBreak: false, 0).ConfigureAwait(false);
                    signal = run.NowMs - t0;
                    detail = d;
                    if (!ok)
                    {
                        endedBy = "helper failed";
                    }

                    break;
                }

            case StopMethod.CtrlCInProcess:
                {
                    (bool ok, string d) = InProcess(run.Pid, ctrlBreak: false, 0);
                    signal = run.NowMs - t0;
                    detail = d;
                    if (!ok)
                    {
                        endedBy = "in-process send failed";
                    }

                    break;
                }

            case StopMethod.CtrlBreakGroup:
                {
                    (bool ok, string d, _) = await HelperAsync(run.Pid, ctrlBreak: true, (uint)run.Pid).ConfigureAwait(false);
                    signal = run.NowMs - t0;
                    detail = d;
                    if (!ok)
                    {
                        endedBy = "helper failed";
                    }

                    break;
                }

            case StopMethod.JobTerminate:
                run.Job?.Terminate();
                signal = run.NowMs - t0;
                break;
            case StopMethod.Ladder:
                return await LadderAsync(run, target, t0).ConfigureAwait(false);
        }

        bool exited = await run.WaitExitAsync(capMs).ConfigureAwait(false);
        double rootExit = exited ? run.RootExitMs - t0 : -1;
        double jobEmpty = await run.WaitJobEmptyAsync(exited ? 2000 : 1).ConfigureAwait(false);
        jobEmpty = jobEmpty < 0 ? -1 : jobEmpty - t0;
        bool stopped = exited && jobEmpty >= 0;
        if (!stopped)
        {
            endedBy = exited ? "root exited, tree still running; job killed" : "did not stop; job killed";
            run.Kill();
            await run.WaitExitAsync(3000).ConfigureAwait(false);
        }

        return new StopResult(method, target, stopped, signal, rootExit, jobEmpty, endedBy, detail);
    }

    private static async Task<StopResult> LadderAsync(CapturedRun run, string target, double t0)
    {
        run.CloseInput();
        string endedBy = "close stdin";
        string detail = "";
        if (!await run.WaitExitAsync(500).ConfigureAwait(false))
        {
            (bool ok, string d, _) = await HelperAsync(run.Pid, ctrlBreak: false, 0).ConfigureAwait(false);
            detail = d;
            endedBy = ok ? "ctrl-signal" : "ctrl-signal failed";
            if (!await run.WaitExitAsync(3000).ConfigureAwait(false))
            {
                run.Job?.Terminate();
                endedBy = "job kill";
            }
        }

        bool exited = await run.WaitExitAsync(3000).ConfigureAwait(false);
        double jobEmpty = await run.WaitJobEmptyAsync(2000).ConfigureAwait(false);
        if (exited && jobEmpty < 0)
        {
            run.Job?.Terminate();
            endedBy += "; tree left, job killed";
            jobEmpty = await run.WaitJobEmptyAsync(2000).ConfigureAwait(false);
        }

        return new StopResult(StopMethod.Ladder, target, exited, -1, exited ? run.RootExitMs - t0 : -1, jobEmpty < 0 ? -1 : jobEmpty - t0, endedBy, detail);
    }
}
