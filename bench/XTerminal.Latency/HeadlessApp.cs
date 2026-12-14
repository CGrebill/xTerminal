using Avalonia;
using Avalonia.Headless;
using Avalonia.Styling;
using XTerminal.UI.Theme;

namespace XTerminal.Latency;

/// <summary>The headless app the keystroke measurement runs in: the real theme and fonts, Skia rendering into an
/// in-memory frame (no GPU, no window system), like the UI tests.</summary>
public sealed class HeadlessApp : Application
{
    /// <summary>The Avalonia app; <c>HeadlessUnitTestSession</c> looks for this method.</summary>
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<HeadlessApp>()
            .UseSkia()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false })
            .WithInterFont();

    /// <inheritdoc/>
    public override void Initialize()
    {
        RequestedThemeVariant = ThemeVariant.Dark;
        Styles.Add(new XTerminalTheme());
    }
}
