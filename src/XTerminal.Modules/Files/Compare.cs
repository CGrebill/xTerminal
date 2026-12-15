using System.Globalization;
using XTerminal.Extensibility;

namespace XTerminal.Modules.Files;

/// <summary><c>Compare &lt;file&gt; &lt;file&gt;</c>: shows the differences between two files as a plain unified diff
/// (§7.8, D-088). Text is compared line by line, without line ends; binary files and images are compared by bytes.</summary>
[Command("Compare", Id = "files.compare", Summary = "Shows the differences between two files.", Safety = Safety.ReadOnly,
    Traits = Traits.ReadsContent)]
[Example(@"Compare docs\guide.old.md docs\guide.md", "Shows how guide.md differs from guide.old.md.")]
public sealed class Compare : ICommand
{
    /// <summary>The first file: the left side, the old one.</summary>
    [Argument(0, Summary = "The first file")]
    [MustExist]
    public required FilePath Left { get; init; }

    /// <summary>The second file: the right side, the new one.</summary>
    [Argument(1, Summary = "The second file")]
    [MustExist]
    public required FilePath Right { get; init; }

    /// <summary>The largest file compared as text: 64 MB.</summary>
    internal long MaxBytes { get; init; } = 64L * 1024 * 1024;

    /// <summary>The most lines a file compared as text may have.</summary>
    internal int MaxLines { get; init; } = 2_000_000;

    /// <inheritdoc/>
    public async ValueTask RunAsync(CommandContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        FileEntry left = await RequireAsync(context, Left.Value, cancellationToken).ConfigureAwait(false);
        FileEntry right = await RequireAsync(context, Right.Value, cancellationToken).ConfigureAwait(false);
        using Stream leftContent = await FileContent.OpenAsync(context, left.FullPath, cancellationToken).ConfigureAwait(false);
        using Stream rightContent = await FileContent.OpenAsync(context, right.FullPath, cancellationToken).ConfigureAwait(false);
        (ContentSniff leftSniff, byte[] leftHead) = await FileContent.SniffAsync(context, leftContent, left.Length ?? 0, cancellationToken).ConfigureAwait(false);
        (ContentSniff rightSniff, byte[] rightHead) = await FileContent.SniffAsync(context, rightContent, right.Length ?? 0, cancellationToken).ConfigureAwait(false);

        if (leftSniff.Text is not { } leftFormat || rightSniff.Text is not { } rightFormat)
        {
            bool same = left.Length == right.Length
                && await SameBytesAsync(leftContent, leftHead, rightContent, rightHead, cancellationToken).ConfigureAwait(false);
            Finish(context, left, right, same ? null : "Binary files differ");
            return;
        }

        IReadOnlyList<string> leftLines = await ReadLinesAsync(context, left, leftContent, leftFormat, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<string> rightLines = await ReadLinesAsync(context, right, rightContent, rightFormat, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<DiffLine> lines = LineDiff.Compute(leftLines, rightLines, cancellationToken);
        IReadOnlyList<DiffHunk> hunks = LineDiff.Hunks(lines, right.FullPath);
        if (hunks.Count == 0)
        {
            Finish(context, left, right, await SameLinesNoteAsync(context, left, leftFormat, right, rightFormat, cancellationToken).ConfigureAwait(false));
            return;
        }

        int added = lines.Count(l => l.Kind == DiffLineKind.Added);
        int removed = lines.Count(l => l.Kind == DiffLineKind.Removed);
        Differences differ = new(leftFormat, rightFormat);
        string? note = (differ.Endings, differ.Encoding) switch
        {
            (true, true) => $"The line endings and the encoding also differ ({differ.EndingNames}; {differ.EncodingNames})",
            (true, false) => $"Line endings also differ ({differ.EndingNames})",
            (false, true) => $"The encoding also differs ({differ.EncodingNames})",
            _ => null,
        };
        context.Out.Write(new DiffDocument(left.FullPath, right.FullPath, hunks, note));
        context.Out.Summary($"{PathParts.Count(hunks.Count, "change")}: +{added} −{removed} {(added + removed == 1 ? "line" : "lines")}");
    }

    private static async Task<FileEntry> RequireAsync(CommandContext context, string path, CancellationToken cancellationToken)
    {
        FileEntry entry = await context.Files.GetAsync(path, cancellationToken).ConfigureAwait(false)
            ?? throw new CommandException($"There is no file {path}.", "files.not-found");
        return entry.IsFolder
            ? throw new CommandException($"{path} is a folder; Compare takes two files.", "files.not-a-file", $"To see what is in it: `List {PathText.Value(path)}`")
            : entry;
    }

    /// <summary>No hunks: the lines read the same, so the line ends, the encoding or the last line end can differ, or
    /// bytes that aren't valid text and read the same on both sides (U+FFFD). No cause is named before it is checked:
    /// with one encoding, the bytes other than line ends must match.</summary>
    private static async Task<string?> SameLinesNoteAsync(CommandContext context, FileEntry left, TextFormat leftFormat, FileEntry right,
        TextFormat rightFormat, CancellationToken cancellationToken)
    {
        if (left.Length == right.Length)
        {
            using Stream leftContent = await FileContent.OpenAsync(context, left.FullPath, cancellationToken).ConfigureAwait(false);
            using Stream rightContent = await FileContent.OpenAsync(context, right.FullPath, cancellationToken).ConfigureAwait(false);
            if (await SameBytesAsync(leftContent, [], rightContent, [], cancellationToken).ConfigureAwait(false))
            {
                return null;
            }
        }

        if (leftFormat.CodePage == rightFormat.CodePage
            && !await SameTextAsync(context, left, leftFormat, right, rightFormat, cancellationToken).ConfigureAwait(false))
        {
            return $"The files differ in bytes that aren't valid {leftFormat.EncodingName.Replace(" with BOM", string.Empty, StringComparison.Ordinal)} text";
        }

        Differences differ = new(leftFormat, rightFormat);
        switch (differ.Endings, differ.Encoding)
        {
            case (true, true):
                return $"Only the line endings and the encoding differ ({differ.EndingNames}; {differ.EncodingNames})";
            case (true, false):
                return $"Only line endings differ ({differ.EndingNames})";
            case (false, true):
                return $"Only the encoding differs ({differ.EncodingNames})";
        }

        // Uniform line ends of one kind can only differ after the last line; mixed ones can differ anywhere.
        return left.Length != right.Length && leftFormat.LineEnding != LineEnding.Mixed && rightFormat.LineEnding != LineEnding.Mixed
            ? "Only the line end after the last line differs"
            : "Only line endings differ";
    }

    /// <summary>True when two files in one encoding hold the same code units once their byte order marks and their CR
    /// and LF units are left out.</summary>
    private static async Task<bool> SameTextAsync(CommandContext context, FileEntry left, TextFormat leftFormat, FileEntry right,
        TextFormat rightFormat, CancellationToken cancellationToken)
    {
        using Stream leftContent = await FileContent.OpenAsync(context, left.FullPath, cancellationToken).ConfigureAwait(false);
        using Stream rightContent = await FileContent.OpenAsync(context, right.FullPath, cancellationToken).ConfigureAwait(false);
        TextUnits a = await TextUnits.StartAsync(leftContent, leftFormat, cancellationToken).ConfigureAwait(false);
        TextUnits b = await TextUnits.StartAsync(rightContent, rightFormat, cancellationToken).ConfigureAwait(false);
        while (true)
        {
            int unit = await a.NextAsync(cancellationToken).ConfigureAwait(false);
            if (unit != await b.NextAsync(cancellationToken).ConfigureAwait(false))
            {
                return false;
            }

            if (unit < 0)
            {
                return true;
            }
        }
    }

    private static void Finish(CommandContext context, FileEntry left, FileEntry right, string? note)
    {
        if (note is null)
        {
            context.Out.Message(Severity.Info, "The files are the same.");
            context.Out.Summary("The files are the same");
            return;
        }

        context.Out.Write(new DiffDocument(left.FullPath, right.FullPath, [], note));
        context.Out.Summary(note);
    }

    private async Task<IReadOnlyList<string>> ReadLinesAsync(CommandContext context, FileEntry entry, Stream content, TextFormat format,
        CancellationToken cancellationToken)
    {
        if (entry.Length > MaxBytes)
        {
            throw TooLarge(entry, $"it is {PathParts.Size(entry.Length ?? 0)}");
        }

        using TextReader reader = await FileContent.ReaderAsync(context, entry.FullPath, content, format, cancellationToken).ConfigureAwait(false);
        var lines = new List<string>();
        while (await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false) is { } line)
        {
            if (lines.Count == MaxLines)
            {
                throw TooLarge(entry, string.Create(CultureInfo.InvariantCulture, $"it has more than {MaxLines:N0} lines"));
            }

            lines.Add(line);
        }

        return lines;
    }

    private CommandException TooLarge(FileEntry entry, string why) =>
        new(string.Create(CultureInfo.InvariantCulture,
            $"{entry.Name} is too large to compare: {why}. Compare takes files up to {PathParts.Size(MaxBytes)} and {MaxLines:N0} lines."),
            "files.too-large-to-compare");

    /// <summary>Compares the rest of two streams after their heads, stopping at the first difference.</summary>
    private static async Task<bool> SameBytesAsync(Stream left, byte[] leftHead, Stream right, byte[] rightHead, CancellationToken cancellationToken)
    {
        int common = Math.Min(leftHead.Length, rightHead.Length);
        if (!leftHead.AsSpan(0, common).SequenceEqual(rightHead.AsSpan(0, common)))
        {
            return false;
        }

        // Line the streams up: the longer head's extra bytes are compared against the other stream first.
        var leftRest = new ChainedReader(leftHead.AsMemory(common), left);
        var rightRest = new ChainedReader(rightHead.AsMemory(common), right);
        byte[] a = new byte[81_920];
        byte[] b = new byte[81_920];
        while (true)
        {
            int readA = await leftRest.ReadAsync(a, cancellationToken).ConfigureAwait(false);
            int readB = await rightRest.ReadAsync(b.AsMemory(0, Math.Max(readA, 1)), cancellationToken).ConfigureAwait(false);
            if (readA != readB || !a.AsSpan(0, readA).SequenceEqual(b.AsSpan(0, readB)))
            {
                return false;
            }

            if (readA == 0)
            {
                return true;
            }
        }
    }

    /// <summary>How two text formats differ: the kind of line end (when both have one) and the encoding.</summary>
    private readonly record struct Differences(TextFormat Left, TextFormat Right)
    {
        public bool Endings => Left.LineEnding != Right.LineEnding && Left.LineEnding != LineEnding.None && Right.LineEnding != LineEnding.None;

        public bool Encoding => !string.Equals(Left.EncodingName, Right.EncodingName, StringComparison.Ordinal);

        public string EndingNames => $"{FileContent.Ending(Left.LineEnding)}, {FileContent.Ending(Right.LineEnding)}";

        public string EncodingNames => $"{Left.EncodingName}, {Right.EncodingName}";
    }

    /// <summary>A text file's code units after its byte order mark, without CR and LF: bytes, or 16-bit units for
    /// UTF-16 (code pages 1200 and 1201).</summary>
    private sealed class TextUnits
    {
        private readonly byte[] _buffer = new byte[81_920];
        private readonly Stream _stream;
        private readonly int _size;
        private readonly bool _bigEndian;
        private int _at;
        private int _count;
        private bool _ended;

        private TextUnits(Stream stream, int size, bool bigEndian)
        {
            _stream = stream;
            _size = size;
            _bigEndian = bigEndian;
        }

        public static async Task<TextUnits> StartAsync(Stream stream, TextFormat format, CancellationToken cancellationToken)
        {
            int size = format.CodePage is 1200 or 1201 ? 2 : 1;
            if (format.HasBom)
            {
                int bom = format.CodePage == 65001 ? 3 : 2;
                await stream.ReadAtLeastAsync(new byte[bom], bom, throwOnEndOfStream: false, cancellationToken).ConfigureAwait(false);
            }

            return new TextUnits(stream, size, format.CodePage == 1201);
        }

        /// <summary>The next unit that isn't CR or LF, or -1 at the end. An odd last byte of UTF-16 is a unit of its own,
        /// above 0xFFFF.</summary>
        public async ValueTask<int> NextAsync(CancellationToken cancellationToken)
        {
            while (true)
            {
                if (_count - _at < _size && !_ended)
                {
                    int kept = _count - _at;
                    Array.Copy(_buffer, _at, _buffer, 0, kept);
                    int read = await _stream.ReadAtLeastAsync(_buffer.AsMemory(kept), _size, throwOnEndOfStream: false, cancellationToken).ConfigureAwait(false);
                    (_at, _count, _ended) = (0, kept + read, read < _size);
                }

                if (_at == _count)
                {
                    return -1;
                }

                if (_count - _at < _size)
                {
                    _at = _count;
                    return 0x10000 | _buffer[_count - 1];
                }

                int unit = _size == 1 ? _buffer[_at]
                    : _bigEndian ? (_buffer[_at] << 8) | _buffer[_at + 1]
                    : _buffer[_at] | (_buffer[_at + 1] << 8);
                _at += _size;
                if (unit is not (0x0D or 0x0A))
                {
                    return unit;
                }
            }
        }
    }

    /// <summary>Reads a buffered part first, then a stream, filling each request as far as both allow.</summary>
    private sealed class ChainedReader(ReadOnlyMemory<byte> first, Stream rest)
    {
        private ReadOnlyMemory<byte> _first = first;

        public async Task<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken)
        {
            int filled = 0;
            if (!_first.IsEmpty)
            {
                int take = Math.Min(_first.Length, buffer.Length);
                _first[..take].CopyTo(buffer);
                _first = _first[take..];
                filled = take;
            }

            if (filled < buffer.Length)
            {
                filled += await rest.ReadAtLeastAsync(buffer[filled..], buffer.Length - filled, throwOnEndOfStream: false, cancellationToken).ConfigureAwait(false);
            }

            return filled;
        }
    }
}
