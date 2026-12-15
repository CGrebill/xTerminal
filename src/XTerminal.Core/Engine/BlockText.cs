using System.Globalization;
using System.Text;
using XTerminal.Core.Processes;
using XTerminal.Extensibility;

namespace XTerminal.Core.Engine;

/// <summary>A block's live program text (build plan 7.3): the open segment, the open line of each stream and a version.
/// It is the bounded queue between the process host and the UI: closed segments become <see cref="TextOutput"/> items of
/// the block, and the UI reads a snapshot of the rest when it draws.</summary>
public interface IBlockText
{
    /// <summary>Grows on every change.</summary>
    long Version { get; }

    /// <summary>How many lines the block's output has had, the open segment's included.</summary>
    int LineCount { get; }

    /// <summary>Raised on the thread that changed the text, at most once until <see cref="Snapshot"/> is read again: a
    /// burst of changes raises it once.</summary>
    event EventHandler? Changed;

    /// <summary>The open segment and the open lines as they are now.</summary>
    BlockTextSnapshot Snapshot();
}

/// <summary>The live part of a block's text.</summary>
/// <param name="Version">The text's version.</param>
/// <param name="FirstLine">The index of the open segment's first line in the block's output.</param>
/// <param name="Lines">The open segment's lines.</param>
/// <param name="StdoutPartial">Standard output's open line; empty when there is none.</param>
/// <param name="StderrPartial">Standard error's open line; empty when there is none.</param>
public sealed record BlockTextSnapshot(long Version, int FirstLine, IReadOnlyList<TextLine> Lines, string StdoutPartial, string StderrPartial);

/// <summary>A hint a running program's block shows (D-083 item 4).</summary>
public enum BlockHint
{
    /// <summary>None.</summary>
    None,

    /// <summary>"Waiting for input?": silence with an open line; the block needs input.</summary>
    WaitingForInput,

    /// <summary>"No output for a while", with Stop; the block stays Running.</summary>
    Quiet,
}

/// <summary>The input line under a program's block (§7.3 Input): what is typed is sent to the program and never stored
/// (§10.4).</summary>
public interface IBlockInput
{
    /// <summary>True while the program can be sent a line.</summary>
    bool IsOpen { get; }

    /// <summary>True while the open line asks for a password, passphrase, token, PIN or key: the UI masks what is typed.</summary>
    bool SuggestMask { get; }

    /// <summary>Raised when <see cref="IsOpen"/> or <see cref="SuggestMask"/> changes.</summary>
    event EventHandler? Changed;

    /// <summary>Sends a line; the block echoes it as <c>‹text›</c>, or <c>‹hidden›</c> when it is secret.</summary>
    /// <param name="text">The line, without its end.</param>
    /// <param name="secret">True for a masked answer.</param>
    ValueTask WriteLineAsync(string text, bool secret);

    /// <summary>Closes the program's input (end of input).</summary>
    ValueTask CloseAsync();
}

/// <summary>The live text of one block. Its changing members run under the block's write lock, so segments and other
/// items land in order.</summary>
internal sealed class LiveText(ProcessSettings settings, Func<string?> spillPath) : IBlockText, IDisposable
{
    private readonly object _gate = new();
    private List<TextLine> _open = [];
    private int _firstLine;
    private string _stdout = string.Empty;
    private string _stderr = string.Empty;
    private long _version;
    private bool _notified;
    private long _bytes;
    private bool _spilling;
    private StreamWriter? _spill;
    private int _spilled;

    public event EventHandler? Changed;

    public long Version => Interlocked.Read(ref _version);

    public int LineCount
    {
        get
        {
            lock (_gate)
            {
                return _firstLine + _open.Count + _spilled;
            }
        }
    }

    public BlockTextSnapshot Snapshot()
    {
        lock (_gate)
        {
            _notified = false;
            return new BlockTextSnapshot(_version, _firstLine, [.. _open], _stdout, _stderr);
        }
    }

    /// <summary>Adds output; returns the items to append to the block: closed segments and, once, the spill link.</summary>
    public List<object> Add(IReadOnlyList<OutputChunk> chunks)
    {
        var items = new List<object>();
        lock (_gate)
        {
            foreach (OutputChunk chunk in chunks)
            {
                if (chunk.Kind == OutputChunkKind.Partial)
                {
                    SetPartial(chunk.Stream, chunk.Text);
                    continue;
                }

                if (chunk.Stream != OutputStream.Input)
                {
                    SetPartial(chunk.Stream, string.Empty);
                }

                AddLine(new TextLine(chunk.Text, chunk.Stream), items);
            }

            _version++;
        }

        Notify();
        return items;
    }

    /// <summary>Closes the open segment (another item is about to land), or null when it is empty.</summary>
    public TextOutput? CloseSegment()
    {
        TextOutput? segment;
        lock (_gate)
        {
            segment = Close();
        }

        if (segment is not null)
        {
            Notify();
        }

        return segment;
    }

    /// <summary>Closes the spill file, if one is open.</summary>
    public void Dispose()
    {
        lock (_gate)
        {
            _spill?.Dispose();
            _spill = null;
        }
    }

    /// <summary>The run ended: the open lines go, the open segment closes and the spill file is closed.</summary>
    public TextOutput? EndRun()
    {
        TextOutput? segment;
        lock (_gate)
        {
            _stdout = string.Empty;
            _stderr = string.Empty;
            segment = Close();
            _version++;
            _spill?.Dispose();
            _spill = null;
        }

        Notify();
        return segment;
    }

    private void SetPartial(OutputStream stream, string text)
    {
        if (stream == OutputStream.Stdout)
        {
            _stdout = text;
        }
        else if (stream == OutputStream.Stderr)
        {
            _stderr = text;
        }
    }

    private void AddLine(TextLine line, List<object> items)
    {
        if (!_spilling)
        {
            _bytes += Encoding.UTF8.GetByteCount(line.Text) + 1;
            if (_bytes > settings.TextCapBytes)
            {
                _spilling = true;
                if (Close() is { } segment)
                {
                    items.Add(segment);
                }

                string? path = spillPath();
                items.Add(path is null
                    ? new MessageItem(Severity.Warning, $"Output over {Megabytes(settings.TextCapBytes)} isn't kept: there is no data folder.")
                    : new LinkItem(path, "Output continues in a file"));
                OpenSpill(path);
            }
        }

        if (_spilling)
        {
            _spilled++;
            WriteSpill(line);
            return;
        }

        _open.Add(line);
        if (_open.Count >= settings.SegmentLines && Close() is { } full)
        {
            items.Add(full);
        }
    }

    private TextOutput? Close()
    {
        if (_open.Count == 0)
        {
            return null;
        }

        var segment = new TextOutput(_open, _firstLine);
        _firstLine += _open.Count;
        _open = [];
        _version++;
        return segment;
    }

    private void OpenSpill(string? path)
    {
        if (path is null)
        {
            return;
        }

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            _spill = new StreamWriter(new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read), new UTF8Encoding(false));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _spill = null;
        }
    }

    private void WriteSpill(TextLine line)
    {
        if (_spill is null)
        {
            return;
        }

        try
        {
            _spill.Write(line.Stream == OutputStream.Input ? "‹" + line.Text + "›" : line.Text);
            _spill.Write("\r\n");
            if (_spilled % settings.SegmentLines == 0)
            {
                // The file the block links to keeps up with the output, a segment at a time.
                _spill.Flush();
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _spill.Dispose();
            _spill = null;
        }
    }

    private void Notify()
    {
        bool raise;
        lock (_gate)
        {
            raise = !_notified;
            _notified = true;
        }

        if (raise)
        {
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>A size in MB, as the block shows it (<c>64 MB</c>, <c>1.2 MB</c>).</summary>
    internal static string Megabytes(long bytes) =>
        (bytes / (1024.0 * 1024.0)).ToString(bytes < 10L * 1024 * 1024 ? "0.#" : "0", CultureInfo.InvariantCulture) + " MB";
}
