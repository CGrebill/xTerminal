using System.Collections.ObjectModel;
using System.Globalization;
using XTerminal.Core.Engine;
using XTerminal.Extensibility;

namespace XTerminal.UI.Views;

/// <summary>A block's program text as the Console shows it (§6.2 Text, build plan 7.6): the closed segments, one
/// <see cref="TextOutput"/> item each, then the open segment and the open lines of each stream. It changes only on the UI
/// thread, in the frame-batched drain, so the closed segments and the open part always meet at the same line.</summary>
public sealed class TextRows
{
    private readonly Dictionary<int, DisplayLine> _expanded = [];

    /// <summary>Creates the text of block <paramref name="blockNumber"/>.</summary>
    /// <param name="blockNumber">The block's number.</param>
    public TextRows(int blockNumber)
    {
        AutomationName = string.Create(CultureInfo.InvariantCulture, $"Output of #{blockNumber}");
    }

    /// <summary>The closed segments, in order.</summary>
    public ObservableCollection<TextOutput> Segments { get; } = [];

    /// <summary>The open segment's lines.</summary>
    public IReadOnlyList<TextLine> OpenLines { get; private set; } = [];

    /// <summary>The block-wide index of the open segment's first line.</summary>
    public int OpenFirstLine { get; private set; }

    /// <summary>The open (unfinished) line of each stream that has one, drawn after the open segment: progress bars and
    /// prompts.</summary>
    public IReadOnlyList<string> Partials { get; private set; } = [];

    /// <summary>The block-wide line after the last closed segment.</summary>
    public int ClosedLines { get; private set; }

    /// <summary>How many lines are shown, the open lines included.</summary>
    public int LineCount => OpenFirstLine + OpenLines.Count + Partials.Count;

    /// <summary>The selection, across segments.</summary>
    public TextSelection Selection { get; } = new();

    /// <summary>The text views' automation name: <c>Output of #14</c>.</summary>
    public string AutomationName { get; }

    /// <summary>Raised on the UI thread when the open part changed.</summary>
    public event EventHandler? OpenChanged;

    /// <summary>Raised on the UI thread when a cut line was expanded.</summary>
    public event EventHandler? Expanded;

    /// <summary>Adds a closed segment.</summary>
    /// <param name="segment">The segment.</param>
    internal void AddSegment(TextOutput segment)
    {
        Segments.Add(segment);
        ClosedLines = segment.FirstLine + segment.Lines.Count;
    }

    /// <summary>Shows the open part of a snapshot.</summary>
    /// <param name="snapshot">The block's live text.</param>
    internal void SetOpen(BlockTextSnapshot snapshot)
    {
        var partials = new List<string>(2);
        if (snapshot.StdoutPartial.Length > 0)
        {
            partials.Add(snapshot.StdoutPartial);
        }

        if (snapshot.StderrPartial.Length > 0)
        {
            partials.Add(snapshot.StderrPartial);
        }

        OpenLines = snapshot.Lines;
        OpenFirstLine = snapshot.FirstLine;
        Partials = partials;
        OpenChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>The shown form of a block-wide line, or null when there is no such line.</summary>
    /// <param name="line">The line.</param>
    public DisplayLine? Line(int line)
    {
        if (_expanded.TryGetValue(line, out DisplayLine? expanded))
        {
            return expanded;
        }

        return Source(line) is { } source ? DisplayLine.For(source) : null;
    }

    /// <summary>True when a long line is shown whole.</summary>
    /// <param name="line">The block-wide line.</param>
    public bool IsExpanded(int line) => _expanded.ContainsKey(line);

    /// <summary>Shows a cut line whole ("show full", §6.2).</summary>
    /// <param name="line">The block-wide line.</param>
    public void Expand(int line)
    {
        if (_expanded.ContainsKey(line) || Source(line) is not { } source)
        {
            return;
        }

        _expanded[line] = DisplayLine.For(source, expanded: true);
        Expanded?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>The selected text.</summary>
    public string SelectedText() => Selection.Text(Line);

    private TextLine? Source(int line)
    {
        if (line < 0)
        {
            return null;
        }

        if (line >= OpenFirstLine)
        {
            int open = line - OpenFirstLine;
            if (open < OpenLines.Count)
            {
                return OpenLines[open];
            }

            int partial = open - OpenLines.Count;
            return partial < Partials.Count ? new TextLine(Partials[partial], OutputStream.Stdout) : null;
        }

        // The segments are in order: find the last one that starts at or before the line.
        int low = 0;
        int high = Segments.Count - 1;
        while (low <= high)
        {
            int middle = (low + high) / 2;
            TextOutput segment = Segments[middle];
            if (line < segment.FirstLine)
            {
                high = middle - 1;
            }
            else if (line >= segment.FirstLine + segment.Lines.Count)
            {
                low = middle + 1;
            }
            else
            {
                return segment.Lines[line - segment.FirstLine];
            }
        }

        return null;
    }
}
