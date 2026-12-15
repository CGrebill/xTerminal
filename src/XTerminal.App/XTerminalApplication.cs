using System.Collections;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Styling;
using Avalonia.Threading;
using XTerminal.Core.Content;
using XTerminal.Core.Data;
using XTerminal.Core.Engine;
using XTerminal.Extensibility;
using XTerminal.Modules.Console;
using XTerminal.Modules.Core;
using XTerminal.Modules.Files;
using XTerminal.Platform.Windows;
using XTerminal.UI;
using XTerminal.UI.Theme;

namespace XTerminal.App;

/// <summary>The Avalonia application: the theme, and the main window wired to its services. This is the
/// composition root (architecture §2.3 rule 3, §2.4).</summary>
/// <param name="startupProbe">True to measure the first frame and exit (<c>--startup-probe</c>).</param>
/// <param name="dataFolder">The data folder (<c>--data</c>, or the default): the undo journal lives there.</param>
internal sealed class XTerminalApplication(bool startupProbe, string dataFolder) : Application
{
    public override void Initialize()
    {
        RequestedThemeVariant = ThemeVariant.Dark;
        Styles.Add(new XTerminalTheme());
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            string home = Home();
            CommandHostBuilder builder = CommandHost.CreateBuilder()
                .UseFileQueries(new PhysicalFileQueries())
                .UseFileOperations(new PhysicalFileOperations())
                .UseDataFolder(new DataFolder(dataFolder))
                .UseHome(home)
                .UseEnvironment(ProcessEnvironment())
                .AddModule(new CoreModule(), Provenance.Core)
                .AddModule(new ConsoleModule(), Provenance.Core)
                .AddModule(new FilesModule());
            WindowsProcessLauncher? launcher = null;
            if (OperatingSystem.IsWindows())
            {
                // The real Recycle Bin, the Windows explanations, the shell's default apps, the known folders and the
                // system's ANSI code page (§2.5, §7.7). Elsewhere (the Linux startup probe) Core's defaults stay: no Recycle
                // Bin, so a delete asks first and is permanent; Open says opening isn't available; the known folders are
                // under Home; the ANSI code page is the culture's.
                builder.UseRecycleBin(new WindowsRecycleBin())
                    .UseFileErrorExplainer(new WindowsFileErrorExplainer())
                    .UseShellOpen(new WindowsShellOpen())
                    .UseKnownFolders(new WindowsKnownFolders())
                    .UseTextCodec(new TextFileCodec(WindowsCodePages.Ansi));

                // Programs run captured, each in a job of its own (build plan 7.4). Elsewhere there is no launcher, so
                // Run says running programs isn't available.
                launcher = new WindowsProcessLauncher();
                builder.UseProcessLauncher(launcher);
            }

            CommandHost host = builder.Build();
            desktop.Exit += (_, _) => host.Dispose();

            // One Console, named after Home's folder, with Here = Home (AQ-55, first run). Restoring the last
            // session comes later in M1.
            ISession session = host.CreateSession(FolderName(host.Home), host.Home);
            var console = new ConsoleView(host.Language, session, host.Runner, itemTypes: host.ItemTypes);
            var window = new MainWindow(console);
            desktop.MainWindow = window;

            // A journal it couldn't use (newer, unreadable, in use by another xTerminal) is the Console's first notice
            // (§10.2). The journal loads in the background; the window doesn't wait for it.
            _ = host.Journal.Ready.ContinueWith(
                _ =>
                {
                    if (host.Journal.Notice is { } notice)
                    {
                        Dispatcher.UIThread.Post(() => console.AddStartupNotice(NoticeBlock.Startup("Undo journal", notice)));
                    }
                },
                CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);

            // Without the bridge, Stop still works through the job, but can't send Ctrl+C first (build plan 7.4).
            if (launcher is { Bridge.IsAvailable: false })
            {
                console.AddStartupNotice(NoticeBlock.Startup(
                    "Stop",
                    "xterminal-bridge.exe is missing, so Stop ends programs at once instead of sending Ctrl+C"));
            }
            if (startupProbe)
            {
                StartupProbe.Attach(window, desktop);
            }
        }

        base.OnFrameworkInitializationCompleted();
    }

    /// <summary>The user's home folder. xTerminal is a Windows app and reads Windows paths; elsewhere (the Linux
    /// development container's startup probe) it opens on a Windows-shaped Home that doesn't exist there, so the
    /// window starts and commands report the folder as missing.</summary>
    private static string Home() => OperatingSystem.IsWindows()
        ? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)
        : $@"C:\Users\{Environment.UserName}";

    /// <summary>The process environment. Windows names are case-insensitive; when two names differ only in case
    /// (possible off Windows), the last one read wins.</summary>
    private static Dictionary<string, string> ProcessEnvironment()
    {
        var environment = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (DictionaryEntry entry in Environment.GetEnvironmentVariables())
        {
            if (entry.Key is string name && entry.Value is string value)
            {
                environment[name] = value;
            }
        }

        return environment;
    }

    /// <summary>The last segment of a Windows path (<c>demo</c> for <c>C:\Users\demo</c>; <c>C:</c> for a root).</summary>
    private static string FolderName(string path)
    {
        string trimmed = path.TrimEnd('\\');
        int last = trimmed.LastIndexOf('\\');
        return last < 0 ? trimmed : trimmed[(last + 1)..];
    }
}
