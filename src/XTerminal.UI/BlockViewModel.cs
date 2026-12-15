using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using Avalonia.Threading;
using XTerminal.Core.Engine;
using XTerminal.Core.Language;
using XTerminal.Core.Results;
using XTerminal.Extensibility;
using XTerminal.UI.Views;

namespace XTerminal.UI;

/// <summary>A progress lane as the block header shows it (§3.9, §6.2).</summary>
/// <param name="Label">What is going on.</param>
/// <param name="Percent">0 to 100, or 0 when the total isn't known.</param>
/// <param name="IsIndeterminate">True when the total isn't known.</param>
/// <param name="Text">How far it is in words: <c>37% · Program.cs</c>.</param>
public sealed record LaneView(string Label, double Percent, bool IsIndeterminate, string Text);

/// <summary>A session block as the Console shows it (architecture §6.1, §6.3): the header, Here, the state for the
/// rail, the summary, the duration and the first items, plus the plan, the inline prompt and the progress lanes (§6.2).
/// The block's events are raised on the command's threads; they only wake this view model, which catches up on the UI
/// thread in one coalesced job per burst.</summary>
public sealed class BlockViewModel : INotifyPropertyChanged
{
    /// <summary>How many items the block shows before the "Show all N" line (§6.3, bounded first view).</summary>
    public const int FirstView = 200;

    /// <summary>How long a prompt ignores its buttons and keys after it appears (§6.1, AQ-82), so a key meant for the
    /// input line can't answer it.</summary>
    public static readonly TimeSpan PromptGuard = TimeSpan.FromMilliseconds(500);

    private readonly TimeProvider _clock;
    private int _drainPosted;
    private int _shown;
    private ResultBuffer? _plan;
    private int _planShown;
    private long _promptShownAt;
    private readonly bool _offersRunIt;
    private int _scanned;
    private Type? _rowType;
    private object? _rowsView;
    private CappedRows? _shownRows;
    private int _rowCount;
    private Action? _cancelApply;
    private readonly TextPump? _pump;
    private int _textScanned;
    private int _runDirty = 1;
    private bool? _maskOverride;

    /// <summary>Wraps a block and starts following it.</summary>
    /// <param name="block">The session block.</param>
    /// <param name="clock">The clock for the prompt's guard time; the system's by default.</param>
    /// <param name="offersRunIt">True when the Console can start a Previewed block's command (<b>Run it</b>).</param>
    /// <param name="itemTypes">The host's item types, for the table's columns; without them every type gets its schema's.</param>
    public BlockViewModel(IBlock block, TimeProvider? clock = null, bool offersRunIt = false, ItemTypeRegistry? itemTypes = null)
        : this(block, clock, offersRunIt, itemTypes, pump: null)
    {
    }

    /// <summary>Wraps a block whose program text drains in the Console's frame-batched drain.</summary>
    internal BlockViewModel(IBlock block, TimeProvider? clock, bool offersRunIt, ItemTypeRegistry? itemTypes, TextPump? pump)
    {
        ArgumentNullException.ThrowIfNull(block);
        Block = block;
        _clock = clock ?? TimeProvider.System;
        _offersRunIt = offersRunIt;
        _pump = pump;
        Rows = new ItemQueryView(block.Items, itemTypes ?? new ItemTypeRegistry());
        Header = $"#{block.Number}  {block.Arrow ?? block.Input}";
        InputAutomationName = $"Input for #{block.Number} {block.Input}";
        CloseInputAutomationName = $"Close input for #{block.Number}";
        MaskAutomationName = $"Hide what I type for #{block.Number}";
        block.Items.ItemsAppended += (_, _) => Wake();
        block.StateChanged += (_, _) => WakeRun();
        block.PromptChanged += (_, _) => Wake();
        block.ProgressChanged += (_, _) => Wake();
        block.RunChanged += (_, _) => WakeRun();
        block.HintChanged += (_, _) => WakeRun();
        block.InputLine.Changed += (_, _) => WakeRun();

        // Program text: the frame-batched drain when the Console has one, else the coalesced catch-up job.
        block.Text.Changed += (_, _) =>
        {
            if (_pump is { } frames)
            {
                frames.Mark(this);
            }
            else
            {
                Wake();
            }
        };

        // The runner may have written items or changed the state before these handlers were added: catch up now.
        Drain();
        DrainText();
    }

    /// <inheritdoc/>
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Raised on the UI thread when a prompt opens, or closes (<see cref="Prompt"/> is then null).</summary>
    public event EventHandler? PromptToggled;

    /// <summary>Raised on the UI thread when the block enters NeedsInput: its program seems to wait for an answer.</summary>
    public event EventHandler? NeedsInputEntered;

    /// <summary>Raised on the UI thread when what Stop would do, the state or the input line changed.</summary>
    public event EventHandler? RunStateChanged;

    /// <summary>The program's text, once it has some; null for a block without a program.</summary>
    public TextRows? TextRows { get; private set; }

    /// <summary>True when the block shows program text.</summary>
    public bool HasText => TextRows is not null;

    /// <summary>What one press of Stop does now (build plan 7.6), as last seen.</summary>
    public StopAction NextStopAction { get; private set; } = StopAction.None;

    /// <summary>True while the block has a Stop button.</summary>
    public bool CanStop => NextStopAction != StopAction.None && !IsPreviewOnly;

    /// <summary>The Stop button's label: "Stop", "Force stop" or "End background processes".</summary>
    public string StopLabel => NextStopAction switch
    {
        StopAction.ForceStop => "Force stop",
        StopAction.EndLingering => "End background processes",
        _ => "Stop",
    };

    /// <summary>The Stop button's automation name: <c>Stop #14</c>.</summary>
    public string StopAutomationName => $"{StopLabel} #{Number}";

    /// <summary>True while the program seems to wait for input: "Waiting for input?" shows above the input line.</summary>
    public bool IsWaitingForInput { get; private set; }

    /// <summary>True while the program has been quiet for a while: "No output for a while" shows under the text.</summary>
    public bool IsQuiet { get; private set; }

    /// <summary>True while the program can be sent a line: the input line shows.</summary>
    public bool HasInput { get; private set; }

    /// <summary>True while the program's open line asks for a secret (build plan 7.3 Masking).</summary>
    public bool SuggestMask { get; private set; }

    /// <summary>True while what is typed into the input line is hidden: the suggestion, unless the user turned it on or
    /// off for this block.</summary>
    public bool MaskInput
    {
        get => _maskOverride ?? SuggestMask;
        set
        {
            if (value == MaskInput)
            {
                return;
            }

            _maskOverride = value;
            Changed(nameof(MaskInput));
        }
    }

    /// <summary>The input line's automation name: <c>Input for #14 npm init</c>.</summary>
    public string InputAutomationName { get; }

    /// <summary>The "Close input" button's automation name, with its block: <c>Close input for #14</c>.</summary>
    public string CloseInputAutomationName { get; }

    /// <summary>The "Hide what I type" toggle's automation name, with its block: <c>Hide what I type for #14</c>.</summary>
    public string MaskAutomationName { get; }

    /// <summary>The block as Ctrl+C's strip names it: <c>#14 npm run dev</c>.</summary>
    public string StopTargetText => $"#{Number} {Block.Input}";

    private bool IsPreviewOnly => Block.Mode == RunMode.Preview;

    /// <summary>One press of Stop (build plan 7.3 ladder): the Stop button, and Ctrl+C on the block.</summary>
    public void Stop() => Block.Stop();

    /// <summary>Sends a line typed into the input line; nothing typed is kept (§10.4).</summary>
    /// <param name="text">The line.</param>
    /// <returns>A task that completes when the line was written, or failed because the input closed.</returns>
    public async Task SendInputAsync(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        try
        {
            await Block.InputLine.WriteLineAsync(text, MaskInput).ConfigureAwait(false);
        }
        catch (InvalidOperationException)
        {
            // The program's input closed meanwhile: there is nobody to send it to.
        }
    }

    /// <summary>Closes the program's input (end of input).</summary>
    public Task CloseInputAsync() => Block.InputLine.CloseAsync().AsTask();

    /// <summary>The session block.</summary>
    public IBlock Block { get; }

    /// <summary>The block's number.</summary>
    public int Number => Block.Number;

    /// <summary>The header: <c>#n</c> and the arrow or the line as typed.</summary>
    public string Header { get; }

    /// <summary>Here when the line was bound.</summary>
    public string Here => Block.Here;

    /// <summary>The state as last seen on the UI thread.</summary>
    public BlockState State { get; private set; } = BlockState.Pending;

    /// <summary>The summary, or the state in words until the command sets one.</summary>
    public string Summary { get; private set; } = string.Empty;

    /// <summary>How long it ran (<c>12 ms</c>, <c>1.4 s</c>), once it is final; otherwise empty.</summary>
    public string DurationText { get; private set; } = string.Empty;

    /// <summary>The first <see cref="FirstView"/> items, in the order they were written, rows or not.</summary>
    public ObservableCollection<object> Items { get; } = [];

    /// <summary>The block's rows as the table's query shows them (OP-01): the items of the first type other than messages
    /// and errors.</summary>
    public ItemQueryView Rows { get; }

    /// <summary>How the rows show, once their type is known (§6.2): a <see cref="TableRows"/>, a <see cref="TreeIndex"/> or
    /// an <see cref="ItemRows"/>; null before.</summary>
    public object? RowsView => _rowsView;

    /// <summary>The first <see cref="FirstView"/> items that aren't rows (messages, errors, items of another type), in
    /// arrival order. They show after the rows.</summary>
    public ObservableCollection<object> Others { get; } = [];

    /// <summary>How many items the block has in all.</summary>
    public int TotalCount { get; private set; }

    /// <summary>"Show all N" when there are more rows than the first view shows; otherwise empty. It does nothing yet.</summary>
    public string ShowAllText => HasMore ? $"Show all {_rowCount}" : string.Empty;

    /// <summary>True when the "Show all N" line shows: more rows pass the query than the first view shows. A tree shows
    /// every node.</summary>
    public bool HasMore => _rowCount > FirstView && _rowsView is not (null or TreeIndex);

    /// <summary>What the Preview pass planned (§6.2): <see cref="PlannedChange"/> rows and their messages, as last seen.</summary>
    public ObservableCollection<object> PlanItems { get; } = [];

    /// <summary>True when the plan shows: a block waiting for approval or only previewed, with a plan.</summary>
    public bool ShowsPlan => PlanItems.Count > 0 && State is BlockState.AwaitingApproval or BlockState.Previewed;

    /// <summary>The open prompt as last seen, or null.</summary>
    public BlockPrompt? Prompt { get; private set; }

    /// <summary>True while a prompt is open.</summary>
    public bool HasPrompt => Prompt is not null;

    /// <summary>The prompt's question.</summary>
    public string PromptQuestion => Prompt?.Question ?? string.Empty;

    /// <summary>The Confirm button's text with its access key marked (<c>_Delete permanently</c>).</summary>
    public string ConfirmAccessText => Prompt is { } prompt ? "_" + prompt.ConfirmLabel.Replace("_", "__", StringComparison.Ordinal) : string.Empty;

    /// <summary>The Confirm button's access key in words (<c>Alt+D</c>).</summary>
    public string ConfirmKeyText => Prompt is { ConfirmLabel: [char first, ..] } ? "Alt+" + char.ToUpperInvariant(first) : string.Empty;

    /// <summary>The Cancel button's text.</summary>
    public string CancelLabel => Prompt?.CancelLabel ?? string.Empty;

    /// <summary>True when the prompt confirms a Destructive change: a bare Enter never says yes (§6.1).</summary>
    public bool IsDestructivePrompt => Prompt?.Safety == Safety.Destructive;

    /// <summary>The progress lanes still running (§3.9).</summary>
    public IReadOnlyList<LaneView> Lanes { get; private set; } = [];

    /// <summary>True while a lane runs: the header shows its bar.</summary>
    public bool HasLanes => Lanes.Count > 0;

    /// <summary>True for a Previewed block: it offers <b>Run it</b> (§6.2).</summary>
    public bool CanRunIt => _offersRunIt && State == BlockState.Previewed;

    /// <summary>True while the block waits or runs: the rail shows the accent.</summary>
    public bool IsActive => !State.IsFinal();

    /// <summary>True while the block waits for the user's approval (§5.2): the rail shows the approval colour.</summary>
    public bool IsAwaitingApproval => State == BlockState.AwaitingApproval;

    /// <summary>True while the command waits for the user's answer (§5.2).</summary>
    public bool IsNeedsInput => State == BlockState.NeedsInput;

    /// <summary>True when it succeeded.</summary>
    public bool IsSucceeded => State == BlockState.Succeeded;

    /// <summary>True when it finished with per-item errors.</summary>
    public bool IsWarning => State == BlockState.Warnings;

    /// <summary>True when it failed or was abandoned.</summary>
    public bool IsFailed => State is BlockState.Failed or BlockState.Abandoned;

    /// <summary>True when it was stopped, denied or only previewed: the rail stays muted.</summary>
    public bool IsStopped => State is BlockState.Cancelled or BlockState.Denied or BlockState.Previewed;

    /// <summary>True while the prompt still ignores its buttons and keys (<see cref="PromptGuard"/>).</summary>
    public bool PromptGuarded => Prompt is not null && _clock.GetElapsedTime(_promptShownAt) < PromptGuard;

    /// <summary>A duration in words.</summary>
    /// <param name="duration">The duration.</param>
    public static string FormatDuration(TimeSpan duration) => duration.TotalSeconds < 1
        ? string.Create(CultureInfo.InvariantCulture, $"{duration.TotalMilliseconds:F0} ms")
        : string.Create(CultureInfo.InvariantCulture, $"{duration.TotalSeconds:F1} s");

    /// <summary>Says yes to the open prompt, unless it only just appeared.</summary>
    /// <returns>True when the answer was taken.</returns>
    public bool Confirm() => Answer(true);

    /// <summary>Says no to the open prompt, unless it only just appeared.</summary>
    /// <returns>True when the answer was taken.</returns>
    public bool Cancel() => Answer(false);

    private bool Answer(bool yes) => Prompt is { } prompt && !PromptGuarded && prompt.Answer(yes);

    /// <summary>The run changed (state, Stop, hint or input line): the next catch-up job reads them again.</summary>
    private void WakeRun()
    {
        Volatile.Write(ref _runDirty, 1);
        Wake();
    }

    /// <summary>On the UI thread, from the frame-batched drain: shows the program text as it is now. The closed segments
    /// are taken from the block's items only up to where the open part starts, so the two always meet at the same line:
    /// nothing shows twice and nothing is missing.</summary>
    /// <returns>True when a segment has closed but isn't in the block's items yet: drain again on the next frame.</returns>
    internal bool DrainText()
    {
        BlockTextSnapshot open = Block.Text.Snapshot();
        int total = Block.Items.Count;
        List<TextOutput>? closed = null;
        while (_textScanned < total)
        {
            object item = Block.Items[_textScanned];
            if (item is TextOutput segment)
            {
                if (segment.FirstLine >= open.FirstLine)
                {
                    // Closed after the snapshot was taken: its lines are still in the open part shown now.
                    break;
                }

                (closed ??= []).Add(segment);
            }

            _textScanned++;
        }

        bool hasText = closed is not null || open.Lines.Count > 0 || open.StdoutPartial.Length > 0 || open.StderrPartial.Length > 0;
        if (TextRows is null && !hasText)
        {
            return false;
        }

        bool created = false;
        if (TextRows is null)
        {
            TextRows = new TextRows(Number);
            created = true;
        }

        foreach (TextOutput segment in closed ?? [])
        {
            TextRows.AddSegment(segment);
        }

        if (created)
        {
            Changed(nameof(TextRows));
            Changed(nameof(HasText));
        }

        if (TextRows.ClosedLines < open.FirstLine && !Block.State.IsFinal())
        {
            // The segment before the open part is on its way into the items: keep showing what is shown.
            return true;
        }

        TextRows.SetOpen(open);
        return false;
    }

    /// <summary>Called on the block's threads: posts one catch-up job unless one is already waiting.</summary>
    private void Wake()
    {
        if (Interlocked.Exchange(ref _drainPosted, 1) == 0)
        {
            Dispatcher.UIThread.Post(Drain, DispatcherPriority.Background);
        }
    }

    /// <summary>On the UI thread: reads the block as it is now and shows what is new.</summary>
    private void Drain()
    {
        // Cleared first, so a wake-up that arrives while this runs posts another job and nothing is missed.
        Volatile.Write(ref _drainPosted, 0);

        BlockState state = Block.State;
        string summary = Block.Summary ?? StateText(state);
        string duration = Block.Duration is { } d ? FormatDuration(d) : string.Empty;
        int total = Block.Items.Count;
        bool showedPlan = ShowsPlan;

        if (_shown < Math.Min(total, FirstView))
        {
            foreach (object item in Block.Items.Slice(_shown, Math.Min(total, FirstView) - _shown))
            {
                Items.Add(item);
            }

            _shown = Items.Count;
        }

        bool hadMore = HasMore;
        string showAll = ShowAllText;
        DrainRows(total);
        if (total != TotalCount)
        {
            TotalCount = total;
            Changed(nameof(TotalCount));
        }

        if (showAll != ShowAllText)
        {
            Changed(nameof(ShowAllText));
        }

        if (hadMore != HasMore)
        {
            Changed(nameof(HasMore));
        }

        DrainPlan();

        bool enteredNeedsInput = false;
        if (state != State)
        {
            enteredNeedsInput = state == BlockState.NeedsInput;
            Volatile.Write(ref _runDirty, 1);
            State = state;
            Changed(nameof(State));
            Changed(nameof(IsActive));
            Changed(nameof(IsAwaitingApproval));
            Changed(nameof(IsNeedsInput));
            Changed(nameof(IsSucceeded));
            Changed(nameof(IsWarning));
            Changed(nameof(IsFailed));
            Changed(nameof(IsStopped));
            Changed(nameof(CanRunIt));
        }

        if (showedPlan != ShowsPlan)
        {
            Changed(nameof(ShowsPlan));
        }

        DrainPrompt();
        DrainLanes();

        if (summary != Summary)
        {
            Summary = summary;
            Changed(nameof(Summary));
        }

        if (duration != DurationText)
        {
            DurationText = duration;
            Changed(nameof(DurationText));
        }

        if (Interlocked.Exchange(ref _runDirty, 0) == 1)
        {
            DrainRun(enteredNeedsInput);
        }

        // Without the Console's frame-batched drain (a view model on its own), the text drains here.
        if (_pump is null && DrainText() && !state.IsFinal())
        {
            Wake();
        }
    }

    /// <summary>What Stop would do, the hints and the input line, read only when the block said they changed.</summary>
    private void DrainRun(bool enteredNeedsInput)
    {
        StopAction next = Block.NextStopAction;
        BlockHint hint = Block.Hint;
        bool hasInput = Block.InputLine.IsOpen;
        bool suggestMask = Block.InputLine.SuggestMask;
        bool maskBefore = MaskInput;
        if (next != NextStopAction)
        {
            NextStopAction = next;
            Changed(nameof(NextStopAction));
            Changed(nameof(CanStop));
            Changed(nameof(StopLabel));
            Changed(nameof(StopAutomationName));
        }

        Set(hint == BlockHint.WaitingForInput, IsWaitingForInput, v => IsWaitingForInput = v, nameof(IsWaitingForInput));
        Set(hint == BlockHint.Quiet, IsQuiet, v => IsQuiet = v, nameof(IsQuiet));
        Set(hasInput, HasInput, v => HasInput = v, nameof(HasInput));
        Set(suggestMask, SuggestMask, v => SuggestMask = v, nameof(SuggestMask));
        if (maskBefore != MaskInput)
        {
            Changed(nameof(MaskInput));
        }

        if (enteredNeedsInput)
        {
            NeedsInputEntered?.Invoke(this, EventArgs.Empty);
        }

        RunStateChanged?.Invoke(this, EventArgs.Empty);
    }

    private void Set(bool value, bool current, Action<bool> set, string property)
    {
        if (value != current)
        {
            set(value);
            Changed(property);
        }
    }

    /// <summary>Writes a query to the block and applies it to <see cref="Rows"/> on a worker; the next drain shows the
    /// result. A later query replaces one still running.</summary>
    /// <param name="query">The table's filters and sort, without a count: the first view is the view's.</param>
    public void ApplyQuery(ItemQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);
        Block.SetQuery(query);
        _cancelApply?.Invoke();
        var cancel = new CancellationTokenSource();
        _cancelApply = () =>
        {
            try
            {
                cancel.Cancel();
            }
            catch (ObjectDisposedException)
            {
                // It already finished.
            }
        };
        Task applying = Rows.ApplyAsync(query, cancel.Token);
        _ = applying.ContinueWith(
            done =>
            {
                _ = done.Exception;
                cancel.Dispose();
                Wake();
            },
            CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
    }

    /// <summary>The rows and the items that aren't rows: the first item other than a message or an error decides the row
    /// type and the view (§6.2), the rows' view takes what is new, and the rest follows in arrival order.</summary>
    private void DrainRows(int total)
    {
        bool viewChosen = false;
        if (_scanned < total)
        {
            TreeIndex? tree = _rowsView as TreeIndex;
            foreach (object item in Block.Items.Slice(_scanned, total - _scanned))
            {
                // Program text shows in the text view (DrainText), never as rows.
                if (item is TextOutput)
                {
                    continue;
                }

                if (_rowType is null && item is not (MessageItem or ErrorItem))
                {
                    _rowType = item.GetType();
                    _rowsView = CreateRowsView(ViewSelector.Choose(_rowType));
                    tree = _rowsView as TreeIndex;
                    viewChosen = true;
                }

                if (item.GetType() != _rowType)
                {
                    if (Others.Count < FirstView)
                    {
                        Others.Add(item);
                    }
                }
                else if (tree is not null)
                {
                    tree.Add((TreeNode)item);
                }
            }

            _scanned = total;
        }

        if (_shownRows is null)
        {
            Rows.Refresh();
        }
        else
        {
            _shownRows.Batch(Rows.Refresh);
        }

        _rowCount = _rowsView is TreeIndex index ? index.Count : Rows.MatchCount;
        (_rowsView as TableRows)?.Refreshed();
        if (viewChosen)
        {
            Changed(nameof(RowsView));
        }
    }

    private object CreateRowsView(RowViewKind kind)
    {
        if (kind == RowViewKind.Tree)
        {
            return new TreeIndex();
        }

        _shownRows = new CappedRows(Rows, FirstView);
        return kind == RowViewKind.Items ? new ItemRows(_shownRows) : new TableRows(kind, Rows, Block.Here, ApplyQuery, _shownRows);
    }

    /// <summary>The plan: replaced when a recheck found a different one, otherwise extended.</summary>
    private void DrainPlan()
    {
        ResultBuffer plan = Block.Plan;
        if (!ReferenceEquals(plan, _plan))
        {
            if (_plan is not null)
            {
                _plan.ItemsAppended -= OnPlanAppended;
            }

            _plan = plan;
            _planShown = 0;
            PlanItems.Clear();
            plan.ItemsAppended += OnPlanAppended;
        }

        int count = Math.Min(plan.Count, FirstView);
        if (_planShown < count)
        {
            foreach (object item in plan.Slice(_planShown, count - _planShown))
            {
                PlanItems.Add(item);
            }

            _planShown = PlanItems.Count;
        }
    }

    private void OnPlanAppended(object? sender, ItemsAppendedEventArgs e) => Wake();

    private void DrainPrompt()
    {
        BlockPrompt? prompt = Block.Prompt;
        if (ReferenceEquals(prompt, Prompt))
        {
            return;
        }

        Prompt = prompt;
        _promptShownAt = _clock.GetTimestamp();

        // Before the bindings hide a closed prompt's panel, so the Console can still see whether it had the focus.
        PromptToggled?.Invoke(this, EventArgs.Empty);
        Changed(nameof(Prompt));
        Changed(nameof(HasPrompt));
        Changed(nameof(PromptQuestion));
        Changed(nameof(ConfirmAccessText));
        Changed(nameof(ConfirmKeyText));
        Changed(nameof(CancelLabel));
        Changed(nameof(IsDestructivePrompt));
    }

    private void DrainLanes()
    {
        LaneView[] lanes = [.. Block.Progress.Where(lane => !lane.Ended).Select(Lane)];
        if (lanes.SequenceEqual(Lanes))
        {
            return;
        }

        bool had = HasLanes;
        Lanes = lanes;
        Changed(nameof(Lanes));
        if (had != HasLanes)
        {
            Changed(nameof(HasLanes));
        }
    }

    /// <summary>A lane in words: the share done when the total is known (the API carries no unit, so a count of bytes
    /// and a count of items read the same), otherwise the count; then what it is working on.</summary>
    private static LaneView Lane(ProgressLaneInfo lane)
    {
        double percent = lane.Total is long total && total > 0 ? Math.Clamp(lane.Done * 100.0 / total, 0, 100) : 0;
        string text = lane.Total is null
            ? lane.Done.ToString(CultureInfo.InvariantCulture)
            : string.Create(CultureInfo.InvariantCulture, $"{percent:F0}%");
        if (lane.Detail is { Length: > 0 } detail)
        {
            text += " · " + detail;
        }

        return new LaneView(lane.Label, percent, lane.Total is null, text);
    }

    private static string StateText(BlockState state) => state switch
    {
        BlockState.Pending or BlockState.Queued => "Waiting…",
        BlockState.Running => "Running…",
        BlockState.Stopping => "Stopping…",
        BlockState.AwaitingApproval => "Waiting for your approval…",
        BlockState.NeedsInput => "Waiting for your answer…",
        BlockState.Succeeded => "Done.",
        BlockState.Warnings => "Done, with errors.",
        BlockState.Failed => "Failed.",
        BlockState.Cancelled => "Stopped.",
        BlockState.Abandoned => "Stopped; the command didn't finish.",
        BlockState.Denied => "Not run.",
        BlockState.Previewed => "Previewed.",
        _ => state.ToString(),
    };

    private void Changed(string property) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(property));
}
