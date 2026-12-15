using XTerminal.Core.Language;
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

    /// <summary>Asks the block to stop: cancels its token. The process ladder arrives with external programs.</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1716:Identifiers should not match keywords", Justification = "Stop is the product's word for it (§5.5).")]
    void Stop();
}

/// <summary>What a block shows of the line it came from.</summary>
/// <param name="Input">The line as typed.</param>
/// <param name="Arrow">The spelling arrow, or null.</param>
/// <param name="CanonicalText">The line in the user's words.</param>
internal sealed record BlockText(string Input, string? Arrow, string CanonicalText);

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

    public Block(int number, BlockText text, BoundCommand command, Invoker invoker, RunMode mode = RunMode.Run)
    {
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

    public RunMode Mode { get; }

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
