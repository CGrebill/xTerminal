using XTerminal.Core.Language;
using XTerminal.Core.Processes;
using XTerminal.Core.Results;
using XTerminal.Extensibility;

namespace XTerminal.Core.Engine;

/// <summary>One run in a Console (architecture §5.1): UI-free and observable. Events are raised on the thread that
/// causes them; a UI posts them to its own thread.</summary>
public interface IBlock
{
    /// <summary>The block's number in its Console (<c>#n</c>).</summary>
    int Number { get; }

    /// <summary>The line as typed.</summary>
    string Input { get; }

    /// <summary><c>typed → Canonical</c> when a spelling was used, or null.</summary>
    string? Arrow { get; }

    /// <summary>The line in the user's words, as it parses back to the command (§4.10).</summary>
    string CanonicalText { get; }

    /// <summary>The bound command.</summary>
    BoundCommand Command { get; }

    /// <summary>Here at bind time.</summary>
    string Here { get; }

    /// <summary>Who started it.</summary>
    Invoker Invoker { get; }

    /// <summary>The state (§5.2).</summary>
    BlockState State { get; }

    /// <summary>The one-line summary, or null.</summary>
    string? Summary { get; }

    /// <summary>When the block was created.</summary>
    DateTimeOffset Started { get; }

    /// <summary>How long it ran, once it is final.</summary>
    TimeSpan? Duration { get; }

    /// <summary>The items, messages and errors, in the order they were written.</summary>
    ResultBuffer Items { get; }

    /// <summary>How many <see cref="ErrorItem"/>s there are.</summary>
    int ErrorCount { get; }

    /// <summary>The type name of the first result item that isn't a message or an error (<c>FileEntry</c>), or null.</summary>
    string? ItemTypeName { get; }

    /// <summary>Raised on every state change, with the new state.</summary>
    event EventHandler<BlockState>? StateChanged;

    /// <summary>Run or Preview (§3.5).</summary>
    RunMode Mode { get; }

    /// <summary>What a Preview pass planned (§3.5): the content of a Previewed block, and what an AwaitingApproval block
    /// asks about. Empty when no preview ran. It is replaced when a recheck finds a different plan; read it again on
    /// <see cref="PromptChanged"/>.</summary>
    ResultBuffer Plan { get; }

    /// <summary>The safety after the safety classifier (§3.4): the bound command's, or raised to Destructive.</summary>
    Safety EffectiveSafety { get; }

    /// <summary>Why the classifier raised the safety, in plain words; empty when it didn't.</summary>
    IReadOnlyList<string> SafetyReasons { get; }

    /// <summary>The open prompt: the runner's confirmation or the command's question; null when none is open.</summary>
    BlockPrompt? Prompt { get; }

    /// <summary>Raised when a prompt opens or closes, and when the plan is replaced.</summary>
    event EventHandler? PromptChanged;

    /// <summary>The progress lanes, in the order they began (§3.9).</summary>
    IReadOnlyList<ProgressLaneInfo> Progress { get; }

    /// <summary>Raised when a lane begins, reports or ends.</summary>
    event EventHandler? ProgressChanged;

    /// <summary>Completes once the block is final and its follow-up work is done: the undo entry is sealed and Here's
    /// listing is cached again, so a line typed next reads a warm cache (§4.2).</summary>
    Task Completion { get; }

    /// <summary>What the block's table shows (OP-01): its filters, sort and count. The table writes it; later commands
    /// that act on what the user sees read it. Not saved yet (S13).</summary>
    ItemQuery Query { get; }

    /// <summary>Raised when <see cref="Query"/> changes, on the thread that changed it.</summary>
    event EventHandler? QueryChanged;

    /// <summary>Sets <see cref="Query"/>. Thread-safe.</summary>
    /// <param name="query">The query.</param>
    void SetQuery(ItemQuery query);

    /// <summary>A program's live text (build plan 7.3): the open segment and open lines. Closed segments are
    /// <see cref="TextOutput"/> items.</summary>
    IBlockText Text { get; }

    /// <summary>The input line under a program's block (§7.3 Input). <see cref="Input"/> is the line as typed.</summary>
    IBlockInput InputLine { get; }

    /// <summary>The hint it shows: "Waiting for input?" or the quiet hint (D-083 item 4).</summary>
    BlockHint Hint { get; }

    /// <summary>Raised when <see cref="Hint"/> changes.</summary>
    event EventHandler? HintChanged;

    /// <summary>The processes its program left running after it exited (§7.3 Completion); empty otherwise.</summary>
    IReadOnlyList<LingeringProcess> Lingering { get; }

    /// <summary>What one press of Stop does now: the label of the Stop button.</summary>
    StopAction NextStopAction { get; }

    /// <summary>Raised when <see cref="NextStopAction"/>, <see cref="Lingering"/> or the input line changes.</summary>
    event EventHandler? RunChanged;

    /// <summary>One press of Stop: for a program, a step of the ladder (Ctrl+C, then force-stop; or the lingering
    /// processes); for an in-process command, its token is cancelled; a question is answered No; a block that hasn't
    /// started is cancelled.</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1716:Identifiers should not match keywords", Justification = "Stop is the product's word for it (§5.5).")]
    void Stop();
}

/// <summary>What a block shows of the line it came from.</summary>
/// <param name="Input">The line as typed.</param>
/// <param name="Arrow">The spelling arrow, or null.</param>
/// <param name="CanonicalText">The line in the user's words.</param>
internal sealed record BlockLine(string Input, string? Arrow, string CanonicalText);

internal sealed class Block : IBlock, IDisposable
{
    private readonly object _gate = new();

    // Held across an append and by the final state change, so no item lands once the block is final. Readers take
    // only _gate, so they never wait for an append's events.
    private readonly object _write = new();
    private readonly CancellationTokenSource _stop = new();
    private readonly TaskCompletionSource _completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private BlockState _state = BlockState.Pending;
    private string? _summary;
    private TimeSpan? _duration;
    private string? _itemTypeName;
    private int _errorCount;
    private int _resultCount;
    private readonly List<ProgressLaneInfo> _lanes = [];
    private bool _disposed;
    private ResultBuffer _plan = new();
    private BlockPrompt? _prompt;
    private Safety _effectiveSafety;
    private IReadOnlyList<string> _safetyReasons = [];
    private ItemQuery _query = ItemQuery.None;
    private readonly LiveText _text;
    private CapturedRun? _run;
    private BlockHint _hint;
    private int _progressLane = -1;

    public Block(int number, BlockLine text, BoundCommand command, Invoker invoker, RunMode mode = RunMode.Run, LiveText? liveText = null)
    {
        _text = liveText ?? new LiveText(ProcessSettings.Default, () => null);
        InputLine = new BlockInput(this);
        Number = number;
        Input = text.Input;
        Arrow = text.Arrow;
        CanonicalText = text.CanonicalText;
        Command = command;
        Here = command.Here;
        Invoker = invoker;
        Mode = mode;
        Started = DateTimeOffset.Now;
        _effectiveSafety = command.EffectiveSafety;
        _safetyReasons = command.SafetyReasons;
    }

    public event EventHandler<BlockState>? StateChanged;

    public event EventHandler? PromptChanged;

    public event EventHandler? ProgressChanged;

    public event EventHandler? QueryChanged;

    public event EventHandler? HintChanged;

    public event EventHandler? RunChanged;

    public RunMode Mode { get; }

    public IBlockText Text => _text;

    public IBlockInput InputLine { get; }

    public BlockHint Hint
    {
        get
        {
            lock (_gate)
            {
                return _hint;
            }
        }
    }

    public IReadOnlyList<LingeringProcess> Lingering
    {
        get
        {
            // The run is read outside the block's lock: a reader thread holds the run's lock while it adds output under
            // the block's, so taking them the other way round would deadlock.
            CapturedRun? run;
            lock (_gate)
            {
                run = _run;
            }

            return run?.Lingering ?? [];
        }
    }

    public StopAction NextStopAction
    {
        get
        {
            CapturedRun? run;
            lock (_gate)
            {
                run = _run;
            }

            if (run?.NextStopAction is { } action and not StopAction.None)
            {
                return action;
            }

            lock (_gate)
            {
                if (_disposed || _state.IsFinal())
                {
                    return StopAction.None;
                }

                return _state switch
                {
                    BlockState.Pending or BlockState.Queued => StopAction.Cancel,
                    BlockState.AwaitingApproval => StopAction.Deny,
                    _ when _stop.IsCancellationRequested => StopAction.None,
                    _ => StopAction.Interrupt,
                };
            }
        }
    }

    /// <summary>The program's run, once one is attached.</summary>
    internal CapturedRun? Run
    {
        get
        {
            lock (_gate)
            {
                return _run;
            }
        }
    }

    /// <summary>The command line as it runs (<c>npm.cmd install is-number@^7</c>), once a program is attached.</summary>
    public string? CommandLine { get; private set; }

    public ItemQuery Query
    {
        get
        {
            lock (_gate)
            {
                return _query;
            }
        }
    }

    public void SetQuery(ItemQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);
        lock (_gate)
        {
            _query = query;
        }

        QueryChanged?.Invoke(this, EventArgs.Empty);
    }

    public ResultBuffer Plan
    {
        get
        {
            lock (_gate)
            {
                return _plan;
            }
        }
    }

    public Safety EffectiveSafety
    {
        get
        {
            lock (_gate)
            {
                return _effectiveSafety;
            }
        }
    }

    public IReadOnlyList<string> SafetyReasons
    {
        get
        {
            lock (_gate)
            {
                return _safetyReasons;
            }
        }
    }

    public BlockPrompt? Prompt
    {
        get
        {
            lock (_gate)
            {
                return _prompt;
            }
        }
    }

    public IReadOnlyList<ProgressLaneInfo> Progress
    {
        get
        {
            lock (_gate)
            {
                return [.. _lanes];
            }
        }
    }

    public int Number { get; }

    public string Input { get; }

    public string? Arrow { get; }

    public string CanonicalText { get; }

    public BoundCommand Command { get; }

    public string Here { get; }

    public Invoker Invoker { get; }

    public BlockState State
    {
        get
        {
            lock (_gate)
            {
                return _state;
            }
        }
    }

    public string? Summary
    {
        get
        {
            lock (_gate)
            {
                return _summary;
            }
        }

        set
        {
            lock (_gate)
            {
                _summary = value;
            }
        }
    }

    public DateTimeOffset Started { get; }

    public TimeSpan? Duration
    {
        get
        {
            lock (_gate)
            {
                return _duration;
            }
        }
    }

    public ResultBuffer Items { get; } = new();

    public int ErrorCount => Volatile.Read(ref _errorCount);

    /// <summary>How many items aren't messages or errors: what <c>Last</c> names (§4.1).</summary>
    public int ResultCount => Volatile.Read(ref _resultCount);

    public string? ItemTypeName
    {
        get
        {
            lock (_gate)
            {
                return _itemTypeName;
            }
        }
    }

    public Task Completion => _completion.Task;

    public CancellationToken Token => _stop.Token;

    public void Stop()
    {
        CapturedRun? run;
        lock (_gate)
        {
            run = _run;
        }

        // A program's block: one step of its ladder, also after the block ended while processes linger.
        if (run is not null && run.NextStopAction != StopAction.None)
        {
            run.Press();
            return;
        }

        lock (_gate)
        {
            if (_disposed || _state.IsFinal())
            {
                return;
            }
        }

        // Outside the lock: cancellation runs the command's callbacks inline, and they may take other locks.
        try
        {
            _stop.Cancel();
        }
        catch (ObjectDisposedException)
        {
            // The block completed meanwhile.
        }
    }

    /// <summary>Appends items; once the block is final, late writes are dropped.</summary>
    public void Append(IReadOnlyList<object> items)
    {
        lock (_write)
        {
            lock (_gate)
            {
                if (_state.IsFinal())
                {
                    return;
                }
            }

            // Another item closes the open text segment, so the output and the item keep their order.
            if (_text.CloseSegment() is { } segment)
            {
                items = [segment, .. items];
            }

            AppendCore(items);
        }
    }

    /// <summary>Program output (build plan 7.3): lines go to the live text, and full segments become items.</summary>
    internal void AddOutput(IReadOnlyList<OutputChunk> chunks)
    {
        lock (_write)
        {
            lock (_gate)
            {
                if (_state.IsFinal())
                {
                    return;
                }
            }

            List<object> items = _text.Add(chunks);
            if (items.Count > 0)
            {
                AppendCore(items);
            }
        }
    }

    /// <summary>The run ended: the open segment becomes an item.</summary>
    internal void EndRunText()
    {
        lock (_write)
        {
            if (_text.EndRun() is { } segment)
            {
                AppendCore([segment]);
            }
        }
    }

    /// <summary>Attaches a program's run: Stop, the input line and the hints go to it from now on.</summary>
    internal void AttachRun(CapturedRun run, string commandLine)
    {
        lock (_gate)
        {
            _run = run;
            CommandLine = commandLine;
        }

        RaiseRunChanged();
    }

    /// <summary>A stopped run ended: the token is cancelled, so the block ends Cancelled whatever the exit code.</summary>
    internal void CancelAfterStop()
    {
        try
        {
            _stop.Cancel();
        }
        catch (ObjectDisposedException)
        {
        }
    }

    /// <summary>The first press of Stop on a program: the block is Stopping.</summary>
    internal void MarkStopping()
    {
        lock (_gate)
        {
            if (_state is not (BlockState.Running or BlockState.NeedsInput))
            {
                return;
            }
        }

        SetState(BlockState.Stopping);
        RaiseRunChanged();
    }

    /// <summary>The hint changed: "Waiting for input?" makes the block NeedsInput, anything else takes it back to Running.</summary>
    internal void SetHint(BlockHint hint)
    {
        BlockState? state = null;
        lock (_gate)
        {
            if (_state.IsFinal() || _hint == hint)
            {
                return;
            }

            _hint = hint;
            if (hint == BlockHint.WaitingForInput && _state == BlockState.Running)
            {
                state = BlockState.NeedsInput;
            }
            else if (hint != BlockHint.WaitingForInput && _state == BlockState.NeedsInput)
            {
                state = BlockState.Running;
            }
        }

        if (state is { } next)
        {
            SetState(next);
        }

        HintChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>The <c>NN%</c> of the program's open line, as the block's progress lane (OP-15).</summary>
    internal void SetOutputProgress(int? percent)
    {
        if (_progressLane < 0)
        {
            if (percent is { } first)
            {
                _progressLane = AddLane(new ProgressLaneInfo("Progress", first, 100, null, Ended: false));
            }

            return;
        }

        UpdateLane(_progressLane, lane => percent is { } value ? lane with { Done = value, Ended = false } : lane with { Ended = true });
    }

    internal void RaiseRunChanged()
    {
        RunChanged?.Invoke(this, EventArgs.Empty);
        ((BlockInput)InputLine).Raise();
    }

    private void AppendCore(IReadOnlyList<object> items)
    {
        lock (_write)
        {
            lock (_gate)
            {
                foreach (object item in items)
                {
                    if (item is ErrorItem)
                    {
                        _errorCount++;
                    }
                    else if (item is not MessageItem)
                    {
                        _resultCount++;
                        _itemTypeName ??= item.GetType().Name;
                    }
                }
            }

            Items.Append(items);
        }
    }

    public void SetState(BlockState state)
    {
        if (state.IsFinal())
        {
            // Waits for an append in progress, so its items land before the block is final.
            lock (_write)
            {
                Set(state);
            }
        }
        else
        {
            Set(state);
        }

        StateChanged?.Invoke(this, state);
    }

    private void Set(BlockState state)
    {
        lock (_gate)
        {
            _state = state;
            if (state.IsFinal())
            {
                _duration = DateTimeOffset.Now - Started;
            }
        }
    }

    /// <summary>Sets the safety after classification.</summary>
    public void SetSafety(Safety safety, IReadOnlyList<string> reasons)
    {
        lock (_gate)
        {
            _effectiveSafety = safety;
            _safetyReasons = reasons;
        }
    }

    /// <summary>Replaces the plan after a recheck found a different one.</summary>
    public void ReplacePlan(ResultBuffer plan)
    {
        lock (_gate)
        {
            _plan = plan;
        }

        PromptChanged?.Invoke(this, EventArgs.Empty);
    }

    public void OpenPrompt(BlockPrompt prompt)
    {
        lock (_gate)
        {
            _prompt = prompt;
        }

        PromptChanged?.Invoke(this, EventArgs.Empty);
    }

    public void ClosePrompt(BlockPrompt prompt)
    {
        lock (_gate)
        {
            if (!ReferenceEquals(_prompt, prompt))
            {
                return;
            }

            _prompt = null;
        }

        PromptChanged?.Invoke(this, EventArgs.Empty);
    }

    public int AddLane(ProgressLaneInfo lane)
    {
        int index;
        lock (_gate)
        {
            index = _lanes.Count;
            _lanes.Add(lane);
        }

        ProgressChanged?.Invoke(this, EventArgs.Empty);
        return index;
    }

    public void UpdateLane(int index, Func<ProgressLaneInfo, ProgressLaneInfo> update)
    {
        lock (_gate)
        {
            _lanes[index] = update(_lanes[index]);
        }

        ProgressChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Marks the follow-up work done and releases the stop token.</summary>
    public void Complete()
    {
        Dispose();
        _completion.TrySetResult();
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (!_disposed)
            {
                _disposed = true;
                _stop.Dispose();
            }
        }
    }

    public override string ToString() => $"#{Number} {CanonicalText} ({State})";
}

/// <summary>A block's input line: it goes to the attached run, when there is one and its input is open.</summary>
internal sealed class BlockInput(Block block) : IBlockInput
{
    public event EventHandler? Changed;

    public bool IsOpen => block.Run?.InputOpen == true;

    public bool SuggestMask => block.Run?.SuggestMask == true;

    public ValueTask WriteLineAsync(string text, bool secret) =>
        block.Run is { InputOpen: true } run ? run.WriteLineAsync(text, secret) : throw new InvalidOperationException("The block takes no input.");

    public ValueTask CloseAsync() => block.Run?.CloseInputAsync() ?? ValueTask.CompletedTask;

    internal void Raise() => Changed?.Invoke(block, EventArgs.Empty);
}
