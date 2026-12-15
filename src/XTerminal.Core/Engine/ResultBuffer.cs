namespace XTerminal.Core.Engine;

/// <summary>A range of items appended to a <see cref="ResultBuffer"/>.</summary>
/// <param name="start">The index of the first new item.</param>
/// <param name="count">How many items were appended.</param>
public sealed class ItemsAppendedEventArgs(int start, int count) : EventArgs
{
    /// <summary>The index of the first new item.</summary>
    public int Start { get; } = start;

    /// <summary>How many items were appended.</summary>
    public int Count { get; } = count;
}

/// <summary>A block's items (architecture §6.3): append-only, stored in segments, thread-safe. <see cref="ItemsAppended"/>
/// reports every append in order, and the ranges are contiguous: together they cover 0..Count-1 with no gap.</summary>
public sealed class ResultBuffer
{
    private const int _segmentBits = 10;
    private const int _segmentSize = 1 << _segmentBits;

    private readonly object _gate = new();
    private readonly object _publish = new();
    private readonly List<object[]> _segments = [];
    private int _count;

    /// <summary>Raised after each append, in order, with the appended range. Raised on the writer's thread.</summary>
    public event EventHandler<ItemsAppendedEventArgs>? ItemsAppended;

    /// <summary>How many items there are.</summary>
    public int Count
    {
        get
        {
            lock (_gate)
            {
                return _count;
            }
        }
    }

    /// <summary>The item at an index.</summary>
    /// <param name="index">The index.</param>
    public object this[int index]
    {
        get
        {
            lock (_gate)
            {
                ArgumentOutOfRangeException.ThrowIfNegative(index);
                ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, _count);
                return _segments[index >> _segmentBits][index & (_segmentSize - 1)];
            }
        }
    }

    /// <summary>A copy of a range of items; shorter when the range runs past the end.</summary>
    /// <param name="start">The first index.</param>
    /// <param name="count">How many items at most.</param>
    public IReadOnlyList<object> Slice(int start, int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(start);
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        lock (_gate)
        {
            int end = Math.Min(_count, start + count);
            var items = new object[Math.Max(0, end - start)];
            for (int i = start; i < end; i++)
            {
                items[i - start] = _segments[i >> _segmentBits][i & (_segmentSize - 1)];
            }

            return items;
        }
    }

    /// <summary>Appends items and reports them.</summary>
    internal void Append(IReadOnlyList<object> items)
    {
        if (items.Count == 0)
        {
            return;
        }

        // One publisher at a time, so the events go out in the order the ranges were taken.
        lock (_publish)
        {
            int start;
            lock (_gate)
            {
                start = _count;
                foreach (object item in items)
                {
                    int segment = _count >> _segmentBits;
                    if (segment == _segments.Count)
                    {
                        _segments.Add(new object[_segmentSize]);
                    }

                    _segments[segment][_count & (_segmentSize - 1)] = item;
                    _count++;
                }
            }

            ItemsAppended?.Invoke(this, new ItemsAppendedEventArgs(start, items.Count));
        }
    }
}
