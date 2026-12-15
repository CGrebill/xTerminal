using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;

namespace XTerminal.UI.Views;

/// <summary>The tree view (§6.2) over a <see cref="TreeIndex"/>: top-level nodes start expanded, deeper ones collapsed, and
/// a node's children get containers only once it is expanded. Every level is virtualized against the Console's viewport,
/// so Up and Down are handled here: they realize the next node before moving to it. Double-click or Enter on a file asks
/// for its default action; on a folder they leave the tree's own expand and collapse.</summary>
public sealed class TreeRowsView : UserControl
{
    private readonly TreeView _tree;

    /// <summary>Creates the view; its data context is a <see cref="TreeIndex"/>.</summary>
    public TreeRowsView()
    {
        _tree = new TreeView { Background = Brushes.Transparent, SelectionMode = SelectionMode.Single };
        ScrollViewer.SetVerticalScrollBarVisibility(_tree, ScrollBarVisibility.Disabled);
        ScrollViewer.SetHorizontalScrollBarVisibility(_tree, ScrollBarVisibility.Disabled);
        _tree.ItemTemplate = new FuncTreeDataTemplate<TreeIndexNode>((node, _) => Row(node), node => node.Children);
        // Virtualized at every level, against the Console's viewport: a folder of 10,000 files realizes only what shows.
        _tree.ItemsPanel = new FuncTemplate<Panel?>(() => new VirtualizingStackPanel());
        var item = new Style(x => x.OfType<TreeViewItem>());
        item.Setters.Add(new Setter(TreeViewItem.IsExpandedProperty, new ReflectionBinding(nameof(TreeIndexNode.IsExpanded)) { Mode = BindingMode.TwoWay }));
        item.Setters.Add(new Setter(AutomationProperties.NameProperty, new ReflectionBinding(nameof(TreeIndexNode.AutomationName))));
        item.Setters.Add(new Setter(TreeViewItem.MinHeightProperty, 22d));
        item.Setters.Add(new Setter(ItemsControl.ItemsPanelProperty, new FuncTemplate<Panel?>(() => new VirtualizingStackPanel())));
        _tree.Styles.Add(item);
        _tree.DoubleTapped += OnDoubleTapped;
        _tree.AddHandler(KeyDownEvent, OnKeyDown, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        AutomationProperties.SetName(_tree, "Tree");
        Content = _tree;
    }

    /// <summary>The tree control.</summary>
    public TreeView Tree => _tree;

    /// <inheritdoc/>
    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        _tree.ItemsSource = (DataContext as TreeIndex)?.Top;
    }

    private static StackPanel Row(TreeIndexNode node)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        var glyph = new TextBlock { Text = node.Glyph, Width = 12 };
        glyph.Classes.Add("glyph");
        var name = new TextBlock { Text = node.Name };
        name.Classes.Add("code");
        row.Children.Add(glyph);
        row.Children.Add(name);
        if (node.SizeText.Length > 0)
        {
            var size = new TextBlock { Text = node.SizeText };
            size.Classes.Add("muted");
            row.Children.Add(size);
        }

        if (node.Partial)
        {
            var partial = new TextBlock { Text = "not listed" };
            partial.Classes.Add("muted");
            row.Children.Add(partial);
        }

        return row;
    }

    private void OnDoubleTapped(object? sender, TappedEventArgs e)
    {
        if ((e.Source as Visual)?.FindAncestorOfType<TreeViewItem>(includeSelf: true)?.DataContext is TreeIndexNode { IsFolder: false } node)
        {
            e.Handled = true;
            ItemAction.Raise(this, node.Node);
        }
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyModifiers != KeyModifiers.None || _tree.SelectedItem is not TreeIndexNode node)
        {
            return;
        }

        if (e.Key is Key.Enter or Key.Return && !node.IsFolder)
        {
            e.Handled = true;
            ItemAction.Raise(this, node.Node);
        }
        else if (e.Key is Key.Down or Key.Up && DataContext is TreeIndex index
            && (e.Key == Key.Down ? index.Next(node) : index.Previous(node)) is { } target && Realize(index, target) is { } container)
        {
            e.Handled = true;
            _tree.SelectedItem = target;
            container.Focus(NavigationMethod.Directional);
        }
    }

    /// <summary>The container of a node, created and brought into view if it wasn't; null when a node above it is
    /// collapsed.</summary>
    private TreeViewItem? Realize(TreeIndex index, TreeIndexNode node)
    {
        ItemsControl? parent = node.Parent is null ? _tree : Realize(index, node.Parent);
        if (parent is null)
        {
            return null;
        }

        int position = index.Siblings(node).IndexOf(node);
        parent.ScrollIntoView(position);
        return parent.ContainerFromIndex(position) as TreeViewItem;
    }
}
