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

/// <summary>Where every side effect goes (architecture §3.5), so preview and undo stay honest. The effect methods
/// (copy, move, delete, write) arrive with file changes. Preview API (D-032, AQ-34).</summary>
public interface IEffects
{
    /// <summary>Run or Preview.</summary>
    RunMode Mode { get; }

    /// <summary>Records a reversible step in the block's undo journal entry. Ignored in Preview mode.</summary>
    /// <param name="action">The step.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    ValueTask RecordUndoAsync(IUndoAction action, CancellationToken cancellationToken);
}
