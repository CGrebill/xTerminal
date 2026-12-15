using System.Collections;
using System.Collections.Specialized;
using System.ComponentModel;
using XTerminal.Core.Engine;
using XTerminal.Core.Results;
using XTerminal.Extensibility;

namespace XTerminal.UI.Views;

/// <summary>A file header in the match list (AQ-85): where the file changes between neighbouring rows.</summary>
/// <param name="Path">The file.</param>
/// <param name="Display">The file as shown: relative to the block's Here when it is under it.</param>
/// <param name="Count">How many of the shown rows that follow are in it.</param>
public sealed record MatchHeader(string Path, string Display, int Count)
{
    /// <summary>The header for a screen reader: <c>README.md, 3 matches</c>.</summary>
    public string Name => Count == 1 ? $"{Display}, 1 match" : $"{Display}, {Count} matches";
}

/// <summary>A block's rows as a table (§6.2, OP-01): the file list, the match list or the generic table. It owns the
/// table's sort and filter; each change is written to the block (<see cref="IBlock.SetQuery"/>) and applied on a worker.
/// UI thread only.</summary>
public sealed class TableRows : INotifyPropertyChanged
{
    private readonly ItemQueryView _view;
    private readonly Action<ItemQuery> _apply;
    private readonly string _here;
    private readonly CappedRows _capped;
    private readonly ResettableRows? _grouped;
    private List<SortKey> _sort = [];
    private string _filterText = string.Empty;
    private bool _dirty = true;
    private IReadOnlyList<string> _problems = [];

    /// <summary>Creates the table over a block's rows.</summary>
    /// <param name="kind">File list, match list or table.</param>
    /// <param name="view">The block's rows.</param>
    /// <param name="here">The block's Here, for the match list's relative paths.</param>
    /// <param name="apply">Writes a query to the block and applies it to <paramref name="view"/>.</param>
    /// <param name="shown">The first rows of <paramref name="view"/> (§6.3).</param>
    public TableRows(RowViewKind kind, ItemQueryView view, string here, Action<ItemQuery> apply, CappedRows shown)
    {
        _view = view ?? throw new ArgumentNullException(nameof(view));
        _apply = apply ?? throw new ArgumentNullException(nameof(apply));
        _here = here ?? string.Empty;
        Kind = kind;
        _capped = shown ?? throw new ArgumentNullException(nameof(shown));
        if (kind == RowViewKind.MatchList)
        {
            _grouped = new ResettableRows();
            _capped.CollectionChanged += (_, _) => _dirty = true;
        }

        Refreshed();
    }

    /// <inheritdoc/>
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Raised when the sort changes, so the header buttons can say so.</summary>
    public event EventHandler? SortChanged;

    /// <summary>File list, match list or table.</summary>
    public RowViewKind Kind { get; }

    /// <summary>The row type's columns.</summary>
    public IReadOnlyList<ItemColumn> Columns => _view.Columns;

    /// <summary>What the list shows: the first rows, with file headers in the match list.</summary>
    public IList Items => _grouped is null ? _capped : _grouped;

    /// <summary>The column the filter box filters: the first Text column, or null.</summary>
    public ItemColumn? FilterColumn => Columns.FirstOrDefault(c => c.Kind == ColumnKind.Text);

    /// <summary>The filter box's name: <c>Filter by Name</c>.</summary>
    public string FilterName => FilterColumn is { } column ? "Filter by " + column.Name : "Filter";

    /// <summary>The sort keys, most significant first.</summary>
    public IReadOnlyList<SortKey> Sort => _sort;

    /// <summary>The filter box's text; setting it filters the rows.</summary>
    public string FilterText
    {
        get => _filterText;
        set
        {
            value ??= string.Empty;
            if (value == _filterText)
            {
                return;
            }

            _filterText = value;
            Changed(nameof(FilterText));
            Apply();
        }
    }

    /// <summary>What was wrong with the query, one problem a line; empty when nothing was.</summary>
    public string ProblemsText => string.Join('\n', _problems);

    /// <summary>True when the query had problems.</summary>
    public bool HasProblems => _problems.Count > 0;

    /// <summary>A header click: sorts by the column ascending, then descending, then not at all. With
    /// <paramref name="add"/> (Shift+click) the column is another key and the others stay.</summary>
    /// <param name="column">The column's name.</param>
    /// <param name="add">True to keep the other keys.</param>
    public void ToggleSort(string column, bool add)
    {
        ArgumentNullException.ThrowIfNull(column);
        int index = _sort.FindIndex(k => string.Equals(k.Column, column, StringComparison.OrdinalIgnoreCase));
        SortKey? next = Next(index < 0 ? null : _sort[index], column);
        if (!add)
        {
            _sort = next is null ? [] : [next];
        }
        else if (index >= 0)
        {
            if (next is null)
            {
                _sort.RemoveAt(index);
            }
            else
            {
                _sort[index] = next;
            }
        }
        else
        {
            _sort.Add(next!);
        }

        SortChanged?.Invoke(this, EventArgs.Empty);
        Apply();
    }

    /// <summary>The direction a column sorts in now, or null.</summary>
    /// <param name="column">The column's name.</param>
    public bool? Direction(string column) =>
        _sort.FirstOrDefault(k => string.Equals(k.Column, column, StringComparison.OrdinalIgnoreCase)) is { } key ? key.Descending : null;

    /// <summary>A header button's name: what a click does (<c>Sort by Size, descending</c>).</summary>
    /// <param name="column">The column's name.</param>
    public string SortButtonName(string column) => Direction(column) switch
    {
        null => $"Sort by {column}, ascending",
        false => $"Sort by {column}, descending",
        true => $"Stop sorting by {column}",
    };

    /// <summary>A header button's help text: how the column sorts now.</summary>
    /// <param name="column">The column's name.</param>
    public string SortButtonHelp(string column) => Direction(column) switch
    {
        null => "Not sorted. Shift+click adds it as another sort key.",
        false => "Sorted ascending. Shift+click adds it as another sort key.",
        true => "Sorted descending. Shift+click adds it as another sort key.",
    };

    /// <summary>A header button's text: the column and its direction (<c>Size ▼</c>).</summary>
    /// <param name="column">The column's name.</param>
    public string SortButtonText(string column) => Direction(column) switch
    {
        null => column,
        false => column + " ▲",
        true => column + " ▼",
    };

    /// <summary>A path as the match list shows it: relative to Here when it is under it.</summary>
    /// <param name="path">An absolute path.</param>
    public string Display(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        string prefix = _here.EndsWith('\\') ? _here : _here + "\\";
        return _here.Length > 0 && path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ? path[prefix.Length..] : path;
    }

    /// <summary>A row's name for a screen reader: its text; a match is <c>README.md line 2: TODO write the docs</c>.</summary>
    /// <param name="item">A row or a file header.</param>
    public string RowName(object item) => item switch
    {
        MatchHeader header => header.Name,
        IHasLocation location => $"{Display(location.Path)} line {location.Line}: {MatchText(item)}",
        _ => ItemFormats.TextOf(item),
    };

    /// <summary>A row's help text for a screen reader: its columns as <c>Name: value</c>.</summary>
    /// <param name="item">A row or a file header.</param>
    public string RowHelp(object item)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (item is MatchHeader)
        {
            return string.Empty;
        }

        return string.Join(", ", Columns.Select(c => $"{c.Name}: {ItemFormats.FormatValue(c, c.Value(item))}"));
    }

    /// <summary>The text a match row shows: the preview of a <see cref="TextMatch"/>, otherwise the item's text.</summary>
    /// <param name="item">A row.</param>
    public static string MatchText(object item) => item is TextMatch match ? match.Preview : ItemFormats.TextOf(item);

    /// <summary>After the block's rows were refreshed: takes the query's problems and rebuilds the file headers.</summary>
    internal void Refreshed()
    {
        if (!_problems.SequenceEqual(_view.Problems))
        {
            _problems = [.. _view.Problems];
            Changed(nameof(ProblemsText));
            Changed(nameof(HasProblems));
        }

        if (_grouped is not null && _dirty)
        {
            _dirty = false;
            _grouped.Replace(Grouped());
        }
    }

    private static SortKey? Next(SortKey? current, string column) => current switch
    {
        null => new SortKey(column),
        { Descending: false } => new SortKey(current.Column, Descending: true),
        _ => null,
    };

    private void Apply()
    {
        ColumnFilter[] filters = FilterColumn is { } column && _filterText.Trim().Length > 0
            ? [new ColumnFilter(column.Name, FilterOperator.Contains, _filterText.Trim())]
            : [];
        _apply(new ItemQuery(filters, [.. _sort]));
    }

    /// <summary>The shown rows with a header wherever the file changes between neighbours.</summary>
    private List<object> Grouped()
    {
        var rows = new List<object>(_capped.Count * 2);
        int i = 0;
        while (i < _capped.Count)
        {
            string path = (_capped[i] as IHasPath)?.Path ?? string.Empty;
            int end = i + 1;
            while (end < _capped.Count && string.Equals((_capped[end] as IHasPath)?.Path ?? string.Empty, path, StringComparison.OrdinalIgnoreCase))
            {
                end++;
            }

            rows.Add(new MatchHeader(path, Display(path), end - i));
            for (; i < end; i++)
            {
                rows.Add(_capped[i]);
            }
        }

        return rows;
    }

    private void Changed(string property) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(property));
}
