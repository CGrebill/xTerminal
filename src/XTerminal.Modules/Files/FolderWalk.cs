using System.Runtime.CompilerServices;
using XTerminal.Extensibility;

namespace XTerminal.Modules.Files;

/// <summary>The walk under a folder shared by <c>Find</c>, <c>Find "text"</c> and <c>List … Tree</c> (§7.3, §7.8). It is
/// breadth-first, one listing per folder, so results near the top come first. Reparse points are listed but never
/// entered. A folder that can't be read gives one <see cref="ErrorItem"/> and the walk goes on, so the block ends with
/// Warnings (§3.9).</summary>
internal sealed class FolderWalk(CommandContext context, bool includeHidden, Func<FileEntry, bool>? enter = null)
{
    /// <summary>How many folders were listed.</summary>
    public int FoldersListed { get; private set; }

    /// <summary>Every entry under <paramref name="root"/>, as found, breadth-first.</summary>
    public async IAsyncEnumerable<FileEntry> WalkAsync(string root, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var queue = new Queue<string>();
        queue.Enqueue(root);
        while (queue.Count > 0)
        {
            string folder = queue.Dequeue();
            FoldersListed++;
            IAsyncEnumerator<FileEntry> entries = context.Files.ListAsync(folder, new FileListOptions(includeHidden), cancellationToken)
                .GetAsyncEnumerator(cancellationToken);
            try
            {
                while (true)
                {
                    FileEntry entry;
                    try
                    {
                        if (!await entries.MoveNextAsync().ConfigureAwait(false))
                        {
                            break;
                        }

                        entry = entries.Current;
                    }
                    catch (Exception e) when (e is UnauthorizedAccessException or IOException)
                    {
                        Unreadable(folder, e);
                        break;
                    }

                    cancellationToken.ThrowIfCancellationRequested();
                    if (Enters(entry))
                    {
                        queue.Enqueue(entry.FullPath);
                    }

                    yield return entry;
                }
            }
            finally
            {
                await entries.DisposeAsync().ConfigureAwait(false);
            }
        }
    }

    /// <summary>One folder's entries, listed whole; null when it can't be read (the error is written).</summary>
    public async Task<List<FileEntry>?> ListAsync(string folder, CancellationToken cancellationToken)
    {
        FoldersListed++;
        var entries = new List<FileEntry>();
        try
        {
            await foreach (FileEntry entry in context.Files.ListAsync(folder, new FileListOptions(includeHidden), cancellationToken).ConfigureAwait(false))
            {
                entries.Add(entry);
            }
        }
        catch (Exception e) when (e is UnauthorizedAccessException or IOException)
        {
            Unreadable(folder, e);
            return null;
        }

        return entries;
    }

    /// <summary>True for a folder the walk goes into: not a link, and not skipped by the caller.</summary>
    public bool Enters(FileEntry entry) =>
        entry.IsFolder && !entry.Attributes.HasFlag(FileEntryAttributes.ReparsePoint) && (enter?.Invoke(entry) ?? true);

    private void Unreadable(string folder, Exception e)
    {
        // A folder that vanished while the walk ran is simply gone; others are reported.
        if (e is DirectoryNotFoundException)
        {
            return;
        }

        CommandException error = FileContent.Unreadable(folder, e);
        context.Out.Write(new ErrorItem(error.Message, error.Code, error.Hint));
    }
}
