using XTerminal.Extensibility;

namespace XTerminal.Modules.Core;

/// <summary><c>Create checkpoint</c>: marks a point in the undo journal that <c>Undo checkpoint</c> goes back to
/// (architecture §5.4). Names may repeat; the newest one wins.</summary>
[Command("Create", Kind = "checkpoint", Id = "core.create-checkpoint", Summary = "Marks a point to undo back to.", Safety = Safety.Modifies)]
[Example("Create checkpoint \"before cleanup\"", "Marks a checkpoint named before cleanup.")]
public sealed class CreateCheckpoint : ICommand
{
    /// <summary>The checkpoint's name.</summary>
    [Argument(0, Summary = "The checkpoint's name")]
    public required Text Name { get; init; }

    /// <inheritdoc/>
    public async ValueTask RunAsync(CommandContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        string name = Name.Value;
        if (context.Invocation.Mode == RunMode.Preview)
        {
            context.Out.Write(new PlannedChange(PlannedChangeKind.Create, "checkpoint " + name));
            context.Out.Summary($"Would create the checkpoint {name}");
            return;
        }

        context.Out.Write(await UndoReport.Journal(context).CreateCheckpointAsync(name, cancellationToken).ConfigureAwait(false));
        context.Out.Summary($"Created the checkpoint {name}");
    }
}
