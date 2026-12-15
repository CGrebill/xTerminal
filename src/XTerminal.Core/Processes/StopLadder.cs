using System.Globalization;
using XTerminal.Extensibility;

namespace XTerminal.Core.Processes;

/// <summary>What the Stop ladder asks the run to do.</summary>
[Flags]
internal enum LadderActions
{
    /// <summary>Nothing.</summary>
    None = 0,

    /// <summary>Close the program's input.</summary>
    CloseInput = 1,

    /// <summary>Send Ctrl+C through the bridge.</summary>
    Interrupt = 2,

    /// <summary>End the job.</summary>
    Terminate = 4,

    /// <summary>Start the force-stop deadline.</summary>
    StartDeadline = 8,
}

/// <summary>Where a run stands on the Stop ladder.</summary>
internal enum LadderState
{
    /// <summary>Running; nobody asked it to stop.</summary>
    Running,

    /// <summary>Stop was pressed: input closed and Ctrl+C sent; the deadline runs.</summary>
    Stopping,

    /// <summary>The job is being ended.</summary>
    Killing,

    /// <summary>The root process has exited.</summary>
    Done,
}

/// <summary>The Stop ladder (§7.6, D-082 item 2) as a pure state machine with the time passed in, so it is tested
/// without threads. The first press closes input and sends Ctrl+C together and starts the deadline; the second press,
/// the deadline, or a bridge that is missing or fails ends the job. After a stopped root exits, what is left in the job
/// is ended too.</summary>
/// <param name="forceStopAfter">How long after the first press the job is ended.</param>
internal sealed class StopLadder(TimeSpan forceStopAfter)
{
    /// <summary>Where it stands.</summary>
    public LadderState State { get; private set; }

    /// <summary>When Stop was first pressed, or null.</summary>
    public DateTimeOffset? PressedAt { get; private set; }

    /// <summary>When the root process exited, or null.</summary>
    public DateTimeOffset? ExitedAt { get; private set; }

    /// <summary>True when the job was ended while the root still ran.</summary>
    public bool ForceStopped { get; private set; }

    /// <summary>Why the job was ended at once, or null.</summary>
    public string? Reason { get; private set; }

    /// <summary>True once the user asked the run to stop.</summary>
    public bool StopRequested => PressedAt is not null;

    /// <summary>When the deadline ends the job, or null.</summary>
    public DateTimeOffset? Deadline => State == LadderState.Stopping ? PressedAt + forceStopAfter : null;

    /// <summary>What one press of Stop does now, without pressing.</summary>
    /// <param name="lingering">True when processes are still running after the root exited.</param>
    public StopAction Next(bool lingering) => State switch
    {
        LadderState.Running => StopAction.Interrupt,
        LadderState.Stopping => StopAction.ForceStop,
        LadderState.Done when lingering => StopAction.EndLingering,
        _ => StopAction.None,
    };

    /// <summary>One press of Stop.</summary>
    /// <param name="now">The time.</param>
    /// <param name="lingering">True when processes are still running after the root exited.</param>
    public LadderActions Press(DateTimeOffset now, bool lingering = false)
    {
        switch (State)
        {
            case LadderState.Running:
                State = LadderState.Stopping;
                PressedAt = now;
                return LadderActions.CloseInput | LadderActions.Interrupt | LadderActions.StartDeadline;
            case LadderState.Stopping:
                return Kill(reason: null);
            case LadderState.Done when lingering:
                return LadderActions.Terminate;
            default:
                return LadderActions.None;
        }
    }

    /// <summary>What sending Ctrl+C gave.</summary>
    /// <param name="result">The bridge's answer.</param>
    public LadderActions Interrupted(InterruptResult result) =>
        State != LadderState.Stopping || result == InterruptResult.Sent ? LadderActions.None
        : Kill(result == InterruptResult.BridgeMissing ? "xterminal-bridge.exe is missing" : "Ctrl+C couldn't be sent");

    /// <summary>The deadline's timer fired.</summary>
    /// <param name="now">The time.</param>
    public LadderActions Tick(DateTimeOffset now) =>
        Deadline is { } deadline && now >= deadline ? Kill(reason: null) : LadderActions.None;

    /// <summary>The root process exited.</summary>
    /// <param name="now">The time.</param>
    public void RootExited(DateTimeOffset now)
    {
        if (State != LadderState.Done)
        {
            State = LadderState.Done;
            ExitedAt = now;
        }
    }

    /// <summary>After the drain: a stopped run's job is ended when anything is left in it.</summary>
    /// <param name="jobEmpty">True when nothing is left in the job.</param>
    public LadderActions AfterDrain(bool jobEmpty) => StopRequested && !jobEmpty ? LadderActions.Terminate : LadderActions.None;

    /// <summary>How the user stopped the run, or null when nobody did.</summary>
    public ProcessOutcome? Outcome => !StopRequested ? null : ForceStopped ? ProcessOutcome.ForceStopped : ProcessOutcome.Stopped;

    /// <summary>How the run was stopped, in words: <c>Stopped by Ctrl+C after 2.1 s</c>, <c>Force-stopped after 3 s</c>.</summary>
    public string? Summary
    {
        get
        {
            if (PressedAt is not { } pressed)
            {
                return null;
            }

            string after = Seconds((ExitedAt ?? pressed) - pressed);
            return ForceStopped
                ? Reason is null ? $"Force-stopped after {after}" : $"Force-stopped after {after}: {Reason}"
                : $"Stopped by Ctrl+C after {after}";
        }
    }

    /// <summary>A duration in seconds with one decimal: <c>0.1 s</c>, <c>3 s</c>.</summary>
    public static string Seconds(TimeSpan duration) =>
        Math.Max(0, duration.TotalSeconds).ToString("0.#", CultureInfo.InvariantCulture) + " s";

    private LadderActions Kill(string? reason)
    {
        if (State is LadderState.Killing or LadderState.Done)
        {
            return LadderActions.None;
        }

        State = LadderState.Killing;
        ForceStopped = true;
        Reason ??= reason;
        return LadderActions.Terminate;
    }
}
