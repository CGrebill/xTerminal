using System.Text;
using System.Text.Json;

namespace XTerminal.Core.Data;

/// <summary>The lines of a JSON Lines file, as <see cref="Durable.ReadJsonLinesAsync(string, CancellationToken)"/> reads them.</summary>
/// <param name="Lines">The lines that parse as JSON, in order.</param>
/// <param name="TornTail">True when the last line was cut off (no newline and not valid JSON): it was dropped.</param>
/// <param name="BadLines">How many lines in the middle didn't parse and were skipped.</param>
/// <param name="GoodLength">The length in bytes of the file up to the end of the last line kept whole: where to
/// truncate a torn tail before appending.</param>
public sealed record JsonLines(IReadOnlyList<string> Lines, bool TornTail, int BadLines, long GoodLength);

/// <summary>The durability rules for files in the data folder (architecture §10.2): whole-file writes go through a
/// temporary file and a replace that keeps a backup; JSON Lines files survive a torn last line.</summary>
public static class Durable
{
    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false);

    /// <summary>Writes a whole file: a temporary file beside it, flushed to the disk, then <see cref="File.Replace(string, string, string?)"/>
    /// keeping a <c>.bak</c>, or a move when there is no original. When the write fails, the original is untouched.</summary>
    /// <param name="path">The file.</param>
    /// <param name="text">Its new content.</param>
    /// <param name="cancellationToken">Cancels the write before the replace.</param>
    public static async Task WriteAllTextAsync(string path, string text, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        ArgumentNullException.ThrowIfNull(text);
        string folder = Path.GetDirectoryName(Path.GetFullPath(path))!;
        Directory.CreateDirectory(folder);
        string temp = Path.Combine(folder, Path.GetFileName(path) + "." + Guid.NewGuid().ToString("N")[..8] + ".tmp");
        try
        {
            var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, useAsync: true);
            await using (stream.ConfigureAwait(false))
            {
                byte[] bytes = Utf8.GetBytes(text);
                await stream.WriteAsync(bytes, cancellationToken).ConfigureAwait(false);
                await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
                stream.Flush(flushToDisk: true);
            }

            cancellationToken.ThrowIfCancellationRequested();
            if (File.Exists(path))
            {
                File.Replace(temp, path, path + ".bak", ignoreMetadataErrors: true);
            }
            else
            {
                File.Move(temp, path);
            }
        }
        finally
        {
            if (File.Exists(temp))
            {
                File.Delete(temp);
            }
        }
    }

    /// <summary>Reads a JSON Lines file: a torn last line is dropped, a bad line in the middle is skipped.</summary>
    /// <param name="path">The file.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    public static async Task<JsonLines> ReadJsonLinesAsync(string path, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 4096, useAsync: true);
        await using (stream.ConfigureAwait(false))
        {
            return await ReadJsonLinesAsync(stream, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>Reads JSON Lines from a stream, from its current position to its end.</summary>
    /// <param name="stream">The stream.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    public static async Task<JsonLines> ReadJsonLinesAsync(Stream stream, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(stream);
        using var buffer = new MemoryStream();
        await stream.CopyToAsync(buffer, cancellationToken).ConfigureAwait(false);
        return Split(buffer.GetBuffer().AsSpan(0, (int)buffer.Length));
    }

    /// <summary>Splits JSON Lines bytes (see <see cref="ReadJsonLinesAsync(string, CancellationToken)"/>).</summary>
    internal static JsonLines Split(ReadOnlySpan<byte> bytes)
    {
        var lines = new List<string>();
        int bad = 0;
        bool torn = false;
        long good = 0;
        int start = 0;
        while (start < bytes.Length)
        {
            int newline = bytes[start..].IndexOf((byte)'\n');
            bool last = newline < 0;
            int end = last ? bytes.Length : start + newline;
            ReadOnlySpan<byte> line = bytes[start..end];
            if (line.Length > 0 && line[^1] == '\r')
            {
                line = line[..^1];
            }

            bool blank = line.Trim((byte)' ').IsEmpty;
            if (!blank && IsJson(line))
            {
                lines.Add(Utf8.GetString(line));
                good = last ? bytes.Length : end + 1;
            }
            else if (last && !blank)
            {
                // No newline and not JSON: a write that didn't finish.
                torn = true;
            }
            else
            {
                bad += blank ? 0 : 1;
                good = last ? good : end + 1;
            }

            start = end + 1;
        }

        return new JsonLines(lines, torn, bad, good);
    }

    private static bool IsJson(ReadOnlySpan<byte> line)
    {
        var reader = new Utf8JsonReader(line);
        try
        {
            if (!reader.Read() || reader.TokenType != JsonTokenType.StartObject)
            {
                return false;
            }

            reader.Skip();
            return !reader.Read();
        }
        catch (JsonException)
        {
            return false;
        }
    }
}
