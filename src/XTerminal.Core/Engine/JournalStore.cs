using System.Globalization;
using System.Text;
using System.Text.Json;
using XTerminal.Core.Data;

namespace XTerminal.Core.Engine;

/// <summary>The undo journal's file, <c>undo\journal.jsonl</c> (architecture §5.4, §10.2): a header line, then one
/// event per line. The store holds the file open, and the open handle is the single-writer guard until the instance
/// lock arrives (S13): a second xTerminal on the same data folder keeps its journal in memory. The handle shares
/// nothing, because on Linux .NET maps a read share to a shared advisory lock, which a second writer would also get.</summary>
internal sealed class JournalStore(DataFolder folder) : IDisposable
{
    public const string Format = "xterminal.undo-journal";
    public const int Version = 1;

    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false);
    private readonly object _gate = new();
    private FileStream? _stream;
    private bool _memoryOnly;
    private bool _disposed;

    public DataFolder Folder { get; } = folder;

    /// <summary>What the user should know about the journal, or null.</summary>
    public string? Notice { get; private set; }

    /// <summary>True while this store holds the journal file, so it alone may write it and its blobs. False before the
    /// file is first opened or created, and for good once the journal is in memory only.</summary>
    public bool Owned
    {
        get
        {
            lock (_gate)
            {
                return _stream is not null && !_memoryOnly && !_disposed;
            }
        }
    }

    public static string Header => $"{{\"format\":\"{Format}\",\"version\":{Version.ToString(CultureInfo.InvariantCulture)}}}";

    /// <summary>Opens the file and reads its event lines; an empty list when there is no file yet. A torn last line is
    /// truncated; a newer file is left alone; an unreadable file is quarantined (§10.2).</summary>
    public async Task<IReadOnlyList<string>> OpenAsync(CancellationToken cancellationToken)
    {
        string path = Folder.UndoJournal;
        if (!File.Exists(path))
        {
            return [];
        }

        FileStream stream;
        try
        {
            stream = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        }
        catch (IOException) when (File.Exists(path))
        {
            UseMemory(_secondWriterNotice);
            return [];
        }
        catch (UnauthorizedAccessException)
        {
            Quarantine(path);
            return [];
        }

        try
        {
            JsonLines lines = await Durable.ReadJsonLinesAsync(stream, cancellationToken).ConfigureAwait(false);
            if (lines.Lines.Count == 0)
            {
                if (lines.BadLines > 0)
                {
                    await stream.DisposeAsync().ConfigureAwait(false);
                    Quarantine(path);
                    return [];
                }

                // Empty, or only a header that never finished: start again.
                stream.SetLength(0);
                Keep(stream);
                return [];
            }

            switch (ReadHeader(lines.Lines[0]))
            {
                case null:
                    await stream.DisposeAsync().ConfigureAwait(false);
                    Quarantine(path);
                    return [];
                case > Version:
                    await stream.DisposeAsync().ConfigureAwait(false);
                    UseMemory("The undo journal was written by a newer xTerminal, so this one leaves it alone: changes made now can be undone only until xTerminal closes.");
                    return [];
            }

            if (lines.TornTail)
            {
                stream.SetLength(lines.GoodLength);
            }

            Keep(stream);
            return [.. lines.Lines.Skip(1)];
        }
        catch (IOException)
        {
            await stream.DisposeAsync().ConfigureAwait(false);
            Quarantine(path);
            return [];
        }
    }

    /// <summary>Replaces the file with these event lines: a temporary file, then a replace that keeps a <c>.bak</c>.
    /// Returns false when the file was left as it was: the write failed and the original is held again (or, when it
    /// can't be, the journal goes on in memory with a notice).</summary>
    public async Task<bool> RewriteAsync(IEnumerable<string> lines, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            if (_memoryOnly || _stream is null)
            {
                return false;
            }

            _stream.Dispose();
            _stream = null;
        }

        var text = new StringBuilder(Header).Append('\n');
        foreach (string line in lines)
        {
            text.Append(line).Append('\n');
        }

        bool rewritten = true;
        try
        {
            await Durable.WriteAllTextAsync(Folder.UndoJournal, text.ToString(), cancellationToken).ConfigureAwait(false);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Compaction is tried again at the next start; the original file goes on as it is.
            rewritten = false;
        }

        lock (_gate)
        {
            try
            {
                Keep(new FileStream(Folder.UndoJournal, FileMode.Open, FileAccess.ReadWrite, FileShare.None));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                UseMemory(rewritten ? _secondWriterNotice : _unwritableNotice);
                return false;
            }
        }

        return rewritten;
    }

    /// <summary>Appends one event line. With <paramref name="toDisk"/> it is flushed to the disk (seal, undone and
    /// checkpoint lines); otherwise it is flushed normally. The file and its folder are created on the first write.</summary>
    public void Append(string line, bool toDisk)
    {
        lock (_gate)
        {
            if (_memoryOnly || _disposed)
            {
                return;
            }

            if (_stream is null)
            {
                // There was no file when the journal was read. One that is there now was made by another xTerminal,
                // and its ids weren't read here, so this one never appends to it: it goes on in memory.
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(Folder.UndoJournal)!);
                    Keep(new FileStream(Folder.UndoJournal, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None));
                }
                catch (IOException)
                {
                    UseMemory(_secondWriterNotice);
                    return;
                }
                catch (UnauthorizedAccessException)
                {
                    UseMemory(_unwritableNotice);
                    return;
                }
            }

            _stream!.Write(Utf8.GetBytes(line + "\n"));
            _stream.Flush(flushToDisk: toDisk);
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _disposed = true;
            _stream?.Dispose();
            _stream = null;
        }
    }

    private const string _secondWriterNotice =
        "Another xTerminal is using the undo journal: changes made in this one can be undone only until it closes.";

    private const string _unwritableNotice =
        "The undo journal can't be written: changes made now can be undone only until xTerminal closes.";

    /// <summary>The header's version, or null when the line isn't a journal header.</summary>
    private static int? ReadHeader(string line)
    {
        try
        {
            using var document = JsonDocument.Parse(line);
            JsonElement root = document.RootElement;
            return root.TryGetProperty("format", out JsonElement format) && format.ValueKind == JsonValueKind.String
                && format.GetString() == Format && root.TryGetProperty("version", out JsonElement version)
                && version.TryGetInt32(out int number)
                ? number
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Holds a stream for appending, after making sure its last line ends.</summary>
    private void Keep(FileStream stream)
    {
        if (stream.Length > 0)
        {
            stream.Seek(-1, SeekOrigin.End);
            bool ends = stream.ReadByte() == '\n';
            stream.Seek(0, SeekOrigin.End);
            if (!ends)
            {
                stream.WriteByte((byte)'\n');
            }
        }
        else
        {
            stream.Write(Utf8.GetBytes(Header + "\n"));
        }

        stream.Flush(flushToDisk: true);
        _stream = stream;
    }

    /// <summary>From now on the journal is in memory only; the user is told why.</summary>
    public void UseMemory(string notice)
    {
        lock (_gate)
        {
            _memoryOnly = true;
            Notice ??= notice;
        }
    }

    private void Quarantine(string path)
    {
        try
        {
            Directory.CreateDirectory(Folder.Quarantine);
            string target = Path.Combine(Folder.Quarantine, "journal.jsonl." + DateTime.Now.ToString("yyyyMMdd-HHmmss-fff", CultureInfo.InvariantCulture));
            File.Move(path, target);
            Notice = $"The undo journal couldn't be read, so it was moved to {target}. Changes made before can't be undone.";
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            UseMemory("The undo journal can't be read or moved aside: changes made now can be undone only until xTerminal closes.");
        }
    }
}
