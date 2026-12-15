using System.Globalization;
using XTerminal.Extensibility;

namespace XTerminal.Modules.Files;

/// <summary><c>View</c>: shows a file's content (§6.3, §7.8). Text comes as code segments of 500 lines, an image as an
/// image, and a binary file as its properties with a link to open it.</summary>
[Command("View", Id = "files.view", Summary = "Shows a file's content.", Safety = Safety.ReadOnly, Traits = Traits.ReadsContent)]
[Example("View README.md", "Shows README.md.")]
[Example(@"View docs\logo.png", "Shows the image logo.png.")]
[Example(@"View src\App\Program.cs", "Shows Program.cs.")]
public sealed class View : ICommand
{
    /// <summary>How many lines a code segment holds (§6.3, D-083 item 8).</summary>
    internal const int SegmentLines = 500;

    /// <summary>The file.</summary>
    [Argument(0, Summary = "The file")]
    [MustExist]
    public required FilePath File { get; init; }

    /// <summary>How much text the block shows (§6.3): 64 MB.</summary>
    internal long MaxTextBytes { get; init; } = 64L * 1024 * 1024;

    /// <inheritdoc/>
    public async ValueTask RunAsync(CommandContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        FileEntry entry = await RequireFileAsync(context.Files, File.Value, cancellationToken).ConfigureAwait(false);
        long length = entry.Length ?? 0;
        if (entry.Attributes.HasFlag(FileEntryAttributes.CloudPlaceholder))
        {
            context.Out.Message(Severity.Info, $"Downloaded from the cloud to read it: {PathParts.Size(length)}");
        }

        using Stream content = await FileContent.OpenAsync(context, entry.FullPath, cancellationToken).ConfigureAwait(false);
        (ContentSniff sniff, byte[] head) = await FileContent.SniffAsync(context, content, length, cancellationToken).ConfigureAwait(false);
        byte[]? whole = null;
        if (sniff.Kind == ContentKind.Binary && head.AsSpan().StartsWith((ReadOnlySpan<byte>)[0xFF, 0xD8, 0xFF])
            && head.Length < length && length <= ImageCaps.MaxBytes)
        {
            // A JPEG whose frame header comes after more than a sample of metadata: the codec follows its markers
            // through the whole file.
            whole = await RestAsync(content, head, length, cancellationToken).ConfigureAwait(false);
            sniff = context.Text.Sniff(whole, wholeFile: true);
        }

        switch (sniff)
        {
            case { Kind: ContentKind.Text, Text: { } format }:
                await ShowTextAsync(context, entry, content, format, cancellationToken).ConfigureAwait(false);
                break;
            case { Kind: ContentKind.Image, MediaType: { } type, Width: { } width, Height: { } height }:
                await ShowImageAsync(context, entry, content, whole ?? head, type, width, height, cancellationToken).ConfigureAwait(false);
                break;
            default:
                context.Out.Write(Properties(entry, ("Content", "binary: " + (sniff.Reason ?? "not text"))));
                WriteOpenLink(context, entry);
                context.Out.Summary($"Binary file, {PathParts.Size(length)}");
                break;
        }
    }

    /// <summary>The head and the rest of the stream after it, as one array.</summary>
    private static async Task<byte[]> RestAsync(Stream content, byte[] head, long length, CancellationToken cancellationToken)
    {
        using var bytes = new MemoryStream((int)length);
        bytes.Write(head);
        await content.CopyToAsync(bytes, cancellationToken).ConfigureAwait(false);
        return bytes.ToArray();
    }

    /// <summary>The file at a path, or the user-facing error: not there, or a folder.</summary>
    internal static async Task<FileEntry> RequireFileAsync(IFileQueries files, string path, CancellationToken cancellationToken)
    {
        FileEntry entry = await files.GetAsync(path, cancellationToken).ConfigureAwait(false)
            ?? throw new CommandException($"There is no file {path}.", "files.not-found");
        return entry.IsFolder
            ? throw new CommandException($"{path} is a folder, not a file.", "files.not-a-file", $"To see what is in it: `List {PathText.Value(path)}`")
            : entry;
    }

    private async Task ShowTextAsync(CommandContext context, FileEntry entry, Stream content, TextFormat format, CancellationToken cancellationToken)
    {
        string? language = entry.Extension.Length > 1 ? entry.Extension[1..].ToLowerInvariant() : null;
        long length = entry.Length ?? 0;
        bool cut = length > MaxTextBytes;
        if (content.CanSeek)
        {
            content.Position = 0;
        }

        Stream source = content.CanSeek ? content : await FileContent.OpenAsync(context, entry.FullPath, cancellationToken).ConfigureAwait(false);
        using TextReader reader = context.Text.CreateReader(new BoundedStream(source, MaxTextBytes), format);
        var lines = new List<string>(SegmentLines);
        int first = 1;
        int count = 0;
        while (await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false) is { } line)
        {
            lines.Add(line);
            count++;
            if (lines.Count == SegmentLines)
            {
                context.Out.Write(new CodeItem(string.Join('\n', lines), language, entry.FullPath, first));
                first += lines.Count;
                lines.Clear();
            }
        }

        if (lines.Count > 0)
        {
            context.Out.Write(new CodeItem(string.Join('\n', lines), language, entry.FullPath, first));
        }

        if (cut)
        {
            context.Out.Message(Severity.Info,
                $"Showing the first {PathParts.Size(MaxTextBytes)} of {PathParts.Size(length)}. The Editor opens large files (later in M1).");
        }

        string?[] parts = [entry.Name, format.EncodingName, FileContent.Ending(format.LineEnding), FileContent.Lines(count)];
        context.Out.Summary(string.Join(" · ", parts.Where(p => p is not null)));
    }

    private static async Task ShowImageAsync(CommandContext context, FileEntry entry, Stream content, byte[] head, string type, int width, int height,
        CancellationToken cancellationToken)
    {
        long length = entry.Length ?? 0;
        string pixels = string.Create(CultureInfo.InvariantCulture, $"{width} × {height}");
        if (!ImageCaps.Fits(width, height, length))
        {
            context.Out.Write(Properties(entry, ("Pixels", pixels), ("Type", type)));
            WriteOpenLink(context, entry);
            context.Out.Summary("Too large to show here");
            return;
        }

        // The head (or, for a JPEG read whole, all of it) is the first part of the content; the rest follows in the stream.
        var image = new ImageResult(await RestAsync(content, head, length, cancellationToken).ConfigureAwait(false), type, width, height, entry.FullPath);
        context.Out.Write(image);
        context.Out.Summary($"{entry.Name} · {image.FormatName} · {pixels}");
    }

    private static PropertiesItem Properties(FileEntry entry, params (string Name, string Value)[] more) =>
        new(entry.Name,
        [
            new("Size", PathParts.Size(entry.Length ?? 0)),
            .. more.Select(p => new KeyValuePair<string, string>(p.Name, p.Value)),
            new("Modified", FileContent.Time(entry.LastWriteTime)),
        ]);

    /// <summary>The "Open in its default app" link, unless <c>Open</c> would refuse the file (a program or script).</summary>
    private static void WriteOpenLink(CommandContext context, FileEntry entry)
    {
        if (!Open.RunsCode(entry.Extension))
        {
            context.Out.Write(new LinkItem(entry.FullPath, $"Open {entry.Name} in its default app"));
        }
    }
}

/// <summary>The image caps of R-013 and §6.3, the same as Core's <c>ImageLimits</c> (a module sees only Extensibility,
/// §2.3): 16 MB, 40 megapixels and 16,384 pixels a side.</summary>
internal static class ImageCaps
{
    public const long MaxBytes = 16L * 1024 * 1024;
    public const long MaxPixels = 40_000_000;
    public const int MaxSide = 16_384;

    public static bool Fits(int width, int height, long bytes) =>
        width is > 0 and <= MaxSide && height is > 0 and <= MaxSide && (long)width * height <= MaxPixels && bytes <= MaxBytes;
}
