using XTerminal.Core.Engine;
using XTerminal.Core.Language;
using XTerminal.Core.Tests.Fakes;
using XTerminal.Extensibility;
using XTerminal.Modules.Tests.Fixtures;

namespace XTerminal.Modules.Tests;

/// <summary>A Stop block that is still waiting for its target is never itself a Stop or Ctrl+C target (build plan 7.7
/// Input_stop_target, 7.5).</summary>
public sealed class StopBlockTargetTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static async Task UntilAsync(Func<bool> condition)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(Token);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));
        while (!condition())
        {
            await Task.Delay(2, timeout.Token);
        }
    }

    /// <summary>A host whose <c>dotnet</c> ignores Ctrl+C and its input, so only the force-stop ends it.</summary>
    private static CommandHost Host(ManualTimeProvider time)
    {
        InMemoryFileSystem files = FixtureHost.Files();
        FakeProcessLauncher launcher = FixtureHost.Launcher().On("dotnet", async p =>
        {
            p.Out("watching\r\n");
            await p.RootExited.ConfigureAwait(false);
        });
        return FixtureHost.Builder(files, new FakeRecycleBin(files), launcher: launcher).UseTimeProvider(time).Build();
    }

    /// <summary><c>Run dotnet watch</c>, then <c>Stop #n</c> on it, which stays Running until the 3 s deadline.</summary>
    private static async Task<(IBlock Watch, IBlock Stop)> StartAndStopAsync(CommandHost host, ISession session)
    {
        IBlock watch = await FixtureHost.StartRunningAsync(host, session, "Run dotnet watch", Token);
        IBlock stop = await FixtureHost.StartAsync(host, session, $"Stop #{watch.Number}", Token);
        await UntilAsync(() => watch.NextStopAction == StopAction.ForceStop && stop.State == BlockState.Running);
        return (watch, stop);
    }

    [Fact]
    public async Task A_running_stop_block_is_never_a_stop_target()
    {
        var time = new ManualTimeProvider();
        using CommandHost host = Host(time);
        ISession session = await FixtureHost.SessionAsync(host, cancellationToken: Token);
        (IBlock watch, IBlock stop) = await StartAndStopAsync(host, session);

        Assert.Same(watch, session.InputStopTarget);
        IBlock which = await FixtureHost.RunAsync(host, session, "Stop", Token);
        ErrorItem listed = Assert.Single(which.Items.Slice(0, int.MaxValue).OfType<ErrorItem>());
        Assert.DoesNotContain($"#{stop.Number}", listed.Message, StringComparison.Ordinal);
        IBlock self = await FixtureHost.RunAsync(host, session, $"Stop #{stop.Number}", Token);
        Assert.Equal("console.not-running", Assert.Single(self.Items.Slice(0, int.MaxValue).OfType<ErrorItem>()).Code);
        Assert.Equal(BlockState.Running, stop.State);

        time.Advance(TimeSpan.FromSeconds(3));
        await stop.Completion.WaitAsync(TimeSpan.FromSeconds(10), Token);
        Assert.Equal(BlockState.Succeeded, stop.State);
        Assert.Equal(BlockState.Cancelled, watch.State);
        Assert.Null(session.InputStopTarget);
    }

    [Fact]
    public async Task Stop_all_skips_a_running_stop_block()
    {
        var time = new ManualTimeProvider();
        using CommandHost host = Host(time);
        ISession session = await FixtureHost.SessionAsync(host, cancellationToken: Token);
        (IBlock watch, IBlock stop) = await StartAndStopAsync(host, session);

        // Stop All (and closing) presses the program again, which force-stops it; the Stop block isn't pressed, so it
        // ends with its target instead of being cancelled.
        await session.StopAllAsync(Token);
        await stop.Completion.WaitAsync(TimeSpan.FromSeconds(10), Token);

        Assert.Equal(BlockState.Cancelled, watch.State);
        Assert.Equal(BlockState.Succeeded, stop.State);
    }
}
