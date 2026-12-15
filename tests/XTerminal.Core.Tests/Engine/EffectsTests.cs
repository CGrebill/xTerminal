using XTerminal.Core.Engine;
using XTerminal.Core.Language;
using XTerminal.Core.Tests.Fakes;
using XTerminal.Extensibility;

namespace XTerminal.Core.Tests.Engine;

/// <summary>The effects service in Run and Preview modes, and the undo steps it journals (build plan 5.3, 5.7).</summary>
public sealed class EffectsTests : IDisposable
{
    private const string _here = EngineHost.Here;

    private static readonly CommandForm Form = new("test.change", [], []);

    private readonly InMemoryFileSystem _files = EngineHost.Files();
    private readonly FakeRecycleBin _bin;
    private readonly UndoJournal _journal;

    public EffectsTests()
    {
        _bin = new FakeRecycleBin(_files);
        _journal = new UndoJournal(null, new FileServices(_files, _files, _bin, new BasicFileErrorExplainer(), BlobStore.For(null)));
        _files.WriteText(InHere("README.md"), "readme");
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public void Dispose() => _journal.Dispose();

    public static TheoryData<string> Shapes => ["copy", "overwrite", "move", "rename", "delete", "delete-permanently", "create-folder"];

    [Theory]
    [MemberData(nameof(Shapes))]
    public async Task Preview_writes_nothing(string shape)
    {
        _files.AddText(InHere(@"a\README.md"), "old");
        string before = _files.Snapshot();
        var plan = new Plan();
        EffectsService effects = Effects(RunMode.Preview, plan);

        await ApplyAsync(effects, shape);
        effects.Seal(BlockState.Previewed);

        Assert.Equal(before, _files.Snapshot());
        Assert.Equal(0, _bin.Count);
        Assert.Empty(_journal.Entries);
        PlannedChange change = Assert.Single(plan.Items.OfType<PlannedChange>());
        Assert.Equal(shape switch
        {
            "copy" or "create-folder" => PlannedChangeKind.Create,
            "overwrite" => PlannedChangeKind.Modify,
            "move" or "rename" => PlannedChangeKind.Move,
            _ => PlannedChangeKind.Delete,
        }, change.Kind);
    }

    [Fact]
    public async Task Preview_returns_planned_entries()
    {
        var plan = new Plan();
        EffectsService effects = Effects(RunMode.Preview, plan);

        FileEntry folder = await effects.CreateFolderAsync(InHere("out"), Token);
        FileEntry copy = await effects.CopyFileAsync(InHere("README.md"), InHere(@"out\README.md"), overwrite: false, Token);
        FileEntry again = await effects.CopyFileAsync(InHere("README.md"), InHere(@"out\README.md"), overwrite: true, Token);

        Assert.True(folder.IsFolder);
        Assert.Equal(InHere(@"out\README.md"), copy.FullPath);
        Assert.Equal(6, copy.Length);
        Assert.Equal(InHere(@"out\README.md"), again.FullPath);
        Assert.Equal(
            [PlannedChangeKind.Create, PlannedChangeKind.Create, PlannedChangeKind.Modify],
            plan.Items.OfType<PlannedChange>().Select(c => c.Kind));
        Assert.Equal("replaces", plan.Items.OfType<PlannedChange>().Last().Detail);
        Assert.False(_files.Exists(InHere("out")));
    }

    [Fact]
    public void Digest_ignores_order_and_counts_size()
    {
        var a = new PlannedChange(PlannedChangeKind.Delete, @"C:\x", "to the Recycle Bin", 10);
        var b = new PlannedChange(PlannedChangeKind.Create, @"C:\y", "folder");

        Assert.Equal(PlanDigest.Compute([a, b]), PlanDigest.Compute([b, new MessageItem(Severity.Info, "noise"), a]));
        Assert.NotEqual(PlanDigest.Compute([a, b]), PlanDigest.Compute([a with { Size = 11 }, b]));
        Assert.NotEqual(PlanDigest.Compute([a]), PlanDigest.Compute([a, b]));
    }

    [Fact]
    public async Task Effects_never_delete_permanently_unconfirmed()
    {
        _bin.NoBinRoots.Add(@"C:\");
        string before = _files.Snapshot();
        EffectsService effects = Effects(RunMode.Run);

        CommandException error = await Assert.ThrowsAsync<CommandException>(async () =>
            await effects.DeleteAsync(InHere("README.md"), DeleteMode.RecycleBin, Token));
        await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await effects.DeleteAsync(InHere("README.md"), DeleteMode.Permanent, Token));

        Assert.Equal("files.no-recycle-bin", error.Code);
        Assert.Equal([@"Delete C:\src\app\README.md Permanently"], error.Suggestions);
        Assert.Equal(before, _files.Snapshot());
    }

    [Fact]
    public async Task Silent_permanent_delete_is_reported()
    {
        _bin.LoseRecords = true;
        EffectsService effects = Effects(RunMode.Run);

        DeleteOutcome outcome = await effects.DeleteAsync(InHere("README.md"), DeleteMode.RecycleBin, Token);
        effects.Seal(BlockState.Succeeded);

        Assert.Equal(DeleteOutcome.DeletedPermanently, outcome);
        Assert.False(_files.Exists(InHere("README.md")));
        Assert.Empty(_journal.Entries);
    }

    [Theory]
    [MemberData(nameof(Shapes))]
    public async Task Undo_restores_each_effect(string shape)
    {
        _files.AddText(InHere(@"a\README.md"), "old");
        string before = _files.Snapshot();
        EffectsService effects = Effects(RunMode.Run, permanent: true);

        await ApplyAsync(effects, shape);
        effects.Seal(BlockState.Succeeded);
        Assert.NotEqual(before, _files.Snapshot());

        UndoEntry? entry = _journal.Find("app", 1);
        if (shape == "delete-permanently")
        {
            Assert.Null(entry);
            return;
        }

        IReadOnlyList<UndoStepResult> results = await UndoAsync();
        Assert.All(results, r => Assert.True(r.Done, r.Problem));
        Assert.Equal(Strip(before), Strip(_files.Snapshot()));
        if (shape == "overwrite")
        {
            Assert.Equal("old", _files.ReadText(InHere(@"a\README.md")));
        }
    }

    [Fact]
    public async Task Undo_preconditions_skip_with_reason()
    {
        _files.AddFolder(@"C:\elsewhere");
        EffectsService effects = Effects(RunMode.Run);
        await effects.CopyFileAsync(InHere("README.md"), InHere(@"b\copy.md"), overwrite: false, Token);
        await effects.MoveAsync(InHere(@"src\App\App.csproj"), @"C:\elsewhere\App.csproj", Token);
        await effects.DeleteAsync(InHere(".gitignore"), DeleteMode.RecycleBin, Token);
        await effects.CreateFolderAsync(InHere("fine"), Token);
        effects.Seal(BlockState.Succeeded);

        _files.WriteText(InHere(@"b\copy.md"), "changed since");
        await _files.DeleteFileAsync(@"C:\elsewhere\App.csproj", Token);
        _files.AddFile(InHere(".gitignore"), 3);

        IReadOnlyList<UndoStepResult> results = await UndoAsync();

        Assert.Equal(4, results.Count);
        Assert.Equal(3, results.Count(r => !r.Done));
        Assert.All(results.Where(r => !r.Done), r => Assert.False(string.IsNullOrEmpty(r.Problem)));
        Assert.False(_files.Exists(InHere("fine")));
        Assert.True(_files.Exists(InHere(@"b\copy.md")));
    }

    [Fact]
    public async Task Custom_steps_are_recorded_and_undone_in_their_run()
    {
        var step = new CountingStep();
        EffectsService effects = Effects(RunMode.Run);
        await effects.RecordUndoAsync(step, Token);
        effects.Seal(BlockState.Succeeded);

        IReadOnlyList<UndoStepResult> results = await UndoAsync();

        Assert.True(Assert.Single(results).Done);
        Assert.Equal(1, step.Undone);
    }

    private static string InHere(string relative) => _here + @"\" + relative;

    /// <summary>The snapshot without times: undo puts content and names back, not modification times.</summary>
    private static string Strip(string snapshot) => string.Join('\n', snapshot.Split('\n').Select(line =>
        line.Length > 0 && line.Contains(" 2026-", StringComparison.Ordinal) ? line[..line.IndexOf(" 2026-", StringComparison.Ordinal)] : line));

    private static async Task ApplyAsync(EffectsService effects, string shape)
    {
        switch (shape)
        {
            case "copy":
                await effects.CopyFileAsync(InHere("README.md"), InHere(@"b\README.md"), overwrite: false, Token);
                break;
            case "overwrite":
                await effects.CopyFileAsync(InHere("README.md"), InHere(@"a\README.md"), overwrite: true, Token);
                break;
            case "move":
                await effects.MoveAsync(InHere("README.md"), InHere(@"b\README.md"), Token);
                break;
            case "rename":
                await effects.MoveAsync(InHere("src"), InHere("source"), Token);
                break;
            case "delete":
                await effects.DeleteAsync(InHere("src"), DeleteMode.RecycleBin, Token);
                break;
            case "delete-permanently":
                await effects.DeleteAsync(InHere("src"), DeleteMode.Permanent, Token);
                break;
            case "create-folder":
                await effects.CreateFolderAsync(InHere("new"), Token);
                break;
        }
    }

    private async Task<IReadOnlyList<UndoStepResult>> UndoAsync()
    {
        var service = new UndoService(_journal, "app", 2, RunMode.Run, _ => null);
        UndoEntryInfo entry = (await service.ForBlockAsync(1, Token))!;
        UndoPlan plan = await service.PlanAsync([entry], Token);
        return await service.UndoAsync(plan, Token);
    }

    private EffectsService Effects(RunMode mode, IResultWriter? writer = null, bool permanent = false) =>
        new(mode, _journal, new EffectsScope("app", 1, Form, Form, "Change", "test"), writer) { PermanentAllowed = permanent };

    /// <summary>Collects what a preview writes.</summary>
    internal sealed class Plan : IResultWriter
    {
        public List<object> Items { get; } = [];

        public void Write<T>(T item)
            where T : notnull => Items.Add(item);

        public void WriteMany<T>(IEnumerable<T> items)
            where T : notnull => Items.AddRange(items.Select(i => (object)i));

        public void Message(Severity severity, string text) => Items.Add(new MessageItem(severity, text));

        public void Summary(string text)
        {
        }
    }

    private sealed class CountingStep : IUndoAction
    {
        public int Undone { get; private set; }

        public string Description => "Counts.";

        public ValueTask<UndoCheck> CanUndoAsync(CancellationToken cancellationToken) => ValueTask.FromResult(new UndoCheck(true));

        public ValueTask UndoAsync(CancellationToken cancellationToken)
        {
            Undone++;
            return ValueTask.CompletedTask;
        }
    }
}
