using System.Collections;
using System.Collections.Specialized;
using XTerminal.Core.Engine;
using XTerminal.Core.Results;
using XTerminal.Core.Tests.Engine;
using XTerminal.Extensibility;

namespace XTerminal.Core.Tests.Results;

/// <summary>OP-01's query and the view tables bind to (§6.3).</summary>
public sealed class QueryTests
{
    private static readonly ItemTypeRegistry Types =
        EngineHost.Builder(EngineHost.Files(), new ContentTestModule()).Build().ItemTypes;

    private static readonly DateTimeOffset Day = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData("Name", FilterOperator.Contains, "read", "README.md")]
    [InlineData("Name", FilterOperator.Is, "readme.MD", "README.md")]
    [InlineData("Size", FilterOperator.Above, "10 MB", "big.bin")]
    [InlineData("Size", FilterOperator.Below, "1KB", "README.md,small.txt")]
    [InlineData("Size", FilterOperator.Is, "2048", "app.dll")]
    [InlineData("Modified", FilterOperator.After, "2026-12-02T00:00Z", "app.dll,big.bin")]
    [InlineData("Modified", FilterOperator.Before, "2026-12-01T12:30:00Z", "README.md,src")]
    public async Task Query_filters_by_kind(string column, FilterOperator op, string value, string expected)
    {
        using ItemQueryView view = await ViewAsync(Entries(), new ItemQuery([new(column, op, value)], []));

        Assert.Equal(expected.Split(','), view.Cast<FileEntry>().Select(e => e.Name));
        Assert.Empty(view.Problems);
    }

    [Fact]
    public async Task Query_reads_a_date_in_local_time()
    {
        // A date with no zone is local midnight (DateTimeStyles.AssumeLocal), so the rows sit a minute either side of it.
        var midnight = new DateTimeOffset(new DateTime(2026, 12, 2), TimeZoneInfo.Local.GetUtcOffset(new DateTime(2026, 12, 2)));
        FileEntry[] entries = [File("before", 1, midnight.AddMinutes(-1)), File("after", 1, midnight.AddMinutes(1))];

        using ItemQueryView after = await ViewAsync(entries, new ItemQuery([new("Modified", FilterOperator.After, "2026-12-02")], []));
        using ItemQueryView before = await ViewAsync(entries, new ItemQuery([new("Modified", FilterOperator.Before, "2026-12-02")], []));

        Assert.Equal(["after"], Names(after));
        Assert.Equal(["before"], Names(before));
    }

    [Theory]
    [InlineData("Done", FilterOperator.Is, "yes", "a,c")]
    [InlineData("Done", FilterOperator.Is, "FALSE", "b")]
    [InlineData("Day", FilterOperator.Is, "monday", "a,b")]
    [InlineData("Name", FilterOperator.Contains, "B", "b")]
    public async Task Query_filters_booleans_and_choices(string column, FilterOperator op, string value, string expected)
    {
        object[] rows =
        [
            new ItemTypeTests.SchemaRow("a", 1, Day, true, DayOfWeek.Monday, null),
            new ItemTypeTests.SchemaRow("b", 2, Day, false, DayOfWeek.Monday, null),
            new ItemTypeTests.SchemaRow("c", 3, Day, true, DayOfWeek.Friday, null),
        ];

        using ItemQueryView view = await ViewAsync(rows, new ItemQuery([new(column, op, value)], []));

        Assert.Equal(expected.Split(','), view.Cast<ItemTypeTests.SchemaRow>().Select(r => r.Name));
    }

    [Theory]
    [InlineData("Size", FilterOperator.Above, "10 MX", "Size: '10 MX' isn't a size.")]
    [InlineData("Colour", FilterOperator.Is, "red", "There is no column Colour.")]
    [InlineData("Name", FilterOperator.Above, "3", "Name: Above doesn't apply to text.")]
    [InlineData("Modified", FilterOperator.After, "yesterday", "Modified: 'yesterday' isn't a date (2026-12-01) or a date and time (2026-12-01T09:30).")]
    public async Task Query_problems_are_reported_not_thrown(string column, FilterOperator op, string value, string problem)
    {
        using ItemQueryView view = await ViewAsync(Entries(), new ItemQuery([new(column, op, value)], [new("Colour")]));

        Assert.Equal([problem, "There is no column Colour to sort by."], view.Problems);
        Assert.Equal(Entries().Length, view.Count);
    }

    [Fact]
    public async Task Query_sort_is_stable_with_nulls_last()
    {
        FileEntry[] entries =
        [
            File("b", 5), Folder("x"), File("a", 5), File("c", 1), Folder("y"), File("d", 9),
        ];

        using ItemQueryView up = await ViewAsync(entries, new ItemQuery([], [new("Size")]));
        Assert.Equal(["c", "b", "a", "d", "x", "y"], Names(up));

        using ItemQueryView down = await ViewAsync(entries, new ItemQuery([], [new("Size", Descending: true)]));
        Assert.Equal(["d", "b", "a", "c", "x", "y"], Names(down));

        using ItemQueryView twoKeys = await ViewAsync(entries, new ItemQuery([], [new("Size", Descending: true), new("Name")]));
        Assert.Equal(["d", "a", "b", "c", "x", "y"], Names(twoKeys));

        using ItemQueryView take = await ViewAsync(entries, new ItemQuery([], [new("Size")], Take: 2));
        Assert.Equal(["c", "b"], Names(take));
        Assert.Equal(2, take.Count);
        Assert.Equal(6, take.MatchCount);
        Assert.Equal(3, take.BufferIndexAt(0));

        // A negative Take is a problem and is left out, like any other bad part of a query.
        using ItemQueryView negative = await ViewAsync(entries, new ItemQuery([], [new("Size")], Take: -1));
        Assert.Equal(6, negative.Count);
        Assert.Equal(["Take can't be negative."], negative.Problems);
    }

    [Fact]
    public async Task Query_view_streams_inserts_in_order()
    {
        var buffer = new ResultBuffer();
        using var view = new ItemQueryView(buffer, Types);
        await view.ApplyAsync(new ItemQuery([], [new("Size")]), TestContext.Current.CancellationToken);
        var events = new List<NotifyCollectionChangedEventArgs>();
        view.CollectionChanged += (_, e) => events.Add(e);
        view.Refresh();
        Assert.Equal(NotifyCollectionChangedAction.Reset, Assert.Single(events).Action);
        events.Clear();

        var random = new Random(7);
        FileEntry[] all = [.. Enumerable.Range(0, 60).Select(i => File("f" + i, random.Next(0, 20)))];
        var shown = new List<object>();
        foreach (FileEntry[] chunk in all.Chunk(7))
        {
            buffer.Append(chunk);
            view.Refresh();
        }

        // Replaying the Add events on a list gives the view's order, which is a full stable sort.
        foreach (NotifyCollectionChangedEventArgs e in events)
        {
            Assert.Equal(NotifyCollectionChangedAction.Add, e.Action);
            shown.Insert(e.NewStartingIndex, Assert.Single(e.NewItems!.Cast<object>()));
        }

        FileEntry[] sorted = [.. all.OrderBy(f => f.Length)];
        Assert.Equal(sorted, shown);
        Assert.Equal(sorted, view.Cast<FileEntry>());

        // A new query resets.
        events.Clear();
        await view.ApplyAsync(ItemQuery.None, TestContext.Current.CancellationToken);
        view.Refresh();
        Assert.Equal(NotifyCollectionChangedAction.Reset, Assert.Single(events).Action);
        Assert.Equal(all, view.Cast<FileEntry>());

        // Without a sort, new rows are appended.
        events.Clear();
        buffer.Append([File("late", 1), new MessageItem(Severity.Info, "note"), File("later", 2)]);
        view.Refresh();
        NotifyCollectionChangedEventArgs appended = Assert.Single(events);
        Assert.Equal(NotifyCollectionChangedAction.Add, appended.Action);
        Assert.Equal(60, appended.NewStartingIndex);
        Assert.Equal(2, appended.NewItems!.Count);
        Assert.Equal(62, view.Count);
    }

    [Fact]
    public async Task Query_view_first_200_are_the_sorted_first_200()
    {
        var random = new Random(11);
        FileEntry[] entries = [.. Enumerable.Range(0, 1000).Select(i => File("f" + i, random.Next(0, 1_000_000)))];

        using ItemQueryView view = await ViewAsync(entries, new ItemQuery([], [new("Size", Descending: true)]));

        Assert.Equal(entries.OrderByDescending(e => e.Length).Take(200), Enumerable.Range(0, 200).Select(i => view[i]));
    }

    [Fact]
    public async Task Query_view_ignores_messages_and_errors()
    {
        object[] items = [new MessageItem(Severity.Info, "Listing"), File("a", 1), new ErrorItem("x"), File("b", 2), new LinkItem(@"C:\a", "a")];

        using ItemQueryView view = await ViewAsync(items, ItemQuery.None);

        Assert.Equal(typeof(FileEntry), view.RowType);
        Assert.Equal(["Name", "Size", "Modified"], view.Columns.Select(c => c.Name));
        Assert.Equal(["a", "b"], Names(view));
        Assert.Equal(3, view.BufferIndexAt(1));

        // Read-only IList, as Avalonia needs.
        IList list = view;
        Assert.True(list.IsReadOnly);
        Assert.Equal(1, list.IndexOf(items[3]));
        Assert.Throws<NotSupportedException>(() => list.Add(items[1]));
    }

    [Fact]
    public void Query_view_learns_its_row_type_from_the_stream()
    {
        var buffer = new ResultBuffer();
        using var view = new ItemQueryView(buffer, Types);
        view.Refresh();
        Assert.Null(view.RowType);
        Assert.Empty(view.Columns);

        buffer.Append([new MessageItem(Severity.Info, "Listing"), File("a", 1)]);
        view.Refresh();

        Assert.Equal(typeof(FileEntry), view.RowType);
        Assert.Single(view);
    }

    private static async Task<ItemQueryView> ViewAsync(IReadOnlyList<object> items, ItemQuery query)
    {
        var buffer = new ResultBuffer();
        buffer.Append(items);
        var view = new ItemQueryView(buffer, Types);
        await view.ApplyAsync(query, TestContext.Current.CancellationToken);
        view.Refresh();
        Assert.Same(query, view.Query);
        return view;
    }

    private static List<string> Names(ItemQueryView view) => [.. view.Cast<FileEntry>().Select(e => e.Name)];

    private static FileEntry[] Entries() =>
    [
        File("README.md", 100, Day),
        Folder("src", Day.AddMinutes(-1)),
        File("app.dll", 2048, Day.AddDays(2)),
        File("big.bin", 20L * 1024 * 1024, Day.AddDays(3)),
        File("small.txt", 1023, Day.AddHours(1)),
    ];

    private static FileEntry File(string name, long size, DateTimeOffset? time = null) =>
        new(@"C:\x\" + name, name, false, size, time ?? Day, FileEntryAttributes.None);

    private static FileEntry Folder(string name, DateTimeOffset? time = null) =>
        new(@"C:\x\" + name, name, true, null, time ?? Day, FileEntryAttributes.None);
}
