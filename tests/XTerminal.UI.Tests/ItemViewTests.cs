using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using XTerminal.Core.Engine;
using XTerminal.Core.Language;
using XTerminal.Core.Results;
using XTerminal.Core.Tests.Fakes;
using XTerminal.Extensibility;
using XTerminal.Modules.Tests.Fixtures;
using XTerminal.UI.Views;
using TableView = XTerminal.UI.Views.TableView;

namespace XTerminal.UI.Tests;

/// <summary>Slice 3's views in the Console (build plan 6.6, 6.7): the table's sort and filter, the tree, the match list
/// and its default action, code, images, diffs, links, and their automation names.</summary>
public sealed class ItemViewTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static string Path(string relative) => FixtureHost.Here + @"\" + relative;

    [AvaloniaFact]
    public async Task List_header_click_sorts_by_size_and_the_filter_box_filters()
    {
        MainWindow window = await ConsoleViewTests.ShowWindowAsync();
        BlockViewModel block = await ConsoleViewTests.RunAsync(window, "List");
        TableView table = Single<TableView>(window, block);
        Button size = table.HeaderButtons[1];

        Assert.Equal(["Name", "Size", "Modified"], table.HeaderButtons.Select(b => b.Content as string));
        Assert.Equal("Sort by Size, ascending", AutomationProperties.GetName(size));
        Assert.Equal("Filter by Name", AutomationProperties.GetName(table.FilterBox));

        Click(size);
        Click(size);
        FileEntry[] all = [.. block.Items.Cast<FileEntry>()];
        string[] largestFirst = [.. all.OrderBy(e => e.Length is null).ThenByDescending(e => e.Length).Select(e => e.Name)];
        await UntilAsync(() => RowNames(table).SequenceEqual(largestFirst));

        Assert.Equal("Stop sorting by Size", AutomationProperties.GetName(size));
        Assert.Equal("Size ▼", size.Content);
        Assert.Equal([new SortKey("Size", Descending: true)], block.Block.Query.Sort);

        table.FilterBox.Text = "read";
        await UntilAsync(() => RowNames(table).SequenceEqual(["README.md"]));

        ItemQuery query = block.Block.Query;
        Assert.Equal([new SortKey("Size", Descending: true)], query.Sort);
        ColumnFilter filter = Assert.Single(query.Filters);
        Assert.Equal(("Name", FilterOperator.Contains, "read"), (filter.Column, filter.Operator, filter.Value));
        ListBoxItem row = Assert.Single(Realized<ListBoxItem>(table));
        Assert.Equal("README.md", AutomationProperties.GetName(row));
        Assert.StartsWith("Name: README.md, Size: ", AutomationProperties.GetHelpText(row), StringComparison.Ordinal);
    }

    [AvaloniaFact]
    public async Task A_first_header_click_sorts_ascending_and_the_button_says_what_comes_next()
    {
        MainWindow window = await ConsoleViewTests.ShowWindowAsync();
        BlockViewModel block = await ConsoleViewTests.RunAsync(window, "List");
        TableView table = Single<TableView>(window, block);
        Button size = table.HeaderButtons[1];

        Click(size);
        FileEntry[] all = [.. block.Items.Cast<FileEntry>()];
        string[] smallestFirst = [.. all.OrderBy(e => e.Length is null).ThenBy(e => e.Length).Select(e => e.Name)];
        await UntilAsync(() => RowNames(table).SequenceEqual(smallestFirst));

        Assert.Equal("Sort by Size, descending", AutomationProperties.GetName(size));
        Assert.Equal([new SortKey("Size")], block.Block.Query.Sort);
    }

    [AvaloniaFact]
    public async Task The_table_shows_the_first_200_rows_and_virtualizes_them()
    {
        string[] names = [.. Enumerable.Range(1, 300).Select(i => $"file{i:D3}.txt")];
        MainWindow window = await ConsoleViewTests.ShowWindowAsync(FixtureHost.Files().AddEntries(FixtureHost.Here + @"\big", names));

        BlockViewModel block = await ConsoleViewTests.RunAsync(window, "List big");
        TableView table = Single<TableView>(window, block);

        Assert.Equal(BlockViewModel.FirstView, table.List.ItemCount);
        Assert.Equal("Show all 300", block.ShowAllText);
        Assert.InRange(Realized<ListBoxItem>(table).Length, 1, 120);
    }

    [AvaloniaFact]
    public async Task List_Tree_shows_a_tree_with_its_top_items_expanded_and_folders_first()
    {
        MainWindow window = await ConsoleViewTests.ShowWindowAsync();

        BlockViewModel block = await ConsoleViewTests.RunAsync(window, "List Tree");
        TreeRowsView view = Single<TreeRowsView>(window, block);
        TreeViewItem[] top = [.. view.Tree.GetRealizedContainers().OfType<TreeViewItem>()];

        Assert.Equal(["src", "tests", "docs", "app.slnx", "README.md"], top.Select(t => ((TreeIndexNode)t.DataContext!).Name));
        Assert.All(top.Where(t => ((TreeIndexNode)t.DataContext!).Children.Count > 0), t => Assert.True(t.IsExpanded));
        Assert.Equal("src, folder", AutomationProperties.GetName(top[0]));
        TreeViewItem app = Assert.Single(Realized<TreeViewItem>(view), t => ((TreeIndexNode)t.DataContext!).Name == "App");
        Assert.False(app.IsExpanded);
        Assert.Equal(1, ((TreeIndexNode)app.DataContext!).Depth);
        // Collapsed: its children have no containers yet.
        Assert.DoesNotContain(Realized<TreeViewItem>(view), t => ((TreeIndexNode)t.DataContext!).Name == "Program.cs");
        Assert.False(block.HasMore);
    }

    [AvaloniaFact]
    public async Task A_partial_tree_node_reads_not_listed()
    {
        string[] names = [.. Enumerable.Range(1, 10_001).Select(i => $"f{i:D5}.txt")];
        MainWindow window = await ConsoleViewTests.ShowWindowAsync(FixtureHost.Files().AddEntries(FixtureHost.Here + @"\big", names));

        BlockViewModel block = await ConsoleViewTests.RunAsync(window, "List Tree");
        TreeRowsView view = Single<TreeRowsView>(window, block);
        TreeViewItem big = Assert.Single(Realized<TreeViewItem>(view), t => ((TreeIndexNode)t.DataContext!).Name == "big");

        Assert.Equal("big, folder, not listed", AutomationProperties.GetName(big));
        Assert.Contains("not listed", Texts(big));
        Assert.Contains(block.Others.OfType<MessageItem>(), m => m.Text.StartsWith("Stopped after 10,000 entries.", StringComparison.Ordinal));
        // Virtualized: the expanded folder realizes what shows, not its thousands of files.
        Assert.InRange(Realized<TreeViewItem>(view).Length, 1, 300);
    }

    [AvaloniaFact]
    public async Task Up_and_Down_move_through_the_tree_past_what_is_realized()
    {
        string[] names = [.. Enumerable.Range(1, 2_000).Select(i => $"f{i:D5}.txt")];
        MainWindow window = await ConsoleViewTests.ShowWindowAsync(FixtureHost.Files().AddEntries(FixtureHost.Here + @"\big", names));
        BlockViewModel block = await ConsoleViewTests.RunAsync(window, "List Tree");
        window.Console.GetVisualDescendants().OfType<ScrollViewer>().First(s => s.Name == "BlockScroller").Offset = default;
        TreeRowsView view = Single<TreeRowsView>(window, block);
        TreeViewItem edge = Realized<TreeViewItem>(view).Where(t => ((TreeIndexNode)t.DataContext!).Name.StartsWith('f'))
            .MaxBy(t => ((TreeIndexNode)t.DataContext!).Name)!;
        int start = int.Parse(((TreeIndexNode)edge.DataContext!).Name[1..6], System.Globalization.CultureInfo.InvariantCulture);
        view.Tree.SelectedItem = edge.DataContext;
        edge.Focus();

        for (int i = 0; i < 10; i++)
        {
            window.KeyPress(Key.Down, RawInputModifiers.None, PhysicalKey.ArrowDown, null);
        }

        Dispatcher.UIThread.RunJobs();
        TreeIndexNode selected = Assert.IsType<TreeIndexNode>(view.Tree.SelectedItem);
        Assert.Equal($"f{start + 10:D5}.txt", selected.Name);
        Assert.Same(selected, (window.FocusManager?.GetFocusedElement() as Control)?.DataContext);

        for (int i = 0; i < 3; i++)
        {
            window.KeyPress(Key.Up, RawInputModifiers.None, PhysicalKey.ArrowUp, null);
        }

        Dispatcher.UIThread.RunJobs();
        Assert.Equal($"f{start + 7:D5}.txt", Assert.IsType<TreeIndexNode>(view.Tree.SelectedItem).Name);
    }

    [AvaloniaFact]
    public async Task Find_text_groups_matches_under_their_file_and_double_click_opens_the_file()
    {
        var shell = new FakeShellOpen();
        MainWindow window = await ConsoleViewTests.ShowWindowAsync(shell: shell);

        BlockViewModel block = await ConsoleViewTests.RunAsync(window, "Find \"TODO\"");
        TableView table = Single<TableView>(window, block);
        ListBoxItem[] rows = Realized<ListBoxItem>(table);

        Assert.Equal(2, rows.Length);
        Assert.IsType<MatchHeader>(rows[0].DataContext);
        Assert.Equal("docs\\guide.md, 1 match", AutomationProperties.GetName(rows[0]));
        Assert.Contains("docs\\guide.md", Texts(rows[0]));
        TextMatch match = Assert.IsType<TextMatch>(rows[1].DataContext);
        Assert.Equal(@"docs\guide.md line 3: TODO: step two", AutomationProperties.GetName(rows[1]));
        Assert.Contains("3:1", Texts(rows[1]));

        DoubleClick(window, rows[1]);
        BlockViewModel open = Assert.IsType<BlockViewModel>(window.Console.Blocks[^1]);
        await open.Block.Completion.WaitAsync(Timeout, Token);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(2, open.Number);
        Assert.Equal(@"#2  Open C:\src\app\docs\guide.md", open.Header);
        Assert.Equal(Invoker.Action, open.Block.Invoker);
        Assert.Equal(BlockState.Succeeded, open.State);
        Assert.Equal([match.Path], shell.Opened);
    }

    [AvaloniaFact]
    public async Task Ctrl_c_on_a_selected_row_copies_it()
    {
        // §5.5 rule 1 inside a block: a selected row copies as its text; Ctrl+C goes no further.
        MainWindow window = await ConsoleViewTests.ShowWindowAsync();
        BlockViewModel block = await ConsoleViewTests.RunAsync(window, "List");
        TableView table = Single<TableView>(window, block);

        table.List.SelectedIndex = 4;
        Dispatcher.UIThread.RunJobs();
        Assert.IsType<ListBoxItem>(table.List.ContainerFromIndex(4)).Focus();
        window.KeyPress(Key.C, RawInputModifiers.Control, PhysicalKey.C, "c");
        window.KeyRelease(Key.C, RawInputModifiers.Control, PhysicalKey.C, "c");
        Dispatcher.UIThread.RunJobs();

        IResultItem row = Assert.IsAssignableFrom<IResultItem>(table.List.SelectedItem);
        Assert.Equal(row.ToText(), await window.Clipboard!.TryGetTextAsync());
    }

    [AvaloniaFact]
    public async Task Enter_on_a_selected_file_row_opens_it()
    {
        var shell = new FakeShellOpen();
        MainWindow window = await ConsoleViewTests.ShowWindowAsync(shell: shell);
        BlockViewModel block = await ConsoleViewTests.RunAsync(window, "List");
        TableView table = Single<TableView>(window, block);

        table.List.SelectedIndex = 4;
        Dispatcher.UIThread.RunJobs();
        ListBoxItem selected = Assert.IsType<ListBoxItem>(table.List.ContainerFromIndex(4));
        selected.Focus();
        window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
        BlockViewModel open = Assert.IsType<BlockViewModel>(window.Console.Blocks[^1]);
        await open.Block.Completion.WaitAsync(Timeout, Token);

        Assert.Equal(@"#2  Open C:\src\app\README.md", open.Header);
        Assert.Equal([Path("README.md")], shell.Opened);
    }

    [AvaloniaFact]
    public async Task View_text_shows_a_code_segment_with_line_numbers()
    {
        MainWindow window = await ConsoleViewTests.ShowWindowAsync();

        BlockViewModel block = await ConsoleViewTests.RunAsync(window, @"View docs\guide.md");
        CodeView code = Single<CodeView>(window, block);

        Assert.Equal("1\n2\n3", code.GutterText);
        Assert.Equal("# Guide\nStep one\nTODO: step two", code.Text.Text);
        Assert.Equal("Lines 1 to 3 of guide.md", AutomationProperties.GetName(code));
    }

    [AvaloniaFact]
    public void A_line_over_10000_characters_is_shown_cut()
    {
        string line = new('x', 10_500);
        var window = new Window { Content = new CodeView { DataContext = new CodeItem("short\n" + line, "txt", @"C:\a\long.txt", 7) } };
        window.Show();
        var code = (CodeView)window.Content!;

        Assert.Equal("7\n8", code.GutterText);
        Assert.Equal("short\n" + line[..CodeView.MaxLineLength] + "…", code.Text.Text);
        Assert.Equal("Lines 7 to 8 of long.txt", AutomationProperties.GetName(code));
    }

    [AvaloniaFact]
    public async Task View_image_decodes_it_off_the_ui_thread()
    {
        MainWindow window = await ConsoleViewTests.ShowWindowAsync();

        BlockViewModel block = await ConsoleViewTests.RunAsync(window, @"View docs\logo.png");
        ImageView image = Single<ImageView>(window, block);
        Bitmap? decoded = await image.Decoded.WaitAsync(Timeout, Token);
        Dispatcher.UIThread.RunJobs();

        Assert.True(image.DecodeStarted);
        Assert.NotNull(decoded);
        Bitmap shown = Assert.IsType<Bitmap>(image.Image.Source);
        Assert.Equal(new PixelSize(4, 4), shown.PixelSize);
        Assert.Equal("Image: PNG, 4 × 4 pixels, logo.png", AutomationProperties.GetName(image));
        Assert.Equal(string.Empty, image.Message);
    }

    [AvaloniaFact]
    public void An_image_over_the_cap_says_so_without_decoding()
    {
        // The fixture's PNG with its header's width and height set to 20,000: over 16,384 a side.
        byte[] bytes = [.. FixtureHost.Logo];
        System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(bytes.AsSpan(16), 20_000);
        System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(bytes.AsSpan(20), 20_000);
        var view = new ImageView { DataContext = new ImageResult(bytes, "image/png", 4, 4, @"C:\a\huge.png") };
        var window = new Window { Content = view };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.Equal("Too large to show (20000 × 20000)", view.Message);
        Assert.False(view.DecodeStarted);
        Assert.Null(view.Image.Source);
    }

    [AvaloniaFact]
    public async Task Compare_shows_added_and_removed_rows_with_their_glyphs()
    {
        MainWindow window = await ConsoleViewTests.ShowWindowAsync();

        BlockViewModel added = await ConsoleViewTests.RunAsync(window, @"Compare docs\guide.old.md docs\guide.md");
        BlockViewModel removed = await ConsoleViewTests.RunAsync(window, @"Compare docs\guide.md docs\guide.old.md");
        Dispatcher.UIThread.RunJobs();
        DiffView first = Single<DiffView>(window, added);
        DiffView second = Single<DiffView>(window, removed);
        string[] addedNames = [.. DiffRowNames(first)];
        string[] removedNames = [.. DiffRowNames(second)];

        Assert.Equal(
            ["Change at lines 1 to 2, now 1 to 3", "Unchanged, line 1: # Guide", "Unchanged, line 2: Step one", "Added, line 3: TODO: step two"],
            addedNames);
        Assert.Equal("Removed, line 3: TODO: step two", removedNames[^1]);
        Assert.Contains("+", RowTexts(first));
        Assert.Contains("−", RowTexts(second));
        Assert.Contains("@@ -1,2 +1,3 @@", RowTexts(first));
    }

    [AvaloniaFact]
    public async Task A_link_opens_with_ctrl_click_and_ctrl_enter_but_not_a_plain_click()
    {
        var shell = new FakeShellOpen();
        InMemoryFileSystem files = FixtureHost.Files().AddBytes(Path("data.bin"), [0x4D, 0x5A, 0x00, 0x00, 0x01, 0x02, 0x00, 0x00]);
        MainWindow window = await ConsoleViewTests.ShowWindowAsync(files, shell: shell);

        BlockViewModel block = await ConsoleViewTests.RunAsync(window, "View data.bin");
        LinkView link = Single<LinkView>(window, block);
        PropertiesView card = Single<PropertiesView>(window, block);

        Assert.Equal(Path("data.bin"), link.TargetText);
        Assert.Contains(Path("data.bin"), Texts(link));
        Assert.Equal(Path("data.bin"), ToolTip.GetTip(link));
        Assert.Equal("Link: Open data.bin in its default app", AutomationProperties.GetName(link));
        Assert.Equal(Path("data.bin") + ". Ctrl+click to open", AutomationProperties.GetHelpText(link));
        Assert.Equal("data.bin", AutomationProperties.GetName(card));
        Assert.All(card.Rows, r => Assert.Contains(": ", AutomationProperties.GetName(r), StringComparison.Ordinal));

        Point center = link.TranslatePoint(new Point(link.Bounds.Width / 2, link.Bounds.Height / 2), window)!.Value;
        window.MouseDown(center, MouseButton.Left, RawInputModifiers.None);
        window.MouseUp(center, MouseButton.Left, RawInputModifiers.None);
        Dispatcher.UIThread.RunJobs();
        Assert.Single(window.Console.Blocks);
        Assert.True(link.IsFocused);

        window.MouseDown(center, MouseButton.Left, RawInputModifiers.Control);
        window.MouseUp(center, MouseButton.Left, RawInputModifiers.Control);
        BlockViewModel byClick = Assert.IsType<BlockViewModel>(window.Console.Blocks[^1]);
        await byClick.Block.Completion.WaitAsync(Timeout, Token);

        link.Focus();
        window.KeyPress(Key.Enter, RawInputModifiers.Control, PhysicalKey.Enter, null);
        BlockViewModel byKey = Assert.IsType<BlockViewModel>(window.Console.Blocks[^1]);
        await byKey.Block.Completion.WaitAsync(Timeout, Token);

        Assert.Equal(3, window.Console.Blocks.Count);
        Assert.Equal(@"#2  Open C:\src\app\data.bin", byClick.Header);
        Assert.Equal(@"#3  Open C:\src\app\data.bin", byKey.Header);
        Assert.Equal([Path("data.bin"), Path("data.bin")], shell.Opened);
    }

    [AvaloniaFact]
    public async Task Every_realized_view_part_has_an_automation_name()
    {
        InMemoryFileSystem files = FixtureHost.Files().AddBytes(Path("data.bin"), [0x4D, 0x5A, 0x00, 0x00, 0x01, 0x02, 0x00, 0x00]);
        MainWindow window = await ConsoleViewTests.ShowWindowAsync(files);
        foreach (string line in new[]
        {
            "List", "List Tree", "Find \"TODO\"", @"View docs\guide.md", @"View docs\logo.png",
            @"Compare docs\guide.old.md docs\guide.md", "View data.bin",
        })
        {
            await ConsoleViewTests.RunAsync(window, line);
        }

        Dispatcher.UIThread.RunJobs();
        Control[] parts =
        [
            .. Realized<ListBoxItem>(window.Console),
            .. Realized<TreeViewItem>(window.Console),
            .. window.Console.GetVisualDescendants().OfType<TableView>().SelectMany(t => t.HeaderButtons),
            .. window.Console.GetVisualDescendants().OfType<TableView>().Select(t => t.FilterBox),
            .. window.Console.GetVisualDescendants().OfType<LinkView>(),
            .. window.Console.GetVisualDescendants().OfType<CodeView>(),
            .. window.Console.GetVisualDescendants().OfType<ImageView>(),
            .. window.Console.GetVisualDescendants().OfType<PropertiesView>(),
            .. window.Console.GetVisualDescendants().OfType<PropertiesView>().SelectMany(p => p.Rows),
            .. window.Console.GetVisualDescendants().OfType<DiffView>().SelectMany(d => d.Rows.GetVisualDescendants().OfType<NamedRow>()),
        ];

        Assert.True(parts.Length > 20, $"Only {parts.Length} parts were realized.");
        Assert.All(parts, p =>
        {
            // What a screen reader gets: a control element with a name.
            Assert.False(string.IsNullOrWhiteSpace(AutomationProperties.GetName(p)), $"{p.GetType().Name} has no AutomationProperties.Name.");
            AutomationPeer peer = ControlAutomationPeer.CreatePeerForElement(p);
            Assert.False(string.IsNullOrWhiteSpace(peer.GetName()), $"{p.GetType().Name} has no name.");
            Assert.True(peer.IsControlElement(), $"{p.GetType().Name} ({peer.GetName()}) isn't a control element.");
        });
        Assert.Equal(AutomationControlType.Hyperlink, ControlAutomationPeer.CreatePeerForElement(parts.OfType<LinkView>().Single()).GetAutomationControlType());
    }

    /// <summary>The one control of a type in a block's container.</summary>
    private static T Single<T>(MainWindow window, BlockViewModel block)
        where T : Control
    {
        Dispatcher.UIThread.RunJobs();
        Control container = window.Console.ContainerOf(block) ?? throw new InvalidOperationException($"#{block.Number} isn't shown.");
        return Assert.Single(container.GetVisualDescendants().OfType<T>());
    }

    private static T[] Realized<T>(Visual root)
        where T : Control
    {
        Dispatcher.UIThread.RunJobs();
        return [.. root.GetVisualDescendants().OfType<T>().Where(c => c.IsEffectivelyVisible)];
    }

    private static string[] RowNames(TableView table)
    {
        Dispatcher.UIThread.RunJobs();
        return [.. table.List.Items.Cast<object>().Select(ItemFormats.TextOf)];
    }

    private static IEnumerable<string> DiffRowNames(DiffView diff) =>
        diff.Rows.GetRealizedContainers().Select(c => AutomationProperties.GetName(c) ?? string.Empty);

    private static string[] RowTexts(DiffView diff) => Texts(diff.Rows);

    private static string[] Texts(Visual root) =>
        [.. root.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible).Select(t => t.Text ?? string.Empty)];

    private static void Click(Button button)
    {
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent, button));
        Dispatcher.UIThread.RunJobs();
    }

    private static void DoubleClick(MainWindow window, Control target)
    {
        Point center = target.TranslatePoint(new Point(target.Bounds.Width / 2, target.Bounds.Height / 2), window)!.Value;
        for (int i = 0; i < 2; i++)
        {
            window.MouseDown(center, MouseButton.Left, RawInputModifiers.None);
            window.MouseUp(center, MouseButton.Left, RawInputModifiers.None);
        }

        Dispatcher.UIThread.RunJobs();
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
}
