using XTerminal.Extensibility;

namespace XTerminal.Modules.Files;

/// <summary><c>List</c>: lists a folder's contents as <see cref="FileEntry"/> items, as they are found.</summary>
[Command("List", Id = "files.list", Summary = "Lists a folder's contents.", Safety = Safety.ReadOnly)]
[Example("List", "Lists Here.")]
[Example("List src", "Lists the src folder.")]
[Example("List IncludeHidden", "Lists Here, hidden files included.")]
public sealed class List : ICommand
{
    /// <summary>The folder, resolved against the Here of the line; Here when not given.</summary>
    [Argument(0, Summary = "The folder; Here by default")]
    [MustExist]
    public FolderPath? Folder { get; init; }

    /// <summary>Include hidden files and folders.</summary>
    [Option(Summary = "Include hidden files")]
    public bool IncludeHidden { get; init; }

    /// <inheritdoc/>
    public async ValueTask RunAsync(CommandContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        string folder = Folder?.Value ?? context.Session.Here;
        await FolderCheck.RequireFolderAsync(context.Files, folder, cancellationToken).ConfigureAwait(false);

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

    private static string Count(int count, string noun) => $"{count} {noun}{(count == 1 ? string.Empty : "s")}";
}
