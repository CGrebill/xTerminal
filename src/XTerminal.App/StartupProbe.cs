using System.Diagnostics;
using System.Globalization;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Rendering.Composition;

namespace XTerminal.App;

/// <summary><c>--startup-probe</c> for the benchmark harness (roadmap M0 exit criterion 5): waits until the main
/// window's first frame is rendered, prints one line to stdout and exits.
/// <c>startup-ms</c> is from the process start to the first rendered frame; <c>working-set-mb</c> is the working
/// set at that moment. On Windows xTerminal.exe is a GUI program, so its stdout is seen only when redirected
/// (the harness does).</summary>
internal static class StartupProbe
{
    private static readonly TimeSpan FrameTimeout = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan Watchdog = TimeSpan.FromSeconds(60);

    /// <summary>Exits with code 3 if the probe hasn't finished in time, so a harness never hangs.</summary>
    public static void StartWatchdog()
    {
        var timer = new Thread(() =>
        {
            Thread.Sleep(Watchdog);
            Console.Error.WriteLine($"startup-probe: no result within {Watchdog.TotalSeconds:F0} s.");
            Environment.Exit(3);
        })
        {
            IsBackground = true,
            Name = "startup-probe watchdog",
        };
        timer.Start();
    }

    /// <summary>Measures the window's first frame, then shuts the app down.</summary>
    /// <param name="window">The main window.</param>
    /// <param name="desktop">The lifetime to shut down.</param>
    public static void Attach(Window window, IClassicDesktopStyleApplicationLifetime desktop)
    {
        window.Opened += async (_, _) =>
        {
            int exitCode = 0;
            try
            {
                await FirstFrameRenderedAsync(window).WaitAsync(FrameTimeout);
                using Process self = Process.GetCurrentProcess();
                double startupMs = (DateTime.Now - self.StartTime).TotalMilliseconds;
                double workingSetMb = self.WorkingSet64 / (1024.0 * 1024.0);
                Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"startup-ms={startupMs:F0} working-set-mb={workingSetMb:F1}"));
            }
            catch (TimeoutException)
            {
                Console.Error.WriteLine($"startup-probe: no frame was rendered within {FrameTimeout.TotalSeconds:F0} s.");
                exitCode = 1;
            }

            desktop.Shutdown(exitCode);
        };
    }

    /// <summary>Waits for the next frame and then for that frame's composition batch to be rendered.</summary>
    private static async Task FirstFrameRenderedAsync(TopLevel top)
    {
        var frame = new TaskCompletionSource();
        top.RequestAnimationFrame(_ => frame.TrySetResult());
        await frame.Task;
        if (ElementComposition.GetElementVisual(top)?.Compositor is { } compositor)
        {
            await compositor.RequestCompositionBatchCommitAsync().Rendered;
        }
    }
}
