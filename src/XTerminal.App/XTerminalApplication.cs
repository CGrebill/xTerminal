using System.Collections;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Styling;
using XTerminal.Core.Engine;
using XTerminal.Extensibility;
using XTerminal.Modules.Core;
using XTerminal.Modules.Files;
using XTerminal.UI;
using XTerminal.UI.Theme;

namespace XTerminal.App;

/// <summary>The Avalonia application: the theme, and the main window wired to its services. This is the
/// composition root (architecture §2.3 rule 3, §2.4).</summary>
/// <param name="startupProbe">True to measure the first frame and exit (<c>--startup-probe</c>).</param>
internal sealed class XTerminalApplication(bool startupProbe) : Application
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
            CommandHost host = CommandHost.CreateBuilder()
                .UseFileQueries(new PhysicalFileQueries())
                .UseHome(home)
                .UseEnvironment(ProcessEnvironment())
                .AddModule(new CoreModule(), Provenance.Core)
                .AddModule(new FilesModule())
                .Build();

            // One Console, named after Home's folder, with Here = Home (AQ-55, first run). Restoring the last
            // session comes later in M1.
            ISession session = host.CreateSession(FolderName(host.Home), host.Home);
            var console = new ConsoleView(host.Language, session);
            var window = new MainWindow(console);
            desktop.MainWindow = window;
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
