using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Styling;
using Avalonia.VisualTree;
using XTerminal.Spikes.List.Model;

namespace XTerminal.Spikes.List.Ui;

/// <summary>
/// The full virtualized view of a large collection (§6.3 "Show all"): a stock <see cref="ListBox"/> with its
/// default <see cref="VirtualizingStackPanel"/> and recycled row controls. No third-party grid.
/// </summary>
public sealed class BigTableView : DockPanel
{
    public BigTableView(IReadOnlyList<TableRow> rows)
    {
        var header = BlockView.CreateRow(["Name", "Status", "Number", "When", "Detail"], Look.Dim);
        header.Margin = new Thickness(20, 6, 0, 4);
        SetDock(header, Dock.Top);
        Children.Add(header);
        List = new ListBox
        {
            ItemsSource = rows,
            ItemTemplate = new FuncDataTemplate<TableRow>((_, _) => new TableRowView(), supportsRecycling: true),
        };
        List.Styles.Add(new Style(x => x.OfType<ListBoxItem>())
        {
            Setters =
            {
                new Setter(TemplatedControl.PaddingProperty, new Thickness(8, 1)),
                new Setter(Layoutable.MinHeightProperty, 0.0),
            },
        });
        Children.Add(List);
    }

    public ListBox List { get; }

    public ScrollViewer? Scroller => List.GetVisualDescendants().OfType<ScrollViewer>().FirstOrDefault();

    public int RealizedRows => List.ItemsPanelRoot is VirtualizingStackPanel panel && panel.FirstRealizedIndex >= 0
        ? panel.LastRealizedIndex - panel.FirstRealizedIndex + 1
        : 0;

    private sealed class TableRowView : Grid
    {
        private readonly TextBlock[] _cells = new TextBlock[5];

        public TableRowView()
        {
            ColumnDefinitions = new ColumnDefinitions("260,100,110,150,*");
            Height = Look.LineHeight + 2;
            for (var i = 0; i < _cells.Length; i++)
            {
                _cells[i] = new TextBlock { FontSize = Look.FontSize, Foreground = Look.Text, TextTrimming = Avalonia.Media.TextTrimming.CharacterEllipsis };
                SetColumn(_cells[i], i);
                Children.Add(_cells[i]);
            }
        }

        protected override void OnDataContextChanged(EventArgs e)
        {
            base.OnDataContextChanged(e);
            if (DataContext is TableRow row)
            {
                _cells[0].Text = row.Name;
                _cells[1].Text = row.Status;
                _cells[2].Text = row.Number.ToString("N0", CultureInfo.InvariantCulture);
                _cells[3].Text = row.When.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
                _cells[4].Text = row.Detail;
            }
        }
    }
}
