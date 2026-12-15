using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using XTerminal.Core.Language;
using XTerminal.Extensibility;

namespace XTerminal.Core.Engine;

/// <summary>Who asks a block's prompt.</summary>
public enum PromptKind
{
    /// <summary>The runner, before the run: the block is AwaitingApproval and shows its plan (§3.8, §5.2).</summary>
    Confirm,

    /// <summary>The command, while it runs (<see cref="IUserInteraction.ConfirmAsync"/>): the block NeedsInput.</summary>
    Question,
}

/// <summary>A block's open yes-or-no question (architecture §6.1). UI-free: a UI shows it and calls <see cref="Answer"/>.</summary>
public sealed class BlockPrompt
{
    private readonly TaskCompletionSource<bool> _answer = new(TaskCreationOptions.RunContinuationsAsynchronously);

    internal BlockPrompt(PromptKind kind, string question, string confirmLabel, string cancelLabel, Safety safety)
    {
        Kind = kind;
        Question = question;
        ConfirmLabel = confirmLabel;
        CancelLabel = cancelLabel;
        Safety = safety;
    }

    /// <summary>Who asks.</summary>
    public PromptKind Kind { get; }

    /// <summary>The question.</summary>
    public string Question { get; }

    /// <summary>The label of the button that says yes.</summary>
    public string ConfirmLabel { get; }

    /// <summary>The label of the button that says no.</summary>
    public string CancelLabel { get; }

    /// <summary>How much a yes changes. For Destructive the UI never accepts a bare Enter (§6.1).</summary>
    public Safety Safety { get; }

    internal Task<bool> Answered => _answer.Task;

    /// <summary>Answers the prompt. Thread-safe.</summary>
    /// <param name="confirm">True for yes.</param>
    /// <returns>False when it was already answered or closed.</returns>
    public bool Answer(bool confirm) => _answer.TrySetResult(confirm);
}

/// <summary>One progress lane of a block (architecture §3.9).</summary>
/// <param name="Label">What is going on.</param>
/// <param name="Done">How much is done.</param>
/// <param name="Total">The total, or null when it isn't known.</param>
/// <param name="Detail">What is being worked on, or null.</param>
/// <param name="Ended">True once the lane ended.</param>
public sealed record ProgressLaneInfo(string Label, long Done, long? Total, string? Detail, bool Ended);

/// <summary>The progress reporter of one block: it keeps only the latest value per lane and raises the block's
/// <see cref="IBlock.ProgressChanged"/>. A UI coalesces to its frame (§3.9).</summary>
internal sealed class ProgressReporter(Block block) : IProgressReporter
{
    public IProgressLane Begin(string label, long? total = null)
    {
        ArgumentNullException.ThrowIfNull(label);
        int index = block.AddLane(new ProgressLaneInfo(label, 0, total, null, Ended: false));
        return new Lane(block, index);
    }

    private sealed class Lane(Block block, int index) : IProgressLane
    {
        private int _ended;

        public void Report(long done, string? detail = null)
        {
            if (Volatile.Read(ref _ended) == 0)
            {
                block.UpdateLane(index, lane => lane with { Done = done, Detail = detail });
            }
        }

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _ended, 1) == 0)
            {
                block.UpdateLane(index, lane => lane with { Ended = true });
            }
        }
    }
}

/// <summary>Asks the user from inside a running block (architecture §3.9): the block NeedsInput until the prompt is
/// answered. A no cancels the block.</summary>
internal sealed class BlockInteraction(Block block, InvocationInfo invocation) : IUserInteraction
{
    public async ValueTask<bool> ConfirmAsync(ConfirmRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (invocation.Mode == RunMode.Preview)
        {
            throw new InvalidOperationException("A preview changes nothing, so it never asks.");
        }

        if (invocation.Invoker == Invoker.LiveView)
        {
            // Live views never prompt (§6.5).
            return false;
        }

        var prompt = new BlockPrompt(PromptKind.Question, request.Question, request.ConfirmLabel, request.CancelLabel, request.Safety);
        bool yes;
        block.SetState(BlockState.NeedsInput);
        block.OpenPrompt(prompt);
        try
        {
            yes = await prompt.Answered.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            prompt.Answer(false);
            block.ClosePrompt(prompt);
        }

        block.SetState(BlockState.Running);
        if (!yes)
        {
            block.Stop();
        }

        return yes;
    }
}

/// <summary>The digest of a plan (architecture §3.5): SHA-256 over the sorted <c>kind|target|detail|size</c> lines of
/// its <see cref="PlannedChange"/> items. Nothing else enters it: no order, temporary names or times.</summary>
public static class PlanDigest
{
    /// <summary>Computes the digest.</summary>
    /// <param name="items">A plan's items; only the <see cref="PlannedChange"/>s count.</param>
    /// <returns>Lowercase hex.</returns>
    public static string Compute(IEnumerable<object> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        IEnumerable<string> lines = items.OfType<PlannedChange>()
            .Select(c => string.Join('|', c.Kind.ToString(), c.Target, c.Detail ?? string.Empty,
                c.Size?.ToString(CultureInfo.InvariantCulture) ?? string.Empty))
            .Order(StringComparer.Ordinal);
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('\n', lines))));
    }
}
