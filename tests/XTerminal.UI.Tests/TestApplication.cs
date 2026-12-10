using Avalonia;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Styling;
using XTerminal.UI.Theme;

[assembly: AvaloniaTestApplication(typeof(XTerminal.UI.Tests.TestApplication))]

namespace XTerminal.UI.Tests;

/// <summary>The headless test app: the real theme and fonts, Skia rendering so frames can be captured.</summary>
public sealed class TestApplication : Application
{
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<TestApplication>()
            .UseSkia()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false })
            .WithInterFont();

    public override void Initialize()
    {
        RequestedThemeVariant = ThemeVariant.Dark;
        Styles.Add(new XTerminalTheme());
    }
}
