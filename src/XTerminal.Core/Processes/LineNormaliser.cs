using System.Text;

namespace XTerminal.Core.Processes;

/// <summary>Turns stripped text into lines (§7.3). CRLF and LF end a line. A lone CR means the next text replaces the
/// line (progress bars); a CR at the end of a piece waits for the next character, so a CRLF split across reads is still
/// one line end. BS deletes one character of the open line. TAB stays; other C0 characters are dropped. A line over the
/// limit is cut there and goes on as a new line. Nothing else is interpreted (D-044).</summary>
/// <param name="maxLineLength">The longest line.</param>
internal sealed class LineNormaliser(int maxLineLength)
{
    private readonly StringBuilder _line = new();
    private bool _pendingCr;
    private bool _replace;
    private bool _rewritten;

    /// <summary>True when the open line has been rewritten by a CR at least once (the <c>NN%</c> detector reads only such
    /// lines).</summary>
    public bool Rewritten => _rewritten;

    /// <summary>The open line as it shows now.</summary>
    public string OpenLine => _line.ToString();

    /// <summary>Adds a piece of stripped text.</summary>
    /// <param name="text">The text.</param>
    /// <param name="onLine">Receives each finished line.</param>
    public void Add(ReadOnlySpan<char> text, Action<string> onLine)
    {
        ArgumentNullException.ThrowIfNull(onLine);
        foreach (char c in text)
        {
            if (_pendingCr)
            {
                _pendingCr = false;
                if (c == '\n')
                {
                    Finish(onLine);
                    continue;
                }

                // A lone CR: the next text replaces the line.
                _replace = true;
                _rewritten = true;
            }

            switch (c)
            {
                case '\n':
                    Finish(onLine);
                    break;
                case '\r':
                    _pendingCr = true;
                    break;
                case '\b':
                    if (!_replace && _line.Length > 0)
                    {
                        _line.Length--;
                    }

                    break;
                case < ' ' and not '\t':
                case '\u007f':
                    break;
                default:
                    if (_replace)
                    {
                        _line.Clear();
                        _replace = false;
                    }

                    _line.Append(c);
                    if (_line.Length >= maxLineLength)
                    {
                        Finish(onLine);
                    }

                    break;
            }
        }
    }

    /// <summary>What the open line would show with <paramref name="extra"/> added, without adding it: the provisional
    /// open unit, which holds no CR or LF.</summary>
    /// <param name="extra">Stripped text with no line end.</param>
    /// <param name="rewritten">True when that line has been rewritten by a CR.</param>
    public string Preview(ReadOnlySpan<char> extra, out bool rewritten)
    {
        rewritten = _rewritten;
        if (extra.IsEmpty)
        {
            return _line.ToString();
        }

        bool replace = _replace || _pendingCr;
        rewritten |= _pendingCr;
        var added = new StringBuilder();
        int eaten = 0;
        foreach (char c in extra)
        {
            switch (c)
            {
                case '\b':
                    if (added.Length > 0)
                    {
                        added.Length--;
                    }
                    else if (!replace)
                    {
                        eaten++;
                    }

                    break;
                case < ' ' and not '\t':
                case '\u007f':
                    break;
                default:
                    if (replace)
                    {
                        eaten = _line.Length;
                        replace = false;
                    }

                    added.Append(c);
                    break;
            }
        }

        int keep = Math.Max(0, _line.Length - eaten);
        return keep == 0 ? added.ToString() : _line.ToString(0, keep) + added;
    }

    /// <summary>At the end of the stream: a non-empty open line becomes a line.</summary>
    /// <param name="onLine">Receives it.</param>
    public void Flush(Action<string> onLine)
    {
        _pendingCr = false;
        if (_line.Length > 0)
        {
            Finish(onLine);
        }

        _replace = false;
        _rewritten = false;
    }

    private void Finish(Action<string> onLine)
    {
        onLine(_line.ToString());
        _line.Clear();
        _replace = false;
        _rewritten = false;
    }
}
