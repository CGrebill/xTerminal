using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using Avalonia.Threading;
using XTerminal.Core.Engine;
using XTerminal.Core.Language;

namespace XTerminal.UI;

/// <summary>A session block as the Console shows it (architecture §6.1, §6.3): the header, Here, the state for the
/// rail, the summary, the duration and the first items. The block's events are raised on the command's threads; they
/// only wake this view model, which catches up on the UI thread in one coalesced job per burst.</summary>
public sealed class BlockViewModel : INotifyPropertyChanged
{
    /// <summary>How many items the block shows before the "Show all N" line (§6.3, bounded first view).</summary>
    public const int FirstView = 200;

    private int _drainPosted;
    private int _shown;

    /// <summary>Wraps a block and starts following it.</summary>
    /// <param name="block">The session block.</param>
    public BlockViewModel(IBlock block)
    {
        ArgumentNullException.ThrowIfNull(block);
        Block = block;
        Header = $"#{block.Number}  {block.Arrow ?? block.Input}";
        block.Items.ItemsAppended += (_, _) => Wake();
        block.StateChanged += (_, _) => Wake();

        // The runner may have written items or changed the state before these handlers were added: catch up now.
        Drain();
    }

    /// <inheritdoc/>
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>The session block.</summary>
    public IBlock Block { get; }

    /// <summary>The block's number.</summary>
    public int Number => Block.Number;

    /// <summary>The header: <c>#n</c> and the arrow or the line as typed.</summary>
    public string Header { get; }

    /// <summary>Here when the line was bound.</summary>
    public string Here => Block.Here;

    /// <summary>The state as last seen on the UI thread.</summary>
    public BlockState State { get; private set; } = BlockState.Pending;

    /// <summary>The summary, or the state in words until the command sets one.</summary>
    public string Summary { get; private set; } = string.Empty;

    /// <summary>How long it ran (<c>12 ms</c>, <c>1.4 s</c>), once it is final; otherwise empty.</summary>
    public string DurationText { get; private set; } = string.Empty;

    /// <summary>The first <see cref="FirstView"/> items, in the order they were written.</summary>
    public ObservableCollection<object> Items { get; } = [];

    /// <summary>How many items the block has in all.</summary>
    public int TotalCount { get; private set; }

    /// <summary>"Show all N" when there are more items than the first view shows; otherwise empty. It does nothing yet.</summary>
    public string ShowAllText => TotalCount > FirstView ? $"Show all {TotalCount}" : string.Empty;

    /// <summary>True when the "Show all N" line shows.</summary>
    public bool HasMore => TotalCount > FirstView;

    /// <summary>True while the block waits or runs: the rail shows the accent.</summary>
    public bool IsActive => !State.IsFinal();

    /// <summary>True when it succeeded.</summary>
    public bool IsSucceeded => State == BlockState.Succeeded;

    /// <summary>True when it finished with per-item errors.</summary>
    public bool IsWarning => State == BlockState.Warnings;

    /// <summary>True when it failed or was abandoned.</summary>
    public bool IsFailed => State is BlockState.Failed or BlockState.Abandoned;

    /// <summary>True when it was stopped, denied or only previewed: the rail stays muted.</summary>
    public bool IsStopped => State is BlockState.Cancelled or BlockState.Denied or BlockState.Previewed;

    /// <summary>A duration in words.</summary>
    /// <param name="duration">The duration.</param>
    public static string FormatDuration(TimeSpan duration) => duration.TotalSeconds < 1
        ? string.Create(CultureInfo.InvariantCulture, $"{duration.TotalMilliseconds:F0} ms")
        : string.Create(CultureInfo.InvariantCulture, $"{duration.TotalSeconds:F1} s");

    /// <summary>Called on the block's threads: posts one catch-up job unless one is already waiting.</summary>
    private void Wake()
    {
        if (Interlocked.Exchange(ref _drainPosted, 1) == 0)
        {
            Dispatcher.UIThread.Post(Drain, DispatcherPriority.Background);
        }
    }

    /// <summary>On the UI thread: reads the block as it is now and shows what is new.</summary>
    private void Drain()
    {
        // Cleared first, so a wake-up that arrives while this runs posts another job and nothing is missed.
        Volatile.Write(ref _drainPosted, 0);

        BlockState state = Block.State;
        string summary = Block.Summary ?? StateText(state);
        string duration = Block.Duration is { } d ? FormatDuration(d) : string.Empty;
        int total = Block.Items.Count;

        if (_shown < Math.Min(total, FirstView))
        {
            foreach (object item in Block.Items.Slice(_shown, Math.Min(total, FirstView) - _shown))
            {
                Items.Add(item);
            }

            _shown = Items.Count;
        }

        if (total != TotalCount)
        {
            bool hadMore = HasMore;
            TotalCount = total;
            Changed(nameof(TotalCount));
            Changed(nameof(ShowAllText));
            if (hadMore != HasMore)
            {
                Changed(nameof(HasMore));
            }
        }

        if (state != State)
        {
            State = state;
            Changed(nameof(State));
            Changed(nameof(IsActive));
            Changed(nameof(IsSucceeded));
            Changed(nameof(IsWarning));
            Changed(nameof(IsFailed));
            Changed(nameof(IsStopped));
        }

        if (summary != Summary)
        {
            Summary = summary;
            Changed(nameof(Summary));
        }

        if (duration != DurationText)
        {
            DurationText = duration;
            Changed(nameof(DurationText));
        }
    }

    private static string StateText(BlockState state) => state switch
    {
        BlockState.Pending or BlockState.Queued => "Waiting…",
        BlockState.Running => "Running…",
        BlockState.Stopping => "Stopping…",
        BlockState.Succeeded => "Done.",
        BlockState.Warnings => "Done, with errors.",
        BlockState.Failed => "Failed.",
        BlockState.Cancelled => "Stopped.",
        BlockState.Abandoned => "Stopped; the command didn't finish.",
        BlockState.Denied => "Not run.",
        BlockState.Previewed => "Previewed.",
        _ => state.ToString(),
    };

    private void Changed(string property) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(property));
}
