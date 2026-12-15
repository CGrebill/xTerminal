using Avalonia.Interactivity;

namespace XTerminal.UI.Views;

/// <summary>Asks for an item's default action (architecture §3.10): raised by a view on double-click or Enter on a row, or
/// on Ctrl+click or Ctrl+Enter on a link. It bubbles to the Console, which runs the action through the language.</summary>
public sealed class ItemActionEventArgs : RoutedEventArgs
{
    /// <summary>Creates the event's arguments.</summary>
    /// <param name="item">The item whose default action runs.</param>
    public ItemActionEventArgs(object item)
        : base(ItemAction.RequestedEvent)
    {
        Item = item ?? throw new ArgumentNullException(nameof(item));
    }

    /// <summary>The item whose default action runs.</summary>
    public object Item { get; }
}

/// <summary>The routed event the item views raise for a default action.</summary>
public sealed class ItemAction : Interactive
{
    private ItemAction()
    {
    }

    /// <summary>Raised by a view, bubbling, when the user asks for an item's default action.</summary>
    public static readonly RoutedEvent<ItemActionEventArgs> RequestedEvent =
        RoutedEvent.Register<ItemAction, ItemActionEventArgs>("ItemActionRequested", RoutingStrategies.Bubble);

    /// <summary>Raises <see cref="RequestedEvent"/> from a control.</summary>
    /// <param name="source">The control the user acted on.</param>
    /// <param name="item">The item.</param>
    public static void Raise(Interactive source, object item)
    {
        ArgumentNullException.ThrowIfNull(source);
        source.RaiseEvent(new ItemActionEventArgs(item) { Source = source });
    }
}
