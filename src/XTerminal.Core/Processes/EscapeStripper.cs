using System.Text;

namespace XTerminal.Core.Processes;

/// <summary>Removes escape sequences from decoded text, with its state kept across reads (§7.3, D-044, AQ-21). Nothing
/// is interpreted: colours, cursor moves, titles, hyperlinks and progress sequences are all just removed. It removes
/// whole: CSI (<c>ESC [</c> to a final character), OSC (<c>ESC ]</c> to BEL or <c>ESC \</c>), DCS, SOS, PM and APC (to
/// <c>ESC \</c>), the two-character and intermediate forms, and their C1 forms; other C1 characters are dropped. CAN and
/// SUB end a sequence. An unterminated string ends after <see cref="MaxStringLength"/> characters and the rest is text
/// again.</summary>
internal sealed class EscapeStripper
{
    /// <summary>The longest control string kept out of the text.</summary>
    public const int MaxStringLength = 4096;

    private const char _esc = '\u001b';
    private const char _bel = '\u0007';
    private const char _can = '\u0018';
    private const char _sub = '\u001a';

    private State _state;
    private bool _belEnds;
    private int _stringLength;

    private enum State
    {
        Text,
        Escape,
        Intermediate,
        Csi,
        String,
        StringEscape,
    }

    /// <summary>True while a sequence is open.</summary>
    public bool InSequence => _state != State.Text;

    /// <summary>A copy, to strip a provisional piece without changing this one.</summary>
    public EscapeStripper Clone() => (EscapeStripper)MemberwiseClone();

    /// <summary>Strips one piece of text and appends what is left.</summary>
    /// <param name="text">The text.</param>
    /// <param name="output">Receives the text without its escape sequences.</param>
    public void Strip(ReadOnlySpan<char> text, StringBuilder output)
    {
        ArgumentNullException.ThrowIfNull(output);
        foreach (char c in text)
        {
            Next(c, output);
        }
    }

    /// <summary>Strips one piece of text.</summary>
    /// <param name="text">The text.</param>
    public string Strip(string text)
    {
        if (_state == State.Text && text.AsSpan().IndexOfAny(_esc, '\u0080') < 0 && !HasC1(text))
        {
            return text;
        }

        var builder = new StringBuilder(text.Length);
        Strip(text, builder);
        return builder.ToString();
    }

    private static bool HasC1(string text)
    {
        foreach (char c in text)
        {
            if (c is >= '\u0080' and <= '\u009f')
            {
                return true;
            }
        }

        return false;
    }

    private void Next(char c, StringBuilder output)
    {
        switch (_state)
        {
            case State.Text:
                Text(c, output);
                break;

            case State.Escape:
                if (c is _can or _sub)
                {
                    _state = State.Text;
                }
                else if (c == _esc)
                {
                    // ESC ESC: the first one is dropped, the second starts a sequence.
                }
                else if (c == '[')
                {
                    _state = State.Csi;
                }
                else if (c == ']')
                {
                    BeginString(belEnds: true);
                }
                else if (c is 'P' or 'X' or '^' or '_')
                {
                    BeginString(belEnds: false);
                }
                else if (c is >= ' ' and <= '/')
                {
                    _state = State.Intermediate;
                }
                else if (c is >= '0' and <= '~')
                {
                    _state = State.Text;
                }
                else
                {
                    // Not a sequence: the ESC goes, the character stays.
                    _state = State.Text;
                    Text(c, output);
                }

                break;

            case State.Intermediate:
                if (c is >= ' ' and <= '/')
                {
                    break;
                }

                _state = State.Text;
                if (c is not (>= '0' and <= '~' or _can or _sub))
                {
                    Text(c, output);
                }

                break;

            case State.Csi:
                if (c is >= ' ' and <= '?')
                {
                    break;
                }

                _state = State.Text;
                if (c is not (>= '@' and <= '~' or _can or _sub))
                {
                    Text(c, output);
                }

                break;

            case State.String:
                if (c is _can or _sub || c == '\u009c' || (c == _bel && _belEnds))
                {
                    _state = State.Text;
                }
                else if (c == _esc)
                {
                    _state = State.StringEscape;
                }
                else if (++_stringLength > MaxStringLength)
                {
                    // Unterminated: what follows is text again, so a stray ESC ] can't swallow a build log.
                    _state = State.Text;
                    Text(c, output);
                }

                break;

            case State.StringEscape:
                // ESC \ ends the string; ESC followed by anything else ends it too and starts a new sequence.
                _state = State.Text;
                if (c != '\\')
                {
                    _state = State.Escape;
                    Next(c, output);
                }

                break;
        }
    }

    private void Text(char c, StringBuilder output)
    {
        switch (c)
        {
            case _esc:
                _state = State.Escape;
                break;
            case '\u009b':
                _state = State.Csi;
                break;
            case '\u009d':
                BeginString(belEnds: true);
                break;
            case '\u0090' or '\u0098' or '\u009e' or '\u009f':
                BeginString(belEnds: false);
                break;
            case >= '\u0080' and <= '\u009f':
                // Other C1 controls are dropped.
                break;
            default:
                output.Append(c);
                break;
        }
    }

    private void BeginString(bool belEnds)
    {
        _state = State.String;
        _belEnds = belEnds;
        _stringLength = 0;
    }
}
