using System.Collections.ObjectModel;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using XTerminal.Core.Engine;
using XTerminal.Core.Language;
using XTerminal.Extensibility;
using XTerminal.UI.Views;

namespace XTerminal.UI;

/// <summary>One choice in the minimal chooser.</summary>
/// <param name="Candidate">The reading.</param>
/// <param name="Text">Its explicit form in default words.</param>
/// <param name="Note">Its safety, and "needs more" when it can't run as it is.</param>
public sealed record ChoiceView(Candidate Candidate, string Text, string Note);

/// <summary>The Console (architecture §6.1). Every keystroke interprets the line against the session and shows the
/// strip; Enter starts the top candidate as a session block (a Destructive one stops at its inline confirmation), opens
/// the chooser, or adds a notice when the line doesn't run.</summary>
public sealed partial class ConsoleView : UserControl
{
    private readonly ICommandLanguage _language;
    private readonly ISession _session;
    private readonly ICommandRunner? _runner;
    private readonly TimeProvider _clock;
    private readonly ItemTypeRegistry _itemTypes;
    private int _refreshPosted;
    private string? _chooserLine;
    private BlockViewModel? _startedFromInput;

    /// <summary>Creates a Console over a session.</summary>
    /// <param name="language">The command language.</param>
    /// <param name="session">The session: Here, its caches and its blocks.</param>
    /// <param name="runner">The runner, for a Previewed block's <b>Run it</b>; without one the button doesn't show.</param>
    /// <param name="clock">The clock for the prompts' guard time; the system's by default.</param>
    /// <param name="itemTypes">The host's item types (§3.10): the tables' columns and the items' default actions. Without
    /// them, tables show schema columns and no item has a default action.</param>
    public ConsoleView(ICommandLanguage language, ISession session, ICommandRunner? runner = null, TimeProvider? clock = null,
        ItemTypeRegistry? itemTypes = null)
    {
        ArgumentNullException.ThrowIfNull(language);
        ArgumentNullException.ThrowIfNull(session);
        _language = language;
        _session = session;
        _runner = runner;
        _clock = clock ?? TimeProvider.System;
        _itemTypes = itemTypes ?? new ItemTypeRegistry();
        InitializeComponent();
        BlockList.ItemsSource = Blocks;
        Chooser.ItemsSource = Choices;
        ShowHere();
        // TextChanging, not TextChanged: Avalonia raises TextChanging synchronously once Text holds the new value, but
        // posts TextChanged to the dispatcher, which would leave the strip one keystroke behind until the next job runs.
        Input.TextChanging += (_, _) => OnTextChanging();
        Input.AddHandler(KeyDownEvent, OnInputKeyDown, RoutingStrategies.Tunnel);
        // The prompts and Run it: their buttons and keys, wherever their block is.
        BlockList.AddHandler(Button.ClickEvent, OnBlockButtonClick);
        BlockList.AddHandler(KeyDownEvent, OnBlockKeyDown, RoutingStrategies.Tunnel);
        // Default actions (§3.10): double-click or Enter on a row, Ctrl+click or Ctrl+Enter on a link.
        BlockList.AddHandler(ItemAction.RequestedEvent, OnItemAction);
        // Raised on the session's threads: read the line again on the UI thread, once per burst.
        session.HereChanged += (_, _) => PostRefresh();
        session.CachesChanged += (_, _) => PostRefresh();
        Interpret();
    }

    /// <summary>What the Console shows, oldest first: <see cref="BlockViewModel"/>s and <see cref="NoticeBlock"/>s.</summary>
    public ObservableCollection<object> Blocks { get; } = [];

    /// <summary>The chooser's choices while it is open; empty otherwise.</summary>
    public ObservableCollection<ChoiceView> Choices { get; } = [];

    /// <summary>True while the chooser is open.</summary>
    public bool IsChooserOpen => ChooserPanel.IsVisible;

    /// <summary>The chooser's highlighted choice, or -1.</summary>
    public int ChooserIndex => Chooser.SelectedIndex;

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

    /// <summary>Adds a notice from xTerminal at the top of the Console, e.g. about the undo journal (§10.2).</summary>
    /// <param name="notice">The notice.</param>
    public void AddStartupNotice(NoticeBlock notice)
    {
        ArgumentNullException.ThrowIfNull(notice);
        Blocks.Insert(0, notice);
    }

    /// <summary>The control that shows <paramref name="block"/>, once it is laid out; null before.</summary>
    /// <param name="block">A block of this Console.</param>
    public Control? ContainerOf(BlockViewModel block) => BlockList.ContainerFromItem(block);

    private void OnTextChanging()
    {
        if (_chooserLine is not null && !string.Equals(Input.Text ?? string.Empty, _chooserLine, StringComparison.Ordinal))
        {
            CloseChooser();
        }

        Interpret();
    }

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
        if (IsChooserOpen && OnChooserKey(e))
        {
            e.Handled = true;
            return;
        }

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

        if (Current.Enter == EnterAction.Chooser && Current.Choices.Count > 0)
        {
            OpenChooser(line, Current);
            return;
        }

        Add(Enter(line, Current));
    }

    /// <summary>Adds what Enter made, clears the line and scrolls to it.</summary>
    private void Add(object entry)
    {
        Blocks.Add(entry);
        Input.Text = string.Empty;
        Dispatcher.UIThread.Post(BlockScroller.ScrollToEnd, DispatcherPriority.Background);
    }

    /// <summary>Runs the line when Enter runs or confirms it (the runner holds a Destructive block at its
    /// confirmation); otherwise says why not.</summary>
    private object Enter(string line, Interpretation interpretation)
    {
        if (interpretation.Enter is EnterAction.Run or EnterAction.Confirm && interpretation.Top is { } top)
        {
            return Start(top, line, interpretation);
        }

        return NoticeBlock.From(line, interpretation, _session.CreateParseContext().Registry);
    }

    private object Start(Candidate candidate, string line, Interpretation interpretation)
    {
        try
        {
            return Follow(_session.Start(candidate, line, Invoker.User), fromInput: true);
        }
        catch (BindException e)
        {
            return NoticeBlock.NotBound(line, interpretation, e.Diagnostics);
        }
    }

    /// <summary>Wraps a new block. A prompt from the block just started from the input takes the focus (§6.1); others
    /// never take it while the input has it, and their rail shows that they wait.</summary>
    private BlockViewModel Follow(IBlock block, bool fromInput)
    {
        var view = new BlockViewModel(block, _clock, offersRunIt: _runner is not null, _itemTypes);
        if (fromInput)
        {
            _startedFromInput = view;
        }

        view.PromptToggled += (_, _) => OnPromptToggled(view);
        if (view.HasPrompt)
        {
            OnPromptToggled(view);
        }

        return view;
    }

    private void OnPromptToggled(BlockViewModel view)
    {
        if (view.HasPrompt)
        {
            if (ReferenceEquals(view, _startedFromInput))
            {
                // After layout, so the prompt's panel exists.
                Dispatcher.UIThread.Post(() => FocusPrompt(view), DispatcherPriority.Loaded);
            }
        }
        else if (PromptPanelOf(view) is { IsKeyboardFocusWithin: true })
        {
            FocusInput();
        }
    }

    private void FocusPrompt(BlockViewModel view)
    {
        if (view.HasPrompt && ReferenceEquals(view, _startedFromInput) && PromptPanelOf(view) is { } panel)
        {
            panel.Focus();
        }
    }

    /// <summary>The prompt panel of a block's container, or null.</summary>
    private Border? PromptPanelOf(BlockViewModel view) =>
        ContainerOf(view)?.GetVisualDescendants().OfType<Border>().FirstOrDefault(b => b.Name == "PromptPanel");

    private void OnBlockButtonClick(object? sender, RoutedEventArgs e)
    {
        if (e.Source is not Button { DataContext: BlockViewModel view } button)
        {
            return;
        }

        switch (button.Name)
        {
            case "ConfirmButton":
                e.Handled = true;
                view.Confirm();
                break;
            case "CancelButton":
                e.Handled = true;
                view.Cancel();
                break;
            case "RunItButton":
                e.Handled = true;
                RunIt(view);
                break;
        }
    }

    /// <summary>Keys inside a block's prompt: Esc says no; Enter says yes only when the change isn't Destructive, and
    /// never on the Confirm button of a Destructive prompt (§6.1, AQ-82: no bare Enter).</summary>
    private void OnBlockKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Source is not Control { DataContext: BlockViewModel view } source || !view.HasPrompt || e.KeyModifiers != KeyModifiers.None)
        {
            return;
        }

        bool inPrompt = source.Name is "PromptPanel" or "ConfirmButton" or "CancelButton";
        if (!inPrompt)
        {
            return;
        }

        switch (e.Key)
        {
            case Key.Escape:
                e.Handled = true;
                view.Cancel();
                break;
            case Key.Enter or Key.Return or Key.Space when source.Name == "ConfirmButton" && view.IsDestructivePrompt:
                e.Handled = true;
                break;
            case Key.Enter or Key.Return when source.Name == "PromptPanel":
                e.Handled = true;
                if (!view.IsDestructivePrompt)
                {
                    view.Confirm();
                }

                break;
        }
    }

    /// <summary>§6.2 Run it: the previewed command again, in Run mode, started by the user's action.</summary>
    private void RunIt(BlockViewModel view)
    {
        if (_runner is null || !view.CanRunIt)
        {
            return;
        }

        IBlock block = view.Block;
        var invocation = new InvocationInfo(Invoker.Action, block.Command.Descriptor.Provenance, 0, RunMode.Run);
        BlockViewModel started = Follow(_runner.Start(block.Command.WithoutPreview(), _session, invocation), fromInput: true);
        Blocks.Add(started);
        Dispatcher.UIThread.Post(BlockScroller.ScrollToEnd, DispatcherPriority.Background);
    }

    /// <summary>An item's default action (§3.10), run through the language: a new block runs it, started by the user's
    /// action. When Enter wouldn't run the line, it goes into the input instead.</summary>
    private void OnItemAction(object? sender, ItemActionEventArgs e)
    {
        e.Handled = true;
        RunDefaultAction(e.Item);
    }

    /// <summary>Runs an item's default action, as double-click, Enter or Ctrl+click do.</summary>
    /// <param name="item">The item.</param>
    /// <returns>The block it started, or null.</returns>
    public BlockViewModel? RunDefaultAction(object item)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (ItemActions.DefaultFor(item, _itemTypes, _session.CreateParseContext().Registry) is not { } form)
        {
            return null;
        }

        ActionStart start = _session.StartAction(form);
        if (start.Block is { } block)
        {
            BlockViewModel started = Follow(block, fromInput: true);
            Blocks.Add(started);
            Dispatcher.UIThread.Post(BlockScroller.ScrollToEnd, DispatcherPriority.Background);
            return started;
        }

        if (start.Text.Length > 0)
        {
            Input.Text = start.Text;
            Input.CaretIndex = start.Text.Length;
            FocusInput();
        }

        return null;
    }

    private void OpenChooser(string line, Interpretation interpretation)
    {
        Choices.Clear();
        foreach (Candidate choice in interpretation.Choices)
        {
            string note = choice.Runnable ? choice.Safety.ToString() : choice.Safety + " · needs more";
            Choices.Add(new ChoiceView(choice, choice.Text, note));
        }

        ChooserFooter.Text = interpretation.ChooserFooter ?? string.Empty;
        ChooserFooter.IsVisible = interpretation.ChooserFooter is not null;
        _chooserLine = line;
        ChooserPanel.IsVisible = true;
        Chooser.SelectedIndex = 0;
    }

    private void CloseChooser()
    {
        _chooserLine = null;
        ChooserPanel.IsVisible = false;
        Choices.Clear();
    }

    /// <summary>The chooser's keys: Up and Down move, Esc closes it and keeps the line, Enter takes the choice. Other
    /// keys go to the input line; a change to the line closes the chooser.</summary>
    private bool OnChooserKey(KeyEventArgs e)
    {
        if (e.KeyModifiers != KeyModifiers.None)
        {
            return false;
        }

        switch (e.Key)
        {
            case Key.Up:
                Chooser.SelectedIndex = Math.Max(0, Chooser.SelectedIndex - 1);
                return true;
            case Key.Down:
                Chooser.SelectedIndex = Math.Min(Choices.Count - 1, Chooser.SelectedIndex + 1);
                return true;
            case Key.Escape:
                CloseChooser();
                return true;
            case Key.Enter or Key.Return:
                Choose(Chooser.SelectedIndex);
                return true;
            default:
                return false;
        }
    }

    /// <summary>Takes a choice: a runnable one starts as a block; one that needs more goes into the input line.</summary>
    private void Choose(int index)
    {
        if (index < 0 || index >= Choices.Count || _chooserLine is not { } line)
        {
            return;
        }

        ChoiceView choice = Choices[index];
        CloseChooser();
        if (choice.Candidate.Runnable)
        {
            Interpretation interpretation = Current ?? _language.Interpret(line, _session.CreateParseContext());
            Add(Start(choice.Candidate, line, interpretation));
        }
        else
        {
            Input.Text = choice.Text;
            Input.CaretIndex = choice.Text.Length;
        }
    }
}
