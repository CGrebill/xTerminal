using System.Buffers;
using XTerminal.Extensibility;

namespace XTerminal.Modules.Files;

/// <summary><c>Rename</c>: gives a file or folder a new name in the same folder (architecture §7.8). A change of case
/// only goes through a temporary name.</summary>
[Command("Rename", Id = "files.rename", Summary = "Renames a file or folder.", Safety = Safety.Modifies, Reversible = Reversible.WhenJournaled)]
[Example("Rename README.md Notes.md", "Renames README.md to Notes.md.")]
[Example("Rename docs \"User guide\"", "Renames the docs folder to User guide.")]
public sealed class Rename : ICommand
{
    private static readonly SearchValues<char> Separators = SearchValues.Create(@"\/:");
    private static readonly SearchValues<char> NotAllowed = SearchValues.Create("*?\"<>|");

    /// <summary>The file or folder.</summary>
    [Argument(0, Summary = "The file or folder to rename")]
    [MustExist]
    public required FileOrFolder Target { get; init; }

    /// <summary>The new name, without a folder.</summary>
    [Argument(1, Summary = "The new name")]
    public required Text NewName { get; init; }

    /// <inheritdoc/>
    public async ValueTask RunAsync(CommandContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        string target = Target.Value;
        string name = NewName.Value;
        if (name.AsSpan().IndexOfAny(Separators) >= 0)
        {
            throw new CommandException($"{name} isn't a plain name: Rename keeps the item in its folder.", "files.invalid-name",
                $"To put it in another folder: `Move {PathText.Value(target)} {PathText.Value(name)}`");
        }

        if (name.Trim().Length == 0 || name.AsSpan().IndexOfAny(NotAllowed) >= 0)
        {
            throw new CommandException($"{name} isn't a name Windows allows.", "files.invalid-name",
                "Names can't use * ? \" < > |.");
        }

        string folder = PathParts.Parent(target)
            ?? throw new CommandException($"{target} is a drive or share; it can't be renamed here.", "files.invalid-name");
        string destination = PathParts.Combine(folder, name);
        if (string.Equals(PathParts.Name(target), name, StringComparison.Ordinal))
        {
            throw new CommandException($"{target} already has that name.", "files.already-exists");
        }

        bool caseOnly = PathParts.Same(target, destination);
        if (!caseOnly && await context.Files.GetAsync(destination, cancellationToken).ConfigureAwait(false) is not null)
        {
            throw new CommandException($"{destination} already exists.", "files.already-exists", "Pick another name.");
        }

        FileEntry renamed;
        if (caseOnly && context.Effects.Mode == RunMode.Run)
        {
            // Windows keeps the old case when a name changes only in case, so it goes through a temporary name. A preview
            // plans the one change the user sees.
            string temporary = PathParts.Combine(folder, $"{name}.{Guid.NewGuid():N}.renaming");
            await context.Effects.MoveAsync(target, temporary, cancellationToken).ConfigureAwait(false);
            renamed = await context.Effects.MoveAsync(temporary, destination, CancellationToken.None).ConfigureAwait(false);
        }
        else
        {
            renamed = await context.Effects.MoveAsync(target, destination, cancellationToken).ConfigureAwait(false);
        }

        context.Out.Write(renamed);
        context.Out.Summary(context.Effects.Mode == RunMode.Preview ? $"Would rename {target} to {name}" : $"Renamed {target} to {name}");
    }
}
