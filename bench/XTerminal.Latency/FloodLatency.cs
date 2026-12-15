using System.Diagnostics;
using System.Text;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Rendering.Composition;
using Avalonia.Threading;
using XTerminal.Core.Engine;
using XTerminal.Core.Tests.Fakes;
using XTerminal.Modules.Tests.Fixtures;
using XTerminal.UI;

namespace XTerminal.Latency;

/// <summary>The flood result (build plan 7.6, triage miss 6). Headless: see <see cref="FloodLatency.Covers"/>.</summary>
/// <param name="Measured">True when the flood ran, every keystroke reached the input and the Console caught up.</param>
/// <param name="Reason">Why it wasn't measured, or null.</param>
/// <param name="Kind">Always <c>headless</c>.</param>
/// <param name="Covers">What each number covers.</param>
/// <param name="Seconds">How long the program floods.</param>
/// <param name="TargetMbPerSecond">The rate the program tries to write at.</param>
/// <param name="WrittenMb">What the program wrote.</param>
/// <param name="Lines">The lines the block holds at the end.</param>
/// <param name="KeystrokeMs">From the text-input event to the next rendered frame, while the program floods.</param>
/// <param name="LongestFrameGapMs">The longest time between two rendered frames while the program floods.</param>
/// <param name="PipeHighWaterKb">The most output written and not yet read by the run (the pipe's buffer).</param>
/// <param name="UiLagHighWaterLines">The most lines the block held that the Console didn't show yet, at a frame.</param>
/// <param name="DrainedMbPerSecond">What the program wrote, over the time until the Console showed all of it.</param>
/// <param name="WorkingSetMb">The process's working set at the end.</param>
/// <param name="PeakWorkingSetMb">The process's peak working set.</param>
internal sealed record FloodResult(
    bool Measured,
    string? Reason,
    string Kind,
    IReadOnlyDictionary<string, string> Covers,
    double Seconds,
    double TargetMbPerSecond,
    double WrittenMb,
    int Lines,
    Distribution? KeystrokeMs,
    double LongestFrameGapMs,
    double PipeHighWaterKb,
    int UiLagHighWaterLines,
    double DrainedMbPerSecond,
    double WorkingSetMb,
    double PeakWorkingSetMb);

/// <summary>The flood keystroke harness (build plan 7.6; ported from <c>spikes/LIST-UI</c>'s FloodSource, FloodDriver and
/// KeystrokeProbe). A fake program writes mixed build-log lines, with colour escapes and <c>\r</c> progress, at a paced
/// rate into a real captured run and block, shown by the real Console under Avalonia.Headless. Like a real pipe, the
/// program waits while 1 MB is unread. While it floods, keystrokes are typed into the Console input and timed to the
/// next rendered frame.</summary>
internal static class FloodLatency
{
    private const long _pipeBuffer = 1L << 20;
    private const int _chunkBytes = 64 * 1024;
    private const string _typed = "Navigate src";
    private static readonly TimeSpan CatchUpTimeout = TimeSpan.FromSeconds(60);

    /// <summary>What the numbers cover.</summary>
    public static IReadOnlyDictionary<string, string> Covers { get; } = new Dictionary<string, string>
    {
        ["keystrokeMs"] = "TextInput routed event raised on the Console input while the program floods -> the strip update -> the " +
            "headless render timer driven until the next composition batch is rendered, including the frame-batched text drain " +
            "that lands in that frame. Not keystroke-to-photon.",
        ["longestFrameGapMs"] = "The longest time between two rendered frames while the program floods (keystroke frames and idle " +
            "frames in between).",
        ["pipeHighWaterKb"] = "The most output written by the program and not yet read by the run. The program waits at 1 MB, as at " +
            "a full pipe, so this shows whether Core's reader keeps up.",
        ["uiLagHighWaterLines"] = "At each frame, the lines the block holds minus the lines the Console shows; the most seen. Bounded " +
            "when the frame drain keeps up.",
        ["drainedMbPerSecond"] = "The bytes the program wrote over the time from its start until the Console showed every line.",
    };

    /// <summary>Runs the flood in a headless session.</summary>
    /// <param name="seconds">How long the program floods.</param>
    /// <param name="mbPerSecond">The rate it tries to write at.</param>
    public static async Task<FloodResult> MeasureAsync(double seconds, double mbPerSecond)
    {
        await using HeadlessUnitTestSession session = HeadlessUnitTestSession.StartNew(typeof(HeadlessApp));
        try
        {
            return await session.Dispatch(() => Flood(seconds, mbPerSecond), CancellationToken.None);
        }
        catch (InvalidOperationException e)
        {
            return new FloodResult(false, e.Message, "headless", Covers, seconds, mbPerSecond, 0, 0, null, 0, 0, 0, 0, 0, 0);
        }
    }

    private static FloodResult Flood(double seconds, double mbPerSecond)
    {
        var program = new FloodProgram(seconds, mbPerSecond * 1024 * 1024);
        FakeProcessLauncher launcher = FixtureHost.Launcher().On("dotnet", program.RunAsync);
        CommandHost host = FixtureHost.Build(launcher: launcher);
        ISession session = host.CreateSession("app", FixtureHost.Here);
        if (!session.Ready.Wait(TimeSpan.FromSeconds(10)))
        {
            throw new InvalidOperationException("The fixture session's first listing wasn't cached in time.");
        }

        var window = new MainWindow(new ConsoleView(host.Language, session, host.Runner, itemTypes: host.ItemTypes));
        window.Show();
        ConsoleView console = window.Console;
        console.FocusInput();
        Compositor compositor = ElementComposition.GetElementVisual(window)?.Compositor
            ?? throw new InvalidOperationException("The headless window has no compositor.");
        KeystrokeLatency.RenderFrame(compositor);

        // A warm-up block first, not timed: a short program's text is drawn once, so the first flood frame doesn't pay for
        // loading the block's views.
        BlockViewModel warmup = Start(console, "Run git status");
        long warmupDeadline = Stopwatch.GetTimestamp() + (long)(CatchUpTimeout.TotalSeconds * Stopwatch.Frequency);
        while (!warmup.Block.Completion.IsCompleted || Lag(warmup) > 0 || !warmup.HasText)
        {
            KeystrokeLatency.RenderFrame(compositor);
            if (Stopwatch.GetTimestamp() > warmupDeadline)
            {
                throw new InvalidOperationException("The warm-up block didn't show its text.");
            }
        }

        // Start the program as the user would: type the line, press Enter.
        BlockViewModel block = Start(console, "Run dotnet run");

        long started = Stopwatch.GetTimestamp();
        var keystrokes = new List<double>();
        double longestGap = 0;
        int lagHighWater = 0;
        long lastFrame = Stopwatch.GetTimestamp();
        void Frame()
        {
            KeystrokeLatency.RenderFrame(compositor);
            long now = Stopwatch.GetTimestamp();
            if (!program.Finished)
            {
                longestGap = Math.Max(longestGap, Stopwatch.GetElapsedTime(lastFrame, now).TotalMilliseconds);
                lagHighWater = Math.Max(lagHighWater, Lag(block));
            }

            lastFrame = now;
        }

        // Type while the program floods: a keystroke and its frame, then an idle frame for the drain.
        TextBox input = console.InputBox;
        int typed = 0;
        while (!program.Finished)
        {
            if (typed == _typed.Length)
            {
                input.Text = string.Empty;
                typed = 0;
                Frame();
            }

            string expected = _typed[..(typed + 1)];
            var keystroke = new TextInputEventArgs { RoutedEvent = InputElement.TextInputEvent, Text = _typed[typed].ToString(), Source = input };
            long start = Stopwatch.GetTimestamp();
            input.RaiseEvent(keystroke);
            Frame();
            double elapsed = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            if (input.Text != expected)
            {
                throw new InvalidOperationException($"The input holds '{input.Text}', not '{expected}': the keystroke didn't reach it.");
            }

            if (program.Started)
            {
                keystrokes.Add(elapsed);
            }

            typed++;
            Frame();
        }

        // Let the Console catch up with everything the program wrote.
        long deadline = Stopwatch.GetTimestamp() + (long)(CatchUpTimeout.TotalSeconds * Stopwatch.Frequency);
        while (!block.Block.Completion.IsCompleted || Lag(block) > 0)
        {
            Frame();
            if (Stopwatch.GetTimestamp() > deadline)
            {
                throw new InvalidOperationException($"The Console didn't catch up within {CatchUpTimeout.TotalSeconds:F0} s: {Lag(block)} lines behind.");
            }
        }

        double drainSeconds = Stopwatch.GetElapsedTime(started).TotalSeconds;
        if (keystrokes.Count == 0)
        {
            throw new InvalidOperationException("No keystroke was typed while the program flooded.");
        }

        using Process self = Process.GetCurrentProcess();
        self.Refresh();
        double writtenMb = program.Written / (1024.0 * 1024.0);
        window.Close();
        return new FloodResult(true, null, "headless", Covers, seconds, mbPerSecond, writtenMb, block.Block.Text.LineCount,
            Distribution.Of(keystrokes), longestGap, program.PipeHighWater / 1024.0, lagHighWater, writtenMb / drainSeconds,
            self.WorkingSet64 / (1024.0 * 1024.0), self.PeakWorkingSet64 / (1024.0 * 1024.0));
    }

    /// <summary>Puts a line into the Console input and presses Enter; returns the block it started.</summary>
    private static BlockViewModel Start(ConsoleView console, string line)
    {
        console.InputBox.Text = line;
        console.InputBox.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter, Source = console.InputBox });
        return console.Blocks.Count > 0 && console.Blocks[^1] is BlockViewModel block && block.Block.Input == line
            ? block
            : throw new InvalidOperationException(line + " didn't start a block.");
    }

    /// <summary>Lines the block holds that the Console doesn't show yet.</summary>
    private static int Lag(BlockViewModel block) => Math.Max(0, block.Block.Text.LineCount - (block.TextRows?.LineCount ?? 0));

    /// <summary>The flooding program: paced by the clock (bytes owed = elapsed × rate), blocked while the pipe is full.</summary>
    private sealed class FloodProgram(double seconds, double bytesPerSecond)
    {
        private static readonly string[] Levels = ["info", "warn", "dbug", "info", "info"];
        private readonly byte[] _pattern = Pattern();
        private long _written;
        private long _pipeHighWater;
        private volatile bool _started;
        private volatile bool _finished;

        public bool Started => _started;

        public bool Finished => _finished;

        public long Written => Interlocked.Read(ref _written);

        public long PipeHighWater => Interlocked.Read(ref _pipeHighWater);

        public Task RunAsync(FakeProcess process) => Task.Factory.StartNew(() => Run(process), CancellationToken.None,
            TaskCreationOptions.LongRunning, TaskScheduler.Default);

        private void Run(FakeProcess process)
        {
            var clock = Stopwatch.StartNew();
            _started = true;
            int offset = 0;
            while (clock.Elapsed.TotalSeconds < seconds)
            {
                long pending = process.OutputPending;
                if (pending > Interlocked.Read(ref _pipeHighWater))
                {
                    Interlocked.Exchange(ref _pipeHighWater, pending);
                }

                long owed = (long)(clock.Elapsed.TotalSeconds * bytesPerSecond) - Written;
                if (owed < _chunkBytes || pending >= _pipeBuffer)
                {
                    Thread.Sleep(1);
                    continue;
                }

                byte[] chunk = new byte[_chunkBytes];
                for (int filled = 0; filled < chunk.Length;)
                {
                    int n = Math.Min(chunk.Length - filled, _pattern.Length - offset);
                    Buffer.BlockCopy(_pattern, offset, chunk, filled, n);
                    filled += n;
                    offset = (offset + n) % _pattern.Length;
                }

                process.Out(chunk);
                Interlocked.Add(ref _written, chunk.Length);
            }

            process.Out("\r\nDone.\r\n");
            _finished = true;
            process.Exit(0);
        }

        /// <summary>About 1 MB of build-log lines with colour escapes and a <c>\r</c> progress line every 64 lines.</summary>
        private static byte[] Pattern()
        {
            var random = new Random(7);
            var text = new StringBuilder();
            for (int i = 0; text.Length < 1 << 20; i++)
            {
                string level = Levels[i % Levels.Length];
                string colour = level == "warn" ? "\u001b[33m" : level == "dbug" ? "\u001b[90m" : "\u001b[32m";
                text.Append(colour).Append(level).Append("\u001b[0m: ").Append(SampleLine(random, i)).Append("\r\n");
                if (i % 64 == 63)
                {
                    for (int percent = 0; percent <= 100; percent += 10)
                    {
                        text.Append("\r  ").Append(percent).Append("% restoring");
                    }

                    text.Append("\r\n");
                }
            }

            return Encoding.UTF8.GetBytes(text.ToString());
        }

        private static string SampleLine(Random random, int i) => (i % 7) switch
        {
            0 => $"Microsoft.Build.Tasks[{random.Next(1000, 9999)}] Compiling src/Module{i % 37}/Feature{i % 101}.cs ({random.Next(1, 500)} ms)",
            1 => $"  Restored C:\\src\\app\\src\\Project{i % 13}\\Project{i % 13}.csproj (in {random.Next(10, 900)} ms).",
            2 => $"warning CS8618: Non-nullable property 'Value{i % 50}' must contain a non-null value when exiting constructor. [C:\\src\\app\\Lib{i % 9}.csproj]",
            3 => $"  Test{i % 400}.Handles_case_{i % 23} [PASS] {random.NextDouble():F3}s",
            4 => $"GET /api/items/{random.Next(100000)} 200 {random.Next(1, 90)}ms — größe {random.Next(1, 999)} KB",
            5 => $"  at Xt.Core.Runner.Execute(Command command) in C:\\src\\app\\src\\Core\\Runner.cs:line {random.Next(1, 900)}",
            _ => $"{new string(' ', i % 8)}{random.NextInt64():X16} {random.NextInt64():X16} {random.NextInt64():X16}",
        };
    }
}
