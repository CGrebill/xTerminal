using XTerminal.Extensibility;

namespace XTerminal.Modules.Files;

/// <summary>The files module (architecture §2.2): listing now; finding, viewing and changing files later.</summary>
public sealed class FilesModule : IModule
{
    /// <inheritdoc/>
    public ModuleInfo Info { get; } = new("files", ModuleVersion.Current);

    /// <inheritdoc/>
    public void Register(IModuleBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.AddCommands(typeof(List)).AddAliases("files.teaching.jsonc");
    }
}
