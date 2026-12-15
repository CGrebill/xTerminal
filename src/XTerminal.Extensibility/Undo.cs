using System.Globalization;

namespace XTerminal.Extensibility;

/// <summary>What an undo journal entry is (architecture §5.4, OP-07).</summary>
public enum UndoEntryKind
{
    /// <summary>The reversible steps of one block.</summary>
    Command,

    /// <summary>A named marker: <c>Undo checkpoint</c> reverses everything after it.</summary>
    Checkpoint,
}

/// <summary>Where an undo journal entry stands (architecture §5.4).</summary>
public enum UndoEntryState
{
    /// <summary>Its block hasn't finished, so the entry isn't sealed and can't be undone yet.</summary>
    Running,

    /// <summary>Sealed and not undone.</summary>
    Open,

    /// <summary>Undone. There is no redo.</summary>
    Undone,
}

/// <summary>An undo journal entry as commands see it (architecture §5.4). Preview API (D-032, AQ-34).</summary>
/// <param name="Id">The entry's id, unique in the journal.</param>
/// <param name="Kind">A command's steps or a checkpoint.</param>
/// <param name="ConsoleName">The Console the block ran in.</param>
/// <param name="BlockNumber">The block's number in its Console and run.</param>
/// <param name="ThisRun">True when the block ran since xTerminal last started.</param>
/// <param name="Text">The command in the user's words, or the checkpoint's name.</param>
/// <param name="Time">When the entry began.</param>
/// <param name="Steps">What undoing each step does, in the order they were recorded.</param>
/// <param name="State">Running, Open or Undone.</param>
/// <param name="Interrupted">True when xTerminal stopped while the block ran (§10.9): undo checks each step.</param>
public sealed record UndoEntryInfo(long Id, UndoEntryKind Kind, string ConsoleName, int BlockNumber, bool ThisRun,
    string Text, DateTimeOffset Time, IReadOnlyList<string> Steps, UndoEntryState State, bool Interrupted) : IResultItem
{
    /// <inheritdoc/>
    public string Key => "undo:" + Id.ToString(CultureInfo.InvariantCulture);

    /// <inheritdoc/>
    public string ToText()
    {
        string time = Time.ToLocalTime().ToString("HH:mm", CultureInfo.InvariantCulture);
        string text = Kind == UndoEntryKind.Checkpoint
            ? $"checkpoint \"{Text}\" · {time}"
            : $"#{BlockNumber.ToString(CultureInfo.InvariantCulture)} {Text} · {Steps.Count.ToString(CultureInfo.InvariantCulture)} {(Steps.Count == 1 ? "step" : "steps")} · {time}";
        return ThisRun ? text : text + " · earlier session";
    }
}

/// <summary>One step of an undo plan, checked (architecture §3.6).</summary>
/// <param name="EntryId">The entry the step belongs to.</param>
/// <param name="Description">What undoing it does.</param>
/// <param name="CanUndo">True when its preconditions hold.</param>
/// <param name="Reason">Why it can't be undone, or null.</param>
/// <param name="Change">What undoing it changes, as a preview row.</param>
public sealed record UndoStepCheck(long EntryId, string Description, bool CanUndo, string? Reason, PlannedChange Change);

/// <summary>What an undo would do (architecture §5.4).</summary>
/// <param name="Entries">The entries, newest first.</param>
/// <param name="Steps">Every step, newest entry first and the last-recorded step first.</param>
public sealed record UndoPlan(IReadOnlyList<UndoEntryInfo> Entries, IReadOnlyList<UndoStepCheck> Steps);

/// <summary>What happened to one step of an undo.</summary>
/// <param name="Step">The step.</param>
/// <param name="Done">True when it was undone.</param>
/// <param name="Problem">Why it was skipped or failed, or null.</param>
public sealed record UndoStepResult(UndoStepCheck Step, bool Done, string? Problem);

/// <summary>The undo journal, for the core module's <c>Undo</c>, <c>Show history Undoable</c> and checkpoint commands
/// (architecture §5.4, §2.3 rule 1). Set on <see cref="CommandContext.Undo"/> only for commands of
/// <see cref="Provenance.Core"/>. Bound to the calling block's Console. Preview API (D-032, AQ-34).</summary>
public interface IUndoService
{
    /// <summary>Every entry of every Console and run, oldest first.</summary>
    /// <param name="cancellationToken">Cancels the call.</param>
    ValueTask<IReadOnlyList<UndoEntryInfo>> ListAsync(CancellationToken cancellationToken);

    /// <summary>This Console's newest Open command entry, from this run or an earlier one, or null.</summary>
    /// <param name="cancellationToken">Cancels the call.</param>
    ValueTask<UndoEntryInfo?> LatestAsync(CancellationToken cancellationToken);

    /// <summary>The entry of block <c>#n</c> of this Console in this run, or null when it recorded nothing.</summary>
    /// <param name="blockNumber">The block number.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    ValueTask<UndoEntryInfo?> ForBlockAsync(int blockNumber, CancellationToken cancellationToken);

    /// <summary>The newest checkpoint with that name, of any Console, or the newest checkpoint; null when there is none.</summary>
    /// <param name="name">The name, or null.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    ValueTask<UndoEntryInfo?> CheckpointAsync(string? name, CancellationToken cancellationToken);

    /// <summary>The command entries after a checkpoint, of every Console, newest first; undone ones are left out.</summary>
    /// <param name="checkpoint">The checkpoint.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    ValueTask<IReadOnlyList<UndoEntryInfo>> SinceAsync(UndoEntryInfo checkpoint, CancellationToken cancellationToken);

    /// <summary>Checks every step of the entries: what undoing them would do and whether it can.</summary>
    /// <param name="entries">The entries.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    ValueTask<UndoPlan> PlanAsync(IReadOnlyList<UndoEntryInfo> entries, CancellationToken cancellationToken);

    /// <summary>Undoes the steps that can be undone and marks the entries Undone. Run mode only.</summary>
    /// <param name="plan">The plan.</param>
    /// <param name="cancellationToken">Cancels the undo; finished steps stay undone.</param>
    /// <exception cref="InvalidOperationException">The block runs in Preview mode.</exception>
    ValueTask<IReadOnlyList<UndoStepResult>> UndoAsync(UndoPlan plan, CancellationToken cancellationToken);

    /// <summary>Adds a named checkpoint. Run mode only.</summary>
    /// <param name="name">The name; names may repeat, and the newest one wins.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <exception cref="InvalidOperationException">The block runs in Preview mode.</exception>
    ValueTask<UndoEntryInfo> CreateCheckpointAsync(string name, CancellationToken cancellationToken);
}
