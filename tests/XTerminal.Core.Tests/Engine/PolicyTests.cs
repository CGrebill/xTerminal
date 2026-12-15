using XTerminal.Core.Engine;
using XTerminal.Core.Language;
using XTerminal.Extensibility;

namespace XTerminal.Core.Tests.Engine;

/// <summary>The §3.8 policy as far as M1 slice 1 goes: the user column, live views, and denial for the rest.</summary>
public sealed class PolicyTests
{
    [Theory]
    [InlineData(Invoker.User, "List", PolicyVerdict.Allow)]
    [InlineData(Invoker.User, "Change", PolicyVerdict.Allow)]
    [InlineData(Invoker.User, "Erase", PolicyVerdict.Confirm)]
    [InlineData(Invoker.User, "Fetch", PolicyVerdict.Confirm)]
    [InlineData(Invoker.User, "Trust", PolicyVerdict.Allow)]
    [InlineData(Invoker.Palette, "Change", PolicyVerdict.Allow)]
    [InlineData(Invoker.Keybinding, "Erase", PolicyVerdict.Confirm)]
    [InlineData(Invoker.Action, "Trust", PolicyVerdict.Allow)]
    [InlineData(Invoker.Undo, "Change", PolicyVerdict.Allow)]
    [InlineData(Invoker.Rerun, "List", PolicyVerdict.Allow)]
    [InlineData(Invoker.LiveView, "List", PolicyVerdict.Allow)]
    [InlineData(Invoker.LiveView, "Change", PolicyVerdict.Deny)]
    [InlineData(Invoker.LiveView, "Erase", PolicyVerdict.Deny)]
    [InlineData(Invoker.LiveView, "Navigate src", PolicyVerdict.Deny)]
    [InlineData(Invoker.LiveView, "Trust", PolicyVerdict.Deny)]
    [InlineData(Invoker.LiveView, "Fetch", PolicyVerdict.Deny)]
    [InlineData(Invoker.Ai, "List", PolicyVerdict.Deny)]
    [InlineData(Invoker.Ai, "Change", PolicyVerdict.Deny)]
    [InlineData(Invoker.Ai, "Trust", PolicyVerdict.Deny)]
    [InlineData(Invoker.Rpc, "List", PolicyVerdict.Deny)]
    [InlineData(Invoker.Mcp, "List", PolicyVerdict.Deny)]
    [InlineData(Invoker.Extension, "List", PolicyVerdict.Deny)]
    [InlineData(Invoker.Script, "List", PolicyVerdict.Deny)]
    public async Task Policy_matrix(Invoker invoker, string line, PolicyVerdict expected)
    {
        CommandHost host = EngineHost.Build();
        ISession session = await EngineHost.SessionAsync(host);
        BoundCommand command = await EngineHost.BindAsync(host, session, line);

        PolicyDecision decision = new SafetyPolicy().Decide(command, new InvocationInfo(invoker, Provenance.BuiltIn, 1, RunMode.Run));

        Assert.Equal(expected, decision.Verdict);
        Assert.Equal(expected == PolicyVerdict.Allow, decision.Reason is null);
    }

    [Theory]
    [InlineData(Invoker.User, PolicyVerdict.Confirm)]
    [InlineData(Invoker.Palette, PolicyVerdict.Confirm)]
    [InlineData(Invoker.LiveView, PolicyVerdict.Deny)]
    [InlineData(Invoker.Ai, PolicyVerdict.Deny)]
    public async Task An_unknown_safety_level_fails_closed(Invoker invoker, PolicyVerdict expected)
    {
        CommandHost host = EngineHost.Build();
        ISession session = await EngineHost.SessionAsync(host);
        BoundCommand list = await EngineHost.BindAsync(host, session, "List");
        var unknown = new BoundCommand(list.Descriptor, list.Unbound, list.Bound, list.Here, list.Environment, (Safety)3,
            new Dictionary<ParameterDescriptor, object>());

        PolicyDecision decision = new SafetyPolicy().Decide(unknown, new InvocationInfo(invoker, Provenance.BuiltIn, 1, RunMode.Run));

        Assert.Equal(expected, decision.Verdict);
        Assert.NotNull(decision.Reason);
    }

    [Theory]
    [InlineData(Invoker.User, "Erase", "Destructive commands need your confirmation.")]
    [InlineData(Invoker.User, "Fetch", "Commands that need administrator rights need your confirmation.")]
    [InlineData(Invoker.Ai, "List", "Commands started by the assistant arrive in a later build.")]
    [InlineData(Invoker.Rpc, "List", "Commands started by other programs arrive in a later build.")]
    [InlineData(Invoker.Mcp, "List", "Commands started by other programs arrive in a later build.")]
    [InlineData(Invoker.Extension, "List", "Commands started by extensions arrive in a later build.")]
    [InlineData(Invoker.Script, "List", "Commands started by scripts arrive in a later build.")]
    public async Task Reasons_are_plain_words(Invoker invoker, string line, string reason)
    {
        CommandHost host = EngineHost.Build();
        ISession session = await EngineHost.SessionAsync(host);
        BoundCommand command = await EngineHost.BindAsync(host, session, line);

        PolicyDecision decision = new SafetyPolicy().Decide(command, new InvocationInfo(invoker, Provenance.BuiltIn, 1, RunMode.Run));

        Assert.Equal(reason, decision.Reason);
    }

    [Theory]
    [InlineData(Invoker.Ai, "List")]
    [InlineData(Invoker.Rpc, "Trust")]
    [InlineData(Invoker.LiveView, "Change")]
    public async Task Denied_runs_make_a_denied_block(Invoker invoker, string line)
    {
        CommandHost host = EngineHost.Build();
        ISession session = await EngineHost.SessionAsync(host);
        BoundCommand command = await EngineHost.BindAsync(host, session, line);

        IBlock block = host.Runner.Start(command, session, new InvocationInfo(invoker, Provenance.BuiltIn, 0, RunMode.Run));
        await block.Completion.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

        Assert.Equal(BlockState.Denied, block.State);
        Assert.False(block.State.IsCompleted());
        Assert.NotNull(block.Summary);
        Assert.Equal(0, block.Items.Count);
    }
}
