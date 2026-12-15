namespace XTerminal.Core.Processes;

/// <summary>Decides whether a stream is binary (§6.3, D-083 item 2's counting rule): a NUL in the first
/// <see cref="SampleSize"/> bytes, or control bytes other than CR, LF, TAB, BS and ESC above 1% of them (or of the whole
/// stream, if it ends sooner). Invalid UTF-8 doesn't count. It keeps the sample, so the cache file can start with the
/// first byte.</summary>
internal sealed class BinaryDetector
{
    /// <summary>How many bytes the rule looks at.</summary>
    public const int SampleSize = 8000;

    private readonly byte[] _head = new byte[SampleSize];
    private int _seen;
    private int _control;
    private bool _decided;

    /// <summary>True once the stream is known to be binary.</summary>
    public bool IsBinary { get; private set; }

    /// <summary>The bytes of the sample seen so far.</summary>
    public ReadOnlySpan<byte> Head => _head.AsSpan(0, _seen);

    /// <summary>Looks at the bytes just read.</summary>
    /// <param name="bytes">The bytes.</param>
    /// <returns>True when the stream is binary now.</returns>
    public bool Inspect(ReadOnlySpan<byte> bytes)
    {
        if (_decided)
        {
            return IsBinary;
        }

        int take = Math.Min(bytes.Length, SampleSize - _seen);
        ReadOnlySpan<byte> sample = bytes[..take];
        sample.CopyTo(_head.AsSpan(_seen));
        _seen += take;
        foreach (byte b in sample)
        {
            if (b == 0)
            {
                return Decide(binary: true);
            }

            if (IsControl(b))
            {
                _control++;
            }
        }

        // Over 1% of the whole sample already: nothing that follows can bring it under.
        if ((long)_control * 100 > SampleSize)
        {
            return Decide(binary: true);
        }

        return _seen == SampleSize ? Decide(binary: false) : false;
    }

    /// <summary>At the end of the stream: decides on what was seen, when the stream ended before the sample filled.</summary>
    /// <returns>True when the stream is binary.</returns>
    public bool Finish() => _decided ? IsBinary : Decide(_seen > 0 && (long)_control * 100 > _seen);

    private bool Decide(bool binary)
    {
        _decided = true;
        IsBinary = binary;
        return binary;
    }

    private static bool IsControl(byte b) => b is (< 0x20 and not (0x0D or 0x0A or 0x09 or 0x08 or 0x1B)) or 0x7F;
}

/// <summary>Where a binary stream's bytes go (§6.3): a cache file, capped; later bytes are only counted. With no file
/// (no data folder), every byte is only counted.</summary>
/// <param name="path">The cache file, or null.</param>
/// <param name="cap">The most bytes kept.</param>
internal sealed class BinarySink(string? path, long cap) : IDisposable
{
    private FileStream? _file;
    private bool _failed;

    /// <summary>Every byte seen.</summary>
    public long Total { get; private set; }

    /// <summary>The bytes in the cache file.</summary>
    public long Kept { get; private set; }

    /// <summary>The cache file, when it holds anything.</summary>
    public string? Path => Kept > 0 ? path : null;

    /// <summary>Adds bytes.</summary>
    /// <param name="bytes">The bytes.</param>
    public void Write(ReadOnlySpan<byte> bytes)
    {
        Total += bytes.Length;
        if (path is null || _failed || Kept >= cap)
        {
            return;
        }

        try
        {
            if (_file is null)
            {
                Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
                _file = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read);
            }

            int take = (int)Math.Min(bytes.Length, cap - Kept);
            _file.Write(bytes[..take]);
            Kept += take;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _failed = true;
        }
    }

    /// <summary>Closes the file.</summary>
    public void Dispose()
    {
        _file?.Dispose();
        _file = null;
    }
}
