using XTerminal.Core.Language;
using XTerminal.Extensibility;

namespace XTerminal.Core.Engine;

/// <summary>The undo journal for one block of the core module (architecture §5.4, §2.3 rule 1).</summary>
/// <param name="journal">The app-wide journal.</param>
/// <param name="sessionName">The calling block's Console.</param>
/// <param name="blockNumber">The calling block's number.</param>
/// <param name="mode">The calling block's mode: Preview never changes anything.</param>
/// <param name="render">Renders an id form in the user's words, or null when no text parses back.</param>
internal sealed class UndoService(UndoJournal journal, string sessionName, int blockNumber, RunMode mode, Func<CommandForm, string?> render)
    : IUndoService
{
    private readonly Dictionary<UndoStepCheck, IUndoAction> _actions = new(ReferenceEqualityComparer.Instance);

    public async ValueTask<IReadOnlyList<UndoEntryInfo>> ListAsync(CancellationToken cancellationToken)
    {
        await journal.Ready.WaitAsync(cancellationToken).ConfigureAwait(false);
        return [.. journal.Snapshot().Select(Info)];
    }

    public async ValueTask<UndoEntryInfo?> LatestAsync(CancellationToken cancellationToken)
    {
        await journal.Ready.WaitAsync(cancellationToken).ConfigureAwait(false);
        return journal.Read(j => j.LatestEntry(sessionName)) is { } entry ? Info(entry) : null;
    }

    public async ValueTask<UndoEntryInfo?> ForBlockAsync(int blockNumber, CancellationToken cancellationToken)
    {
        await journal.Ready.WaitAsync(cancellationToken).ConfigureAwait(false);
        return journal.Read(j => j.FindEntry(sessionName, blockNumber)) is { } entry ? Info(entry) : null;
    }

    public async ValueTask<UndoEntryInfo?> CheckpointAsync(string? name, CancellationToken cancellationToken)
    {
        await journal.Ready.WaitAsync(cancellationToken).ConfigureAwait(false);
        return journal.Snapshot().LastOrDefault(e => e.Kind == UndoEntryKind.Checkpoint
            && (name is null || string.Equals(e.Name, name, StringComparison.OrdinalIgnoreCase))) is { } entry ? Info(entry) : null;
    }

    public async ValueTask<IReadOnlyList<UndoEntryInfo>> SinceAsync(UndoEntryInfo checkpoint, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(checkpoint);
        await journal.Ready.WaitAsync(cancellationToken).ConfigureAwait(false);
        return [.. journal.Snapshot()
            .Where(e => e.Id > checkpoint.Id && e.Kind == UndoEntryKind.Command && e.State != UndoEntryState.Undone
                && journal.Read(_ => e.Steps.Count) > 0)
            .OrderByDescending(e => e.Id)
            .Select(Info)];
    }

    public async ValueTask<UndoPlan> PlanAsync(IReadOnlyList<UndoEntryInfo> entries, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(entries);
        await journal.Ready.WaitAsync(cancellationToken).ConfigureAwait(false);
        Dictionary<long, UndoJournal.Entry> byId = journal.Snapshot().ToDictionary(e => e.Id);
        var checks = new List<UndoStepCheck>();
        var planned = new List<UndoEntryInfo>();

        // Paths that steps before this one in the plan change: a step that fails its check only because of them (a folder
        // whose new files are removed first, the second half of a rename through a temporary name) runs once they have.
        var touched = new List<string>();
        foreach (UndoEntryInfo info in entries.OrderByDescending(e => e.Id))
        {
            if (!byId.TryGetValue(info.Id, out UndoJournal.Entry? entry) || entry.Kind != UndoEntryKind.Command)
            {
                continue;
            }

            planned.Add(Info(entry));
            // Copied under the journal's lock: a running block in another Console may still record steps.
            UndoStep[] steps = journal.Read(_ => entry.Steps.ToArray());
            for (int i = steps.Length - 1; i >= 0; i--)
            {
                UndoStep step = steps[i];
                PlannedChange change = Describe(step);
                UndoCheck check = entry.State switch
                {
                    UndoEntryState.Running => new(false, "still running"),
                    UndoEntryState.Undone => new(false, "already undone"),
                    _ => await CheckAsync(step.Action, cancellationToken).ConfigureAwait(false),
                };
                if (!check.CanUndo && entry.State == UndoEntryState.Open && DependsOnEarlierSteps(step.Action, touched))
                {
                    check = new(true);
                }

                touched.Add(change.Target);
                if (change.Kind == PlannedChangeKind.Move && change.Detail is { } from)
                {
                    touched.Add(from);
                }

                var stepCheck = new UndoStepCheck(entry.Id, step.Description, check.CanUndo, check.Reason, change);
                lock (_actions)
                {
                    _actions[stepCheck] = step.Action;
                }

                checks.Add(stepCheck);
            }
        }

        return new UndoPlan(planned, checks);
    }

    public async ValueTask<IReadOnlyList<UndoStepResult>> UndoAsync(UndoPlan plan, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(plan);
        RequireRun();
        await journal.Ready.WaitAsync(cancellationToken).ConfigureAwait(false);
        Dictionary<long, UndoJournal.Entry> byId = journal.Snapshot().ToDictionary(e => e.Id);
        var results = new List<UndoStepResult>();
        string by = $"{journal.RunId:D}:{blockNumber}";
        foreach (UndoEntryInfo info in plan.Entries)
        {
            if (!byId.TryGetValue(info.Id, out UndoJournal.Entry? entry))
            {
                continue;
            }

            int skipped = 0;
            bool failed = false;
            foreach (UndoStepCheck step in plan.Steps.Where(s => s.EntryId == info.Id))
            {
                (UndoStepResult result, bool threw) = await RunAsync(entry, step, cancellationToken).ConfigureAwait(false);
                skipped += result.Done ? 0 : 1;
                failed |= threw;
                results.Add(result);
            }

            // An entry counts as undone even when steps were skipped: they are listed in the Undo block (§5.4). One
            // whose step failed part-way (a write that hit a full disk or a lock) stays Open, so it can be tried again.
            if (entry.State == UndoEntryState.Open && !failed)
            {
                journal.MarkUndone(entry, by, skipped);
            }
        }

        return results;
    }

    public async ValueTask<UndoEntryInfo> CreateCheckpointAsync(string name, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        RequireRun();
        await journal.Ready.WaitAsync(cancellationToken).ConfigureAwait(false);
        return Info(journal.AddCheckpoint(sessionName, blockNumber, name));
    }

    /// <summary>True when a step's paths are among, or contain, paths that steps planned before it change.</summary>
    private static bool DependsOnEarlierSteps(IUndoAction action, List<string> touched) =>
        action is IPersistentStep persistent && persistent.Data
            .Where(pair => pair.Key is "path" or "from" or "to" or "originalPath")
            .Any(pair => touched.Any(path => IsUnder(path, pair.Value)));

    private static bool IsUnder(string path, string folder) =>
        string.Equals(path, folder, StringComparison.OrdinalIgnoreCase)
        || path.StartsWith(folder.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase);

    private static PlannedChange Describe(UndoStep step) => step.Action switch
    {
        IDescribedStep described => described.Change,
        _ => new PlannedChange(PlannedChangeKind.Modify, step.Description),
    };

    private static async Task<UndoCheck> CheckAsync(IUndoAction action, CancellationToken cancellationToken)
    {
        try
        {
            return await action.CanUndoAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            return new UndoCheck(false, e.Message);
        }
    }

    /// <summary>Runs one step. <c>Threw</c> is true when the step failed while it ran with an error other than a
    /// <see cref="CommandException"/>, which a step throws for an outcome that trying again can't change.</summary>
    private async Task<(UndoStepResult Result, bool Threw)> RunAsync(UndoJournal.Entry entry, UndoStepCheck step, CancellationToken cancellationToken)
    {
        if (entry.State != UndoEntryState.Open)
        {
            return (new(step, false, entry.State == UndoEntryState.Running ? "still running" : "already undone"), false);
        }

        IUndoAction? action;
        lock (_actions)
        {
            action = _actions.GetValueOrDefault(step);
        }

        action ??= journal.Read(_ => entry.Steps.LastOrDefault(s => s.Description == step.Description)?.Action);
        if (action is null)
        {
            return (new(step, false, "the step isn't in the journal"), false);
        }

        // Checked again just before it runs: something may have changed since the plan.
        UndoCheck check = await CheckAsync(action, cancellationToken).ConfigureAwait(false);
        if (!check.CanUndo)
        {
            return (new(step, false, check.Reason), false);
        }

        try
        {
            await action.UndoAsync(cancellationToken).ConfigureAwait(false);
            return (new(step, true, null), false);
        }
        catch (CommandException e)
        {
            return (new(step, false, e.Message), false);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            return (new(step, false, journal.Files.Explainer.Explain(e, step.Change.Target, FileVerb.Move).Message), true);
        }
    }

    private void RequireRun()
    {
        if (mode == RunMode.Preview)
        {
            throw new InvalidOperationException("A preview changes nothing.");
        }
    }

    private UndoEntryInfo Info(UndoJournal.Entry entry) => new(entry.Id, entry.Kind, entry.SessionName, entry.BlockNumber,
        entry.RunId == journal.RunId, Text(entry), entry.Time, journal.Read(_ => entry.Steps.Select(s => s.Description).ToArray()), entry.State,
        entry.Interrupted);

    private string Text(UndoJournal.Entry entry)
    {
        if (entry.Kind == UndoEntryKind.Checkpoint)
        {
            return entry.Name ?? string.Empty;
        }

        if (entry.Text is { } text)
        {
            return text;
        }

        CommandForm? form = entry.Unbound ?? entry.Bound;
        string? rendered = form is null ? null : render(form);
        if (rendered is null && form is not null)
        {
            // The id and the first argument, when no text parses back (§4.10).
            object? first = form.Args.Count > 0 ? form.Args[0].Value : null;
            rendered = first switch
            {
                string value => $"{form.Id} {value}",
                IReadOnlyList<string> list when list.Count > 0 => $"{form.Id} {list[0]}",
                _ => form.Id,
            };
        }

        entry.Text = rendered;
        return rendered ?? string.Empty;
    }
}
