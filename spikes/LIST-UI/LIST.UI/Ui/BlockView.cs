using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using XTerminal.Spikes.List.Model;

namespace XTerminal.Spikes.List.Ui;

/// <summary>
/// The controls for one realized block: header, then a body chosen by kind, or a one-line summary when
/// collapsed. Built when the virtualizing list realizes the block and dropped when it leaves (§6.3).
/// Click the header to collapse or expand.
/// </summary>
public sealed class BlockView : Border
{
    /// <summary>Tables and file lists show this many rows inline, then "Show all" (§6.3).</summary>
    public const int InlineRows = 200;

    private readonly Block _block;
    private readonly int _textRegionLines;

    public BlockView(Block block, int textRegionLines)
    {
        _block = block;
        _textRegionLines = textRegionLines;
        Margin = new Thickness(8, 3);
        Padding = new Thickness(0, 4, 8, 6);
        Background = Look.BlockBackground;
        CornerRadius = new CornerRadius(4);
        BorderThickness = new Thickness(3, 0, 0, 0);
        BorderBrush = block.IsRunning ? Look.Accent : block.Failed ? Look.Failed : Look.Ok;
        Build();
    }

    public static Control CreateRow(IReadOnlyList<string> cells, IBrush brush)
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("260,100,110,150,*"), Margin = new Thickness(12, 0, 0, 0) };
        for (var i = 0; i < cells.Count; i++)
        {
            var text = new TextBlock { Text = cells[i], Foreground = brush, FontSize = Look.FontSize, TextTrimming = TextTrimming.CharacterEllipsis };
            Grid.SetColumn(text, i);
            grid.Children.Add(text);
        }

        return grid;
    }

    private void Build()
    {
        var panel = new StackPanel { Spacing = 2 };
        var header = new DockPanel { Margin = new Thickness(8, 0, 0, 2), Background = Brushes.Transparent, Cursor = new Cursor(StandardCursorType.Hand) };
        var glyph = _block.IsRunning ? "⟳" : _block.Failed ? "✗" : "✓";
        var right = new TextBlock { Text = $"{_block.Here}   {_block.Duration.TotalSeconds:F1}s", Foreground = Look.Dim, FontSize = 12 };
        DockPanel.SetDock(right, Dock.Right);
        header.Children.Add(right);
        header.Children.Add(new TextBlock
        {
            Text = $"{glyph} #{_block.Number}  {_block.Input}",
            FontFamily = Look.Mono,
            FontSize = Look.FontSize,
            Foreground = Look.Text,
            FontWeight = FontWeight.SemiBold,
        });
        header.PointerPressed += (_, e) =>
        {
            _block.IsCollapsed = !_block.IsCollapsed;
            Build();
            e.Handled = true;
        };
        panel.Children.Add(header);
        if (_block.IsCollapsed)
        {
            var noun = _block.Kind == BlockKind.Text ? "lines" : _block.Kind == BlockKind.Table ? "rows" : "entries";
            panel.Children.Add(new TextBlock { Text = $"{_block.ItemCount:N0} {noun} (collapsed)", Foreground = Look.Dim, Margin = new Thickness(12, 0, 0, 0) });
        }
        else if (!_block.BodyInSegments)
        {
            panel.Children.Add(CreateBody());
        }

        Child = panel;
    }

    private Control CreateBody()
    {
        switch (_block.Kind)
        {
            case BlockKind.Text:
                return new TextLinesView(_block.Text!, _block.IsRunning ? _textRegionLines : 0);
            case BlockKind.Table:
                {
                    var rows = _block.Rows!;
                    var list = new StackPanel();
                    list.Children.Add(CreateRow(["Name", "Status", "Number", "When", "Detail"], Look.Dim));
                    foreach (var row in rows.Take(InlineRows))
                    {
                        list.Children.Add(CreateRow([row.Name, row.Status, row.Number.ToString("N0", CultureInfo.InvariantCulture), row.When.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture), row.Detail], Look.Text));
                    }

                    AddShowAll(list, rows.Count);
                    return list;
                }

            default:
                {
                    var files = _block.Files!;
                    var list = new StackPanel();
                    foreach (var file in files.Take(InlineRows))
                    {
                        list.Children.Add(CreateRow(
                            [(file.IsFolder ? "📁 " : "📄 ") + file.Name, file.GitBadge.ToString(), file.IsFolder ? "" : $"{file.Size / 1024.0:N1} KB", file.Modified.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture), ""],
                            file.IsFolder ? Look.Accent : Look.Text));
                    }

                    AddShowAll(list, files.Count);
                    return list;
                }
        }
    }

    private static void AddShowAll(StackPanel list, int count)
    {
        if (count > InlineRows)
        {
            list.Children.Add(new Button { Content = $"Show all {count:N0}", Margin = new Thickness(12, 4, 0, 0), Padding = new Thickness(8, 2) });
        }
    }
}
