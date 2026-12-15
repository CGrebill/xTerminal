using System.Collections;
using System.Collections.Specialized;
using System.Globalization;
using XTerminal.Core.Engine;
using XTerminal.Extensibility;

namespace XTerminal.Core.Results;

/// <summary>How a filter compares a column's value (OP-01): each column kind has its own operators.</summary>
public enum FilterOperator
{
    /// <summary>Text: the value contains the text, ignoring case.</summary>
    Contains,

    /// <summary>Text, Number, Boolean and Choice: the value equals it (text ignores case).</summary>
    Is,

    /// <summary>Number: the value is greater.</summary>
    Above,

    /// <summary>Number: the value is smaller.</summary>
    Below,

    /// <summary>Time: the value is later.</summary>
    After,

    /// <summary>Time: the value is earlier.</summary>
    Before,
}

/// <summary>One filter of a query (OP-01).</summary>
/// <param name="Column">The column's name.</param>
/// <param name="Operator">How the value is compared.</param>
/// <param name="Value">The value as typed: <c>10 MB</c>, <c>2026-12-01</c>, <c>yes</c>.</param>
public sealed record ColumnFilter(string Column, FilterOperator Operator, string Value);

/// <summary>One sort key of a query.</summary>
/// <param name="Column">The column's name.</param>
/// <param name="Descending">True for largest first.</param>
public sealed record SortKey(string Column, bool Descending = false);

/// <summary>What a table shows of a block's rows (OP-01): filters (all must pass), sort keys and an optional count.</summary>
/// <param name="Filters">The filters.</param>
/// <param name="Sort">The sort keys, most significant first.</param>
/// <param name="Take">How many rows to show at most, after the sort; null for all.</param>
public sealed record ItemQuery(IReadOnlyList<ColumnFilter> Filters, IReadOnlyList<SortKey> Sort, int? Take = null)
{
    /// <summary>No filter, no sort: the rows in arrival order.</summary>
    public static ItemQuery None { get; } = new([], []);
}

/// <summary>A block's rows as a query shows them (OP-01, §6.3): a read-only list with change notifications for the table
/// views. Rows are the items of <see cref="RowType"/> that pass every filter; messages, errors and items of other types
/// aren't rows. <see cref="ApplyAsync"/> filters and sorts the whole buffer on a worker; <see cref="Refresh"/>, on the
/// caller's thread, swaps the result in and takes the items appended since. Every other member is for the caller's
/// thread. It implements <see cref="IList"/> because Avalonia 12 requires it of a change-notifying items source.</summary>
public sealed class ItemQueryView : IReadOnlyList<object>, IList, INotifyCollectionChanged, IDisposable
{
    private readonly ResultBuffer _buffer;
    private readonly ItemTypeRegistry _types;
    private readonly object _gate = new();
    private List<int> _rows = [];
    private int _scanned;
    private Compiled? _compiled;
    private Pending? _pending;
    private int _version;

    /// <summary>Creates a view with no query over a block's items. Call <see cref="Refresh"/> to take the items.</summary>
    /// <param name="buffer">The block's items.</param>
    /// <param name="types">The item types, for the columns.</param>
    public ItemQueryView(ResultBuffer buffer, ItemTypeRegistry types)
    {
        _buffer = buffer ?? throw new ArgumentNullException(nameof(buffer));
        _types = types ?? throw new ArgumentNullException(nameof(types));
    }

    /// <inheritdoc/>
    public event NotifyCollectionChangedEventHandler? CollectionChanged;

    /// <summary>The type of the rows: the first item type in the block other than <see cref="MessageItem"/> and
    /// <see cref="ErrorItem"/>; null until one arrives.</summary>
    public Type? RowType { get; private set; }

    /// <summary>The row type's columns; empty until it is known.</summary>
    public IReadOnlyList<ItemColumn> Columns => RowType is null ? [] : _types.For(RowType).Columns;

    /// <summary>The query in effect.</summary>
    public ItemQuery Query { get; private set; } = ItemQuery.None;

    /// <summary>What was wrong with the query's filters and sort keys, in plain words; those parts were left out. A
    /// query never throws.</summary>
    public IReadOnlyList<string> Problems { get; private set; } = [];

    /// <inheritdoc cref="ICollection.Count"/>
    public int Count => Query.Take is { } take and >= 0 ? Math.Min(take, _rows.Count) : _rows.Count;

    /// <summary>How many rows pass the filters before <see cref="ItemQuery.Take"/>.</summary>
    public int MatchCount => _rows.Count;

    bool IList.IsReadOnly => true;

    bool IList.IsFixedSize => false;

    bool ICollection.IsSynchronized => false;

    object ICollection.SyncRoot => this;

    /// <inheritdoc/>
    public object this[int index] => _buffer[BufferIndexAt(index)];

    object? IList.this[int index]
    {
        get => this[index];
        set => throw ReadOnly();
    }

    /// <summary>The buffer index of the row at a position.</summary>
    /// <param name="position">The row's position in the view.</param>
    public int BufferIndexAt(int position)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(position);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(position, Count);
        return _rows[position];
    }

    /// <summary>Filters and sorts the whole buffer by a query on a worker. The result takes effect at the next
    /// <see cref="Refresh"/>; a later call replaces one that hasn't yet.</summary>
    /// <param name="query">The query.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    public Task ApplyAsync(ItemQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        int version = Interlocked.Increment(ref _version);
        return Task.Run(() =>
        {
            int count = _buffer.Count;
            IReadOnlyList<object> items = _buffer.Slice(0, count);
            Type? rowType = RowTypeOf(items);
            Compiled? compiled = rowType is null ? null : Compile(query, _types.For(rowType));
            var rows = new List<int>();
            if (compiled is not null)
            {
                for (int i = 0; i < count; i++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (items[i].GetType() == rowType && compiled.Passes(items[i]))
                    {
                        rows.Add(i);
                    }
                }

                if (compiled.Keys.Count > 0)
                {
                    rows.Sort((a, b) => compiled.Compare(items[a], a, items[b], b));
                }
            }

            lock (_gate)
            {
                if (version == _version)
                {
                    _pending = new Pending(query, rowType, compiled, rows, count);
                }
            }
        }, cancellationToken);
    }

    /// <summary>On the caller's thread: swaps in a finished <see cref="ApplyAsync"/> (raising Reset), then takes the items
    /// appended since the last call, raising Add for each new row at its position.</summary>
    public void Refresh()
    {
        Pending? pending;
        lock (_gate)
        {
            pending = _pending;
            _pending = null;
        }

        if (pending is not null)
        {
            Query = pending.Query;
            RowType = pending.RowType;
            _compiled = pending.Compiled;
            Problems = pending.Compiled?.Problems ?? [];
            _rows = pending.Rows;
            _scanned = pending.Scanned;
            CollectionChanged?.Invoke(this, new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Reset));
        }

        int count = _buffer.Count;
        if (count <= _scanned)
        {
            return;
        }

        IReadOnlyList<object> items = _buffer.Slice(_scanned, count - _scanned);
        int first = _scanned;
        _scanned = count;
        bool reset = Query.Take is not null;
        int appendedAt = _rows.Count;
        var appended = new List<object>();
        for (int i = 0; i < items.Count; i++)
        {
            object item = items[i];
            if (RowType is null && item is not (MessageItem or ErrorItem))
            {
                RowType = item.GetType();
                _compiled = Compile(Query, _types.For(RowType));
                Problems = _compiled.Problems;
            }

            if (_compiled is null || item.GetType() != RowType || !_compiled.Passes(item))
            {
                continue;
            }

            int index = first + i;
            if (_compiled.Keys.Count == 0)
            {
                _rows.Add(index);
                appended.Add(item);
                continue;
            }

            int position = InsertPosition(item, index);
            _rows.Insert(position, index);
            if (!reset)
            {
                CollectionChanged?.Invoke(this, new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Add, item, position));
            }
        }

        if (reset)
        {
            // With a count, a new row can push another out: the simple, always-right event is Reset.
            CollectionChanged?.Invoke(this, new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Reset));
        }
        else if (appended.Count > 0)
        {
            CollectionChanged?.Invoke(this, new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Add, appended, appendedAt));
        }
    }

    /// <inheritdoc/>
    public IEnumerator<object> GetEnumerator()
    {
        for (int i = 0; i < Count; i++)
        {
            yield return this[i];
        }
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    /// <summary>Drops a pending result; the view keeps what it shows.</summary>
    public void Dispose()
    {
        lock (_gate)
        {
            _pending = null;
            _version++;
        }
    }

    bool IList.Contains(object? value) => ((IList)this).IndexOf(value) >= 0;

    int IList.IndexOf(object? value)
    {
        for (int i = 0; i < Count; i++)
        {
            if (Equals(this[i], value))
            {
                return i;
            }
        }

        return -1;
    }

    void ICollection.CopyTo(Array array, int index)
    {
        ArgumentNullException.ThrowIfNull(array);
        for (int i = 0; i < Count; i++)
        {
            array.SetValue(this[i], index + i);
        }
    }

    int IList.Add(object? value) => throw ReadOnly();

    void IList.Clear() => throw ReadOnly();

    void IList.Insert(int index, object? value) => throw ReadOnly();

    void IList.Remove(object? value) => throw ReadOnly();

    void IList.RemoveAt(int index) => throw ReadOnly();

    private static NotSupportedException ReadOnly() => new("The view is read-only.");

    private static Type? RowTypeOf(IReadOnlyList<object> items) => items.FirstOrDefault(i => i is not (MessageItem or ErrorItem))?.GetType();

    /// <summary>The first position whose row sorts after the item; equal rows keep arrival order (the new index is the largest).</summary>
    private int InsertPosition(object item, int index)
    {
        int low = 0;
        int high = _rows.Count;
        while (low < high)
        {
            int middle = (low + high) / 2;
            int row = _rows[middle];
            if (_compiled!.Compare(_buffer[row], row, item, index) <= 0)
            {
                low = middle + 1;
            }
            else
            {
                high = middle;
            }
        }

        return low;
    }

    private static Compiled Compile(ItemQuery query, ItemTypeDescriptor type)
    {
        var problems = new List<string>();
        var filters = new List<Func<object, bool>>();
        foreach (ColumnFilter filter in query.Filters)
        {
            ItemColumn? column = Find(type, filter.Column);
            if (column is null)
            {
                problems.Add($"There is no column {filter.Column}.");
                continue;
            }

            if (Filters.Create(column, filter, out string? problem) is { } predicate)
            {
                filters.Add(item => predicate(column.Value(item)));
            }
            else
            {
                problems.Add(problem!);
            }
        }

        var keys = new List<(ItemColumn Column, bool Descending)>();
        foreach (SortKey key in query.Sort)
        {
            if (Find(type, key.Column) is { } column)
            {
                keys.Add((column, key.Descending));
            }
            else
            {
                problems.Add($"There is no column {key.Column} to sort by.");
            }
        }

        if (query.Take is < 0)
        {
            problems.Add("Take can't be negative.");
        }

        return new Compiled(filters, keys, problems);
    }

    private static ItemColumn? Find(ItemTypeDescriptor type, string name) =>
        type.Columns.FirstOrDefault(c => string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase));

    private sealed record Pending(ItemQuery Query, Type? RowType, Compiled? Compiled, List<int> Rows, int Scanned);

    private sealed record Compiled(List<Func<object, bool>> Filters, List<(ItemColumn Column, bool Descending)> Keys, List<string> Problems)
    {
        public bool Passes(object item)
        {
            foreach (Func<object, bool> filter in Filters)
            {
                if (!filter(item))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>By the keys, nulls last in either direction, then by buffer index, so the order is stable.</summary>
        public int Compare(object a, int indexA, object b, int indexB)
        {
            foreach ((ItemColumn column, bool descending) in Keys)
            {
                object? x = column.Value(a);
                object? y = column.Value(b);
                int result = (x, y) switch
                {
                    (null, null) => 0,
                    (null, _) => 1,
                    (_, null) => -1,
                    _ => descending ? -Values.Compare(x, y) : Values.Compare(x, y),
                };

                if (result != 0)
                {
                    return result;
                }
            }

            return indexA.CompareTo(indexB);
        }
    }

    /// <summary>Compares column values: text ordinally ignoring case, numbers as numbers, everything else by its own order.</summary>
    private static class Values
    {
        public static int Compare(object x, object y) => (x, y) switch
        {
            (string a, string b) => string.Compare(a, b, StringComparison.OrdinalIgnoreCase),
            (DateTime a, DateTime b) => a.CompareTo(b),
            _ when Filters.IsNumber(x) && Filters.IsNumber(y) => Convert.ToDouble(x, CultureInfo.InvariantCulture).CompareTo(Convert.ToDouble(y, CultureInfo.InvariantCulture)),
            _ => Comparer.Default.Compare(x, y),
        };
    }

    /// <summary>The OP-01 operators per column kind. A filter that doesn't apply or whose value doesn't parse becomes a
    /// problem.</summary>
    private static class Filters
    {
        private static readonly string[] TimeFormats =
        [
            "yyyy-MM-dd", "yyyy-MM-ddTHH:mm", "yyyy-MM-ddTHH:mm:ss", "yyyy-MM-ddTHH:mm:ss.FFFFFFF",
            "yyyy-MM-ddTHH:mmK", "yyyy-MM-ddTHH:mm:ssK", "yyyy-MM-ddTHH:mm:ss.FFFFFFFK",
            "yyyy-MM-dd HH:mm", "yyyy-MM-dd HH:mm:ss",
        ];

        public static bool IsNumber(object value) => value is byte or sbyte or short or ushort or int or uint or long or ulong or float or double or decimal;

        public static Func<object?, bool>? Create(ItemColumn column, ColumnFilter filter, out string? problem)
        {
            problem = null;
            string value = filter.Value.Trim();
            switch (column.Kind, filter.Operator)
            {
                case (ColumnKind.Text, FilterOperator.Contains):
                    return v => v is string s && s.Contains(value, StringComparison.OrdinalIgnoreCase);
                case (ColumnKind.Text, FilterOperator.Is):
                    return v => v is string s && string.Equals(s, value, StringComparison.OrdinalIgnoreCase);
                case (ColumnKind.Number, FilterOperator.Above or FilterOperator.Below or FilterOperator.Is):
                    if (!TryNumber(value, column.Format, out double number))
                    {
                        problem = column.Format == ColumnFormat.Bytes ? $"{column.Name}: '{value}' isn't a size." : $"{column.Name}: '{value}' isn't a number.";
                        return null;
                    }

                    FilterOperator op = filter.Operator;
                    return v => v is not null && IsNumber(v) && Convert.ToDouble(v, CultureInfo.InvariantCulture) is double d
                        && (op == FilterOperator.Above ? d > number : op == FilterOperator.Below ? d < number : d == number);
                case (ColumnKind.Time, FilterOperator.After or FilterOperator.Before):
                    if (!DateTimeOffset.TryParseExact(value, TimeFormats, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out DateTimeOffset time))
                    {
                        problem = $"{column.Name}: '{value}' isn't a date (2026-12-01) or a date and time (2026-12-01T09:30).";
                        return null;
                    }

                    bool after = filter.Operator == FilterOperator.After;
                    return v => Time(v) is { } t && (after ? t > time : t < time);
                case (ColumnKind.Boolean, FilterOperator.Is):
                    bool? flag = value.ToUpperInvariant() switch
                    {
                        "TRUE" or "YES" => true,
                        "FALSE" or "NO" => false,
                        _ => null,
                    };
                    if (flag is not { } wanted)
                    {
                        problem = $"{column.Name}: '{value}' isn't yes or no.";
                        return null;
                    }

                    return v => v is bool b && b == wanted;
                case (ColumnKind.Choice, FilterOperator.Is):
                    return v => v is Enum e && string.Equals(e.ToString(), value, StringComparison.OrdinalIgnoreCase);
                default:
                    problem = $"{column.Name}: {filter.Operator} doesn't apply to {Describe(column.Kind)}.";
                    return null;
            }
        }

        private static string Describe(ColumnKind kind) => kind switch
        {
            ColumnKind.Text => "text",
            ColumnKind.Number => "numbers",
            ColumnKind.Time => "times",
            ColumnKind.Boolean => "yes or no values",
            _ => "choices",
        };

        private static DateTimeOffset? Time(object? value) => value switch
        {
            DateTimeOffset t => t,
            DateTime t => new DateTimeOffset(t),
            _ => null,
        };

        /// <summary>A number in the invariant culture; a Bytes column also takes B, KB, MB and GB, in 1,024s.</summary>
        private static bool TryNumber(string text, ColumnFormat format, out double number)
        {
            double unit = 1;
            if (format == ColumnFormat.Bytes)
            {
                string upper = text.ToUpperInvariant();
                foreach ((string suffix, double size) in new[] { ("GB", 1024d * 1024 * 1024), ("MB", 1024d * 1024), ("KB", 1024d), ("B", 1d) })
                {
                    if (upper.EndsWith(suffix, StringComparison.Ordinal))
                    {
                        unit = size;
                        text = text[..^suffix.Length].TrimEnd();
                        break;
                    }
                }
            }

            bool parsed = double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out number);
            number *= unit;
            return parsed;
        }
    }
}
