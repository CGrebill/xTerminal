using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using XTerminal.Extensibility;

namespace XTerminal.UI.Views;

/// <summary>The link view (D-038) of one <see cref="LinkItem"/>: its text underlined, then its target in muted text; the
/// target is also the tooltip, so it shows before a click. Ctrl+click, or Ctrl+Enter while it has the focus, asks for its
/// default action; a plain click only focuses it.</summary>
public sealed class LinkView : Border
{
    private readonly TextBlock _text;
    private readonly TextBlock _target;

    /// <summary>Creates the view; its data context is a <see cref="LinkItem"/>.</summary>
    public LinkView()
    {
        Focusable = true;
        Background = Brushes.Transparent;
        BorderThickness = new Thickness(1);
        BorderBrush = Brushes.Transparent;
        Padding = new Thickness(2, 1);
        HorizontalAlignment = HorizontalAlignment.Left;
        Cursor = new Cursor(StandardCursorType.Hand);
        _text = new TextBlock { TextDecorations = TextDecorations.Underline };
        _text.Classes.Add("link");
        _target = new TextBlock { Margin = new Thickness(8, 0, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis };
        _target.Classes.Add("muted");
        _target.Classes.Add("code");
        Child = new StackPanel { Orientation = Orientation.Horizontal, Children = { _text, _target } };
    }

    /// <summary>The text shown.</summary>
    public string LinkText => _text.Text ?? string.Empty;

    /// <summary>The target shown after the text.</summary>
    public string TargetText => _target.Text ?? string.Empty;

    /// <inheritdoc/>
    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (DataContext is LinkItem link)
        {
            _text.Text = link.Text;
            _target.Text = link.Target;
            ToolTip.SetTip(this, link.Target);
            AutomationProperties.SetName(this, "Link: " + link.Text);
            AutomationProperties.SetHelpText(this, link.Target + ". Ctrl+click to open");
        }
    }

    /// <inheritdoc/>
    protected override AutomationPeer OnCreateAutomationPeer() => new ViewAutomationPeer(this, AutomationControlType.Hyperlink);

    /// <inheritdoc/>
    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnPointerPressed(e);
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            return;
        }

        e.Handled = true;
        Focus(NavigationMethod.Pointer);
        if (e.KeyModifiers.HasFlag(KeyModifiers.Control) && DataContext is LinkItem link)
        {
            ItemAction.Raise(this, link);
        }
    }

    /// <inheritdoc/>
    protected override void OnKeyDown(KeyEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnKeyDown(e);
        if (e.Key is Key.Enter or Key.Return && e.KeyModifiers == KeyModifiers.Control && DataContext is LinkItem link)
        {
            e.Handled = true;
            ItemAction.Raise(this, link);
        }
    }
}
