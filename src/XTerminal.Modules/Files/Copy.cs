using XTerminal.Extensibility;

namespace XTerminal.Modules.Files;

/// <summary><c>Copy</c>: copies files and folders through <c>ctx.Effects</c>, so each copy can be previewed and
/// undone (architecture §3.5, §3.6, §7.8).</summary>
[Command("Copy", Id = "files.copy", Summary = "Copies files and folders.", Safety = Safety.Modifies,
    Reversible = Reversible.WhenJournaled, Traits = Traits.LongRunning)]
[Example("Copy README.md docs", "Copies README.md into the docs folder.")]
[Example(@"Copy src\App\Program.cs ToHere", "Copies Program.cs into Here.")]
[Example("Copy app.slnx docs Overwrite", "Copies app.slnx into docs, replacing a file of that name.")]
[Example("Copy README.md docs Preview", "Shows what copying README.md into docs would change.")]
public sealed class Copy : ICommand
{
    /// <summary>The files and folders to copy.</summary>
    [Argument(0, Summary = "Files and folders to copy")]
    [MustExist]
    public required IReadOnlyList<FileOrFolder> Targets { get; init; }

    /// <summary>The folder to copy into, or, for one item, the copy's new path.</summary>
    [Argument(1, Summary = "Where to put the copy")]
    [Role(Role.Goal, Summary = "Where to put the copy")]
    public required FolderPath Destination { get; init; }

    /// <summary>Replace files that already exist.</summary>
    [Option(Summary = "Replace files that already exist")]
    public bool Overwrite { get; init; }

    /// <inheritdoc/>
    public async ValueTask RunAsync(CommandContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        string destination = Destination.Value;
        IReadOnlyList<(FileEntry Source, string Destination)> pairs = await Placement.PlaceAsync(context.Files,
            [.. Targets.Select(t => t.Value)], destination, "copy", cancellationToken).ConfigureAwait(false);

        // Everything is listed first, for the totals of the progress lane.
        var work = new List<Item>();
        foreach ((FileEntry source, string to) in pairs)
        {
            work.Add(new Item(source, to, TopLevel: true));
            if (source.IsFolder)
            {
                await ListTreeAsync(context, source.FullPath, to, work, cancellationToken).ConfigureAwait(false);
            }
        }

        bool preview = context.Effects.Mode == RunMode.Preview;
        long totalBytes = work.Where(i => !i.Source.IsFolder).Sum(i => i.Source.Length ?? 0);
        int copied = 0;
        int skipped = 0;
        int overwritten = 0;
        long bytes = 0;
        using IProgressLane lane = context.Progress.Begin("Copying", totalBytes);
        foreach (Item item in work)
        {
            FileEntry? result;
            if (item.Source.IsFolder)
            {
                result = await CreateAsync(context, item.Destination, cancellationToken).ConfigureAwait(false);
            }
            else
            {
                FileEntry? existing = Overwrite ? await context.Files.GetAsync(item.Destination, cancellationToken).ConfigureAwait(false) : null;
                try
                {
                    result = await context.Effects.CopyFileAsync(item.Source.FullPath, item.Destination, Overwrite, cancellationToken).ConfigureAwait(false);
                    copied++;
                    overwritten += existing is { IsFolder: false } ? 1 : 0;
                }
                catch (CommandException e) when (e.Code == "files.already-exists" && !(item.TopLevel && pairs.Count == 1))
                {
                    // Per item: the copy goes on, and the block ends Warnings (§3.9).
                    context.Out.Write(new ErrorItem(e.Message, e.Code, e.Hint, e.Suggestions));
                    skipped++;
                    result = null;
                }

                bytes += item.Source.Length ?? 0;
                lane.Report(bytes, item.Source.Name);
            }

            if (item.TopLevel && result is not null)
            {
                context.Out.Write(result);
            }
        }

        string size = PathParts.Size(totalBytes);
        context.Out.Summary(preview
            ? $"Would copy {PathParts.Count(copied, "file")} ({size}) to {destination}{(overwritten > 0 ? $"; {overwritten} would be overwritten" : string.Empty)}"
            : $"Copied {PathParts.Count(copied, "file")} ({size}) to {destination}{(skipped > 0 ? $"; {skipped} skipped" : string.Empty)}");
    }

    /// <summary>Adds a folder's contents to the work, parents before children. Links are skipped, never followed.</summary>
    private static async Task ListTreeAsync(CommandContext context, string folder, string to, List<Item> work, CancellationToken cancellationToken)
    {
        await foreach (FileEntry entry in context.Files.ListAsync(folder, new FileListOptions(IncludeHidden: true), cancellationToken).ConfigureAwait(false))
        {
            string target = PathParts.Combine(to, entry.Name);
            if (entry.Attributes.HasFlag(FileEntryAttributes.ReparsePoint))
            {
                context.Out.Message(Severity.Warning, $"Skipped the link {entry.FullPath}: links aren't followed.");
                continue;
            }

            work.Add(new Item(entry, target, TopLevel: false));
            if (entry.IsFolder)
            {
                await ListTreeAsync(context, entry.FullPath, target, work, cancellationToken).ConfigureAwait(false);
            }
        }
    }

    /// <summary>Creates a folder of the copy; one that is already there is used as it is.</summary>
    private static async Task<FileEntry?> CreateAsync(CommandContext context, string folder, CancellationToken cancellationToken)
    {
        try
        {
            return await context.Effects.CreateFolderAsync(folder, cancellationToken).ConfigureAwait(false);
        }
        catch (CommandException e) when (e.Code == "files.already-exists")
        {
            return await context.Files.GetAsync(folder, cancellationToken).ConfigureAwait(false);
        }
    }

    private sealed record Item(FileEntry Source, string Destination, bool TopLevel);
}
