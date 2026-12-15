using XTerminal.Extensibility;

namespace XTerminal.Modules.Files;

/// <summary><c>Open</c>: opens a file or folder in its default app (§7.8); a folder opens in Explorer. Files that run code
/// or change settings are refused: opening them would run them outside <c>Run</c>, its profiles and the AI policy.</summary>
[Command("Open", Id = "files.open", Summary = "Opens a file or folder in its default app.", Safety = Safety.ReadOnly)]
[Example("Open README.md", "Opens README.md in its default app.")]
[Example("Open docs", "Opens the docs folder in Explorer.")]
public sealed class Open : ICommand
{
    /// <summary>Programs, installers and links: <c>Run</c> starts the first four.</summary>
    private static readonly HashSet<string> Programs = new(StringComparer.OrdinalIgnoreCase) { ".exe", ".com", ".bat", ".cmd" };

    /// <summary>Scripts and settings files: <c>View</c> shows them.</summary>
    private static readonly HashSet<string> Scripts = new(StringComparer.OrdinalIgnoreCase)
    {
        ".ps1", ".psm1", ".vbs", ".vbe", ".js", ".jse", ".wsf", ".wsh", ".hta", ".reg",
    };

    /// <summary>Everything else that runs or installs something when opened. The list is knowingly incomplete: an
    /// association can make any type run code.</summary>
    private static readonly HashSet<string> Others = new(StringComparer.OrdinalIgnoreCase)
    {
        ".msi", ".msix", ".msixbundle", ".appx", ".appxbundle", ".msc", ".cpl", ".scr", ".pif", ".lnk", ".url", ".application", ".appref-ms",
    };

    /// <summary>The file or folder.</summary>
    [Argument(0, Summary = "The file or folder")]
    [MustExist]
    public required FileOrFolder Target { get; init; }

    /// <inheritdoc/>
    public async ValueTask RunAsync(CommandContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        string path = Target.Value;
        FileEntry entry = await context.Files.GetAsync(path, cancellationToken).ConfigureAwait(false)
            ?? throw new CommandException($"There is no file or folder {path}.", "files.not-found");
        if (!entry.IsFolder && RunsCode(entry.Extension))
        {
            string value = PathParts.Same(PathParts.Parent(entry.FullPath) ?? string.Empty, context.Session.Here)
                ? PathText.Value(@".\" + entry.Name)
                : PathText.Value(entry.FullPath);
            string? hint = Programs.Contains(entry.Extension) ? $"To run it: `Run {value}`"
                : Scripts.Contains(entry.Extension) ? $"To read it: `View {value}`"
                : null;
            throw new CommandException($"Open doesn't start programs or scripts: {entry.Name} would run.", "files.runs-code", hint);
        }

        await context.Shell.OpenAsync(entry.FullPath, cancellationToken).ConfigureAwait(false);
        context.Out.Summary((context.Invocation.Mode == RunMode.Preview ? "Would open " : "Opened ") + entry.Name);
    }

    /// <summary>True for the file types <c>Open</c> refuses.</summary>
    internal static bool RunsCode(string extension) => Programs.Contains(extension) || Scripts.Contains(extension) || Others.Contains(extension);
}
