using System.Text;

namespace XTerminal.Spikes.List.Model;

/// <summary>
/// Append-only, chunked line store for captured text (architecture §6.2 Text view, §6.3 ResultBuffer):
/// UTF-8 bytes in pages (4 KB growing to 1 MB) plus one packed index entry per line. Strings exist only for lines on screen.
/// Single-threaded: the UI thread appends once per frame and reads.
/// </summary>
public sealed class TextLineStore
{
    /// <summary>Lines longer than this are cut for display (the app segments lines over ~10k characters, §6.2).</summary>
    public const int MaxLineBytes = 16 * 1024;

    private const int _firstPageSize = 4 * 1024;
    private const int _maxPageSize = 1 << 20;
    private const int _bits = 20;
    private const long _mask = (1L << _bits) - 1;

    private readonly List<byte[]> _pages = [];
    private readonly List<long> _lines = [];
    private int _pageUsed;
    private long _allocated;

    public int LineCount => _lines.Count;

    public long Bytes { get; private set; }

    public long AllocatedBytes => _allocated + (_lines.Capacity * 8L);

    /// <summary>Raised after each append with (first new line, count): §6.3's ItemsAppended(range).</summary>
    public event Action<int, int>? LinesAppended;

    /// <summary>Appends complete lines, each ending with '\n'. A trailing partial line is kept as a line.</summary>
    public void Append(ReadOnlySpan<byte> data)
    {
        var first = _lines.Count;
        while (!data.IsEmpty)
        {
            var end = data.IndexOf((byte)'\n');
            var line = end < 0 ? data : data[..end];
            data = end < 0 ? [] : data[(end + 1)..];
            if (line.Length > MaxLineBytes)
            {
                line = line[..MaxLineBytes];
            }

            // A blank line after a full 1 MB page would pack offset 1 << 20, which does not fit in the offset field.
            if (_pages.Count == 0 || _pageUsed + line.Length > _pages[^1].Length || _pageUsed > _mask)
            {
                var size = _pages.Count == 0 ? _firstPageSize : Math.Min(_maxPageSize, _pages[^1].Length * 2);
                _pages.Add(new byte[Math.Max(size, line.Length)]);
                _allocated += _pages[^1].Length;
                _pageUsed = 0;
            }

            line.CopyTo(_pages[^1].AsSpan(_pageUsed));
            _lines.Add(((long)(_pages.Count - 1) << (2 * _bits)) | ((long)_pageUsed << _bits) | (uint)line.Length);
            _pageUsed += line.Length;
            Bytes += line.Length + 1;
        }

        if (_lines.Count > first)
        {
            LinesAppended?.Invoke(first, _lines.Count - first);
        }
    }

    public string GetLine(int index)
    {
        var packed = _lines[index];
        var page = (int)(packed >> (2 * _bits));
        var offset = (int)((packed >> _bits) & _mask);
        var length = (int)(packed & _mask);
        return Encoding.UTF8.GetString(_pages[page], offset, length);
    }
}
