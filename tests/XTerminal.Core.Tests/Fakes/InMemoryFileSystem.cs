using System.Runtime.CompilerServices;
using XTerminal.Core.Engine;
using XTerminal.Extensibility;

namespace XTerminal.Core.Tests.Fakes;

// Shared by source link with XTerminal.Modules.Tests, XTerminal.UI.Tests and the latency bench (D-089 item 5), so it
// uses only the public API and nothing from xUnit. Windows path rules are applied lexically, so it runs on Linux.

/// <summary>An in-memory file system behind <see cref="IFileQueries"/> and <see cref="IFileOperations"/>: file
/// contents, per-entry times, and volumes by root (a move between roots fails as on Windows, so the effects service
/// copies and deletes). Calls complete synchronously unless a hook makes them wait, so tests that await
/// <c>session.Ready</c> and <c>block.Completion</c> pay nothing.</summary>
internal sealed class InMemoryFileSystem : IFileQueries, IFileOperations
{
    private const int _notSameDevice = unchecked((int)0x80070011);
    private const int _fileExists = unchecked((int)0x80070050);
    private const int _alreadyExists = unchecked((int)0x800700B7);
    private const int _notEmpty = unchecked((int)0x80070091);

    private static readonly DateTimeOffset StartTime = new(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);

    private readonly object _gate = new();
    private readonly Dictionary<string, FileEntry> _entries = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, List<string>> _children = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, byte[]> _contents = new(StringComparer.OrdinalIgnoreCase);
    private int _listCount;
    private int _readCount;
    private int _clock;

    /// <summary>Called before a listing starts; may wait, block or throw.</summary>
    public Func<string, CancellationToken, ValueTask>? BeforeList { get; set; }

    /// <summary>Called before each listed entry is yielded, with its index; may wait or throw.</summary>
    public Func<string, int, CancellationToken, ValueTask>? BeforeEntry { get; set; }

    /// <summary>Called before a stat; may wait or throw.</summary>
    public Func<string, CancellationToken, ValueTask>? BeforeGet { get; set; }

    /// <summary>Called before each write (create, copy, move, delete, write) with the path it changes; may wait or throw.</summary>
    public Func<string, CancellationToken, ValueTask>? BeforeWrite { get; set; }

    /// <summary>How many listings were started.</summary>
    public int ListCount => Volatile.Read(ref _listCount);

    /// <summary>How many times a file's content was opened: listing and stat never count.</summary>
    public int ReadCount => Volatile.Read(ref _readCount);

    /// <summary>Adds a folder and its missing parents.</summary>
    public InMemoryFileSystem AddFolder(string path, bool hidden = false)
    {
        Add(Normalize(path), isFolder: true, content: null, hidden ? FileEntryAttributes.Hidden : FileEntryAttributes.None);
        return this;
    }

    /// <summary>Adds a file of <paramref name="length"/> zero bytes and its missing parent folders.</summary>
    public InMemoryFileSystem AddFile(string path, long length = 0, bool hidden = false)
    {
        Add(Normalize(path), isFolder: false, new byte[length], hidden ? FileEntryAttributes.Hidden : FileEntryAttributes.None);
        return this;
    }

    /// <summary>Adds a file with text content (UTF-8) and its missing parent folders.</summary>
    public InMemoryFileSystem AddText(string path, string text)
    {
        Add(Normalize(path), isFolder: false, System.Text.Encoding.UTF8.GetBytes(text), FileEntryAttributes.None);
        return this;
    }

    /// <summary>Adds a file with this content and its missing parent folders.</summary>
    public InMemoryFileSystem AddBytes(string path, byte[] content)
    {
        ArgumentNullException.ThrowIfNull(content);
        Add(Normalize(path), isFolder: false, [.. content], FileEntryAttributes.None);
        return this;
    }

    /// <summary>Adds a file with text content in an encoding, with or without its byte order mark.</summary>
    public InMemoryFileSystem AddText(string path, string text, System.Text.Encoding encoding, bool bom)
    {
        ArgumentNullException.ThrowIfNull(encoding);
        byte[] body = encoding.GetBytes(text);
        return AddBytes(path, bom ? [.. encoding.GetPreamble(), .. body] : body);
    }

    /// <summary>Adds a cloud placeholder: a file whose content isn't on the disk. Reading it here succeeds (the download);
    /// through a host, the content guard refuses it to commands without <c>ReadsContent</c>.</summary>
    public InMemoryFileSystem AddCloudPlaceholder(string path, long length, byte[]? content = null)
    {
        Add(Normalize(path), isFolder: false, content ?? new byte[length], FileEntryAttributes.CloudPlaceholder);
        return this;
    }

    /// <summary>Adds a link (a junction or symbolic link to a folder): a folder entry with the reparse point attribute.</summary>
    public InMemoryFileSystem AddLink(string path)
    {
        Add(Normalize(path), isFolder: true, content: null, FileEntryAttributes.ReparsePoint);
        return this;
    }

    /// <summary>Adds entries relative to a folder: names ending in <c>\</c> are folders.</summary>
    public InMemoryFileSystem AddEntries(string folder, params string[] entries)
    {
        AddFolder(folder);
        foreach (string entry in entries)
        {
            string full = Normalize(folder.TrimEnd('\\') + @"\" + entry.TrimEnd('\\'));
            bool hidden = Name(full).StartsWith('.');
            if (entry.EndsWith('\\'))
            {
                AddFolder(full, hidden);
            }
            else
            {
                AddFile(full, entry.Length, hidden);
            }
        }

        return this;
    }

    /// <summary>True when a file or folder is at the path.</summary>
    public bool Exists(string path)
    {
        lock (_gate)
        {
            return _entries.ContainsKey(Normalize(path));
        }
    }

    /// <summary>The entry at a path, or null.</summary>
    public FileEntry? Entry(string path)
    {
        lock (_gate)
        {
            return _entries.GetValueOrDefault(Normalize(path));
        }
    }

    /// <summary>A file's content as UTF-8 text.</summary>
    public string ReadText(string path)
    {
        lock (_gate)
        {
            return System.Text.Encoding.UTF8.GetString(_contents[Normalize(path)]);
        }
    }

    /// <summary>Replaces a file's content, as another program would; its time moves on.</summary>
    public void WriteText(string path, string text)
    {
        lock (_gate)
        {
            string full = Normalize(path);
            if (!_entries.TryGetValue(full, out FileEntry? entry) || entry.IsFolder)
            {
                throw new FileNotFoundException($"There is no file {full}.");
            }

            byte[] content = System.Text.Encoding.UTF8.GetBytes(text);
            _contents[full] = content;
            _entries[full] = entry with { Length = content.Length, LastWriteTime = Tick() };
        }
    }

    /// <summary>Every path with its kind and content, sorted: two snapshots are equal when nothing changed.</summary>
    public string Snapshot()
    {
        lock (_gate)
        {
            return string.Join('\n', _entries.Keys.Order(StringComparer.Ordinal).Select(key =>
            {
                FileEntry entry = _entries[key];
                return entry.IsFolder
                    ? $"{entry.FullPath}\\ {entry.Attributes}"
                    : $"{entry.FullPath} {entry.Attributes} {Convert.ToHexString(_contents[key])} {entry.LastWriteTime:O}";
            }));
        }
    }

    /// <summary>Removes a file or folder with everything in it and returns it, for the fake Recycle Bin.</summary>
    public IReadOnlyList<(FileEntry Entry, byte[]? Content)> Detach(string path)
    {
        lock (_gate)
        {
            string full = Normalize(path);
            if (!_entries.ContainsKey(full))
            {
                throw new FileNotFoundException($"There is no file or folder {full}.");
            }

            var taken = new List<(FileEntry, byte[]?)>();
            Take(full, taken);
            if (Parent(full) is { } parent)
            {
                _children[parent].RemoveAll(c => string.Equals(c, full, StringComparison.OrdinalIgnoreCase));
            }

            return taken;
        }
    }

    /// <summary>Puts back what <see cref="Detach"/> took, at the same paths.</summary>
    public void Attach(IReadOnlyList<(FileEntry Entry, byte[]? Content)> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        lock (_gate)
        {
            foreach ((FileEntry entry, byte[]? content) in items)
            {
                if (Parent(entry.FullPath) is { } parent && !_entries.ContainsKey(parent))
                {
                    Add(parent, isFolder: true, content: null, FileEntryAttributes.None);
                }

                Put(entry, content);
            }
        }
    }

    public async ValueTask<FileEntry?> GetAsync(string path, CancellationToken cancellationToken)
    {
        if (BeforeGet is { } hook)
        {
            await hook(path, cancellationToken).ConfigureAwait(false);
        }

        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            return _entries.GetValueOrDefault(Normalize(path));
        }
    }

    public async IAsyncEnumerable<FileEntry> ListAsync(string folder, FileListOptions options, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(options);
        Interlocked.Increment(ref _listCount);
        if (BeforeList is { } hook)
        {
            await hook(folder, cancellationToken).ConfigureAwait(false);
        }

        string full = Normalize(folder);
        FileEntry[] entries;
        lock (_gate)
        {
            if (!_entries.TryGetValue(full, out FileEntry? self))
            {
                throw new DirectoryNotFoundException($"There is no folder {full}.");
            }

            if (!self.IsFolder)
            {
                throw new IOException($"{full} is a file.");
            }

            entries = [.. _children[full].Select(child => _entries[child]).Where(e => options.IncludeHidden || !e.IsHidden)];
        }

        for (int i = 0; i < entries.Length; i++)
        {
            if (BeforeEntry is { } before)
            {
                await before(full, i, cancellationToken).ConfigureAwait(false);
            }

            cancellationToken.ThrowIfCancellationRequested();
            yield return entries[i];
        }
    }

    public string? ParentOf(string folder) => Parent(Normalize(folder));

    public async ValueTask CreateFolderAsync(string path, CancellationToken cancellationToken)
    {
        string full = await BeforeAsync(path, cancellationToken).ConfigureAwait(false);
        lock (_gate)
        {
            if (_entries.ContainsKey(full))
            {
                throw new IOException($"{full} already exists.", _alreadyExists);
            }

            RequireParent(full);
            Put(Make(full, isFolder: true, null, FileEntryAttributes.None), null);
        }
    }

    public async ValueTask CopyFileAsync(string source, string destination, bool overwrite, CancellationToken cancellationToken)
    {
        string to = await BeforeAsync(destination, cancellationToken).ConfigureAwait(false);
        lock (_gate)
        {
            string from = Normalize(source);
            if (!_entries.TryGetValue(from, out FileEntry? file) || file.IsFolder)
            {
                throw new FileNotFoundException($"There is no file {from}.");
            }

            if (_entries.TryGetValue(to, out FileEntry? existing))
            {
                if (!overwrite || existing.IsFolder)
                {
                    throw new IOException($"{to} already exists.", _fileExists);
                }

                Remove(to);
            }

            RequireParent(to);
            Put(Make(to, isFolder: false, [.. _contents[from]], file.Attributes & ~FileEntryAttributes.ReparsePoint), null);
        }
    }

    public async ValueTask MoveAsync(string source, string destination, CancellationToken cancellationToken)
    {
        string to = await BeforeAsync(destination, cancellationToken).ConfigureAwait(false);
        lock (_gate)
        {
            string from = Normalize(source);
            if (!_entries.ContainsKey(from))
            {
                throw new FileNotFoundException($"There is no file or folder {from}.");
            }

            if (!string.Equals(Root(from), Root(to), StringComparison.OrdinalIgnoreCase))
            {
                throw new IOException($"{to} is on another volume.", _notSameDevice);
            }

            bool caseOnly = string.Equals(from, to, StringComparison.OrdinalIgnoreCase);
            if (!caseOnly && _entries.ContainsKey(to))
            {
                throw new IOException($"{to} already exists.", _alreadyExists);
            }

            if (!caseOnly && to.StartsWith(from + @"\", StringComparison.OrdinalIgnoreCase))
            {
                throw new IOException($"{from} can't be moved into itself.");
            }

            RequireParent(to);
            var taken = new List<(FileEntry, byte[]?)>();
            Take(from, taken);
            if (Parent(from) is { } parent)
            {
                _children[parent].RemoveAll(c => string.Equals(c, from, StringComparison.OrdinalIgnoreCase));
            }

            foreach ((FileEntry entry, byte[]? content) in taken)
            {
                string path = to + entry.FullPath[from.Length..];
                Put(entry with { FullPath = path, Name = Name(path) }, content);
            }
        }
    }

    public async ValueTask DeleteFileAsync(string path, CancellationToken cancellationToken)
    {
        string full = await BeforeAsync(path, cancellationToken).ConfigureAwait(false);
        lock (_gate)
        {
            if (!_entries.TryGetValue(full, out FileEntry? entry) || entry.IsFolder)
            {
                throw new FileNotFoundException($"There is no file {full}.");
            }

            Remove(full);
        }
    }

    public async ValueTask DeleteFolderAsync(string path, bool recursive, CancellationToken cancellationToken)
    {
        string full = await BeforeAsync(path, cancellationToken).ConfigureAwait(false);
        lock (_gate)
        {
            if (!_entries.TryGetValue(full, out FileEntry? entry) || !entry.IsFolder)
            {
                throw new DirectoryNotFoundException($"There is no folder {full}.");
            }

            if (!recursive && _children[full].Count > 0)
            {
                throw new IOException($"{full} isn't empty.", _notEmpty);
            }

            Remove(full);
        }
    }

    public ValueTask<Stream> OpenReadAsync(string path, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Interlocked.Increment(ref _readCount);
        lock (_gate)
        {
            string full = Normalize(path);
            return _contents.TryGetValue(full, out byte[]? content)
                ? ValueTask.FromResult<Stream>(new MemoryStream(content, writable: false))
                : throw new FileNotFoundException($"There is no file {full}.");
        }
    }

    public async ValueTask WriteFileAsync(string path, Stream content, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(content);
        string full = await BeforeAsync(path, cancellationToken).ConfigureAwait(false);
        using var buffer = new MemoryStream();
        await content.CopyToAsync(buffer, cancellationToken).ConfigureAwait(false);
        lock (_gate)
        {
            if (_entries.TryGetValue(full, out FileEntry? existing))
            {
                if (existing.IsFolder)
                {
                    throw new UnauthorizedAccessException($"{full} is a folder.");
                }

                Remove(full);
            }

            RequireParent(full);
            Put(Make(full, isFolder: false, buffer.ToArray(), FileEntryAttributes.None), null);
        }
    }

    /// <summary>Resolves <c>.</c> and <c>..</c>, uses <c>\</c>, and keeps a drive root's separator.</summary>
    public static string Normalize(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        bool unc = path.StartsWith(@"\\", StringComparison.Ordinal);
        var parts = new List<string>();
        foreach (string part in path.Split(['\\', '/'], StringSplitOptions.RemoveEmptyEntries))
        {
            if (part == ".")
            {
                continue;
            }

            if (part == "..")
            {
                if (parts.Count > (unc ? 2 : 1))
                {
                    parts.RemoveAt(parts.Count - 1);
                }

                continue;
            }

            parts.Add(part);
        }

        string full = (unc ? @"\\" : string.Empty) + string.Join('\\', parts);
        return !unc && parts.Count == 1 ? full + @"\" : full;
    }

    /// <summary>The parent of a normalised path, or null at a root.</summary>
    public static string? Parent(string full)
    {
        ArgumentNullException.ThrowIfNull(full);
        bool unc = full.StartsWith(@"\\", StringComparison.Ordinal);
        string[] parts = full.Split('\\', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length <= (unc ? 2 : 1))
        {
            return null;
        }

        return Normalize((unc ? @"\\" : string.Empty) + string.Join('\\', parts[..^1]));
    }

    /// <summary>The volume a normalised path is on: <c>C:\</c> or <c>\\server\share</c>.</summary>
    public static string Root(string full)
    {
        ArgumentNullException.ThrowIfNull(full);
        string root = full;
        while (Parent(root) is { } parent)
        {
            root = parent;
        }

        return root;
    }

    private static string Name(string full) => Parent(full) is null ? full : full[(full.LastIndexOf('\\') + 1)..];

    private async ValueTask<string> BeforeAsync(string path, CancellationToken cancellationToken)
    {
        if (BeforeWrite is { } hook)
        {
            await hook(path, cancellationToken).ConfigureAwait(false);
        }

        cancellationToken.ThrowIfCancellationRequested();
        return Normalize(path);
    }

    private DateTimeOffset Tick() => StartTime.AddMinutes(++_clock);

    private FileEntry Make(string full, bool isFolder, byte[]? content, FileEntryAttributes attributes)
    {
        if (content is not null)
        {
            _contents[full] = content;
        }

        return new FileEntry(full, Name(full), isFolder, isFolder ? null : content?.Length ?? 0, Tick(), attributes);
    }

    private void RequireParent(string full)
    {
        if (Parent(full) is { } parent && (!_entries.TryGetValue(parent, out FileEntry? folder) || !folder.IsFolder))
        {
            throw new DirectoryNotFoundException($"There is no folder {parent}.");
        }
    }

    private void Add(string full, bool isFolder, byte[]? content, FileEntryAttributes attributes)
    {
        lock (_gate)
        {
            if (_entries.ContainsKey(full))
            {
                return;
            }

            if (Parent(full) is { } parent)
            {
                Add(parent, isFolder: true, content: null, FileEntryAttributes.None);
            }

            if (content is not null)
            {
                _contents[full] = content;
            }

            Put(new FileEntry(full, Name(full), isFolder, isFolder ? null : content?.Length ?? 0, StartTime, attributes), null);
        }
    }

    /// <summary>Adds an entry under its parent (which exists); a content, when given, replaces the stored one.</summary>
    private void Put(FileEntry entry, byte[]? content)
    {
        string full = entry.FullPath;
        if (content is not null)
        {
            _contents[full] = content;
        }

        _entries[full] = entry;
        if (entry.IsFolder)
        {
            _children.TryAdd(full, []);
        }

        if (Parent(full) is { } parent && !_children[parent].Contains(full, StringComparer.OrdinalIgnoreCase))
        {
            _children[parent].Add(full);
        }
    }

    /// <summary>Removes an entry and everything under it, and unlinks it from its parent.</summary>
    private void Remove(string full)
    {
        Take(full, []);
        if (Parent(full) is { } parent)
        {
            _children[parent].RemoveAll(c => string.Equals(c, full, StringComparison.OrdinalIgnoreCase));
        }
    }

    /// <summary>Takes an entry and everything under it out of the maps, parents first, keeping the parent's link.</summary>
    private void Take(string full, List<(FileEntry, byte[]?)> taken)
    {
        FileEntry entry = _entries[full];
        taken.Add((entry, _contents.GetValueOrDefault(full)));
        if (entry.IsFolder)
        {
            foreach (string child in _children[full].ToArray())
            {
                Take(child, taken);
            }

            _children.Remove(full);
        }

        _entries.Remove(full);
        _contents.Remove(full);
    }
}
