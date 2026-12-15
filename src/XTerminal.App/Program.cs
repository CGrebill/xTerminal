using System.Reflection;
using Avalonia;
using Avalonia.Controls;

namespace XTerminal.App;

/// <summary>The entry point: command-line flags, then the Avalonia desktop app.</summary>
internal static class Program
{
    private static readonly string Usage = """
        Usage: xTerminal [--version | --startup-probe] [--safe-mode] [--data <folder>]
          --version        print the version and exit
          --startup-probe  start, render the first frame, print startup time (ms) and working set (MB), and exit
          --safe-mode      start without plugins, the saved layout or the assistant (nothing to skip yet in M0)
          --data <folder>  keep xTerminal's data (the undo journal) in <folder>; a relative path is taken from the
                           current folder. Default: data next to app in an installed xTerminal, otherwise
                           artifacts/devdata in the repository (a development build)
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
        string? data = null;
        for (int i = 0; i < args.Length; i++)
        {
            string arg = args[i];
            switch (arg)
            {
                case "--data":
                    // OP-14: a data folder of its own, e.g. for a second xTerminal or a test run.
                    if (i + 1 >= args.Length || args[i + 1].StartsWith("--", StringComparison.Ordinal))
                    {
                        Console.Error.WriteLine("--data needs a folder.");
                        Console.Error.WriteLine(Usage);
                        return 2;
                    }

                    data = args[++i];
                    break;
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

        if (DataLocation.Resolve(data, out string? error) is not { } dataFolder)
        {
            Console.Error.WriteLine(error);
            return 2;
        }

        if (probe)
        {
            StartupProbe.StartWatchdog();
        }

        return BuildAvaloniaApp(probe, dataFolder).StartWithClassicDesktopLifetime(args, ShutdownMode.OnMainWindowClose);
    }

    /// <summary>The Avalonia app. The parameterless overload is the one Avalonia's tooling looks for.</summary>
    public static AppBuilder BuildAvaloniaApp() => BuildAvaloniaApp(startupProbe: false, DataLocation.Default(AppContext.BaseDirectory));

    private static AppBuilder BuildAvaloniaApp(bool startupProbe, string dataFolder) =>
        AppBuilder.Configure(() => new XTerminalApplication(startupProbe, dataFolder))
            .UsePlatformDetect()
            .WithInterFont()
            .LogToTrace();
}
