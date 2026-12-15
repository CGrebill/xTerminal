using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using Avalonia.VisualTree;
using XTerminal.Core.Engine;
using XTerminal.Core.Language;
using XTerminal.Core.Tests.Fakes;
using XTerminal.Extensibility;
using XTerminal.Modules.Tests.Fixtures;

namespace XTerminal.UI.Tests;

/// <summary>The Console over a real session (build plan §3.5, §3.6): the strip follows every keystroke, Enter runs
/// a line as a session block or adds a notice, blocks show their items, the window renders.</summary>
public sealed class ConsoleViewTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    /// <summary>The fixture host, a session at <c>C:\src\app</c> with its first listing cached, and a window on it.</summary>
    internal static async Task<MainWindow> ShowWindowAsync(InMemoryFileSystem? files = null, TimeProvider? clock = null, FakeShellOpen? shell = null)
    {
        CommandHost host = FixtureHost.Build(files, shell: shell);
        ISession session = await FixtureHost.SessionAsync(host, cancellationToken: Token);
        var window = new MainWindow(new ConsoleView(host.Language, session, host.Runner, clock, host.ItemTypes));
        window.Show();
        window.Console.FocusInput();
        Dispatcher.UIThread.RunJobs();
        return window;
    }

    /// <summary>Core's strip for a line, read against the session as it is now.</summary>
    private static string Expected(ConsoleView console, string line) =>
        string.Join('\n', new CommandLanguage().Interpret(line, console.Session.CreateParseContext()).Strip);

    internal static void PressEnter(MainWindow window)
    {
        window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
        window.KeyRelease(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
    }

    /// <summary>Types a line, presses Enter, and waits until the block it started is final and shown.</summary>
    internal static async Task<BlockViewModel> RunAsync(MainWindow window, string line)
    {
        window.KeyTextInput(line);
        PressEnter(window);
        BlockViewModel block = Assert.IsType<BlockViewModel>(window.Console.Blocks[^1]);
        await block.Block.Completion.WaitAsync(Timeout, Token);
        Dispatcher.UIThread.RunJobs();
        return block;
    }

    [AvaloniaFact]
    public async Task Window_is_titled_xTerminal()
    {
        MainWindow window = await ShowWindowAsync();

        Assert.Equal("xTerminal", window.Title);
    }

    [AvaloniaFact]
    public async Task The_here_chip_shows_here()
    {
        MainWindow window = await ShowWindowAsync();

        Assert.Equal(FixtureHost.Here + " ›", window.Console.HereText);
    }

    [AvaloniaFact]
    public async Task Typing_updates_the_strip_on_every_keystroke()
    {
        MainWindow window = await ShowWindowAsync();
        ConsoleView console = window.Console;

        var seen = new List<string>();
        foreach (string keys in new[] { "Navigate", " src", "x" })
        {
            window.KeyTextInput(keys);
            Assert.Equal(Expected(console, console.InputBox.Text ?? string.Empty), console.StripText);
            Assert.DoesNotContain(console.StripText, seen);
            seen.Add(console.StripText);
        }

        Assert.Equal("Navigate srcx", console.InputBox.Text);
    }

    [AvaloniaFact]
    public async Task The_strip_is_updated_with_the_text_before_the_dispatcher_runs()
    {
        MainWindow window = await ShowWindowAsync();
        ConsoleView console = window.Console;
        TextBox input = console.InputBox;
        Dispatcher.UIThread.RunJobs();

        // A keystroke as the keyboard device raises it. Not KeyTextInput: it runs dispatcher jobs before it returns,
        // which would hide a strip that only follows the text on a later dispatcher job.
        foreach (char key in "Navigate src")
        {
            input.RaiseEvent(new TextInputEventArgs { RoutedEvent = InputElement.TextInputEvent, Text = key.ToString(), Source = input });
            Assert.Equal(Expected(console, input.Text ?? string.Empty), console.StripText);
        }

        Assert.Equal("Navigate src", input.Text);
        input.Text = "ls";
        Assert.Equal(Expected(console, "ls"), console.StripText);
    }

    [AvaloniaFact]
    public async Task Typing_a_spelling_shows_the_arrow()
    {
        MainWindow window = await ShowWindowAsync();

        window.KeyTextInput("ls");

        Assert.Contains("ls → List", window.Console.StripText, StringComparison.Ordinal);
    }

    [AvaloniaFact]
    public async Task Enter_on_List_runs_block_1_to_success_with_file_rows()
    {
        MainWindow window = await ShowWindowAsync();
        ConsoleView console = window.Console;

        BlockViewModel block = await RunAsync(window, "List");

        Assert.Same(block, Assert.Single(console.Blocks));
        Assert.Equal(1, block.Number);
        Assert.Equal("#1  List", block.Header);
        Assert.Equal(FixtureHost.Here, block.Here);
        Assert.Equal(BlockState.Succeeded, block.State);
        Assert.True(block.IsSucceeded);
        Assert.NotEmpty(block.DurationText);
        Assert.Equal(block.Block.Summary, block.Summary);
        FileEntry[] entries = [.. block.Items.Cast<FileEntry>()];
        Assert.Equal(["src", "tests", "docs", "app.slnx", "README.md"], entries.Select(e => e.Name));
        Assert.Equal(string.Empty, console.InputBox.Text);
        Assert.Single(console.Session.Blocks);
    }

    [AvaloniaFact]
    public async Task Enter_on_Navigate_src_moves_here_and_the_strip_follows()
    {
        MainWindow window = await ShowWindowAsync();
        ConsoleView console = window.Console;

        BlockViewModel block = await RunAsync(window, "Navigate src");
        // `List` alone shows no path in the strip; a folder argument shows what it resolves to against Here.
        window.KeyTextInput("List App");

        Assert.Equal(BlockState.Succeeded, block.State);
        Assert.Equal(@"C:\src\app\src", console.Session.Here);
        Assert.Equal(@"C:\src\app\src ›", console.HereText);
        Assert.Contains(@"folder App (C:\src\app\src\App)", console.StripText, StringComparison.Ordinal);
        Assert.Equal(Expected(console, "List App"), console.StripText);
        Assert.Equal(EnterAction.Run, console.Current?.Enter);
    }

    [AvaloniaFact]
    public async Task Enter_on_a_chooser_line_opens_the_chooser_and_no_session_block()
    {
        // A folder named Up makes `Navigate Up` read two ways: the keyword or the folder (§4.3 collision).
        MainWindow window = await ShowWindowAsync(FixtureHost.Files().AddEntries(FixtureHost.Here, @"Up\"));
        ConsoleView console = window.Console;

        window.KeyTextInput("Navigate Up");
        Assert.Equal(EnterAction.Chooser, console.Current?.Enter);
        PressEnter(window);

        Assert.True(console.IsChooserOpen);
        Assert.Equal(console.Current!.Choices.Select(c => c.Text), console.Choices.Select(c => c.Text));
        Assert.True(console.Choices.Count >= 2);
        Assert.Equal(0, console.ChooserIndex);
        Assert.Equal("Navigate Up", console.InputBox.Text);
        Assert.Empty(console.Blocks);
        Assert.Empty(console.Session.Blocks);
    }

    [AvaloniaFact]
    public async Task Enter_on_a_line_that_cant_run_shows_the_diagnostic()
    {
        MainWindow window = await ShowWindowAsync();
        ConsoleView console = window.Console;

        window.KeyTextInput("Navigate nowhere");
        PressEnter(window);

        NoticeBlock notice = Assert.IsType<NoticeBlock>(Assert.Single(console.Blocks));
        Assert.Equal(NoticeKind.Diagnostic, notice.Kind);
        Assert.Contains("No folder `nowhere` here.", notice.Details);
        Assert.Empty(console.Session.Blocks);
    }

    [AvaloniaFact]
    public async Task Enter_on_a_line_that_doesnt_bind_adds_a_notice_and_no_session_block()
    {
        MainWindow window = await ShowWindowAsync();
        ConsoleView console = window.Console;

        window.KeyTextInput("List Last");
        Assert.Equal(EnterAction.Run, console.Current?.Enter);
        PressEnter(window);

        NoticeBlock notice = Assert.IsType<NoticeBlock>(Assert.Single(console.Blocks));
        Assert.Equal(NoticeKind.Diagnostic, notice.Kind);
        Assert.NotEmpty(notice.Details);
        Assert.Empty(console.Session.Blocks);
    }

    [AvaloniaFact]
    public async Task A_failed_block_shows_its_error()
    {
        MainWindow window = await ShowWindowAsync();

        BlockViewModel block = await RunAsync(window, "Navigate Back");

        Assert.Equal(BlockState.Failed, block.State);
        Assert.True(block.IsFailed);
        ErrorItem error = Assert.IsType<ErrorItem>(Assert.Single(block.Items));
        Assert.Equal("core.no-earlier-folder", error.Code);
    }

    [AvaloniaFact]
    public async Task A_block_shows_the_first_200_items_and_offers_the_rest()
    {
        string[] names = [.. Enumerable.Range(1, 300).Select(i => $"file{i:D3}.txt")];
        MainWindow window = await ShowWindowAsync(FixtureHost.Files().AddEntries(FixtureHost.Here + @"\big", names));

        BlockViewModel block = await RunAsync(window, "List big");

        Assert.Equal(BlockState.Succeeded, block.State);
        Assert.Equal(BlockViewModel.FirstView, block.Items.Count);
        Assert.Equal(300, block.TotalCount);
        Assert.True(block.HasMore);
        Assert.Equal("Show all 300", block.ShowAllText);
        Assert.Equal(names[..200], block.Items.Cast<FileEntry>().Select(e => e.Name));
        Dispatcher.UIThread.RunJobs();
        string[] texts = [.. window.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible).Select(t => t.Text ?? string.Empty)];
        Assert.Contains("Show all 300", texts);
    }

    [AvaloniaTheory]
    [InlineData("?")]
    [InlineData("\"unbalanced")]
    [InlineData("a | b")]
    [InlineData("#1")]
    [InlineData("Stat")]
    [InlineData("..")]
    [InlineData("README.md")]
    [InlineData("Delete bin")]
    [InlineData("cd")]
    [InlineData("List Preview")]
    [InlineData("Navigate Up Home")]
    public async Task Enter_on_any_line_adds_one_entry(string line)
    {
        MainWindow window = await ShowWindowAsync();

        window.KeyTextInput(line);
        PressEnter(window);

        object entry = Assert.Single(window.Console.Blocks);
        if (entry is BlockViewModel block)
        {
            await block.Block.Completion.WaitAsync(Timeout, Token);
        }

        Dispatcher.UIThread.RunJobs();
        Assert.Single(window.Console.Blocks);
    }

    [AvaloniaFact]
    public async Task Enter_reads_the_line_again_against_the_settled_cache()
    {
        InMemoryFileSystem files = FixtureHost.Files();
        MainWindow window = await ShowWindowAsync(files);
        ConsoleView console = window.Console;
        var gate = new TaskCompletionSource();
        files.BeforeList = (folder, ct) => folder.EndsWith(@"\src", StringComparison.OrdinalIgnoreCase)
            ? new ValueTask(gate.Task.WaitAsync(ct))
            : ValueTask.CompletedTask;
        using var landed = new ManualResetEventSlim();
        console.Session.CachesChanged += (_, _) => landed.Set();

        // Cold, src\gone may exist, so Enter would run it.
        window.KeyTextInput(@"List src\gone");
        Assert.Equal(EnterAction.Run, console.Current?.Enter);

        // The listing lands, but the refresh it posts waits below input: Enter comes first. Waiting blocks the UI
        // thread and the key goes straight to the input line, so no dispatcher job runs before it.
        gate.SetResult();
        Assert.True(landed.Wait(Timeout, Token));
        console.InputBox.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter, Source = console.InputBox });

        Assert.IsType<NoticeBlock>(Assert.Single(console.Blocks));
        Assert.Empty(console.Session.Blocks);
    }

    [AvaloniaFact]
    public async Task A_running_block_shows_items_as_they_arrive_and_runs_off_the_ui_thread()
    {
        string big = FixtureHost.Here + @"\big";
        string[] names = [.. Enumerable.Range(1, 6).Select(i => $"file{i}.txt")];
        InMemoryFileSystem files = FixtureHost.Files().AddEntries(big, names);
        MainWindow window = await ShowWindowAsync(files);
        var reached = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        bool listedOnUiThread = false;
        files.BeforeList = (folder, _) =>
        {
            listedOnUiThread |= Dispatcher.UIThread.CheckAccess();
            return ValueTask.CompletedTask;
        };
        files.BeforeEntry = async (folder, index, cancellationToken) =>
        {
            if (string.Equals(folder, big, StringComparison.OrdinalIgnoreCase) && index == 3)
            {
                reached.TrySetResult();
                await gate.Task.WaitAsync(cancellationToken);
            }
        };

        window.KeyTextInput("List big");
        PressEnter(window);
        BlockViewModel block = Assert.IsType<BlockViewModel>(Assert.Single(window.Console.Blocks));
        await reached.Task.WaitAsync(Timeout, Token);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(BlockState.Running, block.State);
        Assert.True(block.IsActive);
        Assert.Equal(names[..3], block.Items.Cast<FileEntry>().Select(e => e.Name));

        gate.SetResult();
        await block.Block.Completion.WaitAsync(Timeout, Token);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(BlockState.Succeeded, block.State);
        Assert.False(block.IsActive);
        Assert.Equal(names, block.Items.Cast<FileEntry>().Select(e => e.Name));
        Assert.Equal("0 folders, 6 files", block.Summary);
        Assert.False(listedOnUiThread);
    }

    [AvaloniaFact]
    public async Task Error_rows_render_the_hint()
    {
        // An unexpected failure is an internal error whose hint carries the exception's text (§3.9).
        InMemoryFileSystem files = FixtureHost.Files();
        MainWindow window = await ShowWindowAsync(files);
        files.BeforeGet = (path, _) => path.EndsWith(@"\docs", StringComparison.OrdinalIgnoreCase)
            ? ValueTask.FromException(new InvalidOperationException("The test disk broke."))
            : ValueTask.CompletedTask;

        BlockViewModel block = await RunAsync(window, "List docs");
        using WriteableBitmap? frame = window.CaptureRenderedFrame();

        Assert.Equal(BlockState.Failed, block.State);
        ErrorItem error = Assert.IsType<ErrorItem>(Assert.Single(block.Items));
        Assert.Equal("internal-error", error.Code);
        Assert.NotNull(error.Hint);
        string[] texts = [.. window.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible).Select(t => t.Text ?? string.Empty)];
        Assert.Contains(error.Message, texts);
        Assert.Contains(error.Hint, texts);
    }

    [AvaloniaFact]
    public async Task Enter_on_an_empty_line_adds_no_block()
    {
        MainWindow window = await ShowWindowAsync();

        PressEnter(window);

        Assert.Empty(window.Console.Blocks);
        Assert.Empty(window.Console.Session.Blocks);
    }

    [AvaloniaFact]
    public async Task Blocks_are_numbered_in_order()
    {
        MainWindow window = await ShowWindowAsync();

        BlockViewModel first = await RunAsync(window, "List");
        BlockViewModel second = await RunAsync(window, "ls");

        Assert.Equal([1, 2], window.Console.Blocks.Cast<BlockViewModel>().Select(b => b.Number));
        Assert.Equal("#1  List", first.Header);
        Assert.Equal("#2  ls → List", second.Header);
    }

    [AvaloniaFact]
    public async Task Window_renders_a_frame_in_the_theme_background()
    {
        MainWindow window = await ShowWindowAsync();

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

    [AvaloniaFact]
    public async Task File_rows_render_with_their_columns()
    {
        MainWindow window = await ShowWindowAsync();

        await RunAsync(window, "List IncludeHidden");
        using WriteableBitmap? frame = window.CaptureRenderedFrame();

        Assert.NotNull(frame);
        string[] texts = [.. window.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible).Select(t => t.Text ?? string.Empty)];
        Assert.Contains("#1  List IncludeHidden", texts);
        Assert.Contains(".gitignore", texts);
        Assert.Contains("README.md", texts);
        Assert.Contains("9 B", texts);
        Assert.Contains("▸", texts);
    }

    [AvaloniaFact]
    public async Task Error_rows_render_their_message()
    {
        MainWindow window = await ShowWindowAsync();

        BlockViewModel block = await RunAsync(window, "Navigate Back");
        using WriteableBitmap? frame = window.CaptureRenderedFrame();

        Assert.NotNull(frame);
        ErrorItem error = Assert.IsType<ErrorItem>(Assert.Single(block.Items));
        string[] texts = [.. window.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible).Select(t => t.Text ?? string.Empty)];
        Assert.Contains(error.Message, texts);
    }
}
