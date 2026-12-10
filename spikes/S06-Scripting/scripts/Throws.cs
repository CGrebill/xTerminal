// Spike S-06 sample script: throws, so the spike can check that the stack trace shows this file and line.
using XTerminal.Spikes.S06.Contracts;

namespace Scripts;

public sealed class Throws : IScriptCommand
{
    public string Word => "Throws";

    public Task<IReadOnlyList<string>> RunAsync(ScriptContext context, CancellationToken cancellationToken)
    {
        throw new InvalidOperationException("Thrown on purpose by Throws.cs");
    }
}
