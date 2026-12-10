using Avalonia.Media;

namespace XTerminal.Spikes.List.Ui;

/// <summary>The few visual constants the spike needs (no theme system).</summary>
public static class Look
{
    public const double FontSize = 13;
    public const double LineHeight = 18;

    public static readonly FontFamily Mono = new("Cascadia Mono, Consolas, DejaVu Sans Mono, monospace");
    public static readonly Typeface MonoFace = new(Mono);
    public static readonly IBrush Text = new SolidColorBrush(Color.Parse("#E6E8EB"));
    public static readonly IBrush Dim = new SolidColorBrush(Color.Parse("#8A9099"));
    public static readonly IBrush Accent = new SolidColorBrush(Color.Parse("#3FC5E8"));
    public static readonly IBrush Failed = new SolidColorBrush(Color.Parse("#F0616D"));
    public static readonly IBrush Ok = new SolidColorBrush(Color.Parse("#5BD08A"));
    public static readonly IBrush BlockBackground = new SolidColorBrush(Color.Parse("#1A1E24"));
    public static readonly IBrush OpaqueSurface = new SolidColorBrush(Color.Parse("#101318"));
    public static readonly IBrush GlassTint = new SolidColorBrush(Color.Parse("#B0101318"));
    public static readonly IBrush OverlayTint = new SolidColorBrush(Color.Parse("#80202630"));
}
