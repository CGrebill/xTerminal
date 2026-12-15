using System.Collections.Concurrent;
using XTerminal.Core.Engine;
using XTerminal.Core.Language;
using XTerminal.Core.Tests.Fakes;
using XTerminal.Extensibility;

namespace XTerminal.Core.Tests.Engine;

/// <summary>The run pipeline of §5.2 and the outcome-to-state mapping of §5.6.</summary>
public sealed class RunnerTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    [Fact]
    public async Task Runner_readonly_user_succeeds()
    {
        CommandHost host = EngineHost.Build();
        ISession session = await EngineHost.SessionAsync(host);
        var states = new ConcurrentQueue<BlockState>();
        session.BlockAdded += (_, block) =>
        {
            states.Enqueue(block.State);
            block.StateChanged += (_, state) => states.Enqueue(state);
        };

        IBlock block = await EngineHost.RunAsync(host, session, "List");

        Assert.Equal([BlockState.Pending, BlockState.Running, BlockState.Succeeded], states);
        Assert.NotNull(block.Duration);
        Assert.Equal(1, block.Number);
        Assert.Equal("List", block.Input);
        Assert.Equal("List", block.CanonicalText);
        Assert.Equal(EngineHost.Here, block.Here);
        Assert.Equal(Invoker.User, block.Invoker);
        Assert.Equal(nameof(FileEntry), block.ItemTypeName);
        Assert.Equal(5, block.Items.Count);
        Assert.Equal(0, block.ErrorCount);
        Assert.Same(block, Assert.Single(session.Blocks));
    }

    [Fact]
    public async Task Runner_command_exception_fails_with_error_item()
    {
        CommandHost host = EngineHost.Build();
        ISession session = await EngineHost.SessionAsync(host);

        IBlock block = await EngineHost.RunAsync(host, session, "Refuse");

        Assert.Equal(BlockState.Failed, block.State);
        var error = Assert.IsType<ErrorItem>(Assert.Single(block.Items.Slice(0, 10)));
        Assert.Equal("It can't be done.", error.Message);
        Assert.Equal("test.refused", error.Code);
        Assert.Equal("Try something else.", error.Hint);
        Assert.Equal(["List"], error.Suggestions!);
        Assert.Equal(1, block.ErrorCount);
    }

    [Fact]
    public async Task Runner_unexpected_exception_is_internal_error()
    {
        CommandHost host = EngineHost.Build();
        ISession session = await EngineHost.SessionAsync(host);

        IBlock block = await EngineHost.RunAsync(host, session, "Crash");

        Assert.Equal(BlockState.Failed, block.State);
        var error = Assert.IsType<ErrorItem>(Assert.Single(block.Items.Slice(0, 10)));
        Assert.Equal("Internal error in test.crash (test 1.0)", error.Message);
        Assert.Contains("A bug.", error.Hint, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Runner_cancel_keeps_partial_items()
    {
        CommandHost host = EngineHost.Build();
        ISession session = await EngineHost.SessionAsync(host);

        IBlock block = await EngineHost.StartAsync(host, session, "Wait");
        await WaitForAsync(() => block.Items.Count == 3);
        block.Stop();
        await block.Completion.WaitAsync(Timeout, TestContext.Current.CancellationToken);

        Assert.Equal(BlockState.Cancelled, block.State);
        Assert.Equal(["a", "b", "c"], block.Items.Slice(0, 10));
        Assert.True(block.State.IsCompleted());
    }

    [Fact]
    public async Task Runner_error_items_then_finish_is_warnings()
    {
        CommandHost host = EngineHost.Build();
        ISession session = await EngineHost.SessionAsync(host);

        IBlock block = await EngineHost.RunAsync(host, session, "Report");

        Assert.Equal(BlockState.Warnings, block.State);
        Assert.Equal(2, block.ErrorCount);
        Assert.Equal("1 of 3 done", block.Summary);
    }

    [Fact]
    public async Task User_destructive_waits_for_confirmation()
    {
        CommandHost host = EngineHost.Build();
        ISession session = await EngineHost.SessionAsync(host);
        Interpretation interpretation = host.Language.Interpret("Erase", session.CreateParseContext());
        Assert.Equal(EnterAction.Confirm, interpretation.Enter);

        IBlock block = session.Start(interpretation.Top!, "Erase", Invoker.User);
        await WaitForAsync(() => block.Prompt is not null);

        Assert.Equal(BlockState.AwaitingApproval, block.State);
        Assert.Equal(PromptKind.Confirm, block.Prompt!.Kind);
        Assert.Equal(Safety.Destructive, block.Prompt.Safety);
        block.Prompt.Answer(true);
        await block.Completion.WaitAsync(Timeout, TestContext.Current.CancellationToken);
        Assert.Equal(BlockState.Succeeded, block.State);
        Assert.Null(block.Prompt);
    }

    [Fact]
    public async Task Undo_entry_created_only_when_recorded_and_sealed_at_end()
    {
        CommandHost host = EngineHost.Build();
        ISession session = await EngineHost.SessionAsync(host);

        IBlock list = await EngineHost.RunAsync(host, session, "List");
        Assert.Null(host.Journal.Find("app", list.Number));

        IBlock change = await EngineHost.RunAsync(host, session, "Change");
        Assert.Equal(BlockState.Succeeded, change.State);
        UndoEntry entry = host.Journal.Find("app", change.Number)!;
        Assert.True(entry.Sealed);
        Assert.Equal("Puts it back.", Assert.Single(entry.Steps).Description);
        Assert.Equal("test.change", entry.Command!.Id);
        Assert.Equal(entry.Id, host.Journal.Latest("app")!.Id);

        IBlock held = await EngineHost.StartAsync(host, session, "Change Hold");
        await WaitForAsync(() => host.Journal.Find("app", held.Number) is not null);
        Assert.False(host.Journal.Find("app", held.Number)!.Sealed);
        Assert.Equal(change.Number, host.Journal.Latest("app")!.BlockNumber);
        held.Stop();
        await held.Completion.WaitAsync(Timeout, TestContext.Current.CancellationToken);
        Assert.Equal(BlockState.Cancelled, held.State);
        Assert.True(host.Journal.Find("app", held.Number)!.Sealed);

        BoundCommand bound = await EngineHost.BindAsync(host, session, "Change");
        IBlock preview = host.Runner.Start(bound, session, new InvocationInfo(Invoker.User, Provenance.BuiltIn, 0, RunMode.Preview));
        await preview.Completion.WaitAsync(Timeout, TestContext.Current.CancellationToken);

        Assert.Equal(BlockState.Previewed, preview.State);
        Assert.Null(host.Journal.Find("app", preview.Number));
        Assert.Equal(2, host.Journal.Entries.Count);
    }

    [Fact]
    public void ResultBuffer_concurrent_appends_are_ordered_and_contiguous()
    {
        // Dedicated threads released together, so the appends really overlap even when the thread pool is busy with
        // other tests (Parallel.ForAsync then runs almost one call at a time).
        const int threads = 8;
        const int appends = 2000;
        var buffer = new ResultBuffer();
        var ranges = new List<(int Start, int Count)>();
        buffer.ItemsAppended += (_, e) =>
        {
            lock (ranges)
            {
                ranges.Add((e.Start, e.Count));
            }
        };
        using var barrier = new Barrier(threads);
        Thread[] workers = [.. Enumerable.Range(0, threads).Select(t => new Thread(() =>
        {
            barrier.SignalAndWait();
            for (int i = 0; i < appends; i++)
            {
                buffer.Append(i % 2 == 0 ? [t] : [t, t, t]);
            }
        }))];

        foreach (Thread worker in workers)
        {
            worker.Start();
        }

        foreach (Thread worker in workers)
        {
            worker.Join();
        }

        int next = 0;
        foreach ((int start, int count) in ranges)
        {
            Assert.Equal(next, start);
            next += count;
        }

        Assert.Equal(threads * appends * 2, next);
        Assert.Equal(next, buffer.Count);
    }

    [Fact]
    public async Task No_item_lands_after_the_block_is_final()
    {
        CommandHost host = EngineHost.Build();
        ISession session = await EngineHost.SessionAsync(host);
        int itemsAtFinal = -1;
        int resultsAtFinal = -1;
        session.BlockAdded += (_, added) => added.StateChanged += (_, state) =>
        {
            if (state.IsFinal())
            {
                itemsAtFinal = added.Items.Count;
                resultsAtFinal = ((Block)added).ResultCount;
            }
        };
        IBlock block = await EngineHost.StartAsync(host, session, "Wait");
        await WaitForAsync(() => block.Items.Count == 3);

        // Workers keep writing while the block is stopped, as a command's background work might.
        var writer = new ResultWriter((Block)block);
        using var done = new CancellationTokenSource();
        Thread[] workers = [.. Enumerable.Range(0, 8).Select(_ => new Thread(() =>
        {
            for (int i = 0; i < 200_000 && !done.IsCancellationRequested; i++)
            {
                writer.Write(i);
            }
        }))];
        foreach (Thread worker in workers)
        {
            worker.Start();
        }

        await WaitForAsync(() => block.Items.Count > 1000);
        block.Stop();
        await block.Completion.WaitAsync(Timeout, TestContext.Current.CancellationToken);
        await done.CancelAsync();
        foreach (Thread worker in workers)
        {
            worker.Join();
        }

        Assert.Equal(BlockState.Cancelled, block.State);
        Assert.Equal(itemsAtFinal, block.Items.Count);
        Assert.Equal(itemsAtFinal, resultsAtFinal);
    }

    [Fact]
    public async Task A_throwing_state_handler_still_completes_the_block()
    {
        CommandHost host = EngineHost.Build();
        ISession session = await EngineHost.SessionAsync(host);
        session.BlockAdded += (_, added) => added.StateChanged += (_, state) =>
        {
            if (state.IsFinal())
            {
                throw new InvalidOperationException("A bad handler.");
            }
        };

        IBlock block = await EngineHost.RunAsync(host, session, "List");

        Assert.Equal(BlockState.Succeeded, block.State);
        Assert.True(block.Completion.IsCompletedSuccessfully);
    }

    [Fact]
    public async Task A_throwing_state_handler_still_completes_a_denied_block()
    {
        CommandHost host = EngineHost.Build();
        ISession session = await EngineHost.SessionAsync(host);
        BoundCommand command = await EngineHost.BindAsync(host, session, "List");
        session.BlockAdded += (_, added) => added.StateChanged += (_, _) => throw new InvalidOperationException("A bad handler.");

        IBlock block = host.Runner.Start(command, session, new InvocationInfo(Invoker.Ai, Provenance.BuiltIn, 0, RunMode.Run));

        await block.Completion.WaitAsync(Timeout, TestContext.Current.CancellationToken);
        Assert.Same(block, Assert.Single(session.Blocks));
        Assert.Equal(BlockState.Denied, block.State);
    }

    [Fact]
    public async Task A_throwing_caches_handler_does_not_fault_ready()
    {
        InMemoryFileSystem files = EngineHost.Files();
        var gate = new TaskCompletionSource();
        files.BeforeList = (_, ct) => new ValueTask(gate.Task.WaitAsync(ct));
        CommandHost host = EngineHost.Build(files);
        ISession session = host.CreateSession("app", EngineHost.Here);
        session.CachesChanged += (_, _) => throw new InvalidOperationException("A bad handler.");

        gate.SetResult();
        await session.Ready.WaitAsync(Timeout, TestContext.Current.CancellationToken);

        Assert.Equal(PathKind.Folder, session.CreateParseContext().Here.Paths.Probe("src"));
    }

    [Fact]
    public async Task Undo_steps_after_the_seal_are_refused()
    {
        CommandHost host = EngineHost.Build();
        ISession session = await EngineHost.SessionAsync(host);
        BoundCommand command = await EngineHost.BindAsync(host, session, "Change");
        var effects = new EffectsService(RunMode.Run, host.Journal, new EffectsScope("app", 7, command.Bound, command.Unbound, "Change", "test"));

        effects.Seal(BlockState.Succeeded);

        await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await effects.RecordUndoAsync(new StepUndo(), TestContext.Current.CancellationToken));
        Assert.Null(host.Journal.Find("app", 7));
        Assert.Empty(host.Journal.Entries);
    }

    internal static async Task WaitForAsync(Func<bool> condition)
    {
        DateTime end = DateTime.UtcNow + Timeout;
        while (!condition())
        {
            Assert.True(DateTime.UtcNow < end, "Timed out waiting.");
            await Task.Delay(5, TestContext.Current.CancellationToken);
        }
    }

    private sealed class StepUndo : IUndoAction
    {
        public string Description => "Puts it back.";

        public ValueTask<UndoCheck> CanUndoAsync(CancellationToken cancellationToken) => ValueTask.FromResult(new UndoCheck(true));

        public ValueTask UndoAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;
    }
}
