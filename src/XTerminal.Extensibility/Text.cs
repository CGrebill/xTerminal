namespace XTerminal.Extensibility;

/// <summary>How a text file's lines end (architecture §7.7).</summary>
public enum LineEnding
{
    /// <summary>No line end was seen.</summary>
    None,

    /// <summary><c>\r\n</c> only.</summary>
    CrLf,

    /// <summary><c>\n</c> only.</summary>
    Lf,

    /// <summary><c>\r</c> only.</summary>
    Cr,

    /// <summary>More than one kind.</summary>
    Mixed,
}

/// <summary>What a file's content is (architecture §6.3, §7.7).</summary>
public enum ContentKind
{
    /// <summary>Text in a detected encoding.</summary>
    Text,

    /// <summary>An image whose header validates (R-013).</summary>
    Image,

    /// <summary>Anything else (§6.3's binary rule).</summary>
    Binary,
}

/// <summary>A text file's encoding and line ends (architecture §7.7). Preview API (D-032, AQ-34).</summary>
/// <param name="EncodingName">The encoding for display: <c>UTF-8</c>, <c>UTF-8 with BOM</c>, <c>UTF-16 LE</c>,
/// <c>UTF-16 BE</c>, <c>ANSI (1252)</c>.</param>
/// <param name="CodePage">The encoding's code page (65001 for UTF-8, 1200 for UTF-16 LE, 1201 for UTF-16 BE).</param>
/// <param name="HasBom">True when the file starts with a byte order mark.</param>
/// <param name="LineEnding">How its lines end, as far as the sample shows.</param>
public sealed record TextFormat(string EncodingName, int CodePage, bool HasBom, LineEnding LineEnding);

/// <summary>What the codec found at the start of a file (architecture §6.3, §7.7). Preview API (D-032, AQ-34).</summary>
/// <param name="Kind">Text, an image or binary.</param>
/// <param name="Text">The text format; set only for <see cref="ContentKind.Text"/>.</param>
/// <param name="MediaType">The image's media type (<c>image/png</c>); set only for <see cref="ContentKind.Image"/>.</param>
/// <param name="Width">The image's width in pixels, from its header.</param>
/// <param name="Height">The image's height in pixels, from its header.</param>
/// <param name="Reason">Why the content is binary (<c>NUL bytes</c>, <c>control characters</c>); null otherwise.</param>
public sealed record ContentSniff(ContentKind Kind, TextFormat? Text = null, string? MediaType = null, int? Width = null,
    int? Height = null, string? Reason = null);

/// <summary>The one text codec shared by <c>View</c>, <c>Compare</c>, <c>Find "text"</c> and, later, the Editor
/// (architecture §7.7). Commands reach it as <see cref="CommandContext.Text"/>. Preview API (D-032, AQ-34).</summary>
public interface ITextFileCodec
{
    /// <summary>How many bytes from the start of a file <see cref="Sniff"/> looks at.</summary>
    int SampleSize { get; }

    /// <summary>Detects what a file holds from its first bytes. Pure: it reads nothing else.</summary>
    /// <param name="head">The first <see cref="SampleSize"/> bytes of the file, or all of it when it is shorter. More may
    /// be given: only a JPEG's markers are followed past the sample, since its frame header can come after a long run of
    /// metadata; everything else is detected from the sample.</param>
    /// <param name="wholeFile">True when <paramref name="head"/> is the whole file, so a sequence cut at its end is
    /// invalid rather than cut by the sample.</param>
    ContentSniff Sniff(ReadOnlySpan<byte> head, bool wholeFile);

    /// <summary>A reader over text content in a detected format. It skips the byte order mark, and
    /// <see cref="TextReader.ReadLine"/> returns lines without their ends (<c>\r\n</c>, <c>\n</c> or <c>\r</c>).</summary>
    /// <param name="content">The content, positioned at its start. The reader disposes it.</param>
    /// <param name="format">The format <see cref="Sniff"/> found.</param>
    TextReader CreateReader(Stream content, TextFormat format);
}
