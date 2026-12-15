using XTerminal.Core.Engine;
using XTerminal.Core.Language;
using XTerminal.Core.Tests.Fakes;
using XTerminal.Extensibility;

namespace XTerminal.Core.Tests.Engine;

/// <summary>The run pipeline of build plan 5.3: classification, confirmation with a digest recheck, prompts from
/// commands, progress and the undo service's provenance gate.</summary>
public sealed class PipelineTests : IDisposable
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    private readonly InMemoryFileSystem _files = EngineHost.Files();
    private readonly FakeRecycleBin _bin;
    private readonly CommandHost _host;

    public PipelineTests()
    {
        _bin = new FakeRecycleBin(_files);
        _host = EngineHost.Builder(_files, new FileTestModule(), _bin).Build();
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public void Dispose() => _host.Dispose();

    [Fact]
    public async Task Confirm_flow_yes_runs()
    {
        ISession session = await EngineHost.SessionAsync(_host);
        var states = new List<BlockState>();
        session.BlockAdded += (_, block) => block.StateChanged += (_, state) => states.Add(state);

        IBlock block = await StartAsync(session, "Delete src Permanently");
        BlockPrompt prompt = await PromptAsync(block);

        Assert.Equal(BlockState.AwaitingApproval, block.State);
        Assert.Equal(PromptKind.Confirm, prompt.Kind);
        Assert.Equal(Safety.Destructive, prompt.Safety);
        Assert.Equal(PlannedChangeKind.Delete, Assert.Single(block.Plan.Slice(0, 10).OfType<PlannedChange>()).Kind);
        Assert.True(_files.Exists(EngineHost.Here + @"\src"));
        prompt.Answer(true);
        await block.Completion.WaitAsync(Timeout, Token);

        Assert.Equal(BlockState.Succeeded, block.State);
        Assert.Equal([BlockState.AwaitingApproval, BlockState.Running, BlockState.Succeeded], states);
        Assert.False(_files.Exists(EngineHost.Here + @"\src"));
    }

    [Fact]
    public async Task Confirm_flow_no_denies_and_changes_nothing()
    {
        ISession session = await EngineHost.SessionAsync(_host);
        string before = _files.Snapshot();

        IBlock block = await StartAsync(session, "Delete src Permanently");
        (await PromptAsync(block)).Answer(false);
        await block.Completion.WaitAsync(Timeout, Token);

        Assert.Equal(BlockState.Denied, block.State);
        Assert.Equal("Not run: you said no", block.Summary);
        Assert.Null(block.Prompt);
        Assert.Equal(before, _files.Snapshot());
    }

    [Fact]
    public async Task Confirm_flow_stop_while_waiting_denies()
    {
        ISession session = await EngineHost.SessionAsync(_host);

        IBlock block = await StartAsync(session, "Delete src Permanently");
        await PromptAsync(block);
        block.Stop();
        await block.Completion.WaitAsync(Timeout, Token);

        Assert.Equal(BlockState.Denied, block.State);
        Assert.True(_files.Exists(EngineHost.Here + @"\src"));
    }

    [Fact]
    public async Task Confirm_rechecks_the_digest()
    {
        ISession session = await EngineHost.SessionAsync(_host);
        IBlock block = await StartAsync(session, "Delete src Permanently");
        BlockPrompt first = await PromptAsync(block);
        long? planned = Assert.Single(block.Plan.Slice(0, 10).OfType<PlannedChange>()).Size;
        var replaced = new TaskCompletionSource();
        block.PromptChanged += (_, _) =>
        {
            if (block.Prompt is { } prompt && !ReferenceEquals(prompt, first))
            {
                replaced.TrySetResult();
            }
        };

        // A file lands in src while the prompt is open: the plan's size changes, so the user is asked again.
        _files.AddFile(EngineHost.Here + @"\src\new.txt", 100);
        first.Answer(true);
        await replaced.Task.WaitAsync(Timeout, Token);

        Assert.Equal(BlockState.AwaitingApproval, block.State);
        Assert.Equal(planned + 100, Assert.Single(block.Plan.Slice(0, 10).OfType<PlannedChange>()).Size);
        Assert.True(_files.Exists(EngineHost.Here + @"\src"));
        block.Prompt!.Answer(true);
        await block.Completion.WaitAsync(Timeout, Token);
        Assert.Equal(BlockState.Succeeded, block.State);
        Assert.False(_files.Exists(EngineHost.Here + @"\src"));
    }

    [Fact]
    public async Task Classifier_raises_unrecyclable_delete()
    {
        _bin.NoBinRoots.Add(@"D:\");
        _files.AddFile(@"D:\data\x.bin", 5);
        _files.AddFile(@"\\server\share\x.txt", 5);
        string longPath = EngineHost.Here + @"\" + new string('l', 250) + ".txt";
        _files.AddFile(longPath, 5);
        ISession session = await EngineHost.SessionAsync(_host);
        BoundCommand recyclable = await EngineHost.BindAsync(_host, session, "Delete src");
        var classifier = new SafetyClassifier(_files, _bin);

        Assert.Same(recyclable, await classifier.ClassifyAsync(recyclable, Token));
        foreach ((string path, string reason) in new[]
        {
            (@"D:\data\x.bin", "the drive has no Recycle Bin"),
            (@"\\server\share\x.txt", "a network share has no Recycle Bin"),
            (longPath, "the path is 260 characters or longer"),
        })
        {
            BoundCommand raised = await classifier.ClassifyAsync(With(recyclable, path), Token);
            Assert.Equal(Safety.Destructive, raised.EffectiveSafety);
            Assert.Equal($"{path}: permanent: {reason}", Assert.Single(raised.SafetyReasons));
        }

        BoundCommand permanently = await EngineHost.BindAsync(_host, session, "Delete src Permanently");
        Assert.Same(permanently, await classifier.ClassifyAsync(permanently, Token));
    }

    [Fact]
    public async Task ConfirmAsync_needs_input_and_no_cancels()
    {
        ISession session = await EngineHost.SessionAsync(_host);

        IBlock yes = await StartAsync(session, "Ask");
        BlockPrompt prompt = await PromptAsync(yes);
        Assert.Equal(BlockState.NeedsInput, yes.State);
        Assert.Equal(PromptKind.Question, prompt.Kind);
        Assert.Equal("Go on?", prompt.Question);
        prompt.Answer(true);
        await yes.Completion.WaitAsync(Timeout, Token);
        Assert.Equal(BlockState.Succeeded, yes.State);
        Assert.Equal("yes", Assert.IsType<MessageItem>(Assert.Single(yes.Items.Slice(0, 10))).Text);

        IBlock no = await StartAsync(session, "Ask");
        (await PromptAsync(no)).Answer(false);
        await no.Completion.WaitAsync(Timeout, Token);
        Assert.Equal(BlockState.Cancelled, no.State);
    }

    [Fact]
    public async Task ConfirmAsync_in_a_live_view_says_no_without_a_prompt_and_preview_never_asks()
    {
        var block = new Block(1, new BlockLine("Ask", null, "Ask"), await BindAsync("Ask"), Invoker.LiveView);
        var live = new BlockInteraction(block, new InvocationInfo(Invoker.LiveView, Provenance.BuiltIn, 1, RunMode.Run));
        var preview = new BlockInteraction(block, new InvocationInfo(Invoker.User, Provenance.BuiltIn, 1, RunMode.Preview));
        bool prompted = false;
        block.PromptChanged += (_, _) => prompted = true;

        Assert.False(await live.ConfirmAsync(new ConfirmRequest("Go on?", "Go on"), Token));
        await Assert.ThrowsAsync<InvalidOperationException>(async () => await preview.ConfirmAsync(new ConfirmRequest("Go on?", "Go on"), Token));
        Assert.False(prompted);
        block.Dispose();
    }

    [Fact]
    public async Task Progress_lanes_report_and_end()
    {
        ISession session = await EngineHost.SessionAsync(_host);
        IBlock block = await StartAsync(session, "Progress Hold");
        int changes = 0;
        block.ProgressChanged += (_, _) => Interlocked.Increment(ref changes);
        await WaitForAsync(() => block.Progress.Count == 2 && block.Progress[1].Done == 3);

        Assert.Equal(new ProgressLaneInfo("Copying", 40, 100, "a.txt", Ended: false), block.Progress[0]);
        Assert.Equal(new ProgressLaneInfo("Hashing", 3, null, null, Ended: false), block.Progress[1]);
        block.Stop();
        await block.Completion.WaitAsync(Timeout, Token);
        Assert.All(block.Progress, lane => Assert.True(lane.Ended));
        Assert.True(changes >= 2);
    }

    [Theory]
    [InlineData(Provenance.Core, "journal")]
    [InlineData(Provenance.BuiltIn, "no journal")]
    [InlineData(Provenance.Plugin, "no journal")]
    public async Task Undo_service_only_for_core_provenance(Provenance provenance, string expected)
    {
        using CommandHost host = EngineHost.Builder(_files, new EngineTestModule()).AddModule(new FileTestModule(), provenance).Build();
        ISession session = await EngineHost.SessionAsync(host);

        IBlock block = await EngineHost.RunAsync(host, session, "Peek");

        Assert.Equal(expected, Assert.IsType<MessageItem>(Assert.Single(block.Items.Slice(0, 10))).Text);
    }

    private static BoundCommand With(BoundCommand command, string path)
    {
        ParameterDescriptor targets = command.Descriptor.Parameters.Single(p => p.Recycles);
        IReadOnlyList<FileOrFolder> value = [new FileOrFolder(path)];
        return new BoundCommand(command.Descriptor, command.Unbound, command.Bound, command.Here, command.Environment, command.EffectiveSafety,
            new Dictionary<ParameterDescriptor, object> { [targets] = value });
    }

    private static async Task<BlockPrompt> PromptAsync(IBlock block)
    {
        await WaitForAsync(() => block.Prompt is not null);
        return block.Prompt!;
    }

    private static Task WaitForAsync(Func<bool> condition) => RunnerTests.WaitForAsync(condition);

    private async Task<BoundCommand> BindAsync(string line) =>
        await EngineHost.BindAsync(_host, await EngineHost.SessionAsync(_host), line);

    private async Task<IBlock> StartAsync(ISession session, string line)
    {
        Interpretation interpretation = await EngineHost.InterpretAsync(_host, session, line);
        Assert.True(interpretation.Enter is EnterAction.Run or EnterAction.Confirm, line);
        return session.Start(interpretation.Top!, line, Invoker.User);
    }
}
