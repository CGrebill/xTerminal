using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.VisualTree;
using XTerminal.Extensibility;

namespace XTerminal.UI.Views;

/// <summary>A block's program text (§6.2 Text, build plan 7.6): one <see cref="TextOutputView"/> per closed segment, in a
/// virtualizing list, then one for the open part. Selection is the block's, by mouse or Shift+arrows, across segments;
/// Ctrl+C with a selection copies it (§5.5 row 1). Its data context is a <see cref="TextRows"/>.</summary>
public sealed class BlockTextView : UserControl
{
    private readonly ItemsControl _segments;
    private readonly TextOutputView _open;
    private TextRows? _rows;
    private bool _dragging;

    /// <summary>Creates the view.</summary>
    public BlockTextView()
    {
        Focusable = true;
        _segments = new ItemsControl
        {
            ItemsPanel = new FuncTemplate<Panel?>(() => new VirtualizingStackPanel()),
            ItemTemplate = new FuncDataTemplate<TextOutput>((segment, _) =>
            {
                var view = new TextOutputView();
                if (segment is not null)
                {
                    view.ShowSegment(_rows, segment);
                }

                return view;
            }, supportsRecycling: false),
        };
        _open = new TextOutputView();
        var panel = new StackPanel { Orientation = Orientation.Vertical };
        panel.Children.Add(_segments);
        panel.Children.Add(_open);
        Content = panel;
        AddHandler(PointerPressedEvent, OnPressed, RoutingStrategies.Tunnel);
        AddHandler(PointerMovedEvent, OnMoved, RoutingStrategies.Tunnel);
        AddHandler(PointerReleasedEvent, OnReleased, RoutingStrategies.Tunnel);
        AddHandler(KeyDownEvent, OnKey, RoutingStrategies.Tunnel);
    }

    /// <summary>The block's text, or null.</summary>
    public TextRows? Rows => _rows;

    /// <summary>The view of the open part.</summary>
    public TextOutputView OpenView => _open;

    /// <summary>The views of the segments that are realized now, the open part's last.</summary>
    public IReadOnlyList<TextOutputView> Views => [.. _segments.GetVisualDescendants().OfType<TextOutputView>(), _open];

    /// <inheritdoc/>
    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        _rows = DataContext as TextRows;
        _segments.ItemsSource = _rows?.Segments;
        if (_rows is { } rows)
        {
            _open.ShowOpen(rows);
            AutomationProperties.SetName(this, rows.AutomationName);
        }
    }

    /// <summary>Copies the selection; false when nothing is selected.</summary>
    public bool CopySelection()
    {
        if (_rows is not { } rows || rows.Selection.IsEmpty || TopLevel.GetTopLevel(this)?.Clipboard is not { } clipboard)
        {
            return false;
        }

        _ = clipboard.SetTextAsync(rows.SelectedText());
        return true;
    }

    /// <summary>The position under a point of this view, across segments.</summary>
    /// <param name="point">A point in this view's coordinates.</param>
    public (TextPosition Position, bool OnShowFull)? HitTest(Point point)
    {
        TextOutputView? nearest = null;
        double nearestDistance = double.MaxValue;
        Point nearestPoint = default;
        foreach (TextOutputView view in Views)
        {
            if (view.LineCount == 0 || this.TranslatePoint(point, view) is not { } local)
            {
                continue;
            }

            double distance = local.Y < 0 ? -local.Y : local.Y > view.Bounds.Height ? local.Y - view.Bounds.Height : 0;
            if (distance < nearestDistance)
            {
                nearest = view;
                nearestDistance = distance;
                nearestPoint = local;
            }
        }

        return nearest?.HitTest(nearestPoint);
    }

    private void OnPressed(object? sender, PointerPressedEventArgs e)
    {
        if (_rows is not { } rows || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed || HitTest(e.GetPosition(this)) is not { } hit)
        {
            return;
        }

        Focus();
        if (hit.OnShowFull)
        {
            rows.Expand(hit.Position.Line);
            e.Handled = true;
            return;
        }

        if (e.KeyModifiers.HasFlag(KeyModifiers.Shift) && rows.Selection.Anchor is not null)
        {
            rows.Selection.Extend(hit.Position);
        }
        else
        {
            rows.Selection.Start(hit.Position);
        }

        _dragging = true;
        e.Pointer.Capture(this);
        e.Handled = true;
    }

    private void OnMoved(object? sender, PointerEventArgs e)
    {
        if (_dragging && _rows is { } rows && HitTest(e.GetPosition(this)) is { } hit)
        {
            rows.Selection.Extend(hit.Position);
        }
    }

    private void OnReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (_dragging)
        {
            _dragging = false;
            e.Pointer.Capture(null);
        }
    }

    private void OnKey(object? sender, KeyEventArgs e)
    {
        if (_rows is not { } rows)
        {
            return;
        }

        if (e.Key == Key.C && e.KeyModifiers == KeyModifiers.Control)
        {
            // With a selection Ctrl+C copies (§5.5 row 1); without one it goes on to the Console, which stops the block.
            e.Handled = CopySelection();
            return;
        }

        if (e.Key == Key.Escape && !rows.Selection.IsEmpty)
        {
            rows.Selection.Clear();
            e.Handled = true;
            return;
        }

        if (e.KeyModifiers != KeyModifiers.Shift || rows.LineCount == 0)
        {
            return;
        }

        TextPosition focus = rows.Selection.Focus ?? new TextPosition(rows.LineCount - 1, rows.Line(rows.LineCount - 1)?.Text.Length ?? 0);
        int length = rows.Line(focus.Line)?.Text.Length ?? 0;
        TextPosition? next = e.Key switch
        {
            Key.Left when focus.Column > 0 => focus with { Column = focus.Column - 1 },
            Key.Left when focus.Line > 0 => new TextPosition(focus.Line - 1, rows.Line(focus.Line - 1)?.Text.Length ?? 0),
            Key.Right when focus.Column < length => focus with { Column = focus.Column + 1 },
            Key.Right when focus.Line < rows.LineCount - 1 => new TextPosition(focus.Line + 1, 0),
            Key.Up when focus.Line > 0 => new TextPosition(focus.Line - 1, Math.Min(focus.Column, rows.Line(focus.Line - 1)?.Text.Length ?? 0)),
            Key.Down when focus.Line < rows.LineCount - 1 => new TextPosition(focus.Line + 1, Math.Min(focus.Column, rows.Line(focus.Line + 1)?.Text.Length ?? 0)),
            _ => null,
        };
        if (next is { } position)
        {
            if (rows.Selection.Anchor is null)
            {
                rows.Selection.Start(focus);
            }

            rows.Selection.Extend(position);
            e.Handled = true;
        }
    }
}
