namespace XTerminal.Core.Data;

/// <summary>The data folder (architecture §10.2, OP-14): where xTerminal keeps what outlives a run. The paths are the
/// OS's own. Folders are created on the first write, so starting xTerminal writes nothing.</summary>
/// <param name="root">The folder's path.</param>
public sealed class DataFolder(string root)
{
    /// <summary>The folder's path.</summary>
    public string Root { get; } = Path.GetFullPath(root ?? throw new ArgumentNullException(nameof(root)));

    /// <summary>The undo journal, <c>undo\journal.jsonl</c> (§5.4).</summary>
    public string UndoJournal => Path.Combine(Root, "undo", "journal.jsonl");

    /// <summary>The saved content of overwritten files, <c>undo\blobs\</c> (§3.6).</summary>
    public string UndoBlobs => Path.Combine(Root, "undo", "blobs");

    /// <summary>Where unreadable files are moved, <c>quarantine\</c> (§10.2).</summary>
    public string Quarantine => Path.Combine(Root, "quarantine");

    /// <summary>Program output too big or too binary for a block, <c>cache\blocks\</c>: one folder per xTerminal run,
    /// deleted when that run exits (build plan 7.3).</summary>
    public string BlockCache => Path.Combine(Root, "cache", "blocks");
}
