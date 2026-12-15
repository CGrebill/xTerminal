using XTerminal.Core.Processes;
using XTerminal.Extensibility;

namespace XTerminal.Core.Tests.Processes;

public sealed class StopLadderTests
{
    private static readonly DateTimeOffset T0 = new(2026, 1, 5, 9, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan ForceStopAfter = TimeSpan.FromSeconds(3);

    [Fact]
    public void The_first_press_closes_input_and_sends_ctrl_c_together()
    {
        var ladder = new StopLadder(ForceStopAfter);

        Assert.Equal(StopAction.Interrupt, ladder.Next(lingering: false));
        Assert.Equal(LadderActions.CloseInput | LadderActions.Interrupt | LadderActions.StartDeadline, ladder.Press(T0));
        Assert.Equal(StopAction.ForceStop, ladder.Next(lingering: false));
        Assert.Equal(T0 + ForceStopAfter, ladder.Deadline);
    }

    [Fact]
    public void The_program_obeys_ctrl_c()
    {
        var ladder = new StopLadder(ForceStopAfter);
        ladder.Press(T0);

        Assert.Equal(LadderActions.None, ladder.Interrupted(InterruptResult.Sent));
        ladder.RootExited(T0.AddMilliseconds(120));

        Assert.Equal(ProcessOutcome.Stopped, ladder.Outcome);
        Assert.Equal("Stopped by Ctrl+C after 0.1 s", ladder.Summary);
        Assert.Equal(StopAction.None, ladder.Next(lingering: false));
        Assert.Equal(LadderActions.None, ladder.AfterDrain(jobEmpty: true));
    }

    [Fact]
    public void A_second_press_ends_the_job()
    {
        var ladder = new StopLadder(ForceStopAfter);
        ladder.Press(T0);

        Assert.Equal(LadderActions.Terminate, ladder.Press(T0.AddSeconds(1)));
        Assert.Equal(LadderActions.None, ladder.Press(T0.AddSeconds(1.5)));
        ladder.RootExited(T0.AddSeconds(1.2));

        Assert.Equal(ProcessOutcome.ForceStopped, ladder.Outcome);
        Assert.Equal("Force-stopped after 1.2 s", ladder.Summary);
    }

    [Fact]
    public void The_deadline_ends_the_job_after_3_s()
    {
        var ladder = new StopLadder(ForceStopAfter);
        ladder.Press(T0);

        Assert.Equal(LadderActions.None, ladder.Tick(T0.AddSeconds(2.9)));
        Assert.Equal(LadderActions.Terminate, ladder.Tick(T0.AddSeconds(3)));
        Assert.Equal(LadderActions.None, ladder.Tick(T0.AddSeconds(4)));
    }

    [Theory]
    [InlineData(InterruptResult.BridgeMissing, "Force-stopped after 0 s: xterminal-bridge.exe is missing")]
    [InlineData(InterruptResult.Failed, "Force-stopped after 0 s: Ctrl+C couldn't be sent")]
    public void A_missing_or_failed_bridge_ends_the_job_at_once(InterruptResult result, string summary)
    {
        var ladder = new StopLadder(ForceStopAfter);
        ladder.Press(T0);

        Assert.Equal(LadderActions.Terminate, ladder.Interrupted(result));
        ladder.RootExited(T0);

        Assert.Equal(summary, ladder.Summary);
    }

    [Fact]
    public void The_job_is_ended_after_a_stopped_root_exits()
    {
        var ladder = new StopLadder(ForceStopAfter);
        ladder.Press(T0);
        ladder.RootExited(T0.AddSeconds(0.2));

        Assert.Equal(LadderActions.Terminate, ladder.AfterDrain(jobEmpty: false));
    }

    [Fact]
    public void A_run_that_was_not_stopped_keeps_its_lingering_processes()
    {
        var ladder = new StopLadder(ForceStopAfter);
        ladder.RootExited(T0);

        Assert.Equal(LadderActions.None, ladder.AfterDrain(jobEmpty: false));
        Assert.Null(ladder.Outcome);
        Assert.Equal(StopAction.EndLingering, ladder.Next(lingering: true));
        Assert.Equal(LadderActions.Terminate, ladder.Press(T0.AddSeconds(5), lingering: true));
    }

    [Fact]
    public void The_root_exits_before_the_answer_from_the_bridge()
    {
        var ladder = new StopLadder(ForceStopAfter);
        ladder.Press(T0);
        ladder.RootExited(T0.AddMilliseconds(50));

        Assert.Equal(LadderActions.None, ladder.Interrupted(InterruptResult.Failed));
        Assert.Equal(ProcessOutcome.Stopped, ladder.Outcome);
    }
}
