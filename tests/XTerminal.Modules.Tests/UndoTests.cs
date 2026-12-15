using XTerminal.Core.Data;
using XTerminal.Core.Engine;
using XTerminal.Core.Language;
using XTerminal.Core.Tests.Fakes;
using XTerminal.Extensibility;
using XTerminal.Modules.Tests.Fixtures;

namespace XTerminal.Modules.Tests;

/// <summary><c>Undo</c>, <c>Show history Undoable</c> and the checkpoint commands (build plan 5.5, 5.7).</summary>
public sealed class UndoTests : IDisposable
{
    private const string _here = FixtureHost.Here;

    private readonly InMemoryFileSystem _files = FixtureHost.Files();
    private readonly CommandHost _host;
    private readonly string _data = Path.Combine(Path.GetTempPath(), "xterminal-tests-" + Guid.NewGuid().ToString("N"));

    public UndoTests() => _host = FixtureHost.Build(_files);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        _host.Dispose();
        if (Directory.Exists(_data))
        {
            Directory.Delete(_data, recursive: true);
        }
    }

    [Fact]
    public async Task Undo_takes_the_newest_open_entry()
    {
        ISession session = await SessionAsync();
        await RunAsync(session, "Create folder one");
        await RunAsync(session, "Create folder two");

        IBlock undo = await RunAsync(session, "Undo");

        Assert.Equal(BlockState.Succeeded, undo.State);
        Assert.Equal("Undid #2 Create folder two: 1 of 1 step", undo.Summary);
        Assert.Contains(Items(undo), i => i is MessageItem m && m.Text == @"Will remove the folder C:\src\app\two");
        Assert.False(_files.Exists(InHere("two")));
        Assert.True(_files.Exists(InHere("one")));
    }

    [Fact]
    public async Task Undo_of_an_older_block_asks_first_and_yes_runs_it()
    {
        ISession session = await SessionAsync();
        await RunAsync(session, "Create folder one");
        await RunAsync(session, "Create folder two");

        IBlock block = await FixtureHost.StartAsync(_host, session, "Undo #1", Token);
        BlockPrompt prompt = await PromptAsync(block);

        Assert.Equal(BlockState.NeedsInput, block.State);
        Assert.Equal(PromptKind.Question, prompt.Kind);
        Assert.Equal("Undo #1 Create folder one? It isn't the newest block; newer blocks stay as they are.", prompt.Question);
        prompt.Answer(true);
        await block.Completion.WaitAsync(TimeSpan.FromSeconds(10), Token);

        Assert.Equal(BlockState.Succeeded, block.State);
        Assert.False(_files.Exists(InHere("one")));
        Assert.True(_files.Exists(InHere("two")));
    }

    [Fact]
    public async Task Undo_of_an_older_block_answered_no_is_cancelled()
    {
        ISession session = await SessionAsync();
        await RunAsync(session, "Create folder one");
        await RunAsync(session, "Create folder two");

        IBlock block = await FixtureHost.RunAsync(_host, session, "Undo #1", answer: false, Token);

        Assert.Equal(BlockState.Cancelled, block.State);
        Assert.True(_files.Exists(InHere("one")));
    }

    [Fact]
    public async Task Undo_with_nothing_to_undo_fails()
    {
        ISession session = await SessionAsync();

        IBlock block = await RunAsync(session, "Undo");

        Assert.Equal(BlockState.Failed, block.State);
        ErrorItem error = Error(block);
        Assert.Equal("undo.nothing", error.Code);
        Assert.Equal("Nothing to undo in this Console.", error.Message);
    }

    [Fact]
    public async Task Undo_of_a_block_that_changed_nothing_fails()
    {
        ISession session = await SessionAsync();
        await RunAsync(session, "List");

        IBlock block = await RunAsync(session, "Undo #1");

        Assert.Equal("undo.not-undoable", Error(block).Code);
    }

    [Theory]
    [InlineData("Undo #1-#2")]
    [InlineData("Undo Logs#1")]
    public async Task Undo_of_a_range_or_another_console_fails_plainly(string line)
    {
        ISession session = await SessionAsync();
        await RunAsync(session, "Create folder one");
        await RunAsync(session, "Create folder two");

        IBlock block = await RunAsync(session, line);

        Assert.Equal(BlockState.Failed, block.State);
        Assert.Equal("undo.not-undoable", Error(block).Code);
    }

    [Fact]
    public async Task Undo_of_an_undone_block_fails()
    {
        ISession session = await SessionAsync();
        await RunAsync(session, "Create folder one");
        await RunAsync(session, "Undo");

        IBlock block = await RunAsync(session, "Undo #1");

        Assert.Equal("undo.already-undone", Error(block).Code);
        Assert.Equal("undo.nothing", Error(await RunAsync(session, "Undo")).Code);
    }

    [Fact]
    public async Task Undo_preview_lists_the_steps_and_changes_nothing()
    {
        ISession session = await SessionAsync();
        await RunAsync(session, "Copy README.md docs");
        string before = _files.Snapshot();

        IBlock block = await RunAsync(session, "Undo Preview");

        Assert.Equal(BlockState.Previewed, block.State);
        PlannedChange change = Assert.Single(block.Plan.Slice(0, 10).OfType<PlannedChange>());
        Assert.Equal(PlannedChangeKind.Delete, change.Kind);
        Assert.Equal(InHere(@"docs\README.md"), change.Target);
        Assert.Equal(before, _files.Snapshot());
        Assert.Equal(UndoEntryState.Open, _host.Journal.Latest("app")!.State);
    }

    [Fact]
    public async Task Undo_of_an_earlier_session_asks_first()
    {
        using (CommandHost first = FixtureHost.Builder(_files, new FakeRecycleBin(_files)).UseDataFolder(new DataFolder(_data)).Build())
        {
            ISession session = await FixtureHost.SessionAsync(first, cancellationToken: Token);
            await FixtureHost.RunAsync(first, session, "Create folder one", Token);
        }

        using CommandHost second = FixtureHost.Builder(_files, new FakeRecycleBin(_files)).UseDataFolder(new DataFolder(_data)).Build();
        await second.Journal.Ready.WaitAsync(Token);
        ISession again = await FixtureHost.SessionAsync(second, cancellationToken: Token);
        IBlock history = await FixtureHost.RunAsync(second, again, "Show history Undoable", Token);
        Assert.EndsWith("· earlier session", Assert.Single(Items(history).OfType<UndoEntryInfo>()).ToText(), StringComparison.Ordinal);

        IBlock block = await FixtureHost.StartAsync(second, again, "Undo", Token);
        BlockPrompt prompt = await PromptAsync(block);
        Assert.EndsWith("It is from an earlier session.", prompt.Question, StringComparison.Ordinal);
        prompt.Answer(true);
        await block.Completion.WaitAsync(TimeSpan.FromSeconds(10), Token);

        Assert.Equal(BlockState.Succeeded, block.State);
        Assert.False(_files.Exists(InHere("one")));
    }

    [Fact]
    public async Task Show_history_undoable_lists_open_entries_newest_first()
    {
        ISession session = await SessionAsync();
        await RunAsync(session, "Create folder one");
        await RunAsync(session, "Create folder two");
        await RunAsync(session, "Create folder three");
        await RunAsync(session, "Undo");

        IBlock block = await RunAsync(session, "Show history Undoable");

        Assert.Equal(BlockState.Succeeded, block.State);
        Assert.Equal([2, 1], Items(block).OfType<UndoEntryInfo>().Select(e => e.BlockNumber));
        Assert.StartsWith("#2 Create folder two · 1 step · ", Items(block).OfType<UndoEntryInfo>().First().ToText(), StringComparison.Ordinal);
        Assert.Equal("2 blocks can be undone", block.Summary);
    }

    [Fact]
    public async Task Show_history_without_undoable_is_not_there_yet()
    {
        ISession session = await SessionAsync();

        IBlock block = await RunAsync(session, "Show history");

        Assert.Equal(BlockState.Failed, block.State);
        Assert.Equal("history.not-yet", Error(block).Code);
    }

    [Fact]
    public async Task Checkpoint_undo_reverses_everything_since_after_one_confirm()
    {
        ISession session = await SessionAsync();
        await RunAsync(session, "Create checkpoint \"before cleanup\"");
        await RunAsync(session, "Create folder one");
        await RunAsync(session, "Copy README.md docs");
        await RunAsync(session, "Delete app.slnx");

        IBlock block = await FixtureHost.StartAsync(_host, session, "Undo checkpoint \"before cleanup\"", Token);
        BlockPrompt prompt = await PromptAsync(block);
        Assert.Equal("Undo 3 blocks since before cleanup: #4, #3, #2?", prompt.Question);
        prompt.Answer(true);
        await block.Completion.WaitAsync(TimeSpan.FromSeconds(10), Token);

        Assert.Equal(BlockState.Succeeded, block.State);
        Assert.Equal("Undid 3 blocks since before cleanup: 3 of 3 steps", block.Summary);
        Assert.False(_files.Exists(InHere("one")));
        Assert.False(_files.Exists(InHere(@"docs\README.md")));
        Assert.True(_files.Exists(InHere("app.slnx")));
    }

    [Fact]
    public async Task Checkpoint_undo_takes_the_newest_of_a_repeated_name()
    {
        ISession session = await SessionAsync();
        await RunAsync(session, "Create checkpoint x");
        await RunAsync(session, "Create folder a");
        await RunAsync(session, "Create checkpoint x");
        await RunAsync(session, "Create folder b");

        IBlock block = await RunAsync(session, "Undo checkpoint x");

        Assert.Equal(BlockState.Succeeded, block.State);
        Assert.True(_files.Exists(InHere("a")));
        Assert.False(_files.Exists(InHere("b")));
    }

    [Fact]
    public async Task Checkpoint_undo_without_a_checkpoint_fails()
    {
        ISession session = await SessionAsync();

        IBlock block = await RunAsync(session, "Undo checkpoint");

        Assert.Equal(BlockState.Failed, block.State);
        Assert.Equal("undo.no-checkpoint", Error(block).Code);
    }

    [Fact]
    public async Task Checkpoint_undo_names_the_checkpoints_there_are()
    {
        ISession session = await SessionAsync();
        await RunAsync(session, "Create checkpoint \"before cleanup\"");

        IBlock block = await RunAsync(session, "Undo checkpoint other");

        Assert.Equal("The checkpoints: \"before cleanup\".", Error(block).Hint);
    }

    [Fact]
    public async Task Checkpoint_preview_changes_nothing()
    {
        ISession session = await SessionAsync();
        await RunAsync(session, "Create checkpoint \"before cleanup\"");
        await RunAsync(session, "Create folder one");
        await RunAsync(session, "Create folder two");

        IBlock create = await RunAsync(session, "Create checkpoint later Preview");
        IBlock undo = await RunAsync(session, "Undo checkpoint \"before cleanup\" Preview");

        Assert.Equal(BlockState.Previewed, create.State);
        Assert.Equal("checkpoint later", Assert.Single(create.Plan.Slice(0, 10).OfType<PlannedChange>()).Target);
        Assert.Equal(BlockState.Previewed, undo.State);
        Assert.Equal(2, undo.Plan.Slice(0, 10).OfType<PlannedChange>().Count());
        Assert.True(_files.Exists(InHere("one")));
        Assert.True(_files.Exists(InHere("two")));
        Assert.Single(_host.Journal.Entries, e => e.Kind == UndoEntryKind.Checkpoint);
    }

    private static string InHere(string relative) => _here + @"\" + relative;

    private static IReadOnlyList<object> Items(IBlock block) => block.Items.Slice(0, int.MaxValue);

    private static ErrorItem Error(IBlock block) => Assert.Single(Items(block).OfType<ErrorItem>());

    private static async Task<BlockPrompt> PromptAsync(IBlock block)
    {
        DateTime end = DateTime.UtcNow.AddSeconds(10);
        while (block.Prompt is null)
        {
            Assert.True(DateTime.UtcNow < end, $"No prompt: {block.State} {block.Summary}");
            await Task.Delay(5, Token);
        }

        return block.Prompt;
    }

    private Task<ISession> SessionAsync() => FixtureHost.SessionAsync(_host, cancellationToken: Token);

    private Task<IBlock> RunAsync(ISession session, string line) => FixtureHost.RunAsync(_host, session, line, Token);
}
