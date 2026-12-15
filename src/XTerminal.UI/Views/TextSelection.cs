using System.Text;
using XTerminal.Extensibility;

namespace XTerminal.UI.Views;

/// <summary>A place in a block's program text: a line of the whole block (counted from 0 across its segments) and a
/// column of that line as it is shown (tabs expanded).</summary>
/// <param name="Line">The line.</param>
/// <param name="Column">The column.</param>
public readonly record struct TextPosition(int Line, int Column) : IComparable<TextPosition>
{
    /// <inheritdoc/>
    public int CompareTo(TextPosition other) => Line != other.Line ? Line.CompareTo(other.Line) : Column.CompareTo(other.Column);

    /// <summary>Compares two positions.</summary>
    public static bool operator <(TextPosition left, TextPosition right) => left.CompareTo(right) < 0;

    /// <summary>Compares two positions.</summary>
    public static bool operator >(TextPosition left, TextPosition right) => left.CompareTo(right) > 0;

    /// <summary>Compares two positions.</summary>
    public static bool operator <=(TextPosition left, TextPosition right) => left.CompareTo(right) <= 0;

    /// <summary>Compares two positions.</summary>
    public static bool operator >=(TextPosition left, TextPosition right) => left.CompareTo(right) >= 0;
}

/// <summary>The selection in one block's program text (§6.2 Text, build plan 7.6). It lives in the block, in block-wide
/// lines, so it spans segments: every segment view draws its own part of it.</summary>
public sealed class TextSelection
{
    /// <summary>Where the selection started, or null.</summary>
    public TextPosition? Anchor { get; private set; }

    /// <summary>Where it ends now (the mouse or the Shift+arrow end), or null.</summary>
    public TextPosition? Focus { get; private set; }

    /// <summary>True when nothing is selected.</summary>
    public bool IsEmpty => Anchor is not { } anchor || Focus is not { } focus || anchor == focus;

    /// <summary>The selected range, start first; null when nothing is selected.</summary>
    public (TextPosition Start, TextPosition End)? Range =>
        Anchor is { } anchor && Focus is { } focus && anchor != focus ? (anchor < focus ? (anchor, focus) : (focus, anchor)) : null;

    /// <summary>Raised when the selection changes.</summary>
    public event EventHandler? Changed;

    /// <summary>Starts a selection at a position (nothing selected yet).</summary>
    /// <param name="position">The position.</param>
    public void Start(TextPosition position)
    {
        Anchor = position;
        Focus = position;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Moves the selection's moving end.</summary>
    /// <param name="position">The position.</param>
    public void Extend(TextPosition position)
    {
        Anchor ??= position;
        if (Focus == position)
        {
            return;
        }

        Focus = position;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Selects nothing.</summary>
    public void Clear()
    {
        if (Anchor is null && Focus is null)
        {
            return;
        }

        Anchor = null;
        Focus = null;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>The selected columns of a line, or null when the line isn't selected: from the start column up to the end
    /// column, which is <see cref="int.MaxValue"/> when the selection goes on past the line's end.</summary>
    /// <param name="line">The line.</param>
    public (int Start, int End)? ColumnsOn(int line)
    {
        if (Range is not { } range || line < range.Start.Line || line > range.End.Line)
        {
            return null;
        }

        int start = line == range.Start.Line ? range.Start.Column : 0;
        int end = line == range.End.Line ? range.End.Column : int.MaxValue;
        return start < end ? (start, end) : null;
    }

    /// <summary>The selected text: whole source lines joined with <c>\n</c>, cut at the selected columns. A line shown
    /// truncated is copied whole when the selection touches its cut.</summary>
    /// <param name="line">The shown form of a line, or null when the block has no such line.</param>
    public string Text(Func<int, DisplayLine?> line)
    {
        ArgumentNullException.ThrowIfNull(line);
        if (Range is not { } range)
        {
            return string.Empty;
        }

        var text = new StringBuilder();
        for (int index = range.Start.Line; index <= range.End.Line; index++)
        {
            if (line(index) is not { } shown || ColumnsOn(index) is not { } columns)
            {
                continue;
            }

            if (text.Length > 0 || index > range.Start.Line)
            {
                text.Append('\n');
            }

            text.Append(shown.Source(columns.Start, columns.End));
        }

        return text.ToString();
    }
}

/// <summary>A line of program text as the text view shows it: tabs expanded to the next multiple of 8, an input echo in
/// <c>‹ ›</c>, and a line over <see cref="MaxLength"/> characters cut (§6.2) until it is expanded.</summary>
public sealed class DisplayLine
{
    /// <summary>The longest line shown whole.</summary>
    public const int MaxLength = 10_000;

    private readonly int[]? _source;
    private readonly int _sourceEnd;

    private DisplayLine(string text, string full, int[]? source, int sourceEnd, bool truncated, bool isInput)
    {
        Text = text;
        _sourceEnd = sourceEnd;
        Full = full;
        _source = source;
        IsTruncated = truncated;
        IsInput = isInput;
    }

    /// <summary>What is drawn, without the truncation link.</summary>
    public string Text { get; }

    /// <summary>The line as the program wrote it (an input echo with its marks).</summary>
    public string Full { get; }

    /// <summary>True when the line is cut at <see cref="MaxLength"/>.</summary>
    public bool IsTruncated { get; }

    /// <summary>True for a line typed into the input line.</summary>
    public bool IsInput { get; }

    /// <summary>The shown form of a program line.</summary>
    /// <param name="line">The line.</param>
    /// <param name="expanded">True to show a long line whole.</param>
    public static DisplayLine For(TextLine line, bool expanded = false)
    {
        ArgumentNullException.ThrowIfNull(line);
        bool input = line.Stream == OutputStream.Input;
        return For(input ? "‹" + line.Text + "›" : line.Text, expanded, input);
    }

    /// <summary>The shown form of a text.</summary>
    /// <param name="full">The text.</param>
    /// <param name="expanded">True to show a long line whole.</param>
    /// <param name="isInput">True for an input echo.</param>
    public static DisplayLine For(string full, bool expanded = false, bool isInput = false)
    {
        ArgumentNullException.ThrowIfNull(full);
        bool truncated = !expanded && full.Length > MaxLength;
        string shown = truncated ? full[..MaxLength] : full;
        if (truncated && char.IsHighSurrogate(shown[^1]))
        {
            shown = shown[..^1];
        }

        if (!shown.Contains('\t', StringComparison.Ordinal))
        {
            return new DisplayLine(shown, full, null, shown.Length, truncated, isInput);
        }

        var text = new StringBuilder(shown.Length + 16);
        var source = new List<int>(shown.Length + 16);
        for (int i = 0; i < shown.Length; i++)
        {
            if (shown[i] == '\t')
            {
                do
                {
                    text.Append(' ');
                    source.Add(i);
                }
                while (text.Length % 8 != 0);
            }
            else
            {
                text.Append(shown[i]);
                source.Add(i);
            }
        }

        return new DisplayLine(text.ToString(), full, [.. source], shown.Length, truncated, isInput);
    }

    /// <summary>The source text between two shown columns; the whole line when it is truncated and the range reaches
    /// the cut.</summary>
    /// <param name="start">The first column.</param>
    /// <param name="end">The column after the last; <see cref="int.MaxValue"/> for the end of the line.</param>
    public string Source(int start, int end)
    {
        if (IsTruncated && end >= Text.Length)
        {
            return Full;
        }

        int from = SourceIndex(Math.Clamp(start, 0, Text.Length));
        int to = SourceIndex(Math.Clamp(end, 0, Text.Length));
        return to > from ? Full[from..to] : string.Empty;
    }

    private int SourceIndex(int column)
    {
        if (_source is null)
        {
            return column;
        }

        if (column >= _source.Length)
        {
            return _sourceEnd;
        }

        // Inside an expanded tab the column belongs to the tab: start there, end after it.
        return column > 0 && _source[column] == _source[column - 1] ? _source[column] + 1 : _source[column];
    }
}
