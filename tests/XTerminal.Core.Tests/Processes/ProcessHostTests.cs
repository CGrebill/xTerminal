using System.Text;
using XTerminal.Core.Data;
using XTerminal.Core.Engine;
using XTerminal.Core.Language;
using XTerminal.Core.Processes;
using XTerminal.Core.Tests.Engine;
using XTerminal.Core.Tests.Fakes;
using XTerminal.Extensibility;

namespace XTerminal.Core.Tests.Processes;

public sealed class ProcessHostTests : IDisposable
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    private readonly FakeProcessLauncher _launcher = new();
    private readonly List<CommandHost> _hosts = [];
    private readonly string _data = Path.Combine(Path.GetTempPath(), "xt-data-" + Guid.NewGuid().ToString("N"));

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        foreach (CommandHost host in _hosts)
        {
            host.Dispose();
        }

        if (Directory.Exists(_data))
        {
            Directory.Delete(_data, recursive: true);
        }
    }

    private static InMemoryFileSystem Files() => EngineHost.Files()
        .AddEntries(@"C:\Tools", "git.exe", "npm.cmd", "echo.exe", "dotnet.exe")
        .AddEntries(@"C:\Windows\System32", "cmd.exe")
        .AddEntries(EngineHost.Here, "build.cmd");

    private CommandHost Build(ProcessSettings? settings = null, bool data = false, TimeProvider? time = null, InMemoryFileSystem? files = null)
    {
        CommandHostBuilder builder = EngineHost.Builder(files ?? Files(), new ProcessTestModule())
            .UseEnvironment(new Dictionary<string, string>
            {
                ["PATH"] = @"C:\Tools;C:\Windows\System32",
                ["PATHEXT"] = ".COM;.EXE;.BAT;.CMD",
                ["SystemRoot"] = @"C:\Windows",
                ["USERPROFILE"] = @"C:\Users\demo",
                ["SPACED"] = @"C:\Program Files\x",
            })
            .UseProcessLauncher(_launcher);
        if (settings is not null)
        {
            builder.UseProcessSettings(settings);
        }

        if (data)
        {
            builder.UseDataFolder(new DataFolder(_data));
        }

        if (time is not null)
        {
            builder.UseTimeProvider(time);
        }

        CommandHost host = builder.Build();
        _hosts.Add(host);
        return host;
    }

    private static async Task<IBlock> RunAsync(CommandHost host, ISession session, string line)
    {
        IBlock block = await EngineHost.StartAsync(host, session, line);
        await block.Completion.WaitAsync(Timeout, Token);
        return block;
    }

    private static async Task UntilAsync(Func<bool> condition)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(Token);
        timeout.CancelAfter(Timeout);
        while (!condition())
        {
            await Task.Delay(2, timeout.Token);
        }
    }

    private static List<string> TextLines(IBlock block) =>
        [.. block.Items.Slice(0, int.MaxValue).OfType<TextOutput>().SelectMany(t => t.Lines).Select(l => l.Text)];

    [Fact]
    public async Task A_run_shows_its_output_as_segments_and_ends_with_its_exit()
    {
        _launcher.On("git", "On branch main\r\nnothing to commit\r\n");
        CommandHost host = Build();
        ISession session = await EngineHost.SessionAsync(host);

        IBlock block = await RunAsync(host, session, "Run git status");

        Assert.Equal(BlockState.Succeeded, block.State);
        Assert.Equal("exit 0", block.Summary);
        Assert.Equal(["On branch main", "nothing to commit"], TextLines(block));
        Assert.Equal(0, block.Text.LineCount - 2);
        Assert.Equal(StopAction.None, block.NextStopAction);
    }

    [Fact]
    public async Task Launch_request()
    {
        CommandHost host = Build();
        ISession session = await EngineHost.SessionAsync(host);

        await RunAsync(host, session, @"Run git log ""a b""");
        await RunAsync(host, session, @"Run npm install ""is-number@^7""");

        LaunchRequest git = _launcher.Requests[0];
        Assert.Equal(@"C:\Tools\git.exe", git.FileName);
        Assert.Equal(["log", "a b"], git.ArgumentList);
        Assert.Null(git.RawArguments);
        Assert.Equal(EngineHost.Here, git.WorkingFolder);
        Assert.Equal("1", git.Environment["NO_COLOR"]);
        Assert.Equal(@"C:\Users\demo", git.Environment["USERPROFILE"]);
        LaunchRequest npm = _launcher.Requests[1];
        Assert.Equal(@"C:\Windows\System32\cmd.exe", npm.FileName);
        Assert.Equal("/e:ON /v:OFF /d /c \"\"C:\\Tools\\npm.cmd\" install \"is-number@^7\"\"", npm.RawArguments);
    }

    [Theory]
    [InlineData(2, "core.program-not-found")]
    [InlineData(5, "core.access-denied")]
    [InlineData(193, "core.not-a-program")]
    [InlineData(11, "core.not-a-program")]
    [InlineData(191, "core.not-a-program")]
    [InlineData(216, "core.not-a-program")]
    [InlineData(740, "core.needs-elevation")]
    [InlineData(1450, "core.launch-failed")]
    public async Task A_launch_exception_becomes_its_error_code(int win32Error, string code)
    {
        _launcher.Failure = new ProcessLaunchException(win32Error, "failed");
        CommandHost host = Build();
        ISession session = await EngineHost.SessionAsync(host);

        IBlock block = await RunAsync(host, session, "Run git status");

        Assert.Equal(BlockState.Failed, block.State);
        Assert.Equal(code, Assert.Single(block.Items.Slice(0, int.MaxValue).OfType<ErrorItem>()).Code);
    }

    [Fact]
    public async Task Without_a_launcher_running_programs_is_unavailable()
    {
        CommandHost host = EngineHost.Builder(Files(), new ProcessTestModule())
            .UseEnvironment(new Dictionary<string, string> { ["PATH"] = @"C:\Tools" }).Build();
        _hosts.Add(host);
        ISession session = await EngineHost.SessionAsync(host);

        IBlock block = await RunAsync(host, session, "Run git status");

        Assert.Equal("core.processes-unavailable", Assert.Single(block.Items.Slice(0, int.MaxValue).OfType<ErrorItem>()).Code);
    }

    [Fact]
    public async Task Run_preview_is_an_invocation_preview()
    {
        CommandHost host = Build();
        ISession session = await EngineHost.SessionAsync(host);

        PlannedChange first = await PreviewAsync(host, session, "Run git log --oneline");
        PlannedChange second = await PreviewAsync(host, session, "Run git log --stat");

        Assert.Equal(PlannedChangeKind.Run, first.Kind);
        Assert.Equal(@"C:\Tools\git.exe", first.Target);
        Assert.Equal(@"git.exe log --oneline in C:\src\app · sets NO_COLOR", first.Detail);
        Assert.NotEqual(first.Detail, second.Detail);
        Assert.Empty(_launcher.Requests);
    }

    private static async Task<PlannedChange> PreviewAsync(CommandHost host, ISession session, string line)
    {
        BoundCommand command = await EngineHost.BindAsync(host, session, line);
        IBlock block = host.Runner.Start(command, session, new InvocationInfo(Invoker.User, Provenance.Core, 0, RunMode.Preview));
        await block.Completion.WaitAsync(Timeout, Token);
        return Assert.Single(block.Plan.Slice(0, int.MaxValue).OfType<PlannedChange>());
    }

    [Fact]
    public async Task A_changing_command_cannot_start_a_program_in_a_preview()
    {
        _launcher.On("git", "git version 2.47.1\n");
        CommandHost host = Build();
        ISession session = await EngineHost.SessionAsync(host);

        BoundCommand tap = await EngineHost.BindAsync(host, session, "Tap git");
        IBlock preview = host.Runner.Start(tap, session, new InvocationInfo(Invoker.User, Provenance.Core, 0, RunMode.Preview));
        await preview.Completion.WaitAsync(Timeout, Token);
        BoundCommand read = await EngineHost.BindAsync(host, session, "Read git");
        IBlock readPreview = host.Runner.Start(read, session, new InvocationInfo(Invoker.User, Provenance.Core, 0, RunMode.Preview));
        await readPreview.Completion.WaitAsync(Timeout, Token);

        // Starting it would run the program before it is approved; a ReadOnly command may (it changes nothing).
        Assert.Equal("core.preview-run", Assert.Single(preview.Items.Slice(0, int.MaxValue).OfType<ErrorItem>()).Code);
        Assert.Equal(BlockState.Previewed, readPreview.State);
        Assert.Single(_launcher.Requests);
    }

    [Fact]
    public async Task An_encoding_with_wide_line_ends_is_refused_before_anything_starts()
    {
        CommandHost host = Build();
        ISession session = await EngineHost.SessionAsync(host);
        var block = (Block)await EngineHost.StartAsync(host, session, "Wait");
        var runner = new ProcessRunner(host.Processes, block, session.Name, new Dictionary<string, string> { ["PATH"] = @"C:\Tools", ["PATHEXT"] = ".EXE" },
            RunMode.Run, Safety.Modifies);

        foreach (Encoding encoding in new Encoding[] { Encoding.Unicode, Encoding.BigEndianUnicode, Encoding.UTF32 })
        {
            var spec = new ProcessSpec("git", [], EngineHost.Here, Encoding: encoding);
            CommandException run = await Assert.ThrowsAsync<CommandException>(async () => await runner.RunChangingAsync(spec, null, null, Token));
            CommandException captured = Assert.Throws<CommandException>(() => runner.StartCaptured(spec, Token));
            Assert.Equal("core.unsupported-encoding", run.Code);
            Assert.Equal("core.unsupported-encoding", captured.Code);
        }

        Assert.Empty(_launcher.Requests);
        block.Stop();
        await block.Completion.WaitAsync(Timeout, Token);
    }

    [Fact]
    public async Task Reading_the_stoppable_blocks_while_a_program_writes_never_deadlocks()
    {
        // The reader thread holds the run's lock while it adds output under the block's; reading the blocks for Stop
        // must not take them the other way round.
        _launcher.On("git", async p =>
        {
            while (!p.Interrupted.IsCompleted)
            {
                p.Out("line of output\r\n");
                await Task.Yield();
            }

            p.Exit(0);
        });
        CommandHost host = Build();
        ISession session = await EngineHost.SessionAsync(host);
        IBlock block = await EngineHost.StartAsync(host, session, "Run git log");
        await _launcher.WaitForAsync("git", Token);
        IBlockControl control = ((Session)session).ControlFor(0);

        Task poll = Task.Factory.StartNew(() =>
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            while (clock.Elapsed < TimeSpan.FromSeconds(0.5))
            {
                _ = control.Stoppable.Count;
                _ = control.Find(block.Number);
            }
        }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
        Task first = await Task.WhenAny(poll, Task.Delay(Timeout, Token));

        Assert.Same(poll, first);
        block.Stop();
        await block.Completion.WaitAsync(Timeout, Token);
    }

    [Fact]
    public async Task Percent_expansion_in_run_arguments()
    {
        CommandHost host = Build();
        ISession session = await EngineHost.SessionAsync(host);

        IBlock expanded = await RunAsync(host, session, "Run echo %USERPROFILE%");
        await RunAsync(host, session, @"Run echo ""%USERPROFILE%""");
        await RunAsync(host, session, "Run echo %NOPE% x%USERPROFILE%y");
        await RunAsync(host, session, "Run echo %SPACED%");

        Assert.Equal([@"C:\Users\demo"], _launcher.Requests[0].ArgumentList);
        Assert.Equal(["%USERPROFILE%"], _launcher.Requests[1].ArgumentList);
        Assert.Equal(["%NOPE%", @"xC:\Users\demoy"], _launcher.Requests[2].ArgumentList);
        Assert.Equal([@"C:\Program Files\x"], _launcher.Requests[3].ArgumentList);
        Assert.Equal(@"Run echo C:\Users\demo", expanded.CanonicalText);
        Interpretation chips = await EngineHost.InterpretAsync(host, session, "Run echo %USERPROFILE%");
        Assert.Contains(chips.Strip, s => s.Contains(@"C:\Users\demo", StringComparison.Ordinal));
        Assert.DoesNotContain(chips.Strip, s => s.Contains("%USERPROFILE%", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Env_syntax_keeps_its_warning()
    {
        CommandHost host = Build();
        ISession session = await EngineHost.SessionAsync(host);

        Interpretation interpretation = await EngineHost.InterpretAsync(host, session, "Run echo $env:USERPROFILE");

        Assert.Contains(interpretation.Diagnostics, d => d.Code == "LiteralEnvSyntax");
    }

    [Fact]
    public async Task Stop_on_a_running_program_presses_the_ladder_and_ends_cancelled()
    {
        _launcher.OnUntilStopped("dotnet", "Watching");
        CommandHost host = Build();
        ISession session = await EngineHost.SessionAsync(host);

        IBlock block = await EngineHost.StartAsync(host, session, "Run dotnet watch");
        FakeProcess process = await _launcher.WaitForAsync("dotnet", Token);
        await UntilAsync(() => block.Text.Snapshot().Lines.Count == 1);
        Assert.Equal(StopAction.Interrupt, block.NextStopAction);
        Assert.Same(block, session.InputStopTarget);

        block.Stop();
        await block.Completion.WaitAsync(Timeout, Token);

        Assert.Equal(1, process.Interrupts);
        Assert.Equal(BlockState.Cancelled, block.State);
        Assert.StartsWith("Stopped by Ctrl+C after", block.Summary, StringComparison.Ordinal);
        Assert.Null(session.InputStopTarget);
    }

    [Fact]
    public async Task Input_stop_target()
    {
        _launcher.OnUntilStopped("dotnet");
        _launcher.On("git", p =>
        {
            p.PipesHeldAfterExit = true;
            p.Linger(new LingeringProcess(9, "git-credential.exe"));
            p.Exit(0);
            return Task.CompletedTask;
        });
        CommandHost host = Build(ProcessSettings.Default with { Drain = TimeSpan.FromMilliseconds(10) });
        ISession session = await EngineHost.SessionAsync(host);

        IBlock watch = await EngineHost.StartAsync(host, session, "Run dotnet watch");
        IBlock fetch = await RunAsync(host, session, "Run git fetch");
        Assert.Equal(StopAction.EndLingering, fetch.NextStopAction);
        Assert.Same(fetch, session.InputStopTarget);

        // An action block isn't from the input.
        BoundCommand wait = await EngineHost.BindAsync(host, session, "Wait");
        IBlock action = host.Runner.Start(wait, session, new InvocationInfo(Invoker.Action, Provenance.Core, 0, RunMode.Run));
        Assert.Same(fetch, session.InputStopTarget);

        fetch.Stop();
        await UntilAsync(() => fetch.NextStopAction == StopAction.None);
        Assert.Same(watch, session.InputStopTarget);

        await session.StopAllAsync(Token);

        Assert.Equal(BlockState.Cancelled, watch.State);
        Assert.Equal(BlockState.Cancelled, action.State);
        Assert.Null(session.InputStopTarget);
    }

    [Fact]
    public async Task Stop_without_a_process()
    {
        CommandHost host = Build();
        ISession session = await EngineHost.SessionAsync(host);

        IBlock wait = await EngineHost.StartAsync(host, session, "Wait");
        await UntilAsync(() => wait.State == BlockState.Running);
        Assert.Equal(StopAction.Interrupt, wait.NextStopAction);
        wait.Stop();
        await wait.Completion.WaitAsync(Timeout, Token);

        Interpretation erase = await EngineHost.InterpretAsync(host, session, "Erase");
        IBlock asking = session.Start(erase.Top!, "Erase", Invoker.User);
        await UntilAsync(() => asking.State == BlockState.AwaitingApproval);
        Assert.Equal(StopAction.Deny, asking.NextStopAction);
        asking.Stop();
        await asking.Completion.WaitAsync(Timeout, Token);

        Assert.Equal(BlockState.Cancelled, wait.State);
        Assert.Equal(BlockState.Denied, asking.State);
    }

    [Fact]
    public async Task Stop_cancels_a_block_that_has_not_started()
    {
        InMemoryFileSystem files = Files();
        CommandHost host = Build(files: files);
        ISession session = await EngineHost.SessionAsync(host);
        Interpretation first = await EngineHost.InterpretAsync(host, session, "Navigate a");
        Interpretation second = await EngineHost.InterpretAsync(host, session, "Navigate b");
        var gate = new TaskCompletionSource();
        files.BeforeGet = (path, ct) => path.EndsWith(@"\a", StringComparison.OrdinalIgnoreCase) ? new ValueTask(gate.Task.WaitAsync(ct)) : default;

        IBlock running = session.Start(first.Top!, "Navigate a", Invoker.User);
        await UntilAsync(() => running.State == BlockState.Running);
        IBlock queued = session.Start(second.Top!, "Navigate b", Invoker.User);
        await UntilAsync(() => queued.State is BlockState.Queued or BlockState.Pending);
        Assert.Equal(StopAction.Cancel, queued.NextStopAction);
        queued.Stop();
        gate.SetResult();
        await Task.WhenAll(running.Completion, queued.Completion).WaitAsync(Timeout, Token);

        Assert.Equal(BlockState.Succeeded, running.State);
        Assert.Equal(BlockState.Cancelled, queued.State);
    }

    [Fact]
    public async Task The_block_waits_for_input_masks_and_forgets()
    {
        var time = new ManualTimeProvider();
        _launcher.On("git", async p =>
        {
            // The answer comes back before the write returns, as a fast program's would.
            p.InputWritten += _ => p.Out("\nEverything up-to-date\n");
            p.Out("Password for 'https://github.com': ");
            await p.InputClosed;
            p.Exit(0);
        });
        CommandHost host = Build(time: time);
        ISession session = await EngineHost.SessionAsync(host);
        IBlock block = await EngineHost.StartAsync(host, session, "Run git push");
        int hints = 0;
        int runChanges = 0;
        block.HintChanged += (_, _) => Interlocked.Increment(ref hints);
        block.RunChanged += (_, _) => Interlocked.Increment(ref runChanges);

        await UntilAsync(() => block.InputLine.SuggestMask && block.Text.Snapshot().StdoutPartial.Length > 0);
        Assert.True(block.InputLine.IsOpen);
        Assert.Equal(BlockState.Running, block.State);
        time.Advance(TimeSpan.FromSeconds(3));
        Assert.Equal(BlockState.NeedsInput, block.State);
        Assert.Equal(BlockHint.WaitingForInput, block.Hint);

        await block.InputLine.WriteLineAsync("hunter2", secret: true);
        Assert.Equal(BlockState.Running, block.State);
        Assert.Equal(BlockHint.None, block.Hint);
        Assert.Contains(new TextLine("hidden", OutputStream.Input), block.Text.Snapshot().Lines);
        await block.InputLine.CloseAsync();
        Assert.False(block.InputLine.IsOpen);
        await block.Completion.WaitAsync(Timeout, Token);

        Assert.Equal(BlockState.Succeeded, block.State);
        Assert.Equal("hunter2\r\n", _launcher.Processes[0].Input);
        Assert.Equal(["Password for 'https://github.com': ", "hidden", "Everything up-to-date"], TextLines(block));
        Assert.DoesNotContain(block.Items.Slice(0, int.MaxValue).OfType<TextOutput>(), t => t.ToText().Contains("hunter2", StringComparison.Ordinal));
        Assert.Equal(2, hints);
        Assert.True(runChanges > 0);
    }

    [Fact]
    public async Task A_secret_answer_is_never_written_to_disk()
    {
        // §10.4: nothing typed is stored, and a masked answer is never shown. The journal and the block's cache files are
        // everything S4 writes (history is S8); the spill file gets the echo, as ‹hidden›.
        _launcher.On("git", async p =>
        {
            p.Out(string.Concat(Enumerable.Range(0, 20).Select(i => $"line {i:D3}\n")));
            p.Out("Password: ");
            await p.InputClosed;
            p.Exit(0);
        });
        CommandHost host = Build(ProcessSettings.Default with { TextCapBytes = 50 }, data: true);
        await host.Journal.Ready;
        ISession session = await EngineHost.SessionAsync(host);

        IBlock block = await EngineHost.StartAsync(host, session, "Run git push");
        await UntilAsync(() => block.InputLine.SuggestMask);
        await block.InputLine.WriteLineAsync("hunter2", secret: true);
        await block.InputLine.CloseAsync();
        await block.Completion.WaitAsync(Timeout, Token);

        string spill = block.Items.Slice(0, int.MaxValue).OfType<LinkItem>().Single().Target;
        Assert.Contains("‹hidden›", await File.ReadAllTextAsync(spill, Token), StringComparison.Ordinal);
        Assert.Equal("hunter2\r\n", _launcher.Processes[0].Input);
        foreach (string file in Directory.EnumerateFiles(_data, "*", SearchOption.AllDirectories))
        {
            using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var reader = new StreamReader(stream);
            Assert.DoesNotContain("hunter2", await reader.ReadToEndAsync(Token), StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task A_captured_read_only_run_streams_its_lines()
    {
        _launcher.On("git", "git version 2.47.1\n");
        CommandHost host = Build();
        ISession session = await EngineHost.SessionAsync(host);

        IBlock block = await RunAsync(host, session, "Read git");

        Assert.Equal(BlockState.Succeeded, block.State);
        Assert.Contains("read: git version 2.47.1", block.Items.Slice(0, int.MaxValue).OfType<string>());
        Assert.Empty(TextLines(block));
    }

    [Fact]
    public async Task Segments_of_500_lines()
    {
        _launcher.On("git", string.Concat(Enumerable.Range(0, 1250).Select(i => $"line {i}\n")));
        CommandHost host = Build();
        ISession session = await EngineHost.SessionAsync(host);

        IBlock block = await RunAsync(host, session, "Run git log");

        TextOutput[] segments = [.. block.Items.Slice(0, int.MaxValue).OfType<TextOutput>()];
        Assert.Equal([500, 500, 250], segments.Select(s => s.Lines.Count));
        Assert.Equal([0, 500, 1000], segments.Select(s => s.FirstLine));
        Assert.Equal("line 1249", segments[2].Lines[^1].Text);
    }

    [Fact]
    public void Segments_close_early_carry_partials_and_coalesce_changes()
    {
        var text = new LiveText(ProcessSettings.Default, () => null);
        int changes = 0;
        text.Changed += (_, _) => changes++;

        List<object> none = text.Add([new(OutputStream.Stdout, OutputChunkKind.Line, "a"), new(OutputStream.Stdout, OutputChunkKind.Partial, "b")]);
        long version = text.Version;
        text.Add([new(OutputStream.Stdout, OutputChunkKind.Line, "c")]);
        Assert.Equal(1, changes);
        BlockTextSnapshot snapshot = text.Snapshot();
        TextOutput? early = text.CloseSegment();
        text.Add([new(OutputStream.Stderr, OutputChunkKind.Partial, "progress")]);

        Assert.Empty(none);
        Assert.True(text.Version > version);
        Assert.Equal(["a", "c"], snapshot.Lines.Select(l => l.Text));
        Assert.Equal(string.Empty, snapshot.StdoutPartial);
        Assert.Equal(["a", "c"], early!.Lines.Select(l => l.Text));
        Assert.Equal(2, changes);
        Assert.Equal("progress", text.Snapshot().StderrPartial);
        Assert.Equal(2, text.Snapshot().FirstLine);
    }

    [Fact]
    public async Task Text_cap_spills_to_file()
    {
        _launcher.On("git", string.Concat(Enumerable.Range(0, 100).Select(i => $"line {i:D3}\n")));
        CommandHost host = Build(ProcessSettings.Default with { TextCapBytes = 200 }, data: true);
        await host.Journal.Ready;
        ISession session = await EngineHost.SessionAsync(host);

        IBlock block = await RunAsync(host, session, "Run git log");

        LinkItem link = Assert.Single(block.Items.Slice(0, int.MaxValue).OfType<LinkItem>());
        Assert.Equal("Output continues in a file", link.Text);
        string[] spilled = File.ReadAllLines(link.Target);
        Assert.Equal(100, TextLines(block).Count + spilled.Length);
        Assert.Equal("line 099", spilled[^1]);
        Assert.StartsWith(Path.Combine(_data, "cache", "blocks"), link.Target, StringComparison.Ordinal);

        host.Dispose();
        Assert.False(File.Exists(link.Target));
    }

    [Fact]
    public async Task The_spill_file_keeps_up_with_a_running_program()
    {
        _launcher.On("git", async p =>
        {
            p.Out(string.Concat(Enumerable.Range(0, 100).Select(i => $"line {i:D3}\n")));
            await p.Interrupted;
            p.Exit(0);
        });
        CommandHost host = Build(ProcessSettings.Default with { TextCapBytes = 200, SegmentLines = 10 }, data: true);
        await host.Journal.Ready;
        ISession session = await EngineHost.SessionAsync(host);

        IBlock block = await EngineHost.StartAsync(host, session, "Run git log");
        await UntilAsync(() => block.Items.Slice(0, int.MaxValue).OfType<LinkItem>().Any() && block.Text.LineCount == 100);
        string path = block.Items.Slice(0, int.MaxValue).OfType<LinkItem>().Single().Target;

        // While the program still runs, the file holds every whole segment of the lines past the cap.
        int spilled = 100 - TextLines(block).Count - block.Text.Snapshot().Lines.Count;
        await UntilAsync(() => ReadShared(path).Length >= spilled / 10 * 10);
        Assert.False(block.Completion.IsCompleted);

        block.Stop();
        await block.Completion.WaitAsync(Timeout, Token);
    }

    private static string[] ReadShared(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd().Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
    }

    [Fact]
    public async Task The_journal_holder_deletes_run_folders_a_crash_left()
    {
        // A run folder unchanged for a day was left by a run that crashed; a newer one may be another instance's.
        string blocks = new DataFolder(_data).BlockCache;
        string crashed = Path.Combine(blocks, "20260101-090000-111");
        string other = Path.Combine(blocks, "20260101-090000-222");
        foreach (string folder in new[] { crashed, other })
        {
            Directory.CreateDirectory(folder);
            await File.WriteAllTextAsync(Path.Combine(folder, "Console-1.txt"), "output", Token);
        }

        DateTime old = DateTime.UtcNow - TimeSpan.FromHours(25);
        File.SetLastWriteTimeUtc(Path.Combine(crashed, "Console-1.txt"), old);
        Directory.SetLastWriteTimeUtc(crashed, old);

        // The holder is the instance that opens the journal file, so there must be one (an earlier run's undoable change).
        string journal = new DataFolder(_data).UndoJournal;
        Directory.CreateDirectory(Path.GetDirectoryName(journal)!);
        await File.WriteAllTextAsync(journal, JournalStore.Header + "\n", Token);

        CommandHost host = Build(data: true);
        await host.Ready.WaitAsync(Timeout, Token);

        Assert.True(host.Journal.OwnsFile);
        Assert.False(Directory.Exists(crashed));

        Assert.True(Directory.Exists(other));
    }

    [Fact]
    public async Task A_lingering_run_reports_its_background_processes()
    {
        _launcher.On("dotnet", p =>
        {
            p.Linger(new LingeringProcess(9, "VBCSCompiler.exe"));
            p.Out("Build succeeded.\n");
            p.Exit(0);
            return Task.CompletedTask;
        });
        CommandHost host = Build();
        ISession session = await EngineHost.SessionAsync(host);

        IBlock block = await RunAsync(host, session, "Run dotnet build");

        Assert.Equal(BlockState.Succeeded, block.State);
        Assert.Contains(block.Items.Slice(0, int.MaxValue).OfType<MessageItem>(),
            m => m.Text == $"1 background process still running: VBCSCompiler.exe. `Stop #{block.Number}` ends it.");
        Assert.Equal(StopAction.EndLingering, block.NextStopAction);
        Assert.Equal(["VBCSCompiler.exe"], block.Lingering.Select(p => p.Name));

        block.Stop();

        Assert.Equal(1, _launcher.Processes[0].Terminates);
        Assert.Empty(block.Lingering);
    }
}
