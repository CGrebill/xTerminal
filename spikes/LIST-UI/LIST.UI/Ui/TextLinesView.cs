using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using XTerminal.Spikes.List.Model;

namespace XTerminal.Spikes.List.Ui;

/// <summary>
/// Line-virtualized text view over a <see cref="TextLineStore"/>: only lines on screen become strings and
/// text layouts. Inline mode is as tall as all its lines and the Console scrolls it; region mode is a
/// fixed number of lines with its own scroll offset, pinned to the newest line (follow mode, §6.3). A
/// segment view shows lines [start, start + max) inline, so one long output can be several list items.
/// </summary>
public sealed class TextLinesView : Control
{
    private readonly TextLineStore _store;
    private readonly int _regionLines;
    private readonly int _segmentStart;
    private readonly int _segmentMax;
    private readonly Dictionary<int, FormattedText> _layouts = [];
    private Rect _viewport;
    private int _regionTop;
    private bool _follow = true;

    /// <param name="store">The lines.</param>
    /// <param name="regionLines">0 for inline mode; otherwise the height of the scroll region in lines.</param>
    /// <param name="segmentStart">Inline mode: the first line shown.</param>
    /// <param name="segmentMax">Inline mode: the most lines shown.</param>
    public TextLinesView(TextLineStore store, int regionLines, int segmentStart = 0, int segmentMax = int.MaxValue)
    {
        _store = store;
        _regionLines = regionLines;
        _segmentStart = segmentStart;
        _segmentMax = segmentMax;
        HorizontalAlignment = HorizontalAlignment.Stretch;
        ClipToBounds = true;
        EffectiveViewportChanged += (_, e) =>
        {
            _viewport = e.EffectiveViewport;
            InvalidateVisual();
        };
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _store.LinesAppended += OnLinesAppended;
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _store.LinesAppended -= OnLinesAppended;
        _layouts.Clear();
        base.OnDetachedFromVisualTree(e);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var lines = _regionLines == 0 ? InlineLines : Math.Min(_store.LineCount, _regionLines);
        return new Size(0, lines * Look.LineHeight);
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        if (_regionLines == 0 || _store.LineCount <= _regionLines)
        {
            return;
        }

        var maxTop = _store.LineCount - _regionLines;
        _regionTop = Math.Clamp((_follow ? maxTop : _regionTop) - (int)(e.Delta.Y * 3), 0, maxTop);
        _follow = _regionTop == maxTop;
        InvalidateVisual();
        e.Handled = true;
    }

    public override void Render(DrawingContext context)
    {
        int first;
        int last;
        double originY;
        if (_regionLines == 0)
        {
            if (_viewport.Height <= 0 || _viewport.Bottom <= 0 || _viewport.Top >= Bounds.Height)
            {
                return;
            }

            first = _segmentStart + Math.Max(0, (int)(_viewport.Top / Look.LineHeight));
            last = _segmentStart + Math.Min(InlineLines - 1, (int)(_viewport.Bottom / Look.LineHeight) + 1);
            originY = -_segmentStart * Look.LineHeight;
        }
        else
        {
            var maxTop = Math.Max(0, _store.LineCount - _regionLines);
            first = _follow ? maxTop : Math.Min(_regionTop, maxTop);
            last = Math.Min(_store.LineCount - 1, first + _regionLines - 1);
            originY = -first * Look.LineHeight;
        }

        foreach (var stale in _layouts.Keys.Where(k => k < first || k > last).ToList())
        {
            _layouts.Remove(stale);
        }

        for (var i = first; i <= last; i++)
        {
            if (!_layouts.TryGetValue(i, out var layout))
            {
                layout = new FormattedText(_store.GetLine(i), CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Look.MonoFace, Look.FontSize, Look.Text);
                _layouts[i] = layout;
            }

            context.DrawText(layout, new Point(8, originY + (i * Look.LineHeight)));
        }
    }

    private int InlineLines => Math.Clamp(_store.LineCount - _segmentStart, 0, _segmentMax);

    private void OnLinesAppended(int first, int count)
    {
        if (_regionLines == 0 ? first < _segmentStart + _segmentMax : first < _regionLines)
        {
            InvalidateMeasure();
            InvalidateVisual();
        }
    }
}
