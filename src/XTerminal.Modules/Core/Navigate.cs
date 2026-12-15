using XTerminal.Extensibility;

namespace XTerminal.Modules.Core;

/// <summary><c>Navigate</c>: changes Here (D-053). It runs on the session's serial queue (§5.3).</summary>
[Command("Navigate", Id = "core.navigate", Summary = "Changes Here.", Safety = Safety.ReadOnly, Traits = Traits.SessionState)]
[Example("Navigate src", "Makes src Here.")]
[Example("Navigate Up", "Goes to the parent folder.")]
[Example("Navigate Back", "Goes back to the previous folder.")]
[Example("Navigate Home", "Goes to your home folder.")]
public sealed class Navigate : ICommand
{
    private const string _forms = "`Navigate <folder>`, `Navigate Up`, `Navigate Back` or `Navigate Home`";

    /// <summary>The folder to go to, resolved against the Here of the line.</summary>
    [Argument(0, Summary = "The folder to go to")]
    [MustExist]
    public FolderPath? Target { get; init; }

    /// <summary>Go to the parent folder.</summary>
    [Keyword("Up", Summary = "Go to the parent folder")]
    public bool Up { get; init; }

    /// <summary>Go to the previous folder.</summary>
    [Keyword("Back", Summary = "Go to the previous folder")]
    public bool Back { get; init; }

    /// <summary>Go to the home folder.</summary>
    [Keyword("Home", Summary = "Go to the home folder")]
    public bool Home { get; init; }

    /// <inheritdoc/>
    public async ValueTask RunAsync(CommandContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        ISessionMutator session = context.SessionState
            ?? throw new InvalidOperationException("Navigate needs the session's state; it declares Traits.SessionState.");

        int forms = (Target is null ? 0 : 1) + (Up ? 1 : 0) + (Back ? 1 : 0) + (Home ? 1 : 0);
        if (forms != 1)
        {
            throw new CommandException(forms == 0 ? $"Say where to go: {_forms}." : $"Say one place to go: {_forms}.", "core.navigate-where");
        }

        if (Back)
        {
            string folder = await session.BackAsync(cancellationToken).ConfigureAwait(false)
                ?? throw new CommandException("There is no earlier folder in this Console.", "core.no-earlier-folder");
            context.Out.Summary($"Here is now {folder}");
            return;
        }

        string target = Up
            ? context.Files.ParentOf(context.Session.Here)
                ?? throw new CommandException($"Already at the top: {context.Session.Here}", "core.at-top")
            : Home ? context.Session.Home
            : Target!.Value;
        // The folder as the file system names it, so Here doesn't keep the typed case (Navigate SRC).
        string here = (await FolderCheck.RequireFolderAsync(context.Files, target, cancellationToken).ConfigureAwait(false)).FullPath;
        await session.NavigateAsync(here, cancellationToken).ConfigureAwait(false);
        context.Out.Summary($"Here is now {here}");
    }
}
