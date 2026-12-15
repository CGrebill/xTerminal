using XTerminal.Extensibility;

namespace XTerminal.Modules.Core;

/// <summary><c>Undo checkpoint</c>: reverses every block since a checkpoint, newest first, in every Console: the files
/// are shared (architecture §5.4). The checkpoint stays.</summary>
[Command("Undo", Kind = "checkpoint", Id = "core.undo-checkpoint", Summary = "Reverses every block since a checkpoint.", Safety = Safety.Modifies)]
[Example("Undo checkpoint \"before cleanup\"", "Reverses everything since the checkpoint before cleanup.")]
[Example("Undo checkpoint", "Reverses everything since the newest checkpoint.")]
public sealed class UndoCheckpoint : ICommand
{
    /// <summary>The checkpoint's name; the newest checkpoint by default.</summary>
    [Argument(0, Summary = "The checkpoint's name; the newest one by default")]
    public Text? Name { get; init; }

    /// <inheritdoc/>
    public async ValueTask RunAsync(CommandContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        IUndoService journal = UndoReport.Journal(context);
        UndoEntryInfo checkpoint = await journal.CheckpointAsync(Name?.Value, cancellationToken).ConfigureAwait(false)
            ?? throw new CommandException(Name is null ? "There is no checkpoint." : $"There is no checkpoint {Name.Value}.",
                "undo.no-checkpoint", await NamesAsync(journal, cancellationToken).ConfigureAwait(false));

        IReadOnlyList<UndoEntryInfo> entries = await journal.SinceAsync(checkpoint, cancellationToken).ConfigureAwait(false);
        if (entries.Count == 0)
        {
            context.Out.Summary($"Nothing changed since {checkpoint.Text}");
            return;
        }

        UndoPlan plan = await journal.PlanAsync(entries, cancellationToken).ConfigureAwait(false);
        UndoReport.WritePlan(context, plan);
        string blocks = string.Join(", ", entries.Select(e => "#" + e.BlockNumber.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        if (context.Invocation.Mode == RunMode.Preview)
        {
            context.Out.Summary($"Would undo {Blocks(entries.Count)} since {checkpoint.Text}: {blocks}");
            return;
        }

        if (entries.Count > 1
            && !await context.User.ConfirmAsync(new ConfirmRequest($"Undo {Blocks(entries.Count)} since {checkpoint.Text}: {blocks}?", "Undo"),
                cancellationToken).ConfigureAwait(false))
        {
            cancellationToken.ThrowIfCancellationRequested();
            return;
        }

        (int done, int skipped) = await UndoReport.UndoAsync(context, journal, plan, cancellationToken).ConfigureAwait(false);
        context.Out.Summary($"Undid {Blocks(entries.Count)} since {checkpoint.Text}: {UndoReport.Steps(done, skipped)}");
    }

    private static string Blocks(int count) => count == 1 ? "1 block" : $"{count} blocks";

    private static async Task<string> NamesAsync(IUndoService journal, CancellationToken cancellationToken)
    {
        string[] names = [.. (await journal.ListAsync(cancellationToken).ConfigureAwait(false))
            .Where(e => e.Kind == UndoEntryKind.Checkpoint).Select(e => e.Text).Distinct(StringComparer.OrdinalIgnoreCase)];
        return names.Length == 0
            ? "Make one with `Create checkpoint <name>`."
            : "The checkpoints: " + string.Join(", ", names.Select(n => $"\"{n}\"")) + ".";
    }
}
