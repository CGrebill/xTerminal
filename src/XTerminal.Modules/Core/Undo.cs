using System.Globalization;
using XTerminal.Extensibility;

namespace XTerminal.Modules.Core;

/// <summary><c>Undo</c>: reverses the newest block of this Console that changed files, or block <c>#n</c>
/// (architecture §3.6, §5.4). A block that isn't the newest asks first (AQ-83).</summary>
[Command("Undo", Id = "core.undo", Summary = "Reverses the changes of a block.", Safety = Safety.Modifies)]
[Example("Undo", "Reverses the newest block that changed something.")]
[Example("Undo #1", "Reverses block 1.")]
[Example("Undo Preview", "Shows what Undo would reverse, and changes nothing.")]
public sealed class Undo : ICommand
{
    /// <summary>The block to reverse; the newest one that changed something by default.</summary>
    [Argument(0, Summary = "The block to undo; the newest undoable one by default")]
    public BlockRef? Target { get; init; }

    /// <inheritdoc/>
    public async ValueTask RunAsync(CommandContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        IUndoService journal = UndoReport.Journal(context);
        UndoEntryInfo? entry;
        if (Target is { } target)
        {
            // A range (#1-#2) or another Console's block (Logs#1) binds, but Undo takes one block of this Console.
            if (!target.Value.StartsWith('#') || !int.TryParse(target.Value.AsSpan(1), NumberStyles.None, CultureInfo.InvariantCulture, out int number))
            {
                throw new CommandException($"Undo takes one block of this Console, not {target.Value}: `Undo #7`.", "undo.not-undoable",
                    "`Show history Undoable` lists what can be undone.");
            }

            entry = await journal.ForBlockAsync(number, cancellationToken).ConfigureAwait(false)
                ?? throw new CommandException(string.Create(CultureInfo.InvariantCulture, $"#{number} changed nothing that can be undone."),
                    "undo.not-undoable", "`Show history Undoable` lists what can be undone.");
        }
        else
        {
            entry = await journal.LatestAsync(cancellationToken).ConfigureAwait(false)
                ?? throw new CommandException("Nothing to undo in this Console.", "undo.nothing",
                    "`Show history Undoable` lists what can be undone.");
        }

        if (entry.State == UndoEntryState.Undone)
        {
            throw new CommandException($"{UndoReport.Name(entry)} is already undone.", "undo.already-undone");
        }

        UndoPlan plan = await journal.PlanAsync([entry], cancellationToken).ConfigureAwait(false);
        UndoReport.WritePlan(context, plan);
        string name = UndoReport.Name(entry);
        if (context.Invocation.Mode == RunMode.Preview)
        {
            context.Out.Summary($"Would undo {name}: {plan.Steps.Count(s => s.CanUndo)} of {plan.Steps.Count} steps");
            return;
        }

        // AQ-83: only the block just before this one is undone without asking.
        if (!entry.ThisRun || entry.BlockNumber != context.Invocation.BlockNumber - 1)
        {
            string why = entry.ThisRun ? "It isn't the newest block; newer blocks stay as they are." : "It is from an earlier session.";
            if (!await context.User.ConfirmAsync(new ConfirmRequest($"Undo {name}? {why}", "Undo"), cancellationToken).ConfigureAwait(false))
            {
                cancellationToken.ThrowIfCancellationRequested();
                return;
            }
        }

        (int done, int skipped) = await UndoReport.UndoAsync(context, journal, plan, cancellationToken).ConfigureAwait(false);
        context.Out.Summary($"Undid {name}: {UndoReport.Steps(done, skipped)}");
    }
}
