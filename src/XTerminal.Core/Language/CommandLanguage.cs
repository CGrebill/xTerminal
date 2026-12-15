using XTerminal.Extensibility;

namespace XTerminal.Core.Language;

/// <summary>The command language of architecture §4: tokenizer, one-word dispatch, binder, spellings, the Enter
/// rule and the strip. Stateless; every call reads only its <see cref="ParseContext"/>.</summary>
public sealed class CommandLanguage : ICommandLanguage
{
    /// <inheritdoc/>
    public Interpretation Interpret(string text, ParseContext context)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(context);
        return new Resolver(context, depth: 0).Interpret(text);
    }

    /// <inheritdoc/>
    public RenderResult ToCanonicalText(CommandForm form, ParseContext context)
    {
        ArgumentNullException.ThrowIfNull(form);
        ArgumentNullException.ThrowIfNull(context);
        return new Resolver(context, depth: 0).RenderChecked(form, userWords: true);
    }

    /// <inheritdoc/>
    public BindResult Bind(Candidate candidate, ParseContext context)
    {
        ArgumentNullException.ThrowIfNull(candidate);
        ArgumentNullException.ThrowIfNull(context);
        return CommandBinding.Bind(candidate, context);
    }
}

/// <summary>A candidate before it becomes public: its binding, where it comes from and the spelling used.</summary>
internal sealed class Reading(Binding binding, CandidateSource source)
{
    public Binding Binding { get; } = binding;

    public CandidateSource Source { get; } = source;

    public string? Spelling { get; init; }

    public ArrowMode Arrow { get; init; } = ArrowMode.Always;

    public IReadOnlyList<LanguageDiagnostic> Notes { get; init; } = [];

    /// <summary>For a spelling reading: the reading that takes a colliding keyword or special word literally (§4.3).</summary>
    public Reading? CollidesWith { get; init; }

    public CommandForm Form => field ??= Binding.ToForm();
}

/// <summary>Values that have no descriptor to come from yet. Provisional (M0): they move to item types' default
/// actions (§3.10) and the process module's profiles (§7) when those exist.</summary>
internal static class LanguageDefaults
{
    /// <summary>The default action of a folder item: <c>..</c> or <c>C:\src</c> navigates (§4.3 Bare path).</summary>
    public const string FolderAction = "core.navigate";

    /// <summary>The default action of a file item: <c>notes.md</c> opens.</summary>
    public const string FileAction = "files.open";

    /// <summary><c>Undo</c>: its strip names what it would reverse (AQ-83).</summary>
    public const string UndoAction = "core.undo";

    /// <summary>Commands besides ReadOnly ones that a CommandLine value may repeat: <c>Build</c> and <c>Test</c> (OP-08).</summary>
    public static readonly HashSet<string> RepeatableIds = new(StringComparer.Ordinal) { "project.build", "project.test" };

    /// <summary>cmd built-ins, which get the explicit, never auto-run <c>Run cmd /d /c &lt;line&gt;</c> candidate (§4.5).</summary>
    public static readonly HashSet<string> CmdBuiltIns = new(StringComparer.OrdinalIgnoreCase)
    {
        "assoc", "break", "call", "cd", "chdir", "cls", "color", "copy", "date", "del", "dir", "echo", "endlocal", "erase",
        "for", "ftype", "goto", "if", "md", "mkdir", "mklink", "move", "path", "pause", "popd", "prompt", "pushd", "rd",
        "rem", "ren", "rename", "rmdir", "set", "setlocal", "shift", "start", "time", "title", "type", "ver", "verify", "vol",
    };

    /// <summary>True when a CommandLine value may repeat the binding: ReadOnly, or Build and Test; never Destructive (OP-08).</summary>
    public static bool Repeatable(Binding binding) =>
        binding.Safety == Safety.ReadOnly || (binding.Safety != Safety.Destructive && RepeatableIds.Contains(binding.Command.Id));
}
