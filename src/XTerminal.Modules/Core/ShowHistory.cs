using System.Globalization;
using XTerminal.Extensibility;

namespace XTerminal.Modules.Core;

/// <summary><c>Show history Undoable</c>: lists the blocks that can be undone, newest first, from every Console and
/// earlier sessions (architecture §5.4). The full command history arrives later (S8).</summary>
[Command("Show", Kind = "history", Id = "core.show-history", Summary = "Shows the blocks that can be undone.", Safety = Safety.ReadOnly)]
[Example("Show history Undoable", "Lists the blocks that can be undone.")]
public sealed class ShowHistory : ICommand
{
    /// <summary>Only the blocks that can be undone.</summary>
    [Option(Summary = "Only the blocks that can be undone")]
    public bool Undoable { get; init; }

    /// <inheritdoc/>
    public async ValueTask RunAsync(CommandContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (!Undoable)
        {
            throw new CommandException("The command history arrives in a later build.", "history.not-yet",
                "`Show history Undoable` lists what can be undone.");
        }

        IReadOnlyList<UndoEntryInfo> entries = await UndoReport.Journal(context).ListAsync(cancellationToken).ConfigureAwait(false);
        UndoEntryInfo[] open = [.. entries
            .Where(e => e.Kind == UndoEntryKind.Command && e.State == UndoEntryState.Open)
            .OrderByDescending(e => e.Id)];
        context.Out.WriteMany(open);
        context.Out.Summary(open.Length switch
        {
            0 => "Nothing can be undone",
            1 => "1 block can be undone",
            _ => string.Create(CultureInfo.InvariantCulture, $"{open.Length} blocks can be undone"),
        });
    }
}
