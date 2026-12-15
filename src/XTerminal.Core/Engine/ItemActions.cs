using XTerminal.Core.Language;
using XTerminal.Extensibility;

namespace XTerminal.Core.Engine;

/// <summary>An item's default action (architecture §3.10): every action is a command, so it runs through the language.</summary>
public static class ItemActions
{
    /// <summary>The form an item's default action runs: its type's <c>DefaultAction</c> command, with the item's
    /// <see cref="IHasPath.Path"/> as its subject (argument 0). A <see cref="TreeNode"/> uses its value's.</summary>
    /// <param name="item">The item.</param>
    /// <param name="types">The item types.</param>
    /// <param name="registry">The commands.</param>
    /// <returns>The unbound form, or null when the type has no default action or the item has no path.</returns>
    public static CommandForm? DefaultFor(object item, ItemTypeRegistry types, CommandRegistry registry)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(types);
        ArgumentNullException.ThrowIfNull(registry);
        while (item is TreeNode node)
        {
            item = node.Value;
        }

        if (item is not IHasPath { Path: { Length: > 0 } path } || types.For(item.GetType()).DefaultAction is not { } id
            || registry.Find(id)?.Parameters.FirstOrDefault(p => p.Position == 0) is not { } subject)
        {
            return null;
        }

        object value = subject.IsList ? new List<string> { path } : path;
        return new CommandForm(id, [new(subject.Name, value)], []);
    }
}

/// <summary>What <see cref="ISession.StartAction"/> did.</summary>
/// <param name="Block">The block it started, or null when Enter wouldn't run the line.</param>
/// <param name="Text">The line in the user's words; the UI puts it in the input when no block started. Empty when the form
/// can't be written as a line.</param>
public sealed record ActionStart(IBlock? Block, string Text);
