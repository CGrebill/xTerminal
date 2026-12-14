using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.Rendering.Composition;

namespace XTerminal.Spikes.List.Measure;

/// <summary>
/// Drives a per-frame callback with <see cref="TopLevel.RequestAnimationFrame"/> (on the UI thread, before
/// layout and render) and records two cadences: UI frame ticks, and composition batches the render thread
/// finished rendering (closest the spike gets to presented frames without PresentMon).
/// </summary>
public sealed class FrameClock
{
    private readonly TopLevel _top;
    private readonly Compositor? _compositor;
    private readonly List<double> _ticks = [];
    private readonly List<long> _rendered = [];
    private Action<double>? _onFrame;
    private bool _running;
    private long _last;

    public FrameClock(TopLevel top)
    {
        _top = top;
        _compositor = ElementComposition.GetElementVisual(top)?.Compositor;
    }

    /// <summary>Intervals between UI frame ticks, in ms.</summary>
    public IReadOnlyList<double> TickIntervals => _ticks;

    /// <summary>Intervals between render completions, in ms.</summary>
    public IReadOnlyList<double> RenderIntervals
    {
        get
        {
            lock (_rendered)
            {
                return _rendered.Order().Zip(_rendered.Order().Skip(1), (a, b) => Stats.Ms(a, b)).Where(i => i > 0.05).ToList();
            }
        }
    }

    /// <summary>Waits for the next frame, or 2 s if no frame comes (an occluded or minimized window).</summary>
    public static async Task NextFrame(TopLevel top)
    {
        var done = new TaskCompletionSource();
        top.RequestAnimationFrame(_ => done.TrySetResult());
        try
        {
            await done.Task.WaitAsync(TimeSpan.FromSeconds(2));
        }
        catch (TimeoutException)
        {
            // Go on; the measurements around it show the gap.
        }
    }

    /// <summary>Waits for a frame and then for that frame's composition batch to be rendered.</summary>
    public static async Task Rendered(TopLevel top)
    {
        await NextFrame(top);
        var compositor = ElementComposition.GetElementVisual(top)?.Compositor;
        if (compositor is not null)
        {
            try
            {
                await compositor.RequestCompositionBatchCommitAsync().Rendered.WaitAsync(TimeSpan.FromSeconds(1));
            }
            catch (TimeoutException)
            {
                // Occluded or minimized windows may not render; the caller goes on.
            }
        }
    }

    public static async Task Settle(TopLevel top, int frames)
    {
        for (var i = 0; i < frames; i++)
        {
            await NextFrame(top);
        }
    }

    /// <param name="onFrame">Called every frame with the seconds since the previous frame.</param>
    public void Start(Action<double>? onFrame)
    {
        _onFrame = onFrame;
        _running = true;
        _last = 0;
        _top.RequestAnimationFrame(Tick);
    }

    public void Stop() => _running = false;

    private void Tick(TimeSpan time)
    {
        if (!_running)
        {
            return;
        }

        var now = Stopwatch.GetTimestamp();
        var seconds = _last == 0 ? 0 : Stats.Ms(_last, now) / 1000.0;
        if (_last != 0)
        {
            _ticks.Add(seconds * 1000.0);
        }

        _last = now;
        _onFrame?.Invoke(seconds);
        _compositor?.RequestCompositionBatchCommitAsync().Rendered.ContinueWith(
            _ =>
            {
                lock (_rendered)
                {
                    _rendered.Add(Stopwatch.GetTimestamp());
                }
            },
            CancellationToken.None,
            TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default);
        _top.RequestAnimationFrame(Tick);
    }
}
