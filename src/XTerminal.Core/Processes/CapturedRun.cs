using System.Text;
using System.Threading.Channels;
using XTerminal.Core.Engine;
using XTerminal.Extensibility;

namespace XTerminal.Core.Processes;

/// <summary>Where a captured run reports to: its block. Called in order, under the run's lock, except where noted.</summary>
internal interface IRunSink
{
    /// <summary>Text events of both streams, in arrival order.</summary>
    void Output(IReadOnlyList<OutputChunk> chunks);

    /// <summary>The <c>NN%</c> of the open line, or null.</summary>
    void Progress(int? percent);

    /// <summary>The hint changed.</summary>
    void Hint(BlockHint hint);

    /// <summary>The first press of Stop (outside the lock).</summary>
    void Stopping();

    /// <summary>The input line opened, closed or changed its mask suggestion.</summary>
    void InputChanged();

    /// <summary>The run has ended and its output is drained (outside the lock): the last messages go to the block now,
    /// before <see cref="IRunningProcess.Exited"/> completes.</summary>
    /// <param name="exit">How it ended.</param>
    /// <param name="binary">The binary streams: their names, sizes and cache files.</param>
    void Ended(ProcessExit exit, IReadOnlyList<BinaryOutput> binary);

    /// <summary>The processes still running after the run ended were ended (outside the lock).</summary>
    void LingeringEnded();
}

/// <summary>A stream that turned out binary (§6.3).</summary>
/// <param name="Stream">Which stream.</param>
/// <param name="Bytes">How many bytes it wrote.</param>
/// <param name="CachePath">The cache file holding the first bytes, or null.</param>
/// <param name="Kept">How many bytes the cache file holds.</param>
internal sealed record BinaryOutput(OutputStream Stream, long Bytes, string? CachePath, long Kept);

/// <summary>What a captured run needs besides the process.</summary>
/// <param name="Settings">The process host's settings.</param>
/// <param name="Time">The clock for the drain, the deadline and the hints.</param>
/// <param name="Profile">The program's profile, for its exit codes.</param>
/// <param name="Encoding">The profile's encoding, or null.</param>
/// <param name="AllowInput">True when the block shows an input line.</param>
/// <param name="BinaryPath">The cache file of a binary stream, or null when nothing is kept.</param>
internal sealed record CapturedRunOptions(ProcessSettings Settings, TimeProvider Time, IProgramProfile Profile, Encoding? Encoding,
    bool AllowInput, Func<OutputStream, string?> BinaryPath);

/// <summary>A program started captured (§7.3): one long-running reader per stream, each with its own text pipeline,
/// feeding one ordered stream of events; completion at root exit plus a bounded drain; the hints; the input; and the
/// Stop ladder. Thread-safe.</summary>
internal sealed class CapturedRun : IRunningProcess
{
    private const int _readSize = 16 * 1024;
    private static readonly TimeSpan HintTick = TimeSpan.FromMilliseconds(500);
    private static readonly TimeSpan MinimumWait = TimeSpan.FromMilliseconds(1);
    private static readonly string[] MaskWords = ["password", "passphrase", "token", "pin", "key"];

    private readonly ILaunchedProcess _process;
    private readonly CapturedRunOptions _options;
    private readonly IRunSink? _sink;
    private IProcessObserver? _observer;
    private readonly Channel<OutputChunk>? _channel;
    private readonly object _gate = new();
    private readonly SemaphoreSlim _input = new(1, 1);
    private readonly OutputPipeline[] _pipelines;
    private readonly BinaryDetector[] _detectors = [new(), new()];
    private readonly BinarySink?[] _binary = new BinarySink?[2];
    private readonly StopLadder _ladder;
    private readonly DateTimeOffset _started;
    private readonly Task[] _readers = new Task[2];
    private readonly ITimer _hintTimer;
    private ITimer? _deadline;
    private long _lastOutput;
    private BlockHint _hint;
    private int? _progress;
    private bool _drained;
    private bool _ended;
    private bool _inputClosed;
    private bool _suggestMask;
    private IReadOnlyList<LingeringProcess> _lingering = [];
    private bool _disposed;

    private CapturedRun(ILaunchedProcess process, CapturedRunOptions options, IRunSink? sink, IProcessObserver? observer, bool captureOutput)
    {
        _process = process;
        _options = options;
        _sink = sink;
        _observer = observer;
        _channel = captureOutput ? Channel.CreateUnbounded<OutputChunk>(new UnboundedChannelOptions { SingleReader = true }) : null;
        int codePage = process.ConsoleCodePage;
        _pipelines =
        [
            new OutputPipeline(OutputStream.Stdout, options.Encoding, codePage, options.Settings.MaxLineLength),
            new OutputPipeline(OutputStream.Stderr, options.Encoding, codePage, options.Settings.MaxLineLength),
        ];
        _ladder = new StopLadder(options.Settings.ForceStopAfter);
        _started = options.Time.GetUtcNow();
        _lastOutput = _started.UtcTicks;
        _hintTimer = options.Time.CreateTimer(_ => CheckHints(), null, HintTick, HintTick);
        _readers[0] = Task.Factory.StartNew(() => Read(process.StandardOutput, 0), CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
        _readers[1] = Task.Factory.StartNew(() => Read(process.StandardError, 1), CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
        Exited = CompleteAsync();
    }

    public int ProcessId => _process.ProcessId;

    public IAsyncEnumerable<OutputChunk> Output =>
        _channel?.Reader.ReadAllAsync() ?? throw new InvalidOperationException("This run's output goes to its block.");

    public Task<ProcessExit> Exited { get; }

    /// <summary>What one press of Stop does now.</summary>
    public StopAction NextStopAction
    {
        get
        {
            lock (_gate)
            {
                return _ladder.Next(_lingering.Count > 0);
            }
        }
    }

    /// <summary>The processes still running after the root exited; empty while it runs.</summary>
    public IReadOnlyList<LingeringProcess> Lingering
    {
        get
        {
            lock (_gate)
            {
                return _lingering;
            }
        }
    }

    /// <summary>True while a line can be sent.</summary>
    public bool InputOpen
    {
        get
        {
            lock (_gate)
            {
                return _options.AllowInput && !_inputClosed && !_ended && _ladder.State == LadderState.Running;
            }
        }
    }

    /// <summary>True while the open line asks for a secret.</summary>
    public bool SuggestMask
    {
        get
        {
            lock (_gate)
            {
                return _suggestMask;
            }
        }
    }

    /// <summary>The current hint.</summary>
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

    /// <summary>Starts a run.</summary>
    /// <param name="process">The launched process.</param>
    /// <param name="options">What it needs.</param>
    /// <param name="sink">Its block, or null.</param>
    /// <param name="observer">A tap on the output, or null.</param>
    /// <param name="captureOutput">True to keep the events for <see cref="Output"/>.</param>
    public static CapturedRun Start(ILaunchedProcess process, CapturedRunOptions options, IRunSink? sink, IProcessObserver? observer, bool captureOutput) =>
        new(process, options, sink, observer, captureOutput);

    /// <summary>One press of Stop (§7.3 ladder).</summary>
    public void Press() => Press(onlyFirst: false);

    /// <summary>A cancelled token: a first press, unless Stop was already pressed.</summary>
    public void RequestStop() => Press(onlyFirst: true);

    /// <summary>One press; with <paramref name="onlyFirst"/>, only when nobody pressed yet. The check and the press are one
    /// step, so a token's cancel and the user's Stop arriving together are one press, not a force-stop.</summary>
    private void Press(bool onlyFirst)
    {
        LadderActions actions;
        bool first;
        bool lingering;
        lock (_gate)
        {
            first = _ladder.State == LadderState.Running;
            if (onlyFirst && !first)
            {
                return;
            }

            lingering = _ladder.State == LadderState.Done && _lingering.Count > 0;
            actions = _ladder.Press(_options.Time.GetUtcNow(), lingering);
            if (first)
            {
                SetHint(BlockHint.None);
            }

            if (actions.HasFlag(LadderActions.StartDeadline))
            {
                // The deadline starts with the press, in the same step: once the run reads as Stopping, its clock runs.
                _deadline ??= _options.Time.CreateTimer(_ => OnDeadline(), null, _options.Settings.ForceStopAfter, Timeout.InfiniteTimeSpan);
                actions &= ~LadderActions.StartDeadline;
            }
        }

        if (first && actions != LadderActions.None)
        {
            _sink?.Stopping();
            _sink?.InputChanged();
        }

        if (lingering && actions.HasFlag(LadderActions.Terminate))
        {
            // The run has ended: ending its lingering processes is the whole press.
            EndLingering();
            return;
        }

        Execute(actions);
    }

    public async ValueTask WriteLineAsync(string line, bool secret = false)
    {
        ArgumentNullException.ThrowIfNull(line);
        if (!InputOpen)
        {
            throw new InvalidOperationException("The program's input is closed.");
        }

        // The spec's encoding when it names one (no byte order mark: GetBytes never writes one), else UTF-8 (D-083 item 2).
        byte[] bytes = (_options.Encoding ?? Encoding.UTF8).GetBytes(line + "\r\n");
        await _input.WaitAsync().ConfigureAwait(false);
        try
        {
            // The echo goes in before the line is written, so a reply can't land between the prompt and the answer.
            lock (_gate)
            {
                _lastOutput = _options.Time.GetUtcNow().UtcTicks;
                SetHint(BlockHint.None);
                if (!_drained)
                {
                    // The prompt the program left open ends where the answer starts, so the answer shows under it.
                    var chunks = new List<OutputChunk>();
                    _pipelines[0].EndOpenLine(chunks);
                    _pipelines[1].EndOpenLine(chunks);
                    chunks.Add(new OutputChunk(OutputStream.Input, OutputChunkKind.Line, secret ? "hidden" : line));
                    Deliver(chunks);
                }
            }

            await _process.StandardInput.WriteAsync(bytes).ConfigureAwait(false);
            await _process.StandardInput.FlushAsync().ConfigureAwait(false);
        }
        catch (Exception e) when (e is IOException or ObjectDisposedException)
        {
            // The program stopped reading; the line is lost, as in any console.
        }
        finally
        {
            _input.Release();
        }
    }

    public async ValueTask CloseInputAsync()
    {
        lock (_gate)
        {
            if (_inputClosed)
            {
                return;
            }

            _inputClosed = true;
        }

        _sink?.InputChanged();
        await _input.WaitAsync().ConfigureAwait(false);
        try
        {
            await _process.StandardInput.DisposeAsync().ConfigureAwait(false);
        }
        catch (Exception e) when (e is IOException or ObjectDisposedException)
        {
        }
        finally
        {
            _input.Release();
        }
    }

    public ValueTask StopAsync(StopLevel level)
    {
        switch (level)
        {
            case StopLevel.Graceful:
                return CloseInputAsync();
            case StopLevel.Interrupt:
                RequestStop();
                break;
            default:
                // Kill: the first press if nobody pressed yet, then the second.
                if (NextStopAction == StopAction.Interrupt)
                {
                    Press();
                }

                if (NextStopAction is StopAction.ForceStop or StopAction.EndLingering)
                {
                    Press();
                }

                break;
        }

        return ValueTask.CompletedTask;
    }

    /// <summary>Ends the processes still running after the run ended.</summary>
    public void EndLingering()
    {
        lock (_gate)
        {
            if (_lingering.Count == 0)
            {
                return;
            }

            _lingering = [];
        }

        _process.Terminate();
        _sink?.LingeringEnded();
        DisposeProcess();
    }

    public async ValueTask DisposeAsync()
    {
        if (!Exited.IsCompleted)
        {
            await StopAsync(StopLevel.Kill).ConfigureAwait(false);
            await StopAsync(StopLevel.Kill).ConfigureAwait(false);
        }

        await Exited.ConfigureAwait(false);
        lock (_gate)
        {
            if (_lingering.Count > 0)
            {
                return;
            }
        }

        DisposeProcess();
    }

    private void DisposeProcess()
    {
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
        }

        // _input is not disposed: a writer that closed the input can still be releasing it when the program's exit ends
        // the run, and a SemaphoreSlim that never handed out its wait handle holds nothing to free.
        _process.Dispose();
    }

    private void Read(Stream stream, int index)
    {
        byte[] buffer = new byte[_readSize];
        bool failed = false;
        try
        {
            int read;
            while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
            {
                if (failed)
                {
                    // The pipeline failed: what comes now is read and dropped, so the program never blocks on a full pipe.
                    continue;
                }

                try
                {
                    OnBytes(index, buffer.AsSpan(0, read));
                }
#pragma warning disable CA1031 // A bug in the pipeline or a block's handler must not stop the reading: the program would hang.
                catch (Exception)
#pragma warning restore CA1031
                {
                    failed = true;
                }
            }
        }
        catch (Exception e) when (e is IOException or ObjectDisposedException or OperationCanceledException)
        {
            // The pipe broke: the stream has ended.
        }

        if (failed)
        {
            return;
        }

        lock (_gate)
        {
            if (!_drained)
            {
                var chunks = new List<OutputChunk>();
                EndStream(index, chunks);
                Deliver(chunks);
            }
        }
    }

    private void OnBytes(int index, ReadOnlySpan<byte> bytes)
    {
        lock (_gate)
        {
            // After the drain the pipes are still read, so a lingering program never blocks, but what it writes is dropped.
            if (_drained)
            {
                return;
            }

            _lastOutput = _options.Time.GetUtcNow().UtcTicks;
            if (_hint != BlockHint.None)
            {
                SetHint(BlockHint.None);
            }

            if (_binary[index] is { } sink)
            {
                sink.Write(bytes);
                return;
            }

            BinaryDetector detector = _detectors[index];
            int before = detector.Head.Length;
            if (detector.Inspect(bytes))
            {
                BinarySink binary = _binary[index] = new BinarySink(_options.BinaryPath(Stream(index)), _options.Settings.BinaryCapBytes);
                binary.Write(detector.Head);
                int inHead = detector.Head.Length - before;
                binary.Write(bytes[inHead..]);
                return;
            }

            var chunks = new List<OutputChunk>();
            _pipelines[index].Feed(bytes, chunks);
            Deliver(chunks);
        }
    }

    /// <summary>The end of one stream: a stream shorter than the sample may turn out binary now; else its last line.</summary>
    private void EndStream(int index, List<OutputChunk> chunks)
    {
        BinaryDetector detector = _detectors[index];
        if (_binary[index] is null && detector.Finish())
        {
            BinarySink binary = _binary[index] = new BinarySink(_options.BinaryPath(Stream(index)), _options.Settings.BinaryCapBytes);
            binary.Write(detector.Head);
        }

        _pipelines[index].Complete(chunks);
    }

    /// <summary>Hands events on: the block, the observer and the <see cref="Output"/> channel. Called under the lock.</summary>
    private void Deliver(List<OutputChunk> chunks)
    {
        int? progress = _pipelines[0].Progress ?? _pipelines[1].Progress;
        if (progress != _progress)
        {
            _progress = progress;
            _sink?.Progress(progress);
        }

        if (chunks.Count == 0)
        {
            return;
        }

        _sink?.Output(chunks);
        foreach (OutputChunk chunk in chunks)
        {
            Observe(chunk);
            _channel?.Writer.TryWrite(chunk);
        }

        bool mask = Asks(_pipelines[0].Partial) || Asks(_pipelines[1].Partial);
        if (mask != _suggestMask)
        {
            _suggestMask = mask;
            _sink?.InputChanged();
        }
    }

    /// <summary>Passes a chunk to the observer. An observer that throws is a wrapper's bug: it is detached, so the reader
    /// goes on and the block still gets every line.</summary>
    private void Observe(OutputChunk chunk)
    {
        if (_observer is not { } observer)
        {
            return;
        }

        try
        {
            observer.OnOutput(chunk);
        }
#pragma warning disable CA1031 // Any exception: the observer is the plugin's code, and the run must go on without it.
        catch (Exception)
#pragma warning restore CA1031
        {
            _observer = null;
        }
    }

    /// <summary>True when the open line holds <c>password</c>, <c>passphrase</c>, <c>token</c>, <c>PIN</c> or <c>key</c> as a
    /// whole word.</summary>
    internal static bool Asks(string line)
    {
        if (line.Length == 0)
        {
            return false;
        }

        int start = -1;
        for (int i = 0; i <= line.Length; i++)
        {
            bool letter = i < line.Length && char.IsLetter(line[i]);
            if (letter && start < 0)
            {
                start = i;
            }
            else if (!letter && start >= 0)
            {
                ReadOnlySpan<char> word = line.AsSpan(start, i - start);
                foreach (string mask in MaskWords)
                {
                    if (word.Equals(mask, StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }
                }

                start = -1;
            }
        }

        return false;
    }

    private void CheckHints()
    {
        try
        {
            lock (_gate)
            {
                if (_ended || _ladder.State != LadderState.Running)
                {
                    SetHint(BlockHint.None);
                    return;
                }

                TimeSpan silence = _options.Time.GetUtcNow() - new DateTimeOffset(_lastOutput, TimeSpan.Zero);
                bool open = _pipelines[0].Partial.Length > 0 || _pipelines[1].Partial.Length > 0;
                SetHint(open
                    ? silence >= _options.Settings.WaitingForInputAfter ? BlockHint.WaitingForInput : BlockHint.None
                    : silence >= _options.Settings.QuietAfter ? BlockHint.Quiet : BlockHint.None);
            }
        }
#pragma warning disable CA1031 // An exception on a timer thread would end xTerminal; a hint that isn't shown is the lesser harm.
        catch (Exception)
#pragma warning restore CA1031
        {
        }
    }

    private void SetHint(BlockHint hint)
    {
        if (hint != _hint)
        {
            _hint = hint;
            _sink?.Hint(hint);
        }
    }

    private void Execute(LadderActions actions)
    {
        if (actions.HasFlag(LadderActions.CloseInput))
        {
            _ = CloseInputAsync().AsTask();
        }

        if (actions.HasFlag(LadderActions.Interrupt))
        {
            _ = InterruptAsync();
        }

        if (actions.HasFlag(LadderActions.Terminate))
        {
            _process.Terminate();
        }
    }

    private async Task InterruptAsync()
    {
        InterruptResult result;
        try
        {
            result = await _process.InterruptAsync().ConfigureAwait(false);
        }
#pragma warning disable CA1031 // Any failure to send Ctrl+C means the job is ended instead.
        catch (Exception)
#pragma warning restore CA1031
        {
            result = InterruptResult.Failed;
        }

        LadderActions actions;
        lock (_gate)
        {
            actions = _ladder.Interrupted(result);
        }

        Execute(actions);
    }

    private void OnDeadline()
    {
        try
        {
            LadderActions actions;
            lock (_gate)
            {
                DateTimeOffset now = _options.Time.GetUtcNow();
                actions = _ladder.Tick(now);
                if (actions == LadderActions.None && _ladder.Deadline is { } due && !_ended)
                {
                    // A timer can fire a little before its time by the clock; then it waits for the rest, or the job would
                    // never be ended.
                    TimeSpan left = due - now;
                    _deadline?.Change(left > MinimumWait ? left : MinimumWait, Timeout.InfiniteTimeSpan);
                }
            }

            Execute(actions);
        }
#pragma warning disable CA1031 // An exception on a timer thread would end xTerminal; the block's own end reports the run.
        catch (Exception)
#pragma warning restore CA1031
        {
        }
    }

    private async Task<ProcessExit> CompleteAsync()
    {
        // Let the constructor finish before anything is reported.
        await Task.Yield();
        int code;
        try
        {
            code = await _process.RootExited.ConfigureAwait(false);
        }
#pragma warning disable CA1031 // A launcher that can't tell the exit code reports it as -1.
        catch (Exception)
#pragma warning restore CA1031
        {
            code = -1;
        }

        DateTimeOffset exitedAt = _options.Time.GetUtcNow();
        lock (_gate)
        {
            _ladder.RootExited(exitedAt);
        }

        // The drain: the readers go on until both pipes end, or for the drain time at most, since a lingering build
        // server can hold a pipe open for minutes.
        using (var drain = new CancellationTokenSource())
        {
            Task delay = Task.Delay(_options.Settings.Drain, _options.Time, drain.Token);
            await Task.WhenAny(Task.WhenAll(_readers), delay).ConfigureAwait(false);
            await drain.CancelAsync().ConfigureAwait(false);
        }

        var binary = new List<BinaryOutput>();
        lock (_gate)
        {
            _drained = true;
            _ended = true;
            var chunks = new List<OutputChunk>();
            EndStream(0, chunks);
            EndStream(1, chunks);
            Deliver(chunks);
            SetHint(BlockHint.None);
            if (_progress is not null)
            {
                _progress = null;
                _sink?.Progress(null);
            }

            for (int i = 0; i < 2; i++)
            {
                if (_binary[i] is { } sink)
                {
                    sink.Dispose();
                    binary.Add(new BinaryOutput(Stream(i), sink.Total, sink.Path, sink.Kept));
                }
            }
        }

        _hintTimer.Dispose();
        lock (_gate)
        {
            _deadline?.Dispose();
        }

        IReadOnlyList<LingeringProcess> lingering = ListJob();
        LadderActions after;
        lock (_gate)
        {
            after = _ladder.AfterDrain(lingering.Count == 0);
        }

        if (after.HasFlag(LadderActions.Terminate))
        {
            // The user asked to stop: what the program left behind ends too.
            _process.Terminate();
            lingering = [];
        }

        ExitCodeMeaning meaning = ExitCodes.Describe(_options.Profile, code);
        ProcessExit exit;
        lock (_gate)
        {
            _lingering = lingering;
            exit = new ProcessExit(code, _ladder.Outcome ?? meaning.Outcome, meaning.Label, exitedAt - _started, lingering)
            {
                StopSummary = _ladder.Summary,
            };
        }

        _sink?.InputChanged();
        _sink?.Ended(exit, binary);
        _channel?.Writer.TryComplete();
        return exit;
    }

    private IReadOnlyList<LingeringProcess> ListJob()
    {
        try
        {
            return _process.ListJob();
        }
#pragma warning disable CA1031 // A job that can't be listed reports nothing lingering.
        catch (Exception)
#pragma warning restore CA1031
        {
            return [];
        }
    }

    private static OutputStream Stream(int index) => index == 0 ? OutputStream.Stdout : OutputStream.Stderr;
}
