using XTerminal.Core;
using XTerminal.Core.Language;

namespace XTerminal.UI;

/// <summary>What Enter did with a line in the walking skeleton. Nothing runs yet (M1), so a block shows what
/// would happen.</summary>
public enum BlockOutcome
{
    /// <summary>The line resolves to one command: Enter would run it (or confirm it first).</summary>
    WouldRun,

    /// <summary>Enter would open the chooser.</summary>
    Chooser,

    /// <summary>The line needs more input or has problems; the block shows the diagnostics.</summary>
    Diagnostic,

    /// <summary>A <c>?</c> line: the request would go to the assistant.</summary>
    Ask,
}

/// <summary>A block in the Console (architecture §6.1): the input as typed and, for now, the interpretation that
/// Enter acted on.</summary>
/// <param name="Number">The block number (<c>#1</c>).</param>
/// <param name="Input">The line as typed, or <c>typed → Canonical</c> when a spelling was used.</param>
/// <param name="Outcome">What Enter did.</param>
/// <param name="Summary">One line: what would happen.</param>
/// <param name="Details">The lines under it: the strip, the chooser's candidates or the diagnostics.</param>
public sealed record ConsoleBlock(int Number, string Input, BlockOutcome Outcome, string Summary, IReadOnlyList<string> Details)
{
    /// <summary>The note on every block until commands run (M1).</summary>
    public const string NotRunNote = "Nothing ran: this preview build shows what a line means. Commands run from M1.";

    /// <summary>The header: number and input.</summary>
    public string Header => $"#{Number}  {Input}";

    /// <summary>The details as one text.</summary>
    public string Body => string.Join('\n', Details);

    /// <summary>True when Enter would run the line.</summary>
    public bool IsWouldRun => Outcome == BlockOutcome.WouldRun;

    /// <summary>True when Enter would open the chooser or ask the assistant: the user has to say more.</summary>
    public bool IsChooser => Outcome is BlockOutcome.Chooser or BlockOutcome.Ask;

    /// <summary>True when the block shows diagnostics.</summary>
    public bool IsDiagnostic => Outcome == BlockOutcome.Diagnostic;

    /// <summary>Builds the block for a line that Enter acted on.</summary>
    /// <param name="number">The block number.</param>
    /// <param name="input">The line as typed.</param>
    /// <param name="interpretation">The language's interpretation of the line.</param>
    /// <param name="registry">The registry, for the chooser candidates' summaries.</param>
    public static ConsoleBlock From(int number, string input, Interpretation interpretation, CommandRegistry registry)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(interpretation);
        ArgumentNullException.ThrowIfNull(registry);

        var details = new List<string>();
        string header = interpretation.Top?.Arrow ?? input;
        (BlockOutcome outcome, string summary) = interpretation.Enter switch
        {
            EnterAction.Run => (BlockOutcome.WouldRun, $"Would run: {interpretation.Top?.Text}"),
            EnterAction.Confirm => (BlockOutcome.WouldRun, $"Would ask you to confirm, then run: {interpretation.Top?.Text}"),
            EnterAction.Chooser => (BlockOutcome.Chooser, "Would open the chooser."),
            EnterAction.Ask => (BlockOutcome.Ask, "Would ask the assistant."),
            EnterAction.Complete => (BlockOutcome.Diagnostic, "Needs more: " + string.Join(", ", interpretation.Top?.Missing ?? [])),
            _ => (BlockOutcome.Diagnostic, "Can't run this line."),
        };

        switch (outcome)
        {
            case BlockOutcome.WouldRun:
                details.AddRange(interpretation.Strip);
                break;
            case BlockOutcome.Chooser:
                details.AddRange(interpretation.Strip);
                for (int i = 0; i < interpretation.Choices.Count; i++)
                {
                    Candidate choice = interpretation.Choices[i];
                    string? about = registry.Find(choice.Form.Id)?.Summary;
                    details.Add(about is null ? $"{i + 1}. {choice.Text}" : $"{i + 1}. {choice.Text}  ({about})");
                }

                if (interpretation.ChooserFooter is { } footer)
                {
                    details.Add(footer);
                }

                break;
            case BlockOutcome.Ask:
                details.Add(string.IsNullOrWhiteSpace(interpretation.AiRequest)
                    ? "Type what you want after the ?."
                    : $"Request: {interpretation.AiRequest}");
                details.Add("The assistant arrives in M3.");
                break;
            default:
                foreach (LanguageDiagnostic diagnostic in interpretation.Diagnostics)
                {
                    details.Add(diagnostic.Message);
                    details.AddRange(diagnostic.Suggestions.Select(suggestion => $"Try: {suggestion}"));
                }

                if (details.Count == 0)
                {
                    details.AddRange(interpretation.Strip);
                }

                break;
        }

        if (interpretation.Teaching is { } teaching)
        {
            details.Add(teaching);
        }

        details.Add(NotRunNote);
        return new ConsoleBlock(number, header, outcome, summary, details);
    }
}
