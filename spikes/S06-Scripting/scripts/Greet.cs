// Spike S-06 sample script: an ordinary .cs file with a command class (architecture §9.3).
// Uses LINQ, records, string interpolation, async and regular expressions, so the reference set must be complete.
using System.Text.RegularExpressions;
using XTerminal.Spikes.S06.Contracts;

namespace Scripts;

public sealed record Token(string Text, int Length);

public sealed class Greet : IScriptCommand
{
    // VERSION_MARKER (the spike rewrites this comment to make each warm compile a new version)
    public string Word => "Greet";

    public async Task<IReadOnlyList<string>> RunAsync(ScriptContext context, CancellationToken cancellationToken)
    {
        await Task.Yield();
        var words = Regex.Matches("hello from a script command in a collectible load context", @"\w+")
            .Select(m => new Token(m.Value, m.Value.Length))
            .OrderByDescending(w => w.Length)
            .ThenBy(w => w.Text, StringComparer.Ordinal)
            .Take(3)
            .Select(w => $"{w.Text} ({w.Length})")
            .ToList();
        words.Insert(0, $"Here is {context.Here}");
        return words;
    }
}
