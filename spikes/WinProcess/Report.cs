using System.Text;
using System.Text.RegularExpressions;

namespace XTerminal.Spikes.WinProcess;

/// <summary>Builds the Markdown report. Every line is redacted on output (user name, profile, machine, temp folder).</summary>
internal sealed partial class Report
{
    private readonly StringBuilder _sb = new();
    private readonly List<(Regex From, string To)> _redactions = [];

    public Report()
    {
        // Inserted at the front, so the more specific temp folder (inside the profile) goes first.
        AddRedaction(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "<profile>");
        AddRedaction(Path.GetTempPath().TrimEnd(Path.DirectorySeparatorChar), "<temp>");
        // The user name only as a path segment, so words like "root" in "root exit" survive.
        string user = Regex.Escape(Environment.UserName);
        _redactions.Add((new Regex($@"(?<=[\\/]){user}(?=[\\/]|$)", RegexOptions.IgnoreCase | RegexOptions.Multiline), "<user>"));
        _redactions.Add((new Regex($@"\b{Regex.Escape(Environment.MachineName)}\b", RegexOptions.IgnoreCase), "<machine>"));
    }

    /// <summary>Replaces a literal path (case-insensitive) with a placeholder.</summary>
    public void AddRedaction(string from, string to)
    {
        if (from.Length >= 3)
        {
            _redactions.Insert(0, (new Regex(Regex.Escape(from), RegexOptions.IgnoreCase), to));
        }
    }

    public void Heading(int level, string text) => _sb.Append('\n').Append('#', level).Append(' ').Append(text).Append("\n\n");

    public void Line(string text = "") => _sb.Append(text).Append('\n');

    public void Para(string text) => _sb.Append(text).Append("\n\n");

    public void Bullet(string text) => _sb.Append("- ").Append(text).Append('\n');

    public void Table(IReadOnlyList<string> headers, IEnumerable<IReadOnlyList<string>> rows)
    {
        _sb.Append("| ").Append(string.Join(" | ", headers.Select(Cell))).Append(" |\n");
        _sb.Append('|').Append(string.Concat(headers.Select(_ => " --- |"))).Append('\n');
        foreach (IReadOnlyList<string> row in rows)
        {
            _sb.Append("| ").Append(string.Join(" | ", row.Select(Cell))).Append(" |\n");
        }

        _sb.Append('\n');
    }

    public override string ToString() => Redact(_sb.ToString());

    public string Redact(string text)
    {
        foreach ((Regex from, string to) in _redactions)
        {
            text = from.Replace(text, to.Replace("$", "$$", StringComparison.Ordinal));
        }

        return text;
    }

    public static string Cell(string text) =>
        text.Replace("|", "\\|", StringComparison.Ordinal).Replace("\r", "", StringComparison.Ordinal).Replace("\n", "<br>", StringComparison.Ordinal);

    /// <summary>Plain text for an excerpt: escape sequences removed whole (never interpreted), control characters dropped.</summary>
    public static string Plain(string text) => ControlChars().Replace(EscapeSequences().Replace(text, ""), "");

    /// <summary>The last <paramref name="lines"/> non-empty lines, each cut to <paramref name="width"/> characters.</summary>
    public static string Excerpt(string text, int lines = 2, int width = 140)
    {
        string[] all = Plain(text).Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n', '\r')
            .Select(l => l.Trim()).Where(l => l.Length > 0).ToArray();
        IEnumerable<string> picked = all.Skip(Math.Max(0, all.Length - lines))
            .Select(l => l.Length > width ? l[..width] + "…" : l);
        return all.Length == 0 ? "(no output)" : "`" + string.Join("` / `", picked.Select(p => p.Replace("`", "'", StringComparison.Ordinal))) + "`";
    }

    public static string Ms(double ms) => ms < 0 ? "n/a" : ms.ToString("0", System.Globalization.CultureInfo.InvariantCulture) + " ms";

    [GeneratedRegex(@"\x1B(\[[0-?]*[ -/]*[@-~]|\][^\x07\x1B]*(\x07|\x1B\\)|[PX^_][^\x1B]*\x1B\\|[@-Z\\-_])")]
    private static partial Regex EscapeSequences();

    [GeneratedRegex(@"[\x00-\x08\x0B\x0C\x0E-\x1F\x7F]")]
    private static partial Regex ControlChars();
}

/// <summary>Progress lines: to stdout (relayed by the front process) and to a log file.</summary>
internal static class Log
{
    private static readonly Lock Gate = new();
    private static StreamWriter? _file;

    public static void Open(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        _file = new StreamWriter(path, append: false, new UTF8Encoding(false)) { AutoFlush = true };
    }

    public static void Write(string text)
    {
        string line = $"[{DateTime.Now:HH:mm:ss}] {text}";
        lock (Gate)
        {
            _file?.WriteLine(line);
            try
            {
                Console.Out.WriteLine(line);
                Console.Out.Flush();
            }
            catch (IOException)
            {
                // The front process has gone; keep logging to the file.
            }
        }
    }

    public static void Close() => _file?.Dispose();
}
