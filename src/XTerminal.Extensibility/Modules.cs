using System.Reflection;

namespace XTerminal.Extensibility;

/// <summary>A module's identity (architecture §9.2).</summary>
/// <param name="Id">The module id, the first part of its command ids (<c>files</c> in <c>files.list</c>).</param>
/// <param name="Version">The module's version.</param>
public sealed record ModuleInfo(string Id, string Version);

/// <summary>A module: a set of commands and what goes with them (architecture §9.2). Built-in modules and plugins
/// use the same contract. Preview API (D-032, AQ-34).</summary>
public interface IModule
{
    /// <summary>The module's identity.</summary>
    ModuleInfo Info { get; }

    /// <summary>Registers the module's contributions.</summary>
    /// <param name="builder">The builder.</param>
    void Register(IModuleBuilder builder);
}

/// <summary>What a module registers (architecture §9.2). More members arrive with the milestones that need them.
/// Preview API (D-032, AQ-34).</summary>
public interface IModuleBuilder
{
    /// <summary>Registers every command class in an assembly: one module per assembly, as plugins are.</summary>
    /// <param name="assembly">The assembly to scan.</param>
    IModuleBuilder AddCommands(Assembly assembly);

    /// <summary>Registers the given command classes, for modules that share an assembly (D-089 item 6).</summary>
    /// <param name="commandTypes">The command classes.</param>
    IModuleBuilder AddCommands(params Type[] commandTypes);

    /// <summary>Registers a spelling pack (§4.5), JSON with comments embedded in the module's assembly.</summary>
    /// <param name="resourceName">The manifest resource name.</param>
    IModuleBuilder AddAliases(string resourceName);
}
