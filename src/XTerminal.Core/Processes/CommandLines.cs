using System.Text;
using XTerminal.Extensibility;

namespace XTerminal.Core.Processes;

/// <summary>The command line <c>cmd.exe</c> gets to run a <c>.cmd</c> or <c>.bat</c> file (§7.3, D-083 item 1): the
/// post-"BatBadBut" rule, ported from <c>spikes/WinProcess/CmdLine.cs</c>.</summary>
public static class BatchCommandLine
{
    private const string _unquotedSymbols = "#$*+-./:?@\\_";

    /// <summary>The arguments after <c>cmd.exe</c>: <c>/e:ON /v:OFF /d /c ""script" args"</c>. An argument is quoted when
    /// it is empty or has a character outside letters, digits and <c>#$*+-./:?@\_</c>; inside quotes <c>"</c> becomes
    /// <c>\"</c> with the backslashes before it doubled, and <c>%</c> and CR are prefixed with <c>%%cd:~,</c> so nothing
    /// expands.</summary>
    /// <param name="script">The batch file, a full path.</param>
    /// <param name="arguments">Its arguments.</param>
    /// <exception cref="CommandException">An argument has a line break, or the script's path has a quote or ends with a
    /// backslash (<c>core.argument-newline</c>).</exception>
    public static string Build(string script, IEnumerable<string> arguments)
    {
        ArgumentNullException.ThrowIfNull(script);
        ArgumentNullException.ThrowIfNull(arguments);
        if (script.Contains('"', StringComparison.Ordinal) || script.EndsWith('\\') || script.Contains('\n', StringComparison.Ordinal))
        {
            throw new CommandException($"cmd.exe can't run a script whose path is {script}.", "core.argument-newline");
        }

        var builder = new StringBuilder("/e:ON /v:OFF /d /c \"\"");
        builder.Append(script).Append('"');
        foreach (string argument in arguments)
        {
            builder.Append(' ');
            Append(builder, argument);
        }

        return builder.Append('"').ToString();
    }

    private static void Append(StringBuilder builder, string argument)
    {
        if (argument.Contains('\n', StringComparison.Ordinal))
        {
            throw new CommandException("cmd.exe can't receive a line break in an argument.", "core.argument-newline");
        }

        bool quote = argument.Length == 0 || argument.EndsWith('\\');
        foreach (char c in argument)
        {
            if ((char.IsAscii(c) && !(char.IsAsciiLetterOrDigit(c) || _unquotedSymbols.Contains(c, StringComparison.Ordinal))) || char.IsControl(c))
            {
                quote = true;
            }
        }

        if (quote)
        {
            builder.Append('"');
        }

        int backslashes = 0;
        foreach (char c in argument)
        {
            if (c == '\\')
            {
                backslashes++;
            }
            else
            {
                if (c == '"')
                {
                    builder.Append('\\', backslashes).Append('"');
                }
                else if (c is '%' or '\r')
                {
                    builder.Append("%%cd:~,");
                }

                backslashes = 0;
            }

            builder.Append(c);
        }

        if (quote)
        {
            builder.Append('\\', backslashes).Append('"');
        }
    }
}

/// <summary>The MSVCRT quoting rule (what .NET's <c>ArgumentList</c> does). Used only to show a command line, in previews
/// and the block's header; launches pass the argument list.</summary>
public static class WindowsCommandLine
{
    /// <summary>The arguments joined into one command line that <c>CommandLineToArgvW</c> splits back into them.</summary>
    /// <param name="arguments">The arguments; the program's path may be the first.</param>
    public static string Join(IEnumerable<string> arguments)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        var builder = new StringBuilder();
        foreach (string argument in arguments)
        {
            if (builder.Length > 0)
            {
                builder.Append(' ');
            }

            Append(builder, argument);
        }

        return builder.ToString();
    }

    private static void Append(StringBuilder builder, string argument)
    {
        if (argument.Length != 0 && !argument.Any(c => char.IsWhiteSpace(c) || c == '"'))
        {
            builder.Append(argument);
            return;
        }

        builder.Append('"');
        int backslashes = 0;
        foreach (char c in argument)
        {
            if (c == '\\')
            {
                backslashes++;
                continue;
            }

            builder.Append('\\', c == '"' ? (backslashes * 2) + 1 : backslashes).Append(c);
            backslashes = 0;
        }

        builder.Append('\\', backslashes * 2).Append('"');
    }
}
