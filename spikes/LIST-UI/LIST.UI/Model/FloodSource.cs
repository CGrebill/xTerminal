using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text;

namespace XTerminal.Spikes.List.Model;

/// <summary>A batch of complete, escape-stripped lines, queued by the engine for the UI to drain once per frame.</summary>
public sealed record TextChunk(byte[] Data, int Length);

/// <summary>
/// Synthetic captured program: produces raw text (with colour escapes and CRLF) at a fixed byte rate on a
/// background thread, strips escape sequences (D-044: dropped, never interpreted), cuts it into complete
/// lines and queues it (§6.3). The per-block cap is applied by the consumer. Pacing follows the Stopwatch (bytes owed = elapsed × rate), not sleep lengths.
/// </summary>
public sealed class FloodSource : IDisposable
{
    private const int _chunkBytes = 256 * 1024;

    private static readonly string[] Levels = ["info", "warn", "dbug", "info", "info"];

    private readonly double _bytesPerSecond;
    private readonly long _maxQueuedLimit;
    private readonly ConcurrentQueue<TextChunk> _queue = new();
    private readonly byte[][] _rawLines;
    private Thread? _thread;
    private volatile bool _stop;
    private long _queuedBytes;
    private long _maxQueuedBytes;
    private long _producedBytes;

    /// <param name="bytesPerSecond">Target raw output rate of the synthetic program.</param>
    /// <param name="queueLimitBytes">Back-pressure: the program blocks (like a full pipe) while this much is queued.</param>
    public FloodSource(double bytesPerSecond, long queueLimitBytes = 256L << 20)
    {
        _bytesPerSecond = bytesPerSecond;
        _maxQueuedLimit = queueLimitBytes;
        var random = new Random(7);
        _rawLines = new byte[4096][];
        for (var i = 0; i < _rawLines.Length; i++)
        {
            var level = Levels[i % Levels.Length];
            var colour = level == "warn" ? "\u001b[33m" : level == "dbug" ? "\u001b[90m" : "\u001b[32m";
            _rawLines[i] = Encoding.UTF8.GetBytes($"{colour}{level}\u001b[0m: {SampleLine(random, i)}\r\n");
        }
    }

    /// <summary>Raw bytes produced by the program (before stripping).</summary>
    public long ProducedBytes => Interlocked.Read(ref _producedBytes);

    /// <summary>Bytes queued but not yet drained by the UI.</summary>
    public long QueuedBytes => Interlocked.Read(ref _queuedBytes);

    public long MaxQueuedBytes => Interlocked.Read(ref _maxQueuedBytes);

    /// <summary>A plausible build-log line, shared with the generated history.</summary>
    public static string SampleLine(Random random, int i) => (i % 7) switch
    {
        0 => $"Microsoft.Build.Tasks[{random.Next(1000, 9999)}] Compiling src/Module{i % 37}/Feature{i % 101}.cs ({random.Next(1, 500)} ms)",
        1 => $"  Restored C:\\src\\app\\src\\Project{i % 13}\\Project{i % 13}.csproj (in {random.Next(10, 900)} ms).",
        2 => $"warning CS8618: Non-nullable property 'Value{i % 50}' must contain a non-null value when exiting constructor. [C:\\src\\app\\Lib{i % 9}.csproj]",
        3 => $"  Test{i % 400}.Handles_case_{i % 23} [PASS] {random.NextDouble():F3}s",
        4 => $"GET /api/items/{random.Next(100000)} 200 {random.Next(1, 90)}ms — größe {random.Next(1, 999)} KB",
        5 => $"  at Xt.Core.Runner.Execute(Command command) in C:\\src\\app\\src\\Core\\Runner.cs:line {random.Next(1, 900)}",
        _ => $"{new string(' ', i % 8)}{random.NextInt64():X16} {random.NextInt64():X16} {random.NextInt64():X16}",
    };

    public void Start()
    {
        _thread = new Thread(Run) { IsBackground = true, Name = "flood", Priority = ThreadPriority.Normal };
        _thread.Start();
    }

    public bool TryDequeue(out TextChunk chunk)
    {
        if (_queue.TryDequeue(out chunk!))
        {
            Interlocked.Add(ref _queuedBytes, -chunk.Length);
            return true;
        }

        return false;
    }

    public void Dispose()
    {
        _stop = true;
        _thread?.Join();
    }

    private void Run()
    {
        var raw = new byte[_chunkBytes + 1024];
        var partial = new byte[64 * 1024];
        var partialLength = 0;
        var state = StripState.Normal;
        var next = 0;
        var clock = Stopwatch.StartNew();
        while (!_stop)
        {
            var owed = (long)(clock.Elapsed.TotalSeconds * _bytesPerSecond) - _producedBytes;
            if (owed <= 0 || Interlocked.Read(ref _queuedBytes) > _maxQueuedLimit)
            {
                Thread.Sleep(1);
                continue;
            }

            // The program writes raw bytes; the pipe hands them over in arbitrary pieces.
            var rawLength = 0;
            var want = (int)Math.Min(owed, _chunkBytes);
            while (rawLength < want)
            {
                var line = _rawLines[next++ & (_rawLines.Length - 1)];
                line.CopyTo(raw, rawLength);
                rawLength += line.Length;
            }

            Interlocked.Add(ref _producedBytes, rawLength);
            var output = new byte[partialLength + rawLength];
            partial.AsSpan(0, partialLength).CopyTo(output);
            var length = partialLength + Strip(raw.AsSpan(0, rawLength), output.AsSpan(partialLength), ref state);
            var lastNewline = output.AsSpan(0, length).LastIndexOf((byte)'\n');
            var complete = lastNewline + 1;
            partialLength = Math.Min(length - complete, partial.Length);
            output.AsSpan(complete, partialLength).CopyTo(partial);
            if (complete == 0)
            {
                continue;
            }

            _queue.Enqueue(new TextChunk(output, complete));
            var queued = Interlocked.Add(ref _queuedBytes, complete);
            if (queued > Interlocked.Read(ref _maxQueuedBytes))
            {
                Interlocked.Exchange(ref _maxQueuedBytes, queued);
            }
        }
    }

    private enum StripState
    {
        Normal,
        Escape,
        Csi,
        Osc,
        OscEscape,
    }

    /// <summary>Drops CSI, OSC and two-byte escape sequences, CR and other C0 controls except tab and LF.</summary>
    private static int Strip(ReadOnlySpan<byte> source, Span<byte> destination, ref StripState state)
    {
        var written = 0;
        foreach (var b in source)
        {
            switch (state)
            {
                case StripState.Normal:
                    if (b == 0x1b)
                    {
                        state = StripState.Escape;
                    }
                    else if (b >= 0x20 || b == (byte)'\n' || b == (byte)'\t')
                    {
                        destination[written++] = b;
                    }

                    break;
                case StripState.Escape:
                    state = b == (byte)'[' ? StripState.Csi : b == (byte)']' ? StripState.Osc : StripState.Normal;
                    break;
                case StripState.Csi:
                    if (b is >= 0x40 and <= 0x7e)
                    {
                        state = StripState.Normal;
                    }

                    break;
                case StripState.Osc:
                    state = b == 0x07 ? StripState.Normal : b == 0x1b ? StripState.OscEscape : StripState.Osc;
                    break;
                case StripState.OscEscape:
                    state = StripState.Normal;
                    break;
            }
        }

        return written;
    }
}
