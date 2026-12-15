using System.Runtime.CompilerServices;
using XTerminal.Extensibility;

namespace XTerminal.Core.Tests.Fakes;

// Shared by source link with XTerminal.Modules.Tests (D-089 item 5), so it uses only the public API and nothing
// from xUnit. Windows path rules are applied lexically, so it runs on Linux.

/// <summary>An in-memory file system behind <see cref="IFileQueries"/>. Queries complete synchronously unless a hook
/// makes them wait, so tests that await <c>session.Ready</c> and <c>block.Completion</c> pay nothing.</summary>
internal sealed class InMemoryFileQueries : IFileQueries
{
    private static readonly DateTimeOffset Time = new(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);

    private readonly object _gate = new();
    private readonly Dictionary<string, FileEntry> _entries = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, List<string>> _children = new(StringComparer.OrdinalIgnoreCase);
    private int _listCount;

    /// <summary>Called before a listing starts; may wait, block or throw.</summary>
    public Func<string, CancellationToken, ValueTask>? BeforeList { get; set; }

    /// <summary>Called before each listed entry is yielded, with its index; may wait or throw.</summary>
    public Func<string, int, CancellationToken, ValueTask>? BeforeEntry { get; set; }

    /// <summary>Called before a stat; may wait or throw.</summary>
    public Func<string, CancellationToken, ValueTask>? BeforeGet { get; set; }

    /// <summary>How many listings were started.</summary>
    public int ListCount => Volatile.Read(ref _listCount);

    /// <summary>Adds a folder and its missing parents.</summary>
    public InMemoryFileQueries AddFolder(string path, bool hidden = false)
    {
        Add(Normalize(path), isFolder: true, length: null, hidden);
        return this;
    }

    /// <summary>Adds a file and its missing parent folders.</summary>
    public InMemoryFileQueries AddFile(string path, long length = 0, bool hidden = false)
    {
        Add(Normalize(path), isFolder: false, length, hidden);
        return this;
    }

    /// <summary>Adds entries relative to a folder: names ending in <c>\</c> are folders.</summary>
    public InMemoryFileQueries AddEntries(string folder, params string[] entries)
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

    /// <summary>Resolves <c>.</c> and <c>..</c>, uses <c>\</c>, and keeps a drive root's separator.</summary>
    public static string Normalize(string path)
    {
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
        bool unc = full.StartsWith(@"\\", StringComparison.Ordinal);
        string[] parts = full.Split('\\', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length <= (unc ? 2 : 1))
        {
            return null;
        }

        return Normalize((unc ? @"\\" : string.Empty) + string.Join('\\', parts[..^1]));
    }

    private static string Name(string full) => Parent(full) is null ? full : full[(full.LastIndexOf('\\') + 1)..];

    private void Add(string full, bool isFolder, long? length, bool hidden)
    {
        lock (_gate)
        {
            if (_entries.ContainsKey(full))
            {
                return;
            }

            if (Parent(full) is { } parent)
            {
                Add(parent, isFolder: true, length: null, hidden: false);
                _children[parent].Add(full);
            }

            _entries[full] = new FileEntry(full, Name(full), isFolder, isFolder ? null : length, Time,
                hidden ? FileEntryAttributes.Hidden : FileEntryAttributes.None);
            if (isFolder)
            {
                _children[full] = [];
            }
        }
    }
}
