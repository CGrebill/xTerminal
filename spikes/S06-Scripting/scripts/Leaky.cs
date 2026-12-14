// Spike S-06 sample script: hands the host a callback the host keeps, so its load context can't unload
// until the host drops it. Shows how an unload fails and how the weak-reference check finds it.
using XTerminal.Spikes.S06.Contracts;

namespace Scripts;

public sealed class Leaky : IScriptCommand
{
    public string Word => "Leaky";

    public Task<IReadOnlyList<string>> RunAsync(ScriptContext context, CancellationToken cancellationToken)
    {
        ScriptContext.RegisterCallback(() => Console.WriteLine(Word));
        return Task.FromResult<IReadOnlyList<string>>(["registered a callback"]);
    }
}
