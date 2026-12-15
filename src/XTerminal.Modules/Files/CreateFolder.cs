using XTerminal.Extensibility;

namespace XTerminal.Modules.Files;

/// <summary><c>Create folder</c>: creates a folder and any missing parent folders, one at a time, so <c>Undo</c>
/// removes them deepest first while they are empty (architecture §3.6, §7.8).</summary>
[Command("Create", Kind = "folder", Id = "files.create-folder", Summary = "Creates a folder.", Safety = Safety.Modifies,
    Reversible = Reversible.WhenJournaled)]
[Example("Create folder assets", "Creates the folder assets in Here.")]
[Example(@"Create folder docs\images", "Creates images inside docs.")]
public sealed class CreateFolder : ICommand
{
    /// <summary>The new folder.</summary>
    [Argument(0, Summary = "The new folder")]
    public required FolderPath Name { get; init; }

    /// <inheritdoc/>
    public async ValueTask RunAsync(CommandContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        string folder = Name.Value;
        if (await context.Files.GetAsync(folder, cancellationToken).ConfigureAwait(false) is { } existing)
        {
            throw existing.IsFolder
                ? new CommandException($"The folder {folder} already exists.", "files.already-exists")
                : new CommandException($"{folder} is a file, not a folder.", "files.not-a-folder");
        }

        // The missing parents, deepest last.
        var missing = new List<string> { folder };
        for (string? parent = PathParts.Parent(folder); parent is not null; parent = PathParts.Parent(parent))
        {
            FileEntry? entry = await context.Files.GetAsync(parent, cancellationToken).ConfigureAwait(false);
            if (entry is { IsFolder: true })
            {
                break;
            }

            if (entry is not null)
            {
                throw new CommandException($"{parent} is a file, not a folder.", "files.not-a-folder");
            }

            missing.Insert(0, parent);
        }

        FileEntry created = null!;
        foreach (string path in missing)
        {
            created = await context.Effects.CreateFolderAsync(path, cancellationToken).ConfigureAwait(false);
        }

        context.Out.Write(created);
        string parents = missing.Count > 1 ? $" and {PathParts.Count(missing.Count - 1, "parent folder")}" : string.Empty;
        context.Out.Summary(context.Effects.Mode == RunMode.Preview ? $"Would create {folder}{parents}" : $"Created {folder}{parents}");
    }
}
