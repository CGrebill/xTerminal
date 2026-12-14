namespace XTerminal.Spikes.List.Model;

/// <summary>The kind of body a block shows.</summary>
public enum BlockKind
{
    Text,
    Table,
    FileList,
}

/// <summary>
/// One run in the Console (architecture §6.1). It holds data only: controls exist only while the
/// block is realized by the virtualizing list (§6.3).
/// </summary>
public sealed class Block
{
    public required int Number { get; init; }

    public required BlockKind Kind { get; init; }

    public required string Input { get; init; }

    public required string Here { get; init; }

    public bool Failed { get; init; }

    public TimeSpan Duration { get; set; }

    public bool IsCollapsed { get; set; }

    public bool IsRunning { get; set; }

    /// <summary>The text body is shown as separate <see cref="TextSegment"/> list items, not inside the block's item.</summary>
    public bool BodyInSegments { get; init; }

    public TextLineStore? Text { get; init; }

    public IReadOnlyList<TableRow>? Rows { get; init; }

    public IReadOnlyList<FileRow>? Files { get; init; }

    public int ItemCount => Kind switch
    {
        BlockKind.Text => Text!.LineCount,
        BlockKind.Table => Rows!.Count,
        _ => Files!.Count,
    };

    /// <summary>Approximate payload size (text bytes, or characters of row fields), for the report.</summary>
    public long DataBytes => Kind switch
    {
        BlockKind.Text => Text!.Bytes,
        BlockKind.Table => Rows!.Sum(r => 8L + r.Name.Length + r.Status.Length + r.Detail.Length),
        _ => Files!.Sum(f => 16L + f.Name.Length),
    };
}

/// <summary>A homogeneous record shown by the generic table view.</summary>
public sealed record TableRow(string Name, string Status, long Number, DateTime When, string Detail);

/// <summary>A file entry shown by the file list view.</summary>
public sealed record FileRow(string Name, bool IsFolder, long Size, DateTime Modified, char GitBadge);

/// <summary>A run of lines of one block's text, shown as its own item in the block list.</summary>
public sealed record TextSegment(Block Block, int Start, int MaxLines);
