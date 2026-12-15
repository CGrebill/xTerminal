using XTerminal.Core;
using XTerminal.Core.Language;

namespace XTerminal.UI;

/// <summary>What a notice says about the line Enter acted on.</summary>
public enum NoticeKind
{
    /// <summary>The line needs the chooser: it has several readings.</summary>
    Chooser,

    /// <summary>A <c>?</c> line: the request would go to the assistant.</summary>
    Ask,

    /// <summary>The line needs more input or has problems; the notice shows the diagnostics.</summary>
    Diagnostic,

    /// <summary>Not about a line: something xTerminal tells the user at start, such as an undo journal it couldn't
    /// use (§10.2).</summary>
    Startup,
}

/// <summary>A notice in the Console: Enter on a line that doesn't run. It is unnumbered and has no session block
/// (architecture §5.6: a line that doesn't bind creates none).</summary>
/// <param name="Input">The line as typed, or <c>typed → Canonical</c> when a spelling was used.</param>
/// <param name="Kind">What the notice is about.</param>
/// <param name="Summary">One line: why nothing ran.</param>
/// <param name="Details">The lines under it: the chooser's candidates or the diagnostics.</param>
public sealed record NoticeBlock(string Input, NoticeKind Kind, string Summary, IReadOnlyList<string> Details)
{
    /// <summary>The details as one text.</summary>
    public string Body => string.Join('\n', Details);

    /// <summary>True when the user has to say more: the chooser or the assistant.</summary>
    public bool IsChooser => Kind is NoticeKind.Chooser or NoticeKind.Ask;

    /// <summary>True when the notice shows diagnostics or a refusal.</summary>
    public bool IsDiagnostic => Kind is NoticeKind.Diagnostic;

    /// <summary>True for a notice from xTerminal itself, not about a line: the rail shows a warning.</summary>
    public bool IsStartup => Kind is NoticeKind.Startup;

    /// <summary>A notice from xTerminal at start (§10.2): for example, the undo journal was written by a newer
    /// xTerminal, couldn't be read, or is in use by another xTerminal.</summary>
    /// <param name="title">What it is about, e.g. <c>Undo journal</c>.</param>
    /// <param name="text">What happened and what it means.</param>
    public static NoticeBlock Startup(string title, string text)
    {
        ArgumentNullException.ThrowIfNull(title);
        ArgumentNullException.ThrowIfNull(text);
        return new NoticeBlock(title, NoticeKind.Startup, text, []);
    }

    /// <summary>Builds the notice for a line that Enter doesn't run.</summary>
    /// <param name="input">The line as typed.</param>
    /// <param name="interpretation">The language's interpretation of the line.</param>
    /// <param name="registry">The registry, for the chooser candidates' summaries.</param>
    public static NoticeBlock From(string input, Interpretation interpretation, CommandRegistry registry)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(interpretation);
        ArgumentNullException.ThrowIfNull(registry);

        var details = new List<string>();
        string header = interpretation.Top?.Arrow ?? input;
        (NoticeKind kind, string summary) = interpretation.Enter switch
        {
            EnterAction.Chooser => (NoticeKind.Chooser, "Nothing to choose from."),
            EnterAction.Ask => (NoticeKind.Ask, "Would ask the assistant."),
            EnterAction.Complete => (NoticeKind.Diagnostic, "Needs more: " + string.Join(", ", interpretation.Top?.Missing ?? [])),
            _ => (NoticeKind.Diagnostic, "Can't run this line."),
        };

        switch (kind)
        {
            case NoticeKind.Chooser:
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
            case NoticeKind.Ask:
                details.Add(string.IsNullOrWhiteSpace(interpretation.AiRequest)
                    ? "Type what you want after the ?."
                    : $"Request: {interpretation.AiRequest}");
                details.Add("The assistant arrives in M3.");
                break;
            default:
                AddDiagnostics(details, interpretation.Diagnostics);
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

        return new NoticeBlock(header, kind, summary, details);
    }

    /// <summary>Builds the notice for a line that Enter ran but that didn't bind (§5.6).</summary>
    /// <param name="input">The line as typed.</param>
    /// <param name="interpretation">The language's interpretation of the line.</param>
    /// <param name="diagnostics">Why it didn't bind.</param>
    public static NoticeBlock NotBound(string input, Interpretation interpretation, IReadOnlyList<LanguageDiagnostic> diagnostics)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(interpretation);
        ArgumentNullException.ThrowIfNull(diagnostics);

        var details = new List<string>();
        AddDiagnostics(details, diagnostics);
        return new NoticeBlock(interpretation.Top?.Arrow ?? input, NoticeKind.Diagnostic, "Can't run this line.", details);
    }

    private static void AddDiagnostics(List<string> details, IReadOnlyList<LanguageDiagnostic> diagnostics)
    {
        foreach (LanguageDiagnostic diagnostic in diagnostics)
        {
            details.Add(diagnostic.Message);
            details.AddRange(diagnostic.Suggestions.Select(suggestion => $"Try: {suggestion}"));
        }
    }
}
