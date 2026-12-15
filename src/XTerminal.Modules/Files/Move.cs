using XTerminal.Extensibility;

namespace XTerminal.Modules.Files;

/// <summary><c>Move</c>: moves files and folders through <c>ctx.Effects</c>; a folder moves as one item, and a move
/// to another drive is a copy and a delete (architecture §3.5, §7.8).</summary>
[Command("Move", Id = "files.move", Summary = "Moves files and folders.", Safety = Safety.Modifies,
    Reversible = Reversible.WhenJournaled, Traits = Traits.LongRunning)]
[Example("Move README.md docs", "Moves README.md into the docs folder.")]
[Example("Move docs To src", "Moves the docs folder into src.")]
public sealed class Move : ICommand
{
    /// <summary>The files and folders to move.</summary>
    [Argument(0, Summary = "Files and folders to move")]
    [MustExist]
    public required IReadOnlyList<FileOrFolder> Targets { get; init; }

    /// <summary>The folder to move into, or, for one item, its new path.</summary>
    [Argument(1, Summary = "Where to move them")]
    [Role(Role.Goal, Summary = "Where to move them")]
    public required FolderPath Destination { get; init; }

    /// <inheritdoc/>
    public async ValueTask RunAsync(CommandContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        string destination = Destination.Value;
        IReadOnlyList<(FileEntry Source, string Destination)> pairs = await Placement.PlaceAsync(context.Files,
            [.. Targets.Select(t => t.Value)], destination, "move", cancellationToken).ConfigureAwait(false);
        int moved = 0;
        using IProgressLane lane = context.Progress.Begin("Moving", pairs.Count);
        int done = 0;
        foreach ((FileEntry source, string to) in pairs)
        {
            try
            {
                context.Out.Write(await context.Effects.MoveAsync(source.FullPath, to, cancellationToken).ConfigureAwait(false));
                moved++;
            }
            catch (CommandException e) when (e.Code == "files.already-exists" && pairs.Count > 1)
            {
                // Per item: the move goes on, and the block ends Warnings (§3.9).
                context.Out.Write(new ErrorItem(e.Message, e.Code, e.Hint, e.Suggestions));
            }

            lane.Report(++done, source.Name);
        }

        string items = PathParts.Count(moved, "item");
        string skipped = done > moved ? $"; {done - moved} skipped" : string.Empty;
        context.Out.Summary(context.Effects.Mode == RunMode.Preview
            ? $"Would move {items} to {destination}{skipped}"
            : $"Moved {items} to {destination}{skipped}");
    }
}
