using XTerminal.Core.Language;
using XTerminal.Extensibility;

namespace XTerminal.Core.Processes;

/// <summary>The programs on PATH, as the language reads them (§4.2 Existence, build plan 7.3). The host lists each PATH
/// folder in the background as soon as it is built; until the listing lands every word is Unknown, which only joins a
/// chooser (Enter never waits or guesses). A No older than the recheck time lists PATH again, so a tool installed a
/// minute ago is found on the next line. A run never trusts this cache: resolving reads the disk.</summary>
internal sealed class ProgramCache : IProgramCache
{
    private readonly IFileQueries _files;
    private readonly IReadOnlyDictionary<string, string> _environment;
    private readonly TimeProvider _time;
    private readonly TimeSpan _recheck;
    private readonly IReadOnlyList<string> _extensions;
    private readonly object _gate = new();
    private HashSet<string>? _names;
    private DateTimeOffset _listedAt;
    private Task _listing = Task.CompletedTask;
    private bool _relisting;

    public ProgramCache(IFileQueries files, IReadOnlyDictionary<string, string> environment, TimeProvider time, TimeSpan recheck)
    {
        _files = files;
        _environment = environment;
        _time = time;
        _recheck = recheck;
        _extensions = ProcessEnvironment.PathExtensions(environment);
        Ready = Task.Run(ListAsync);
        _listing = Ready;
    }

    /// <summary>Raised when an answer changed: read the line again.</summary>
    public event EventHandler? Changed;

    /// <summary>Completes when the first listing has landed.</summary>
    public Task Ready { get; }

    /// <summary>Completes when the newest listing has landed; for tests.</summary>
    internal Task Listing
    {
        get
        {
            lock (_gate)
            {
                return _listing;
            }
        }
    }

    public Existence IsOnPath(string program)
    {
        // A path (.\build.cmd) is the path cache's business; only words are looked up on PATH.
        if (string.IsNullOrEmpty(program) || ProgramResolver.IsPath(program))
        {
            return Existence.No;
        }

        HashSet<string>? names;
        lock (_gate)
        {
            names = _names;
        }

        if (names is null)
        {
            return Existence.Unknown;
        }

        if (ProgramResolver.Names(program, _extensions).Any(names.Contains))
        {
            return Existence.Yes;
        }

        lock (_gate)
        {
            if (!_relisting && _time.GetUtcNow() - _listedAt > _recheck)
            {
                _relisting = true;
                _listing = Task.Run(ListAsync);
            }
        }

        return Existence.No;
    }

    private async Task ListAsync()
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string folder in ProcessEnvironment.PathFolders(_environment))
        {
            try
            {
                await foreach (FileEntry entry in _files.ListAsync(folder, new FileListOptions(IncludeHidden: true), CancellationToken.None).ConfigureAwait(false))
                {
                    if (!entry.IsFolder && _extensions.Any(e => entry.Name.EndsWith(e, StringComparison.OrdinalIgnoreCase)))
                    {
                        names.Add(entry.Name);
                    }
                }
            }
#pragma warning disable CA1031 // A folder that can't be listed is skipped, whatever the reason.
            catch (Exception)
#pragma warning restore CA1031
            {
            }
        }

        bool changed;
        lock (_gate)
        {
            changed = _names is null || !_names.SetEquals(names);
            _names = names;
            _listedAt = _time.GetUtcNow();
            _relisting = false;
        }

        if (!changed)
        {
            return;
        }

        try
        {
            Changed?.Invoke(this, EventArgs.Empty);
        }
#pragma warning disable CA1031 // A throwing handler must not fault the listing, and so Ready.
        catch (Exception)
#pragma warning restore CA1031
        {
        }
    }
}
