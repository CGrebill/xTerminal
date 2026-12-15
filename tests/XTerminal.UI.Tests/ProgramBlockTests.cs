using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using XTerminal.Core.Engine;
using XTerminal.Core.Language;
using XTerminal.Core.Tests.Fakes;
using XTerminal.Extensibility;
using XTerminal.Modules.Tests.Fixtures;
using XTerminal.UI.Views;

namespace XTerminal.UI.Tests;

/// <summary>A program's block in the Console (build plan 7.6, 7.7 S4b): the text view, the frame-batched drain, the input
/// line, Stop and Ctrl+C, and the hints. Programs are scripted by the fake launcher.</summary>
public sealed class ProgramBlockTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    /// <summary>A window on a session at the fixture's Here whose programs run in <paramref name="launcher"/>.</summary>
    private static async Task<MainWindow> ShowWindowAsync(FakeProcessLauncher launcher, TimeProvider? time = null, Action<ConsoleView>? beforeShow = null)
    {
        InMemoryFileSystem files = FixtureHost.Files();
        CommandHostBuilder builder = FixtureHost.Builder(files, new FakeRecycleBin(files), launcher: launcher);
        if (time is not null)
        {
            builder.UseTimeProvider(time);
        }

        CommandHost host = builder.Build();
        ISession session = await FixtureHost.SessionAsync(host, cancellationToken: Token);
        var console = new ConsoleView(host.Language, session, host.Runner, itemTypes: host.ItemTypes);
        beforeShow?.Invoke(console);
        var window = new MainWindow(console);
        window.Show();
        console.FocusInput();
        Dispatcher.UIThread.RunJobs();
        return window;
    }

    /// <summary>Lets the UI catch up: dispatcher jobs and one animation frame.</summary>
    private static void Settle()
    {
        Dispatcher.UIThread.RunJobs();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        Dispatcher.UIThread.RunJobs();
    }

    private static async Task UntilAsync(Func<bool> condition, string what)
    {
        DateTime end = DateTime.UtcNow + Timeout;
        while (true)
        {
            Settle();
            if (condition())
            {
                return;
            }

            if (DateTime.UtcNow > end)
            {
                Assert.Fail("Timed out waiting for " + what);
            }

            await Task.Delay(5, Token);
        }
    }

    /// <summary>Types a line and presses Enter; returns the block it started.</summary>
    private static BlockViewModel Enter(MainWindow window, string line)
    {
        window.KeyTextInput(line);
        ConsoleViewTests.PressEnter(window);
        return Assert.IsType<BlockViewModel>(window.Console.Blocks[^1]);
    }

    private static void PressCtrlC(MainWindow window)
    {
        window.KeyPress(Key.C, RawInputModifiers.Control, PhysicalKey.C, "c");
        window.KeyRelease(Key.C, RawInputModifiers.Control, PhysicalKey.C, "c");
        Dispatcher.UIThread.RunJobs();
    }

    private static object? Focused(MainWindow window) => window.FocusManager?.GetFocusedElement();

    private static T Find<T>(MainWindow window, BlockViewModel block, string name)
        where T : Control
    {
        Control container = window.Console.ContainerOf(block) ?? throw new InvalidOperationException($"#{block.Number} isn't shown.");
        return container.GetVisualDescendants().OfType<T>().First(c => c.Name == name);
    }

    private static TextBlock Hint(MainWindow window, BlockViewModel block, string text)
    {
        Control container = window.Console.ContainerOf(block) ?? throw new InvalidOperationException($"#{block.Number} isn't shown.");
        return container.GetVisualDescendants().OfType<TextBlock>().First(t => t.Text == text);
    }

    private static List<TextLine> Lines(IBlock block) => [.. block.Text.Snapshot().Lines];

    /// <summary>A program that prints a line and then ignores Ctrl+C and its input: only the job's end stops it.</summary>
    private static Func<FakeProcess, Task> Stubborn(string firstLine) => async p =>
    {
        p.Out(firstLine + "\r\n");
        await p.RootExited.ConfigureAwait(false);
    };

    [AvaloniaFact]
    public void Text_view_draws_visible_lines_only()
    {
        var rows = new TextRows(1);
        for (int segment = 0; segment < 20; segment++)
        {
            TextLine[] lines = [.. Enumerable.Range(0, 500).Select(i => new TextLine($"line {(segment * 500) + i}", OutputStream.Stdout))];
            rows.AddSegment(new TextOutput(lines, segment * 500));
        }

        string longLine = new('x', 20_000);
        rows.SetOpen(new BlockTextSnapshot(1, 10_000, [new TextLine(longLine, OutputStream.Stdout)], string.Empty, string.Empty));
        var view = new BlockTextView { DataContext = rows };
        var scroller = new ScrollViewer { Content = view };
        var window = new Window { Width = 800, Height = 600, Content = scroller };
        window.Show();
        Settle();

        Assert.Equal(10_001, rows.LineCount);
        int laidOut = view.Views.Sum(v => v.LaidOutLineCount);
        Assert.InRange(laidOut, 1, 100);
        Assert.True(view.Views.Count < 20, $"{view.Views.Count} views are realized for 20 segments.");

        scroller.ScrollToEnd();
        Settle();
        DisplayLine shown = rows.Line(10_000)!;
        Assert.True(shown.IsTruncated);
        Assert.Equal(DisplayLine.MaxLength, shown.Text.Length);
        Assert.Equal(1, view.OpenView.LaidOutLineCount);
        Assert.InRange(view.Views.Sum(v => v.LaidOutLineCount), 1, 100);

        rows.Expand(10_000);
        Assert.False(rows.Line(10_000)!.IsTruncated);
        Assert.Equal(20_000, rows.Line(10_000)!.Text.Length);
    }

    [AvaloniaFact]
    public async Task Frame_drain_stops_when_idle()
    {
        var more = new TaskCompletionSource();
        FakeProcessLauncher launcher = FixtureHost.Launcher().On("git", async p =>
        {
            p.Out("one\r\n");
            await more.Task.ConfigureAwait(false);
            p.Out("two\r\n");
            await p.RootExited.ConfigureAwait(false);
        });
        var frames = new List<Action<TimeSpan>>();
        MainWindow window = await ShowWindowAsync(launcher, beforeShow: console => console.Pump.RequestFrame = frames.Add);
        TextPump pump = window.Console.Pump;

        BlockViewModel block = Enter(window, "Run git log");
        await UntilAsync(() => frames.Count > 0, "the first frame");
        frames.ForEach(f => f(TimeSpan.Zero));
        frames.Clear();
        Settle();
        Assert.Equal(["one"], block.TextRows!.OpenLines.Select(l => l.Text));
        int requested = pump.FramesRequested;

        // Idle: nothing changes, so no frame is requested.
        for (int i = 0; i < 20; i++)
        {
            Settle();
            await Task.Delay(5, Token);
        }

        Assert.Equal(requested, pump.FramesRequested);
        Assert.Empty(frames);

        // One change → one frame.
        more.SetResult();
        await UntilAsync(() => frames.Count > 0, "the frame for the second line");
        for (int i = 0; i < 10; i++)
        {
            Settle();
            await Task.Delay(5, Token);
        }

        Assert.Equal(requested + 1, pump.FramesRequested);
        Assert.Single(frames);
        frames[0](TimeSpan.Zero);
        Assert.Equal(["one", "two"], block.TextRows!.OpenLines.Select(l => l.Text));

        (await launcher.WaitForAsync("git", Token).WaitAsync(Timeout, Token)).Terminate();
        await block.Block.Completion.WaitAsync(Timeout, Token);
    }

    [AvaloniaFact]
    public async Task Input_line_masks_and_forgets()
    {
        FakeProcessLauncher launcher = FixtureHost.Launcher().On("git", async p =>
        {
            p.Out("Password for 'https://github.com': ");
            await p.InputClosed.ConfigureAwait(false);
            p.Exit(0);
        });
        MainWindow window = await ShowWindowAsync(launcher);

        BlockViewModel block = Enter(window, "Run git push");
        await UntilAsync(() => block.HasInput && block.SuggestMask && window.Console.InputLineOf(block) is { IsEffectivelyVisible: true }, "the masked input line");
        Assert.True(block.MaskInput);
        InputLine line = window.Console.InputLineOf(block)!;
        Assert.Equal('•', line.AnswerBox.PasswordChar);
        Assert.Equal("Input for #1 Run git push", Avalonia.Automation.AutomationProperties.GetName(line.AnswerBox));

        line.AnswerBox.Focus();
        window.KeyTextInput("hunter2");
        Assert.Equal("hunter2", line.AnswerBox.Text);
        ConsoleViewTests.PressEnter(window);

        Assert.Equal(string.Empty, line.AnswerBox.Text);
        Assert.False(line.AnswerBox.CanUndo);
        FakeProcess git = await launcher.WaitForAsync("git", Token).WaitAsync(Timeout, Token);
        await UntilAsync(() => git.Input == "hunter2\r\n", "the answer");
        Assert.Contains(new TextLine("hidden", OutputStream.Input), Lines(block.Block));
        Assert.DoesNotContain(Lines(block.Block), l => l.Text.Contains("hunter2", StringComparison.Ordinal));

        // The user can turn masking off for this block.
        block.MaskInput = false;
        Assert.Equal(default, line.AnswerBox.PasswordChar);

        // Esc goes back to the Console input; Close input ends the program's input.
        line.AnswerBox.Focus();
        window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
        Assert.Same(window.Console.InputBox, Focused(window));
        Button close = Find<Button>(window, block, "CloseInputButton");
        Assert.Equal($"Close input for #{block.Number}", Avalonia.Automation.AutomationProperties.GetName(close));
        Assert.Equal($"Hide what I type for #{block.Number}", Avalonia.Automation.AutomationProperties.GetName(Find<ToggleButton>(window, block, "MaskToggle")));
        close.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        await block.Block.Completion.WaitAsync(Timeout, Token);
        Assert.Equal(BlockState.Succeeded, block.Block.State);
    }

    [AvaloniaFact]
    public async Task Ctrl_c_rules()
    {
        FakeProcessLauncher launcher = FixtureHost.Launcher().On("npm", Stubborn("> vite"));
        MainWindow window = await ShowWindowAsync(launcher);
        ConsoleView console = window.Console;

        BlockViewModel watch = Enter(window, "Run dotnet watch");
        FakeProcess dotnet = await launcher.WaitForAsync("dotnet", Token).WaitAsync(Timeout, Token);
        await UntilAsync(() => watch.CanStop && watch.HasText, "dotnet watch to run");
        await UntilAsync(() => console.StripText.Contains("Ctrl+C stops #1 Run dotnet watch", StringComparison.Ordinal), "the strip to name #1");

        // 1. A selection in the focused element copies: nothing stops.
        window.KeyTextInput("List");
        Assert.DoesNotContain("Ctrl+C stops", console.StripText, StringComparison.Ordinal);
        console.InputBox.SelectAll();
        PressCtrlC(window);
        Assert.Equal(0, dotnet.Interrupts);
        Assert.Equal("List", console.InputBox.Text);

        // 4. Text in the input: the first press moves to the target block and says what the second does.
        console.InputBox.ClearSelection();
        PressCtrlC(window);
        Assert.Equal(0, dotnet.Interrupts);
        Assert.Equal("List", console.InputBox.Text);
        Assert.Same(watch, (Focused(window) as Control)?.DataContext);
        Assert.Contains("Ctrl+C again stops Run dotnet watch", console.StripText, StringComparison.Ordinal);

        // 1, inside a block: selected output text copies, and the block goes on.
        BlockTextView output = window.Console.ContainerOf(watch)!.GetVisualDescendants().OfType<BlockTextView>().First();
        output.Focus();
        watch.TextRows!.Selection.Start(new TextPosition(0, 0));
        watch.TextRows.Selection.Extend(new TextPosition(0, 6));
        PressCtrlC(window);
        Assert.Equal(0, dotnet.Interrupts);
        Assert.Equal("dotnet", await window.Clipboard!.TryGetTextAsync());
        watch.TextRows.Selection.Clear();

        // 2. Focus inside a block: Ctrl+C stops that block.
        PressCtrlC(window);
        Assert.Equal(1, dotnet.Interrupts);
        await watch.Block.Completion.WaitAsync(Timeout, Token);
        Assert.Equal(BlockState.Cancelled, watch.Block.State);

        // ... and on a block that can't be stopped, nothing happens.
        PressCtrlC(window);
        Assert.Equal(1, dotnet.Interrupts);

        // 3. The empty input stops the target the strip names.
        console.FocusInput();
        console.InputBox.Text = string.Empty;
        BlockViewModel dev = Enter(window, "Run npm run dev");
        // npm.cmd runs through cmd.exe; the fake finds its script by the batch file's name.
        FakeProcess npm = await launcher.WaitForAsync("cmd", Token).WaitAsync(Timeout, Token);
        await UntilAsync(() => dev.CanStop && console.StopTarget == dev, "npm run dev to be the target");
        Assert.Contains("Ctrl+C stops #2 Run npm run dev", console.StripText, StringComparison.Ordinal);
        Assert.Same(console.InputBox, Focused(window));
        PressCtrlC(window);
        Assert.Equal(1, npm.Interrupts);
        await npm.InputClosed.WaitAsync(Timeout, Token);
        await UntilAsync(() => dev.NextStopAction == StopAction.ForceStop, "Stopping");
        Assert.False(dev.Block.Completion.IsCompleted);

        // 5. Ctrl+C on a Stopping block is the second press: force-stop.
        PressCtrlC(window);
        await dev.Block.Completion.WaitAsync(Timeout, Token);
        Assert.Equal(1, npm.Terminates);
        Assert.Equal(BlockState.Cancelled, dev.Block.State);
        await UntilAsync(() => console.StopTarget is null, "no target");
        Assert.DoesNotContain("Ctrl+C stops", console.StripText, StringComparison.Ordinal);
    }

    [AvaloniaFact]
    public async Task Stop_button_labels()
    {
        FakeProcessLauncher launcher = FixtureHost.Launcher()
            .On("npm", Stubborn("> vite"))
            .On("git", p =>
            {
                p.Linger(new LingeringProcess(4242, "git-credential-manager.exe"));
                p.Out("Fetched.\r\n");
                p.Exit(0);
                return Task.CompletedTask;
            });
        MainWindow window = await ShowWindowAsync(launcher);

        BlockViewModel dev = Enter(window, "Run npm run dev");
        await UntilAsync(() => dev.CanStop && dev.HasText, "npm run dev to run");
        Button stop = Find<Button>(window, dev, "StopButton");
        Assert.True(stop.IsEffectivelyVisible);
        Assert.Equal("Stop", stop.Content);
        Assert.Equal("Stop #1", Avalonia.Automation.AutomationProperties.GetName(stop));

        stop.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        await UntilAsync(() => dev.NextStopAction == StopAction.ForceStop, "Stopping");
        Assert.Equal("Force stop", stop.Content);
        Assert.Equal("Force stop #1", Avalonia.Automation.AutomationProperties.GetName(stop));

        stop.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        await dev.Block.Completion.WaitAsync(Timeout, Token);
        await UntilAsync(() => !stop.IsEffectivelyVisible, "the Stop button to go");

        window.Console.FocusInput();
        BlockViewModel fetch = Enter(window, "Run git fetch");
        await fetch.Block.Completion.WaitAsync(Timeout, Token);
        await UntilAsync(() => fetch.NextStopAction == StopAction.EndLingering, "the lingering process");
        Button end = Find<Button>(window, fetch, "StopButton");
        Assert.True(end.IsEffectivelyVisible);
        Assert.Equal("End background processes", end.Content);
        Assert.Equal("End background processes #2", Avalonia.Automation.AutomationProperties.GetName(end));

        end.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        FakeProcess git = await launcher.WaitForAsync("git", Token).WaitAsync(Timeout, Token);
        await UntilAsync(() => git.Terminates == 1, "the job to end");
    }

    [AvaloniaFact]
    public async Task Hints_show()
    {
        var time = new ManualTimeProvider();
        FakeProcessLauncher launcher = FixtureHost.Launcher()
            .On("git", async p =>
            {
                p.Out("Username for 'https://github.com': ");
                await p.InputClosed.ConfigureAwait(false);
                p.Exit(0);
            })
            .On("npm", async p =>
            {
                p.Out("> building\r\n");
                await p.InputClosed.ConfigureAwait(false);
                p.Out("done\r\n");
                p.Exit(0);
            });
        MainWindow window = await ShowWindowAsync(launcher, time);

        // "Waiting for input?" after 3 s of silence with an open line; it goes once the line is answered.
        BlockViewModel push = Enter(window, "Run git push");
        await UntilAsync(() => push.HasInput && push.Block.Text.Snapshot().StdoutPartial.Length > 0, "the prompt");
        TextBlock waiting = Hint(window, push, "Waiting for input?");
        Assert.False(waiting.IsEffectivelyVisible);
        time.Advance(TimeSpan.FromSeconds(3));
        await UntilAsync(() => waiting.IsEffectivelyVisible, "Waiting for input?");
        Assert.True(push.IsWaitingForInput);
        Assert.True(push.IsNeedsInput);
        await push.SendInputAsync("octocat");
        await UntilAsync(() => !waiting.IsEffectivelyVisible, "Waiting for input? to go");
        await push.CloseInputAsync();
        await push.Block.Completion.WaitAsync(Timeout, Token);

        // The quiet hint after 10 s with no output and no open line; it goes with the next output.
        window.Console.FocusInput();
        BlockViewModel build = Enter(window, "Run npm run build");
        await UntilAsync(() => build.HasText && build.Block.Text.LineCount > 0, "the first line");
        TextBlock quiet = Hint(window, build, "No output for a while");
        Assert.False(quiet.IsEffectivelyVisible);
        time.Advance(TimeSpan.FromSeconds(10));
        await UntilAsync(() => quiet.IsEffectivelyVisible, "the quiet hint");
        Button quietStop = Find<Button>(window, build, "QuietStopButton");
        Assert.True(quietStop.IsEffectivelyVisible);
        Assert.Equal($"Stop #{build.Number}", Avalonia.Automation.AutomationProperties.GetName(quietStop));
        await build.CloseInputAsync();
        await build.Block.Completion.WaitAsync(Timeout, Token);
        await UntilAsync(() => !quiet.IsEffectivelyVisible, "the quiet hint to go");
    }

    [AvaloniaFact]
    public async Task Quitting_with_a_running_block_asks_first()
    {
        MainWindow window = await ShowWindowAsync(FixtureHost.Launcher());
        BlockViewModel watch = Enter(window, "Run dotnet watch");
        await UntilAsync(() => watch.CanStop && watch.HasText, "dotnet watch to run");
        bool closed = false;
        window.Closed += (_, _) => closed = true;

        window.Close();
        Settle();
        Assert.False(closed);
        Assert.True(window.Console.IsQuitPanelOpen);
        Assert.Equal("1 block is still running. Stop it and quit?", window.Console.QuitQuestionText);

        // Keep running: nothing stops.
        window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
        Assert.False(window.Console.IsQuitPanelOpen);
        Assert.False(watch.Block.Completion.IsCompleted);

        window.Close();
        Settle();
        Button quit = window.Console.GetVisualDescendants().OfType<Button>().First(b => b.Name == "QuitButton");
        quit.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        await UntilAsync(() => closed, "the window to close");
        Assert.Equal(BlockState.Cancelled, watch.Block.State);
    }
}
