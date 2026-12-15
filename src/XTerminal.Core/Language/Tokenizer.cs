using System.Text;
using XTerminal.Extensibility;

namespace XTerminal.Core.Language;

/// <summary>One token of a line. Classification is lazy: the parameter's value type decides what a token is.</summary>
/// <param name="Text">The text with quotes removed.</param>
/// <param name="Start">The start in the line.</param>
/// <param name="End">The end in the line (exclusive).</param>
/// <param name="Quoted">True when the whole token was one quoted value.</param>
internal sealed record Token(string Text, int Start, int End, bool Quoted)
{
    /// <summary>The special characters whose meaning a quote turns off (D-079).</summary>
    internal const string SpecialCharacters = "#*?=";

    /// <summary>True when a quote took part in the token, also partly (<c>"U"p</c>): it is a literal value, never a
    /// command word, kind, role, option, keyword or operator (§4.1, D-078). A special word in it is a folder of that
    /// name. The one exception is a leading <c>~</c>, which still means Home in a path value (D-079), so a quoted
    /// <c>"~"</c> reaches the <c>Home</c> keyword and a spelling row's literal <c>~</c> like an unquoted <c>~</c>
    /// (<c>Navigate "~"</c>, <c>cd "~"</c>).</summary>
    public bool Literal { get => Quoted || field; init; }

    /// <summary>The text with each special character (<c># * ? =</c>) that was inside quotes replaced by <c>\0</c>, or
    /// null when no quote covered one. A token's special shape comes only from its unquoted characters (D-079).</summary>
    public string? Masked { get; init; }

    /// <summary>True for the literal side of a collision (<see cref="AsLiteral"/>): the token is read exactly as
    /// written, so a leading <c>~</c> is a folder named <c>~</c> (<c>.\~</c>), not Home.</summary>
    public bool Verbatim { get; init; }

    /// <summary>True when the token, quoted or not, is <c>~</c> or starts with <c>~\</c> or <c>~/</c>: in a path value
    /// it is under Home (D-079). Never for the literal side of a collision.</summary>
    public bool IsHome => !Verbatim && IsHomeText(Text);

    /// <summary>True when the token, quoted or not, is a bare <c>~</c> that means Home: it reaches the <c>Home</c>
    /// keyword and a spelling row's literal <c>~</c> like an unquoted <c>~</c> (<c>Navigate "~"</c>, <c>cd "~"</c>, D-079).</summary>
    public bool IsTilde => !Verbatim && Text == "~";

    /// <summary>The token as a value type sees it. A partly quoted token is offered as quoted (literal text) when its
    /// special shape needs a character that was inside quotes: <c>"#"12</c> is the text <c>#12</c>, <c>"*".cs</c> the
    /// text <c>*.cs</c>, while <c>Set A="b c"</c> and <c>Set "A"=b</c> stay assignments (D-079).</summary>
    public ValueToken Value => new(Text, OffersQuoted);

    /// <summary>Whether <see cref="Value"/> is offered as quoted.</summary>
    private bool OffersQuoted => Quoted || Verbatim || (Masked is not null && SpecialShape(Text) != SpecialShape(Masked));

    /// <summary>True for a token with no quotes equal to the word, case-insensitively.</summary>
    public bool Is(string word) => !Literal && string.Equals(Text, word, StringComparison.OrdinalIgnoreCase);

    /// <summary>A literal copy of this token, read exactly as written (as if it had been quoted, and a leading <c>~</c>
    /// is a folder named <c>~</c>), for the literal side of a collision.</summary>
    public Token AsLiteral() => this with { Quoted = true, Verbatim = true };

    /// <summary>A copy of this token as if it had been quoted, for a captured spelling value that only binds as literal
    /// text. A leading <c>~</c> still means Home (D-079): <c>git add ~\*.cs</c> stages <c>Home\*.cs</c>.</summary>
    public Token AsQuoted() => this with { Quoted = true };

    /// <summary>The token without its first characters (a spelling capture after a literal prefix), keeping which
    /// special characters were quoted.</summary>
    public Token Skip(int count) => new(Text[count..], Start + count, End, false) { Masked = Masked?[count..] };

    /// <summary><c>~</c>, or <c>~</c> followed by <c>\</c> or <c>/</c>.</summary>
    internal static bool IsHomeText(string text) => text.StartsWith('~') && (text.Length == 1 || text[1] is '\\' or '/');

    /// <summary>The special shape a value type would see, in the order the value types test it: block reference,
    /// assignment, pattern, then a leading <c>#</c> (which plain text options decline).</summary>
    private static Special SpecialShape(string text) =>
        BlockRef.Parse(new ValueToken(text, false)) is not null ? Special.BlockRef
        : EnvAssignment.Parse(new ValueToken(text, false)) is not null ? Special.Assignment
        : text.AsSpan().IndexOfAny('*', '?') >= 0 ? Special.Pattern
        : text.StartsWith('#') ? Special.LeadingHash
        : Special.None;

    /// <summary>The special shapes of D-079 item 1.</summary>
    private enum Special
    {
        None,
        BlockRef,
        Assignment,
        Pattern,
        LeadingHash,
    }
}

/// <summary>A line and its tokens.</summary>
internal sealed record Line(string Text, IReadOnlyList<Token> Tokens)
{
    /// <summary>The raw text from a token's start to another token's end.</summary>
    public string Slice(Token first, Token last) => Text[first.Start..last.End];
}

/// <summary>Splits a line into tokens (architecture §4.1): whitespace separates tokens; double quotes group,
/// <c>""</c> inside quotes is a literal quote; no backslash escapes, so Windows paths stay literal.</summary>
internal static class Tokenizer
{
    // AQ-78's list, with the standalone redirects 1> and 2> (D-078).
    private static readonly HashSet<string> Operators = new(StringComparer.Ordinal) { "&&", "||", "|", ">", ">>", "<", "1>", "2>", "2>&1", "&", ";" };

    public static Line Split(string text)
    {
        var tokens = new List<Token>();
        var builder = new StringBuilder();
        var mask = new StringBuilder();
        int i = 0;
        while (i < text.Length)
        {
            if (char.IsWhiteSpace(text[i]))
            {
                i++;
                continue;
            }

            int start = i;
            bool inQuotes = false;
            bool quoted = false;
            bool unquoted = false;
            bool masked = false;
            builder.Clear();
            mask.Clear();
            while (i < text.Length && (inQuotes || !char.IsWhiteSpace(text[i])))
            {
                char c = text[i];
                if (c == '"')
                {
                    if (inQuotes && i + 1 < text.Length && text[i + 1] == '"')
                    {
                        builder.Append('"');
                        mask.Append('"');
                        i += 2;
                        continue;
                    }

                    inQuotes = !inQuotes;
                    quoted = true;
                    i++;
                    continue;
                }

                if (!inQuotes)
                {
                    unquoted = true;
                }

                builder.Append(c);
                bool special = inQuotes && Token.SpecialCharacters.Contains(c, StringComparison.Ordinal);
                masked |= special;
                mask.Append(special ? '\0' : c);
                i++;
            }

            // Only a partly quoted token needs the mask: a wholly quoted one is literal text anyway.
            tokens.Add(new Token(builder.ToString(), start, i, quoted && !unquoted)
            {
                Literal = quoted,
                Masked = masked && unquoted ? mask.ToString() : null,
            });
        }

        return new Line(text, tokens);
    }

    /// <summary>A shell operator standing alone and unquoted (AQ-78).</summary>
    public static bool IsOperator(Token token) => !token.Literal && IsOperator(token.Text);

    /// <summary>True when the text is one of the shell operators of AQ-78.</summary>
    public static bool IsOperator(string text) => Operators.Contains(text);
}

/// <summary>The Windows argv rules (<c>CommandLineToArgvW</c>), used only for the raw tail of <c>Run &lt;program&gt;</c>.</summary>
internal static class Argv
{
    public static List<string> Split(string text) => [.. SplitQuoted(text).Select(a => a.Text)];

    /// <summary>Splits like <see cref="Split(string)"/>, and expands <c>%NAME%</c> in unquoted spans with
    /// <paramref name="variable"/> (build plan 7.3). An unknown name stays as written; a value is never split again.</summary>
    public static List<string> Split(string text, Func<string, string?> variable) => [.. SplitQuoted(text, variable).Select(a => a.Text)];

    /// <summary>Splits like <see cref="Split(string)"/>, and says for each argument whether a quote character took part in it
    /// and where in the text it starts.</summary>
    public static List<(string Text, bool Quoted, int Start)> SplitQuoted(string text, Func<string, string?>? variable = null)
    {
        var args = new List<(string Text, bool Quoted, int Start)>();
        var current = new StringBuilder();
        bool inQuotes = false;
        bool any = false;
        bool quoted = false;
        int start = 0;
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (!any && (inQuotes || !char.IsWhiteSpace(c)))
            {
                start = i;
            }

            if (c == '\\')
            {
                int slashes = 0;
                while (i < text.Length && text[i] == '\\')
                {
                    slashes++;
                    i++;
                }

                if (i < text.Length && text[i] == '"')
                {
                    current.Append('\\', slashes / 2);
                    quoted = true;
                    if (slashes % 2 == 1)
                    {
                        current.Append('"');
                    }
                    else
                    {
                        i--;
                    }
                }
                else
                {
                    current.Append('\\', slashes);
                    i--;
                }

                any = true;
                continue;
            }

            if (c == '"')
            {
                if (inQuotes && i + 1 < text.Length && text[i + 1] == '"')
                {
                    current.Append('"');
                    i++;
                }
                else
                {
                    inQuotes = !inQuotes;
                }

                any = true;
                quoted = true;
                continue;
            }

            if (!inQuotes && c == '%' && variable is not null && Name(text, i) is { } name && variable(name) is { } value)
            {
                current.Append(value);
                i += name.Length + 1;
                any = true;
                continue;
            }

            if (!inQuotes && char.IsWhiteSpace(c))
            {
                if (any)
                {
                    args.Add((current.ToString(), quoted, start));
                    current.Clear();
                    any = false;
                    quoted = false;
                }

                continue;
            }

            current.Append(c);
            any = true;
        }

        if (any)
        {
            args.Add((current.ToString(), quoted, start));
        }

        return args;
    }

    /// <summary>The name of a <c>%NAME%</c> that starts at <paramref name="open"/>: up to the next <c>%</c>, with no
    /// space or quote in it. Null when there is none.</summary>
    private static string? Name(string text, int open)
    {
        for (int i = open + 1; i < text.Length; i++)
        {
            char c = text[i];
            if (c == '%')
            {
                return i == open + 1 ? null : text[(open + 1)..i];
            }

            if (c == '"' || char.IsWhiteSpace(c))
            {
                return null;
            }
        }

        return null;
    }

    /// <summary>Quotes one argument so <see cref="Split(string)"/> reads it back unchanged.</summary>
    public static string Quote(string arg)
    {
        if (arg.Length > 0 && arg.AsSpan().IndexOfAny(" \t\"") < 0 && !Tokenizer.IsOperator(arg))
        {
            return arg;
        }

        var builder = new StringBuilder("\"");
        int slashes = 0;
        foreach (char c in arg)
        {
            if (c == '\\')
            {
                slashes++;
                continue;
            }

            builder.Append('\\', c == '"' ? (slashes * 2) + 1 : slashes);
            slashes = 0;
            builder.Append(c);
        }

        builder.Append('\\', slashes * 2).Append('"');
        return builder.ToString();
    }
}
