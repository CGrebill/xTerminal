using System.Runtime.CompilerServices;
using XTerminal.Core.Language;
using XTerminal.Extensibility;

namespace XTerminal.Core.Engine;

/// <summary>File system queries over <c>System.IO</c> (D-089 item 4): BCL only, no P/Invoke (§2.3 rule 2). It never
/// follows reparse points while enumerating (§7.3 Paths), and reads cloud placeholders from their attribute bits.
/// Paths are Windows paths, so it is meant for Windows.</summary>
public sealed class PhysicalFileQueries : IFileQueries
{
    // FILE_ATTRIBUTE_RECALL_ON_OPEN and FILE_ATTRIBUTE_RECALL_ON_DATA_ACCESS have no FileAttributes names.
    private const FileAttributes _recallOnOpen = (FileAttributes)0x00040000;
    private const FileAttributes _recallOnDataAccess = (FileAttributes)0x00400000;

    /// <inheritdoc/>
    public ValueTask<FileEntry?> GetAsync(string path, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        cancellationToken.ThrowIfCancellationRequested();
        var folder = new DirectoryInfo(path);
        if (folder.Exists)
        {
            return ValueTask.FromResult<FileEntry?>(ToEntry(folder));
        }

        var file = new FileInfo(path);
        return ValueTask.FromResult(file.Exists ? ToEntry(file) : null);
    }

    /// <inheritdoc/>
    public async IAsyncEnumerable<FileEntry> ListAsync(string folder, FileListOptions options, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(folder);
        ArgumentNullException.ThrowIfNull(options);
        await Task.Yield();
        var directory = new DirectoryInfo(folder);
        if (!directory.Exists)
        {
            throw File.Exists(folder)
                ? new IOException($"{folder} is a file, not a folder.")
                : new DirectoryNotFoundException($"There is no folder {folder}.");
        }

        var enumeration = new EnumerationOptions
        {
            RecurseSubdirectories = false,
            // False: a folder that can't be read must fail (access denied), not list as empty. Only the folder itself is
            // opened, since nothing recurses.
            IgnoreInaccessible = false,
            ReturnSpecialDirectories = false,
            AttributesToSkip = options.IncludeHidden ? 0 : FileAttributes.Hidden,
        };
        foreach (FileSystemInfo info in directory.EnumerateFileSystemInfos("*", enumeration))
        {
            cancellationToken.ThrowIfCancellationRequested();
            yield return ToEntry(info);
        }
    }

    /// <inheritdoc/>
    public ValueTask<Stream> OpenReadAsync(string path, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        cancellationToken.ThrowIfCancellationRequested();

        // Shared for reading, writing and deleting, so a log that is being written can be read.
        return ValueTask.FromResult<Stream>(new FileStream(path, FileMode.Open, FileAccess.Read,
            FileShare.ReadWrite | FileShare.Delete, 81_920, useAsync: true));
    }

    /// <inheritdoc/>
    public string? ParentOf(string folder)
    {
        ArgumentException.ThrowIfNullOrEmpty(folder);
        return WindowsPath.Parent(WindowsPath.Full(folder, "."));
    }

    /// <summary>True for a reparse point that is a link: a symbolic link or a junction, which have a target. Other
    /// reparse points, such as OneDrive's cloud files and folders, are ordinary entries and are walked into. When the
    /// target can't be read, the entry counts as a link, so it is never followed.</summary>
    private static bool IsLink(FileSystemInfo info)
    {
        try
        {
            return info.LinkTarget is not null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return true;
        }
    }

    private static FileEntry ToEntry(FileSystemInfo info)
    {
        FileAttributes attributes = info.Attributes;
        FileEntryAttributes flags = FileEntryAttributes.None;
        if (attributes.HasFlag(FileAttributes.Hidden))
        {
            flags |= FileEntryAttributes.Hidden;
        }

        if (attributes.HasFlag(FileAttributes.System))
        {
            flags |= FileEntryAttributes.System;
        }

        if (attributes.HasFlag(FileAttributes.ReadOnly) && info is FileInfo)
        {
            flags |= FileEntryAttributes.ReadOnly;
        }

        if (attributes.HasFlag(FileAttributes.ReparsePoint) && IsLink(info))
        {
            flags |= FileEntryAttributes.ReparsePoint;
        }

        if ((attributes & (_recallOnOpen | _recallOnDataAccess | FileAttributes.Offline)) != 0)
        {
            flags |= FileEntryAttributes.CloudPlaceholder;
        }

        bool isFolder = info is DirectoryInfo;
        return new FileEntry(info.FullName, info.Name, isFolder, isFolder ? null : ((FileInfo)info).Length,
            new DateTimeOffset(info.LastWriteTimeUtc, TimeSpan.Zero), flags);
    }
}
