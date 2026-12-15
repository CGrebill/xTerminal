using XTerminal.Core.Language;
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

    /// <summary>Completes once the block is final and its follow-up work is done: the undo entry is sealed and Here's
    /// listing is cached again, so a line typed next reads a warm cache (§4.2).</summary>
    Task Completion { get; }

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
    private bool _disposed;

    public Block(int number, BlockText text, BoundCommand command, Invoker invoker)
    {
        Number = number;
        Input = text.Input;
        Arrow = text.Arrow;
        CanonicalText = text.CanonicalText;
        Command = command;
        Here = command.Here;
        Invoker = invoker;
        Started = DateTimeOffset.Now;
    }

    public event EventHandler<BlockState>? StateChanged;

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
