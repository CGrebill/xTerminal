using System.Collections.ObjectModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Media;
using XTerminal.Spikes.List.Model;

namespace XTerminal.Spikes.List.Ui;

/// <summary>
/// Stand-in for the Console (architecture §6.1): a virtualized list of blocks above an input box, and a
/// floating panel with Avalonia 12.2's in-app backdrop blur (§6.7) that can be shown over the list.
/// </summary>
public sealed class ConsoleView : DockPanel
{
    /// <param name="floodRegionLines">Above 0: the running block's text is a scroll region of this many lines.</param>
    /// <param name="segmentLines">Above 0: the running block's text is split into list items of this many lines.</param>
    public ConsoleView(int floodRegionLines, int segmentLines = 0)
    {
        SegmentLines = segmentLines;
        Input = new TextBox { FontFamily = Look.Mono, FontSize = 14, MinHeight = 32 };
        var inputBar = new Border { Child = Input, Padding = new Thickness(8, 6) };
        SetDock(inputBar, Dock.Bottom);
        Children.Add(inputBar);

        List = new ItemsControl
        {
            ItemsSource = Blocks,
            ItemsPanel = new FuncTemplate<Panel?>(() => new VirtualizingStackPanel()),
            ItemTemplate = new FuncDataTemplate<object>((item, _) => item switch
            {
                Block block => new BlockView(block, floodRegionLines),
                TextSegment segment => new Border
                {
                    Margin = new Thickness(8, 0),
                    Padding = new Thickness(3, 0, 8, 0),
                    Background = Look.BlockBackground,
                    Child = new TextLinesView(segment.Block.Text!, 0, segment.Start, segment.MaxLines),
                },
                _ => null,
            }),
        };
        Scroller = new ScrollViewer { Content = List, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled };
        Overlay = new Border
        {
            IsVisible = false,
            Width = 560,
            Height = 320,
            Margin = new Thickness(0, 40, 0, 0),
            VerticalAlignment = VerticalAlignment.Top,
            HorizontalAlignment = HorizontalAlignment.Center,
            CornerRadius = new CornerRadius(8),
            Background = Look.OverlayTint,
            BackdropEffect = new BlurEffect { Radius = 24 },
            Child = new TextBlock { Text = "Palette stand-in: in-app backdrop blur (BackdropEffect, radius 24)", Margin = new Thickness(16), Foreground = Look.Text },
        };
        var middle = new Grid();
        middle.Children.Add(Scroller);
        middle.Children.Add(Overlay);
        Children.Add(middle);
    }

    /// <summary>Blocks, and text segments of blocks whose text is split (<see cref="SegmentLines"/>).</summary>
    public ObservableCollection<object> Blocks { get; } = [];

    public int SegmentLines { get; }

    public TextBox Input { get; }

    public ItemsControl List { get; }

    public ScrollViewer Scroller { get; }

    public Border Overlay { get; }

    /// <summary>Number of block containers the virtualizing panel has realized.</summary>
    public int RealizedBlocks => List.ItemsPanelRoot is VirtualizingStackPanel panel && panel.FirstRealizedIndex >= 0
        ? panel.LastRealizedIndex - panel.FirstRealizedIndex + 1
        : 0;
}
