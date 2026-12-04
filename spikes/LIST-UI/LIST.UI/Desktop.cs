using System.Diagnostics;
using System.Globalization;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using XTerminal.Spikes.List.Measure;
using XTerminal.Spikes.List.Model;
using XTerminal.Spikes.List.Ui;

namespace XTerminal.Spikes.List;

/// <summary>The desktop (real window, GPU) modes: bench, startup and show.</summary>
public static class Desktop
{
    private static int _exitCode;

    /// <summary>The composition modes the spike can request, without fallback, so the mode that runs is the one asked for.</summary>
    public static Win32PlatformOptions PlatformOptions(string composition) => composition switch
    {
        "lowlatency" => new Win32PlatformOptions { CompositionMode = [Win32CompositionMode.LowLatencyDxgiSwapChain] },
        "winui" => new Win32PlatformOptions { CompositionMode = [Win32CompositionMode.WinUIComposition] },
        "winui-swapchain" => new Win32PlatformOptions { CompositionMode = [Win32CompositionMode.WinUIComposition], UseCompositionSwapChain = true },
        "directcomposition" => new Win32PlatformOptions { CompositionMode = [Win32CompositionMode.DirectComposition] },
        "redirection" => new Win32PlatformOptions { CompositionMode = [Win32CompositionMode.RedirectionSurface] },
        "default" => new Win32PlatformOptions(),
        _ => throw new ArgumentException($"Unknown --composition '{composition}'."),
    };

    public static int Run(Args args)
    {
        var composition = args.Get("composition", OperatingSystem.IsWindows() ? "lowlatency" : "default");
        SpikeApp.CreateWindow = () => CreateWindow(args);
        AppBuilder.Configure<SpikeApp>()
            .UsePlatformDetect()
            .With(PlatformOptions(composition))
            .WithInterFont()
            .StartWithClassicDesktopLifetime(args.Raw, ShutdownMode.OnMainWindowClose);
        return _exitCode;
    }

    /// <summary>Applies a window mode: opaque (Performance), or see-through with a tint (Glass).</summary>
    public static void ApplyWindowMode(Window window, ConsoleView console, string mode)
    {
        if (mode == "opaque")
        {
            window.TransparencyLevelHint = [WindowTransparencyLevel.None];
            window.Background = Look.OpaqueSurface;
            console.Background = null;
            return;
        }

        window.TransparencyLevelHint = mode == "mica"
            ? [WindowTransparencyLevel.Mica, WindowTransparencyLevel.AcrylicBlur, WindowTransparencyLevel.Blur, WindowTransparencyLevel.Transparent]
            : [WindowTransparencyLevel.AcrylicBlur, WindowTransparencyLevel.Blur, WindowTransparencyLevel.Transparent];
        window.Background = Brushes.Transparent;
        console.Background = Look.GlassTint;
    }

    /// <summary>--text inline|segments|region decides how the flooded block's text sits in the list.</summary>
    public static ConsoleView CreateConsole(Args args) => args.Get("text", "segments") switch
    {
        "region" => new ConsoleView(args.Count("region-lines", 30)),
        "segments" => new ConsoleView(0, args.Count("segment-lines", 500)),
        "inline" => new ConsoleView(0),
        var other => throw new ArgumentException($"Unknown --text '{other}'."),
    };

    private static Window CreateWindow(Args args)
    {
        var console = CreateConsole(args);
        var window = new Window { Title = "xTerminal spike LIST", Width = 1280, Height = 800, Content = console };
        ApplyWindowMode(window, console, args.Get("window", "opaque"));
        switch (args.Command)
        {
            case "startup":
                window.Opened += (_, _) => Dispatcher.UIThread.Post(async () => await StartupAsync(window, console));
                break;
            case "bench":
                window.Opened += (_, _) => Dispatcher.UIThread.Post(async () => await BenchAsync(window, console, args));
                break;
            default:
                SetUpShow(window, console, args);
                break;
        }

        return window;
    }

    private static async Task StartupAsync(Window window, ConsoleView console)
    {
        console.Input.Focus();
        await FrameClock.Rendered(window);
        using (var self = Process.GetCurrentProcess())
        {
            var sinceStart = (DateTime.Now - self.StartTime).TotalMilliseconds;
            Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"READY {sinceStart:F1}"));
        }

        await Task.Delay(3000);
        var idle = Memory.Take(collectFirst: false);
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"IDLE {idle.WorkingSet} {idle.PrivateBytes} {idle.ManagedHeap}"));
        window.Close();
    }

    private static async Task BenchAsync(Window window, ConsoleView console, Args args)
    {
        var output = args.Get("out", "LIST-bench.md");
        try
        {
            var (markdown, values) = await DesktopBench.RunAsync(window, console, args);
            await File.WriteAllTextAsync(output, markdown);
            await File.WriteAllLinesAsync(output + ".kv", values.Select(p => $"{p.Key}={p.Value}"));
        }
        catch (Exception ex)
        {
            _exitCode = 1;
            await Console.Error.WriteLineAsync(ex.ToString());
            await File.WriteAllTextAsync(output, $"Bench failed:\n\n```\n{ex}\n```\n");
        }
        finally
        {
            window.Close();
        }
    }

    private static void SetUpShow(Window window, ConsoleView console, Args args)
    {
        foreach (var block in BlockFactory.CreateHistory(args.Count("blocks", 500)))
        {
            console.Blocks.Add(block);
        }

        var modes = new[] { "opaque", "acrylic", "mica" };
        var mode = Array.IndexOf(modes, args.Get("window", "opaque"));
        FloodDriver? flood = null;
        FrameClock? clock = null;
        object? savedContent = null;
        void UpdateTitle() => window.Title = $"spike LIST - {modes[mode]} (actual {window.ActualTransparencyLevel}) - F1 mode, F2 blur panel, F3 flood, F4 200k table";
        window.Opened += (_, _) => UpdateTitle();
        window.AddHandler(InputElement.KeyDownEvent, (_, e) =>
        {
            switch (e.Key)
            {
                case Key.F1:
                    mode = (mode + 1) % modes.Length;
                    ApplyWindowMode(window, console, modes[mode]);
                    Dispatcher.UIThread.Post(UpdateTitle, DispatcherPriority.Background);
                    break;
                case Key.F2:
                    console.Overlay.IsVisible = !console.Overlay.IsVisible;
                    break;
                case Key.F3 when flood is null:
                    flood = new FloodDriver(console, args.Real("flood-mbps", 50) * 1024 * 1024, args.Count("cap-mb", 64) * 1024L * 1024, follow: true);
                    clock = new FrameClock(window);
                    flood.Start();
                    clock.Start(_ => flood.Drain());
                    break;
                case Key.F3:
                    clock!.Stop();
                    flood.Dispose();
                    flood = null;
                    break;
                case Key.F4:
                    if (savedContent is null)
                    {
                        savedContent = window.Content;
                        window.Content = new BigTableView(BlockFactory.CreateRows(args.Count("table-rows", 200_000), 11));
                    }
                    else
                    {
                        window.Content = savedContent;
                        savedContent = null;
                    }

                    break;
                default:
                    return;
            }

            e.Handled = true;
        }, Avalonia.Interactivity.RoutingStrategies.Tunnel);
    }
}

/// <summary>The spike's Avalonia application: Fluent, dark.</summary>
public sealed class SpikeApp : Application
{
    public static Func<Window>? CreateWindow { get; set; }

    public override void Initialize()
    {
        Styles.Add(new FluentTheme());
        RequestedThemeVariant = ThemeVariant.Dark;
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop && CreateWindow is not null)
        {
            desktop.MainWindow = CreateWindow();
        }

        base.OnFrameworkInitializationCompleted();
    }
}
