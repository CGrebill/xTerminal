using XTerminal.Extensibility;

namespace XTerminal.Modules;

/// <summary>The checks a command makes before it uses a folder: it exists and it isn't a file.</summary>
internal static class FolderCheck
{
    /// <summary>Throws the user-facing error when <paramref name="folder"/> is missing or is a file.</summary>
    public static async ValueTask<FileEntry> RequireFolderAsync(IFileQueries files, string folder, CancellationToken cancellationToken)
    {
        FileEntry? entry = await files.GetAsync(folder, cancellationToken).ConfigureAwait(false);
        if (entry is null)
        {
            throw NotFound(folder);
        }

        if (!entry.IsFolder)
        {
            throw new CommandException($"{folder} is a file, not a folder.", "files.not-a-folder",
                $"{folder} is a file: `Open {PathText.Value(folder)}`");
        }

        return entry;
    }

    public static CommandException NotFound(string folder) => new($"There is no folder {folder}.", "files.not-found");
}
