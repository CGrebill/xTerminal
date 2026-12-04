using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Styling;
using XTerminal.Core.Language;
using XTerminal.UI;
using XTerminal.UI.Demo;
using XTerminal.UI.Theme;

namespace XTerminal.App;

/// <summary>The Avalonia application: the theme, and the main window wired to its services. This is the
/// composition root (architecture §2.3 rule 3).</summary>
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
            // The walking skeleton interprets lines against the demo registry; M1 wires the real modules and
            // session here.
            var console = new ConsoleView(new CommandLanguage(), DemoConsole.CreateContext());
            var window = new MainWindow(console);
            desktop.MainWindow = window;
            if (startupProbe)
            {
                StartupProbe.Attach(window, desktop);
            }
        }

        base.OnFrameworkInitializationCompleted();
    }
}
