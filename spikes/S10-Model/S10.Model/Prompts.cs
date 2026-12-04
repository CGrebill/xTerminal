using System.Globalization;
using System.Text;
using System.Text.Json;

namespace XTerminal.Spikes.S10.Model;

/// <summary>The fixed preamble for a <c>?</c> request, the per-request grammar, and parsing of the answer.</summary>
internal static class Prompts
{
    /// <summary>
    /// The system turn: instructions first (the same for every request), then the shortlist. Requests with the same
    /// shortlist share the whole preamble in the KV cache; requests with another shortlist share the instructions.
    /// </summary>
    public static string System(IReadOnlyList<string> shortlist)
    {
        var text = new StringBuilder();
        text.AppendLine("You are the assistant inside xTerminal, a command environment. The user describes what they want in plain words.");
        text.AppendLine("Pick the one command from the list below that does it, and fill in its arguments from the request.");
        text.AppendLine("Commands are one word followed by arguments. Paths are relative to Here, the current folder.");
        text.AppendLine("Answer with exactly one JSON object and nothing else, in this form:");
        text.AppendLine("{\"id\": \"<command id>\", \"args\": {\"<parameter>\": <value>}}");
        text.AppendLine("Leave out optional arguments the request doesn't mention. Use only these commands:");
        foreach (var id in shortlist)
        {
            var c = Catalogue.Commands[id];
            var args = c.Parameters.Count == 0
                ? "none"
                : string.Join(", ", c.Parameters.Select(p => $"{p.Name} ({p.Type}{(p.Required ? "" : ", optional")}): {p.Summary}"));
            text.AppendLine(CultureInfo.InvariantCulture, $"- id: {c.Id}; template: {c.Template}; {c.Summary}; example: {c.Example}; args: {args}");
        }

        return text.ToString();
    }

    /// <summary>
    /// A GBNF grammar with one alternative per shortlisted id, each with its own args object (architecture §8.3,
    /// "a grammar alternative per shortlisted id"). Flat: strings and booleans only.
    /// </summary>
    public static string Grammar(IReadOnlyList<string> shortlist)
    {
        var g = new StringBuilder();
        var alternatives = shortlist.Select((_, i) => $"cmd{i}");
        g.AppendLine(CultureInfo.InvariantCulture, $"root ::= \"{{\" ws \"\\\"id\\\":\" ws ({string.Join(" | ", alternatives)}) ws \"}}\"");
        for (var i = 0; i < shortlist.Count; i++)
        {
            var c = Catalogue.Commands[shortlist[i]];
            var required = c.Parameters.Where(p => p.Required).ToList();
            var optional = c.Parameters.Where(p => !p.Required).ToList();
            var memberLists = new List<string>();
            for (var mask = 0; mask < 1 << optional.Count; mask++)
            {
                var members = required.Concat(optional.Where((_, bit) => (mask & (1 << bit)) != 0))
                    .Select(p => $"\"\\\"{p.Name}\\\":\" ws {(p.Type == "boolean" ? "bool" : "string")}");
                var joined = string.Join(" \",\" ws ", members);
                memberLists.Add(joined.Length == 0 ? "\"\"" : joined);
            }

            g.AppendLine(CultureInfo.InvariantCulture,
                $"cmd{i} ::= \"\\\"{c.Id}\\\"\" ws \",\" ws \"\\\"args\\\":\" ws \"{{\" ws ({string.Join(" | ", memberLists.Select(m => $"({m})"))}) ws \"}}\"");
        }

        g.AppendLine("string ::= \"\\\"\" ([^\"\\\\\\x7F\\x00-\\x1F] | \"\\\\\" [\"\\\\/bfnrt]){0,80} \"\\\"\"");
        g.AppendLine("bool ::= \"true\" | \"false\"");
        g.AppendLine("ws ::= \" \"?");
        return g.ToString();
    }

    /// <summary>Parses the first JSON object in the text into an id and args. Null when there is none.</summary>
    public static (string Id, Dictionary<string, string> Args)? Parse(string text)
    {
        var start = text.IndexOf('{', StringComparison.Ordinal);
        if (start < 0)
        {
            return null;
        }

        for (var end = text.LastIndexOf('}'); end > start; end = text.LastIndexOf('}', end - 1))
        {
            try
            {
                using var doc = JsonDocument.Parse(text[start..(end + 1)]);
                var root = doc.RootElement;
                if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("id", out var id) || id.ValueKind != JsonValueKind.String)
                {
                    return null;
                }

                var args = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                if (root.TryGetProperty("args", out var a) && a.ValueKind == JsonValueKind.Object)
                {
                    foreach (var p in a.EnumerateObject())
                    {
                        args[p.Name] = p.Value.ValueKind == JsonValueKind.String ? p.Value.GetString()! : p.Value.GetRawText();
                    }
                }

                return (id.GetString()!, args);
            }
            catch (JsonException)
            {
            }
        }

        return null;
    }
}
