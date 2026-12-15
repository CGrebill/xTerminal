using XTerminal.Core.Engine;
using XTerminal.Extensibility;

namespace XTerminal.Core.Tests.Fakes;

// Shared by source link with XTerminal.Modules.Tests, XTerminal.UI.Tests and the latency bench (D-089 item 5), so it
// uses only the public API and nothing from xUnit.

/// <summary>A Recycle Bin over an <see cref="InMemoryFileSystem"/>. It predicts with the real rules
/// (<see cref="RecyclePrediction"/>): UNC paths, paths of 260 characters or more and the roots in
/// <see cref="NoBinRoots"/> can't be recycled. Recycled items are kept, by record, until they are restored.</summary>
internal sealed class FakeRecycleBin(InMemoryFileSystem files) : IRecycleBin
{
    private readonly object _gate = new();
    private readonly Dictionary<string, IReadOnlyList<(FileEntry Entry, byte[]? Content)>> _items = new(StringComparer.Ordinal);
    private int _next;

    /// <summary>Volume roots with no Recycle Bin, such as <c>D:\</c>.</summary>
    public HashSet<string> NoBinRoots { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>While true, every recycled item loses its <c>$I</c> record: the item is gone for good (D-083 item 11).</summary>
    public bool LoseRecords { get; set; }

    /// <summary>How many items are in the bin.</summary>
    public int Count
    {
        get
        {
            lock (_gate)
            {
                return _items.Count;
            }
        }
    }

    public ValueTask<RecycleCheck> CanRecycleAsync(string path, long size, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(path);
        cancellationToken.ThrowIfCancellationRequested();
        string root = path.StartsWith(@"\\", StringComparison.Ordinal) ? path : InMemoryFileSystem.Root(InMemoryFileSystem.Normalize(path));
        var facts = new VolumeFacts(root, DriveKind.Fixed, BinWorks: !NoBinRoots.Contains(root), DeleteImmediately: false, MaxCapacityBytes: null);
        return ValueTask.FromResult(RecyclePrediction.Decide(facts, path, size));
    }

    public ValueTask<RecycleOutcome> RecycleAsync(string path, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        IReadOnlyList<(FileEntry, byte[]?)> taken = files.Detach(path);
        lock (_gate)
        {
            if (LoseRecords)
            {
                return ValueTask.FromResult(new RecycleOutcome(DeleteOutcome.DeletedPermanently, null));
            }

            string record = $@"C:\$Recycle.Bin\S-1-5-21\$I{++_next:D6}";
            _items[record] = taken;
            return ValueTask.FromResult(new RecycleOutcome(DeleteOutcome.Recycled, record));
        }
    }

    public ValueTask<UndoCheck> CanRestoreAsync(string record, string originalPath, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            if (!_items.ContainsKey(record))
            {
                return ValueTask.FromResult(new UndoCheck(false, "It is no longer in the Recycle Bin."));
            }
        }

        return files.Exists(originalPath)
            ? ValueTask.FromResult(new UndoCheck(false, $"Something else is at {originalPath} now."))
            : ValueTask.FromResult(new UndoCheck(true, null));
    }

    public ValueTask RestoreAsync(string record, string originalPath, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        IReadOnlyList<(FileEntry, byte[]?)> items;
        lock (_gate)
        {
            if (!_items.Remove(record, out items!))
            {
                throw new InvalidOperationException("It is no longer in the Recycle Bin.");
            }
        }

        if (files.Exists(originalPath))
        {
            throw new IOException($"{originalPath} already exists.", unchecked((int)0x800700B7));
        }

        files.Attach(items);
        return ValueTask.CompletedTask;
    }
}
