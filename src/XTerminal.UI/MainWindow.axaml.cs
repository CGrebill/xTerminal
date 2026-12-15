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
        // Closing with running blocks asks first (§5.5); the system shutting down doesn't wait for an answer.
        Closing += (_, e) =>
        {
            if (e.CloseReason != WindowCloseReason.OSShutdown && console.AskBeforeQuit(this))
            {
                e.Cancel = true;
            }
        };
    }

    /// <summary>The Console the window shows.</summary>
    public ConsoleView Console { get; }
}
