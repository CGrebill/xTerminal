using XTerminal.Core.Language;
using XTerminal.Extensibility;

namespace XTerminal.Core.Engine;

/// <summary>The stat cache behind <see cref="IPathCache"/> (architecture §4.2, §7.3 Paths): folder listings, read off
/// the caller's thread. A probe never touches the disk: it answers from a cached listing of the parent folder, or
/// answers Unknown and schedules that listing. When a listing lands, the session raises
/// <see cref="ISession.CachesChanged"/> so the Console reads the line again.</summary>
internal sealed class HereCache(IFileQueries files, Action changed)
{
    /// <summary>Above this many listings the cache starts again; Here is listed anew on its next probe.</summary>
    private const int _maxListings = 256;

    private static readonly string[] ProjectExtensions = [".csproj", ".fsproj", ".vbproj", ".proj", ".sln", ".slnx"];

    private readonly object _gate = new();
    private readonly Dictionary<string, Listing> _listings = new(StringComparer.OrdinalIgnoreCase);

    private enum Status
    {
        Pending,
        Ready,
        Missing,
        Failed,
    }

    /// <summary>A view that reads paths relative to a frozen Here.</summary>
    public IPathCache For(string here) => new View(this, here);

    /// <summary>Lists a folder unless its listing is cached or on its way; completes when it is.</summary>
    public Task WarmAsync(string folder)
    {
        lock (_gate)
        {
            return (_listings.GetValueOrDefault(folder) ?? Start(folder)).Task;
        }
    }

    /// <summary>Lists a folder again; completes when the new listing lands. Until then probes read the old one. Every
    /// other listing goes stale: the next probe that reads it still answers from it, and lists it again.</summary>
    public Task RefreshAsync(string folder)
    {
        lock (_gate)
        {
            foreach ((string key, Listing listing) in _listings)
            {
                if (!string.Equals(key, folder, StringComparison.OrdinalIgnoreCase))
                {
                    listing.Stale = true;
                }
            }

            return Start(folder, _listings.GetValueOrDefault(folder)).Task;
        }
    }

    /// <summary>Forgets every listing (Here changed) and lists the new Here.</summary>
    public Task ResetAsync(string here)
    {
        lock (_gate)
        {
            _listings.Clear();
            return Start(here).Task;
        }
    }

    public PathKind Probe(string full)
    {
        string? parent = WindowsPath.Parent(full);
        lock (_gate)
        {
            if (parent is not null && Get(parent) is { } listing && listing.Status != Status.Pending)
            {
                return listing.Status switch
                {
                    Status.Ready => listing.Entries!.TryGetValue(WindowsPath.Name(full), out FileEntry? entry)
                        ? entry.IsFolder ? PathKind.Folder : PathKind.File
                        : PathKind.None,
                    Status.Missing => PathKind.None,
                    _ => PathKind.Unknown,
                };
            }

            if (Get(full) is { Status: Status.Ready })
            {
                return PathKind.Folder;
            }

            if (parent is null && _listings.GetValueOrDefault(full) is { Status: Status.Missing })
            {
                return PathKind.None;
            }

            string folder = parent ?? full;
            if (!_listings.ContainsKey(folder))
            {
                Start(folder);
            }

            return PathKind.Unknown;
        }
    }

    public bool HoldsProject(string full)
    {
        lock (_gate)
        {
            if (Entries(full) is not { } entries)
            {
                return false;
            }

            return entries.Values.Any(e => !e.IsFolder && ProjectExtensions.Any(x => e.Name.EndsWith(x, StringComparison.OrdinalIgnoreCase)));
        }
    }

    public IReadOnlyList<string> ListFolders(string full)
    {
        lock (_gate)
        {
            return Entries(full) is { } entries
                ? [.. entries.Values.Where(e => e.IsFolder).Select(e => e.Name).Order(StringComparer.OrdinalIgnoreCase)]
                : [];
        }
    }

    /// <summary>A cached listing, or null; a stale one is listed again and answers from its old entries meanwhile.
    /// Call under the lock.</summary>
    private Listing? Get(string folder) =>
        _listings.GetValueOrDefault(folder) is { } listing && listing.Stale ? Start(folder, listing) : _listings.GetValueOrDefault(folder);

    /// <summary>The entries of a cached listing; schedules the listing when there is none. Call under the lock.</summary>
    private Dictionary<string, FileEntry>? Entries(string full)
    {
        if (Get(full) is { } listing)
        {
            return listing.Entries;
        }

        Start(full);
        return null;
    }

    /// <summary>Starts a listing on the thread pool, answering from <paramref name="previous"/> until it lands. Call
    /// under the lock.</summary>
    private Listing Start(string folder, Listing? previous = null)
    {
        if (_listings.Count >= _maxListings)
        {
            _listings.Clear();
        }

        var listing = new Listing { Status = previous?.Status ?? Status.Pending, Entries = previous?.Entries };
        _listings[folder] = listing;
        listing.Task = Task.Run(() => LoadAsync(folder, listing));
        return listing;
    }

    private async Task LoadAsync(string folder, Listing listing)
    {
        var entries = new Dictionary<string, FileEntry>(StringComparer.OrdinalIgnoreCase);
        Status status;
        try
        {
            await foreach (FileEntry entry in files.ListAsync(folder, new FileListOptions(IncludeHidden: true), CancellationToken.None).ConfigureAwait(false))
            {
                entries[entry.Name] = entry;
            }

            status = Status.Ready;
        }
        catch (DirectoryNotFoundException)
        {
            status = Status.Missing;
        }
#pragma warning disable CA1031 // A listing that fails for any other reason leaves existence unknown; nothing may escape.
        catch (Exception)
#pragma warning restore CA1031
        {
            status = Status.Failed;
        }

        lock (_gate)
        {
            listing.Entries = status == Status.Ready ? entries : null;
            listing.Status = status;
        }

        try
        {
            changed();
        }
#pragma warning disable CA1031 // A throwing CachesChanged handler must not fault the listing, and so Ready.
        catch (Exception)
#pragma warning restore CA1031
        {
        }
    }

    private sealed class Listing
    {
        public Task Task { get; set; } = Task.CompletedTask;

        public Status Status { get; set; } = Status.Pending;

        public Dictionary<string, FileEntry>? Entries { get; set; }

        /// <summary>A block ran since it was listed (§4.2): read it, but list it again.</summary>
        public bool Stale { get; set; }
    }

    private sealed class View(HereCache cache, string here) : IPathCache
    {
        public PathKind Probe(string path) => cache.Probe(WindowsPath.Full(here, path));

        public bool HoldsProject(string folder) => cache.HoldsProject(WindowsPath.Full(here, folder));

        public IReadOnlyList<string> ListFolders(string folder) => cache.ListFolders(WindowsPath.Full(here, folder));
    }
}

/// <summary>The caches that arrive in later slices: git (M2), programs on PATH (S4) and packages (M2). They know
/// nothing yet.</summary>
internal sealed class EmptyCaches : IGitCache, IProgramCache, IPackageCache
{
    public static EmptyCaches Instance { get; } = new();

    public bool InRepository => false;

    public Existence BranchExists(string name) => Existence.No;

    public Existence IsOnPath(string program) => Existence.No;

    public Existence IsReferenced(string packageId) => Existence.No;
}
