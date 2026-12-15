using XTerminal.Core.Engine;
using XTerminal.Core.Language;
using XTerminal.Core.Processes;
using XTerminal.Core.Tests.Fakes;
using XTerminal.Extensibility;
using XTerminal.Modules.Tests.Fixtures;

namespace XTerminal.Modules.Tests;

/// <summary><c>Run</c>, <c>Find program</c> and <c>Stop</c> through the fake launcher (build plan 7.5, 7.7).</summary>
public sealed class RunTests : IDisposable
{
    private readonly InMemoryFileSystem _files = FixtureHost.Files();
    private readonly FakeProcessLauncher _launcher = FixtureHost.Launcher();
    private readonly CommandHost _host;

    public RunTests() => _host = FixtureHost.Build(_files, launcher: _launcher);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public void Dispose() => _host.Dispose();

    private static List<string> TextLines(IBlock block) =>
        [.. block.Items.Slice(0, int.MaxValue).OfType<TextOutput>().SelectMany(t => t.Lines).Select(l => l.Text)];

    private static ErrorItem Error(IBlock block) => Assert.Single(block.Items.Slice(0, int.MaxValue).OfType<ErrorItem>());

    private static async Task UntilAsync(Func<bool> condition)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(Token);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));
        while (!condition())
        {
            await Task.Delay(2, timeout.Token);
        }
    }

    [Fact]
    public async Task Run_runs_and_reports()
    {
        ISession session = await FixtureHost.SessionAsync(_host, cancellationToken: Token);

        IBlock block = await FixtureHost.RunAsync(_host, session, "Run git status", Token);

        Assert.Equal(BlockState.Succeeded, block.State);
        Assert.StartsWith("Exit code 0 · ", block.Summary, StringComparison.Ordinal);
        Assert.Equal(["On branch main", "nothing to commit, working tree clean"], TextLines(block));
        LaunchRequest request = Assert.Single(_launcher.Requests);
        Assert.Equal(@"C:\Tools\git.exe", request.FileName);
        Assert.Equal(["status"], request.ArgumentList);
        Assert.Equal(FixtureHost.Here, request.WorkingFolder);
    }

    [Fact]
    public async Task A_failing_exit_code_fails_the_block()
    {
        _launcher.On("git", "fatal: not a git repository\n", exitCode: 128);
        ISession session = await FixtureHost.SessionAsync(_host, cancellationToken: Token);

        IBlock block = await FixtureHost.RunAsync(_host, session, "Run git status", Token);

        Assert.Equal(BlockState.Failed, block.State);
        Assert.Equal("Exit code 128", Error(block).Message);
        Assert.Equal(["fatal: not a git repository"], TextLines(block));
    }

    [Fact]
    public async Task A_crash_shows_its_status_code_in_hex()
    {
        _launcher.On("git", string.Empty, exitCode: unchecked((int)0xC0000005));
        ISession session = await FixtureHost.SessionAsync(_host, cancellationToken: Token);

        IBlock block = await FixtureHost.RunAsync(_host, session, "Run git status", Token);

        Assert.Equal(BlockState.Failed, block.State);
        Assert.Equal("Exit code 0xC0000005: Crashed (access violation)", Error(block).Message);
    }

    [Theory]
    [InlineData(1, BlockState.Succeeded, "Files copied · exit code 1 · ")]
    [InlineData(5, BlockState.Succeeded, "Exit code 5 · ")]
    [InlineData(8, BlockState.Failed, null)]
    public async Task Robocopy_exit_codes_have_meanings(int code, BlockState state, string? summary)
    {
        _launcher.On("robocopy", string.Empty, code);
        ISession session = await FixtureHost.SessionAsync(_host, cancellationToken: Token);

        IBlock block = await FixtureHost.RunAsync(_host, session, @"Run robocopy src C:\backup", Token);

        Assert.Equal(state, block.State);
        if (summary is not null)
        {
            Assert.StartsWith(summary, block.Summary, StringComparison.Ordinal);
        }

        if (code == 5)
        {
            Assert.Contains(block.Items.Slice(0, int.MaxValue).OfType<MessageItem>(), m => m.Text == "Mismatches found (exit code 5)");
        }

        if (code == 8)
        {
            Assert.Equal("Exit code 8: Some copies failed", Error(block).Message);
        }
    }

    [Fact]
    public async Task A_stopped_run_is_cancelled()
    {
        ISession session = await FixtureHost.SessionAsync(_host, cancellationToken: Token);

        IBlock block = await FixtureHost.StartRunningAsync(_host, session, "Run dotnet watch", Token);
        await UntilAsync(() => block.Text.Snapshot().Lines.Count == 1);
        block.Stop();
        await block.Completion.WaitAsync(TimeSpan.FromSeconds(10), Token);

        Assert.Equal(BlockState.Cancelled, block.State);
        Assert.StartsWith("Stopped by Ctrl+C after ", block.Summary, StringComparison.Ordinal);
        Assert.Equal(["dotnet watch 🔥 Started"], TextLines(block));
    }

    [Fact]
    public async Task In_a_separate_window_is_not_yet()
    {
        ISession session = await FixtureHost.SessionAsync(_host, cancellationToken: Token);

        IBlock block = await FixtureHost.RunAsync(_host, session, "Run git log InSeparateWindow", Token);

        Assert.Equal(BlockState.Failed, block.State);
        Assert.Equal("core.not-yet", Error(block).Code);
        Assert.Empty(_launcher.Requests);
    }

    [Fact]
    public async Task A_missing_program_names_the_one_in_here()
    {
        _files.AddEntries(FixtureHost.Here, "build.cmd");
        ISession session = await FixtureHost.SessionAsync(_host, cancellationToken: Token);

        IBlock missing = await FixtureHost.RunAsync(_host, session, @"Run .\missing.cmd", Token);
        IBlock word = await FixtureHost.RunAsync(_host, session, "Run build", Token);

        Assert.Equal("core.program-not-found", Error(missing).Code);
        ErrorItem error = Error(word);
        Assert.Equal("core.program-not-found", error.Code);
        Assert.Equal("build isn't on PATH.", error.Message);
        Assert.Equal([@"Run .\build.cmd"], error.Suggestions);
    }

    [Fact]
    public async Task A_bare_program_on_a_cold_cache_opens_the_chooser()
    {
        // While PATH is still being listed, the program reading is Unknown: Enter never guesses, it opens the chooser, and
        // the line reads as the program once the listing ends (§4.2).
        InMemoryFileSystem files = FixtureHost.Files();
        var listed = new TaskCompletionSource();
        files.BeforeList = (path, ct) => path.StartsWith(@"C:\Tools", StringComparison.OrdinalIgnoreCase) ? new ValueTask(listed.Task.WaitAsync(ct)) : default;
        using CommandHost host = FixtureHost.Build(files, launcher: _launcher);
        ISession session = host.CreateSession("app", FixtureHost.Here);

        Interpretation cold = host.Language.Interpret("git status", session.CreateParseContext());
        listed.SetResult();
        await session.Ready.WaitAsync(TimeSpan.FromSeconds(10), Token);
        Interpretation warm = host.Language.Interpret("git status", session.CreateParseContext());

        Assert.Equal(EnterAction.Chooser, cold.Enter);
        Assert.Equal(EnterAction.Run, warm.Enter);
        Assert.Equal("core.run-program", warm.Top!.Form.Id);
    }

    [Fact]
    public async Task Bare_program_runs_with_the_arrow()
    {
        ISession session = await FixtureHost.SessionAsync(_host, cancellationToken: Token);

        Interpretation git = await FixtureHost.InterpretAsync(_host, session, "git status", Token);
        Interpretation dotnet = await FixtureHost.InterpretAsync(_host, session, "dotnet build", Token);

        Assert.Equal(EnterAction.Run, git.Enter);
        Assert.Equal("core.run-program", git.Top!.Form.Id);
        Assert.Contains(git.Strip, s => s.Contains("git status → Run git status", StringComparison.Ordinal));
        Assert.Equal("core.run-program", dotnet.Top!.Form.Id);
        IBlock block = session.Start(git.Top, "git status", Invoker.User);
        await block.Completion.WaitAsync(TimeSpan.FromSeconds(10), Token);
        Assert.Equal(BlockState.Succeeded, block.State);
        Assert.Equal("Run git status", block.CanonicalText);
    }

    [Fact]
    public async Task Bare_run_needs_a_program()
    {
        ISession session = await FixtureHost.SessionAsync(_host, cancellationToken: Token);

        Interpretation run = await FixtureHost.InterpretAsync(_host, session, "Run", Token);
        IBlock project = await FixtureHost.RunAsync(_host, session, "Run project app", Token);

        Assert.NotEqual(EnterAction.Run, run.Enter);
        Assert.Contains(run.Diagnostics, d => d.Code == "MissingArgument" && d.Message == "Run needs Program.");

        // With no project.run-project until M2, `project` reads as a program word, and the run says it isn't on PATH.
        Assert.Equal("core.run-program", project.Command.Descriptor.Id);
        Assert.Equal("project isn't on PATH.", Error(project).Message);
        Assert.Empty(_launcher.Requests);
    }

    [Fact]
    public async Task Find_program_lists_matches()
    {
        _files.AddEntries(@"C:\Windows\System32", "git.exe");
        ISession session = await FixtureHost.SessionAsync(_host, cancellationToken: Token);

        IBlock one = await FixtureHost.RunAsync(_host, session, "Find program dotnet", Token);
        IBlock two = await FixtureHost.RunAsync(_host, session, "Find program git", Token);
        IBlock none = await FixtureHost.RunAsync(_host, session, "Find program node", Token);
        Interpretation where = await FixtureHost.InterpretAsync(_host, session, "where git", Token);
        Interpretation gcm = await FixtureHost.InterpretAsync(_host, session, "gcm git", Token);

        Assert.Equal([@"C:\Tools\dotnet.exe"], one.Items.Slice(0, int.MaxValue).OfType<FileEntry>().Select(e => e.FullPath));
        Assert.Equal(@"dotnet runs C:\Tools\dotnet.exe", one.Summary);
        Assert.Equal([@"C:\Tools\git.exe", @"C:\Windows\System32\git.exe"], two.Items.Slice(0, int.MaxValue).OfType<FileEntry>().Select(e => e.FullPath));
        Assert.Equal(@"git runs C:\Tools\git.exe (2 on PATH)", two.Summary);
        Assert.Equal("core.program-not-found", Error(none).Code);
        Assert.Empty(_launcher.Requests);
        Assert.Equal("core.find-program", where.Top!.Form.Id);
        Assert.Contains(where.Strip, s => s.Contains("where git → Find program git", StringComparison.Ordinal));
        Assert.Equal("core.find-program", gcm.Top!.Form.Id);
    }

    [Fact]
    public async Task Stop_commands()
    {
        ISession session = await FixtureHost.SessionAsync(_host, cancellationToken: Token);
        IBlock ended = await FixtureHost.RunAsync(_host, session, "List", Token);
        IBlock first = await FixtureHost.StartRunningAsync(_host, session, "Run dotnet watch", Token);
        IBlock second = await FixtureHost.StartRunningAsync(_host, session, "Run dotnet watch run", Token);

        IBlock which = await FixtureHost.RunAsync(_host, session, "Stop", Token);
        ErrorItem stopWhich = Error(which);
        Assert.Equal("console.stop-which", stopWhich.Code);
        Assert.Equal($"Stop needs a block: `Stop #{second.Number}` (Run dotnet watch run), `Stop #{first.Number}` (Run dotnet watch) or `Stop All`",
            stopWhich.Message);

        IBlock notRunning = await FixtureHost.RunAsync(_host, session, $"Stop #{ended.Number}", Token);
        Assert.Equal("console.not-running", Error(notRunning).Code);
        Interpretation noBlock = await FixtureHost.InterpretAsync(_host, session, "Stop #99", Token);
        Assert.NotEqual(EnterAction.Run, noBlock.Enter);
        Assert.Contains("There is no block #99.", noBlock.Strip);

        // A range or another Console's block binds, but Stop takes one block of this Console: a plain error, not a crash.
        foreach (string line in new[] { $"Stop #{first.Number}-#{second.Number}", $"Stop Logs#{first.Number}" })
        {
            IBlock refused = await FixtureHost.RunAsync(_host, session, line, Token);
            Assert.Equal(BlockState.Failed, refused.State);
            Assert.Equal("console.no-block", Error(refused).Code);
        }

        Assert.Equal(BlockState.Running, first.State);
        IBlock stopOne = await FixtureHost.RunAsync(_host, session, $"Stop #{first.Number}", Token);
        Assert.Equal(BlockState.Succeeded, stopOne.State);
        Assert.StartsWith($"Stopped #{first.Number} Run dotnet watch: Stopped by Ctrl+C after ", stopOne.Summary, StringComparison.Ordinal);
        Assert.Equal(BlockState.Cancelled, first.State);

        IBlock third = await FixtureHost.StartRunningAsync(_host, session, "Run dotnet watch test", Token);
        IBlock all = await FixtureHost.RunAsync(_host, session, "Stop All", Token);
        Assert.Equal(BlockState.Succeeded, all.State);
        Assert.Equal("Stopped 2 blocks", all.Summary);
        Assert.Equal(BlockState.Cancelled, second.State);
        Assert.Equal(BlockState.Cancelled, third.State);

        IBlock nothing = await FixtureHost.RunAsync(_host, session, "Stop All", Token);
        Assert.Equal("Nothing is running", nothing.Summary);
    }

    [Fact]
    public async Task Stop_preview_plans_the_press()
    {
        ISession session = await FixtureHost.SessionAsync(_host, cancellationToken: Token);
        IBlock watch = await FixtureHost.StartRunningAsync(_host, session, "Run dotnet watch", Token);

        IBlock preview = _host.Runner.Start(await BindAsync(session, $"Stop #{watch.Number}"), session,
            new InvocationInfo(Invoker.User, Provenance.Core, 0, RunMode.Preview));
        await preview.Completion.WaitAsync(TimeSpan.FromSeconds(10), Token);

        PlannedChange change = Assert.Single(preview.Plan.Slice(0, int.MaxValue).OfType<PlannedChange>());
        Assert.Equal(PlannedChangeKind.Stop, change.Kind);
        Assert.Equal($"#{watch.Number} Run dotnet watch", change.Target);
        Assert.Equal("Ctrl+C, then force-stop after 3 s", change.Detail);
        Assert.Equal(BlockState.Running, watch.State);
        await session.StopAllAsync(Token);
    }

    [Fact]
    public async Task Only_core_commands_get_the_blocks()
    {
        using CommandHost host = FixtureHost.Builder(_files, new FakeRecycleBin(_files)).AddModule(new BlocksProbeModule(), Provenance.Plugin).Build();
        ISession session = await FixtureHost.SessionAsync(host, cancellationToken: Token);

        IBlock probe = await FixtureHost.RunAsync(host, session, "Show blocks", Token);

        Assert.Equal("no blocks", probe.Summary);
    }

    private async Task<BoundCommand> BindAsync(ISession session, string line)
    {
        Interpretation interpretation = await FixtureHost.InterpretAsync(_host, session, line, Token);
        BindResult result = _host.Language.Bind(interpretation.Top!, session.CreateParseContext());
        Assert.True(result.Succeeded, line);
        return result.Command!;
    }
}

/// <summary>A plugin command that says whether it got the Console's blocks.</summary>
[Command("Show", Kind = "blocks", Id = "probe.show-blocks", Summary = "Says whether it can see the blocks.", Safety = Safety.ReadOnly)]
[Example("Show blocks", "Says whether it can see the blocks.")]
public sealed class ShowBlocksProbe : ICommand
{
    /// <inheritdoc/>
    public ValueTask RunAsync(CommandContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        context.Out.Summary(context.Blocks is null ? "no blocks" : "blocks");
        return ValueTask.CompletedTask;
    }
}

/// <summary>The probe as a module.</summary>
internal sealed class BlocksProbeModule : IModule
{
    public ModuleInfo Info { get; } = new("probe", "1.0");

    public void Register(IModuleBuilder builder) => builder.AddCommands(typeof(ShowBlocksProbe));
}
