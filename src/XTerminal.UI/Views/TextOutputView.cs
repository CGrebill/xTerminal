using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using XTerminal.Extensibility;

namespace XTerminal.UI.Views;

/// <summary>The text view (§6.2 Text, build plan 7.6; a port of <c>spikes/LIST-UI</c>'s <c>TextLinesView</c>): one segment
/// of a block's program text, or its open part, in the monospace font. It draws only the lines in view, one layout per
/// shown row, and is as tall as all its rows: no scroll region inside the block. Lines wrap at the view's width, counted
/// in character cells; a line over 10,000 characters shows cut, with "line truncated, show full", which expands that one
/// line. Standard output and standard error look the same (§7.3); typed input uses the muted token.</summary>
public sealed class TextOutputView : Control
{
    /// <summary>The link after a cut line.</summary>
    public const string TruncatedSuffix = " … line truncated, show full";

    private const double _padding = 2;

    private readonly Dictionary<int, FormattedText[]> _layouts = [];
    private TextRows? _rows;
    private TextOutput? _segment;
    private int[] _rowStart = [0];
    private int _columns = int.MaxValue;
    private double _lineHeight = 17;
    private double _charWidth = 8;
    private Typeface _typeface = Typeface.Default;
    private double _fontSize = 13;
    private IBrush _text = Brushes.White;
    private IBrush _input = Brushes.Gray;
    private IBrush _link = Brushes.LightBlue;
    private IBrush _selection = new ImmutableSolidColorBrush(Color.FromArgb(0x55, 0x22, 0xD3, 0xEE));
    private Rect _viewport;
    private double _laidOutWidth = double.NaN;

    /// <summary>Creates a view; give it a segment or the open part with <see cref="ShowSegment"/> or <see cref="ShowOpen"/>.</summary>
    public TextOutputView()
    {
        ClipToBounds = true;
        EffectiveViewportChanged += (_, e) =>
        {
            _viewport = e.EffectiveViewport;
            InvalidateVisual();
        };
    }

    /// <summary>The block-wide index of the first line shown.</summary>
    public int FirstLine { get; private set; }

    /// <summary>How many lines it shows (the open lines of the streams included).</summary>
    public int LineCount { get; private set; }

    /// <summary>How many shown rows it is tall.</summary>
    public int RowCount => _rowStart[^1];

    /// <summary>How many lines have a layout now: the lines last drawn, not every line (for the tests).</summary>
    public int LaidOutLineCount => _layouts.Count;

    /// <summary>The height of one row.</summary>
    public double LineHeight => _lineHeight;

    /// <summary>True for the view of the open part.</summary>
    public bool IsOpenPart { get; private set; }

    /// <summary>Shows a closed segment of <paramref name="rows"/>.</summary>
    /// <param name="rows">The block's text, or null for a segment on its own.</param>
    /// <param name="segment">The segment.</param>
    public void ShowSegment(TextRows? rows, TextOutput segment)
    {
        ArgumentNullException.ThrowIfNull(segment);
        Detach();
        _rows = rows;
        _segment = segment;
        IsOpenPart = false;
        Attach();
        Reload();
    }

    /// <summary>Shows the open part of <paramref name="rows"/>; it follows the block's text.</summary>
    /// <param name="rows">The block's text.</param>
    public void ShowOpen(TextRows rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        Detach();
        _rows = rows;
        _segment = null;
        IsOpenPart = true;
        Attach();
        Reload();
    }

    /// <summary>The shown form of a block-wide line, or null when this view doesn't show it.</summary>
    /// <param name="line">The block-wide line.</param>
    public DisplayLine? Line(int line)
    {
        if (line < FirstLine || line >= FirstLine + LineCount)
        {
            return null;
        }

        return _rows?.Line(line) ?? (_segment is { } segment ? DisplayLine.For(segment.Lines[line - FirstLine]) : null);
    }

    /// <summary>The position under a point of this view: the block-wide line and the shown column, clamped to the view's
    /// lines; also whether the point is on a cut line's "show full" link.</summary>
    /// <param name="point">A point in this view's coordinates.</param>
    public (TextPosition Position, bool OnShowFull) HitTest(Point point)
    {
        if (LineCount == 0)
        {
            return (new TextPosition(FirstLine, 0), false);
        }

        int row = Math.Clamp((int)Math.Floor(point.Y / _lineHeight), 0, RowCount - 1);
        int local = LineAtRow(row);
        DisplayLine shown = Line(FirstLine + local)!;
        int length = Length(shown);
        int columnInRow = Math.Max(0, (int)Math.Floor((point.X - _padding) / _charWidth));
        long column = ((long)(row - _rowStart[local]) * _columns) + columnInRow;
        int clamped = (int)Math.Clamp(column, 0, length);
        bool onLink = shown.IsTruncated && clamped >= shown.Text.Length && column < length;
        return (new TextPosition(FirstLine + local, Math.Min(clamped, shown.Text.Length)), onLink);
    }

    /// <summary>The y of a block-wide line's first row in this view.</summary>
    /// <param name="line">The line.</param>
    public double TopOf(int line) => _rowStart[Math.Clamp(line - FirstLine, 0, LineCount)] * _lineHeight;

    /// <inheritdoc/>
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        ReadTheme();
        Attach();
        Reload();
    }

    /// <inheritdoc/>
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        Detach();
        _layouts.Clear();
        base.OnDetachedFromVisualTree(e);
    }

    /// <inheritdoc/>
    protected override Size MeasureOverride(Size availableSize)
    {
        double width = double.IsFinite(availableSize.Width) ? availableSize.Width : Bounds.Width;
        Layout(width);
        return new Size(0, RowCount * _lineHeight);
    }

    /// <inheritdoc/>
    protected override Size ArrangeOverride(Size finalSize)
    {
        if (!finalSize.Width.Equals(_laidOutWidth))
        {
            Layout(finalSize.Width);
            InvalidateMeasure();
        }

        return finalSize;
    }

    /// <inheritdoc/>
    public override void Render(DrawingContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (LineCount == 0 || _viewport.Height <= 0 || _viewport.Bottom <= 0 || _viewport.Top >= Bounds.Height)
        {
            return;
        }

        int firstRow = Math.Max(0, (int)Math.Floor(_viewport.Top / _lineHeight));
        int lastRow = Math.Min(RowCount - 1, (int)Math.Ceiling(_viewport.Bottom / _lineHeight));
        int first = LineAtRow(firstRow);
        int last = LineAtRow(lastRow);

        foreach (int stale in _layouts.Keys.Where(k => k < FirstLine + first || k > FirstLine + last).ToList())
        {
            _layouts.Remove(stale);
        }

        TextSelection? selection = _rows?.Selection;
        for (int local = first; local <= last; local++)
        {
            int line = FirstLine + local;
            DisplayLine shown = Line(line)!;
            double top = _rowStart[local] * _lineHeight;
            if (selection?.ColumnsOn(line) is { } columns)
            {
                DrawSelection(context, shown, top, columns);
            }

            if (!_layouts.TryGetValue(line, out FormattedText[]? rows) || (IsOpenPart && local >= LineCount - (_rows?.Partials.Count ?? 0)))
            {
                rows = Lay(shown);
                _layouts[line] = rows;
            }

            for (int row = 0; row < rows.Length; row++)
            {
                context.DrawText(rows[row], new Point(_padding, top + (row * _lineHeight)));
            }
        }
    }

    private void DrawSelection(DrawingContext context, DisplayLine shown, double top, (int Start, int End) columns)
    {
        int length = shown.Text.Length;
        int end = columns.End == int.MaxValue ? length + 1 : Math.Min(columns.End, length);
        int start = Math.Min(columns.Start, length);
        int rows = Rows(Length(shown));
        for (int row = 0; row < rows; row++)
        {
            long rowStart = (long)row * _columns;
            long from = Math.Max(start, rowStart);
            long to = Math.Min(end, rowStart + _columns);
            if (to <= from)
            {
                continue;
            }

            double x = _padding + ((from - rowStart) * _charWidth);
            context.FillRectangle(_selection, new Rect(x, top + (row * _lineHeight), (to - from) * _charWidth, _lineHeight));
        }
    }

    private FormattedText[] Lay(DisplayLine shown)
    {
        string text = shown.IsTruncated ? shown.Text + TruncatedSuffix : shown.Text;
        int rows = Rows(text.Length);
        var layouts = new FormattedText[rows];
        int start = 0;
        for (int row = 0; row < rows; row++)
        {
            int length = row == rows - 1 ? text.Length - start : Math.Min(_columns, text.Length - start);

            // Never split a surrogate pair across rows.
            if (row < rows - 1 && length > 0 && char.IsHighSurrogate(text[start + length - 1]))
            {
                length--;
            }

            string part = text.Substring(start, length);
            var layout = new FormattedText(part, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, _typeface, _fontSize, shown.IsInput ? _input : _text);
            int link = shown.Text.Length - start;
            if (shown.IsTruncated && link < part.Length)
            {
                layout.SetForegroundBrush(_link, Math.Max(0, link), part.Length - Math.Max(0, link));
            }

            layouts[row] = layout;
            start += length;
        }

        return layouts;
    }

    private static int Length(DisplayLine shown) => shown.IsTruncated ? shown.Text.Length + TruncatedSuffix.Length : shown.Text.Length;

    private int Rows(int length) => length <= _columns ? 1 : (int)Math.Min(int.MaxValue / 2, ((long)length + _columns - 1) / _columns);

    private int LineAtRow(int row)
    {
        // The last line whose first row is at or before the row.
        int low = 0;
        int high = LineCount - 1;
        while (low < high)
        {
            int middle = (low + high + 1) / 2;
            if (_rowStart[middle] <= row)
            {
                low = middle;
            }
            else
            {
                high = middle - 1;
            }
        }

        return low;
    }

    private void Layout(double width)
    {
        int columns = double.IsFinite(width) && width > 0 ? Math.Max(1, (int)Math.Floor((width - (2 * _padding)) / _charWidth)) : int.MaxValue;
        if (columns != _columns)
        {
            _columns = columns;
            _layouts.Clear();
        }

        _laidOutWidth = width;
        var starts = new int[LineCount + 1];
        for (int local = 0; local < LineCount; local++)
        {
            starts[local + 1] = starts[local] + Rows(ShownLength(FirstLine + local));
        }

        _rowStart = starts;
    }

    /// <summary>A line's shown length, without building its shown form when it has no tab.</summary>
    private int ShownLength(int line)
    {
        TextLine? source = null;
        if (_segment is { } segment)
        {
            source = segment.Lines[line - segment.FirstLine];
        }
        else if (_rows is { } rows && line - rows.OpenFirstLine < rows.OpenLines.Count)
        {
            source = rows.OpenLines[line - rows.OpenFirstLine];
        }

        if (source is null || source.Text.Contains('\t', StringComparison.Ordinal) || _rows?.IsExpanded(line) == true)
        {
            return Line(line) is { } shown ? Length(shown) : 0;
        }

        int length = source.Text.Length;
        int marks = source.Stream == OutputStream.Input ? 2 : 0;
        return length + marks > DisplayLine.MaxLength ? DisplayLine.MaxLength + TruncatedSuffix.Length : length + marks;
    }

    private void Reload()
    {
        if (_segment is { } segment)
        {
            FirstLine = segment.FirstLine;
            LineCount = segment.Lines.Count;
        }
        else if (_rows is { } rows)
        {
            FirstLine = rows.OpenFirstLine;
            LineCount = rows.OpenLines.Count + rows.Partials.Count;

            // The open part's lines move into a segment when it closes; drop layouts of lines it no longer shows.
            foreach (int stale in _layouts.Keys.Where(k => k < FirstLine).ToList())
            {
                _layouts.Remove(stale);
            }
        }
        else
        {
            FirstLine = 0;
            LineCount = 0;
        }

        if (_rows is { } named)
        {
            AutomationProperties.SetName(this, named.AutomationName);
        }

        Layout(double.IsFinite(_laidOutWidth) ? _laidOutWidth : Bounds.Width);
        InvalidateMeasure();
        InvalidateVisual();
    }

    private void Attach()
    {
        if (_rows is null || VisualRoot is null)
        {
            return;
        }

        _rows.Selection.Changed -= OnSelectionChanged;
        _rows.Selection.Changed += OnSelectionChanged;
        _rows.Expanded -= OnExpanded;
        _rows.Expanded += OnExpanded;
        if (IsOpenPart)
        {
            _rows.OpenChanged -= OnOpenChanged;
            _rows.OpenChanged += OnOpenChanged;
        }
    }

    private void Detach()
    {
        if (_rows is null)
        {
            return;
        }

        _rows.Selection.Changed -= OnSelectionChanged;
        _rows.Expanded -= OnExpanded;
        _rows.OpenChanged -= OnOpenChanged;
    }

    private void OnSelectionChanged(object? sender, EventArgs e) => InvalidateVisual();

    private void OnOpenChanged(object? sender, EventArgs e) => Reload();

    private void OnExpanded(object? sender, EventArgs e)
    {
        _layouts.Clear();
        Reload();
    }

    private void ReadTheme()
    {
        if (this.TryFindResource("Xt.Font.Code", ActualThemeVariant, out object? family) && family is FontFamily font)
        {
            _typeface = new Typeface(font);
        }

        if (this.TryFindResource("Xt.FontSize.Code", ActualThemeVariant, out object? size) && size is double em)
        {
            _fontSize = em;
        }

        _text = Brush("Xt.Text", _text);
        _input = Brush("Xt.OutputInput", _input);
        _link = Brush("Xt.Link", _link);
        _selection = Brush("Xt.Selection", _selection);
        var probe = new FormattedText("MMMMMMMMMM", CultureInfo.InvariantCulture, FlowDirection.LeftToRight, _typeface, _fontSize, _text);
        _charWidth = Math.Max(1, probe.WidthIncludingTrailingWhitespace / 10);
        _lineHeight = Math.Max(1, Math.Ceiling(probe.Height));
        _layouts.Clear();
    }

    private IBrush Brush(string key, IBrush fallback) =>
        this.TryFindResource(key, ActualThemeVariant, out object? value) && value is IBrush brush ? brush : fallback;
}
