using System.Text;
using XTerminal.Extensibility;

namespace XTerminal.Core.Processes;

/// <summary>The text pipeline of one stream (§7.3): decoder, then stripper, then normaliser. Finished units go through
/// the stateful stages; the open unit is decoded and stripped provisionally, on copies, to show the open line, and
/// decoded again when it finishes. Not thread-safe: one reader feeds it.</summary>
internal sealed class OutputPipeline
{
    private readonly OutputStream _stream;
    private readonly OutputDecoder _decoder;
    private readonly EscapeStripper _stripper = new();
    private readonly LineNormaliser _normaliser;
    private readonly StringBuilder _stripped = new();
    private string _partial = string.Empty;
    private bool _completed;
    private bool _dropEmptyLine;

    /// <summary>Creates the pipeline of one stream.</summary>
    /// <param name="stream">Which stream it reads.</param>
    /// <param name="encoding">The profile's encoding, or null for UTF-8 else OEM per line.</param>
    /// <param name="oemCodePage">The console's OEM code page.</param>
    /// <param name="maxLineLength">The longest line.</param>
    /// <param name="maxUnitBytes">The longest open unit before a piece is passed on; for tests.</param>
    public OutputPipeline(OutputStream stream, Encoding? encoding, int oemCodePage, int maxLineLength, int maxUnitBytes = OutputDecoder.MaxUnitBytes)
    {
        _stream = stream;
        _decoder = new OutputDecoder(encoding, oemCodePage, maxUnitBytes);
        _normaliser = new LineNormaliser(maxLineLength);
    }

    /// <summary>The open line as last reported; empty when there is none.</summary>
    public string Partial => _partial;

    /// <summary>The open line's <c>NN%</c>, when it has been rewritten by CR; else null (OP-15).</summary>
    public int? Progress { get; private set; }

    /// <summary>Feeds the bytes of one read.</summary>
    /// <param name="bytes">The bytes.</param>
    /// <param name="chunks">Receives a <see cref="OutputChunkKind.Line"/> per finished line, then one
    /// <see cref="OutputChunkKind.Partial"/> when the open line changed.</param>
    public void Feed(ReadOnlySpan<byte> bytes, List<OutputChunk> chunks)
    {
        ArgumentNullException.ThrowIfNull(chunks);
        if (_completed)
        {
            return;
        }

        _decoder.Feed(bytes, text => Add(text, chunks));
        string open = _decoder.DecodeOpen();
        string extra = string.Empty;
        if (open.Length > 0)
        {
            _stripped.Clear();
            _stripper.Clone().Strip(open, _stripped);
            extra = _stripped.ToString();
        }

        string visible = _normaliser.Preview(extra, out bool rewritten);
        Progress = rewritten ? PercentProgress.Parse(visible) : null;
        if (!string.Equals(visible, _partial, StringComparison.Ordinal))
        {
            _partial = visible;
            chunks.Add(new OutputChunk(_stream, OutputChunkKind.Partial, visible));
        }
    }

    /// <summary>At the end of the stream, or of the drain: the open unit is decoded as finished, and a non-empty open
    /// line becomes a line. Later feeds are ignored.</summary>
    /// <param name="chunks">Receives the last lines.</param>
    public void Complete(List<OutputChunk> chunks)
    {
        ArgumentNullException.ThrowIfNull(chunks);
        if (_completed)
        {
            return;
        }

        _completed = true;
        if (_decoder.Flush() is { } rest)
        {
            Add(rest, chunks);
        }

        _normaliser.Flush(line => Line(line, chunks));
        Progress = null;
        if (_partial.Length > 0)
        {
            _partial = string.Empty;
            chunks.Add(new OutputChunk(_stream, OutputChunkKind.Partial, string.Empty));
        }
    }

    /// <summary>A line was typed: the open line (the prompt) ends here, so the answer shows under it. The program's own
    /// line end after it reads the answer is then dropped once, when nothing came before it.</summary>
    /// <param name="chunks">Receives the prompt as a line.</param>
    public void EndOpenLine(List<OutputChunk> chunks)
    {
        ArgumentNullException.ThrowIfNull(chunks);
        if (_completed || (_partial.Length == 0 && !_decoder.HasOpenUnit))
        {
            return;
        }

        if (_decoder.Flush() is { } rest)
        {
            Add(rest, chunks);
        }

        int before = chunks.Count;
        _normaliser.Flush(line => Line(line, chunks));
        Progress = null;
        _dropEmptyLine = chunks.Count > before;
    }

    private void Add(string text, List<OutputChunk> chunks)
    {
        _stripped.Clear();
        _stripper.Strip(text, _stripped);
        _normaliser.Add(_stripped.ToString(), line => Line(line, chunks));
    }

    private void Line(string line, List<OutputChunk> chunks)
    {
        if (_dropEmptyLine)
        {
            _dropEmptyLine = false;
            if (line.Length == 0)
            {
                return;
            }
        }

        chunks.Add(new OutputChunk(_stream, OutputChunkKind.Line, line));

        // A line replaces the open line of its stream.
        _partial = string.Empty;
    }
}
