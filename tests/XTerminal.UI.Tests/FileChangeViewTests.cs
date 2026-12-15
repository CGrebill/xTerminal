using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using XTerminal.Core.Engine;
using XTerminal.Core.Language;
using XTerminal.Core.Tests.Fakes;
using XTerminal.Extensibility;
using XTerminal.Modules.Tests.Fixtures;

namespace XTerminal.UI.Tests;

/// <summary>Slice 2 in the Console (build plan 5.6, 5.7): the inline confirmation and its plan, Preview and Run it,
/// Undo, the minimal chooser and the progress bar.</summary>
public sealed class FileChangeViewTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static string Path(string relative) => FixtureHost.Here + @"\" + relative;

    [AvaloniaFact]
    public async Task Delete_permanently_shows_the_plan_and_the_prompt_and_Enter_alone_doesnt_confirm()
    {
        InMemoryFileSystem files = FixtureHost.Files();
        var clock = new ManualClock();
        MainWindow window = await ConsoleViewTests.ShowWindowAsync(files, clock);

        BlockViewModel block = await StartAsync(window, "Delete docs Permanently");
        await UntilAsync(() => block.HasPrompt);

        Assert.Equal(BlockState.AwaitingApproval, block.State);
        Assert.True(block.IsAwaitingApproval);
        Assert.True(block.IsDestructivePrompt);
        Assert.Equal("Delete 1 item permanently? It can't be undone.", block.PromptQuestion);
        Assert.Equal("_Delete permanently", block.ConfirmAccessText);
        Assert.Equal("Alt+D", block.ConfirmKeyText);
        Assert.True(block.ShowsPlan);
        PlannedChange change = Assert.IsType<PlannedChange>(Assert.Single(block.PlanItems));
        Assert.Equal((PlannedChangeKind.Delete, Path("docs")), (change.Kind, change.Target));
        Assert.Contains(block.PromptQuestion, VisibleTexts(window));
        Assert.Contains(Path("docs"), VisibleTexts(window));

        // The prompt of the block just started from the input takes the focus (§6.1).
        Assert.Equal("PromptPanel", (Focused(window) as Control)?.Name);

        // A bare Enter never confirms a Destructive change: not on the panel, not on the Confirm button.
        clock.Advance(TimeSpan.FromSeconds(1));
        ConsoleViewTests.PressEnter(window);
        Button confirm = ButtonOf(window, block, "ConfirmButton");
        confirm.Focus();
        ConsoleViewTests.PressEnter(window);
        await AssertNotAnsweredAsync(block);
        Assert.True(files.Exists(Path("docs")));

        Click(confirm);
        await block.Block.Completion.WaitAsync(Timeout, Token);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(BlockState.Succeeded, block.State);
        Assert.False(files.Exists(Path("docs")));
        Assert.False(block.HasPrompt);
        Assert.Same(window.Console.InputBox, Focused(window));
    }

    [AvaloniaFact]
    public async Task The_prompt_ignores_its_buttons_for_a_moment()
    {
        InMemoryFileSystem files = FixtureHost.Files();
        var clock = new ManualClock();
        MainWindow window = await ConsoleViewTests.ShowWindowAsync(files, clock);
        BlockViewModel block = await StartAsync(window, "Delete docs Permanently");
        await UntilAsync(() => block.HasPrompt);

        Click(ButtonOf(window, block, "ConfirmButton"));
        Click(ButtonOf(window, block, "CancelButton"));
        clock.Advance(TimeSpan.FromMilliseconds(400));
        Assert.True(block.PromptGuarded);
        Assert.False(block.Confirm());
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(BlockState.AwaitingApproval, block.Block.State);

        clock.Advance(TimeSpan.FromMilliseconds(200));
        Assert.False(block.PromptGuarded);
        Click(ButtonOf(window, block, "ConfirmButton"));
        await block.Block.Completion.WaitAsync(Timeout, Token);

        Assert.Equal(BlockState.Succeeded, block.Block.State);
    }

    [AvaloniaFact]
    public async Task Alt_and_the_access_key_confirm_after_the_guard_time()
    {
        InMemoryFileSystem files = FixtureHost.Files();
        var clock = new ManualClock();
        MainWindow window = await ConsoleViewTests.ShowWindowAsync(files, clock);
        BlockViewModel block = await StartAsync(window, "Delete docs Permanently");
        await UntilAsync(() => block.HasPrompt);
        Assert.Equal("Alt+D", block.ConfirmKeyText);

        // Within the guard time Alt+D does nothing.
        PressAltD(window);
        await AssertNotAnsweredAsync(block);
        Assert.True(files.Exists(Path("docs")));

        clock.Advance(TimeSpan.FromSeconds(1));
        PressAltD(window);
        await block.Block.Completion.WaitAsync(Timeout, Token);

        Assert.Equal(BlockState.Succeeded, block.Block.State);
        Assert.False(files.Exists(Path("docs")));
    }

    [AvaloniaFact]
    public async Task Cancel_denies_and_keeps_the_folder()
    {
        InMemoryFileSystem files = FixtureHost.Files();
        var clock = new ManualClock();
        MainWindow window = await ConsoleViewTests.ShowWindowAsync(files, clock);
        BlockViewModel block = await StartAsync(window, "Delete docs Permanently");
        await UntilAsync(() => block.HasPrompt);

        clock.Advance(TimeSpan.FromSeconds(1));
        window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
        await block.Block.Completion.WaitAsync(Timeout, Token);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(BlockState.Denied, block.State);
        Assert.Equal("Not run: you said no", block.Summary);
        Assert.True(files.Exists(Path("docs")));
        Assert.Same(window.Console.InputBox, Focused(window));
    }

    [AvaloniaFact]
    public async Task Cancel_button_denies()
    {
        InMemoryFileSystem files = FixtureHost.Files();
        var clock = new ManualClock();
        MainWindow window = await ConsoleViewTests.ShowWindowAsync(files, clock);
        BlockViewModel block = await StartAsync(window, "Delete docs Permanently");
        await UntilAsync(() => block.HasPrompt);

        clock.Advance(TimeSpan.FromSeconds(1));
        Click(ButtonOf(window, block, "CancelButton"));
        await block.Block.Completion.WaitAsync(Timeout, Token);

        Assert.Equal(BlockState.Denied, block.Block.State);
        Assert.True(files.Exists(Path("docs")));
    }

    [AvaloniaFact]
    public async Task Preview_shows_the_plan_and_Run_it_copies()
    {
        InMemoryFileSystem files = FixtureHost.Files();
        MainWindow window = await ConsoleViewTests.ShowWindowAsync(files);

        BlockViewModel preview = await ConsoleViewTests.RunAsync(window, "Copy README.md docs Preview");

        Assert.Equal(BlockState.Previewed, preview.State);
        Assert.True(preview.ShowsPlan);
        Assert.True(preview.CanRunIt);
        PlannedChange change = Assert.Single(preview.PlanItems.OfType<PlannedChange>());
        Assert.Equal((PlannedChangeKind.Create, Path(@"docs\README.md")), (change.Kind, change.Target));
        Assert.Empty(preview.Items);
        Assert.False(files.Exists(Path(@"docs\README.md")));
        Assert.Contains("Run it", VisibleTexts(window));

        Click(ButtonOf(window, preview, "RunItButton"));
        BlockViewModel run = Assert.IsType<BlockViewModel>(window.Console.Blocks[^1]);
        await run.Block.Completion.WaitAsync(Timeout, Token);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(2, run.Number);
        Assert.Equal(BlockState.Succeeded, run.State);
        Assert.Equal(Invoker.Action, run.Block.Invoker);
        Assert.DoesNotContain("Preview", run.Header, StringComparison.Ordinal);
        Assert.True(files.Exists(Path(@"docs\README.md")));
        Assert.False(run.CanRunIt);
    }

    [AvaloniaFact]
    public async Task Delete_then_Undo_brings_the_folder_back()
    {
        InMemoryFileSystem files = FixtureHost.Files();
        MainWindow window = await ConsoleViewTests.ShowWindowAsync(files);
        ConsoleView console = window.Console;

        BlockViewModel delete = await ConsoleViewTests.RunAsync(window, "Delete docs");
        Assert.Equal(BlockState.Succeeded, delete.State);
        Assert.False(files.Exists(Path("docs")));

        // The strip names the target as the line is typed (AQ-83), before any dispatcher job runs.
        console.InputBox.Text = "Undo";
        Assert.Contains("#1 Delete docs", console.StripText, StringComparison.Ordinal);
        console.InputBox.Text = string.Empty;

        BlockViewModel undo = await ConsoleViewTests.RunAsync(window, "Undo");

        Assert.Equal(BlockState.Succeeded, undo.State);
        Assert.True(files.Exists(Path("docs")));
    }

    [AvaloniaFact]
    public async Task Undo_of_an_older_block_asks_first()
    {
        InMemoryFileSystem files = FixtureHost.Files();
        var clock = new ManualClock();
        MainWindow window = await ConsoleViewTests.ShowWindowAsync(files, clock);
        await ConsoleViewTests.RunAsync(window, "Delete docs");
        await ConsoleViewTests.RunAsync(window, "Delete README.md");

        BlockViewModel undo = await StartAsync(window, "Undo #1");
        await UntilAsync(() => undo.HasPrompt);

        Assert.Equal(BlockState.NeedsInput, undo.State);
        Assert.True(undo.IsNeedsInput);
        Assert.False(undo.IsDestructivePrompt);
        Assert.StartsWith("Undo #1 Delete docs?", undo.PromptQuestion, StringComparison.Ordinal);
        Assert.Equal("PromptPanel", (Focused(window) as Control)?.Name);

        // Not Destructive: Enter on the prompt says yes, once the guard time is over.
        clock.Advance(TimeSpan.FromSeconds(1));
        ConsoleViewTests.PressEnter(window);
        await undo.Block.Completion.WaitAsync(Timeout, Token);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(BlockState.Succeeded, undo.State);
        Assert.True(files.Exists(Path("docs")));
        Assert.False(files.Exists(Path("README.md")));
    }

    [AvaloniaFact]
    public async Task Chooser_Down_and_Enter_runs_the_second_choice()
    {
        MainWindow window = await ConsoleViewTests.ShowWindowAsync(FixtureHost.Files().AddEntries(FixtureHost.Here, @"Up\"));
        ConsoleView console = window.Console;
        window.KeyTextInput("Navigate Up");
        ConsoleViewTests.PressEnter(window);
        Assert.True(console.IsChooserOpen);
        Candidate second = console.Choices[1].Candidate;

        window.KeyPress(Key.Down, RawInputModifiers.None, PhysicalKey.ArrowDown, null);
        Assert.Equal(1, console.ChooserIndex);
        window.KeyPress(Key.Up, RawInputModifiers.None, PhysicalKey.ArrowUp, null);
        Assert.Equal(0, console.ChooserIndex);
        window.KeyPress(Key.Down, RawInputModifiers.None, PhysicalKey.ArrowDown, null);
        ConsoleViewTests.PressEnter(window);

        Assert.False(console.IsChooserOpen);
        BlockViewModel block = Assert.IsType<BlockViewModel>(Assert.Single(console.Blocks));
        await block.Block.Completion.WaitAsync(Timeout, Token);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(second.Form.ToJson(), block.Block.Command.Unbound.ToJson());
        Assert.Equal(BlockState.Succeeded, block.State);
        Assert.Equal(string.Empty, console.InputBox.Text);
    }

    [AvaloniaFact]
    public async Task Chooser_Esc_keeps_the_line()
    {
        MainWindow window = await ConsoleViewTests.ShowWindowAsync(FixtureHost.Files().AddEntries(FixtureHost.Here, @"Up\"));
        ConsoleView console = window.Console;
        window.KeyTextInput("Navigate Up");
        ConsoleViewTests.PressEnter(window);
        Assert.True(console.IsChooserOpen);

        window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);

        Assert.False(console.IsChooserOpen);
        Assert.Empty(console.Choices);
        Assert.Equal("Navigate Up", console.InputBox.Text);
        Assert.Empty(console.Blocks);
        Assert.Empty(console.Session.Blocks);
    }

    [AvaloniaFact]
    public async Task Typing_closes_the_chooser()
    {
        MainWindow window = await ConsoleViewTests.ShowWindowAsync(FixtureHost.Files().AddEntries(FixtureHost.Here, @"Up\"));
        ConsoleView console = window.Console;
        window.KeyTextInput("Navigate Up");
        ConsoleViewTests.PressEnter(window);
        Assert.True(console.IsChooserOpen);

        window.KeyTextInput("x");

        Assert.False(console.IsChooserOpen);
        Assert.Equal("Navigate Upx", console.InputBox.Text);
        Assert.Equal(string.Join('\n', console.Current!.Strip), console.StripText);
    }

    [AvaloniaFact]
    public async Task A_slow_copy_shows_a_progress_bar_that_ends()
    {
        InMemoryFileSystem files = FixtureHost.Files();
        MainWindow window = await ConsoleViewTests.ShowWindowAsync(files);
        var reached = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        files.BeforeWrite = async (path, ct) =>
        {
            if (path.EndsWith("Program.cs", StringComparison.Ordinal))
            {
                reached.TrySetResult();
                await gate.Task.WaitAsync(ct);
            }
        };

        BlockViewModel block = await StartAsync(window, "Copy src docs");
        await reached.Task.WaitAsync(Timeout, Token);
        await UntilAsync(() => block.HasLanes);

        LaneView lane = Assert.Single(block.Lanes);
        Assert.Equal("Copying", lane.Label);
        Assert.False(lane.IsIndeterminate);
        Assert.Contains(window.GetVisualDescendants().OfType<ProgressBar>(), bar => bar.IsEffectivelyVisible);

        gate.SetResult();
        await block.Block.Completion.WaitAsync(Timeout, Token);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(BlockState.Succeeded, block.State);
        Assert.False(block.HasLanes);
        Assert.DoesNotContain(window.GetVisualDescendants().OfType<ProgressBar>(), bar => bar.IsEffectivelyVisible);
    }

    [AvaloniaFact]
    public async Task A_startup_notice_comes_first()
    {
        MainWindow window = await ConsoleViewTests.ShowWindowAsync();
        await ConsoleViewTests.RunAsync(window, "List");

        window.Console.AddStartupNotice(NoticeBlock.Startup("Undo journal", "The undo journal was written by a newer xTerminal."));
        Dispatcher.UIThread.RunJobs();

        NoticeBlock notice = Assert.IsType<NoticeBlock>(window.Console.Blocks[0]);
        Assert.True(notice.IsStartup);
        Assert.Contains("The undo journal was written by a newer xTerminal.", VisibleTexts(window));
    }

    /// <summary>Types a line and presses Enter; returns the block it started, which may still wait or run.</summary>
    private static Task<BlockViewModel> StartAsync(MainWindow window, string line)
    {
        window.KeyTextInput(line);
        ConsoleViewTests.PressEnter(window);
        return Task.FromResult(Assert.IsType<BlockViewModel>(window.Console.Blocks[^1]));
    }

    /// <summary>Checks that the prompt is still open a while later: an answer completes the block on the thread pool,
    /// so checking the state at once could miss it.</summary>
    private static async Task AssertNotAnsweredAsync(BlockViewModel block)
    {
        Dispatcher.UIThread.RunJobs();
        Task done = await Task.WhenAny(block.Block.Completion, Task.Delay(300, Token));
        Assert.NotSame(block.Block.Completion, done);
        Assert.Equal(BlockState.AwaitingApproval, block.Block.State);
    }

    /// <summary>Runs dispatcher jobs until <paramref name="condition"/> holds.</summary>
    private static async Task UntilAsync(Func<bool> condition)
    {
        DateTime until = DateTime.UtcNow + Timeout;
        while (true)
        {
            Dispatcher.UIThread.RunJobs();
            if (condition())
            {
                return;
            }

            Assert.True(DateTime.UtcNow < until, "The condition didn't hold in time.");
            await Task.Delay(10, Token);
        }
    }

    private static void PressAltD(MainWindow window)
    {
        window.KeyPress(Key.LeftAlt, RawInputModifiers.Alt, PhysicalKey.AltLeft, null);
        window.KeyPress(Key.D, RawInputModifiers.Alt, PhysicalKey.D, "d");
        window.KeyRelease(Key.D, RawInputModifiers.Alt, PhysicalKey.D, "d");
        window.KeyRelease(Key.LeftAlt, RawInputModifiers.None, PhysicalKey.AltLeft, null);
        Dispatcher.UIThread.RunJobs();
    }

    private static object? Focused(MainWindow window) => window.FocusManager?.GetFocusedElement();

    private static Button ButtonOf(MainWindow window, BlockViewModel block, string name)
    {
        Dispatcher.UIThread.RunJobs();
        return window.GetVisualDescendants().OfType<Button>().Single(b => b.Name == name && ReferenceEquals(b.DataContext, block));
    }

    private static void Click(Button button)
    {
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent, button));
        Dispatcher.UIThread.RunJobs();
    }

    private static string[] VisibleTexts(MainWindow window)
    {
        Dispatcher.UIThread.RunJobs();
        return [.. window.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible).Select(t => t.Text ?? string.Empty)];
    }

    /// <summary>A clock that moves only when told to.</summary>
    private sealed class ManualClock : TimeProvider
    {
        private long _ticks = TimeSpan.TicksPerDay;

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp() => Interlocked.Read(ref _ticks);

        public void Advance(TimeSpan by) => Interlocked.Add(ref _ticks, by.Ticks);
    }
}
