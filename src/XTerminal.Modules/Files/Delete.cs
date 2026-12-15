using XTerminal.Extensibility;

namespace XTerminal.Modules.Files;

/// <summary><c>Delete</c>: moves files and folders to the Recycle Bin, so they can be restored with <c>Undo</c>
/// (architecture §3.6). When an item can't go to the bin, the safety classifier makes the block Destructive and it
/// confirms first; it is never deleted for good silently.</summary>
[Command("Delete", Id = "files.delete", Summary = "Moves files and folders to the Recycle Bin.", Safety = Safety.Modifies,
    Reversible = Reversible.WhenJournaled)]
[Example("Delete docs", "Moves the docs folder to the Recycle Bin.")]
[Example("Delete README.md app.slnx", "Moves two files to the Recycle Bin.")]
[Example("Delete docs Permanently", "Deletes the docs folder for good, after you confirm.")]
public sealed class Delete : ICommand
{
    /// <summary>The files and folders to delete.</summary>
    [Argument(0, Summary = "Files and folders to delete")]
    [MustExist]
    [Recycles]
    public required IReadOnlyList<FileOrFolder> Targets { get; init; }

    /// <summary>Delete for good instead of using the Recycle Bin.</summary>
    [Option(Summary = "Delete permanently instead of using the Recycle Bin", Safety = Safety.Destructive)]
    public bool Permanently { get; init; }

    /// <inheritdoc/>
    public async ValueTask RunAsync(CommandContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        bool preview = context.Effects.Mode == RunMode.Preview;
        DeleteMode mode = Permanently ? DeleteMode.Permanent : DeleteMode.RecycleBin;
        int deleted = 0;
        int permanent = 0;
        foreach (FileOrFolder target in Targets)
        {
            DeleteOutcome outcome = await context.Effects.DeleteAsync(target.Value, mode, cancellationToken).ConfigureAwait(false);
            deleted++;
            if (outcome == DeleteOutcome.DeletedPermanently)
            {
                permanent++;
            }

            if (preview)
            {
                continue;
            }

            if (outcome == DeleteOutcome.Recycled)
            {
                context.Out.Message(Severity.Info, $"{target.Value}: moved to the Recycle Bin");
            }
            else
            {
                // Asked for, or the bin didn't keep it (D-083 item 11): either way it can't be undone.
                context.Out.Message(Permanently ? Severity.Info : Severity.Warning, $"{target.Value}: deleted permanently: can't be undone");
            }
        }

        string items = PathParts.Count(deleted, "item");
        string permanently = permanent == 0 ? string.Empty : permanent == deleted && deleted == 1 ? " permanently" : $" ({permanent} permanently)";
        context.Out.Summary(preview ? $"Would delete {items}{permanently}" : $"Deleted {items}{permanently}");
    }
}
