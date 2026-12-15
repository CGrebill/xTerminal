namespace XTerminal.Extensibility;

/// <summary>File attributes a listing shows (architecture §3.10). Preview API (D-032, AQ-34).</summary>
[Flags]
public enum FileEntryAttributes
{
    /// <summary>None.</summary>
    None = 0,

    /// <summary>Hidden.</summary>
    Hidden = 1,

    /// <summary>A system file.</summary>
    System = 2,

    /// <summary>Read-only.</summary>
    ReadOnly = 4,

    /// <summary>A reparse point: a junction or a symbolic link. Never followed while enumerating (§7.3).</summary>
    ReparsePoint = 8,

    /// <summary>A cloud placeholder whose content isn't on the disk.</summary>
    CloudPlaceholder = 16,
}

/// <summary>A file or a folder (architecture §3.10, D-089 item 1). Preview API (D-032, AQ-34).</summary>
/// <param name="FullPath">The absolute Windows path.</param>
/// <param name="Name">The name, the last segment of the path.</param>
/// <param name="IsFolder">True for folders.</param>
/// <param name="Length">The size in bytes; null for folders.</param>
/// <param name="LastWriteTime">When it last changed.</param>
/// <param name="Attributes">Its attributes.</param>
public sealed record FileEntry(string FullPath, string Name, bool IsFolder, long? Length, DateTimeOffset LastWriteTime,
    FileEntryAttributes Attributes) : IResultItem, IHasPath
{
    /// <inheritdoc/>
    string IHasPath.Path => FullPath;

    /// <inheritdoc/>
    public string Key => FullPath;

    /// <summary>The extension with its dot (<c>.cs</c>), read from the name; empty for folders and names without one.</summary>
    public string Extension
    {
        get
        {
            int dot = Name.LastIndexOf('.');
            return IsFolder || dot <= 0 ? string.Empty : Name[dot..];
        }
    }

    /// <summary>True when the entry is hidden.</summary>
    public bool IsHidden => Attributes.HasFlag(FileEntryAttributes.Hidden);

    /// <inheritdoc/>
    public string ToText() => Name;
}

/// <summary>What a listing includes.</summary>
/// <param name="IncludeHidden">True to include hidden entries.</param>
public sealed record FileListOptions(bool IncludeHidden);

/// <summary>Read-only file system queries (architecture §3.2). They run in Preview mode too (§3.5). Paths are
/// absolute Windows paths. Preview API (D-032, AQ-34).</summary>
public interface IFileQueries
{
    /// <summary>The file or folder at a path.</summary>
    /// <param name="path">An absolute path.</param>
    /// <param name="cancellationToken">Cancels the query.</param>
    /// <returns>The entry, or null when nothing is there.</returns>
    ValueTask<FileEntry?> GetAsync(string path, CancellationToken cancellationToken);

    /// <summary>The entries of a folder, in the order the file system gives them, as they are found. Never follows
    /// reparse points into other folders.</summary>
    /// <param name="folder">An absolute path to a folder.</param>
    /// <param name="options">What to include.</param>
    /// <param name="cancellationToken">Cancels the listing.</param>
    /// <exception cref="DirectoryNotFoundException">The folder doesn't exist.</exception>
    /// <exception cref="IOException">The path is a file, or the folder can't be read.</exception>
    /// <exception cref="UnauthorizedAccessException">The folder can't be read.</exception>
    IAsyncEnumerable<FileEntry> ListAsync(string folder, FileListOptions options, CancellationToken cancellationToken);

    /// <summary>The parent folder by Windows path rules, without touching the disk.</summary>
    /// <param name="folder">An absolute path.</param>
    /// <returns>The parent, with a trailing <c>\</c> only for a drive root (<c>C:\</c>); null at a drive or share root.</returns>
    string? ParentOf(string folder);

    /// <summary>Opens a file's content for reading. Read-only, so it runs in Preview too. The file stays shared for
    /// reading, writing and deleting, so a log that is being written can be read.</summary>
    /// <param name="path">An absolute path to a file.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The content, positioned at its start. The caller disposes it.</returns>
    /// <exception cref="CommandException">With the code <c>files.cloud-only</c>: the file is a cloud placeholder and the
    /// command doesn't declare <see cref="Traits.ReadsContent"/>.</exception>
    /// <exception cref="FileNotFoundException">There is no file at the path.</exception>
    /// <exception cref="UnauthorizedAccessException">The file can't be read.</exception>
    ValueTask<Stream> OpenReadAsync(string path, CancellationToken cancellationToken);
}
