using System.Buffers.Binary;

namespace XTerminal.Core.Content;

/// <summary>An image's type and size, read from its header.</summary>
/// <param name="MediaType">The media type: <c>image/png</c>, <c>image/jpeg</c>, <c>image/gif</c>, <c>image/bmp</c> or
/// <c>image/webp</c>.</param>
/// <param name="Width">The width in pixels.</param>
/// <param name="Height">The height in pixels.</param>
public sealed record ImageInfo(string MediaType, int Width, int Height);

/// <summary>The largest image xTerminal decodes (R-013, §6.3): bigger ones show their properties instead. Commands check
/// these from the header, and views check them again before decoding.</summary>
public static class ImageLimits
{
    /// <summary>The largest encoded image, in bytes: 16 MB.</summary>
    public const long MaxBytes = 16L * 1024 * 1024;

    /// <summary>The most pixels: 40 megapixels.</summary>
    public const long MaxPixels = 40_000_000;

    /// <summary>The longest side, in pixels.</summary>
    public const int MaxSide = 16_384;

    /// <summary>True when an image of this size may be decoded.</summary>
    /// <param name="width">The width in pixels.</param>
    /// <param name="height">The height in pixels.</param>
    /// <param name="bytes">The encoded size in bytes.</param>
    public static bool Fits(int width, int height, long bytes) =>
        width is > 0 and <= MaxSide && height is > 0 and <= MaxSide && (long)width * height <= MaxPixels && bytes <= MaxBytes;
}

/// <summary>Reads the type and size of a PNG, GIF, JPEG, BMP or WebP image from its first bytes (R-013). Pure. It
/// validates more than the signature, so text that starts with <c>BM</c> or <c>GIF8</c> isn't taken for an image.</summary>
public static class ImageHeader
{
    private static ReadOnlySpan<byte> PngSignature => [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    /// <summary>Reads an image header.</summary>
    /// <param name="head">The first bytes of the file.</param>
    /// <param name="info">The image's type and size.</param>
    /// <returns>True when the bytes start a supported image whose header validates.</returns>
    public static bool TryRead(ReadOnlySpan<byte> head, out ImageInfo info) => TryRead(head, fileLength: null, out info);

    /// <summary>Reads an image header, checking the sizes it declares against the file's length when it is known.</summary>
    /// <param name="head">The first bytes of the file.</param>
    /// <param name="fileLength">The file's length in bytes, or null when only the head is known. A BMP's size field must
    /// equal it; without it, the field must be at least the head's length.</param>
    /// <param name="info">The image's type and size.</param>
    /// <returns>True when the bytes start a supported image whose header validates.</returns>
    public static bool TryRead(ReadOnlySpan<byte> head, long? fileLength, out ImageInfo info)
    {
        (string Type, int Width, int Height)? found = head switch
        {
            _ when head.StartsWith(PngSignature) => Png(head),
            _ when head.StartsWith("GIF87a"u8) || head.StartsWith("GIF89a"u8) => Gif(head),
            [0xFF, 0xD8, 0xFF, ..] => Jpeg(head),
            [(byte)'B', (byte)'M', ..] => Bmp(head, fileLength),
            _ when head.StartsWith("RIFF"u8) && head.Length >= 12 && head[8..12].SequenceEqual("WEBP"u8) => WebP(head),
            _ => null,
        };

        if (found is { } image && image.Width > 0 && image.Height > 0)
        {
            info = new ImageInfo(image.Type, image.Width, image.Height);
            return true;
        }

        info = null!;
        return false;
    }

    private static (string, int, int)? Png(ReadOnlySpan<byte> head)
    {
        // The first chunk is IHDR, 13 bytes long: width and height, big-endian.
        if (head.Length < 24 || BinaryPrimitives.ReadUInt32BigEndian(head[8..]) != 13 || !head[12..16].SequenceEqual("IHDR"u8))
        {
            return null;
        }

        uint width = BinaryPrimitives.ReadUInt32BigEndian(head[16..]);
        uint height = BinaryPrimitives.ReadUInt32BigEndian(head[20..]);
        return width is 0 or > int.MaxValue || height is 0 or > int.MaxValue ? null : ("image/png", (int)width, (int)height);
    }

    private static (string, int, int)? Gif(ReadOnlySpan<byte> head)
    {
        // The screen descriptor, then the global colour table when its flag is set, then the first block: an extension
        // with a known label, or an image descriptor followed by a valid LZW code size. Text such as "GIF89a list" fails.
        if (head.Length < 13)
        {
            return null;
        }

        byte flags = head[10];
        int at = 13 + ((flags & 0x80) != 0 ? 3 << ((flags & 7) + 1) : 0);
        bool valid = at < head.Length && head[at] switch
        {
            0x21 => at + 1 < head.Length && head[at + 1] is 0xF9 or 0xFE or 0xFF or 0x01,
            0x2C => ImageDescriptor(head, at),
            _ => false,
        };
        return valid ? ("image/gif", BinaryPrimitives.ReadUInt16LittleEndian(head[6..]), BinaryPrimitives.ReadUInt16LittleEndian(head[8..])) : null;
    }

    /// <summary>A GIF image descriptor at <paramref name="at"/>: a size that isn't zero, then the local colour table when
    /// its flag is set, then an LZW minimum code size from 2 to 8.</summary>
    private static bool ImageDescriptor(ReadOnlySpan<byte> head, int at)
    {
        if (at + 10 > head.Length
            || BinaryPrimitives.ReadUInt16LittleEndian(head[(at + 5)..]) == 0
            || BinaryPrimitives.ReadUInt16LittleEndian(head[(at + 7)..]) == 0)
        {
            return false;
        }

        byte flags = head[at + 9];
        int codeSize = at + 10 + ((flags & 0x80) != 0 ? 3 << ((flags & 7) + 1) : 0);
        return codeSize < head.Length && head[codeSize] is >= 2 and <= 8;
    }

    private static (string, int, int)? Jpeg(ReadOnlySpan<byte> head)
    {
        // The markers must chain from SOI to a start-of-frame marker, which holds the size.
        int at = 2;
        while (at < head.Length)
        {
            if (head[at] != 0xFF)
            {
                return null;
            }

            while (at < head.Length && head[at] == 0xFF)
            {
                at++;
            }

            if (at >= head.Length)
            {
                return null;
            }

            byte marker = head[at++];
            if (marker is 0x01 or (>= 0xD0 and <= 0xD7))
            {
                continue;
            }

            if (marker is 0xD8 or 0xD9 or 0xDA || at + 2 > head.Length)
            {
                return null;
            }

            int length = BinaryPrimitives.ReadUInt16BigEndian(head[at..]);
            if (length < 2)
            {
                return null;
            }

            bool frame = marker is >= 0xC0 and <= 0xCF and not 0xC4 and not 0xC8 and not 0xCC;
            if (frame)
            {
                if (length < 8 || at + 7 > head.Length)
                {
                    return null;
                }

                return ("image/jpeg", BinaryPrimitives.ReadUInt16BigEndian(head[(at + 5)..]), BinaryPrimitives.ReadUInt16BigEndian(head[(at + 3)..]));
            }

            at += length;
        }

        return null;
    }

    private static (string, int, int)? Bmp(ReadOnlySpan<byte> head, long? fileLength)
    {
        if (head.Length < 26)
        {
            return null;
        }

        uint size = BinaryPrimitives.ReadUInt32LittleEndian(head[2..]);
        uint offset = BinaryPrimitives.ReadUInt32LittleEndian(head[10..]);
        uint header = BinaryPrimitives.ReadUInt32LittleEndian(head[14..]);
        bool sizeMatches = fileLength is { } length ? size == length : size >= head.Length;
        if (header is not (12 or 40 or 108 or 124) || !sizeMatches || offset < 14 + header || offset > size)
        {
            return null;
        }

        if (header == 12)
        {
            return ("image/bmp", BinaryPrimitives.ReadUInt16LittleEndian(head[18..]), BinaryPrimitives.ReadUInt16LittleEndian(head[20..]));
        }

        int width = BinaryPrimitives.ReadInt32LittleEndian(head[18..]);
        int height = BinaryPrimitives.ReadInt32LittleEndian(head[22..]);

        // A negative height is a top-down bitmap.
        return height == int.MinValue ? null : ("image/bmp", width, Math.Abs(height));
    }

    private static (string, int, int)? WebP(ReadOnlySpan<byte> head)
    {
        if (head.Length < 30 || BinaryPrimitives.ReadUInt32LittleEndian(head[4..]) < 22)
        {
            return null;
        }

        ReadOnlySpan<byte> chunk = head[12..16];
        if (chunk.SequenceEqual("VP8 "u8))
        {
            // A key frame: its start code, then 14-bit width and height.
            return head[23] == 0x9D && head[24] == 0x01 && head[25] == 0x2A
                ? ("image/webp", BinaryPrimitives.ReadUInt16LittleEndian(head[26..]) & 0x3FFF, BinaryPrimitives.ReadUInt16LittleEndian(head[28..]) & 0x3FFF)
                : null;
        }

        if (chunk.SequenceEqual("VP8L"u8))
        {
            if (head[20] != 0x2F)
            {
                return null;
            }

            uint bits = BinaryPrimitives.ReadUInt32LittleEndian(head[21..]);
            return ("image/webp", (int)(bits & 0x3FFF) + 1, (int)((bits >> 14) & 0x3FFF) + 1);
        }

        if (chunk.SequenceEqual("VP8X"u8))
        {
            int width = head[24] | (head[25] << 8) | (head[26] << 16);
            int height = head[27] | (head[28] << 8) | (head[29] << 16);
            return ("image/webp", width + 1, height + 1);
        }

        return null;
    }
}
