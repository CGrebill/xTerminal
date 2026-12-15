using XTerminal.Core.Engine;
using XTerminal.Core.Language;
using XTerminal.Core.Tests.Fakes;
using XTerminal.Extensibility;

namespace XTerminal.Core.Tests.Engine;

/// <summary>Sessions: the serial queue, the back stack, <c>Last</c> and the Here cache (§4.2, §5.3).</summary>
public sealed class SessionTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    [Fact]
    public async Task Session_state_commands_run_in_submission_order()
    {
        InMemoryFileQueries files = EngineHost.Files();
        var slow = new TaskCompletionSource();
        CommandHost host = EngineHost.Build(files);
        ISession session = await EngineHost.SessionAsync(host);
        // Warm both lines first, so the second binds while the first is still running.
        Interpretation first = await EngineHost.InterpretAsync(host, session, "Navigate a");
        Interpretation second = await EngineHost.InterpretAsync(host, session, "Navigate b");
        files.BeforeGet = async (path, ct) =>
        {
            if (path.EndsWith(@"\a", StringComparison.Ordinal))
            {
                await slow.Task.WaitAsync(ct);
            }
        };

        IBlock a = session.Start(first.Top!, "Navigate a", Invoker.User);
        IBlock b = session.Start(second.Top!, "Navigate b", Invoker.User);
        await Task.Delay(50, TestContext.Current.CancellationToken);
        Assert.Equal(BlockState.Pending, b.State);
        slow.SetResult();
        await Task.WhenAll(a.Completion, b.Completion).WaitAsync(Timeout, TestContext.Current.CancellationToken);

        Assert.Equal(BlockState.Succeeded, a.State);
        Assert.Equal(BlockState.Succeeded, b.State);
        Assert.Equal(EngineHost.Here, b.Here);
        Assert.Equal(@"C:\src\app\b", session.Here);
        Assert.Equal([EngineHost.Here, @"C:\src\app\a"], session.BackStack);
    }

    [Fact]
    public async Task Back_stack()
    {
        CommandHost host = EngineHost.Build();
        ISession session = await EngineHost.SessionAsync(host);
        var changes = 0;
        session.HereChanged += (_, _) => Interlocked.Increment(ref changes);

        await EngineHost.RunAsync(host, session, "Navigate a");
        await EngineHost.RunAsync(host, session, @"Navigate C:\src\app\b");
        IBlock first = await EngineHost.RunAsync(host, session, "Navigate Back");
        Assert.Equal(@"C:\src\app\a", session.Here);
        Assert.Equal(@"Here is now C:\src\app\a", first.Summary);
        IBlock second = await EngineHost.RunAsync(host, session, "Navigate Back");
        Assert.Equal(EngineHost.Here, session.Here);
        Assert.Equal(BlockState.Succeeded, second.State);
        IBlock third = await EngineHost.RunAsync(host, session, "Navigate Back");

        Assert.Equal(BlockState.Failed, third.State);
        Assert.Equal(EngineHost.Here, session.Here);
        Assert.Empty(session.BackStack);
        Assert.Equal(4, changes);
    }

    [Fact]
    public async Task Last_is_newest_completed_block_with_items()
    {
        CommandHost host = EngineHost.Build();
        ISession session = await EngineHost.SessionAsync(host);

        await EngineHost.RunAsync(host, session, "List");
        Assert.Equal(1, session.CreateParseContext().Here.Blocks.Last?.Id);
        await EngineHost.RunAsync(host, session, "Navigate src");
        await EngineHost.RunAsync(host, session, "Refuse");

        IBlockCache blocks = session.CreateParseContext().Here.Blocks;
        Assert.Equal(1, blocks.Last?.Id);
        Assert.Equal(nameof(FileEntry), blocks.Last?.ItemType);
        Assert.Equal(5, blocks.Last?.ItemCount);
        Assert.Equal(BlockState.Succeeded, blocks.Find(2)?.State);
        Assert.Equal(BlockState.Failed, blocks.Find(3)?.State);
        Assert.Null(blocks.Find(4));
    }

    [Fact]
    public async Task Navigate_up_runs_after_ready_and_chooses_when_cold()
    {
        InMemoryFileQueries files = EngineHost.Files();
        var gate = new TaskCompletionSource();
        files.BeforeList = (_, ct) => new ValueTask(gate.Task.WaitAsync(ct));
        CommandHost host = EngineHost.Build(files);
        ISession session = host.CreateSession("app", EngineHost.Here);

        Interpretation cold = host.Language.Interpret("Navigate Up", session.CreateParseContext());
        Assert.Equal(EnterAction.Chooser, cold.Enter);
        Assert.Equal(ChooserReason.Collision, cold.ChooserReason);
        Assert.False(session.Ready.IsCompleted);

        gate.SetResult();
        await session.Ready.WaitAsync(Timeout, TestContext.Current.CancellationToken);
        Interpretation warm = host.Language.Interpret("Navigate Up", session.CreateParseContext());

        Assert.Equal(EnterAction.Run, warm.Enter);
        IBlock block = session.Start(warm.Top!, "Navigate Up", Invoker.User);
        await block.Completion.WaitAsync(Timeout, TestContext.Current.CancellationToken);
        Assert.Equal(@"C:\src", session.Here);
        Assert.Equal(EnterAction.Run, host.Language.Interpret("Navigate Up", session.CreateParseContext()).Enter);
    }

    [Fact]
    public async Task HereCache_never_blocks()
    {
        InMemoryFileQueries files = EngineHost.Files();
        using var gate = new ManualResetEventSlim();
        files.BeforeList = (_, ct) =>
        {
            gate.Wait(Timeout, ct);   // blocks its thread, as a slow network drive would
            return ValueTask.CompletedTask;
        };
        CommandHost host = EngineHost.Build(files);
        ISession session = host.CreateSession("app", EngineHost.Here);
        var changed = new TaskCompletionSource();
        session.CachesChanged += (_, _) => changed.TrySetResult();
        IPathCache paths = session.CreateParseContext().Here.Paths;

        var watch = System.Diagnostics.Stopwatch.StartNew();
        PathKind cold = paths.Probe("src");
        PathKind missing = paths.Probe("nothing");
        bool project = paths.HoldsProject(@"src\App");
        IReadOnlyList<string> folders = paths.ListFolders(".");
        watch.Stop();

        Assert.Equal(PathKind.Unknown, cold);
        Assert.Equal(PathKind.Unknown, missing);
        Assert.False(project);
        Assert.Empty(folders);
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(1), $"Probing took {watch.Elapsed}.");

        gate.Set();
        await changed.Task.WaitAsync(Timeout, TestContext.Current.CancellationToken);
        await session.Ready.WaitAsync(Timeout, TestContext.Current.CancellationToken);
        Assert.Equal(PathKind.Folder, paths.Probe("src"));
        Assert.Equal(PathKind.File, paths.Probe("README.md"));
        Assert.Equal(PathKind.None, paths.Probe("nothing"));
        Assert.Equal(PathKind.Folder, paths.Probe(@"C:\src\APP\MY DOCS"));
        Assert.Equal(["a", "b", "My Docs", "src"], paths.ListFolders("."));
    }

    [Fact]
    public async Task HereCache_rewarms_on_here_change()
    {
        InMemoryFileQueries files = EngineHost.Files();
        CommandHost host = EngineHost.Build(files);
        ISession session = await EngineHost.SessionAsync(host);
        IPathCache before = session.CreateParseContext().Here.Paths;
        Assert.Equal(PathKind.Folder, before.Probe("src"));

        // Hold the new Here's listing back: Completion must wait for it.
        Interpretation line = await EngineHost.InterpretAsync(host, session, "Navigate src");
        var gate = new TaskCompletionSource();
        files.BeforeList = (folder, ct) => string.Equals(folder, @"C:\src\app\src", StringComparison.OrdinalIgnoreCase)
            ? new ValueTask(gate.Task.WaitAsync(ct))
            : ValueTask.CompletedTask;
        var final = new TaskCompletionSource();
        session.BlockAdded += (_, added) => added.StateChanged += (_, state) =>
        {
            if (state.IsFinal())
            {
                final.TrySetResult();
            }
        };
        IBlock block = session.Start(line.Top!, "Navigate src", Invoker.User);
        await final.Task.WaitAsync(Timeout, TestContext.Current.CancellationToken);
        await Task.Delay(100, TestContext.Current.CancellationToken);
        Assert.False(block.Completion.IsCompleted);
        gate.SetResult();
        await block.Completion.WaitAsync(Timeout, TestContext.Current.CancellationToken);
        Assert.Equal(BlockState.Succeeded, block.State);
        int listings = files.ListCount;
        IPathCache after = session.CreateParseContext().Here.Paths;

        // Read at once, with no listing started: the block completed only after the new Here was listed.
        Assert.Equal(PathKind.Folder, after.Probe("App"));
        Assert.Equal(PathKind.None, after.Probe("README.md"));
        Assert.Equal(listings, files.ListCount);
        Assert.Equal(EnterAction.Run, host.Language.Interpret("Navigate Up", session.CreateParseContext()).Enter);
    }

    [Fact]
    public async Task A_listing_of_a_missing_folder_is_cached_as_missing()
    {
        InMemoryFileQueries files = EngineHost.Files();
        CommandHost host = EngineHost.Build(files);
        ISession session = await EngineHost.SessionAsync(host);
        IPathCache paths = session.CreateParseContext().Here.Paths;
        var changed = new TaskCompletionSource();
        session.CachesChanged += (_, _) => changed.TrySetResult();

        Assert.Equal(PathKind.Unknown, paths.Probe(@"nowhere\x"));
        await changed.Task.WaitAsync(Timeout, TestContext.Current.CancellationToken);
        int listings = files.ListCount;

        Assert.Equal(PathKind.None, paths.Probe(@"nowhere\x"));
        Assert.Equal(PathKind.None, paths.Probe(@"nowhere\y"));
        Assert.Equal(listings, files.ListCount);
    }

    [Fact]
    public async Task Listings_of_other_folders_are_read_again_after_a_block()
    {
        InMemoryFileQueries files = EngineHost.Files();
        CommandHost host = EngineHost.Build(files);
        ISession session = await EngineHost.SessionAsync(host);
        Interpretation before = await EngineHost.InterpretAsync(host, session, @"List src\x", settled: true);
        Assert.Equal(EnterAction.None, before.Enter);

        files.AddFolder(@"C:\src\app\src\x");
        await EngineHost.RunAsync(host, session, "List");
        Interpretation after = await EngineHost.InterpretAsync(host, session, @"List src\x");

        Assert.Equal(EnterAction.Run, after.Enter);
    }

    [Fact]
    public async Task A_folder_that_cannot_be_read_is_unknown_not_empty()
    {
        InMemoryFileQueries files = EngineHost.Files();
        files.BeforeList = (folder, _) => folder.EndsWith(@"\src", StringComparison.OrdinalIgnoreCase)
            ? throw new UnauthorizedAccessException("Access is denied.")
            : ValueTask.CompletedTask;
        CommandHost host = EngineHost.Build(files);
        ISession session = await EngineHost.SessionAsync(host);
        IPathCache paths = session.CreateParseContext().Here.Paths;
        var changed = new TaskCompletionSource();
        session.CachesChanged += (_, _) => changed.TrySetResult();

        Assert.Equal(PathKind.Unknown, paths.Probe(@"src\App"));
        await changed.Task.WaitAsync(Timeout, TestContext.Current.CancellationToken);

        Assert.Equal(PathKind.Unknown, paths.Probe(@"src\App"));
        Assert.Equal(PathKind.Unknown, paths.Probe(@"src\nothing"));
        Assert.Equal(PathKind.Folder, paths.Probe("src"));
    }
}
