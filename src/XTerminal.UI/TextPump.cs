using Avalonia.Controls;
using Avalonia.Threading;

namespace XTerminal.UI;

/// <summary>The frame-batched drain of program text (D-083 item 7, build plan 7.6). A block's text raising
/// <c>Changed</c> (on any thread) marks the block and, if no frame is requested yet, asks for one; the frame callback
/// drains each marked block once. Nothing is requested while nothing changes, so an idle Console draws nothing (triage
/// miss 6).</summary>
/// <param name="topLevel">The window the Console is in, or null before it is shown.</param>
internal sealed class TextPump(Func<TopLevel?> topLevel)
{
    private readonly object _gate = new();
    private readonly HashSet<BlockViewModel> _dirty = [];
    private bool _requested;
    private int _framesRequested;

    /// <summary>How many frames were requested so far (for the tests).</summary>
    public int FramesRequested => Volatile.Read(ref _framesRequested);

    /// <summary>Replaces <c>TopLevel.RequestAnimationFrame</c> (for the tests). Called on the UI thread.</summary>
    public Action<Action<TimeSpan>>? RequestFrame { get; set; }

    /// <summary>Marks a block whose text changed. Any thread.</summary>
    /// <param name="block">The block.</param>
    public void Mark(BlockViewModel block)
    {
        lock (_gate)
        {
            _dirty.Add(block);
            if (_requested)
            {
                return;
            }

            _requested = true;
        }

        Interlocked.Increment(ref _framesRequested);
        if (Dispatcher.UIThread.CheckAccess())
        {
            Request();
        }
        else
        {
            Dispatcher.UIThread.Post(Request, DispatcherPriority.Normal);
        }
    }

    private void Request()
    {
        if (RequestFrame is { } request)
        {
            request(OnFrame);
        }
        else if (topLevel() is { } window)
        {
            window.RequestAnimationFrame(OnFrame);
        }
        else
        {
            // Not in a window yet: drain on the dispatcher instead.
            Dispatcher.UIThread.Post(() => OnFrame(TimeSpan.Zero), DispatcherPriority.Background);
        }
    }

    private void OnFrame(TimeSpan time)
    {
        BlockViewModel[] blocks;
        lock (_gate)
        {
            blocks = [.. _dirty];
            _dirty.Clear();
            _requested = false;
        }

        foreach (BlockViewModel block in blocks)
        {
            if (block.DrainText())
            {
                // A segment closed but isn't in the block's items yet: try again next frame.
                Mark(block);
            }
        }
    }
}
