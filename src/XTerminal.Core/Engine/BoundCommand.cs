using System.Reflection;
using XTerminal.Core.Language;
using XTerminal.Extensibility;

namespace XTerminal.Core.Engine;

/// <summary>A command bound to concrete values, ready to run (architecture §1.2, §4.10). Here and the environment
/// are frozen at bind (§5.3); a <c>Navigate</c> that runs meanwhile doesn't change them.</summary>
public sealed class BoundCommand
{
    private readonly IReadOnlyDictionary<ParameterDescriptor, object> _values;

    internal BoundCommand(CommandDescriptor descriptor, CommandForm unbound, CommandForm bound, string here,
        IReadOnlyDictionary<string, string> environment, Safety effectiveSafety, IReadOnlyDictionary<ParameterDescriptor, object> values)
    {
        Descriptor = descriptor;
        Unbound = unbound;
        Bound = bound;
        Here = here;
        Environment = environment;
        EffectiveSafety = effectiveSafety;
        _values = values;
    }

    /// <summary>The command.</summary>
    public CommandDescriptor Descriptor { get; }

    /// <summary>The values as written (<c>src</c>, <c>Home\x</c>). History stores it (§4.10).</summary>
    public CommandForm Unbound { get; }

    /// <summary>The resolved values (<c>C:\src\app\src</c>). The undo journal and <c>Run #n</c> use it (§4.10).</summary>
    public CommandForm Bound { get; }

    /// <summary>Here at bind time, an absolute Windows path.</summary>
    public string Here { get; }

    /// <summary>The session's environment at bind time. Names compare case-insensitively.</summary>
    public IReadOnlyDictionary<string, string> Environment { get; }

    /// <summary>The declared safety, raised by options that raise it. The safety classifier arrives with file changes.</summary>
    public Safety EffectiveSafety { get; }

    /// <summary>Creates the command object and sets its properties to the resolved values.</summary>
    internal ICommand CreateInstance()
    {
        Type type = Descriptor.CommandType;
        var command = (ICommand)Activator.CreateInstance(type, nonPublic: true)!;
        foreach ((ParameterDescriptor parameter, object value) in _values)
        {
            PropertyInfo property = type.GetProperty(parameter.Name, BindingFlags.Public | BindingFlags.Instance)
                ?? throw new InvalidOperationException($"{type.Name} has no property {parameter.Name}.");
            property.SetValue(command, Convert(parameter, value));
        }

        return command;
    }

    private static object Convert(ParameterDescriptor parameter, object value)
    {
        switch (value)
        {
            case List<string> raw:
                return raw.ToArray();
            case List<object> list:
                var array = Array.CreateInstance(parameter.ValueType, list.Count);
                for (int i = 0; i < list.Count; i++)
                {
                    array.SetValue(list[i], i);
                }

                return array;
            default:
                return value;
        }
    }
}
