using System.Reflection;
using XTerminal.Extensibility;

namespace XTerminal.Core;

/// <summary>A command as the registry knows it: read from its attributes (architecture §3.1).</summary>
public sealed record CommandDescriptor(string Id, string Word, string? Kind, string Summary, Safety Safety, Type CommandType);

/// <summary>Reads command descriptors from attributed classes. Reflection in v1 (AQ-03).</summary>
public sealed class CommandRegistry
{
    private readonly Dictionary<string, CommandDescriptor> _byId = new(StringComparer.Ordinal);

    /// <summary>All registered commands.</summary>
    public IReadOnlyCollection<CommandDescriptor> Commands => _byId.Values;

    /// <summary>Registers every <see cref="ICommand"/> with a <see cref="CommandAttribute"/> in an assembly.</summary>
    public void AddAssembly(Assembly assembly)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        foreach (Type type in assembly.GetTypes())
        {
            if (type.GetCustomAttribute<CommandAttribute>() is { } attribute && typeof(ICommand).IsAssignableFrom(type))
            {
                Add(new CommandDescriptor(attribute.Id, attribute.Word, attribute.Kind, attribute.Summary, attribute.Safety, type));
            }
        }
    }

    /// <summary>Registers one descriptor. Ids must be unique.</summary>
    public void Add(CommandDescriptor descriptor)
    {
        ArgumentNullException.ThrowIfNull(descriptor);
        if (!_byId.TryAdd(descriptor.Id, descriptor))
        {
            throw new InvalidOperationException($"A command with id '{descriptor.Id}' is already registered.");
        }
    }

    /// <summary>Finds a command by its stable id.</summary>
    public CommandDescriptor? Find(string id) => _byId.GetValueOrDefault(id);
}
