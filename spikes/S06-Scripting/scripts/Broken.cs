// Spike S-06 sample script with a compile error, to time a failing compile and show its diagnostics.
using XTerminal.Spikes.S06.Contracts;

namespace Scripts;

public sealed class Broken : IScriptCommand
{
    public string Word => "Broken";

    public Task<IReadOnlyList<string>> RunAsync(ScriptContext context, CancellationToken cancellationToken)
    {
        int count = "not a number";
        return Task.FromResult<IReadOnlyList<string>>([count.ToString()]);
    }
}
