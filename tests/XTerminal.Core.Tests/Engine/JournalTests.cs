using System.Globalization;
using System.Text;
using System.Text.Json;
using XTerminal.Core.Data;
using XTerminal.Core.Engine;
using XTerminal.Core.Language;
using XTerminal.Core.Tests.Fakes;
using XTerminal.Extensibility;

namespace XTerminal.Core.Tests.Engine;

/// <summary>The persistent undo journal (build plan 5.3, 5.7): round trips, damage, versions, retention and a second
/// writer. Each test uses its own temporary data folder.</summary>
public sealed class JournalTests : IDisposable
{
    private const string _here = EngineHost.Here;

    private readonly string _root = Path.Combine(Path.GetTempPath(), "xterminal-journal-" + Guid.NewGuid().ToString("N"));
    private readonly InMemoryFileSystem _files = EngineHost.Files();
    private readonly FakeRecycleBin _bin;
    private readonly DataFolder _data;

    public JournalTests()
    {
        _bin = new FakeRecycleBin(_files);
        _data = new DataFolder(_root);
        _files.AddEntries(_here, "one.txt", "two.txt", "three.txt");
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    [Fact]
    public async Task Journal_round_trip()
    {
        using (CommandHost first = Host())
        {
            ISession session = await EngineHost.SessionAsync(first);
            await RunAsync(first, session, "Delete one.txt");
            await Service(first, 2).CreateCheckpointAsync("before cleanup", Token);
            await RunAsync(first, session, "Delete two.txt");
            await UndoBlockAsync(first, 1);
            Assert.True(_files.Exists(InHere("one.txt")));
        }

        using CommandHost second = Host();
        await second.Journal.Ready.WaitAsync(Token);
        IReadOnlyList<UndoEntry> entries = second.Journal.Entries;

        Assert.Equal(3, entries.Count);
        Assert.Equal(UndoEntryState.Undone, entries[0].State);
        Assert.Equal(UndoEntryKind.Checkpoint, entries[1].Kind);
        Assert.Equal("before cleanup", entries[1].Name);
        Assert.Equal(UndoEntryState.Open, entries[2].State);
        Assert.Equal(FileStep.Recycled, Assert.Single(entries[2].Steps).Type);
        Assert.Equal("test.delete", entries[2].Command!.Id);
        Assert.NotEqual(second.Journal.RunId, entries[2].RunId);
        Assert.Null(second.Journal.Notice);

        // An earlier run's entry is undone through its preconditions, with the steps read back from the file.
        Assert.Equal(entries[2].Id, second.Journal.Latest("app")!.Id);
        Assert.Null(second.Journal.Find("app", 3));
        UndoService service = Service(second, 1);
        UndoPlan plan = await service.PlanAsync([(await service.LatestAsync(Token))!], Token);
        Assert.True(Assert.Single(await service.UndoAsync(plan, Token)).Done);
        Assert.True(_files.Exists(InHere("two.txt")));
    }

    [Fact]
    public async Task Journal_torn_tail_is_dropped_and_truncated()
    {
        await RecordOneAsync("Delete one.txt");
        await File.AppendAllTextAsync(_data.UndoJournal, "{\"e\":\"seal\",\"id\":", Token);

        using (CommandHost second = Host())
        {
            await second.Journal.Ready.WaitAsync(Token);
            Assert.Single(second.Journal.Entries);
            await RunAsync(second, await EngineHost.SessionAsync(second), "Delete two.txt");
        }

        string[] lines = (await File.ReadAllTextAsync(_data.UndoJournal, Token)).Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.All(lines, line => JsonDocument.Parse(line).Dispose());
        Assert.Equal(2, lines.Count(l => l.Contains("\"e\":\"begin\"", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task Journal_interrupted_entries_are_sealed_at_load()
    {
        await RecordOneAsync("Delete one.txt");
        string[] lines = (await File.ReadAllTextAsync(_data.UndoJournal, Token)).Split('\n', StringSplitOptions.RemoveEmptyEntries);
        await File.WriteAllTextAsync(_data.UndoJournal,
            string.Concat(lines.Where(l => !l.Contains("\"e\":\"seal\"", StringComparison.Ordinal)).Select(l => l + "\n")), Token);

        using (CommandHost second = Host())
        {
            await second.Journal.Ready.WaitAsync(Token);

            UndoEntry entry = Assert.Single(second.Journal.Entries);
            Assert.True(entry.Interrupted);
            Assert.Equal(UndoEntryState.Open, entry.State);
            await UndoLatestAsync(second);
            Assert.True(_files.Exists(InHere("one.txt")));
        }

        Assert.Contains("Interrupted", await File.ReadAllTextAsync(_data.UndoJournal, Token), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Journal_newer_version_is_left_alone()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_data.UndoJournal)!);
        string newer = "{\"format\":\"xterminal.undo-journal\",\"version\":2}\n{\"e\":\"something new\"}\n";
        await File.WriteAllTextAsync(_data.UndoJournal, newer, Token);

        using (CommandHost host = Host())
        {
            await host.Journal.Ready.WaitAsync(Token);
            Assert.Contains("newer xTerminal", host.Journal.Notice, StringComparison.Ordinal);
            IBlock block = await RunAsync(host, await EngineHost.SessionAsync(host), "Delete one.txt");
            Assert.Equal(BlockState.Succeeded, block.State);
            Assert.NotNull(host.Journal.Find("app", block.Number));
        }

        Assert.Equal(newer, await File.ReadAllTextAsync(_data.UndoJournal, Token));
    }

    [Fact]
    public async Task Journal_unreadable_is_quarantined()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_data.UndoJournal)!);
        await File.WriteAllTextAsync(_data.UndoJournal, "this is not a journal\n", Token);

        using CommandHost host = Host();
        await host.Journal.Ready.WaitAsync(Token);

        Assert.Contains("couldn't be read", host.Journal.Notice, StringComparison.Ordinal);
        Assert.Empty(host.Journal.Entries);
        Assert.Single(Directory.GetFiles(_data.Quarantine));
        Assert.Equal("this is not a journal\n", await File.ReadAllTextAsync(Directory.GetFiles(_data.Quarantine)[0], Token));
    }

    [Fact]
    public async Task Journal_retention_compacts_with_backup()
    {
        Directory.CreateDirectory(_data.UndoBlobs);
        await File.WriteAllTextAsync(Path.Combine(_data.UndoBlobs, "999-1.bin"), "orphan", Token);
        var text = new StringBuilder(JournalStore.Header).Append('\n');
        string run = Guid.NewGuid().ToString("D");
        string form = new CommandForm("test.change", [], []).ToJson();
        for (int id = 1; id <= 250; id++)
        {
            string time = DateTimeOffset.Now.AddMinutes(id - 300).ToString("O", CultureInfo.InvariantCulture);
            text.Append(CultureInfo.InvariantCulture, $"{{\"e\":\"begin\",\"id\":{id},\"run\":\"{run}\",\"console\":\"app\",\"block\":{id},\"time\":\"{time}\",\"form\":{form},\"unbound\":{form}}}\n");
            text.Append(CultureInfo.InvariantCulture, $"{{\"e\":\"action\",\"id\":{id},\"type\":\"files.created-folder\",\"description\":\"Remove\",\"data\":{{\"path\":\"C:\\\\x{id}\"}}}}\n");
            text.Append(CultureInfo.InvariantCulture, $"{{\"e\":\"seal\",\"id\":{id},\"state\":\"Succeeded\"}}\n");
        }

        Directory.CreateDirectory(Path.GetDirectoryName(_data.UndoJournal)!);
        await File.WriteAllTextAsync(_data.UndoJournal, text.ToString(), Token);

        using (CommandHost host = Host())
        {
            await host.Journal.Ready.WaitAsync(Token);
            Assert.Equal(200, host.Journal.Entries.Count);
            Assert.Equal(51, host.Journal.Entries[0].Id);
        }

        Assert.True(File.Exists(_data.UndoJournal + ".bak"));
        Assert.Equal(200 * 3, (await File.ReadAllLinesAsync(_data.UndoJournal, Token)).Length - 1);
        Assert.False(File.Exists(Path.Combine(_data.UndoBlobs, "999-1.bin")));
    }

    [Fact]
    public async Task Journal_second_writer_gets_memory_journal()
    {
        using (CommandHost first = Host())
        {
            ISession session = await EngineHost.SessionAsync(first);
            await RunAsync(first, session, "Delete one.txt");
            long before = new FileInfo(_data.UndoJournal).Length;

            using (CommandHost second = Host())
            {
                await second.Journal.Ready.WaitAsync(Token);
                IBlock block = await RunAsync(second, await EngineHost.SessionAsync(second), "Delete two.txt");

                Assert.Contains("Another xTerminal", second.Journal.Notice, StringComparison.Ordinal);
                Assert.NotNull(second.Journal.Find("app", block.Number));
                Assert.Null(first.Journal.Notice);
                Assert.Equal(before, new FileInfo(_data.UndoJournal).Length);
            }
        }

        // Only the first host's entry reached the file.
        string journal = await File.ReadAllTextAsync(_data.UndoJournal, Token);
        Assert.Equal(1, journal.Split('\n').Count(l => l.Contains("\"e\":\"begin\"", StringComparison.Ordinal)));
        Assert.Contains("one.txt", journal, StringComparison.Ordinal);
        Assert.DoesNotContain("two.txt", journal, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Custom_steps_are_memory_only()
    {
        using (CommandHost first = Host(new EngineTestModule()))
        {
            ISession session = await EngineHost.SessionAsync(first);
            await RunAsync(first, session, "Change");
            await UndoLatestAsync(first);
            await RunAsync(first, session, "Change");
        }

        using CommandHost second = Host(new EngineTestModule());
        await second.Journal.Ready.WaitAsync(Token);
        UndoService service = Service(second, 1);
        UndoPlan plan = await service.PlanAsync([(await service.LatestAsync(Token))!], Token);

        UndoStepCheck step = Assert.Single(plan.Steps);
        Assert.False(step.CanUndo);
        Assert.Contains("can't be undone after xTerminal restarts", step.Reason, StringComparison.Ordinal);
        Assert.Contains("test", step.Reason, StringComparison.Ordinal);
    }

    [Fact]
    public async Task No_data_folder_touches_no_disk()
    {
        using CommandHost host = EngineHost.Builder(_files, new FileTestModule(), _bin).Build();
        ISession session = await EngineHost.SessionAsync(host);

        await RunAsync(host, session, "Delete one.txt");
        await UndoLatestAsync(host);

        // An overwrite saves the old content: without a data folder it stays in memory.
        _files.WriteText(InHere("one.txt"), "old");
        _files.WriteText(InHere("two.txt"), "new");
        var form = new CommandForm("test.change", [], []);
        var effects = new EffectsService(RunMode.Run, host.Journal, new EffectsScope("app", 9, form, form, "Change", "test"));
        await effects.CopyFileAsync(InHere("two.txt"), InHere("one.txt"), overwrite: true, Token);
        effects.Seal(BlockState.Succeeded);
        Assert.Equal("new", _files.ReadText(InHere("one.txt")));
        await UndoLatestAsync(host);

        Assert.Equal("old", _files.ReadText(InHere("one.txt")));
        Assert.Null(host.Data);
        Assert.False(host.Journal.Files.Blobs.OnDisk);
        Assert.False(Directory.Exists(_root));
        Assert.True(_files.Exists(InHere("one.txt")));
    }

    private static string InHere(string relative) => _here + @"\" + relative;

    private static UndoService Service(CommandHost host, int block) => new(host.Journal, "app", block, RunMode.Run, _ => null);

    private static async Task<IBlock> RunAsync(CommandHost host, ISession session, string line)
    {
        IBlock block = await EngineHost.RunAsync(host, session, line);
        Assert.Equal(BlockState.Succeeded, block.State);
        return block;
    }

    private static async Task UndoBlockAsync(CommandHost host, int block)
    {
        UndoService service = Service(host, 99);
        UndoPlan plan = await service.PlanAsync([(await service.ForBlockAsync(block, Token))!], Token);
        Assert.All(await service.UndoAsync(plan, Token), r => Assert.True(r.Done, r.Problem));
    }

    private static async Task UndoLatestAsync(CommandHost host)
    {
        UndoService service = Service(host, 99);
        UndoPlan plan = await service.PlanAsync([(await service.LatestAsync(Token))!], Token);
        Assert.All(await service.UndoAsync(plan, Token), r => Assert.True(r.Done, r.Problem));
    }

    private CommandHost Host(IModule? module = null) =>
        EngineHost.Builder(_files, module ?? new FileTestModule(), _bin).UseDataFolder(_data).Build();

    private async Task RecordOneAsync(string line)
    {
        using CommandHost host = Host();
        await RunAsync(host, await EngineHost.SessionAsync(host), line);
    }
}
