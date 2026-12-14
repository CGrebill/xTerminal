using System.Reflection;
using Avalonia;
using Avalonia.Controls;

namespace XTerminal.App;

/// <summary>The entry point: command-line flags, then the Avalonia desktop app.</summary>
internal static class Program
{
    private static readonly string Usage = """
        Usage: xTerminal [--version | --startup-probe] [--safe-mode]
          --version        print the version and exit
          --startup-probe  start, render the first frame, print startup time (ms) and working set (MB), and exit
          --safe-mode      start without plugins, the saved layout or the assistant (nothing to skip yet in M0)
        """;

    /// <summary>The version, as built.</summary>
    public static string Version =>
        typeof(Program).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
        ?? typeof(Program).Assembly.GetName().Version?.ToString()
        ?? "unknown";

    [STAThread]
    public static int Main(string[] args)
    {
        bool probe = false;
        foreach (string arg in args)
        {
            switch (arg)
            {
                case "--version":
                    Console.WriteLine($"xTerminal {Version}");
                    return 0;
                case "--startup-probe":
                    probe = true;
                    break;
                case "--safe-mode":
                    // Architecture §10.9: skip plugins, the saved layout and the assistant. The walking skeleton
                    // has none of them, so it is accepted and changes nothing yet. The installer's
                    // "xTerminal (safe mode)" Start menu entry passes it (§10.8).
                    break;
                default:
                    Console.Error.WriteLine($"Unknown option '{arg}'.");
                    Console.Error.WriteLine(Usage);
                    return 2;
            }
        }

        if (probe)
        {
            StartupProbe.StartWatchdog();
        }

        return BuildAvaloniaApp(probe).StartWithClassicDesktopLifetime(args, ShutdownMode.OnMainWindowClose);
    }

    /// <summary>The Avalonia app. The parameterless overload is the one Avalonia's tooling looks for.</summary>
    public static AppBuilder BuildAvaloniaApp() => BuildAvaloniaApp(startupProbe: false);

    private static AppBuilder BuildAvaloniaApp(bool startupProbe) =>
        AppBuilder.Configure(() => new XTerminalApplication(startupProbe))
            .UsePlatformDetect()
            .WithInterFont()
            .LogToTrace();
}
