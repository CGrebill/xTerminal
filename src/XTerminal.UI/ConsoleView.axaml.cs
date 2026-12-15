using System.Collections.ObjectModel;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using XTerminal.Core.Engine;
using XTerminal.Core.Language;
using XTerminal.Extensibility;

namespace XTerminal.UI;

/// <summary>The Console (architecture §6.1). Every keystroke interprets the line against the session and shows the
/// strip; Enter starts the top candidate as a session block, or adds a notice when the line doesn't run.</summary>
public sealed partial class ConsoleView : UserControl
{
    private readonly ICommandLanguage _language;
    private readonly ISession _session;
    private int _refreshPosted;

    /// <summary>Creates a Console over a session.</summary>
    /// <param name="language">The command language.</param>
    /// <param name="session">The session: Here, its caches and its blocks.</param>
    public ConsoleView(ICommandLanguage language, ISession session)
    {
        ArgumentNullException.ThrowIfNull(language);
        ArgumentNullException.ThrowIfNull(session);
        _language = language;
        _session = session;
        InitializeComponent();
        BlockList.ItemsSource = Blocks;
        ShowHere();
        // TextChanging, not TextChanged: Avalonia raises TextChanging synchronously once Text holds the new value, but
        // posts TextChanged to the dispatcher, which would leave the strip one keystroke behind until the next job runs.
        Input.TextChanging += (_, _) => Interpret();
        Input.AddHandler(KeyDownEvent, OnInputKeyDown, RoutingStrategies.Tunnel);
        // Raised on the session's threads: read the line again on the UI thread, once per burst.
        session.HereChanged += (_, _) => PostRefresh();
        session.CachesChanged += (_, _) => PostRefresh();
        Interpret();
    }

    /// <summary>What the Console shows, oldest first: <see cref="BlockViewModel"/>s and <see cref="NoticeBlock"/>s.</summary>
    public ObservableCollection<object> Blocks { get; } = [];

    /// <summary>The session behind the Console.</summary>
    public ISession Session => _session;

    /// <summary>The interpretation of the current line.</summary>
    public Interpretation? Current { get; private set; }

    /// <summary>The input line.</summary>
    public TextBox InputBox => Input;

    /// <summary>The strip's text.</summary>
    public string StripText => Strip.Text ?? string.Empty;

    /// <summary>The Here chip's text.</summary>
    public string HereText => Here.Text ?? string.Empty;

    /// <summary>Puts the caret in the input line.</summary>
    public void FocusInput() => Input.Focus();

    private void Interpret()
    {
        // Synchronous on the keystroke: the context is a snapshot of the session and its caches, which never block (§4.2).
        Current = _language.Interpret(Input.Text ?? string.Empty, _session.CreateParseContext());
        Strip.Text = string.Join('\n', Current.Strip);
    }

    private void ShowHere() => Here.Text = _session.Here + " ›";

    private void PostRefresh()
    {
        if (Interlocked.Exchange(ref _refreshPosted, 1) == 0)
        {
            Dispatcher.UIThread.Post(Refresh, DispatcherPriority.Background);
        }
    }

    private void Refresh()
    {
        Volatile.Write(ref _refreshPosted, 0);
        ShowHere();
        Interpret();
    }

    private void OnInputKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key is not (Key.Enter or Key.Return) || e.KeyModifiers != KeyModifiers.None)
        {
            return;
        }

        e.Handled = true;
        string line = Input.Text ?? string.Empty;
        // Read the line again first: a refresh posted when a listing landed runs below input, so Current may still be
        // the reading against the older cache, and the strip the user acts on must match what runs.
        Interpret();
        if (string.IsNullOrWhiteSpace(line) || Current is null)
        {
            return;
        }

        Blocks.Add(Enter(line, Current));
        Input.Text = string.Empty;
        Dispatcher.UIThread.Post(BlockScroller.ScrollToEnd, DispatcherPriority.Background);
    }

    /// <summary>Runs the line when Enter runs it; otherwise says why not.</summary>
    private object Enter(string line, Interpretation interpretation)
    {
        if (interpretation.Enter == EnterAction.Run && interpretation.Top is { } top)
        {
            try
            {
                return new BlockViewModel(_session.Start(top, line, Invoker.User));
            }
            catch (BindException e)
            {
                return NoticeBlock.NotBound(line, interpretation, e.Diagnostics);
            }
        }

        return NoticeBlock.From(line, interpretation, _session.CreateParseContext().Registry);
    }
}
