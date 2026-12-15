using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Media;
using XTerminal.Extensibility;

namespace XTerminal.UI.Views;

/// <summary>The properties view (§6.2) of one <see cref="PropertiesItem"/>: a card with the title and the values in two
/// columns. The card is named by its title, each row <c>Name: value</c>.</summary>
public sealed class PropertiesView : UserControl
{
    private readonly TextBlock _title;
    private readonly StackPanel _rows;

    /// <summary>Creates the view; its data context is a <see cref="PropertiesItem"/>.</summary>
    public PropertiesView()
    {
        _title = new TextBlock { FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 4) };
        _rows = new StackPanel { Spacing = 1 };
        var card = new Border { Padding = new Thickness(8, 6), Margin = new Thickness(0, 2), Child = new StackPanel { Children = { _title, _rows } } };
        card.Classes.Add("card");
        Content = card;
        HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left;
        MinWidth = 280;
    }

    /// <summary>The rows, one per property.</summary>
    public IReadOnlyList<Control> Rows => [.. _rows.Children];

    /// <inheritdoc/>
    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        _rows.Children.Clear();
        if (DataContext is not PropertiesItem properties)
        {
            _title.Text = string.Empty;
            return;
        }

        _title.Text = properties.Title;
        AutomationProperties.SetName(this, properties.Title);
        foreach (KeyValuePair<string, string> property in properties.Properties)
        {
            var name = new TextBlock { Text = property.Key, Width = 110 };
            name.Classes.Add("muted");
            DockPanel.SetDock(name, Dock.Left);
            var value = new SelectableTextBlock { Text = property.Value, TextWrapping = TextWrapping.Wrap };
            var row = new NamedRow { Child = new DockPanel { Children = { name, value } }, ControlType = AutomationControlType.Text };
            AutomationProperties.SetName(row, $"{property.Key}: {property.Value}");
            _rows.Children.Add(row);
        }
    }
}
