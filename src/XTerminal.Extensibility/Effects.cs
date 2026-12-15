namespace XTerminal.Extensibility;

/// <summary>Whether an undo action can still run (architecture §3.6).</summary>
/// <param name="CanUndo">True when it can.</param>
/// <param name="Reason">Why it can't, or null.</param>
public sealed record UndoCheck(bool CanUndo, string? Reason = null);

/// <summary>One reversible step of a command, recorded in the undo journal (architecture §3.6, §5.4). Preview API
/// (D-032, AQ-34).</summary>
public interface IUndoAction
{
    /// <summary>What undoing it does, one line in plain words.</summary>
    string Description { get; }

    /// <summary>Checks the preconditions, e.g. that the copied file is unchanged.</summary>
    /// <param name="cancellationToken">Cancels the check.</param>
    ValueTask<UndoCheck> CanUndoAsync(CancellationToken cancellationToken);

    /// <summary>Reverses the step.</summary>
    /// <param name="cancellationToken">Cancels the undo.</param>
    ValueTask UndoAsync(CancellationToken cancellationToken);
}

/// <summary>How <see cref="IEffects.DeleteAsync"/> deletes (architecture §3.6).</summary>
public enum DeleteMode
{
    /// <summary>To the Recycle Bin, so it can be undone. A target that can't be recycled isn't deleted, unless the
    /// user confirmed the block as Destructive.</summary>
    RecycleBin,

    /// <summary>For good. Only after the user confirmed the block as Destructive.</summary>
    Permanent,
}

/// <summary>What <see cref="IEffects.DeleteAsync"/> did (architecture §3.6, D-083 item 11).</summary>
public enum DeleteOutcome
{
    /// <summary>Moved to the Recycle Bin; the block's undo restores it.</summary>
    Recycled,

    /// <summary>Gone for good: it can't be undone. Also reported when the Recycle Bin didn't keep it.</summary>
    DeletedPermanently,
}

/// <summary>Where every side effect goes (architecture §3.5), so preview and undo stay honest. In Run mode each method
/// does the change and journals its inverse. In Preview mode it changes nothing, writes a <see cref="PlannedChange"/>
/// to the block and returns what would exist. Paths are absolute Windows paths: commands hold resolved values
/// (D-089 item 2). A failure throws a <see cref="CommandException"/> with a code and a hint, so a command can write an
/// <see cref="ErrorItem"/> per item and go on (§3.9). Preview API (D-032, AQ-34).</summary>
public interface IEffects
{
    /// <summary>Run or Preview.</summary>
    RunMode Mode { get; }

    /// <summary>Creates one folder. Its parent must exist.</summary>
    /// <param name="folder">The new folder.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The folder that exists now, or would in Preview mode.</returns>
    ValueTask<FileEntry> CreateFolderAsync(string folder, CancellationToken cancellationToken);

    /// <summary>Copies one file.</summary>
    /// <param name="source">The file to copy.</param>
    /// <param name="destination">The new file's path.</param>
    /// <param name="overwrite">True to replace a file that is already there; its old content is saved for undo.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The copy, or what it would be in Preview mode.</returns>
    ValueTask<FileEntry> CopyFileAsync(string source, string destination, bool overwrite, CancellationToken cancellationToken);

    /// <summary>Moves a file or a folder, as one item. A rename is a move within the same folder.</summary>
    /// <param name="source">The file or folder.</param>
    /// <param name="destination">Its new path.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The moved item, or what it would be in Preview mode.</returns>
    ValueTask<FileEntry> MoveAsync(string source, string destination, CancellationToken cancellationToken);

    /// <summary>Deletes a file or a folder, as one item.</summary>
    /// <param name="target">The file or folder.</param>
    /// <param name="mode">To the Recycle Bin, or for good.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>What happened, or would happen in Preview mode.</returns>
    ValueTask<DeleteOutcome> DeleteAsync(string target, DeleteMode mode, CancellationToken cancellationToken);

    /// <summary>Records a custom reversible step in the block's undo journal entry. Ignored in Preview mode. Such
    /// steps are kept in memory only: after a restart they can't be undone.</summary>
    /// <param name="action">The step.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    ValueTask RecordUndoAsync(IUndoAction action, CancellationToken cancellationToken);

    /// <summary>Runs a program that may change things (§3.5, §7.2). Run mode: starts it captured, attaches it to the
    /// block (its live text, input line and Stop) and waits until it has exited and its output is drained. Preview mode:
    /// resolves it, writes a <see cref="PlannedChange"/> of kind <see cref="PlannedChangeKind.Run"/> (the Invocation
    /// preview) and returns <see cref="ProcessOutcome.Previewed"/>.</summary>
    /// <param name="spec">What to run.</param>
    /// <param name="observer">A tap on the output, or null.</param>
    /// <param name="cancellationToken">Cancelling it is one press of Stop, never an immediate kill.</param>
    /// <returns>How the run ended.</returns>
    /// <exception cref="CommandException">The program can't be found or started.</exception>
    ValueTask<ProcessExit> RunChangingAsync(ProcessSpec spec, IProcessObserver? observer, CancellationToken cancellationToken);
}
