using System.Globalization;
using System.Text;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Media;
using XTerminal.Extensibility;

namespace XTerminal.UI.Views;

/// <summary>The code view (§6.2) of one <see cref="CodeItem"/>: a line-number gutter from <see cref="CodeItem.FirstLine"/>
/// and the lines in the monospace font, plain until highlighting. A line over 10,000 characters is shown cut with "…";
/// copying a selection that touches a cut line copies whole lines.</summary>
public sealed class CodeView : UserControl
{
    /// <summary>The longest line shown whole.</summary>
    public const int MaxLineLength = 10_000;

    private readonly TextBlock _gutter;
    private readonly SelectableTextBlock _text;
    private string[] _lines = [];
    private bool _cut;

    /// <summary>Creates the view; its data context is a <see cref="CodeItem"/>.</summary>
    public CodeView()
    {
        _gutter = new TextBlock { TextAlignment = TextAlignment.Right, Margin = new Thickness(0, 0, 10, 0), MinWidth = 24 };
        _gutter.Classes.Add("code");
        _gutter.Classes.Add("muted");
        _text = new SelectableTextBlock { TextWrapping = TextWrapping.NoWrap };
        _text.Classes.Add("code");
        _text.AddHandler(KeyDownEvent, OnTextKeyDown, RoutingStrategies.Tunnel);
        var scroller = new ScrollViewer
        {
            Content = _text,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
        };
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") };
        Grid.SetColumn(scroller, 1);
        grid.Children.Add(_gutter);
        grid.Children.Add(scroller);
        Content = grid;
    }

    /// <summary>The text control.</summary>
    public SelectableTextBlock Text => _text;

    /// <summary>The gutter's line numbers, one per line.</summary>
    public string GutterText => _gutter.Text ?? string.Empty;

    /// <summary>The view's name: <c>Lines 1 to 500 of README.md</c>.</summary>
    /// <param name="code">The segment.</param>
    public static string NameOf(CodeItem code)
    {
        ArgumentNullException.ThrowIfNull(code);
        int count = code.Text.Count(c => c == '\n') + 1;
        int last = code.FirstLine + count - 1;
        string lines = count == 1
            ? string.Create(CultureInfo.InvariantCulture, $"Line {code.FirstLine}")
            : string.Create(CultureInfo.InvariantCulture, $"Lines {code.FirstLine} to {last}");
        return code.Path is { } path ? $"{lines} of {path[(path.LastIndexOfAny(['\\', '/']) + 1)..]}" : lines;
    }

    /// <inheritdoc/>
    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (DataContext is not CodeItem code)
        {
            _lines = [];
            _gutter.Text = _text.Text = string.Empty;
            return;
        }

        _lines = code.Text.Split('\n');
        _cut = false;
        var shown = new StringBuilder(code.Text.Length);
        var gutter = new StringBuilder(_lines.Length * 4);
        for (int i = 0; i < _lines.Length; i++)
        {
            string line = _lines[i];
            if (i > 0)
            {
                shown.Append('\n');
                gutter.Append('\n');
            }

            if (line.Length > MaxLineLength)
            {
                _cut = true;
                shown.Append(line, 0, MaxLineLength).Append('…');
            }
            else
            {
                shown.Append(line);
            }

            gutter.Append((code.FirstLine + i).ToString(CultureInfo.InvariantCulture));
        }

        _text.Text = shown.ToString();
        _gutter.Text = gutter.ToString();
        AutomationProperties.SetName(this, NameOf(code));
    }

    /// <summary>Ctrl+C on a selection that touches a cut line copies the whole lines it touches.</summary>
    private void OnTextKeyDown(object? sender, KeyEventArgs e)
    {
        if (!_cut || e.Key != Key.C || !e.KeyModifiers.HasFlag(KeyModifiers.Control) || TopLevel.GetTopLevel(this)?.Clipboard is not { } clipboard)
        {
            return;
        }

        string shown = _text.Text ?? string.Empty;
        int start = Math.Clamp(Math.Min(_text.SelectionStart, _text.SelectionEnd), 0, shown.Length);
        int end = Math.Clamp(Math.Max(_text.SelectionStart, _text.SelectionEnd), 0, shown.Length);
        if (start == end)
        {
            return;
        }

        int first = shown.AsSpan(0, start).Count('\n');
        int last = shown.AsSpan(0, end).Count('\n');
        bool touchesCut = false;
        for (int i = first; i <= last && i < _lines.Length; i++)
        {
            touchesCut |= _lines[i].Length > MaxLineLength;
        }

        if (!touchesCut)
        {
            return;
        }

        e.Handled = true;
        _ = clipboard.SetTextAsync(string.Join('\n', _lines[first..Math.Min(last + 1, _lines.Length)]));
    }
}
