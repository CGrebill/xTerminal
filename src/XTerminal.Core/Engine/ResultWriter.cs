using XTerminal.Extensibility;

namespace XTerminal.Core.Engine;

/// <summary>Writes a command's results into its block.</summary>
internal sealed class ResultWriter(Block block) : IResultWriter
{
    public void Write<T>(T item)
        where T : notnull => block.Append([item]);

    public void WriteMany<T>(IEnumerable<T> items)
        where T : notnull
    {
        ArgumentNullException.ThrowIfNull(items);
        block.Append([.. items.Select(item => (object)item)]);
    }

    public void Message(Severity severity, string text) => block.Append([new MessageItem(severity, text)]);

    public void Summary(string text) => block.Summary = text;
}

/// <summary>Writes a Preview pass's results into a plan (§3.5): the plan, not the block's items, is a preview's content.</summary>
internal sealed class PlanWriter(Block block, ResultBuffer plan) : IResultWriter
{
    public void Write<T>(T item)
        where T : notnull => plan.Append([item]);

    public void WriteMany<T>(IEnumerable<T> items)
        where T : notnull
    {
        ArgumentNullException.ThrowIfNull(items);
        plan.Append([.. items.Select(item => (object)item)]);
    }

    public void Message(Severity severity, string text) => plan.Append([new MessageItem(severity, text)]);

    public void Summary(string text) => block.Summary = text;
}

/// <summary>The session as a command sees it: frozen at bind (§5.3).</summary>
internal sealed record SessionSnapshot(string ConsoleName, string Here, string Home, IReadOnlyDictionary<string, string> Environment)
    : ISessionSnapshot;
