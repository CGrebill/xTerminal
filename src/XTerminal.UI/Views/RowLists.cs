using System.Collections;
using System.Collections.Specialized;

namespace XTerminal.UI.Views;

/// <summary>A read-only list for an items source: Avalonia 12 wants <see cref="IList"/> of a change-notifying source.</summary>
public abstract class ReadOnlyRowList : IReadOnlyList<object>, IList, INotifyCollectionChanged
{
    /// <inheritdoc/>
    public event NotifyCollectionChangedEventHandler? CollectionChanged;

    /// <inheritdoc cref="ICollection.Count"/>
    public abstract int Count { get; }

    bool IList.IsReadOnly => true;

    bool IList.IsFixedSize => false;

    bool ICollection.IsSynchronized => false;

    object ICollection.SyncRoot => this;

    /// <inheritdoc/>
    public abstract object this[int index] { get; }

    object? IList.this[int index]
    {
        get => this[index];
        set => throw ReadOnly();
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

    /// <summary>Raises <see cref="CollectionChanged"/>.</summary>
    /// <param name="e">The change.</param>
    protected void OnCollectionChanged(NotifyCollectionChangedEventArgs e) => CollectionChanged?.Invoke(this, e);

    private static NotSupportedException ReadOnly() => new("The list is read-only.");
}

/// <summary>The first rows of a list (§6.3: the first view is 200 rows). A change past the cap changes nothing; one inside
/// it is passed on while the list still fits, and is a Reset once it doesn't.</summary>
public sealed class CappedRows : ReadOnlyRowList
{
    private readonly IReadOnlyList<object> _source;
    private bool _batching;
    private bool _resetPending;

    /// <summary>Wraps a change-notifying list.</summary>
    /// <param name="source">The rows; it must raise <see cref="INotifyCollectionChanged.CollectionChanged"/>.</param>
    /// <param name="cap">How many rows show at most.</param>
    public CappedRows(IReadOnlyList<object> source, int cap)
    {
        _source = source ?? throw new ArgumentNullException(nameof(source));
        ArgumentOutOfRangeException.ThrowIfNegative(cap);
        Cap = cap;
        ((INotifyCollectionChanged)source).CollectionChanged += OnSourceChanged;
    }

    /// <summary>How many rows show at most.</summary>
    public int Cap { get; }

    /// <inheritdoc/>
    public override int Count => Math.Min(Cap, _source.Count);

    /// <inheritdoc/>
    public override object this[int index]
    {
        get
        {
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, Count);
            return _source[index];
        }
    }

    /// <summary>Runs a change to the source and raises at most one Reset for it: a sorted view inserts its new rows one
    /// by one, and each insert inside a full first view would otherwise be a Reset of its own.</summary>
    /// <param name="change">Changes the source, e.g. <c>ItemQueryView.Refresh</c>.</param>
    public void Batch(Action change)
    {
        ArgumentNullException.ThrowIfNull(change);
        _batching = true;
        try
        {
            change();
        }
        finally
        {
            _batching = false;
            if (_resetPending)
            {
                _resetPending = false;
                OnCollectionChanged(new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Reset));
            }
        }
    }

    private void OnSourceChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (_resetPending || e.Action == NotifyCollectionChangedAction.Add && e.NewStartingIndex >= Cap)
        {
            return;
        }

        if (e.Action == NotifyCollectionChangedAction.Add && _source.Count <= Cap)
        {
            OnCollectionChanged(e);
        }
        else if (_batching)
        {
            _resetPending = true;
        }
        else
        {
            OnCollectionChanged(new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Reset));
        }
    }
}

/// <summary>A list that is replaced as a whole, raising one Reset: the match list rebuilds its file headers once per burst.</summary>
public sealed class ResettableRows : ReadOnlyRowList
{
    private object[] _items = [];

    /// <inheritdoc/>
    public override int Count => _items.Length;

    /// <inheritdoc/>
    public override object this[int index] => _items[index];

    /// <summary>Replaces the items.</summary>
    /// <param name="items">The new items.</param>
    public void Replace(IEnumerable<object> items)
    {
        _items = [.. items];
        OnCollectionChanged(new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Reset));
    }
}
