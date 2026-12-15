using XTerminal.Extensibility;

namespace XTerminal.Modules.Files;

/// <summary>The files module (architecture §2.2): listing and changing files; finding and viewing them later.</summary>
public sealed class FilesModule : IModule
{
    /// <inheritdoc/>
    public ModuleInfo Info { get; } = new("files", ModuleVersion.Current);

    /// <inheritdoc/>
    public void Register(IModuleBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.AddCommands(typeof(List), typeof(Copy), typeof(Move), typeof(Rename), typeof(Delete), typeof(CreateFolder))
            .AddAliases("files.teaching.jsonc");
    }
}
