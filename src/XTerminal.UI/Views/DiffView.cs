using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Media;
using XTerminal.Extensibility;

namespace XTerminal.UI.Views;

/// <summary>One row of the diff view: a hunk's header (<see cref="Line"/> null) or one of its lines.</summary>
/// <param name="Hunk">The hunk.</param>
/// <param name="Line">The line, or null for the header.</param>
public sealed record DiffRow(DiffHunk Hunk, DiffLine? Line)
{
    /// <summary>The row for a screen reader: <c>Added, line 12: text</c>, or for a header
    /// <c>Change at lines 1 to 3, now 1 to 4</c>.</summary>
    public string Name => Line switch
    {
        null => $"Change at {Left(Hunk.LeftStart, Hunk.LeftCount)}, now {Right(Hunk.RightStart, Hunk.RightCount)}",
        { Kind: DiffLineKind.Added } line => string.Create(CultureInfo.InvariantCulture, $"Added, line {line.RightLine}: {line.Text}"),
        { Kind: DiffLineKind.Removed } line => string.Create(CultureInfo.InvariantCulture, $"Removed, line {line.LeftLine}: {line.Text}"),
        { } line => string.Create(CultureInfo.InvariantCulture, $"Unchanged, line {line.RightLine}: {line.Text}"),
    };

    /// <summary>The glyph: <c>+</c>, <c>−</c> or a space.</summary>
    public string Glyph => Line?.Kind switch
    {
        DiffLineKind.Added => "+",
        DiffLineKind.Removed => "−",
        _ => " ",
    };

    private static string Left(int start, int count) => count switch
    {
        0 => string.Create(CultureInfo.InvariantCulture, $"no lines, after line {start}"),
        1 => string.Create(CultureInfo.InvariantCulture, $"line {start}"),
        _ => string.Create(CultureInfo.InvariantCulture, $"lines {start} to {start + count - 1}"),
    };

    private static string Right(int start, int count) => count switch
    {
        0 => "none",
        1 => start.ToString(CultureInfo.InvariantCulture),
        _ => string.Create(CultureInfo.InvariantCulture, $"{start} to {start + count - 1}"),
    };
}

/// <summary>The diff view (§6.2, D-088) of one <see cref="DiffDocument"/>: unified only. Per hunk its header, then one row
/// per line with the left and right line numbers, the glyph and the text on the added or removed background. The hunks are
/// flattened into one virtualized list. A note shows as a message line.</summary>
public sealed class DiffView : UserControl
{
    private readonly TextBlock _title;
    private readonly TextBlock _note;
    private readonly ItemsControl _rows;

    /// <summary>Creates the view; its data context is a <see cref="DiffDocument"/>.</summary>
    public DiffView()
    {
        _title = new TextBlock { TextTrimming = TextTrimming.CharacterEllipsis };
        _title.Classes.Add("muted");
        _title.Classes.Add("code");
        _note = new TextBlock { TextWrapping = TextWrapping.Wrap, IsVisible = false };
        _rows = new ItemsControl
        {
            ItemsPanel = new FuncTemplate<Panel?>(() => new VirtualizingStackPanel()),
            ItemTemplate = new FuncDataTemplate<DiffRow>((row, _) => Row(row)),
        };
        _rows.ContainerPrepared += (_, e) =>
        {
            if (e.Container.DataContext is DiffRow row)
            {
                AutomationProperties.SetName(e.Container, row.Name);
            }
        };
        AutomationProperties.SetName(_rows, "Changes");
        Content = new StackPanel { Spacing = 1, Children = { _title, _note, _rows } };
    }

    /// <summary>The rows control.</summary>
    public ItemsControl Rows => _rows;

    /// <summary>The note shown, or empty.</summary>
    public string Note => _note.IsVisible ? _note.Text ?? string.Empty : string.Empty;

    /// <inheritdoc/>
    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (DataContext is not DiffDocument diff)
        {
            _rows.ItemsSource = null;
            return;
        }

        _title.Text = $"{diff.LeftPath} → {diff.RightPath}";
        _note.Text = diff.Note ?? string.Empty;
        _note.IsVisible = diff.Note is not null;
        _rows.ItemsSource = diff.Hunks.SelectMany(h => h.Lines.Select(l => new DiffRow(h, l)).Prepend(new DiffRow(h, null))).ToList();
        AutomationProperties.SetName(this, $"Changes from {FileName(diff.LeftPath)} to {FileName(diff.RightPath)}");
    }

    private static string FileName(string path) => path[(path.LastIndexOfAny(['\\', '/']) + 1)..];

    private static NamedRow Row(DiffRow row)
    {
        if (row.Line is not { } line)
        {
            var header = new TextBlock { Text = row.Hunk.Header, Margin = new Thickness(0, 4, 0, 1) };
            header.Classes.Add("code");
            header.Classes.Add("muted");
            var border = new NamedRow { Child = header, ControlType = AutomationControlType.HeaderItem };
            AutomationProperties.SetName(border, row.Name);
            return border;
        }

        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("44,44,18,*") };
        string Number(int? n) => n?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;
        TextBlock left = Cell(Number(line.LeftLine), 0, "muted");
        left.TextAlignment = TextAlignment.Right;
        TextBlock right = Cell(Number(line.RightLine), 1, "muted");
        right.TextAlignment = TextAlignment.Right;
        TextBlock glyph = Cell(row.Glyph, 2, "glyph");
        glyph.Margin = new Thickness(6, 0, 0, 0);
        TextBlock text = Cell(line.Text, 3, null);
        grid.Children.Add(left);
        grid.Children.Add(right);
        grid.Children.Add(glyph);
        grid.Children.Add(text);
        var rowBorder = new NamedRow { Child = grid };
        if (line.Kind == DiffLineKind.Added)
        {
            rowBorder.Classes.Add("diff-added");
        }
        else if (line.Kind == DiffLineKind.Removed)
        {
            rowBorder.Classes.Add("diff-removed");
        }

        AutomationProperties.SetName(rowBorder, row.Name);
        return rowBorder;
    }

    private static TextBlock Cell(string text, int column, string? extraClass)
    {
        var cell = new TextBlock { Text = text, TextTrimming = TextTrimming.CharacterEllipsis };
        cell.Classes.Add("code");
        if (extraClass is not null)
        {
            cell.Classes.Add(extraClass);
        }

        Grid.SetColumn(cell, column);
        return cell;
    }
}
