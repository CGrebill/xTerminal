using System.Globalization;
using System.Text;
using XTerminal.Core.Data;
using XTerminal.Core.Engine;
using XTerminal.Core.Language;
using XTerminal.Core.Tests.Fakes;
using XTerminal.Extensibility;
using XTerminal.Modules.Tests.Fixtures;

namespace XTerminal.Modules.Tests;

/// <summary>The undo journal and its saved content with a data folder (build plan 5.3): blobs that survive a restart and
/// that no other xTerminal can touch, ids that are never used twice, and overwrites that fail part-way. Each test uses its
/// own temporary data folder.</summary>
public sealed class JournalSafetyTests : IDisposable
{
    private const string _here = FixtureHost.Here;

    private readonly string _root = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "xterminal-journal-safety-" + Guid.NewGuid().ToString("N"));
    private readonly InMemoryFileSystem _files = FixtureHost.Files();
    private readonly DataFolder _data;

    public JournalSafetyTests()
    {
        _data = new DataFolder(_root);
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
    public async Task Overwritten_content_is_saved_in_the_data_folder_and_restored_after_a_restart()
    {
        _files.AddText(Path(@"docs\app.slnx"), "OLD");
        using (CommandHost first = Host())
        {
            Assert.Equal(BlockState.Succeeded, (await RunAsync(first, await SessionAsync(first), "Copy app.slnx docs Overwrite")).State);
        }

        Assert.Single(Blobs());
        Assert.NotEqual("OLD", _files.ReadText(Path(@"docs\app.slnx")));

        using CommandHost second = Host();
        IBlock undo = await UndoAsync(second, await SessionAsync(second));

        Assert.Equal(BlockState.Succeeded, undo.State);
        Assert.Equal("OLD", _files.ReadText(Path(@"docs\app.slnx")));
    }

    [Fact]
    public async Task A_second_xterminal_never_touches_the_first_ones_saved_content()
    {
        _files.AddText(Path(@"docs\app.slnx"), "OLD CONTENT A");
        _files.AddText(Path(@"tests\README.md"), "OLD CONTENT B");
        using CommandHost first = Host();
        ISession a = await SessionAsync(first);
        Assert.Equal(BlockState.Succeeded, (await RunAsync(first, a, "Copy app.slnx docs Overwrite")).State);
        string blob = Assert.Single(Blobs());

        using CommandHost second = Host();
        await second.Journal.Ready.WaitAsync(Token);
        Assert.Contains("Another xTerminal", second.Journal.Notice, StringComparison.Ordinal);
        Assert.Equal([blob], Blobs());

        // The second one's blob is in memory: same entry id and blob name, but the first one's file is left alone.
        ISession b = await SessionAsync(second);
        Assert.Equal(BlockState.Succeeded, (await RunAsync(second, b, "Copy README.md tests Overwrite")).State);
        Assert.Equal([blob], Blobs());

        Assert.Equal(BlockState.Succeeded, (await UndoAsync(first, a)).State);
        Assert.Equal(BlockState.Succeeded, (await UndoAsync(second, b)).State);
        Assert.Equal("OLD CONTENT A", _files.ReadText(Path(@"docs\app.slnx")));
        Assert.Equal("OLD CONTENT B", _files.ReadText(Path(@"tests\README.md")));
    }

    [Fact]
    public async Task Saved_content_that_isnt_the_steps_own_is_never_written_back()
    {
        _files.AddText(Path(@"docs\app.slnx"), "OLD");
        using CommandHost host = Host();
        ISession session = await SessionAsync(host);
        Assert.Equal(BlockState.Succeeded, (await RunAsync(host, session, "Copy app.slnx docs Overwrite")).State);
        string copied = _files.ReadText(Path(@"docs\app.slnx"));

        // Another program, or another xTerminal before this fix, replaced the blob of the same name.
        await File.WriteAllTextAsync(System.IO.Path.Combine(_data.UndoBlobs, Assert.Single(Blobs())), "SOMEONE ELSE'S", Token);
        IBlock undo = await UndoAsync(host, session);

        Assert.Equal(BlockState.Warnings, undo.State);
        Assert.Equal(copied, _files.ReadText(Path(@"docs\app.slnx")));
    }

    [Fact]
    public async Task A_newer_journal_keeps_its_saved_content()
    {
        Directory.CreateDirectory(_data.UndoBlobs);
        await File.WriteAllTextAsync(_data.UndoJournal, "{\"format\":\"xterminal.undo-journal\",\"version\":2}\n", Token);
        string blob = System.IO.Path.Combine(_data.UndoBlobs, "7-1.bin");
        await File.WriteAllTextAsync(blob, "saved by a newer xTerminal", Token);
        _files.AddText(Path(@"docs\app.slnx"), "OLD");

        using CommandHost host = Host();
        await host.Journal.Ready.WaitAsync(Token);
        ISession session = await SessionAsync(host);
        Assert.Equal(BlockState.Succeeded, (await RunAsync(host, session, "Copy app.slnx docs Overwrite")).State);

        Assert.Contains("newer xTerminal", host.Journal.Notice, StringComparison.Ordinal);
        Assert.Equal(["7-1.bin"], Blobs());
        Assert.Equal("saved by a newer xTerminal", await File.ReadAllTextAsync(blob, Token));
        Assert.Equal(BlockState.Succeeded, (await UndoAsync(host, session)).State);
        Assert.Equal("OLD", _files.ReadText(Path(@"docs\app.slnx")));
    }

    [Fact]
    public async Task Two_xterminals_started_on_an_empty_data_folder_never_share_ids()
    {
        CommandHost a = Host();
        CommandHost b = Host();
        await a.Journal.Ready.WaitAsync(Token);
        await b.Journal.Ready.WaitAsync(Token);
        Assert.Equal(BlockState.Succeeded, (await RunAsync(a, await SessionAsync(a), "Create folder a")).State);
        a.Dispose();
        Assert.Equal(BlockState.Succeeded, (await RunAsync(b, await SessionAsync(b), "Create folder b")).State);

        // The file appeared after b read the folder, so b never appends to ids it didn't read.
        Assert.Contains("Another xTerminal", b.Journal.Notice, StringComparison.Ordinal);
        b.Dispose();

        using CommandHost c = Host();
        await c.Journal.Ready.WaitAsync(Token);
        UndoEntry entry = Assert.Single(c.Journal.Entries);
        Assert.Contains(Path("a"), Assert.Single(entry.Steps).Description, StringComparison.Ordinal);
        Assert.Equal(BlockState.Succeeded, (await UndoAsync(c, await SessionAsync(c))).State);
        Assert.False(_files.Exists(Path("a")));
        Assert.True(_files.Exists(Path("b")));
    }

    [Fact]
    public async Task A_compaction_that_fails_keeps_the_file_and_never_reuses_its_ids()
    {
        await WriteJournalAsync(entries: 201);

        // A folder where the backup goes makes the replace fail.
        string bak = _data.UndoJournal + ".bak";
        Directory.CreateDirectory(bak);
        await File.WriteAllTextAsync(System.IO.Path.Combine(bak, "x"), "x", Token);
        long newId;
        using (CommandHost second = Host())
        {
            await second.Journal.Ready.WaitAsync(Token);
            Assert.Equal(200, second.Journal.Entries.Count);
            Assert.Null(second.Journal.Notice);
            Assert.Equal(BlockState.Succeeded, (await RunAsync(second, await SessionAsync(second), "Create folder newone")).State);
            newId = second.Journal.Entries[^1].Id;
        }

        Assert.Equal(202, newId);
        Directory.Delete(bak, recursive: true);

        using CommandHost third = Host();
        await third.Journal.Ready.WaitAsync(Token);
        UndoEntry entry = Assert.Single(third.Journal.Entries, e => e.Id == newId);
        Assert.Contains(Path("newone"), Assert.Single(entry.Steps).Description, StringComparison.Ordinal);
        Assert.Equal(200, third.Journal.Entries.Count);
    }

    [Fact]
    public async Task A_failed_overwrite_leaves_nothing_that_Undo_could_pick()
    {
        _files.AddText(Path(@"docs\app.slnx"), "OLD");
        using CommandHost host = Host();
        ISession session = await SessionAsync(host);
        Assert.Equal(BlockState.Succeeded, (await RunAsync(host, session, "Create folder keep")).State);
        _files.BeforeWrite = (path, ct) => path.EndsWith(@"docs\app.slnx", StringComparison.OrdinalIgnoreCase)
            ? throw new IOException("The process cannot access the file.", unchecked((int)0x80070020))
            : ValueTask.CompletedTask;

        IBlock copy = await RunAsync(host, session, "Copy app.slnx docs Overwrite");
        _files.BeforeWrite = null;

        Assert.Equal(BlockState.Failed, copy.State);
        ErrorItem error = Assert.Single(copy.Items.Slice(0, int.MaxValue).OfType<ErrorItem>());
        Assert.Equal("files.in-use", error.Code);
        Assert.Contains(Path(@"docs\app.slnx"), error.Message, StringComparison.Ordinal);
        Assert.Empty(Blobs());
        IBlock history = await RunAsync(host, session, "Show history Undoable");
        Assert.Single(history.Items.Slice(0, int.MaxValue).OfType<UndoEntryInfo>());

        Assert.Equal(BlockState.Succeeded, (await UndoAsync(host, session)).State);
        Assert.False(_files.Exists(Path("keep")));
        Assert.Equal("OLD", _files.ReadText(Path(@"docs\app.slnx")));
        host.Dispose();

        // Read back from the file, the failed block's entry (a begin and a seal, no steps) is left out too.
        using CommandHost next = Host();
        await next.Journal.Ready.WaitAsync(Token);
        Assert.Single(next.Journal.Entries);
        Assert.Equal(UndoEntryState.Undone, next.Journal.Entries[0].State);
        IBlock later = await RunAsync(next, await SessionAsync(next), "Show history Undoable");
        Assert.Empty(later.Items.Slice(0, int.MaxValue).OfType<UndoEntryInfo>());
    }

    [Fact]
    public async Task An_overwrite_that_fails_part_way_can_still_be_undone()
    {
        _files.AddText(Path(@"docs\app.slnx"), "OLD");
        using CommandHost host = Host();
        ISession session = await SessionAsync(host);
        _files.BeforeWrite = (path, ct) =>
        {
            if (path.EndsWith(@"docs\app.slnx", StringComparison.OrdinalIgnoreCase))
            {
                _files.WriteText(path, "HALF WRITT");
                throw new IOException("There is not enough space on the disk.", unchecked((int)0x80070070));
            }

            return ValueTask.CompletedTask;
        };

        IBlock copy = await RunAsync(host, session, "Copy app.slnx docs Overwrite");
        _files.BeforeWrite = null;

        Assert.Equal(BlockState.Failed, copy.State);
        Assert.Equal("HALF WRITT", _files.ReadText(Path(@"docs\app.slnx")));
        Assert.Single(Blobs());
        Assert.Equal(BlockState.Succeeded, (await UndoAsync(host, session)).State);
        Assert.Equal("OLD", _files.ReadText(Path(@"docs\app.slnx")));
    }

    [Fact]
    public async Task An_overwrite_that_fails_after_the_old_file_went_can_still_be_undone()
    {
        _files.AddText(Path(@"docs\app.slnx"), "OLD");
        using CommandHost host = Host();
        ISession session = await SessionAsync(host);
        _files.BeforeWrite = (path, ct) =>
        {
            if (path.EndsWith(@"docs\app.slnx", StringComparison.OrdinalIgnoreCase))
            {
                _files.Detach(path);
                throw new IOException("There is not enough space on the disk.", unchecked((int)0x80070070));
            }

            return ValueTask.CompletedTask;
        };

        IBlock copy = await RunAsync(host, session, "Copy app.slnx docs Overwrite");
        _files.BeforeWrite = null;

        Assert.Equal(BlockState.Failed, copy.State);
        Assert.False(_files.Exists(Path(@"docs\app.slnx")));
        Assert.Equal(BlockState.Succeeded, (await UndoAsync(host, session)).State);
        Assert.Equal("OLD", _files.ReadText(Path(@"docs\app.slnx")));
    }

    [Fact]
    public async Task An_undo_step_that_fails_part_way_leaves_the_entry_to_try_again()
    {
        _files.AddText(Path(@"docs\app.slnx"), "OLD");
        using CommandHost host = Host();
        ISession session = await SessionAsync(host);
        Assert.Equal(BlockState.Succeeded, (await RunAsync(host, session, "Copy app.slnx docs Overwrite")).State);
        _files.BeforeWrite = (path, ct) => throw new IOException("There is not enough space on the disk.", unchecked((int)0x80070070));

        IBlock failed = await UndoAsync(host, session);
        _files.BeforeWrite = null;

        Assert.Equal(BlockState.Warnings, failed.State);
        Assert.Equal(UndoEntryState.Open, host.Journal.Latest("app")?.State);
        Assert.Equal(BlockState.Succeeded, (await UndoAsync(host, session)).State);
        Assert.Equal("OLD", _files.ReadText(Path(@"docs\app.slnx")));
        Assert.Null(host.Journal.Latest("app"));
    }

    private static string Path(string relative) => _here + @"\" + relative;

    private static Task<ISession> SessionAsync(CommandHost host) => FixtureHost.SessionAsync(host, cancellationToken: Token);

    private static Task<IBlock> RunAsync(CommandHost host, ISession session, string line) => FixtureHost.RunAsync(host, session, line, Token);

    /// <summary>Runs <c>Undo</c>, saying yes when it asks first (an older block, or one of an earlier session).</summary>
    private static Task<IBlock> UndoAsync(CommandHost host, ISession session) => FixtureHost.RunAsync(host, session, "Undo", true, Token);

    private CommandHost Host() => FixtureHost.Builder(_files, new FakeRecycleBin(_files)).UseDataFolder(_data).Build();

    private string[] Blobs() => Directory.Exists(_data.UndoBlobs)
        ? [.. Directory.GetFiles(_data.UndoBlobs).Select(System.IO.Path.GetFileName).OfType<string>().Order(StringComparer.Ordinal)]
        : [];

    /// <summary>Writes a journal of sealed Create folder entries, oldest first.</summary>
    private async Task WriteJournalAsync(int entries)
    {
        var text = new StringBuilder("{\"format\":\"xterminal.undo-journal\",\"version\":1}\n");
        string run = Guid.NewGuid().ToString("D");
        string form = new CommandForm("files.create-folder", [], []).ToJson();
        for (int id = 1; id <= entries; id++)
        {
            string time = DateTimeOffset.Now.AddMinutes(id - 300).ToString("O", CultureInfo.InvariantCulture);
            text.Append(CultureInfo.InvariantCulture, $"{{\"e\":\"begin\",\"id\":{id},\"run\":\"{run}\",\"console\":\"app\",\"block\":{id},\"time\":\"{time}\",\"form\":{form},\"unbound\":{form}}}\n");
            text.Append(CultureInfo.InvariantCulture, $"{{\"e\":\"action\",\"id\":{id},\"type\":\"files.created-folder\",\"description\":\"Remove\",\"data\":{{\"path\":\"C:\\\\x{id}\"}}}}\n");
            text.Append(CultureInfo.InvariantCulture, $"{{\"e\":\"seal\",\"id\":{id},\"state\":\"Succeeded\"}}\n");
        }

        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(_data.UndoJournal)!);
        await File.WriteAllTextAsync(_data.UndoJournal, text.ToString(), Token);
    }
}
