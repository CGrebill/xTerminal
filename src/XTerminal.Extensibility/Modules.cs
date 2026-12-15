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

    /// <summary>Describes an item type (architecture §3.10): its noun, the columns views and queries show, and its
    /// default action. Minimal for now; JSON, the primary column and the icon come later.</summary>
    /// <param name="id">The type's stable id, <c>xt.&lt;module&gt;.&lt;noun&gt;</c> (<c>xt.files.entry</c>).</param>
    /// <param name="describe">Describes the type.</param>
    /// <typeparam name="T">The item type.</typeparam>
    IModuleBuilder AddItemType<T>(string id, Action<IItemTypeBuilder<T>> describe)
        where T : IResultItem;
}

/// <summary>How a column's values are shown and read back in filters (architecture §3.10).</summary>
public enum ColumnFormat
{
    /// <summary>From the value's type.</summary>
    Auto,

    /// <summary>A size in bytes, shown in KB, MB and GB, counted in 1,024s; filters take the same units.</summary>
    Bytes,
}

/// <summary>Describes an item type for <see cref="IModuleBuilder.AddItemType"/> (architecture §3.10). Preview API
/// (D-032, AQ-34).</summary>
/// <typeparam name="T">The item type.</typeparam>
public interface IItemTypeBuilder<T>
    where T : IResultItem
{
    /// <summary>The noun the user reads for one item (<c>File</c>): the palette now, <c>Last</c> and selection later.</summary>
    /// <param name="noun">The noun.</param>
    IItemTypeBuilder<T> Noun(string noun);

    /// <summary>Adds a column: tables show it, sorts and filters read it.</summary>
    /// <param name="name">The column's name (<c>Size</c>).</param>
    /// <param name="value">Reads the column's value from an item.</param>
    /// <param name="format">How the value is shown.</param>
    /// <typeparam name="TValue">The value's type: text, a number, a time, a Boolean or an enum.</typeparam>
    IItemTypeBuilder<T> Column<TValue>(string name, Func<T, TValue> value, ColumnFormat format = ColumnFormat.Auto);

    /// <summary>The command an item runs on double-click, Enter or a link's Ctrl+click. Its subject (argument 0) takes
    /// the item's <see cref="IHasPath.Path"/>.</summary>
    /// <param name="commandId">The command's id (<c>files.open</c>).</param>
    IItemTypeBuilder<T> DefaultAction(string commandId);
}
