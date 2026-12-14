using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using XTerminal.Core.Language;
using XTerminal.UI.Demo;

namespace XTerminal.UI.Tests;

/// <summary>The walking-skeleton Console: the strip follows every keystroke, Enter appends a block, the window renders.</summary>
public sealed class ConsoleViewTests
{
    private static MainWindow ShowWindow()
    {
        var window = new MainWindow(new ConsoleView(new CommandLanguage(), DemoConsole.CreateContext()));
        window.Show();
        window.Console.FocusInput();
        return window;
    }

    private static void PressEnter(MainWindow window)
    {
        window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
        window.KeyRelease(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
    }

    [AvaloniaFact]
    public void Window_is_titled_xTerminal()
    {
        MainWindow window = ShowWindow();

        Assert.Equal("xTerminal", window.Title);
    }

    [AvaloniaFact]
    public void Typing_updates_the_strip_on_every_keystroke()
    {
        MainWindow window = ShowWindow();
        ConsoleView console = window.Console;
        ParseContext context = DemoConsole.CreateContext();
        string Expected(string line) => string.Join('\n', new CommandLanguage().Interpret(line, context).Strip);

        var seen = new List<string>();
        foreach (string keys in new[] { "Navigate", " src", "x" })
        {
            window.KeyTextInput(keys);
            Assert.Equal(Expected(console.InputBox.Text ?? string.Empty), console.StripText);
            Assert.DoesNotContain(console.StripText, seen);
            seen.Add(console.StripText);
        }

        Assert.Equal("Navigate srcx", console.InputBox.Text);
    }

    [AvaloniaFact]
    public void The_strip_is_updated_with_the_text_before_the_dispatcher_runs()
    {
        MainWindow window = ShowWindow();
        ConsoleView console = window.Console;
        TextBox input = console.InputBox;
        ParseContext context = DemoConsole.CreateContext();
        string Expected(string line) => string.Join('\n', new CommandLanguage().Interpret(line, context).Strip);
        Dispatcher.UIThread.RunJobs();

        // A keystroke as the keyboard device raises it. Not KeyTextInput: it runs dispatcher jobs before it returns,
        // which would hide a strip that only follows the text on a later dispatcher job.
        foreach (char key in "git status")
        {
            input.RaiseEvent(new TextInputEventArgs { RoutedEvent = InputElement.TextInputEvent, Text = key.ToString(), Source = input });
            Assert.Equal(Expected(input.Text ?? string.Empty), console.StripText);
        }

        Assert.Equal("git status", input.Text);
        input.Text = "Status";
        Assert.Equal(Expected("Status"), console.StripText);
    }

    [AvaloniaFact]
    public void Typing_a_spelling_shows_the_arrow()
    {
        MainWindow window = ShowWindow();

        window.KeyTextInput("git status");

        Assert.Contains("git status → Status", window.Console.StripText, StringComparison.Ordinal);
    }

    [AvaloniaFact]
    public void Enter_appends_a_block_with_what_would_run_and_clears_the_input()
    {
        MainWindow window = ShowWindow();
        ConsoleView console = window.Console;

        window.KeyTextInput("Status");
        PressEnter(window);

        ConsoleBlock block = Assert.Single(console.Blocks);
        Assert.Equal(1, block.Number);
        Assert.Equal(BlockOutcome.WouldRun, block.Outcome);
        Assert.Equal("Would run: Status", block.Summary);
        Assert.Contains(ConsoleBlock.NotRunNote, block.Details);
        Assert.Equal(string.Empty, console.InputBox.Text);
    }

    [AvaloniaFact]
    public void Enter_on_a_line_with_several_readings_shows_the_chooser_candidates()
    {
        MainWindow window = ShowWindow();
        ConsoleView console = window.Console;

        window.KeyTextInput("Show");
        PressEnter(window);

        ConsoleBlock block = Assert.Single(console.Blocks);
        Assert.Equal(BlockOutcome.Chooser, block.Outcome);
        Assert.Contains(block.Details, line => line.StartsWith("1. Show history", StringComparison.Ordinal));
        Assert.Contains(block.Details, line => line.StartsWith("2. Show commands", StringComparison.Ordinal));
    }

    [AvaloniaFact]
    public void Enter_on_a_line_that_cant_run_shows_the_diagnostic()
    {
        MainWindow window = ShowWindow();
        ConsoleView console = window.Console;

        window.KeyTextInput("Navigate nowhere");
        PressEnter(window);

        ConsoleBlock block = Assert.Single(console.Blocks);
        Assert.Equal(BlockOutcome.Diagnostic, block.Outcome);
        Assert.Contains("No folder `nowhere` here.", block.Details);
    }

    [AvaloniaFact]
    public void Enter_on_an_empty_line_adds_no_block()
    {
        MainWindow window = ShowWindow();

        PressEnter(window);

        Assert.Empty(window.Console.Blocks);
    }

    [AvaloniaFact]
    public void Blocks_are_numbered_in_order()
    {
        MainWindow window = ShowWindow();

        window.KeyTextInput("Status");
        PressEnter(window);
        window.KeyTextInput("ls");
        PressEnter(window);

        Assert.Equal([1, 2], window.Console.Blocks.Select(b => b.Number));
        Assert.Equal("ls → List", window.Console.Blocks[1].Input);
    }

    [AvaloniaFact]
    public void Window_renders_a_frame_in_the_theme_background()
    {
        MainWindow window = ShowWindow();

        using WriteableBitmap? frame = window.CaptureRenderedFrame();

        Assert.NotNull(frame);
        Assert.True(frame.PixelSize.Width > 0 && frame.PixelSize.Height > 0);
        using ILockedFramebuffer buffer = frame.Lock();
        // The top-left pixel is the window background, Surface0 (#07090D).
        byte[] pixel = new byte[4];
        System.Runtime.InteropServices.Marshal.Copy(buffer.Address, pixel, 0, pixel.Length);
        (byte r, byte g, byte b) = buffer.Format == PixelFormats.Bgra8888
            ? (pixel[2], pixel[1], pixel[0])
            : buffer.Format == PixelFormats.Rgba8888 ? (pixel[0], pixel[1], pixel[2]) : throw new InvalidOperationException($"Unexpected pixel format {buffer.Format}.");
        Assert.Equal((0x07, 0x09, 0x0D), (r, g, b));
    }
}
