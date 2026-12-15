using System.Collections.ObjectModel;
using System.Collections.Specialized;
using XTerminal.UI.Views;

namespace XTerminal.UI.Tests;

/// <summary>The first view's cap (§6.3) over a change-notifying list.</summary>
public sealed class RowListTests
{
    [Fact]
    public void Capped_rows_pass_adds_under_the_cap_and_batch_the_rest_into_one_reset()
    {
        var source = new ObservableCollection<object>();
        var capped = new CappedRows(source, 3);
        var seen = new List<NotifyCollectionChangedAction>();
        capped.CollectionChanged += (_, e) => seen.Add(e.Action);

        source.Add("a");
        source.Add("b");
        source.Add("c");
        Assert.Equal([NotifyCollectionChangedAction.Add, NotifyCollectionChangedAction.Add, NotifyCollectionChangedAction.Add], seen);

        // Past the cap at the end: nothing shown changes.
        seen.Clear();
        source.Add("d");
        Assert.Empty(seen);
        Assert.Equal(3, capped.Count);

        // Inside a full first view: one Reset for the whole batch.
        capped.Batch(() =>
        {
            source.Insert(0, "x");
            source.Insert(1, "y");
        });
        Assert.Equal([NotifyCollectionChangedAction.Reset], seen);
        Assert.Equal(["x", "y", "a"], capped);
    }
}
