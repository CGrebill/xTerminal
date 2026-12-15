using System.Text;
using XTerminal.Core.Content;

namespace XTerminal.Core.Processes;

/// <summary>Splits a stream's raw bytes into units at LF and CR and decodes each unit on its own (§7.3, D-083 item 2):
/// with the profile's encoding when there is one, else as UTF-8 when the bytes are valid UTF-8, else in the console's
/// OEM code page. LF and CR are never part of a multi-byte character in UTF-8 or the OEM code pages, so the split is
/// safe before decoding. An open unit over <see cref="MaxUnitBytes"/> is passed on in pieces cut at a character
/// boundary.</summary>
internal sealed class OutputDecoder
{
    /// <summary>The longest open unit kept before a piece of it is passed on.</summary>
    public const int MaxUnitBytes = 64 * 1024;

    private static readonly Encoding Utf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: false);

    private readonly Encoding? _encoding;
    private readonly int _oemCodePage;
    private readonly int _maxUnitBytes;
    private byte[] _open = new byte[256];
    private int _openLength;
    private Encoding? _oem;

    static OutputDecoder() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

    /// <summary>Creates a decoder.</summary>
    /// <param name="encoding">The profile's encoding, or null for UTF-8 else OEM.</param>
    /// <param name="oemCodePage">The console's OEM code page.</param>
    /// <param name="maxUnitBytes">The longest open unit; for tests.</param>
    public OutputDecoder(Encoding? encoding, int oemCodePage, int maxUnitBytes = MaxUnitBytes)
    {
        _encoding = encoding;
        _oemCodePage = oemCodePage;
        _maxUnitBytes = Math.Max(4, maxUnitBytes);
    }

    /// <summary>True while bytes of an unfinished unit are kept.</summary>
    public bool HasOpenUnit => _openLength > 0;

    /// <summary>Decodes the finished units in <paramref name="bytes"/> and keeps the rest as the open unit.</summary>
    /// <param name="bytes">The bytes just read.</param>
    /// <param name="onText">Receives the text of each finished unit, line end included.</param>
    public void Feed(ReadOnlySpan<byte> bytes, Action<string> onText)
    {
        while (bytes.Length > 0)
        {
            int end = bytes.IndexOfAny((byte)'\n', (byte)'\r');
            if (end < 0)
            {
                Keep(bytes, onText);
                return;
            }

            Keep(bytes[..(end + 1)], onText);
            onText(DecodeFinal(_open.AsSpan(0, _openLength)));
            _openLength = 0;
            bytes = bytes[(end + 1)..];
        }
    }

    /// <summary>The open unit decoded by the same rule, with a UTF-8 sequence cut at its end left out; empty when there
    /// is none. It is decoded again when it finishes.</summary>
    public string DecodeOpen()
    {
        if (_openLength == 0)
        {
            return string.Empty;
        }

        ReadOnlySpan<byte> open = _open.AsSpan(0, _openLength);
        if (_encoding is not null)
        {
            return _encoding.GetString(open);
        }

        if (TextFileCodec.IsValidUtf8(open, final: false))
        {
            return Utf8.GetString(open[..CompleteLength(open)]);
        }

        return Oem.GetString(open);
    }

    /// <summary>At the end of the stream: the open unit as a finished one, or null when there is none.</summary>
    public string? Flush()
    {
        if (_openLength == 0)
        {
            return null;
        }

        string text = DecodeFinal(_open.AsSpan(0, _openLength));
        _openLength = 0;
        return text;
    }

    private Encoding Oem => _oem ??= OemEncoding(_oemCodePage);

    private static Encoding OemEncoding(int codePage)
    {
        try
        {
            return Encoding.GetEncoding(codePage > 0 ? codePage : 437);
        }
        catch (Exception e) when (e is ArgumentException or NotSupportedException)
        {
            return Encoding.GetEncoding(437);
        }
    }

    private string DecodeFinal(ReadOnlySpan<byte> unit) =>
        _encoding is not null ? _encoding.GetString(unit)
        : TextFileCodec.IsValidUtf8(unit, final: true) ? Utf8.GetString(unit)
        : Oem.GetString(unit);

    /// <summary>Adds bytes to the open unit; when it grows past the limit, a piece cut at a character boundary is passed on.</summary>
    private void Keep(ReadOnlySpan<byte> bytes, Action<string> onText)
    {
        while (_openLength + bytes.Length > _maxUnitBytes)
        {
            int room = _maxUnitBytes - _openLength;
            Append(bytes[..room]);
            bytes = bytes[room..];
            int cut = Boundary(_open.AsSpan(0, _openLength));
            onText(DecodeFinal(_open.AsSpan(0, cut)));
            _open.AsSpan(cut, _openLength - cut).CopyTo(_open);
            _openLength -= cut;
        }

        Append(bytes);
    }

    private void Append(ReadOnlySpan<byte> bytes)
    {
        if (_openLength + bytes.Length > _open.Length)
        {
            Array.Resize(ref _open, Math.Max(_open.Length * 2, _openLength + bytes.Length));
        }

        bytes.CopyTo(_open.AsSpan(_openLength));
        _openLength += bytes.Length;
    }

    /// <summary>Where to cut a full open unit: before a UTF-8 sequence cut at its end, so no character is split.</summary>
    private int Boundary(ReadOnlySpan<byte> unit)
    {
        if (_encoding is not null)
        {
            return unit.Length;
        }

        int complete = CompleteLength(unit);
        return complete > 0 ? complete : unit.Length;
    }

    /// <summary>The length without an incomplete UTF-8 sequence at the end.</summary>
    private static int CompleteLength(ReadOnlySpan<byte> bytes)
    {
        for (int back = 1; back <= Math.Min(4, bytes.Length); back++)
        {
            byte b = bytes[^back];
            if ((b & 0xC0) == 0x80)
            {
                continue;
            }

            int needed = b switch
            {
                >= 0xC2 and <= 0xDF => 2,
                >= 0xE0 and <= 0xEF => 3,
                >= 0xF0 and <= 0xF4 => 4,
                _ => 0,
            };
            return needed > back ? bytes.Length - back : bytes.Length;
        }

        return bytes.Length;
    }
}
