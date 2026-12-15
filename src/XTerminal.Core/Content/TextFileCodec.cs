using System.Globalization;
using System.Text;
using System.Text.Unicode;
using XTerminal.Extensibility;

namespace XTerminal.Core.Content;

/// <summary>The shared text codec (architecture §7.7, §6.3). Detection runs in §7.7's order: a byte order mark, an image
/// header that validates, UTF-16 without a byte order mark, the binary rule, UTF-8 validity, and otherwise the ANSI code
/// page. A file in the OEM code page can't be told from ANSI by its bytes, so it reads as ANSI. Saving is the Editor's
/// (S7).</summary>
public sealed class TextFileCodec : ITextFileCodec
{
    /// <summary>The binary rule looks for a NUL byte this far (git's rule).</summary>
    private const int _nulWindow = 8000;

    /// <summary>UTF-16 without a byte order mark is detected from this many bytes.</summary>
    private const int _utf16Window = 4096;

    static TextFileCodec() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

    /// <summary>A codec that reads 8-bit text that isn't UTF-8 in the culture's ANSI code page.</summary>
    public TextFileCodec()
        : this(CultureInfo.CurrentCulture.TextInfo.ANSICodePage)
    {
    }

    /// <summary>A codec that reads 8-bit text that isn't UTF-8 in the given ANSI code page.</summary>
    /// <param name="ansiCodePage">The system's ANSI code page (Windows: <c>GetACP()</c>). An unknown one falls back to
    /// 1252.</param>
    public TextFileCodec(int ansiCodePage)
    {
        AnsiCodePage = IsKnownCodePage(ansiCodePage) ? ansiCodePage : 1252;
    }

    /// <summary>The ANSI code page in use.</summary>
    public int AnsiCodePage { get; }

    /// <inheritdoc/>
    public int SampleSize => 65_536;

    /// <inheritdoc/>
    public ContentSniff Sniff(ReadOnlySpan<byte> head, bool wholeFile)
    {
        // A JPEG's frame header can follow more than a sample of metadata (Photoshop, XMP, ICC): given more, the markers
        // are followed through all of it.
        if (head.Length > SampleSize && head.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xD8, 0xFF]) && ImageHeader.TryRead(head, out ImageInfo jpeg))
        {
            return new ContentSniff(ContentKind.Image, MediaType: jpeg.MediaType, Width: jpeg.Width, Height: jpeg.Height);
        }

        if (head.Length > SampleSize)
        {
            head = head[..SampleSize];
            wholeFile = false;
        }

        // 1. A byte order mark. A UTF-32 one isn't looked for: its NUL bytes make the file binary.
        if (head.StartsWith((ReadOnlySpan<byte>)[0xEF, 0xBB, 0xBF]))
        {
            return Text("UTF-8 with BOM", 65001, true, Endings8(head[3..]));
        }

        if (head.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xFE]))
        {
            return Utf16(head[2..], bigEndian: false, bom: true);
        }

        if (head.StartsWith((ReadOnlySpan<byte>)[0xFE, 0xFF]))
        {
            return Utf16(head[2..], bigEndian: true, bom: true);
        }

        // 2. An image header that validates; one that doesn't falls through, so "BMW notes" is text.
        if (ImageHeader.TryRead(head, wholeFile ? head.Length : null, out ImageInfo image))
        {
            return new ContentSniff(ContentKind.Image, MediaType: image.MediaType, Width: image.Width, Height: image.Height);
        }

        // 3. UTF-16 without a byte order mark.
        if (LooksLikeUtf16(head, out bool bigEndian))
        {
            return Utf16(head, bigEndian, bom: false);
        }

        // 4. The binary rule for 8-bit text.
        if (head[..Math.Min(head.Length, _nulWindow)].Contains((byte)0))
        {
            return new ContentSniff(ContentKind.Binary, Reason: "NUL bytes");
        }

        int controls = 0;
        foreach (byte b in head)
        {
            if (IsControl(b))
            {
                controls++;
            }
        }

        if (controls * 100L > head.Length)
        {
            return new ContentSniff(ContentKind.Binary, Reason: "control characters");
        }

        // 5. UTF-8, then 6. the ANSI code page.
        return IsValidUtf8(head, wholeFile)
            ? Text("UTF-8", 65001, false, Endings8(head))
            : Text(string.Create(CultureInfo.InvariantCulture, $"ANSI ({AnsiCodePage})"), AnsiCodePage, false, Endings8(head));
    }

    /// <inheritdoc/>
    public TextReader CreateReader(Stream content, TextFormat format)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(format);
        (Encoding encoding, int bom) = format.CodePage switch
        {
            65001 => ((Encoding)new UTF8Encoding(false), 3),
            1200 => (new UnicodeEncoding(bigEndian: false, byteOrderMark: false), 2),
            1201 => (new UnicodeEncoding(bigEndian: true, byteOrderMark: false), 2),
            _ => (Encoding.GetEncoding(format.CodePage), 0),
        };

        if (format.HasBom)
        {
            Span<byte> skipped = stackalloc byte[3];
            content.ReadAtLeast(skipped[..bom], bom, throwOnEndOfStream: false);
        }

        return new StreamReader(content, encoding, detectEncodingFromByteOrderMarks: false, bufferSize: 65_536, leaveOpen: false);
    }

    /// <summary>True when the bytes are valid UTF-8. Unless <paramref name="final"/>, a sequence cut at the end counts as
    /// valid, since more bytes may follow. S4's output decoder reuses this check.</summary>
    /// <param name="bytes">The bytes.</param>
    /// <param name="final">True when nothing follows the bytes.</param>
    public static bool IsValidUtf8(ReadOnlySpan<byte> bytes, bool final)
    {
        if (Utf8.IsValid(bytes))
        {
            return true;
        }

        if (final)
        {
            return false;
        }

        // Drop an incomplete sequence at the end: a lead byte with fewer continuation bytes than it needs.
        for (int back = 1; back <= Math.Min(3, bytes.Length); back++)
        {
            byte b = bytes[^back];
            if ((b & 0xC0) == 0x80)
            {
                continue;
            }

            // Only C2-DF, E0-EF and F0-F4 start a sequence; any other byte can't begin one, so it isn't a cut sequence.
            int needed = b switch
            {
                >= 0xC2 and <= 0xDF => 2,
                >= 0xE0 and <= 0xEF => 3,
                >= 0xF0 and <= 0xF4 => 4,
                _ => 0,
            };
            return needed > back && Utf8.IsValid(bytes[..^back]);
        }

        return false;
    }

    private static bool IsKnownCodePage(int codePage)
    {
        try
        {
            return codePage > 0 && Encoding.GetEncoding(codePage) is not null;
        }
        catch (Exception e) when (e is ArgumentException or NotSupportedException)
        {
            return false;
        }
    }

    /// <summary>Control characters other than TAB, LF, CR, FF, BS and ESC (§6.3).</summary>
    private static bool IsControl(int c) => (c < 0x20 && c is not (0x09 or 0x0A or 0x0D or 0x0C or 0x08 or 0x1B)) || c == 0x7F;

    private static ContentSniff Text(string name, int codePage, bool bom, LineEnding endings) =>
        new(ContentKind.Text, new TextFormat(name, codePage, bom, endings));

    /// <summary>At least 90% of one side's bytes are 0 and fewer than 10% of the other side's are, in the first 4 KB.</summary>
    private static bool LooksLikeUtf16(ReadOnlySpan<byte> head, out bool bigEndian)
    {
        ReadOnlySpan<byte> window = head[..(Math.Min(head.Length, _utf16Window) & ~1)];
        int pairs = window.Length / 2;
        bigEndian = false;
        if (pairs < 2)
        {
            return false;
        }

        int evenZeros = 0;
        int oddZeros = 0;
        for (int i = 0; i < window.Length; i += 2)
        {
            evenZeros += window[i] == 0 ? 1 : 0;
            oddZeros += window[i + 1] == 0 ? 1 : 0;
        }

        if (oddZeros * 10 >= pairs * 9 && evenZeros * 10 < pairs)
        {
            return true;
        }

        bigEndian = true;
        return evenZeros * 10 >= pairs * 9 && oddZeros * 10 < pairs;
    }

    /// <summary>UTF-16 text, unless U+0000 or unpaired surrogates are more than 1% of the sample.</summary>
    private static ContentSniff Utf16(ReadOnlySpan<byte> body, bool bigEndian, bool bom)
    {
        int units = body.Length / 2;
        int bad = 0;
        int cr = 0;
        int lf = 0;
        int crlf = 0;
        for (int i = 0; i < units; i++)
        {
            char c = Unit(body, i, bigEndian);
            if (c == '\0')
            {
                bad++;
            }
            else if (char.IsHighSurrogate(c))
            {
                if (i + 1 < units && char.IsLowSurrogate(Unit(body, i + 1, bigEndian)))
                {
                    i++;
                }
                else if (i + 1 < units)
                {
                    bad++;
                }
            }
            else if (char.IsLowSurrogate(c))
            {
                bad++;
            }
            else if (c == '\r')
            {
                if (i + 1 < units && Unit(body, i + 1, bigEndian) == '\n')
                {
                    crlf++;
                    i++;
                }
                else if (i + 1 < units)
                {
                    cr++;
                }
            }
            else if (c == '\n')
            {
                lf++;
            }
        }

        if (bad * 100L > units)
        {
            return new ContentSniff(ContentKind.Binary, Reason: "NUL characters");
        }

        return Text(bigEndian ? "UTF-16 BE" : "UTF-16 LE", bigEndian ? 1201 : 1200, bom, Endings(crlf, lf, cr));
    }

    private static char Unit(ReadOnlySpan<byte> body, int index, bool bigEndian) =>
        bigEndian ? (char)((body[2 * index] << 8) | body[(2 * index) + 1]) : (char)(body[2 * index] | (body[(2 * index) + 1] << 8));

    private static LineEnding Endings8(ReadOnlySpan<byte> text)
    {
        int cr = 0;
        int lf = 0;
        int crlf = 0;
        for (int i = 0; i < text.Length; i++)
        {
            if (text[i] == '\r')
            {
                if (i + 1 < text.Length && text[i + 1] == '\n')
                {
                    crlf++;
                    i++;
                }
                else if (i + 1 < text.Length)
                {
                    cr++;
                }
                else
                {
                    // A CR at the end of the sample may be the start of a CRLF: counted only when nothing else was seen.
                    cr += crlf + lf == 0 ? 1 : 0;
                }
            }
            else if (text[i] == '\n')
            {
                lf++;
            }
        }

        return Endings(crlf, lf, cr);
    }

    private static LineEnding Endings(int crlf, int lf, int cr) => (crlf > 0, lf > 0, cr > 0) switch
    {
        (false, false, false) => LineEnding.None,
        (true, false, false) => LineEnding.CrLf,
        (false, true, false) => LineEnding.Lf,
        (false, false, true) => LineEnding.Cr,
        _ => LineEnding.Mixed,
    };
}
