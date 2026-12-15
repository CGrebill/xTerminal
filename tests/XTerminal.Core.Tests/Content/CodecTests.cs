using System.Text;
using XTerminal.Core.Content;
using XTerminal.Extensibility;

namespace XTerminal.Core.Tests.Content;

/// <summary>The shared text codec (§7.7) and the image headers (R-013).</summary>
public sealed class CodecTests
{
    private static readonly TextFileCodec Codec = new(1252);

    [Theory]
    [InlineData("utf-8", "UTF-8", LineEnding.Lf)]
    [InlineData("utf-8 bom", "UTF-8 with BOM", LineEnding.CrLf)]
    [InlineData("utf-16 le bom", "UTF-16 LE", LineEnding.Lf)]
    [InlineData("utf-16 be bom", "UTF-16 BE", LineEnding.Cr)]
    [InlineData("utf-16 le", "UTF-16 LE", LineEnding.CrLf)]
    [InlineData("ansi", "ANSI (1252)", LineEnding.Lf)]
    [InlineData("oem 850", "ANSI (1252)", LineEnding.CrLf)]
    [InlineData("empty", "UTF-8", LineEnding.None)]
    [InlineData("mixed", "UTF-8", LineEnding.Mixed)]
    public void Codec_detects(string fixture, string encoding, LineEnding ending)
    {
        ContentSniff sniff = Codec.Sniff(Fixture(fixture), wholeFile: true);

        Assert.Equal(ContentKind.Text, sniff.Kind);
        Assert.Equal(encoding, sniff.Text!.EncodingName);
        Assert.Equal(ending, sniff.Text.LineEnding);
        Assert.Equal(fixture.EndsWith("bom", StringComparison.Ordinal), sniff.Text.HasBom);
    }

    [Fact]
    public void Codec_reads_ansi_and_reads_oem_as_ansi()
    {
        Assert.Equal(["café"], Lines(Fixture("ansi")));

        // §7.7: OEM can't be told from ANSI by its bytes, so an OEM 850 é (0x82) reads as 1252's low quote.
        Assert.Equal(["caf‚", "x"], Lines(Fixture("oem 850")));
    }

    [Fact]
    public void Codec_binary_threshold()
    {
        byte[] text = Filled(9000, (byte)'a');
        text[7999] = 0;
        Assert.Equal(new ContentSniff(ContentKind.Binary, Reason: "NUL bytes"), Codec.Sniff(text, wholeFile: true));

        text = Filled(9000, (byte)'a');
        text[8001] = 0;
        Assert.Equal(ContentKind.Text, Codec.Sniff(text, wholeFile: true).Kind);

        Assert.Equal(ContentKind.Text, Codec.Sniff(WithControls(10_000, 90), wholeFile: true).Kind);
        Assert.Equal(new ContentSniff(ContentKind.Binary, Reason: "control characters"), Codec.Sniff(WithControls(10_000, 110), wholeFile: true));

        // UTF-16's zero bytes don't make it binary, but U+0000 above 1% does.
        Assert.Equal("UTF-16 LE", Codec.Sniff(Encoding.Unicode.GetBytes(string.Concat(Enumerable.Repeat("hello ", 200))), true).Text?.EncodingName);
        Assert.Equal(ContentKind.Binary, Codec.Sniff([0xFF, 0xFE, .. Encoding.Unicode.GetBytes("ab\0\0cd")], true).Kind);
    }

    [Fact]
    public void Codec_cut_utf8_sequence_at_sample_end_is_valid()
    {
        byte[] file = [.. Filled(Codec.SampleSize - 1, (byte)'a'), .. "€"u8];
        byte[] head = file[..Codec.SampleSize];

        Assert.Equal("UTF-8", Codec.Sniff(head, wholeFile: false).Text?.EncodingName);
        Assert.True(TextFileCodec.IsValidUtf8(head, final: false));
        Assert.False(TextFileCodec.IsValidUtf8(head, final: true));
        Assert.False(TextFileCodec.IsValidUtf8([0x61, 0xC3, 0x28], final: false));
        Assert.Equal("UTF-8", Codec.Sniff(file, wholeFile: false).Text?.EncodingName);

        // A byte that can't start a sequence isn't a cut one.
        byte[] ff = [.. Filled(Codec.SampleSize - 1, (byte)'a'), 0xFF];
        Assert.False(TextFileCodec.IsValidUtf8(ff, final: false));
        Assert.False(TextFileCodec.IsValidUtf8([0x61, 0xC0], final: false));
        Assert.True(TextFileCodec.IsValidUtf8([0x61, 0xF0, 0x9F], final: false));
        Assert.Equal("ANSI (1252)", Codec.Sniff(ff, wholeFile: false).Text?.EncodingName);
    }

    [Fact]
    public void Codec_reader_skips_bom_and_splits_lines()
    {
        Assert.Equal(["one", "two", "three", "four"], Lines([.. Encoding.UTF8.GetPreamble(), .. "one\r\ntwo\nthree\rfour"u8]));
        Assert.Equal(["é", "b"], Lines([.. Encoding.BigEndianUnicode.GetPreamble(), .. Encoding.BigEndianUnicode.GetBytes("é\r\nb")]));
        Assert.Equal(["a", "b"], Lines(Encoding.Unicode.GetBytes("a\nb\n")));
    }

    [Theory]
    [InlineData("BMW notes\nmore\n")]
    [InlineData("GIF89 list\n")]
    [InlineData("GIF8 is a signature\n")]
    [InlineData("GIF89a list of things to buy\n")]
    [InlineData("GIF87a 123456,abcdefghij klm\n")]
    [InlineData("GIF89a 123456!x more\n")]
    [InlineData("RIFF and WEBP aren't enough\n")]
    public void Codec_text_that_looks_like_an_image_signature(string text)
    {
        ContentSniff sniff = Codec.Sniff(Encoding.UTF8.GetBytes(text), wholeFile: true);

        Assert.Equal(ContentKind.Text, sniff.Kind);
        Assert.Equal("UTF-8", sniff.Text?.EncodingName);
    }

    [Theory]
    [InlineData("png", "image/png", 4, 4)]
    [InlineData("gif", "image/gif", 10, 20)]
    [InlineData("gif with colours and an extension", "image/gif", 3, 5)]
    [InlineData("jpeg with exif", "image/jpeg", 64, 48)]
    [InlineData("bmp top-down", "image/bmp", 3, 2)]
    [InlineData("bmp core", "image/bmp", 5, 6)]
    [InlineData("webp vp8", "image/webp", 5, 7)]
    [InlineData("webp vp8l", "image/webp", 9, 11)]
    [InlineData("webp vp8x", "image/webp", 100, 200)]
    public void ImageHeader_reads_sizes(string fixture, string type, int width, int height)
    {
        byte[] image = Image(fixture);

        Assert.True(ImageHeader.TryRead(image, out ImageInfo info));
        Assert.Equal(new ImageInfo(type, width, height), info);
        Assert.True(ImageHeader.TryRead(image, image.Length, out _));
        Assert.Equal(new ContentSniff(ContentKind.Image, MediaType: type, Width: width, Height: height), Codec.Sniff(image, wholeFile: true));
    }

    [Theory]
    [InlineData("png", 20)]
    [InlineData("gif", 8)]
    [InlineData("gif", 20)]
    [InlineData("jpeg with exif", 12)]
    [InlineData("bmp top-down", 20)]
    [InlineData("webp vp8x", 24)]
    public void ImageHeader_refuses_a_truncated_header(string fixture, int length) =>
        Assert.False(ImageHeader.TryRead(Image(fixture).AsSpan(0, length), out _));

    [Fact]
    public void Codec_follows_a_jpeg_past_the_sample_when_given_more()
    {
        byte[] jpeg =
        [
            0xFF, 0xD8, 0xFF, 0xE1, 0xFD, 0xE8, .. new byte[65_000 - 2], 0xFF, 0xE2, 0x07, 0xD0, .. new byte[2_000 - 2],
            0xFF, 0xC0, 0x00, 0x11, 0x08, 0x00, 0x02, 0x00, 0x03, 0x03, 0x01, 0x22, 0x00, 0x02, 0x11, 0x01, 0x03, 0x11, 0x01, 0xFF, 0xD9,
        ];

        Assert.Equal(ContentKind.Binary, Codec.Sniff(jpeg.AsSpan(0, Codec.SampleSize), wholeFile: false).Kind);
        Assert.Equal(new ContentSniff(ContentKind.Image, MediaType: "image/jpeg", Width: 3, Height: 2), Codec.Sniff(jpeg, wholeFile: true));

        // Only a JPEG is followed: anything else is still detected from the sample.
        byte[] text = [.. Filled(Codec.SampleSize, (byte)'a'), 0];
        Assert.Equal(ContentKind.Text, Codec.Sniff(text, wholeFile: true).Kind);
    }

    [Fact]
    public void ImageHeader_checks_more_than_the_signature()
    {
        byte[] bmp = Image("bmp top-down");
        Assert.False(ImageHeader.TryRead(bmp, bmp.Length + 1, out _));

        // A JPEG whose markers don't chain.
        Assert.False(ImageHeader.TryRead([0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x04, 0x00, 0x00, 0x41, 0x42, 0x43], out _));
        Assert.True(ImageLimits.Fits(16_384, 2_000, ImageLimits.MaxBytes));
        Assert.False(ImageLimits.Fits(16_385, 1, 1));
        Assert.False(ImageLimits.Fits(10_000, 5_000, 1));
    }

    internal static byte[] Image(string fixture) => fixture switch
    {
        "png" => Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAQAAAAECAYAAACp8Z5+AAAAEklEQVR4nGP4z8DwHxkzkC4AADxAH+HggXe0AAAAAElFTkSuQmCC"),
        "gif" => [.. "GIF89a"u8, 10, 0, 20, 0, 0, 0, 0, 0x2C, 0, 0, 0, 0, 10, 0, 20, 0, 0, 2, 2, 0x44, 0x01, 0, 0x3B],
        "gif with colours and an extension" =>
            [.. "GIF87a"u8, 3, 0, 5, 0, 0x80, 0, 0, 0, 0, 0, 0xFF, 0xFF, 0xFF, 0x21, 0xF9, 4, 0, 0, 0, 0, 0, 0x3B],
        "jpeg with exif" =>
        [
            0xFF, 0xD8,
            0xFF, 0xE1, 0x00, 0x08, .. "Exif"u8, 0x00, 0x00,
            0xFF, 0xC0, 0x00, 0x11, 0x08, 0x00, 0x30, 0x00, 0x40, 0x03, 0x01, 0x22, 0x00, 0x02, 0x11, 0x01, 0x03, 0x11, 0x01,
            0xFF, 0xD9,
        ],
        "bmp top-down" => Bmp(40, 3, -2),
        "bmp core" => Bmp(12, 5, 6),
        "webp vp8" => WebP("VP8 ", [0x10, 0x02, 0x00, 0x9D, 0x01, 0x2A, 5, 0, 7, 0]),
        "webp vp8l" => WebP("VP8L", [0x2F, .. BitConverter.GetBytes((uint)((9 - 1) | ((11 - 1) << 14))), 0, 0, 0, 0, 0]),
        "webp vp8x" => WebP("VP8X", [0, 0, 0, 0, 99, 0, 0, 199, 0, 0]),
        _ => throw new ArgumentOutOfRangeException(nameof(fixture)),
    };

    private static byte[] Bmp(int header, int width, int height)
    {
        int length = 14 + header + 16;
        var bytes = new byte[length];
        "BM"u8.CopyTo(bytes);
        BitConverter.GetBytes(length).CopyTo(bytes, 2);
        BitConverter.GetBytes(14 + header).CopyTo(bytes, 10);
        BitConverter.GetBytes(header).CopyTo(bytes, 14);
        if (header == 12)
        {
            BitConverter.GetBytes((ushort)width).CopyTo(bytes, 18);
            BitConverter.GetBytes((ushort)height).CopyTo(bytes, 20);
        }
        else
        {
            BitConverter.GetBytes(width).CopyTo(bytes, 18);
            BitConverter.GetBytes(height).CopyTo(bytes, 22);
        }

        return bytes;
    }

    private static byte[] WebP(string chunk, byte[] data) =>
        [.. "RIFF"u8, .. BitConverter.GetBytes(4 + 8 + data.Length), .. "WEBP"u8, .. Encoding.ASCII.GetBytes(chunk), .. BitConverter.GetBytes(data.Length), .. data];

    private static byte[] Fixture(string name)
    {
        Encoding oem = CodePagesEncodingProvider.Instance.GetEncoding(850)!;
        return name switch
        {
            "utf-8" => Encoding.UTF8.GetBytes("héllo\nworld\n"),
            "utf-8 bom" => [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes("a\r\nb\r\n")],
            "utf-16 le bom" => [.. Encoding.Unicode.GetPreamble(), .. Encoding.Unicode.GetBytes("a\nb")],
            "utf-16 be bom" => [.. Encoding.BigEndianUnicode.GetPreamble(), .. Encoding.BigEndianUnicode.GetBytes("a\rb\r")],
            "utf-16 le" => Encoding.Unicode.GetBytes("hello world\r\n"),
            "ansi" => [0x63, 0x61, 0x66, 0xE9, 0x0A],
            "oem 850" => oem.GetBytes("café\r\nx"),
            "empty" => [],
            "mixed" => "a\r\nb\nc"u8.ToArray(),
            _ => throw new ArgumentOutOfRangeException(nameof(name)),
        };
    }

    private static List<string> Lines(byte[] content)
    {
        ContentSniff sniff = Codec.Sniff(content, wholeFile: true);
        using TextReader reader = Codec.CreateReader(new MemoryStream(content), sniff.Text!);
        var lines = new List<string>();
        while (reader.ReadLine() is { } line)
        {
            lines.Add(line);
        }

        return lines;
    }

    private static byte[] Filled(int length, byte value)
    {
        var bytes = new byte[length];
        Array.Fill(bytes, value);
        return bytes;
    }

    private static byte[] WithControls(int length, int controls)
    {
        byte[] bytes = Filled(length, (byte)'a');
        for (int i = 0; i < controls; i++)
        {
            bytes[(i * 89) + 10] = 0x01;
        }

        return bytes;
    }
}
