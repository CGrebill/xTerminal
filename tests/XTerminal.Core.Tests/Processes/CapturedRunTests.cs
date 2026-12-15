using System.Text;
using XTerminal.Core.Engine;
using XTerminal.Core.Processes;
using XTerminal.Core.Tests.Fakes;
using XTerminal.Extensibility;

namespace XTerminal.Core.Tests.Processes;

public sealed class CapturedRunTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    private readonly ManualTimeProvider _time = new();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private (FakeProcess Process, CapturedRun Run, RecordingSink Sink) Start(string program = "tool", bool allowInput = true, ProcessSettings? settings = null,
        Func<OutputStream, string?>? binaryPath = null, TimeProvider? time = null, IProcessObserver? observer = null, Encoding? encoding = null)
    {
        var request = new LaunchRequest($@"C:\Tools\{program}.exe", [], null, @"C:\src", new Dictionary<string, string>());
        var process = new FakeProcess(42, request, program, InterruptResult.Sent);
        var sink = new RecordingSink();
        var options = new CapturedRunOptions(settings ?? ProcessSettings.Default, time ?? _time, new BuiltInProgramProfiles().Find(request.FileName), encoding,
            allowInput, binaryPath ?? (_ => null));
        return (process, CapturedRun.Start(process, options, sink, observer, captureOutput: true), sink);
    }

    /// <summary>Waits for the run's reader threads to hand something on.</summary>
    private static async Task UntilAsync(Func<bool> condition)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(Token);
        timeout.CancelAfter(Timeout);
        while (!condition())
        {
            await Task.Delay(2, timeout.Token);
        }
    }

    /// <summary>Waits until the drain's delay is waiting on the clock (the hint timer is the other one), then moves past it.</summary>
    private async Task DrainAsync(int otherTimers = 1)
    {
        await UntilAsync(() => _time.PendingTimers > otherTimers);
        _time.Advance(ProcessSettings.Default.Drain);
    }

    [Fact]
    public async Task A_finished_run_reports_its_lines_and_exit()
    {
        (FakeProcess process, CapturedRun run, RecordingSink sink) = Start();

        process.Out("one\r\ntwo\r\n");
        process.Exit(0);
        ProcessExit exit = await run.Exited.WaitAsync(Timeout, Token);

        Assert.Equal(ProcessOutcome.Succeeded, exit.Outcome);
        Assert.Equal(["one", "two"], sink.Lines());
        Assert.Empty(exit.Lingering);
        Assert.Equal(["one", "two"], await Lines(run));
    }

    [Fact]
    public async Task Captured_output_order_follows_arrival()
    {
        (FakeProcess process, CapturedRun run, RecordingSink sink) = Start();

        process.Out("out 1\n");
        await UntilAsync(() => sink.Lines().Count == 1);
        process.Err("err 1\n");
        await UntilAsync(() => sink.Lines().Count == 2);
        process.Out("out 2\n");
        await UntilAsync(() => sink.Lines().Count == 3);
        process.Exit(0);
        await run.Exited.WaitAsync(Timeout, Token);

        Assert.Equal([(OutputStream.Stdout, "out 1"), (OutputStream.Stderr, "err 1"), (OutputStream.Stdout, "out 2")],
            sink.Chunks.Where(c => c.Kind == OutputChunkKind.Line).Select(c => (c.Stream, c.Text)));
    }

    [Fact]
    public async Task Hints_with_manual_time()
    {
        (FakeProcess process, CapturedRun run, RecordingSink sink) = Start();

        // An open line and 3 s of silence: waiting for input; output clears it.
        process.Out("Continue? ");
        await UntilAsync(() => run.Hint == BlockHint.None && sink.Chunks.Count > 0);
        _time.Advance(TimeSpan.FromSeconds(2.5));
        Assert.Equal(BlockHint.None, run.Hint);
        _time.Advance(TimeSpan.FromSeconds(0.5));
        Assert.Equal(BlockHint.WaitingForInput, run.Hint);

        // Quiet never shows while it waits for input.
        _time.Advance(TimeSpan.FromSeconds(10));
        Assert.Equal(BlockHint.WaitingForInput, run.Hint);

        process.Out("y\n");
        await UntilAsync(() => run.Hint == BlockHint.None);

        // No open line and 10 s of silence: quiet, cleared by output.
        _time.Advance(TimeSpan.FromSeconds(9.5));
        Assert.Equal(BlockHint.None, run.Hint);
        _time.Advance(TimeSpan.FromSeconds(0.5));
        Assert.Equal(BlockHint.Quiet, run.Hint);
        process.Out("more\n");
        await UntilAsync(() => run.Hint == BlockHint.None);

        Assert.Equal([BlockHint.WaitingForInput, BlockHint.None, BlockHint.Quiet, BlockHint.None], sink.Hints);
        process.Exit(0);
        await run.Exited.WaitAsync(Timeout, Token);
    }

    [Fact]
    public async Task Completion_root_exit_plus_drain()
    {
        (FakeProcess process, CapturedRun run, RecordingSink sink) = Start("dotnet");
        process.PipesHeldAfterExit = true;
        process.Linger(new LingeringProcess(77, "VBCSCompiler.exe"), new LingeringProcess(78, "MSBuild.exe"));

        process.Out("Build succeeded.\n");
        await UntilAsync(() => sink.Lines().Count == 1);
        process.Exit(0);
        await Task.Delay(50, Token);
        Assert.False(run.Exited.IsCompleted);
        await DrainAsync();
        ProcessExit exit = await run.Exited.WaitAsync(Timeout, Token);

        // Output after the drain is read and dropped: read, so a lingering program never blocks on a full pipe.
        process.Out("late\n");
        process.Out("later\n");
        await UntilAsync(() => process.OutputPending == 0);
        Assert.Equal(["Build succeeded."], sink.Lines());
        Assert.Equal(ProcessOutcome.Succeeded, exit.Outcome);
        Assert.Equal(["VBCSCompiler.exe", "MSBuild.exe"], exit.Lingering.Select(p => p.Name));
        Assert.Equal(StopAction.EndLingering, run.NextStopAction);

        // Stop afterwards ends the job.
        run.Press();

        Assert.Equal(1, process.Terminates);
        Assert.Empty(run.Lingering);
        Assert.Equal(StopAction.None, run.NextStopAction);
        Assert.Equal(1, sink.LingeringEndedCount);
        Assert.True(process.Disposed);
    }

    [Fact]
    public async Task Binary_output_after_the_drain_leaves_the_cache_file_alone()
    {
        string folder = Path.Combine(Path.GetTempPath(), "xt-run-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            (FakeProcess process, CapturedRun run, RecordingSink sink) = Start(binaryPath: stream => Path.Combine(folder, stream + ".bin"));
            process.PipesHeldAfterExit = true;
            byte[] bytes = [.. Enumerable.Range(0, 10_000).Select(i => (byte)(i % 7))];

            process.Out(bytes);
            await UntilAsync(() => process.OutputPending == 0);
            process.Exit(0);
            await DrainAsync();
            await run.Exited.WaitAsync(Timeout, Token);

            // A late write is read and dropped: it must not reopen the cache file, which would cut it to the late bytes.
            process.Out([0, 1, 2, 3]);
            await UntilAsync(() => process.OutputPending == 0);
            await Task.Delay(20, Token);

            BinaryOutput binary = Assert.Single(sink.Binary);
            Assert.Equal(bytes, File.ReadAllBytes(binary.CachePath!));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public async Task A_program_that_obeys_ctrl_c_is_stopped()
    {
        (FakeProcess process, CapturedRun run, RecordingSink sink) = Start("npm");

        _time.Advance(TimeSpan.FromSeconds(1));
        run.Press();
        await process.Interrupted.WaitAsync(Timeout, Token);
        await process.InputClosed.WaitAsync(Timeout, Token);
        Assert.Equal(1, process.Interrupts);
        Assert.Equal(StopAction.ForceStop, run.NextStopAction);
        _time.Advance(TimeSpan.FromSeconds(0.1));
        process.Exit(unchecked((int)0xC000013A));
        ProcessExit exit = await run.Exited.WaitAsync(Timeout, Token);

        Assert.Equal(ProcessOutcome.Stopped, exit.Outcome);
        Assert.Equal("Stopped by Ctrl+C after 0.1 s", exit.StopSummary);
        Assert.Equal(0, process.Terminates);
        Assert.Equal(1, sink.StoppingCount);
    }

    [Fact]
    public async Task A_stopped_run_ends_stopped_whatever_its_exit_code()
    {
        (FakeProcess process, CapturedRun run, _) = Start();

        run.Press();
        await process.Interrupted.WaitAsync(Timeout, Token);
        process.Exit(0);

        Assert.Equal(ProcessOutcome.Stopped, (await run.Exited.WaitAsync(Timeout, Token)).Outcome);
    }

    [Fact]
    public async Task A_program_that_ignores_ctrl_c_is_forced_after_3_s()
    {
        (FakeProcess process, CapturedRun run, _) = Start();

        run.Press();
        await process.Interrupted.WaitAsync(Timeout, Token);
        _time.Advance(TimeSpan.FromSeconds(2.9));
        Assert.Equal(0, process.Terminates);
        _time.Advance(TimeSpan.FromSeconds(0.1));
        ProcessExit exit = await run.Exited.WaitAsync(Timeout, Token);

        Assert.Equal(1, process.Terminates);
        Assert.Equal(ProcessOutcome.ForceStopped, exit.Outcome);
        Assert.Equal("Force-stopped after 3 s", exit.StopSummary);
    }

    [Fact]
    public async Task A_deadline_timer_that_fires_early_waits_for_the_rest()
    {
        // A real timer can fire a few ms before its time by the clock; the job must still be ended at the deadline.
        var early = new EarlyTimeProvider(_time, TimeSpan.FromMilliseconds(5));
        (FakeProcess process, CapturedRun run, _) = Start(time: early);

        run.Press();
        await process.Interrupted.WaitAsync(Timeout, Token);
        _time.Advance(TimeSpan.FromSeconds(3) - TimeSpan.FromMilliseconds(5));
        Assert.Equal(0, process.Terminates);
        Assert.Equal(StopAction.ForceStop, run.NextStopAction);
        _time.Advance(TimeSpan.FromMilliseconds(5));
        ProcessExit exit = await run.Exited.WaitAsync(Timeout, Token);

        Assert.Equal(1, process.Terminates);
        Assert.Equal(ProcessOutcome.ForceStopped, exit.Outcome);
    }

    [Fact]
    public async Task The_deadline_ends_every_run_on_the_real_clock()
    {
        // The real clock's timers fire early now and then; each of these runs ignores Ctrl+C, so only the deadline ends it.
        var settings = ProcessSettings.Default with { ForceStopAfter = TimeSpan.FromMilliseconds(100) };
        var runs = new List<(FakeProcess Process, CapturedRun Run)>();
        for (int i = 0; i < 20; i++)
        {
            (FakeProcess process, CapturedRun run, _) = Start(settings: settings, time: TimeProvider.System);
            runs.Add((process, run));
        }

        foreach ((_, CapturedRun run) in runs)
        {
            run.Press();
            await Task.Delay(3, Token);
        }

        ProcessExit[] exits = await Task.WhenAll(runs.Select(r => r.Run.Exited)).WaitAsync(Timeout, Token);

        Assert.All(runs, r => Assert.Equal(1, r.Process.Terminates));
        Assert.All(exits, exit => Assert.Equal(ProcessOutcome.ForceStopped, exit.Outcome));
    }

    [Fact]
    public async Task A_second_press_forces_at_once()
    {
        (FakeProcess process, CapturedRun run, _) = Start();

        run.Press();
        await process.Interrupted.WaitAsync(Timeout, Token);
        run.Press();
        ProcessExit exit = await run.Exited.WaitAsync(Timeout, Token);

        Assert.Equal(1, process.Terminates);
        Assert.Equal(ProcessOutcome.ForceStopped, exit.Outcome);
    }

    [Theory]
    [InlineData(InterruptResult.BridgeMissing, "xterminal-bridge.exe is missing")]
    [InlineData(InterruptResult.Failed, "Ctrl+C couldn't be sent")]
    public async Task A_missing_bridge_forces_at_once(InterruptResult answer, string reason)
    {
        (FakeProcess process, CapturedRun run, _) = Start();
        process.InterruptAnswer = answer;

        run.Press();
        ProcessExit exit = await run.Exited.WaitAsync(Timeout, Token);

        Assert.Equal(1, process.Terminates);
        Assert.Equal(ProcessOutcome.ForceStopped, exit.Outcome);
        Assert.EndsWith(reason, exit.StopSummary, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_job_is_ended_after_a_stopped_root_exits()
    {
        (FakeProcess process, CapturedRun run, _) = Start();
        process.Linger(new LingeringProcess(9, "node.exe"));

        run.Press();
        await process.Interrupted.WaitAsync(Timeout, Token);
        process.Exit(1);
        ProcessExit exit = await run.Exited.WaitAsync(Timeout, Token);

        Assert.Equal(1, process.Terminates);
        Assert.Empty(exit.Lingering);
        Assert.Equal(ProcessOutcome.Stopped, exit.Outcome);
    }

    [Fact]
    public async Task Input_echo_and_masking()
    {
        (FakeProcess process, CapturedRun run, RecordingSink sink) = Start();

        process.Out("Password: ");
        await UntilAsync(() => run.SuggestMask);
        await run.WriteLineAsync("hunter2", secret: true);
        process.Out("\nName: ");
        await UntilAsync(() => !run.SuggestMask);
        await run.WriteLineAsync("yes");
        process.Exit(0);
        await run.Exited.WaitAsync(Timeout, Token);

        Assert.Equal("hunter2\r\nyes\r\n", process.Input);
        Assert.Equal([(OutputStream.Input, "hidden"), (OutputStream.Input, "yes")],
            sink.Chunks.Where(c => c.Stream == OutputStream.Input).Select(c => (c.Stream, c.Text)));
        Assert.DoesNotContain(sink.Chunks, c => c.Text.Contains("hunter2", StringComparison.Ordinal));
        Assert.False(run.InputOpen);
    }

    [Fact]
    public async Task Typed_lines_use_the_spec_encoding()
    {
        (FakeProcess process, CapturedRun run, _) = Start(encoding: Encoding.Latin1);

        await run.WriteLineAsync("café");
        process.Exit(0);
        await run.Exited.WaitAsync(Timeout, Token);

        Assert.Equal(new byte[] { (byte)'c', (byte)'a', (byte)'f', 0xE9, (byte)'\r', (byte)'\n' }, process.InputBytes);
    }

    [Fact]
    public async Task An_observer_that_throws_is_detached_and_the_reading_goes_on()
    {
        var observer = new ThrowingObserver();
        (FakeProcess process, CapturedRun run, RecordingSink sink) = Start(observer: observer);

        process.Out("one\n");
        await UntilAsync(() => observer.Calls == 1 && sink.Lines().Count == 1);
        process.Out("two\nthree\n");
        await UntilAsync(() => process.OutputPending == 0 && sink.Lines().Count == 3);
        process.Exit(0);
        await run.Exited.WaitAsync(Timeout, Token);

        Assert.Equal(1, observer.Calls);
        Assert.Equal(["one", "two", "three"], sink.Lines());
        Assert.Equal(["one", "two", "three"], await Lines(run));
    }

    [Theory]
    [InlineData("Password:", true)]
    [InlineData("Enter passphrase for key '/c/Users/demo/.ssh/id_ed25519':", true)]
    [InlineData("PIN:", true)]
    [InlineData("Paste your token here", true)]
    [InlineData("Keyboard layout:", false)]
    [InlineData("Passwords match", false)]
    public void Masking_is_suggested_for_secret_words(string line, bool expected) => Assert.Equal(expected, CapturedRun.Asks(line));

    [Fact]
    public async Task Closing_input_closes_the_program_input()
    {
        (FakeProcess process, CapturedRun run, _) = Start();

        await run.CloseInputAsync();

        await process.InputClosed.WaitAsync(Timeout, Token);
        Assert.False(run.InputOpen);
        await Assert.ThrowsAsync<InvalidOperationException>(async () => await run.WriteLineAsync("late"));
        process.Exit(0);
        await run.Exited.WaitAsync(Timeout, Token);
    }

    [Fact]
    public async Task Binary_output_goes_to_the_cache_file()
    {
        string folder = Path.Combine(Path.GetTempPath(), "xt-run-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            (FakeProcess process, CapturedRun run, RecordingSink sink) = Start(binaryPath: stream => Path.Combine(folder, stream + ".bin"));
            byte[] bytes = [.. Enumerable.Range(0, 10_000).Select(i => (byte)(i % 7))];

            process.Out(bytes);
            process.Exit(0);
            await run.Exited.WaitAsync(Timeout, Token);

            BinaryOutput binary = Assert.Single(sink.Binary);
            Assert.Equal(OutputStream.Stdout, binary.Stream);
            Assert.Equal(10_000, binary.Bytes);
            Assert.Equal(bytes, File.ReadAllBytes(binary.CachePath!));
            Assert.Empty(sink.Lines());
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public async Task Percent_progress_reaches_the_block_and_clears_at_the_end()
    {
        (FakeProcess process, CapturedRun run, RecordingSink sink) = Start();

        process.Out("Restoring\r 45%");
        await UntilAsync(() => sink.Progress.Contains(45));
        process.Out("\r100%\n");
        process.Exit(0);
        await run.Exited.WaitAsync(Timeout, Token);

        Assert.Equal(45, sink.Progress[0]);
        Assert.Null(sink.Progress[^1]);
    }

    private static async Task<List<string>> Lines(CapturedRun run)
    {
        var lines = new List<string>();
        await foreach (OutputChunk chunk in run.Output)
        {
            if (chunk.Kind == OutputChunkKind.Line)
            {
                lines.Add(chunk.Text);
            }
        }

        return lines;
    }

    private sealed class ThrowingObserver : IProcessObserver
    {
        private int _calls;

        public int Calls => Volatile.Read(ref _calls);

        public void OnOutput(OutputChunk chunk)
        {
            Interlocked.Increment(ref _calls);
            throw new FormatException("A wrapper's parser bug.");
        }
    }

    /// <summary>The manual clock, with timers that fire <paramref name="early"/> before their time, as real ones may.</summary>
    private sealed class EarlyTimeProvider(ManualTimeProvider inner, TimeSpan early) : TimeProvider
    {
        public override TimeZoneInfo LocalTimeZone => inner.LocalTimeZone;

        public override long TimestampFrequency => inner.TimestampFrequency;

        public override DateTimeOffset GetUtcNow() => inner.GetUtcNow();

        public override long GetTimestamp() => inner.GetTimestamp();

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period) =>
            inner.CreateTimer(callback, state, dueTime > early ? dueTime - early : dueTime, period);
    }

    private sealed class RecordingSink : IRunSink
    {
        private readonly object _gate = new();
        private readonly List<OutputChunk> _chunks = [];

        public List<OutputChunk> Chunks
        {
            get
            {
                lock (_gate)
                {
                    return [.. _chunks];
                }
            }
        }

        public List<BlockHint> Hints { get; } = [];

        public List<int?> Progress { get; } = [];

        public List<BinaryOutput> Binary { get; } = [];

        public int StoppingCount { get; private set; }

        public int LingeringEndedCount { get; private set; }

        public List<string> Lines() => [.. Chunks.Where(c => c.Kind == OutputChunkKind.Line && c.Stream != OutputStream.Input).Select(c => c.Text)];

        public void Output(IReadOnlyList<OutputChunk> chunks)
        {
            lock (_gate)
            {
                _chunks.AddRange(chunks);
            }
        }

        void IRunSink.Progress(int? percent) => Progress.Add(percent);

        public void Hint(BlockHint hint) => Hints.Add(hint);

        public void Stopping() => StoppingCount++;

        public void InputChanged()
        {
        }

        public void Ended(ProcessExit exit, IReadOnlyList<BinaryOutput> binary) => Binary.AddRange(binary);

        public void LingeringEnded() => LingeringEndedCount++;
    }
}
