using XTerminal.Extensibility;

namespace XTerminal.Modules.Core;

/// <summary>The core module (architecture §2.2): navigation, undo and checkpoints, and later the session's other core commands.</summary>
public sealed class CoreModule : IModule
{
    /// <inheritdoc/>
    public ModuleInfo Info { get; } = new("core", ModuleVersion.Current);

    /// <inheritdoc/>
    public void Register(IModuleBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.AddCommands(typeof(Navigate), typeof(Undo), typeof(ShowHistory), typeof(CreateCheckpoint), typeof(UndoCheckpoint))
            .AddAliases("core.teaching.jsonc");
    }
}
