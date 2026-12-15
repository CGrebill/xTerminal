using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using XTerminal.Core.Language;
using XTerminal.Extensibility;

namespace XTerminal.Core.Engine;

/// <summary>One reversible step of a journal entry (architecture §5.4).</summary>
/// <param name="Type">The step type: one of the file effects' (<c>files.created-file</c>), or <c>custom</c> for a step a
/// module recorded, which is kept in memory only.</param>
/// <param name="Description">What undoing it does.</param>
/// <param name="Action">The step.</param>
public sealed record UndoStep(string Type, string Description, IUndoAction Action);

/// <summary>One journal entry (architecture §5.4): the reversible steps of one block, or a checkpoint.</summary>
/// <param name="Id">The entry's id, unique in the journal.</param>
/// <param name="RunId">The run of xTerminal it was made in.</param>
/// <param name="Kind">A command's steps or a checkpoint.</param>
/// <param name="SessionName">The Console the block ran in.</param>
/// <param name="BlockNumber">The block's number in its Console and run.</param>
/// <param name="Command">The bound id form (§4.10); null for a checkpoint.</param>
/// <param name="Time">When the entry began.</param>
/// <param name="Steps">The steps, in the order they were recorded.</param>
/// <param name="State">Running, Open or Undone.</param>
/// <param name="Interrupted">True when xTerminal stopped while the block ran (§10.9).</param>
public sealed record UndoEntry(long Id, Guid RunId, UndoEntryKind Kind, string SessionName, int BlockNumber, CommandForm? Command,
    DateTimeOffset Time, IReadOnlyList<UndoStep> Steps, UndoEntryState State, bool Interrupted)
{
    /// <summary>The checkpoint's name, or null.</summary>
    public string? Name { get; init; }

    /// <summary>True once the block finished (completed, cancelled or interrupted); only sealed entries can be undone.</summary>
    public bool Sealed => State != UndoEntryState.Running;
}

/// <summary>The app-wide undo journal (architecture §5.4). With a data folder it lives in <c>undo\journal.jsonl</c> and
/// survives restarts; without one it is in memory. Entries exist only for blocks that recorded a step.</summary>
public sealed class UndoJournal : IDisposable
{
    /// <summary>Command entries kept by compaction (§5.4).</summary>
    internal const int KeepEntries = 200;

    /// <summary>How long entries are kept (§5.4).</summary>
    internal static readonly TimeSpan KeepFor = TimeSpan.FromDays(30);

    private readonly object _gate = new();
    private readonly List<Entry> _entries = [];
    private readonly JournalStore? _store;
    private readonly FileServices _files;
    private long _lastId;

    /// <summary>An in-memory journal.</summary>
    public UndoJournal()
        : this(null, null)
    {
    }

    internal UndoJournal(JournalStore? store, FileServices? files)
    {
        _store = store;
        _files = files ?? new FileServices(new PhysicalFileQueries(), new PhysicalFileOperations(), new NoRecycleBin(),
            new BasicFileErrorExplainer(), BlobStore.For(null));
        if (store is not null)
        {
            // Blobs go to the data folder only while this journal holds the file; a second xTerminal, or one that
            // left a newer journal alone, keeps its blobs in memory and never touches the folder's (§10.2).
            _files = _files with { Blobs = BlobStore.Guarded(_files.Blobs, () => store.Owned) };
        }
        Ready = store is null ? Task.CompletedTask : Task.Run(LoadAsync);
    }

    /// <summary>This run of xTerminal: <c>Undo #n</c> means block n of this run.</summary>
    public Guid RunId { get; } = Guid.NewGuid();

    /// <summary>Completes when the journal file has been read (at once without a data folder). Never faults.</summary>
    public Task Ready { get; }

    /// <summary>What the user should know about the journal: it was quarantined, is newer, or another xTerminal holds
    /// it. Null when all is well. Read it once <see cref="Ready"/> completes.</summary>
    public string? Notice => _store?.Notice;

    /// <summary>True while this instance holds the journal file: the one writer, which also clears what crashed runs
    /// left in the data folder's cache.</summary>
    internal bool OwnsFile => _store?.Owned == true;

    /// <summary>Every entry, oldest first.</summary>
    public IReadOnlyList<UndoEntry> Entries
    {
        get
        {
            lock (_gate)
            {
                return [.. _entries.Select(e => e.ToEntry())];
            }
        }
    }

    internal FileServices Files => _files;

    /// <summary>The Console's newest Open command entry, from this run or an earlier one, or null (§5.4).</summary>
    /// <param name="sessionName">The Console's name.</param>
    public UndoEntry? Latest(string sessionName)
    {
        lock (_gate)
        {
            return LatestEntry(sessionName)?.ToEntry();
        }
    }

    /// <summary>The entry of a block of this run, or null when the block recorded nothing.</summary>
    /// <param name="sessionName">The Console's name.</param>
    /// <param name="blockNumber">The block's number.</param>
    public UndoEntry? Find(string sessionName, int blockNumber)
    {
        lock (_gate)
        {
            return FindEntry(sessionName, blockNumber)?.ToEntry();
        }
    }

    /// <summary>Closes the journal file.</summary>
    public void Dispose() => _store?.Dispose();

    // Command entries without steps (an effect that failed after its entry began) have nothing to undo: they are
    // never a target.
    internal Entry? LatestEntry(string sessionName) =>
        _entries.LastOrDefault(e => e.Kind == UndoEntryKind.Command && e.State == UndoEntryState.Open && e.Steps.Count > 0
            && string.Equals(e.SessionName, sessionName, StringComparison.Ordinal));

    internal Entry? FindEntry(string sessionName, int blockNumber) =>
        _entries.LastOrDefault(e => e.Kind == UndoEntryKind.Command && e.RunId == RunId && e.BlockNumber == blockNumber
            && e.Steps.Count > 0 && string.Equals(e.SessionName, sessionName, StringComparison.Ordinal));

    internal List<Entry> Snapshot()
    {
        lock (_gate)
        {
            return [.. _entries];
        }
    }

    /// <summary>Reads under the journal's lock.</summary>
    internal T Read<T>(Func<UndoJournal, T> read)
    {
        lock (_gate)
        {
            return read(this);
        }
    }

    internal Entry Begin(string sessionName, int blockNumber, CommandForm bound, CommandForm unbound, string? text)
    {
        Entry entry;
        lock (_gate)
        {
            entry = new Entry(++_lastId, RunId, UndoEntryKind.Command, sessionName, blockNumber, DateTimeOffset.Now)
            {
                Bound = bound,
                Unbound = unbound,
                Text = text,
            };
            _entries.Add(entry);
            _store?.Append(Line(w =>
            {
                Head(w, "begin", entry);
                w.WritePropertyName("form");
                w.WriteRawValue(bound.ToJson());
                w.WritePropertyName("unbound");
                w.WriteRawValue(unbound.ToJson());
            }), toDisk: false);
        }

        return entry;
    }

    internal void Record(Entry entry, UndoStep step)
    {
        lock (_gate)
        {
            if (entry.State != UndoEntryState.Running)
            {
                throw new InvalidOperationException("The block has finished; its undo entry is sealed.");
            }

            entry.Steps.Add(step);
            _store?.Append(Line(w =>
            {
                w.WriteString("e", "action");
                w.WriteNumber("id", entry.Id);
                w.WriteString("type", step.Type);
                w.WriteString("description", step.Description);
                w.WriteStartObject("data");
                if (step.Action is IPersistentStep persistent)
                {
                    foreach ((string key, string value) in persistent.Data)
                    {
                        w.WriteString(key, value);
                    }
                }
                else if (step.Action is ModuleStep module)
                {
                    w.WriteString("module", module.Module);
                }

                w.WriteEndObject();
            }), toDisk: false);
        }
    }

    internal void Seal(Entry entry, BlockState state)
    {
        lock (_gate)
        {
            if (entry.State != UndoEntryState.Running)
            {
                return;
            }

            entry.State = UndoEntryState.Open;
            _store?.Append(Line(w =>
            {
                w.WriteString("e", "seal");
                w.WriteNumber("id", entry.Id);
                w.WriteString("state", state.ToString());
            }), toDisk: true);

            // An entry whose effect failed before its first step (a copy that couldn't overwrite) has nothing to undo:
            // it goes, so bare Undo never picks it. The load drops it from the file's lines the same way.
            if (entry.Steps.Count == 0)
            {
                _entries.Remove(entry);
            }
        }
    }

    internal void MarkUndone(Entry entry, string by, int skipped)
    {
        lock (_gate)
        {
            entry.State = UndoEntryState.Undone;
            _store?.Append(Line(w =>
            {
                w.WriteString("e", "undone");
                w.WriteNumber("id", entry.Id);
                w.WriteString("by", by);
                w.WriteNumber("skipped", skipped);
            }), toDisk: true);
        }
    }

    internal Entry AddCheckpoint(string sessionName, int blockNumber, string name)
    {
        lock (_gate)
        {
            var entry = new Entry(++_lastId, RunId, UndoEntryKind.Checkpoint, sessionName, blockNumber, DateTimeOffset.Now)
            {
                Name = name,
                State = UndoEntryState.Open,
            };
            _entries.Add(entry);
            _store?.Append(Line(w =>
            {
                Head(w, "checkpoint", entry);
                w.WriteString("name", name);
            }), toDisk: true);
            return entry;
        }
    }

    private static void Head(Utf8JsonWriter w, string kind, Entry entry)
    {
        w.WriteString("e", kind);
        w.WriteNumber("id", entry.Id);
        w.WriteString("run", entry.RunId.ToString("D"));
        w.WriteString("console", entry.SessionName);
        w.WriteNumber("block", entry.BlockNumber);
        w.WriteString("time", entry.Time.ToString("O", CultureInfo.InvariantCulture));
    }

    private static string Line(Action<Utf8JsonWriter> write)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }))
        {
            writer.WriteStartObject();
            write(writer);
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    // ---- Loading (§5.4, §10.2, §10.9) -----------------------------------------------------------------------

    private async Task LoadAsync()
    {
        try
        {
            IReadOnlyList<string> lines = await _store!.OpenAsync(CancellationToken.None).ConfigureAwait(false);
            var byId = new Dictionary<long, Entry>();
            var raw = new Dictionary<long, List<string>>();
            var parsed = new List<Entry>();
            foreach (string line in lines)
            {
                if (Apply(line, byId, parsed) is long id)
                {
                    (raw.TryGetValue(id, out List<string>? list) ? list : raw[id] = []).Add(line);
                }
            }

            // New ids follow every id in the file, also those of entries dropped below, so an id is never used twice.
            long lastId = parsed.Count == 0 ? 0 : parsed.Max(e => e.Id);

            // Command entries without steps have nothing to undo (see Seal).
            List<Entry> order = [.. parsed.Where(e => e.Kind == UndoEntryKind.Checkpoint || e.Steps.Count > 0)];

            // Entries left unsealed by an earlier run: xTerminal stopped while their blocks ran (§10.9).
            var seals = new List<(Entry Entry, string Line)>();
            foreach (Entry entry in order.Where(e => e.State == UndoEntryState.Running))
            {
                entry.State = UndoEntryState.Open;
                entry.Interrupted = true;
                string seal = Line(w =>
                {
                    w.WriteString("e", "seal");
                    w.WriteNumber("id", entry.Id);
                    w.WriteString("state", nameof(BlockState.Interrupted));
                });
                raw[entry.Id].Add(seal);
                seals.Add((entry, seal));
            }

            List<Entry> kept = Retain(order);
            lock (_gate)
            {
                // Writers wait for Ready, so nothing was recorded meanwhile. Installed before the file is rewritten, so
                // a failure below can't make this run reuse the file's ids.
                _lastId = Math.Max(_lastId, lastId);
                _entries.InsertRange(0, kept);
            }

            bool rewritten = kept.Count < order.Count
                && await _store.RewriteAsync(kept.SelectMany(e => raw[e.Id]), CancellationToken.None).ConfigureAwait(false);
            if (!rewritten)
            {
                foreach ((_, string seal) in seals)
                {
                    _store.Append(seal, toDisk: true);
                }
            }

            // Only the journal's owner may delete blobs: another xTerminal's, or a newer journal's, aren't named here.
            if (_store.Owned)
            {
                DeleteOrphanBlobs(kept);
            }
        }
#pragma warning disable CA1031 // Loading never faults Ready: a journal that can't be loaded goes on in memory.
        catch (Exception)
#pragma warning restore CA1031
        {
            _store?.UseMemory("The undo journal couldn't be loaded: changes made now can be undone only until xTerminal closes.");
        }
    }

    /// <summary>Applies one event line; returns the entry id it belongs to, or null for a line that isn't an event.</summary>
    private long? Apply(string line, Dictionary<long, Entry> byId, List<Entry> order)
    {
        try
        {
            using var document = JsonDocument.Parse(line);
            JsonElement e = document.RootElement;
            if (!e.TryGetProperty("e", out JsonElement kindElement) || !e.TryGetProperty("id", out JsonElement idElement)
                || !idElement.TryGetInt64(out long id))
            {
                return null;
            }

            switch (kindElement.GetString())
            {
                case "begin" or "checkpoint" when !byId.ContainsKey(id):
                    {
                        bool checkpoint = kindElement.GetString() == "checkpoint";
                        var entry = new Entry(id, Guid.Parse(e.GetProperty("run").GetString()!),
                            checkpoint ? UndoEntryKind.Checkpoint : UndoEntryKind.Command, e.GetProperty("console").GetString()!,
                            e.GetProperty("block").GetInt32(), DateTimeOffset.Parse(e.GetProperty("time").GetString()!, CultureInfo.InvariantCulture))
                        {
                            State = checkpoint ? UndoEntryState.Open : UndoEntryState.Running,
                            Name = checkpoint ? e.GetProperty("name").GetString() : null,
                            Bound = !checkpoint && e.TryGetProperty("form", out JsonElement form) ? CommandForm.FromJson(form) : null,
                            Unbound = !checkpoint && e.TryGetProperty("unbound", out JsonElement unbound) ? CommandForm.FromJson(unbound) : null,
                        };
                        byId[id] = entry;
                        order.Add(entry);
                        return id;
                    }

                case "action" when byId.TryGetValue(id, out Entry? entry):
                    {
                        string type = e.GetProperty("type").GetString()!;
                        string description = e.TryGetProperty("description", out JsonElement d) ? d.GetString() ?? type : type;
                        var data = new Dictionary<string, string>(StringComparer.Ordinal);
                        if (e.TryGetProperty("data", out JsonElement dataElement) && dataElement.ValueKind == JsonValueKind.Object)
                        {
                            foreach (JsonProperty property in dataElement.EnumerateObject())
                            {
                                data[property.Name] = property.Value.ValueKind == JsonValueKind.String ? property.Value.GetString()! : property.Value.GetRawText();
                            }
                        }

                        IUndoAction action = FileStep.Types.Contains(type)
                            ? new FileStep(_files, type, data)
                            : new UnavailableStep(description, $"Recorded by {(data.TryGetValue("module", out string? module) ? module : "a module")}; can't be undone after xTerminal restarts");
                        entry.Steps.Add(new UndoStep(type, description, action));
                        return id;
                    }

                case "seal" when byId.TryGetValue(id, out Entry? entry):
                    entry.State = entry.State == UndoEntryState.Undone ? UndoEntryState.Undone : UndoEntryState.Open;
                    entry.Interrupted = e.TryGetProperty("state", out JsonElement state) && state.GetString() == nameof(BlockState.Interrupted);
                    return id;
                case "undone" when byId.TryGetValue(id, out Entry? entry):
                    entry.State = UndoEntryState.Undone;
                    return id;
                default:
                    return null;
            }
        }
        catch (Exception ex) when (ex is JsonException or FormatException or InvalidOperationException or KeyNotFoundException)
        {
            // A line that isn't a valid event is skipped, like a bad line (§10.2).
            return null;
        }
    }

    /// <summary>The entries retention keeps (§5.4): the newest 200 command entries, none older than 30 days, and the
    /// checkpoints among them.</summary>
    private static List<Entry> Retain(List<Entry> entries)
    {
        DateTimeOffset oldest = DateTimeOffset.Now - KeepFor;
        long firstKept = entries.Where(e => e.Kind == UndoEntryKind.Command).Select(e => e.Id).OrderDescending()
            .Skip(KeepEntries - 1).FirstOrDefault();
        return [.. entries.Where(e => e.Time >= oldest && e.Id >= firstKept)];
    }

    private void DeleteOrphanBlobs(List<Entry> kept)
    {
        var named = new HashSet<string>(kept.SelectMany(e => e.Steps).Select(s => s.Action).OfType<IPersistentStep>()
            .Select(s => s.Data.GetValueOrDefault("blob")).OfType<string>(), StringComparer.Ordinal);
        foreach (string blob in _files.Blobs.Names().Where(b => !named.Contains(b)))
        {
            try
            {
                _files.Blobs.Delete(blob);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // Tried again at the next start.
            }
        }
    }

    /// <summary>An entry as the journal holds it.</summary>
    internal sealed class Entry(long id, Guid runId, UndoEntryKind kind, string sessionName, int blockNumber, DateTimeOffset time)
    {
        public long Id { get; } = id;

        public Guid RunId { get; } = runId;

        public UndoEntryKind Kind { get; } = kind;

        public string SessionName { get; } = sessionName;

        public int BlockNumber { get; } = blockNumber;

        public DateTimeOffset Time { get; } = time;

        public CommandForm? Bound { get; init; }

        public CommandForm? Unbound { get; init; }

        public string? Name { get; init; }

        /// <summary>The command in the user's words, when the block that made it is known; else rendered on demand.</summary>
        public string? Text { get; set; }

        public List<UndoStep> Steps { get; } = [];

        public UndoEntryState State { get; set; } = UndoEntryState.Running;

        public bool Interrupted { get; set; }

        public UndoEntry ToEntry() =>
            new(Id, RunId, Kind, SessionName, BlockNumber, Bound, Time, [.. Steps], State, Interrupted) { Name = Name };
    }
}

/// <summary>A step a module recorded with <see cref="IEffects.RecordUndoAsync"/>: kept in memory only.</summary>
internal sealed class ModuleStep(IUndoAction inner, string module) : IUndoAction
{
    public string Module { get; } = module;

    public string Description => inner.Description;

    public ValueTask<UndoCheck> CanUndoAsync(CancellationToken cancellationToken) => inner.CanUndoAsync(cancellationToken);

    public ValueTask UndoAsync(CancellationToken cancellationToken) => inner.UndoAsync(cancellationToken);
}
