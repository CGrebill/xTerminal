using System.Text.RegularExpressions;
using XTerminal.Extensibility;

namespace XTerminal.Modules.Files;

/// <summary><c>Find "text"</c>: finds text in the files under a folder (AQ-85, §7.8). It skips <c>bin</c> and <c>obj</c>,
/// hidden entries, cloud placeholders, binary files and files over 64 MB, and counts each skip. It writes one
/// <see cref="TextMatch"/> per matching line, a file's matches together.</summary>
[Command("Find", Id = "files.find-text", Summary = "Finds text in files.", Safety = Safety.ReadOnly,
    Traits = Traits.ReadsContent | Traits.LongRunning)]
[Example("Find \"TODO\"", "Finds the lines that contain TODO in the files under Here.")]
[Example("Find \"TODO\" In src Matching *.cs", "Finds TODO in the C# files under src.")]
[Example("Find \"TODO|FIXME\" Regex", "Finds the lines that match a regular expression.")]
[Example("Find \"Main\" CaseSensitive", "Finds Main, matching case.")]
public sealed class FindText : ICommand
{
    private const int _previewLength = 400;

    /// <summary>The text to find.</summary>
    [Argument(0, Summary = "The text to find")]
    public required SearchText Text { get; init; }

    /// <summary>The folder to search; Here when not given.</summary>
    [Role(Role.Position, Summary = "The folder to search; Here by default")]
    [MustExist]
    public FolderPath? Folder { get; init; }

    /// <summary>Only files whose names match this pattern.</summary>
    [Option(Summary = "Only files whose names match")]
    public PathPattern? Matching { get; init; }

    /// <summary>The text is a .NET regular expression.</summary>
    [Option(Summary = "Treat the text as a regular expression")]
    public bool Regex { get; init; }

    /// <summary>Match case.</summary>
    [Option(Summary = "Match case")]
    public bool CaseSensitive { get; init; }

    /// <summary>Files larger than this are skipped (64 MB).</summary>
    internal long MaxFileBytes { get; init; } = 64L * 1024 * 1024;

    /// <summary>How long one line may take to match a regular expression.</summary>
    internal TimeSpan MatchTimeout { get; init; } = TimeSpan.FromSeconds(1);

    /// <inheritdoc/>
    public async ValueTask RunAsync(CommandContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        string folder = Folder?.Value ?? context.Session.Here;
        string? names = Matching?.Value;
        if (names is not null && names.AsSpan().IndexOfAny('\\', '/') >= 0)
        {
            throw new CommandException($"Matching takes a name, not a folder: {names}", "files.invalid-pattern",
                "`Matching` takes a name; the folder goes after `In`");
        }

        Func<string, (int Index, int Length)?> match = Matcher();
        await FolderCheck.RequireFolderAsync(context.Files, folder, cancellationToken).ConfigureAwait(false);

        var walk = new FolderWalk(context, includeHidden: false,
            enter: f => !string.Equals(f.Name, "bin", StringComparison.OrdinalIgnoreCase) && !string.Equals(f.Name, "obj", StringComparison.OrdinalIgnoreCase));
        var counts = new Counts();
        await foreach (FileEntry entry in walk.WalkAsync(folder, cancellationToken).ConfigureAwait(false))
        {
            if (entry.IsFolder || (names is not null && !NamePattern.Matches(names, entry.Name)))
            {
                continue;
            }

            counts.Files++;
            if (entry.Attributes.HasFlag(FileEntryAttributes.CloudPlaceholder))
            {
                counts.Cloud++;
            }
            else if (entry.Length > MaxFileBytes)
            {
                counts.Large++;
            }
            else
            {
                await SearchAsync(context, entry, match, counts, cancellationToken).ConfigureAwait(false);
            }
        }

        context.Out.Summary(counts.Summary(MaxFileBytes));
    }

    /// <summary>Finds the first match in a line: its index and length, or null.</summary>
    private Func<string, (int Index, int Length)?> Matcher()
    {
        string text = Text.Value;
        if (!Regex)
        {
            StringComparison comparison = CaseSensitive ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
            return line => line.IndexOf(text, comparison) is int index and >= 0 ? (index, text.Length) : null;
        }

        System.Text.RegularExpressions.Regex expression;
        try
        {
            RegexOptions options = RegexOptions.CultureInvariant | (CaseSensitive ? RegexOptions.None : RegexOptions.IgnoreCase);
            expression = new System.Text.RegularExpressions.Regex(text, options, MatchTimeout);
        }
        catch (ArgumentException e)
        {
            throw new CommandException($"\"{text}\" isn't a valid regular expression: {e.Message}", "files.invalid-pattern");
        }

        return line => expression.Match(line) is { Success: true } m ? (m.Index, m.Length) : null;
    }

    private static async Task SearchAsync(CommandContext context, FileEntry entry, Func<string, (int Index, int Length)?> match, Counts counts,
        CancellationToken cancellationToken)
    {
        var found = new List<TextMatch>();
        try
        {
            using Stream content = await FileContent.OpenAsync(context, entry.FullPath, cancellationToken).ConfigureAwait(false);
            (ContentSniff sniff, _) = await FileContent.SniffAsync(context, content, entry.Length ?? 0, cancellationToken).ConfigureAwait(false);
            if (sniff.Text is not { } format)
            {
                counts.Binary++;
                return;
            }

            using TextReader reader = await FileContent.ReaderAsync(context, entry.FullPath, content, format, cancellationToken).ConfigureAwait(false);
            int number = 0;
            while (await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false) is { } line)
            {
                number++;
                if (match(line) is { } hit)
                {
                    found.Add(new TextMatch(entry.FullPath, number, hit.Index + 1, hit.Length, Preview(line, hit.Index, hit.Length)));
                }
            }
        }
        catch (RegexMatchTimeoutException)
        {
            context.Out.Write(new ErrorItem($"Matching took too long in {entry.FullPath}, so the file was skipped."));
            return;
        }
        catch (CommandException e) when (e.Code == "files.not-found")
        {
            // A file deleted after it was listed is simply gone, as a folder is in the walk.
            return;
        }
        catch (CommandException e)
        {
            // Access denied, in use, or another read failure (FileContent.Unreadable): reported, and the search goes on.
            context.Out.Write(new ErrorItem(e.Message, e.Code, e.Hint));
            return;
        }

        if (found.Count > 0)
        {
            counts.Matches += found.Count;
            counts.MatchingFiles++;
            context.Out.WriteMany(found);
        }
    }

    /// <summary>The line, cut to 400 characters around the match.</summary>
    internal static string Preview(string line, int index, int length)
    {
        if (line.Length <= _previewLength)
        {
            return line;
        }

        int start = Math.Clamp(index - ((_previewLength - Math.Min(length, _previewLength)) / 2), 0, line.Length - _previewLength);
        return line.Substring(start, _previewLength);
    }

    private sealed class Counts
    {
        public int Files { get; set; }

        public int Matches { get; set; }

        public int MatchingFiles { get; set; }

        public int Binary { get; set; }

        public int Cloud { get; set; }

        public int Large { get; set; }

        public string Summary(long maxFileBytes)
        {
            var skipped = new List<string>();
            if (Binary > 0)
            {
                skipped.Add($"{Binary} binary");
            }

            if (Cloud > 0)
            {
                skipped.Add($"{Cloud} in the cloud");
            }

            if (Large > 0)
            {
                skipped.Add($"{Large} over {PathParts.Size(maxFileBytes)}");
            }

            string skips = skipped.Count == 0 ? string.Empty : $" ({string.Join(", ", skipped)} skipped)";
            return Matches == 0
                ? $"No matches in {PathParts.Count(Files, "file")}{skips}"
                : $"{Plural.Of(Matches, "match", "matches")} in {PathParts.Count(MatchingFiles, "file")}; {PathParts.Count(Files, "file")} searched{skips}";
        }
    }
}
