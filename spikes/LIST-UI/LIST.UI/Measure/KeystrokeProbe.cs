using System.Collections.Concurrent;
using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Rendering.Composition;
using Avalonia.Threading;

namespace XTerminal.Spikes.List.Measure;

/// <summary>Sends one character to the input box from a background thread.</summary>
public interface IKeyInjector
{
    string Name { get; }

    /// <summary>False when the keystroke must not be sent now (for SendInput: the window is not in the foreground).</summary>
    bool CanInject();

    void Inject(char c);
}

/// <summary>Result of one keystroke run.</summary>
public sealed record KeystrokeResult(List<double> ToRender, List<double> ToHandler, int Sent, int Skipped, int NoRender, string Injector);

/// <summary>
/// Keystroke-to-render latency. A background thread timestamps each keystroke just before sending it (so time
/// queued behind UI work counts), the input box's TextInput handler matches it (FIFO) and asks for the next
/// composition batch, and the end time is taken when the render thread has rendered that batch. This is
/// "input to render complete", not keystroke-to-photon: display scan-out and DWM composition are not included.
/// </summary>
public sealed class KeystrokeProbe
{
    private const string _sample = "Navigate src Copy notes.txt ToHere Find \"TODO\" Status Build Test ";

    private readonly TextBox _box;
    private readonly Compositor? _compositor;
    private readonly ConcurrentQueue<long> _pending = new();
    private readonly List<double> _toRender = [];
    private readonly List<double> _toHandler = [];

    public KeystrokeProbe(TextBox box, TopLevel top)
    {
        _box = box;
        _compositor = ElementComposition.GetElementVisual(top)?.Compositor;
        box.AddHandler(InputElement.TextInputEvent, OnTextInput, RoutingStrategies.Bubble, handledEventsToo: true);
    }

    /// <summary>Sends <paramref name="count"/> keystrokes at a fixed interval (Stopwatch-paced) and waits for their frames.</summary>
    public async Task<KeystrokeResult> RunAsync(IKeyInjector injector, int count, double intervalMs)
    {
        lock (_toRender)
        {
            _toRender.Clear();
            _toHandler.Clear();
        }

        _pending.Clear();
        var (sent, skipped) = await Task.Run(() =>
        {
            int sent = 0, skipped = 0;
            var clock = Stopwatch.StartNew();
            for (var i = 0; i < count; i++)
            {
                var due = i * intervalMs;
                while (clock.Elapsed.TotalMilliseconds < due)
                {
                    Thread.Sleep(clock.Elapsed.TotalMilliseconds < due - 2 ? 1 : 0);
                }

                if (i % 40 == 39)
                {
                    // Every 40th slot clears the box instead of typing (not measured).
                    Dispatcher.UIThread.Post(() => _box.Clear(), DispatcherPriority.Input);
                    continue;
                }

                if (!injector.CanInject())
                {
                    skipped++;
                    continue;
                }

                _pending.Enqueue(Stopwatch.GetTimestamp());
                injector.Inject(_sample[i % _sample.Length]);
                sent++;
            }

            return (sent, skipped);
        });

        var wait = Stopwatch.StartNew();
        while (wait.ElapsedMilliseconds < 2000)
        {
            lock (_toRender)
            {
                if (_toRender.Count >= sent)
                {
                    break;
                }
            }

            await Task.Delay(20);
        }

        lock (_toRender)
        {
            return new KeystrokeResult([.. _toRender], [.. _toHandler], sent, skipped, sent - _toRender.Count, injector.Name);
        }
    }

    private void OnTextInput(object? sender, TextInputEventArgs e)
    {
        if (!_pending.TryDequeue(out var sentAt))
        {
            return;
        }

        var handled = Stopwatch.GetTimestamp();
        lock (_toRender)
        {
            _toHandler.Add(Stats.Ms(sentAt, handled));
        }

        if (_compositor is null)
        {
            return;
        }

        _compositor.RequestCompositionBatchCommitAsync().Rendered.ContinueWith(
            _ =>
            {
                var rendered = Stopwatch.GetTimestamp();
                lock (_toRender)
                {
                    _toRender.Add(Stats.Ms(sentAt, rendered));
                }
            },
            CancellationToken.None,
            TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default);
    }
}
