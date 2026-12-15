using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace XTerminal.UI.Views;

/// <summary>The input line under a program's block (build plan 7.6). Its data context is the block's
/// <see cref="BlockViewModel"/>. Nothing typed is kept: Enter sends the line, then clears the box and its undo history.
/// Esc, handled by the Console, goes back to the Console's input.</summary>
public sealed partial class InputLine : UserControl
{
    private BlockViewModel? _block;

    /// <summary>Creates the input line.</summary>
    public InputLine()
    {
        InitializeComponent();
        Answer.AddHandler(KeyDownEvent, OnKeyDown, RoutingStrategies.Tunnel);
        CloseInputButton.Click += (_, e) =>
        {
            e.Handled = true;
            if (DataContext is BlockViewModel block)
            {
                _ = block.CloseInputAsync();
            }
        };
        DataContextChanged += (_, _) => Follow();
    }

    /// <summary>The text box the answer is typed into.</summary>
    public TextBox AnswerBox => Answer;

    private void Follow()
    {
        if (_block is not null)
        {
            _block.PropertyChanged -= OnBlockChanged;
        }

        _block = DataContext as BlockViewModel;
        if (_block is not null)
        {
            _block.PropertyChanged += OnBlockChanged;
        }

        ShowMask();
    }

    private void OnBlockChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(BlockViewModel.MaskInput))
        {
            ShowMask();
        }
    }

    private void ShowMask() => Answer.PasswordChar = _block?.MaskInput == true ? '•' : default;

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyModifiers != KeyModifiers.None)
        {
            return;
        }

        if (e.Key is not (Key.Enter or Key.Return) || _block is not { } block)
        {
            return;
        }

        e.Handled = true;
        string line = Answer.Text ?? string.Empty;
        Forget();
        _ = block.SendInputAsync(line);
    }

    /// <summary>Clears the box and its undo history, so the answer can't be brought back (§10.4).</summary>
    private void Forget()
    {
        Answer.Text = string.Empty;
        Answer.IsUndoEnabled = false;
        Answer.IsUndoEnabled = true;
    }
}
