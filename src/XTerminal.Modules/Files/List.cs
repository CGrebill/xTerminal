using XTerminal.Extensibility;

namespace XTerminal.Modules.Files;

/// <summary><c>List</c>: lists a folder's contents as <see cref="FileEntry"/> items, as they are found. With <c>Tree</c>,
/// lists everything under it as <see cref="TreeNode"/>s, breadth-first (Q15).</summary>
[Command("List", Id = "files.list", Summary = "Lists a folder's contents.", Safety = Safety.ReadOnly, Traits = Traits.LongRunning)]
[Example("List", "Lists Here.")]
[Example("List src", "Lists the src folder.")]
[Example("List IncludeHidden", "Lists Here, hidden files included.")]
[Example("List Tree", "Lists everything under Here as a tree.")]
[Example("List src Tree", "Lists everything under src as a tree.")]
public sealed class List : ICommand
{
    /// <summary>The folder, resolved against the Here of the line; Here when not given.</summary>
    [Argument(0, Summary = "The folder; Here by default")]
    [MustExist]
    public FolderPath? Folder { get; init; }

    /// <summary>Show subfolders as a tree.</summary>
    [Option(Summary = "Show subfolders as a tree")]
    public bool Tree { get; init; }

    /// <summary>Include hidden files and folders.</summary>
    [Option(Summary = "Include hidden files")]
    public bool IncludeHidden { get; init; }

    /// <summary>How many entries a tree lists before it stops (Q15).</summary>
    internal int MaxTreeEntries { get; init; } = 10_000;

    /// <inheritdoc/>
    public async ValueTask RunAsync(CommandContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        string folder = Folder?.Value ?? context.Session.Here;
        await FolderCheck.RequireFolderAsync(context.Files, folder, cancellationToken).ConfigureAwait(false);
        if (Tree)
        {
            await TreeAsync(context, folder, cancellationToken).ConfigureAwait(false);
            return;
        }

        // Each entry is written as it arrives: no sort before the first item (exit criterion 4). Sorting is the
        // table view's job.
        int folders = 0;
        int files = 0;
        IAsyncEnumerable<FileEntry> entries = context.Files.ListAsync(folder, new FileListOptions(IncludeHidden), cancellationToken);
        try
        {
            await foreach (FileEntry entry in entries.ConfigureAwait(false))
            {
                context.Out.Write(entry);
                if (entry.IsFolder)
                {
                    folders++;
                }
                else
                {
                    files++;
                }
            }
        }
        catch (DirectoryNotFoundException)
        {
            throw FolderCheck.NotFound(folder);
        }
        catch (UnauthorizedAccessException)
        {
            throw new CommandException($"xTerminal can't read {folder}: access is denied.", "files.access-denied");
        }

        context.Out.Summary($"{Count(folders, "folder")}, {Count(files, "file")}");
    }

    /// <summary>The tree, breadth-first with no depth limit. Each folder is listed whole and written just before its
    /// children, so a parent always comes first; a folder whose children weren't all listed is <c>Partial</c>. The walk
    /// stops after <see cref="MaxTreeEntries"/> entries, and the folders it didn't reach are written as partial.</summary>
    private async Task TreeAsync(CommandContext context, string root, CancellationToken cancellationToken)
    {
        var walk = new FolderWalk(context, IncludeHidden);
        var queue = new Queue<(FileEntry? Folder, string Path, string? ParentKey)>();
        queue.Enqueue((null, root, null));
        int seen = 0;
        int folders = 0;
        int files = 0;
        bool stopped = false;
        while (queue.Count > 0)
        {
            cancellationToken.ThrowIfCancellationRequested();
            (FileEntry? folder, string path, string? parentKey) = queue.Peek();
            if (seen >= MaxTreeEntries)
            {
                stopped = true;
                break;
            }

            queue.Dequeue();
            List<FileEntry>? listed = await walk.ListAsync(path, cancellationToken).ConfigureAwait(false);
            List<FileEntry> entries = listed ?? [];
            int keep = Math.Min(entries.Count, MaxTreeEntries - seen);
            seen += keep;
            stopped |= keep < entries.Count;

            // The top folder isn't a node: its entries are the top-level nodes.
            string? childKey = folder is null ? null : folder.FullPath;
            if (folder is not null)
            {
                // A folder that couldn't be read wasn't listed, so it isn't shown as empty.
                context.Out.Write(new TreeNode(folder.FullPath, parentKey, folder, Partial: listed is null || keep < entries.Count));
            }

            foreach (FileEntry entry in entries.Take(keep))
            {
                if (walk.Enters(entry))
                {
                    queue.Enqueue((entry, entry.FullPath, childKey));
                    folders++;
                }
                else
                {
                    context.Out.Write(new TreeNode(entry.FullPath, childKey, entry));
                    (entry.IsFolder ? ref folders : ref files)++;
                }
            }
        }

        // The folders the walk didn't reach: written now, marked as not listed.
        foreach ((FileEntry? folder, _, string? parentKey) in queue)
        {
            context.Out.Write(new TreeNode(folder!.FullPath, parentKey, folder, Partial: true));
        }

        if (stopped)
        {
            context.Out.Message(Severity.Info,
                string.Create(System.Globalization.CultureInfo.InvariantCulture, $"Stopped after {MaxTreeEntries:N0} entries. `List <folder> Tree` shows a smaller part."));
        }

        context.Out.Summary($"{Count(folders, "folder")}, {Count(files, "file")}");
    }

    private static string Count(int count, string noun) => $"{count} {noun}{(count == 1 ? string.Empty : "s")}";
}
