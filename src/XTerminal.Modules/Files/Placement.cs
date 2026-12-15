using XTerminal.Extensibility;

namespace XTerminal.Modules.Files;

/// <summary>Where <c>Copy</c> and <c>Move</c> put each target (architecture §4.4, build plan 5.5): inside an existing
/// folder under its own name, or, for one target, at the destination itself.</summary>
internal static class Placement
{
    /// <summary>Pairs each target with its new path, or throws the user-facing error.</summary>
    /// <param name="files">The file queries.</param>
    /// <param name="targets">The targets, absolute.</param>
    /// <param name="destination">The destination, absolute.</param>
    /// <param name="verb">The command's verb in lower case, for messages: <c>copy</c>, <c>move</c>.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    public static async ValueTask<IReadOnlyList<(FileEntry Source, string Destination)>> PlaceAsync(IFileQueries files,
        IReadOnlyList<string> targets, string destination, string verb, CancellationToken cancellationToken)
    {
        FileEntry? into = await files.GetAsync(destination, cancellationToken).ConfigureAwait(false);
        if (into is null && targets.Count > 1)
        {
            throw new CommandException($"There is no folder {destination}.", "files.not-found",
                $"Create it first, or {verb} one item to a new name.", [$"Create folder {PathText.Value(destination)}"]);
        }

        if (into is { IsFolder: false } && targets.Count > 1)
        {
            throw new CommandException($"{destination} is a file, not a folder.", "files.not-a-folder",
                $"To {verb} several items, give a folder.");
        }

        var pairs = new List<(FileEntry, string)>();
        foreach (string target in targets)
        {
            FileEntry source = await files.GetAsync(target, cancellationToken).ConfigureAwait(false)
                ?? throw new CommandException($"There is no file or folder {target}.", "files.not-found");
            string to;
            if (into is { IsFolder: true })
            {
                to = PathParts.Combine(destination, PathParts.Name(target));
            }
            else if (into is null || !source.IsFolder)
            {
                // One target to a new name (Copy a.txt b.txt), or one file onto a file (Copy decides Overwrite).
                to = destination;
            }
            else
            {
                throw new CommandException($"{destination} is a file, not a folder.", "files.not-a-folder");
            }

            if (PathParts.Same(target, to))
            {
                throw new CommandException($"{target} is already in {PathParts.Parent(to) ?? to}.", "files.already-there",
                    $"To make a second copy, give it a new name: `Copy {PathText.Value(target)} <new name>`.");
            }

            if (source.IsFolder && PathParts.IsUnder(to, target))
            {
                throw new CommandException($"xTerminal can't {verb} {target} into itself.", "files.into-itself",
                    "Pick a destination outside the folder.");
            }

            pairs.Add((source, to));
        }

        return pairs;
    }
}
