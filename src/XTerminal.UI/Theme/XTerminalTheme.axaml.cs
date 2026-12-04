using Avalonia.Markup.Xaml;
using Avalonia.Styling;

namespace XTerminal.UI.Theme;

/// <summary>The dark theme: Fluent with the xTerminal tokens (architecture §6.7). The App and the headless tests
/// add it to <c>Application.Styles</c>.</summary>
public sealed class XTerminalTheme : Styles
{
    /// <summary>Loads the theme.</summary>
    public XTerminalTheme() => AvaloniaXamlLoader.Load(this);
}
