using Avalonia.Automation.Peers;
using Avalonia.Controls;

namespace XTerminal.UI.Views;

/// <summary>An automation peer for the item views' own parts (§10.5): a control element of a given type whose name is
/// <c>AutomationProperties.Name</c>. Borders and panels have no peer of their own, so a screen reader wouldn't see them.</summary>
/// <param name="owner">The control.</param>
/// <param name="type">What the control is to a screen reader.</param>
internal sealed class ViewAutomationPeer(Control owner, AutomationControlType type) : ControlAutomationPeer(owner)
{
    protected override AutomationControlType GetAutomationControlTypeCore() => type;

    protected override bool IsControlElementCore() => true;

    protected override bool IsContentElementCore() => true;
}

/// <summary>A row of an item view that a screen reader reads by its name: a diff line, a hunk header, a property.</summary>
public sealed class NamedRow : Border
{
    /// <summary>What the row is to a screen reader; a list item by default.</summary>
    public AutomationControlType ControlType { get; init; } = AutomationControlType.ListItem;

    /// <inheritdoc/>
    protected override AutomationPeer OnCreateAutomationPeer() => new ViewAutomationPeer(this, ControlType);
}
