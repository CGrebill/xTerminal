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
    /// <summary>True when a quote took part in the token, also partly (<c>"U"p</c>): it is a literal value, never a
    /// command word, kind, role, option, keyword, special word or operator (§4.1, D-078).</summary>
    public bool Literal { get => Quoted || field; init; }

    public ValueToken Value => new(Text, Quoted);

    /// <summary>True for a token with no quotes equal to the word, case-insensitively.</summary>
    public bool Is(string word) => !Literal && string.Equals(Text, word, StringComparison.OrdinalIgnoreCase);

    /// <summary>A literal copy of this token (as if it had been quoted), for captured spelling values.</summary>
    public Token AsLiteral() => this with { Quoted = true };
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
            builder.Clear();
            while (i < text.Length && (inQuotes || !char.IsWhiteSpace(text[i])))
            {
                char c = text[i];
                if (c == '"')
                {
                    if (inQuotes && i + 1 < text.Length && text[i + 1] == '"')
                    {
                        builder.Append('"');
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
                i++;
            }

            tokens.Add(new Token(builder.ToString(), start, i, quoted && !unquoted) { Literal = quoted });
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

    /// <summary>Splits like <see cref="Split"/>, and says for each argument whether a quote character took part in it.</summary>
    public static List<(string Text, bool Quoted)> SplitQuoted(string text)
    {
        var args = new List<(string Text, bool Quoted)>();
        var current = new StringBuilder();
        bool inQuotes = false;
        bool any = false;
        bool quoted = false;
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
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

            if (!inQuotes && char.IsWhiteSpace(c))
            {
                if (any)
                {
                    args.Add((current.ToString(), quoted));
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
            args.Add((current.ToString(), quoted));
        }

        return args;
    }

    /// <summary>Quotes one argument so <see cref="Split"/> reads it back unchanged.</summary>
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
