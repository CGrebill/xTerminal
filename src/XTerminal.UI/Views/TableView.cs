using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using XTerminal.Core.Engine;
using XTerminal.Extensibility;

namespace XTerminal.UI.Views;

/// <summary>The table (§6.2, OP-01), also the file list and the match list: a header button per column (a click sorts
/// ascending, then descending, then not at all; Shift+click adds a key), a filter box over the first Text column, the
/// query's problems, and the first rows in a virtualized list. Double-click or Enter on a row asks for its default action.</summary>
public sealed class TableView : UserControl
{
    /// <summary>The file list's columns after the glyph: name, size, modified (D-088).</summary>
    private static readonly GridLength[] FileWidths = [new(1, GridUnitType.Star), new(90), new(130)];

    private readonly StackPanel _root;
    private readonly TextBox _filter;
    private readonly TextBlock _problems;
    private readonly ListBox _list;
    private readonly List<(Button Button, string Column)> _buttons = [];
    private Panel _header = new Grid();
    private TableRows? _rows;
    private bool _shift;

    /// <summary>Creates the view; its data context is a <see cref="TableRows"/>.</summary>
    public TableView()
    {
        _filter = new TextBox
        {
            Width = 260,
            HorizontalAlignment = HorizontalAlignment.Left,
            MinHeight = 24,
            Padding = new Thickness(6, 2),
        };
        _filter.TextChanged += (_, _) =>
        {
            if (_rows is not null)
            {
                _rows.FilterText = _filter.Text ?? string.Empty;
            }
        };
        _problems = new TextBlock { TextWrapping = TextWrapping.Wrap, IsVisible = false };
        _problems.Classes.Add("warning");
        _list = new ListBox { Background = Brushes.Transparent, SelectionMode = SelectionMode.Single, Padding = default };
        _list.Classes.Add("rows");
        // The Console scrolls; the list grows and virtualizes against the Console's viewport.
        ScrollViewer.SetVerticalScrollBarVisibility(_list, ScrollBarVisibility.Disabled);
        ScrollViewer.SetHorizontalScrollBarVisibility(_list, ScrollBarVisibility.Disabled);
        _list.ContainerPrepared += OnContainerPrepared;
        _list.DoubleTapped += OnDoubleTapped;
        // Tunnel: the list handles Enter itself once the key reaches it.
        _list.AddHandler(KeyDownEvent, OnListKeyDown, RoutingStrategies.Tunnel);
        _root = new StackPanel { Spacing = 2, Children = { _header, _filter, _problems, _list } };
        Content = _root;
    }

    /// <summary>The list of rows.</summary>
    public ListBox List => _list;

    /// <summary>The filter box.</summary>
    public TextBox FilterBox => _filter;

    /// <summary>The header buttons, in column order.</summary>
    public IReadOnlyList<Button> HeaderButtons => [.. _buttons.Select(b => b.Button)];

    /// <inheritdoc/>
    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_rows is not null)
        {
            _rows.SortChanged -= OnSortChanged;
            _rows.PropertyChanged -= OnRowsChanged;
        }

        _rows = DataContext as TableRows;
        _list.ItemsSource = null;
        if (_rows is null)
        {
            return;
        }

        BuildHeader(_rows);
        _filter.IsVisible = _rows.FilterColumn is not null;
        _filter.Text = _rows.FilterText;
        _filter.PlaceholderText = _rows.FilterName;
        AutomationProperties.SetName(_filter, _rows.FilterName);
        _list.DataTemplates.Clear();
        if (_rows.Kind == RowViewKind.MatchList)
        {
            _list.DataTemplates.Add(new FuncDataTemplate<MatchHeader>((header, _) => HeaderRow(header)));
            _list.DataTemplates.Add(new FuncDataTemplate<object>(item => item is IHasLocation, (item, _) => MatchRow(_rows, item)));
        }
        else if (_rows.Kind == RowViewKind.Table)
        {
            TableRows rows = _rows;
            _list.DataTemplates.Add(new FuncDataTemplate<object>(item => item is not null, (item, _) => TableRow(rows, item)));
        }

        // The file list uses the Console's FileEntry template (glyph, name, size, modified).
        _list.ItemsSource = _rows.Items;
        _rows.SortChanged += OnSortChanged;
        _rows.PropertyChanged += OnRowsChanged;
        ShowProblems();
    }

    private void OnRowsChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(TableRows.ProblemsText) or nameof(TableRows.HasProblems))
        {
            ShowProblems();
        }
    }

    private void ShowProblems()
    {
        _problems.Text = _rows?.ProblemsText ?? string.Empty;
        _problems.IsVisible = _rows?.HasProblems ?? false;
    }

    private void BuildHeader(TableRows rows)
    {
        _buttons.Clear();
        Panel header;
        IReadOnlyList<ItemColumn> columns = rows.Columns;
        switch (rows.Kind)
        {
            case RowViewKind.FileList:
                {
                    var grid = new Grid();
                    grid.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(18)));
                    for (int i = 0; i < columns.Count; i++)
                    {
                        grid.ColumnDefinitions.Add(new ColumnDefinition(i < FileWidths.Length ? FileWidths[i] : new GridLength(110)));
                        grid.Children.Add(HeaderButton(rows, columns[i], i + 1, alignRight: i > 0));
                    }

                    header = grid;
                    break;
                }

            case RowViewKind.Table:
                {
                    var grid = new Grid();
                    for (int i = 0; i < columns.Count; i++)
                    {
                        grid.ColumnDefinitions.Add(new ColumnDefinition(TableWidth(i)));
                        grid.Children.Add(HeaderButton(rows, columns[i], i, alignRight: i > 0 && IsRightAligned(columns[i])));
                    }

                    header = grid;
                    break;
                }

            default:
                {
                    var panel = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
                    foreach (ItemColumn column in columns)
                    {
                        panel.Children.Add(HeaderButton(rows, column, -1, alignRight: false));
                    }

                    header = panel;
                    break;
                }
        }

        _root.Children[_root.Children.IndexOf(_header)] = header;
        _header = header;
    }

    private Button HeaderButton(TableRows rows, ItemColumn column, int gridColumn, bool alignRight)
    {
        var button = new Button
        {
            Background = Brushes.Transparent,
            BorderThickness = default,
            Padding = new Thickness(4, 0),
            MinHeight = 20,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = alignRight ? HorizontalAlignment.Right : HorizontalAlignment.Left,
        };
        button.Classes.Add("header");
        if (gridColumn >= 0)
        {
            Grid.SetColumn(button, gridColumn);
        }

        button.AddHandler(PointerPressedEvent, (_, e) => _shift = e.KeyModifiers.HasFlag(KeyModifiers.Shift), RoutingStrategies.Tunnel);
        button.AddHandler(KeyDownEvent, (_, e) => _shift = e.KeyModifiers.HasFlag(KeyModifiers.Shift), RoutingStrategies.Tunnel);
        button.Click += (_, e) =>
        {
            e.Handled = true;
            bool add = _shift;
            _shift = false;
            rows.ToggleSort(column.Name, add);
        };
        _buttons.Add((button, column.Name));
        Label(rows, button, column.Name);
        return button;
    }

    private static void Label(TableRows rows, Button button, string column)
    {
        button.Content = rows.SortButtonText(column);
        AutomationProperties.SetName(button, rows.SortButtonName(column));
        AutomationProperties.SetHelpText(button, rows.SortButtonHelp(column));
    }

    private void OnSortChanged(object? sender, EventArgs e)
    {
        if (_rows is null)
        {
            return;
        }

        foreach ((Button button, string column) in _buttons)
        {
            Label(_rows, button, column);
        }
    }

    private void OnContainerPrepared(object? sender, ContainerPreparedEventArgs e)
    {
        object? item = e.Container.DataContext ?? (e.Container as ContentControl)?.Content;
        if (_rows is null || item is null)
        {
            return;
        }

        AutomationProperties.SetName(e.Container, _rows.RowName(item));
        AutomationProperties.SetHelpText(e.Container, _rows.RowHelp(item));
    }

    private void OnDoubleTapped(object? sender, TappedEventArgs e)
    {
        if ((e.Source as Visual)?.FindAncestorOfType<ListBoxItem>(includeSelf: true) is { } container
            && (container.DataContext ?? container.Content) is { } item and not MatchHeader)
        {
            e.Handled = true;
            ItemAction.Raise(this, item);
        }
    }

    private void OnListKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key is Key.Enter or Key.Return && e.KeyModifiers == KeyModifiers.None && _list.SelectedItem is { } item and not MatchHeader)
        {
            e.Handled = true;
            ItemAction.Raise(this, item);
        }
    }

    private static GridLength TableWidth(int index) => index == 0 ? new GridLength(1, GridUnitType.Star) : new GridLength(140);

    private static bool IsRightAligned(ItemColumn column) => column.Kind is ColumnKind.Number or ColumnKind.Time;

    /// <summary>A generic table row: one cell per column.</summary>
    private static Grid TableRow(TableRows rows, object item)
    {
        var grid = new Grid();
        IReadOnlyList<ItemColumn> columns = rows.Columns;
        for (int i = 0; i < columns.Count; i++)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition(TableWidth(i)));
            var cell = new TextBlock
            {
                Text = ItemFormats.FormatValue(columns[i], columns[i].Value(item)),
                TextTrimming = TextTrimming.CharacterEllipsis,
                TextAlignment = i > 0 && IsRightAligned(columns[i]) ? TextAlignment.Right : TextAlignment.Left,
                Margin = new Thickness(4, 0),
            };
            cell.Classes.Add(i == 0 ? "code" : "muted");
            Grid.SetColumn(cell, i);
            grid.Children.Add(cell);
        }

        return grid;
    }

    /// <summary>A file header in the match list: the file, and how many matches follow.</summary>
    private static DockPanel HeaderRow(MatchHeader header)
    {
        var count = new TextBlock { Text = header.Count == 1 ? "1 match" : $"{header.Count} matches", Margin = new Thickness(12, 0, 0, 0) };
        count.Classes.Add("muted");
        DockPanel.SetDock(count, Dock.Right);
        var name = new TextBlock { Text = header.Display, FontWeight = FontWeight.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis };
        name.Classes.Add("code");
        return new DockPanel { Margin = new Thickness(0, 4, 0, 0), Children = { count, name } };
    }

    /// <summary>A match row: <c>Line:Column</c>, then the line with the match marked.</summary>
    private static DockPanel MatchRow(TableRows rows, object item)
    {
        var location = (IHasLocation)item;
        var position = new TextBlock
        {
            Text = location.Column is { } c ? $"{location.Line}:{c}" : location.Line.ToString(System.Globalization.CultureInfo.InvariantCulture),
            Width = 70,
            TextAlignment = TextAlignment.Right,
            Margin = new Thickness(0, 0, 10, 0),
        };
        position.Classes.Add("muted");
        position.Classes.Add("code");
        DockPanel.SetDock(position, Dock.Left);
        var text = new TextBlock { TextTrimming = TextTrimming.CharacterEllipsis };
        text.Classes.Add("code");
        string preview = TableRows.MatchText(item);
        if (item is TextMatch match && MatchRange(match) is (int start, int length))
        {
            text.Inlines =
            [
                new Run(preview[..start]),
                Marked(preview.Substring(start, length)),
                new Run(preview[(start + length)..]),
            ];
        }
        else
        {
            text.Text = preview;
        }

        return new DockPanel { Children = { position, text } };
    }

    private static Run Marked(string text)
    {
        var run = new Run(text) { FontWeight = FontWeight.Bold };
        run.Classes.Add("match");
        return run;
    }

    /// <summary>Where the match is in the preview. A preview cut to 400 characters starts before the match by a known
    /// margin unless the match is near the line's end, which the item doesn't say; then nothing is marked.</summary>
    internal static (int Start, int Length)? MatchRange(TextMatch match)
    {
        const int PreviewLength = 400;
        int index = match.Column - 1;
        int length = match.Length;
        if (index < 0 || length <= 0)
        {
            return null;
        }

        // Not cut, or cut from the line's start: the preview starts where the line does.
        if (match.Preview.Length < PreviewLength || index - ((PreviewLength - Math.Min(length, PreviewLength)) / 2) <= 0)
        {
            return index + length <= match.Preview.Length ? (index, length) : null;
        }

        return null;
    }
}
