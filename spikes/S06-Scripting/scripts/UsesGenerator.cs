// Spike S-06 sample script that needs a source generator ([GeneratedRegex]). A plain compilation doesn't
// run generators, so the spike records whether this compiles.
using System.Text.RegularExpressions;
using XTerminal.Spikes.S06.Contracts;

namespace Scripts;

public sealed partial class UsesGenerator : IScriptCommand
{
    public string Word => "UsesGenerator";

    public Task<IReadOnlyList<string>> RunAsync(ScriptContext context, CancellationToken cancellationToken)
    {
        return Task.FromResult<IReadOnlyList<string>>([.. Digits().Matches("a1b22c333").Select(m => m.Value)]);
    }

    [GeneratedRegex(@"\d+")]
    private static partial Regex Digits();
}
