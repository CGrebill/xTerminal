using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace XTerminal.Extensibility;

// The core item kinds of architecture §3.10. Keys are stable (D-088). ToText is the copy and screen-reader text.

/// <summary>One line of a file that matches a content search (AQ-85). Preview API (D-032, AQ-34).</summary>
/// <param name="Path">The file, an absolute Windows path.</param>
/// <param name="Line">The line, counted from 1.</param>
/// <param name="Column">Where the line's first match starts, counted from 1.</param>
/// <param name="Length">How many characters the first match covers.</param>
/// <param name="Preview">The line, cut to 400 characters around the match.</param>
public sealed record TextMatch(string Path, int Line, int Column, int Length, string Preview) : IResultItem, IHasLocation
{
    /// <inheritdoc/>
    public string Key => string.Create(CultureInfo.InvariantCulture, $"{Path}:{Line}");

    /// <inheritdoc/>
    int? IHasLocation.Column => Column;

    /// <inheritdoc/>
    public string ToText() => string.Create(CultureInfo.InvariantCulture, $"{Path}:{Line}:{Column}: {Preview}");
}

/// <summary>A segment of text to show as code: at most 500 lines (§6.3, D-083 item 8). Preview API (D-032, AQ-34).</summary>
/// <param name="Text">The lines, joined by <c>\n</c>, without a final line end.</param>
/// <param name="Language">A highlighter hint: the lower-case extension without its dot (<c>cs</c>), or null.</param>
/// <param name="Path">The file it comes from, or null.</param>
/// <param name="FirstLine">The number of its first line, counted from 1.</param>
public sealed record CodeItem(string Text, string? Language = null, string? Path = null, int FirstLine = 1) : IResultItem
{
    /// <inheritdoc/>
    public string Key => string.Create(CultureInfo.InvariantCulture, $"code:{Path}:{FirstLine}");

    /// <inheritdoc/>
    public string ToText() => Text;
}

/// <summary>A static image (R-013): PNG, JPEG, GIF (its first frame), BMP or WebP. Views check its size again before they
/// decode it. Preview API (D-032, AQ-34).</summary>
/// <param name="Bytes">The encoded image.</param>
/// <param name="MediaType">Its media type: <c>image/png</c>, <c>image/jpeg</c>, <c>image/gif</c>, <c>image/bmp</c> or
/// <c>image/webp</c>.</param>
/// <param name="Width">The width in pixels, from the header.</param>
/// <param name="Height">The height in pixels, from the header.</param>
/// <param name="Path">The file it comes from, or null.</param>
public sealed record ImageResult(ReadOnlyMemory<byte> Bytes, string MediaType, int Width, int Height, string? Path = null) : IResultItem
{
    /// <inheritdoc/>
    public string Key => "image:" + (Path ?? Convert.ToHexString(SHA256.HashData(Bytes.Span)));

    /// <summary>The format's short name for display: <c>PNG</c>, <c>JPEG</c>, <c>GIF</c>, <c>BMP</c>, <c>WebP</c>.</summary>
    public string FormatName => MediaType switch
    {
        "image/webp" => "WebP",
        _ => MediaType.StartsWith("image/", StringComparison.Ordinal) ? MediaType[6..].ToUpperInvariant() : MediaType,
    };

    /// <inheritdoc/>
    public string ToText()
    {
        string text = string.Create(CultureInfo.InvariantCulture, $"Image: {FormatName}, {Width} × {Height} pixels");
        return Path is null ? text : text + ", " + Path[(Path.LastIndexOfAny(['\\', '/']) + 1)..];
    }
}

/// <summary>A link (D-038): Ctrl+click runs its type's default action on the target, and views always show the target.
/// In S3 the target is an absolute path. Preview API (D-032, AQ-34).</summary>
/// <param name="Target">What the link opens: an absolute Windows path.</param>
/// <param name="Text">What the link says.</param>
public sealed record LinkItem(string Target, string Text) : IResultItem, IHasPath
{
    /// <inheritdoc/>
    public string Key => "link:" + Target;

    /// <inheritdoc/>
    string IHasPath.Path => Target;

    /// <inheritdoc/>
    public string ToText() => $"{Text} ({Target})";
}

/// <summary>A card of named values, such as a binary file's size and type. Preview API (D-032, AQ-34).</summary>
/// <param name="Title">The card's title.</param>
/// <param name="Properties">The values, in order.</param>
public sealed record PropertiesItem(string Title, IReadOnlyList<KeyValuePair<string, string>> Properties) : IResultItem
{
    /// <inheritdoc/>
    public string Key => "properties:" + Title;

    /// <inheritdoc/>
    public string ToText()
    {
        var text = new StringBuilder(Title);
        foreach (KeyValuePair<string, string> property in Properties)
        {
            text.Append('\n').Append(property.Key).Append(": ").Append(property.Value);
        }

        return text.ToString();
    }
}

/// <summary>A node of a tree written as a stream: a parent is always written before its children. Preview API (D-032,
/// AQ-34).</summary>
/// <param name="Key">The node's key, unique in its block (for files, the full path).</param>
/// <param name="ParentKey">The parent's key, or null at the top.</param>
/// <param name="Value">The item the node shows.</param>
/// <param name="Partial">True when the node has children that weren't listed (a cap was reached).</param>
public sealed record TreeNode(string Key, string? ParentKey, IResultItem Value, bool Partial = false) : IResultItem
{
    /// <inheritdoc/>
    public string ToText() => Value.ToText();
}

/// <summary>What a line of a diff is.</summary>
public enum DiffLineKind
{
    /// <summary>The same on both sides.</summary>
    Context,

    /// <summary>Only on the right.</summary>
    Added,

    /// <summary>Only on the left.</summary>
    Removed,
}

/// <summary>One line of a diff hunk. Preview API (D-032, AQ-34).</summary>
/// <param name="Kind">Context, added or removed.</param>
/// <param name="Text">The line, without its line end.</param>
/// <param name="LeftLine">Its number on the left, counted from 1; null for an added line.</param>
/// <param name="RightLine">Its number on the right, counted from 1; null for a removed line.</param>
public sealed record DiffLine(DiffLineKind Kind, string Text, int? LeftLine, int? RightLine)
{
    /// <summary>The line as a unified diff writes it: <c>" "</c>, <c>"+"</c> or <c>"-"</c>, then the text.</summary>
    public string ToText() => Kind switch
    {
        DiffLineKind.Added => "+" + Text,
        DiffLineKind.Removed => "-" + Text,
        _ => " " + Text,
    };
}

/// <summary>One hunk of a unified diff. It is a location (the right file at its first line), so a later command can take
/// one (M2's hunk staging); it isn't written as an item of its own. Counts follow <c>diff -u</c>: a side with no lines
/// starts at the line before the change. Preview API (D-032, AQ-34).</summary>
/// <param name="Path">The right file, an absolute Windows path.</param>
/// <param name="LeftStart">The first line on the left.</param>
/// <param name="LeftCount">How many lines it covers on the left.</param>
/// <param name="RightStart">The first line on the right.</param>
/// <param name="RightCount">How many lines it covers on the right.</param>
/// <param name="Lines">Its lines, in order.</param>
public sealed record DiffHunk(string Path, int LeftStart, int LeftCount, int RightStart, int RightCount, IReadOnlyList<DiffLine> Lines)
    : IHasLocation
{
    /// <inheritdoc/>
    public int Line => RightStart;

    /// <inheritdoc/>
    public int? Column => null;

    /// <summary>The hunk's header: <c>@@ -1,3 +1,4 @@</c>.</summary>
    public string Header => $"@@ -{Range(LeftStart, LeftCount)} +{Range(RightStart, RightCount)} @@";

    private static string Range(int start, int count) =>
        count == 1 ? start.ToString(CultureInfo.InvariantCulture) : string.Create(CultureInfo.InvariantCulture, $"{start},{count}");
}

/// <summary>The differences between two files, as one item (D-088: a plain unified diff). Preview API (D-032, AQ-34).</summary>
/// <param name="LeftPath">The left file, an absolute Windows path.</param>
/// <param name="RightPath">The right file, an absolute Windows path.</param>
/// <param name="Hunks">The hunks, in order; empty when only a note applies.</param>
/// <param name="Note">A note such as <c>Only line endings differ (CRLF, LF)</c> or <c>Binary files differ</c>; with hunks,
/// what they don't show, such as <c>Line endings also differ (CRLF, LF)</c>; or null.</param>
public sealed record DiffDocument(string LeftPath, string RightPath, IReadOnlyList<DiffHunk> Hunks, string? Note = null) : IResultItem
{
    /// <inheritdoc/>
    public string Key => $"diff:{LeftPath}|{RightPath}";

    /// <summary>The unified diff, so a copy is a patch: <c>--- left</c>, <c>+++ right</c>, then each hunk's header and
    /// lines, each line ended by <c>\n</c>. With no hunks, the note.</summary>
    public string ToText()
    {
        if (Hunks.Count == 0)
        {
            return Note ?? string.Empty;
        }

        var text = new StringBuilder();
        text.Append("--- ").Append(LeftPath).Append('\n');
        text.Append("+++ ").Append(RightPath).Append('\n');
        foreach (DiffHunk hunk in Hunks)
        {
            text.Append(hunk.Header).Append('\n');
            foreach (DiffLine line in hunk.Lines)
            {
                text.Append(line.ToText()).Append('\n');
            }
        }

        return text.ToString();
    }
}
