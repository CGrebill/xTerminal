using System.Globalization;
using XTerminal.Extensibility;

namespace XTerminal.Modules.Core;

/// <summary>What <c>Undo</c> and <c>Undo checkpoint</c> share: the journal, the plan as messages or planned changes,
/// and the report of what was undone (architecture §5.4).</summary>
internal static class UndoReport
{
    /// <summary>The journal, which only core commands receive (§2.3 rule 1).</summary>
    public static IUndoService Journal(CommandContext context) =>
        context.Undo ?? throw new InvalidOperationException("The undo journal is given only to core commands.");

    /// <summary>How an entry is named in messages: <c>#12 Copy src ToHere</c>.</summary>
    public static string Name(UndoEntryInfo entry) =>
        string.Create(CultureInfo.InvariantCulture, $"#{entry.BlockNumber} {entry.Text}");

    /// <summary>Writes the plan: planned changes in a preview, otherwise one message per step.</summary>
    public static void WritePlan(CommandContext context, UndoPlan plan)
    {
        foreach (UndoStepCheck step in plan.Steps)
        {
            if (context.Invocation.Mode == RunMode.Preview)
            {
                context.Out.Write(step.Change);
                if (!step.CanUndo)
                {
                    context.Out.Message(Severity.Warning, $"Would skip: {step.Description}: {step.Reason}");
                }
            }
            else
            {
                context.Out.Message(Severity.Info, "Will " + char.ToLowerInvariant(step.Description[0]) + step.Description[1..]);
            }
        }
    }

    /// <summary>Undoes the plan and reports each skipped step as an error. Returns how many steps ran and were skipped.</summary>
    public static async ValueTask<(int Done, int Skipped)> UndoAsync(CommandContext context, IUndoService journal, UndoPlan plan,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<UndoStepResult> results = await journal.UndoAsync(plan, cancellationToken).ConfigureAwait(false);
        int done = 0;
        int skipped = 0;
        foreach (UndoStepResult result in results)
        {
            if (result.Done)
            {
                done++;
                continue;
            }

            skipped++;
            context.Out.Write(new ErrorItem($"Skipped: {result.Step.Description}", "undo.precondition", result.Problem));
        }

        return (done, skipped);
    }

    /// <summary><c>3 of 4 steps; 1 skipped</c>.</summary>
    public static string Steps(int done, int skipped)
    {
        int total = done + skipped;
        string steps = string.Create(CultureInfo.InvariantCulture, $"{done} of {total} {(total == 1 ? "step" : "steps")}");
        return skipped == 0 ? steps : string.Create(CultureInfo.InvariantCulture, $"{steps}; {skipped} skipped");
    }
}
