using XTerminal.Core.Engine;
using XTerminal.Core.Language;
using XTerminal.Core.Tests.Fakes;
using XTerminal.Extensibility;
using XTerminal.Modules.Tests.Fixtures;

namespace XTerminal.Modules.Tests;

/// <summary><c>Copy</c>, <c>Move</c>, <c>Rename</c>, <c>Delete</c> and <c>Create folder</c> over the in-memory fixture
/// (build plan 5.5, 5.7).</summary>
public sealed class FileChangeTests : IDisposable
{
    private const string _here = FixtureHost.Here;

    private readonly InMemoryFileSystem _files = FixtureHost.Files();
    private readonly FakeRecycleBin _bin;
    private readonly CommandHost _host;

    public FileChangeTests()
    {
        _bin = new FakeRecycleBin(_files);
        _host = FixtureHost.Build(_files, recycleBin: _bin);
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public void Dispose() => _host.Dispose();

    [Fact]
    public async Task Copy_into_a_folder_and_undo()
    {
        ISession session = await SessionAsync();
        _files.WriteText(Path("README.md"), "hello");

        IBlock block = await RunAsync(session, "Copy README.md docs");

        Assert.Equal(BlockState.Succeeded, block.State);
        Assert.Equal("hello", _files.ReadText(Path(@"docs\README.md")));
        Assert.Equal(@"Copied 1 file (5 bytes) to C:\src\app\docs", block.Summary);
        Assert.Equal(Path(@"docs\README.md"), Assert.IsType<FileEntry>(Assert.Single(Items(block))).FullPath);

        Assert.Equal(BlockState.Succeeded, (await RunAsync(session, "Undo")).State);
        Assert.False(_files.Exists(Path(@"docs\README.md")));
        Assert.True(_files.Exists(Path("README.md")));

        // Undoing a copy recycles the copy: never a permanent delete inside an undo.
        Assert.Equal(1, _bin.Count);
    }

    [Fact]
    public async Task Copy_of_several_items_onto_a_file_fails()
    {
        ISession session = await SessionAsync();

        IBlock block = await RunAsync(session, "Copy README.md .gitignore app.slnx Overwrite");

        Assert.Equal(BlockState.Failed, block.State);
        Assert.Equal("files.not-a-folder", Error(block).Code);
    }

    [Fact]
    public async Task Copy_to_a_new_name()
    {
        ISession session = await SessionAsync();

        IBlock block = await RunAsync(session, "Copy README.md Notes.md");

        Assert.Equal(BlockState.Succeeded, block.State);
        Assert.True(_files.Exists(Path("Notes.md")));
        Assert.True(_files.Exists(Path("README.md")));
    }

    [Fact]
    public async Task Copy_of_several_items_into_a_missing_folder_fails()
    {
        ISession session = await SessionAsync();
        string before = _files.Snapshot();

        IBlock block = await RunAsync(session, "Copy README.md app.slnx nowhere");

        Assert.Equal(BlockState.Failed, block.State);
        ErrorItem error = Error(block);
        Assert.Equal("files.not-found", error.Code);
        Assert.Equal([@"Create folder C:\src\app\nowhere"], error.Suggestions);
        Assert.Equal(before, _files.Snapshot());
    }

    [Fact]
    public async Task Copy_onto_an_existing_file_without_overwrite_is_a_per_item_error()
    {
        _files.AddText(Path(@"docs\README.md"), "old");
        ISession session = await SessionAsync();

        IBlock block = await RunAsync(session, "Copy README.md app.slnx docs");

        Assert.Equal(BlockState.Warnings, block.State);
        Assert.Equal("files.already-exists", Error(block).Code);
        Assert.Equal("old", _files.ReadText(Path(@"docs\README.md")));
        Assert.True(_files.Exists(Path(@"docs\app.slnx")));
        Assert.EndsWith("; 1 skipped", block.Summary, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Copy_of_one_file_onto_an_existing_file_fails_with_the_overwrite_hint()
    {
        _files.AddText(Path(@"docs\README.md"), "old");
        ISession session = await SessionAsync();

        IBlock block = await RunAsync(session, "Copy README.md docs");

        Assert.Equal(BlockState.Failed, block.State);
        Assert.Equal("Add Overwrite to replace it.", Error(block).Hint);
    }

    [Fact]
    public async Task Copy_with_overwrite_saves_the_old_content_for_undo()
    {
        _files.AddText(Path(@"docs\README.md"), "old");
        ISession session = await SessionAsync();
        _files.WriteText(Path("README.md"), "new");

        IBlock block = await RunAsync(session, "Copy README.md docs Overwrite");

        Assert.Equal(BlockState.Succeeded, block.State);
        Assert.Equal("new", _files.ReadText(Path(@"docs\README.md")));
        Assert.Equal(BlockState.Succeeded, (await RunAsync(session, "Undo")).State);
        Assert.Equal("old", _files.ReadText(Path(@"docs\README.md")));
    }

    [Fact]
    public async Task Copy_of_a_folder_copies_the_tree_and_skips_links()
    {
        _files.AddLink(Path(@"src\App\linked"));
        ISession session = await SessionAsync();

        IBlock block = await RunAsync(session, "Copy src docs");

        Assert.Equal(BlockState.Succeeded, block.State);
        Assert.True(_files.Exists(Path(@"docs\src\App\Program.cs")));
        Assert.True(_files.Exists(Path(@"docs\src\App\App.csproj")));
        Assert.False(_files.Exists(Path(@"docs\src\App\linked")));
        Assert.Contains(Items(block), i => i is MessageItem { Severity: Severity.Warning } m && m.Text.Contains("link", StringComparison.Ordinal));
        Assert.StartsWith("Copied 2 files", block.Summary, StringComparison.Ordinal);

        Assert.Equal(BlockState.Succeeded, (await RunAsync(session, "Undo")).State);
        Assert.False(_files.Exists(Path(@"docs\src")));
    }

    [Fact]
    public async Task Copy_of_a_folder_into_itself_fails()
    {
        ISession session = await SessionAsync();

        IBlock block = await RunAsync(session, @"Copy src src\App");

        Assert.Equal(BlockState.Failed, block.State);
        Assert.Equal("files.into-itself", Error(block).Code);
    }

    [Fact]
    public async Task Copy_in_preview_plans_and_changes_nothing()
    {
        ISession session = await SessionAsync();
        string before = _files.Snapshot();

        IBlock block = await RunAsync(session, "Copy README.md docs Preview");

        Assert.Equal(BlockState.Previewed, block.State);
        Assert.Equal(@"Would copy 1 file (9 bytes) to C:\src\app\docs", block.Summary);
        PlannedChange change = Assert.Single(block.Plan.Slice(0, 100).OfType<PlannedChange>());
        Assert.Equal(PlannedChangeKind.Create, change.Kind);
        Assert.Equal(Path(@"docs\README.md"), change.Target);
        Assert.Equal(before, _files.Snapshot());
        Assert.Empty(_host.Journal.Entries);
    }

    [Fact]
    public async Task Copy_stopped_halfway_keeps_the_finished_steps()
    {
        ISession session = await SessionAsync();
        var reached = new TaskCompletionSource();
        _files.BeforeWrite = async (path, ct) =>
        {
            if (path.EndsWith("Program.cs", StringComparison.Ordinal))
            {
                reached.TrySetResult();
                await Task.Delay(Timeout.Infinite, ct);
            }
        };

        IBlock block = await FixtureHost.StartAsync(_host, session, "Copy src docs", Token);
        await reached.Task.WaitAsync(TimeSpan.FromSeconds(10), Token);
        block.Stop();
        await block.Completion.WaitAsync(TimeSpan.FromSeconds(10), Token);
        _files.BeforeWrite = null;

        Assert.Equal(BlockState.Cancelled, block.State);
        Assert.True(_files.Exists(Path(@"docs\src\App\App.csproj")));
        Assert.Equal(3, _host.Journal.Find("app", block.Number)!.Steps.Count);
        Assert.Equal(BlockState.Succeeded, (await RunAsync(session, "Undo")).State);
        Assert.False(_files.Exists(Path(@"docs\src")));
    }

    [Fact]
    public async Task Move_into_a_folder_and_back()
    {
        ISession session = await SessionAsync();

        IBlock block = await RunAsync(session, "Move README.md docs");

        Assert.Equal(BlockState.Succeeded, block.State);
        Assert.Equal(@"Moved 1 item to C:\src\app\docs", block.Summary);
        Assert.True(_files.Exists(Path(@"docs\README.md")));
        Assert.False(_files.Exists(Path("README.md")));
        Assert.Equal(BlockState.Succeeded, (await RunAsync(session, "Undo")).State);
        Assert.True(_files.Exists(Path("README.md")));
        Assert.False(_files.Exists(Path(@"docs\README.md")));
    }

    [Fact]
    public async Task Move_to_a_new_name()
    {
        ISession session = await SessionAsync();

        Assert.Equal(BlockState.Succeeded, (await RunAsync(session, "Move README.md Notes.md")).State);

        Assert.True(_files.Exists(Path("Notes.md")));
        Assert.False(_files.Exists(Path("README.md")));
    }

    [Fact]
    public async Task Move_across_volumes_copies_and_deletes_and_undo_moves_back()
    {
        _files.AddFolder(@"D:\backup");
        ISession session = await SessionAsync();
        _files.WriteText(Path("README.md"), "hello");

        IBlock block = await RunAsync(session, @"Move README.md D:\backup");

        Assert.Equal(BlockState.Succeeded, block.State);
        Assert.Equal("hello", _files.ReadText(@"D:\backup\README.md"));
        Assert.False(_files.Exists(Path("README.md")));
        Assert.Equal(BlockState.Succeeded, (await RunAsync(session, "Undo")).State);
        Assert.Equal("hello", _files.ReadText(Path("README.md")));
        Assert.False(_files.Exists(@"D:\backup\README.md"));
    }

    [Fact]
    public async Task Move_of_several_items_goes_on_past_a_collision()
    {
        _files.AddEntries(_here, @"docs\README.md");
        ISession session = await SessionAsync();

        IBlock block = await RunAsync(session, "Move app.slnx README.md .gitignore docs");

        Assert.Equal(BlockState.Warnings, block.State);
        Assert.Equal("files.already-exists", Error(block).Code);
        Assert.True(_files.Exists(Path(@"docs\app.slnx")));
        Assert.True(_files.Exists(Path(@"docs\.gitignore")));
        Assert.True(_files.Exists(Path("README.md")));
        Assert.Equal(@"Moved 2 items to C:\src\app\docs; 1 skipped", block.Summary);
    }

    [Fact]
    public async Task Move_across_volumes_refuses_a_folder_that_holds_a_link()
    {
        _files.AddFolder(@"D:\target");
        _files.AddEntries(_here, @"docs\a.txt");
        _files.AddLink(Path(@"docs\link"));
        ISession session = await SessionAsync();

        IBlock block = await RunAsync(session, @"Move docs D:\target");

        Assert.Equal(BlockState.Failed, block.State);
        Assert.Contains("link", Error(block).Message, StringComparison.Ordinal);
        Assert.True(_files.Exists(Path(@"docs\link")));
        Assert.True(_files.Exists(Path(@"docs\a.txt")));
        Assert.False(_files.Exists(@"D:\target\docs"));
    }

    [Fact]
    public async Task Move_across_volumes_that_cant_remove_the_source_says_what_is_where()
    {
        _files.AddFolder(@"D:\target");
        _files.AddEntries(_here, @"docs\a.txt");
        ISession session = await SessionAsync();
        _files.BeforeWrite = (path, ct) => path is @"C:\src\app\docs" or @"C:\src\app\README.md"
            ? throw new IOException("The process cannot access the file.", unchecked((int)0x80070020))
            : ValueTask.CompletedTask;

        IBlock folder = await RunAsync(session, @"Move docs D:\target");
        IBlock file = await RunAsync(session, @"Move README.md D:\target");

        // A folder's copy is kept, since part of the source may be gone: both are there, and the error says so.
        Assert.Equal(BlockState.Failed, folder.State);
        Assert.Contains("both are there now", Error(folder).Message, StringComparison.Ordinal);
        Assert.Equal("files.in-use", Error(folder).Code);
        Assert.True(_files.Exists(@"D:\target\docs\a.txt"));
        Assert.True(_files.Exists(Path(@"docs\a.txt")));

        // A file is still whole, so its copy goes and nothing moved.
        Assert.Equal(BlockState.Failed, file.State);
        Assert.False(_files.Exists(@"D:\target\README.md"));
        Assert.True(_files.Exists(Path("README.md")));
    }

    [Fact]
    public async Task A_preview_line_started_in_run_mode_stays_a_preview()
    {
        ISession session = await SessionAsync();
        Interpretation interpretation = await FixtureHost.InterpretAsync(_host, session, "Delete docs Preview", Token);
        BoundCommand command = _host.Language.Bind(interpretation.Top!, session.CreateParseContext()).Command!;
        Assert.True(command.Preview);

        IBlock block = _host.Runner.Start(command, session, new InvocationInfo(Invoker.User, Provenance.BuiltIn, 0, RunMode.Run));
        await FixtureHost.CompleteAsync(block, answer: null, Token);

        Assert.Equal(BlockState.Previewed, block.State);
        Assert.Equal(0, _bin.Count);
        Assert.True(_files.Exists(Path("docs")));
    }

    [Fact]
    public async Task Rename_to_a_plain_name()
    {
        ISession session = await SessionAsync();

        IBlock block = await RunAsync(session, "Rename README.md Notes.md");

        Assert.Equal(BlockState.Succeeded, block.State);
        Assert.True(_files.Exists(Path("Notes.md")));
        Assert.False(_files.Exists(Path("README.md")));
    }

    [Fact]
    public async Task Rename_to_a_path_fails_with_the_move_hint()
    {
        ISession session = await SessionAsync();

        IBlock block = await RunAsync(session, @"Rename README.md docs\x.md");

        Assert.Equal(BlockState.Failed, block.State);
        ErrorItem error = Error(block);
        Assert.Equal("files.invalid-name", error.Code);
        Assert.Contains("Move", error.Hint, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Rename_to_an_existing_name_fails()
    {
        ISession session = await SessionAsync();

        IBlock block = await RunAsync(session, "Rename README.md app.slnx");

        Assert.Equal(BlockState.Failed, block.State);
        Assert.Equal("files.already-exists", Error(block).Code);
    }

    [Fact]
    public async Task Rename_of_case_only_goes_through_a_temporary_name_and_undoes()
    {
        ISession session = await SessionAsync();

        IBlock preview = await RunAsync(session, "Rename README.md readme.md Preview");
        Assert.Equal(Path("readme.md"), Assert.Single(preview.Plan.Slice(0, 10).OfType<PlannedChange>()).Detail);

        IBlock block = await RunAsync(session, "Rename README.md readme.md");

        Assert.Equal(BlockState.Succeeded, block.State);
        Assert.Equal("readme.md", _files.Entry(Path("README.md"))!.Name);
        Assert.Single(_files.Snapshot().Split('\n'), line => line.Contains("readme", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(BlockState.Succeeded, (await RunAsync(session, "Undo")).State);
        Assert.Equal("README.md", _files.Entry(Path("README.md"))!.Name);
    }

    [Fact]
    public async Task Delete_goes_to_the_recycle_bin_and_undo_restores_it()
    {
        ISession session = await SessionAsync();

        IBlock block = await RunAsync(session, "Delete docs");

        Assert.Equal(BlockState.Succeeded, block.State);
        Assert.Equal(Safety.Modifies, block.EffectiveSafety);
        Assert.False(_files.Exists(Path("docs")));
        Assert.Equal(1, _bin.Count);
        Assert.Equal("Deleted 1 item", block.Summary);
        Assert.Equal(BlockState.Succeeded, (await RunAsync(session, "Undo")).State);
        Assert.True(_files.Exists(Path("docs")));
        Assert.Equal(0, _bin.Count);
    }

    [Fact]
    public async Task Delete_of_several_items()
    {
        ISession session = await SessionAsync();

        IBlock block = await RunAsync(session, "Delete README.md app.slnx");

        Assert.Equal(BlockState.Succeeded, block.State);
        Assert.Equal("Deleted 2 items", block.Summary);
        Assert.Equal(2, _bin.Count);
        Assert.Equal(2, _host.Journal.Find("app", block.Number)!.Steps.Count);
    }

    [Fact]
    public async Task Delete_permanently_confirms_and_then_nothing_can_be_undone()
    {
        ISession session = await SessionAsync();
        Interpretation interpretation = await FixtureHost.InterpretAsync(_host, session, "Delete docs Permanently", Token);
        Assert.Equal(EnterAction.Confirm, interpretation.Enter);

        IBlock block = session.Start(interpretation.Top!, "Delete docs Permanently", Invoker.User);
        BlockPrompt prompt = await PromptAsync(block);

        Assert.Equal(BlockState.AwaitingApproval, block.State);
        Assert.Equal("Delete 1 item permanently? It can't be undone.", prompt.Question);
        Assert.Equal("Delete permanently", prompt.ConfirmLabel);
        Assert.Contains(block.Plan.Slice(0, 10), i => i is PlannedChange { Kind: PlannedChangeKind.Delete, Detail: "permanently" });
        Assert.True(_files.Exists(Path("docs")));
        prompt.Answer(true);
        await block.Completion.WaitAsync(TimeSpan.FromSeconds(10), Token);

        Assert.Equal(BlockState.Succeeded, block.State);
        Assert.False(_files.Exists(Path("docs")));
        Assert.Equal(0, _bin.Count);
        Assert.Null(_host.Journal.Find("app", block.Number));
        Assert.Equal("undo.nothing", Error(await RunAsync(session, "Undo")).Code);
    }

    [Fact]
    public async Task Delete_permanently_answered_no_changes_nothing()
    {
        ISession session = await SessionAsync();
        string before = _files.Snapshot();

        IBlock block = await FixtureHost.RunAsync(_host, session, "Delete docs Permanently", answer: false, Token);

        Assert.Equal(BlockState.Denied, block.State);
        Assert.Equal("Not run: you said no", block.Summary);
        Assert.Equal(before, _files.Snapshot());
    }

    [Fact]
    public async Task Delete_of_an_unrecyclable_item_confirms_and_is_reported_permanent()
    {
        _bin.NoBinRoots.Add(@"C:\");
        ISession session = await SessionAsync();
        Interpretation interpretation = await FixtureHost.InterpretAsync(_host, session, "Delete docs", Token);
        Assert.Equal(EnterAction.Run, interpretation.Enter);

        IBlock block = session.Start(interpretation.Top!, "Delete docs", Invoker.User);
        BlockPrompt prompt = await PromptAsync(block);

        Assert.Equal(Safety.Destructive, block.EffectiveSafety);
        Assert.Contains("permanent", Assert.Single(block.SafetyReasons), StringComparison.Ordinal);
        Assert.Equal("Delete 1 item permanently? It can't be undone.", prompt.Question);
        prompt.Answer(true);
        await block.Completion.WaitAsync(TimeSpan.FromSeconds(10), Token);

        Assert.Equal(BlockState.Succeeded, block.State);
        Assert.False(_files.Exists(Path("docs")));
        Assert.Contains(Items(block), i => i is MessageItem { Severity: Severity.Warning } m && m.Text.Contains("permanently", StringComparison.Ordinal));
        Assert.Equal("Deleted 1 item permanently", block.Summary);
    }

    [Fact]
    public async Task Delete_that_the_bin_does_not_keep_is_reported_permanent()
    {
        _bin.LoseRecords = true;
        ISession session = await SessionAsync();

        IBlock block = await RunAsync(session, "Delete docs");

        Assert.Equal(BlockState.Succeeded, block.State);
        Assert.False(_files.Exists(Path("docs")));
        MessageItem warning = Assert.Single(Items(block).OfType<MessageItem>());
        Assert.Equal(Severity.Warning, warning.Severity);
        Assert.Equal(@"C:\src\app\docs: deleted permanently: can't be undone", warning.Text);
        Assert.Equal("Deleted 1 item permanently", block.Summary);
        Assert.Null(_host.Journal.Find("app", block.Number));
    }

    [Fact]
    public async Task Delete_of_a_folder_with_an_unreadable_folder_inside_still_runs()
    {
        _files.AddEntries(_here, @"docs\private\", @"docs\private\a.txt");
        _files.BeforeList = (path, ct) => path.EndsWith(@"\private", StringComparison.OrdinalIgnoreCase)
            ? throw new UnauthorizedAccessException("Access to the path is denied.")
            : ValueTask.CompletedTask;
        ISession session = await SessionAsync();

        IBlock block = await RunAsync(session, "Delete docs");

        Assert.Equal(BlockState.Succeeded, block.State);
        Assert.False(_files.Exists(Path("docs")));
        Assert.Equal(1, _bin.Count);
    }

    [Fact]
    public async Task Undo_of_a_copy_the_bin_does_not_keep_is_reported()
    {
        ISession session = await SessionAsync();
        Assert.Equal(BlockState.Succeeded, (await RunAsync(session, "Copy README.md docs")).State);
        _bin.LoseRecords = true;

        IBlock undo = await RunAsync(session, "Undo");

        // Never a permanent delete hidden inside an undo (D-083 item 11).
        Assert.Equal(BlockState.Warnings, undo.State);
        Assert.Contains("deleted permanently", Error(undo).Hint, StringComparison.Ordinal);
        Assert.False(_files.Exists(Path(@"docs\README.md")));
    }

    [Theory]
    [InlineData("rm -rf docs")]
    [InlineData("rm -r -f docs")]
    [InlineData("del /s /q docs")]
    public async Task Rm_reaches_delete_and_never_permanently(string line)
    {
        ISession session = await SessionAsync();

        Interpretation interpretation = await FixtureHost.InterpretAsync(_host, session, line, Token);

        Assert.Equal("files.delete", interpretation.Top!.Form.Id);
        Assert.Null(interpretation.Top.Form.Options.FirstOrDefault(o => o.Key == "Permanently").Key);
        Assert.Equal(Safety.Modifies, interpretation.Top.Safety);
    }

    [Fact]
    public async Task Create_folder_with_missing_parents_and_undo()
    {
        ISession session = await SessionAsync();

        IBlock block = await RunAsync(session, @"Create folder a\b\c");

        Assert.Equal(BlockState.Succeeded, block.State);
        Assert.Equal(@"Created C:\src\app\a\b\c and 2 parent folders", block.Summary);
        Assert.True(_files.Exists(Path(@"a\b\c")));
        Assert.Equal(BlockState.Succeeded, (await RunAsync(session, "Undo")).State);
        Assert.False(_files.Exists(Path("a")));
    }

    [Fact]
    public async Task Create_folder_that_exists_fails()
    {
        ISession session = await SessionAsync();

        IBlock block = await RunAsync(session, "mkdir docs");

        Assert.Equal(BlockState.Failed, block.State);
        Assert.Equal("files.already-exists", Error(block).Code);
    }

    [Fact]
    public async Task Undo_of_create_folder_removes_only_empty_folders()
    {
        ISession session = await SessionAsync();
        await RunAsync(session, "Create folder assets");
        _files.AddFile(Path(@"assets\logo.png"), 10);

        IBlock undo = await RunAsync(session, "Undo");

        Assert.Equal(BlockState.Warnings, undo.State);
        Assert.Equal("undo.precondition", Error(undo).Code);
        Assert.True(_files.Exists(Path(@"assets\logo.png")));
        Assert.Contains("0 of 1 step; 1 skipped", undo.Summary, StringComparison.Ordinal);
    }

    private static string Path(string relative) => _here + @"\" + relative;

    private static IReadOnlyList<object> Items(IBlock block) => block.Items.Slice(0, int.MaxValue);

    private static ErrorItem Error(IBlock block) => Assert.Single(Items(block).OfType<ErrorItem>());

    private static async Task<BlockPrompt> PromptAsync(IBlock block)
    {
        DateTime end = DateTime.UtcNow.AddSeconds(10);
        while (block.Prompt is null)
        {
            Assert.True(DateTime.UtcNow < end, "No prompt.");
            await Task.Delay(5, Token);
        }

        return block.Prompt;
    }

    private Task<ISession> SessionAsync() => FixtureHost.SessionAsync(_host, cancellationToken: Token);

    private Task<IBlock> RunAsync(ISession session, string line) => FixtureHost.RunAsync(_host, session, line, Token);
}
