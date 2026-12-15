using System.IO.Enumeration;
using XTerminal.Extensibility;

namespace XTerminal.Modules.Files;

/// <summary><c>Find &lt;name or pattern&gt;</c>: finds files and folders by name under a folder (§7.8). A bare word matches
/// names that contain it; <c>*</c> and <c>?</c> match the whole name. Case is ignored.</summary>
[Command("Find", Id = "files.find", Summary = "Finds files and folders by name.", Safety = Safety.ReadOnly, Traits = Traits.LongRunning)]
[Example("Find README", "Finds files and folders whose names contain README.")]
[Example("Find *.cs", "Finds the C# files under Here.")]
[Example(@"Find src\*.csproj", "Finds the project files under src.")]
public sealed class Find : ICommand
{
    /// <summary>The name or pattern. Binding resolves its folder part; a bare one searches Here.</summary>
    [Argument(0, Summary = "A name or a pattern")]
    public required PathPattern Pattern { get; init; }

    /// <inheritdoc/>
    public async ValueTask RunAsync(CommandContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        (string folder, string name) = NamePattern.Split(Pattern.Value, context.Session.Here);
        if (NamePattern.HasWildcard(folder))
        {
            throw new CommandException(@"Wildcards go in the last part: `Find src\*.cs`", "files.invalid-pattern");
        }

        if (name.Length == 0)
        {
            throw new CommandException($"Find needs a name after the folder: `Find {PathText.Value(PathParts.Combine(folder, "README"))}`",
                "files.invalid-pattern");
        }

        await FolderCheck.RequireFolderAsync(context.Files, folder, cancellationToken).ConfigureAwait(false);
        var walk = new FolderWalk(context, includeHidden: false);
        int matches = 0;
        await foreach (FileEntry entry in walk.WalkAsync(folder, cancellationToken).ConfigureAwait(false))
        {
            if (NamePattern.Matches(name, entry.Name))
            {
                context.Out.Write(entry);
                matches++;
            }
        }

        string folders = PathParts.Count(walk.FoldersListed, "folder");
        if (matches == 0)
        {
            context.Out.Message(Severity.Info, NamePattern.HasWildcard(name)
                ? $"No names match {name}."
                : $"No names match {name}. To search inside files: `Find {PathText.Quoted(name)}`");
            context.Out.Summary($"No matches in {folders}");
            return;
        }

        context.Out.Summary($"{Plural.Of(matches, "match", "matches")} in {folders}");
    }
}

/// <summary>Name patterns (§7.8): <c>*</c> and <c>?</c> match the whole name; a plain word matches names that contain it.</summary>
internal static class NamePattern
{
    public static bool HasWildcard(string text) => text.AsSpan().IndexOfAny('*', '?') >= 0;

    /// <summary>The folder to search and the name part. A pattern with a folder part searches there (binding made it
    /// absolute); a bare pattern searches Here.</summary>
    public static (string Folder, string Name) Split(string pattern, string here)
    {
        int separator = pattern.LastIndexOfAny(['\\', '/']);
        if (separator < 0)
        {
            return (here, pattern);
        }

        string folder = pattern[..separator];
        if (folder.Length == 0 || (folder.Length == 2 && folder[1] == ':'))
        {
            folder += @"\";
        }

        bool absolute = folder.StartsWith(@"\\", StringComparison.Ordinal) || (folder.Length >= 3 && folder[1] == ':');
        return (absolute ? folder : PathParts.Combine(here, folder), pattern[(separator + 1)..]);
    }

    public static bool Matches(string pattern, string name) =>
        HasWildcard(pattern)
            ? FileSystemName.MatchesSimpleExpression(pattern, name, ignoreCase: true)
            : name.Contains(pattern, StringComparison.OrdinalIgnoreCase);
}

/// <summary>Counts with their nouns, for nouns whose plural isn't an added s.</summary>
internal static class Plural
{
    public static string Of(long count, string one, string many) =>
        string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{count} {(count == 1 ? one : many)}");
}
