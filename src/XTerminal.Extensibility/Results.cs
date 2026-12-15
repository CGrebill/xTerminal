namespace XTerminal.Extensibility;

/// <summary>A result item that xTerminal knows how to identify and show as text (architecture §3.10). Preview API
/// (D-032, AQ-34).</summary>
public interface IResultItem
{
    /// <summary>A key that identifies the item within its block and stays the same when the block is shown again
    /// (D-088): selection, sorting and restore keep items by it.</summary>
    string Key { get; }

    /// <summary>The item as one line of plain text: copy, the fallback view and the screen reader.</summary>
    string ToText();
}

/// <summary>Where a command writes its results (architecture §3.2). Thread-safe: callable from callbacks and
/// workers. Preview API (D-032, AQ-34).</summary>
public interface IResultWriter
{
    /// <summary>Appends one item to the block.</summary>
    /// <param name="item">The item.</param>
    /// <typeparam name="T">The item's type.</typeparam>
    void Write<T>(T item)
        where T : notnull;

    /// <summary>Appends several items to the block, in order, as one batch.</summary>
    /// <param name="items">The items.</param>
    /// <typeparam name="T">The items' type.</typeparam>
    void WriteMany<T>(IEnumerable<T> items)
        where T : notnull;

    /// <summary>Appends a message to the block (a <see cref="MessageItem"/>).</summary>
    /// <param name="severity">How serious it is.</param>
    /// <param name="text">The message.</param>
    void Message(Severity severity, string text);

    /// <summary>Sets the block's one-line summary: its header, notifications and AI context. The last call wins.</summary>
    /// <param name="text">The summary.</param>
    void Summary(string text);
}

/// <summary>A message in a block (architecture §3.2).</summary>
/// <param name="Severity">How serious it is.</param>
/// <param name="Text">The message.</param>
public sealed record MessageItem(Severity Severity, string Text) : IResultItem
{
    /// <inheritdoc/>
    public string Key => "message:" + Text;

    /// <inheritdoc/>
    public string ToText() => Text;
}

/// <summary>An error in a block: a command's failure or one item's (architecture §3.9, §5.6).</summary>
/// <param name="Message">What went wrong, in plain words.</param>
/// <param name="Code">A stable error code, e.g. <c>files.not-found</c>, or null. Every code has a Docs page (D-061).</param>
/// <param name="Hint">What to do about it, or null.</param>
/// <param name="Suggestions">Whole lines to offer as actions, in default words, or null.</param>
public sealed record ErrorItem(string Message, string? Code = null, string? Hint = null, IReadOnlyList<string>? Suggestions = null)
    : IResultItem
{
    /// <inheritdoc/>
    public string Key => "error:" + Code + ":" + Message;

    /// <inheritdoc/>
    public string ToText() => Message;
}

/// <summary>What a planned change does (D-050).</summary>
public enum PlannedChangeKind
{
    /// <summary>Something is created.</summary>
    Create,

    /// <summary>Something is changed.</summary>
    Modify,

    /// <summary>Something is removed.</summary>
    Delete,

    /// <summary>Something is moved or renamed.</summary>
    Move,

    /// <summary>A program is started: the Invocation preview (§3.5). The target is the program's path.</summary>
    Run,

    /// <summary>A block is stopped.</summary>
    Stop,
}

/// <summary>One change a command would make, as Preview shows it (architecture §3.5, D-050). The plan's digest is
/// taken over the kind, target, detail and size of every row, so nothing time-dependent goes into them.</summary>
/// <param name="Kind">What the change does.</param>
/// <param name="Target">What it changes, e.g. an absolute path.</param>
/// <param name="Detail">More about it, e.g. a move's destination, or null.</param>
/// <param name="Size">How many bytes it touches, or null.</param>
public sealed record PlannedChange(PlannedChangeKind Kind, string Target, string? Detail = null, long? Size = null) : IResultItem
{
    /// <inheritdoc/>
    public string Key => Kind + ":" + Target;

    /// <inheritdoc/>
    public string ToText() => Detail is null ? $"{Kind} {Target}" : $"{Kind} {Target} ({Detail})";
}

/// <summary>An expected failure (architecture §3.9): the runner turns it into an <see cref="ErrorItem"/> and the block
/// fails. Preview API (D-032, AQ-34).</summary>
public class CommandException : Exception
{
    /// <summary>Creates the exception.</summary>
    public CommandException()
        : this("The command failed.")
    {
    }

    /// <summary>Creates the exception.</summary>
    /// <param name="message">What went wrong, in plain words.</param>
    public CommandException(string message)
        : base(message)
    {
    }

    /// <summary>Creates the exception.</summary>
    /// <param name="message">What went wrong, in plain words.</param>
    /// <param name="innerException">The cause.</param>
    public CommandException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    /// <summary>Creates the exception with a code, a hint and suggested lines.</summary>
    /// <param name="message">What went wrong, in plain words.</param>
    /// <param name="code">A stable error code, e.g. <c>files.not-found</c>, or null.</param>
    /// <param name="hint">What to do about it, or null.</param>
    /// <param name="suggestions">Whole lines to offer as actions, in default words, or null.</param>
    public CommandException(string message, string? code, string? hint = null, IReadOnlyList<string>? suggestions = null)
        : base(message)
    {
        Code = code;
        Hint = hint;
        Suggestions = suggestions;
    }

    /// <summary>A stable error code, or null.</summary>
    public string? Code { get; }

    /// <summary>What to do about it, or null.</summary>
    public string? Hint { get; }

    /// <summary>Whole lines to offer as actions, in default words, or null.</summary>
    public IReadOnlyList<string>? Suggestions { get; }
}

/// <summary>One line of a program's output (architecture §3.10, §6.2).</summary>
/// <param name="Text">The line, without its end and with escape sequences removed.</param>
/// <param name="Stream">Where it came from.</param>
public sealed record TextLine(string Text, OutputStream Stream);

/// <summary>A clickable span in a <see cref="TextOutput"/>: a path, a location or a URL (D-026). Empty until the
/// detectors arrive (M2).</summary>
/// <param name="Line">The line's index in its segment.</param>
/// <param name="Start">Where the span starts in the line.</param>
/// <param name="Length">How many characters it covers.</param>
/// <param name="Target">What it opens.</param>
public sealed record LinkSpan(int Line, int Start, int Length, string Target);

/// <summary>A segment of a program's output (architecture §3.10, §6.2): about 500 lines of both streams, in arrival
/// order (D-083 item 8). A block shows one item per segment. Preview API (D-032, AQ-34).</summary>
/// <param name="Lines">The lines.</param>
/// <param name="FirstLine">The index of the first line in the block's output, counted from 0.</param>
public sealed record TextOutput(IReadOnlyList<TextLine> Lines, int FirstLine) : IResultItem
{
    /// <summary>The clickable spans; empty until the D-026 detectors (M2).</summary>
    public IReadOnlyList<LinkSpan> Links { get; init; } = [];

    /// <inheritdoc/>
    public string Key => "text:" + FirstLine.ToString(System.Globalization.CultureInfo.InvariantCulture);

    /// <inheritdoc/>
    public string ToText() => string.Join("\n", Lines.Select(line => line.Stream == OutputStream.Input ? "‹" + line.Text + "›" : line.Text));
}
