using System.Buffers;

namespace XTerminal.Modules;

/// <summary>How the built-in commands write paths into messages and suggested lines.</summary>
internal static class PathText
{
    private static readonly SearchValues<char> NeedsQuotes = SearchValues.Create(" \t\"#*?=;&|<>");

    /// <summary>A path as a value in a line, in quotes when it has a space or a character the language reads.</summary>
    public static string Value(string path) =>
        path.AsSpan().IndexOfAny(NeedsQuotes) >= 0 ? "\"" + path.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"" : path;

    /// <summary>Text as a quoted value in a line: <c>"TODO"</c>, with inner quotes doubled.</summary>
    public static string Quoted(string text) => "\"" + text.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
}
