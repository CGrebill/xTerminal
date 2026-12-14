using System.Text;

namespace XTerminal.Spikes.WinProcess;

/// <summary>Command-line building: the MSVCRT rule for normal programs and the cmd.exe rule for .cmd/.bat.</summary>
internal static class CmdLine
{
    internal const string UnquotedBatchSymbols = "#$*+-./:?@\\_";

    /// <summary>
    /// The arguments for <c>cmd.exe</c> that run <paramref name="script"/> with <paramref name="args"/>:
    /// <c>/e:ON /v:OFF /d /c ""script" args"</c>. This is the post-"BatBadBut" rule Rust's standard
    /// library uses (architecture §7.3): every ASCII symbol outside a short safe list forces quotes,
    /// <c>"</c> is doubled, <c>%</c> becomes <c>%%cd:~,%</c> so variables never expand, and a newline is
    /// refused because cmd.exe can't receive one.
    /// </summary>
    public static string ForBatch(string script, IEnumerable<string> args)
    {
        if (script.Contains('"', StringComparison.Ordinal) || script.EndsWith('\\'))
        {
            throw new ArgumentException("A batch file path can't contain a quote or end with a backslash.", nameof(script));
        }

        var sb = new StringBuilder("/e:ON /v:OFF /d /c \"\"");
        sb.Append(script).Append('"');
        foreach (string arg in args)
        {
            sb.Append(' ');
            AppendBatchArgument(sb, arg);
        }

        sb.Append('"');
        return sb.ToString();
    }

    public static void AppendBatchArgument(StringBuilder sb, string arg)
    {
        if (arg.Contains('\n', StringComparison.Ordinal))
        {
            throw new ArgumentException("cmd.exe can't receive a newline in an argument.", nameof(arg));
        }

        bool quote = arg.Length == 0 || arg.EndsWith('\\');
        foreach (char c in arg)
        {
            bool asciiNeedsQuotes = char.IsAscii(c) && !(char.IsAsciiLetterOrDigit(c) || UnquotedBatchSymbols.Contains(c, StringComparison.Ordinal));
            if (asciiNeedsQuotes || char.IsControl(c))
            {
                quote = true;
            }
        }

        if (quote)
        {
            sb.Append('"');
        }

        int backslashes = 0;
        foreach (char c in arg)
        {
            if (c == '\\')
            {
                backslashes++;
            }
            else
            {
                if (c == '"')
                {
                    sb.Append('\\', backslashes).Append('"');
                }
                else if (c is '%' or '\r')
                {
                    sb.Append("%%cd:~,");
                }

                backslashes = 0;
            }

            sb.Append(c);
        }

        if (quote)
        {
            sb.Append('\\', backslashes).Append('"');
        }
    }

    /// <summary>The MSVCRT quoting rule (what .NET's ArgumentList does), for the native launcher.</summary>
    public static string Join(string program, IEnumerable<string> args)
    {
        var sb = new StringBuilder();
        AppendArgument(sb, program);
        foreach (string arg in args)
        {
            sb.Append(' ');
            AppendArgument(sb, arg);
        }

        return sb.ToString();
    }

    public static void AppendArgument(StringBuilder sb, string arg)
    {
        if (arg.Length != 0 && !arg.Any(c => char.IsWhiteSpace(c) || c == '"'))
        {
            sb.Append(arg);
            return;
        }

        sb.Append('"');
        int backslashes = 0;
        foreach (char c in arg)
        {
            if (c == '\\')
            {
                backslashes++;
                continue;
            }

            if (c == '"')
            {
                sb.Append('\\', (backslashes * 2) + 1).Append('"');
            }
            else
            {
                sb.Append('\\', backslashes).Append(c);
            }

            backslashes = 0;
        }

        sb.Append('\\', backslashes * 2).Append('"');
    }

    /// <summary>Resolves a program name with PATH and PATHEXT, the way the captured host does (§7.3).</summary>
    public static string? Resolve(string program, string? path = null)
    {
        if (Path.IsPathRooted(program))
        {
            return File.Exists(program) ? program : null;
        }

        string[] extensions = Path.HasExtension(program) || !OperatingSystem.IsWindows()
            ? [""]
            : (Environment.GetEnvironmentVariable("PATHEXT") ?? ".COM;.EXE;.BAT;.CMD").Split(';', StringSplitOptions.RemoveEmptyEntries);
        foreach (string dir in (path ?? Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            foreach (string ext in extensions)
            {
                string candidate = Path.Combine(dir.Trim('"'), program + ext);
                if (File.Exists(candidate))
                {
                    return candidate;
                }
            }
        }

        return null;
    }

    public static bool IsBatch(string path) =>
        path.EndsWith(".cmd", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".bat", StringComparison.OrdinalIgnoreCase);
}
