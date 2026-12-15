using XTerminal.Core.Language;
using XTerminal.Extensibility;

namespace XTerminal.Core.Engine;

/// <summary>One journal entry (architecture §5.4): the reversible steps of one block.</summary>
/// <param name="Id">The entry's id, unique in the journal.</param>
/// <param name="SessionName">The Console the block ran in.</param>
/// <param name="BlockNumber">The block's number.</param>
/// <param name="Command">The bound id form (§4.10).</param>
/// <param name="Time">When the first step was recorded.</param>
/// <param name="Actions">The steps, in the order they were recorded.</param>
/// <param name="Sealed">True once the block finished (completed or cancelled); only sealed entries can be undone.</param>
public sealed record UndoEntry(long Id, string SessionName, int BlockNumber, CommandForm Command, DateTimeOffset Time,
    IReadOnlyList<IUndoAction> Actions, bool Sealed);

/// <summary>The app-wide undo journal (architecture §5.4). In memory in M1 slice 1; persisted with file changes.
/// Entries exist only for blocks that recorded a step.</summary>
public sealed class UndoJournal
{
    private readonly object _gate = new();
    private readonly List<Entry> _entries = [];
    private long _nextId;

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

    /// <summary>The Console's newest sealed entry that hasn't been undone, or null (§5.4).</summary>
    /// <param name="sessionName">The Console's name.</param>
    public UndoEntry? Latest(string sessionName)
    {
        lock (_gate)
        {
            return _entries.LastOrDefault(e => e.Sealed && !e.Undone && string.Equals(e.SessionName, sessionName, StringComparison.Ordinal))?.ToEntry();
        }
    }

    /// <summary>The entry of a block, or null when the block recorded nothing.</summary>
    /// <param name="sessionName">The Console's name.</param>
    /// <param name="blockNumber">The block's number.</param>
    public UndoEntry? Find(string sessionName, int blockNumber)
    {
        lock (_gate)
        {
            return _entries.LastOrDefault(e => e.BlockNumber == blockNumber && string.Equals(e.SessionName, sessionName, StringComparison.Ordinal))?.ToEntry();
        }
    }

    internal Entry Begin(string sessionName, int blockNumber, CommandForm bound)
    {
        lock (_gate)
        {
            var entry = new Entry(++_nextId, sessionName, blockNumber, bound, DateTimeOffset.Now);
            _entries.Add(entry);
            return entry;
        }
    }

    internal void Record(Entry entry, IUndoAction action)
    {
        lock (_gate)
        {
            if (entry.Sealed)
            {
                throw new InvalidOperationException("The block has finished; its undo entry is sealed.");
            }

            entry.Actions.Add(action);
        }
    }

    internal void Seal(Entry entry)
    {
        lock (_gate)
        {
            entry.Sealed = true;
        }
    }

    internal sealed class Entry(long id, string sessionName, int blockNumber, CommandForm command, DateTimeOffset time)
    {
        public long Id { get; } = id;

        public string SessionName { get; } = sessionName;

        public int BlockNumber { get; } = blockNumber;

        public List<IUndoAction> Actions { get; } = [];

        public bool Sealed { get; set; }

        public bool Undone { get; set; }

        public UndoEntry ToEntry() => new(Id, SessionName, BlockNumber, command, time, [.. Actions], Sealed);
    }
}

/// <summary>The effects service of one block (architecture §3.5). In M1 slice 1 it only records undo steps; the
/// journal entry is created with the first one.</summary>
internal sealed class EffectsService(RunMode mode, UndoJournal journal, string sessionName, int blockNumber, CommandForm bound) : IEffects
{
    private readonly object _gate = new();
    private UndoJournal.Entry? _entry;
    private bool _sealed;

    public RunMode Mode { get; } = mode;

    public ValueTask RecordUndoAsync(IUndoAction action, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(action);
        if (Mode == RunMode.Preview)
        {
            return ValueTask.CompletedTask;
        }

        lock (_gate)
        {
            if (_sealed)
            {
                // A step recorded after the block ended (work the command didn't await) has no entry to join.
                throw new InvalidOperationException("The block has finished; its undo entry is sealed.");
            }

            _entry ??= journal.Begin(sessionName, blockNumber, bound);
        }

        journal.Record(_entry, action);
        return ValueTask.CompletedTask;
    }

    /// <summary>Seals the entry, if one was created: completed and cancelled blocks alike (§3.6).</summary>
    public void Seal()
    {
        lock (_gate)
        {
            _sealed = true;
            if (_entry is not null)
            {
                journal.Seal(_entry);
            }
        }
    }
}
