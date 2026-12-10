using System.Diagnostics;
using XTerminal.Spikes.List.Model;
using XTerminal.Spikes.List.Ui;

namespace XTerminal.Spikes.List.Measure;

/// <summary>
/// The UI side of the flood: once per frame, drains the chunks that were queued when the frame began into the
/// running block's line store (§6.3 frame-batched appends). Chunks queued while it drains wait for the next
/// frame, so a drain always ends, however fast the program writes. When a block reaches the per-block cap
/// (§6.3, default 64 MB) it is finished and dropped, and a new flooded block starts, so the UI stays under fill
/// load for the whole run. (In the app the text past the cap would go on into an overflow file and the UI would
/// have nothing more to do.)
/// </summary>
public sealed class FloodDriver : IDisposable
{
    private readonly ConsoleView _console;
    private readonly long _capBytes;
    private readonly bool _follow;
    private readonly List<double> _drainMs = [];
    private readonly List<TextSegment> _segments = [];
    private Block _block;
    private long _drainedBytes;
    private int _blocksFilled;

    public FloodDriver(ConsoleView console, double bytesPerSecond, long capBytes, bool follow)
    {
        _console = console;
        _capBytes = capBytes;
        _follow = follow;
        Source = new FloodSource(bytesPerSecond);
        _block = NewBlock();
    }

    public FloodSource Source { get; }

    public IReadOnlyList<double> DrainMs => _drainMs;

    public long DrainedBytes => _drainedBytes;

    public int BlocksFilled => _blocksFilled;

    public Block Current => _block;

    public void Start() => Source.Start();

    /// <summary>Called once per frame on the UI thread.</summary>
    public void Drain()
    {
        var start = Stopwatch.GetTimestamp();
        var owed = Source.QueuedBytes;
        while (owed > 0 && Source.TryDequeue(out var chunk))
        {
            owed -= chunk.Length;
            if (_block.Text!.Bytes >= _capBytes)
            {
                _block.IsRunning = false;
                RemoveBlock();
                _blocksFilled++;
                _block = NewBlock();
            }

            _block.Text!.Append(chunk.Data.AsSpan(0, chunk.Length));
            _drainedBytes += chunk.Length;
        }

        var segmentLines = _console.SegmentLines;
        while (segmentLines > 0 && _segments.Count * segmentLines < _block.Text!.LineCount)
        {
            var segment = new TextSegment(_block, _segments.Count * segmentLines, segmentLines);
            _segments.Add(segment);
            _console.Blocks.Add(segment);
        }

        if (_follow)
        {
            _console.Scroller.ScrollToEnd();
        }

        _drainMs.Add(Stats.Ms(start, Stopwatch.GetTimestamp()));
    }

    public void Dispose()
    {
        Source.Dispose();
        RemoveBlock();
    }

    private void RemoveBlock()
    {
        // The running block and its segments are the last items.
        var index = _console.Blocks.IndexOf(_block);
        while (index >= 0 && _console.Blocks.Count > index)
        {
            _console.Blocks.RemoveAt(_console.Blocks.Count - 1);
        }

        _segments.Clear();
    }

    private Block NewBlock()
    {
        var block = BlockFactory.CreateFloodBlock(_console.Blocks.Count + 1, new TextLineStore(), _console.SegmentLines > 0);
        _console.Blocks.Add(block);
        return block;
    }
}
