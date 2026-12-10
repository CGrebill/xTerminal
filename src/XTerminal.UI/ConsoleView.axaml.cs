using System.Collections.ObjectModel;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using XTerminal.Core.Language;

namespace XTerminal.UI;

/// <summary>The Console (architecture §6.1), walking-skeleton version. Every keystroke interprets the line through
/// Core's language and shows the strip; Enter appends a block with what would happen. Nothing runs yet (M1).</summary>
public sealed partial class ConsoleView : UserControl
{
    private readonly ICommandLanguage _language;
    private readonly ParseContext _context;

    /// <summary>Creates a Console that interprets lines against a context.</summary>
    /// <param name="language">The command language.</param>
    /// <param name="context">The registry, Vocabulary and Here the lines are read against.</param>
    public ConsoleView(ICommandLanguage language, ParseContext context)
    {
        ArgumentNullException.ThrowIfNull(language);
        ArgumentNullException.ThrowIfNull(context);
        _language = language;
        _context = context;
        InitializeComponent();
        Here.Text = context.Here.Folder + " ›";
        BlockList.ItemsSource = Blocks;
        // TextChanging, not TextChanged: Avalonia raises TextChanging synchronously once Text holds the new value, but
        // posts TextChanged to the dispatcher, which would leave the strip one keystroke behind until the next job runs.
        Input.TextChanging += (_, _) => Interpret();
        Input.AddHandler(KeyDownEvent, OnInputKeyDown, RoutingStrategies.Tunnel);
        Interpret();
    }

    /// <summary>The blocks, oldest first.</summary>
    public ObservableCollection<ConsoleBlock> Blocks { get; } = [];

    /// <summary>The interpretation of the current line.</summary>
    public Interpretation? Current { get; private set; }

    /// <summary>The input line.</summary>
    public TextBox InputBox => Input;

    /// <summary>The strip's text.</summary>
    public string StripText => Strip.Text ?? string.Empty;

    /// <summary>Puts the caret in the input line.</summary>
    public void FocusInput() => Input.Focus();

    private void Interpret()
    {
        Current = _language.Interpret(Input.Text ?? string.Empty, _context);
        Strip.Text = string.Join('\n', Current.Strip);
    }

    private void OnInputKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key is not (Key.Enter or Key.Return) || e.KeyModifiers != KeyModifiers.None)
        {
            return;
        }

        e.Handled = true;
        string line = Input.Text ?? string.Empty;
        if (string.IsNullOrWhiteSpace(line) || Current is null)
        {
            return;
        }

        Blocks.Add(ConsoleBlock.From(Blocks.Count + 1, line, Current, _context.Registry));
        Input.Text = string.Empty;
        Dispatcher.UIThread.Post(BlockScroller.ScrollToEnd, DispatcherPriority.Background);
    }
}
