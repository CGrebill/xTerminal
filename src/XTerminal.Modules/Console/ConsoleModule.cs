using XTerminal.Extensibility;

namespace XTerminal.Modules.Console;

/// <summary>The console module (architecture §2.2): commands on the Console's blocks. The App registers it with
/// <see cref="Provenance.Core"/>, so its commands get <see cref="CommandContext.Blocks"/>.</summary>
public sealed class ConsoleModule : IModule
{
    /// <inheritdoc/>
    public ModuleInfo Info { get; } = new("console", ModuleVersion.Current);

    /// <inheritdoc/>
    public void Register(IModuleBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.AddCommands(typeof(StopBlock));
    }
}
