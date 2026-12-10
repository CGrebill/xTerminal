using Avalonia.Controls;

namespace XTerminal.UI;

/// <summary>The main window, titled "xTerminal", holding one Console.</summary>
public sealed partial class MainWindow : Window
{
    /// <summary>Creates the window around a Console.</summary>
    /// <param name="console">The Console to show.</param>
    public MainWindow(ConsoleView console)
    {
        ArgumentNullException.ThrowIfNull(console);
        InitializeComponent();
        Console = console;
        Content = console;
        Opened += (_, _) => console.FocusInput();
    }

    /// <summary>The Console the window shows.</summary>
    public ConsoleView Console { get; }
}
