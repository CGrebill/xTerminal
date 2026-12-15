using XTerminal.Core.Engine;
using XTerminal.Core.Language;
using XTerminal.Core.Tests.Fakes;
using XTerminal.Extensibility;

namespace XTerminal.Core.Tests.Engine;

/// <summary>Item types (§3.10): registration, schema columns and default actions run through the language.</summary>
public sealed class ItemTypeTests
{
    [Fact]
    public void Item_types_register_and_validate()
    {
        CommandHost host = EngineHost.Builder(EngineHost.Files(), new ContentTestModule()).Build();

        ItemTypeDescriptor entry = host.ItemTypes.For(typeof(FileEntry));
        Assert.Equal("xt.test.entry", entry.Id);
        Assert.Equal("File", entry.Noun);
        Assert.Equal("test.open", entry.DefaultAction);
        Assert.Equal("test", entry.Module?.Id);
        Assert.Equal(["Name", "Size", "Modified"], entry.Columns.Select(c => c.Name));
        Assert.Equal([ColumnKind.Text, ColumnKind.Number, ColumnKind.Time], entry.Columns.Select(c => c.Kind));
        Assert.Equal(ColumnFormat.Bytes, entry.Columns[1].Format);
        var file = new FileEntry(@"C:\a.txt", "a.txt", false, 12, DateTimeOffset.UnixEpoch, FileEntryAttributes.None);
        Assert.Equal(["a.txt", 12L, DateTimeOffset.UnixEpoch], entry.Columns.Select(c => c.Value(file)));
        Assert.Same(entry, host.ItemTypes.Find("xt.test.entry"));
        Assert.Equal(["xt.test.entry", "xt.test.text-match", "xt.link"], host.ItemTypes.Registered.Select(t => t.Id));
    }

    [Theory]
    [InlineData("duplicate id")]
    [InlineData("type twice")]
    [InlineData("subject not a path")]
    [InlineData("unknown command")]
    [InlineData("bad id")]
    public void Item_types_that_break_a_rule_fail_the_build(string fault) =>
        Assert.Throws<InvalidOperationException>(() => EngineHost.Builder(EngineHost.Files(), new FaultyItemTypeModule(fault)).Build());

    [Fact]
    public void An_unregistered_type_gets_columns_from_its_schema()
    {
        CommandHost host = EngineHost.Builder(EngineHost.Files(), new ContentTestModule()).Build();

        ItemTypeDescriptor row = host.ItemTypes.For(typeof(SchemaRow));

        Assert.Equal(["Name", "Count", "When", "Done", "Day", "Ratio"], row.Columns.Select(c => c.Name));
        Assert.Equal([ColumnKind.Text, ColumnKind.Number, ColumnKind.Time, ColumnKind.Boolean, ColumnKind.Choice, ColumnKind.Number],
            row.Columns.Select(c => c.Kind));
        Assert.Null(row.DefaultAction);
        Assert.Null(row.Module);
        Assert.Equal(nameof(SchemaRow), row.Noun);
        Assert.Same(row, host.ItemTypes.For(typeof(SchemaRow)));
    }

    [Fact]
    public void Default_action_for_items()
    {
        CommandHost host = EngineHost.Builder(EngineHost.Files(), new ContentTestModule()).Build();
        var file = new FileEntry(@"C:\src\app\README.md", "README.md", false, 1, DateTimeOffset.UnixEpoch, FileEntryAttributes.None);

        foreach (object item in new object[]
        {
            file,
            new TextMatch(@"C:\src\app\README.md", 2, 1, 4, "TODO"),
            new LinkItem(@"C:\src\app\README.md", "Open README.md"),
            new TreeNode(file.FullPath, null, file),
        })
        {
            CommandForm form = ItemActions.DefaultFor(item, host.ItemTypes, host.Registry)!;
            Assert.Equal("test.open", form.Id);
            Assert.Equal(@"C:\src\app\README.md", form.Get("Target"));
        }

        Assert.Null(ItemActions.DefaultFor(new MessageItem(Severity.Info, "hi"), host.ItemTypes, host.Registry));
        Assert.Null(ItemActions.DefaultFor(new SchemaRow("a", 1, default, false, DayOfWeek.Monday, 0), host.ItemTypes, host.Registry));
    }

    [Fact]
    public async Task StartAction_runs_or_returns_text()
    {
        var shell = new FakeShellOpen();
        InMemoryFileSystem files = EngineHost.Files().AddText(@"C:\src\app\My Docs\a.txt", "a");
        CommandHost host = EngineHost.Builder(files, new ContentTestModule()).UseShellOpen(shell).Build();
        ISession session = await EngineHost.SessionAsync(host);
        var entry = new FileEntry(@"C:\src\app\My Docs\a.txt", "a.txt", false, 1, DateTimeOffset.UnixEpoch, FileEntryAttributes.None);

        ActionStart started = session.StartAction(ItemActions.DefaultFor(entry, host.ItemTypes, host.Registry)!);

        Assert.Equal("Open \"C:\\src\\app\\My Docs\\a.txt\"", started.Text);
        IBlock block = Assert.IsAssignableFrom<IBlock>(started.Block);
        await block.Completion.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        Assert.Equal(Invoker.Action, block.Invoker);
        Assert.Equal(started.Text, block.Input);
        Assert.Equal(BlockState.Succeeded, block.State);
        Assert.Equal([entry.FullPath], shell.Opened);

        // A form missing its subject doesn't run: its text goes to the input.
        ActionStart incomplete = session.StartAction(new CommandForm("test.open", [], []));
        Assert.Null(incomplete.Block);
        Assert.Equal("Open", incomplete.Text);
        Assert.Single(session.Blocks);
    }

    [Fact]
    public async Task StartAction_renders_in_the_users_words()
    {
        CommandHost host = EngineHost.Builder(EngineHost.Files(), new ContentTestModule()).UseShellOpen(new FakeShellOpen())
            .UseVocabularyLayer("""{ "version": 1, "commands": { "test.open": { "name": "Launch" } } }""").Build();
        ISession session = await EngineHost.SessionAsync(host);

        ActionStart started = session.StartAction(new CommandForm("test.open", [new("Target", @"C:\src\app\README.md")], []));

        Assert.Equal(@"Launch C:\src\app\README.md", started.Text);
        Assert.NotNull(started.Block);
        await started.Block.Completion.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        Assert.Equal(BlockState.Succeeded, started.Block.State);
    }

    [Fact]
    public async Task Block_query_is_thread_safe()
    {
        CommandHost host = EngineHost.Builder(EngineHost.Files(), new ContentTestModule()).Build();
        ISession session = await EngineHost.SessionAsync(host);
        IBlock block = await EngineHost.RunAsync(host, session, "List");
        int changes = 0;
        block.QueryChanged += (_, _) => Interlocked.Increment(ref changes);
        Assert.Same(XTerminal.Core.Results.ItemQuery.None, block.Query);

        var byName = new XTerminal.Core.Results.ItemQuery([], [new("Name")]);
        var bySize = new XTerminal.Core.Results.ItemQuery([], [new("Size", Descending: true)]);
        await Task.WhenAll(
            Task.Run(() => Enumerable.Range(0, 100).ToList().ForEach(_ => block.SetQuery(byName)), TestContext.Current.CancellationToken),
            Task.Run(() => Enumerable.Range(0, 100).ToList().ForEach(_ => block.SetQuery(bySize)), TestContext.Current.CancellationToken));
        Assert.Contains(block.Query, new[] { byName, bySize });
        block.SetQuery(byName);

        Assert.Same(byName, block.Query);
        Assert.Equal(201, changes);
    }

    internal sealed record SchemaRow(string Name, int Count, DateTimeOffset When, bool Done, DayOfWeek Day, double? Ratio, object? Other = null)
        : IResultItem
    {
        public string Key => Name;

        public string ToText() => Name;
    }
}
