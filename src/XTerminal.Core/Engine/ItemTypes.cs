using System.Collections.Concurrent;
using System.Reflection;
using System.Text.RegularExpressions;
using XTerminal.Extensibility;

namespace XTerminal.Core.Engine;

/// <summary>What kind of values a column holds; it decides the filter operators (OP-01) and how values sort.</summary>
public enum ColumnKind
{
    /// <summary>Strings.</summary>
    Text,

    /// <summary>Integers and floating numbers.</summary>
    Number,

    /// <summary><see cref="DateTimeOffset"/> and <see cref="DateTime"/>.</summary>
    Time,

    /// <summary><see cref="bool"/>.</summary>
    Boolean,

    /// <summary>Enums.</summary>
    Choice,
}

/// <summary>One column of an item type (architecture §3.10, §6.2): views show it, and queries sort and filter by it.</summary>
/// <param name="Name">The column's name (<c>Size</c>).</param>
/// <param name="Kind">What kind of values it holds.</param>
/// <param name="Format">How the values are shown.</param>
/// <param name="Value">Reads the value from an item of the type.</param>
public sealed record ItemColumn(string Name, ColumnKind Kind, ColumnFormat Format, Func<object, object?> Value)
{
    /// <summary>The kind of a value type, or null when columns can't hold it.</summary>
    /// <param name="type">The value's type; a nullable type counts as its underlying type.</param>
    public static ColumnKind? KindOf(Type type)
    {
        ArgumentNullException.ThrowIfNull(type);
        type = Nullable.GetUnderlyingType(type) ?? type;
        return type switch
        {
            _ when type == typeof(string) => ColumnKind.Text,
            _ when type == typeof(bool) => ColumnKind.Boolean,
            _ when type == typeof(DateTimeOffset) || type == typeof(DateTime) => ColumnKind.Time,
            _ when type.IsEnum => ColumnKind.Choice,
            _ when type == typeof(int) || type == typeof(long) || type == typeof(short) || type == typeof(byte) || type == typeof(uint)
                || type == typeof(ulong) || type == typeof(ushort) || type == typeof(sbyte) || type == typeof(double) || type == typeof(float)
                || type == typeof(decimal) => ColumnKind.Number,
            _ => null,
        };
    }
}

/// <summary>An item type as modules describe it (architecture §3.10), or as it is read from its schema.</summary>
/// <param name="Id">The stable id (<c>xt.files.entry</c>); for a type read from its schema, its full name.</param>
/// <param name="Type">The item's CLR type.</param>
/// <param name="Noun">The noun for one item (<c>File</c>).</param>
/// <param name="Columns">The columns, in order.</param>
/// <param name="DefaultAction">The id of the command its default action runs, or null.</param>
/// <param name="Module">The module that registered it; null for a type read from its schema.</param>
public sealed record ItemTypeDescriptor(string Id, Type Type, string Noun, IReadOnlyList<ItemColumn> Columns, string? DefaultAction,
    ModuleInfo? Module);

/// <summary>The item types the modules registered (architecture §3.10, §6.2). Unregistered types get columns from their
/// schema. Thread-safe once built.</summary>
public sealed partial class ItemTypeRegistry
{
    private readonly Dictionary<Type, ItemTypeDescriptor> _registered = [];
    private readonly Dictionary<string, ItemTypeDescriptor> _byId = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<Type, ItemTypeDescriptor> _schemas = new();

    /// <summary>The registered types, in registration order.</summary>
    public IReadOnlyList<ItemTypeDescriptor> Registered { get; private set; } = [];

    /// <summary>The registered descriptor of a type, or one read from its schema (§6.2): its public readable properties of
    /// the column kinds, in declaration order, without <c>Key</c>; no default action; the type name as its noun.</summary>
    /// <param name="type">The item's type.</param>
    public ItemTypeDescriptor For(Type type)
    {
        ArgumentNullException.ThrowIfNull(type);
        return _registered.TryGetValue(type, out ItemTypeDescriptor? registered) ? registered : _schemas.GetOrAdd(type, FromSchema);
    }

    /// <summary>The registered descriptor with this id, or null.</summary>
    /// <param name="id">The type's id.</param>
    public ItemTypeDescriptor? Find(string id) => _byId.GetValueOrDefault(id);

    /// <summary>Adds a registered type, checking its id and that the type isn't registered yet.</summary>
    internal void Add(ItemTypeDescriptor descriptor)
    {
        if (!IdShape().IsMatch(descriptor.Id))
        {
            throw new InvalidOperationException($"Item type id '{descriptor.Id}' must look like xt.<module>.<noun> or xt.<noun>.");
        }

        if (_byId.ContainsKey(descriptor.Id))
        {
            throw new InvalidOperationException($"An item type with id '{descriptor.Id}' is already registered.");
        }

        if (_registered.TryGetValue(descriptor.Type, out ItemTypeDescriptor? other))
        {
            throw new InvalidOperationException($"{descriptor.Type.Name} is already registered as '{other.Id}'.");
        }

        _byId.Add(descriptor.Id, descriptor);
        _registered.Add(descriptor.Type, descriptor);
        Registered = [.. Registered, descriptor];
    }

    /// <summary>Checks every default action once all modules are registered: it names a command whose subject
    /// (argument 0) is a path.</summary>
    internal void Validate(CommandRegistry commands)
    {
        foreach (ItemTypeDescriptor type in Registered)
        {
            if (type.DefaultAction is not { } id)
            {
                continue;
            }

            CommandDescriptor command = commands.Find(id)
                ?? throw new InvalidOperationException($"Item type '{type.Id}': its default action '{id}' isn't a registered command.");
            ParameterDescriptor? subject = command.Parameters.FirstOrDefault(p => p.Position == 0);
            if (subject is null || !(subject.ValueType == typeof(FilePath) || subject.ValueType == typeof(FolderPath)
                || subject.ValueType == typeof(FileOrFolder)))
            {
                throw new InvalidOperationException($"Item type '{type.Id}': the subject of '{id}' must take a file or folder path.");
            }
        }
    }

    private static ItemTypeDescriptor FromSchema(Type type)
    {
        ItemColumn[] columns = [.. type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.CanRead && p.GetIndexParameters().Length == 0 && p.Name != nameof(IResultItem.Key) && ItemColumn.KindOf(p.PropertyType) is not null)
            .OrderBy(p => p.MetadataToken)
            .Select(p => new ItemColumn(p.Name, ItemColumn.KindOf(p.PropertyType)!.Value, ColumnFormat.Auto, item => p.GetValue(item)))];
        return new ItemTypeDescriptor(type.FullName ?? type.Name, type, type.Name, columns, DefaultAction: null, Module: null);
    }

    [GeneratedRegex("^xt\\.([a-z]+\\.)?[a-z]+(-[a-z]+)*$")]
    private static partial Regex IdShape();
}

/// <summary>Builds one item type's descriptor for <see cref="IModuleBuilder.AddItemType"/>.</summary>
internal sealed class ItemTypeBuilder<T>(string id, ModuleInfo module) : IItemTypeBuilder<T>
    where T : IResultItem
{
    private readonly List<ItemColumn> _columns = [];
    private string _noun = typeof(T).Name;
    private string? _defaultAction;

    public IItemTypeBuilder<T> Noun(string noun)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(noun);
        _noun = noun;
        return this;
    }

    public IItemTypeBuilder<T> Column<TValue>(string name, Func<T, TValue> value, ColumnFormat format = ColumnFormat.Auto)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(value);
        ColumnKind kind = ItemColumn.KindOf(typeof(TValue))
            ?? throw new ArgumentException($"Item type '{id}': column {name} has a {typeof(TValue).Name}, which columns can't hold.", nameof(value));
        if (_columns.Any(c => string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase)))
        {
            throw new ArgumentException($"Item type '{id}' already has a column {name}.", nameof(name));
        }

        _columns.Add(new ItemColumn(name, kind, format, item => value((T)item)));
        return this;
    }

    public IItemTypeBuilder<T> DefaultAction(string commandId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(commandId);
        _defaultAction = commandId;
        return this;
    }

    public ItemTypeDescriptor Build() => new(id, typeof(T), _noun, [.. _columns], _defaultAction, module);
}
