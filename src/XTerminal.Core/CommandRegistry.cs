using System.Reflection;
using System.Runtime.CompilerServices;
using XTerminal.Core.Language;
using XTerminal.Extensibility;

namespace XTerminal.Core;

/// <summary>A command as the registry knows it: read from its attributes (architecture §3.1).</summary>
/// <param name="Id">The stable id.</param>
/// <param name="Word">The default command word.</param>
/// <param name="Kind">The default kind word, if any.</param>
/// <param name="Summary">The one-line summary.</param>
/// <param name="Safety">The declared safety.</param>
/// <param name="CommandType">The command class.</param>
public sealed record CommandDescriptor(string Id, string Word, string? Kind, string Summary, Safety Safety, Type CommandType)
{
    /// <summary>True when the kind word may be left out (only for the sides of a recorded tie, §3.4).</summary>
    public bool KindOptional { get; init; }

    /// <summary>Whether the block offers Undo (D-050).</summary>
    public Reversible Reversible { get; init; } = Reversible.Never;

    /// <summary>True for commands only the user may run (§3.4).</summary>
    public bool UserOnly { get; init; }

    /// <summary>The parameters, in declaration order.</summary>
    public IReadOnlyList<ParameterDescriptor> Parameters { get; init; } = [];

    /// <summary>What the command does besides its safety level (§3.4).</summary>
    public Traits Traits { get; init; }

    /// <summary>The <c>[Example]</c> lines, in declaration order (D-061, XT0107).</summary>
    public IReadOnlyList<ExampleDescriptor> Examples { get; init; } = [];

    /// <summary>Where the command comes from. Set by the host that registers it, never by the command (§3.4).</summary>
    public Provenance Provenance { get; init; } = Provenance.BuiltIn;

    /// <summary>The module that registered the command, or null when it was added on its own. Errors name it.</summary>
    public ModuleInfo? Module { get; init; }

    /// <summary>Reads a descriptor from a class with a <see cref="CommandAttribute"/>.</summary>
    /// <param name="commandType">The command class.</param>
    public static CommandDescriptor FromType(Type commandType)
    {
        ArgumentNullException.ThrowIfNull(commandType);
        CommandAttribute attribute = commandType.GetCustomAttribute<CommandAttribute>()
            ?? throw new ArgumentException($"{commandType.Name} has no [Command] attribute.", nameof(commandType));
        if (!typeof(ICommand).IsAssignableFrom(commandType))
        {
            throw new ArgumentException($"{commandType.Name} doesn't implement ICommand.", nameof(commandType));
        }

        ParameterDescriptor[] parameters = [.. commandType
            .GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .OrderBy(property => property.MetadataToken)
            .Select(ParameterDescriptor.FromProperty)
            .OfType<ParameterDescriptor>()];

        return new CommandDescriptor(attribute.Id, attribute.Word, attribute.Kind, attribute.Summary, attribute.Safety, commandType)
        {
            KindOptional = attribute.KindOptional,
            Reversible = attribute.Reversible,
            UserOnly = attribute.UserOnly,
            Parameters = parameters,
            Traits = attribute.Traits,
            Examples = [.. commandType.GetCustomAttributes<ExampleAttribute>(inherit: false)
                .Select(example => new ExampleDescriptor(example.Text, example.Description))],
        };
    }
}

/// <summary>An example line of a command, read from its <see cref="ExampleAttribute"/> (§3.4, D-061).</summary>
/// <param name="Text">The line, in default words.</param>
/// <param name="Description">What the line does.</param>
public sealed record ExampleDescriptor(string Text, string Description);

/// <summary>One parameter of a command (architecture §3.3).</summary>
public sealed record ParameterDescriptor
{
    /// <summary>The C# property name; also the option word and the key in id forms (§4.10).</summary>
    public required string Name { get; init; }

    /// <summary>The value type, or the element type of a collection; <see cref="bool"/> for flags and keywords.</summary>
    public required Type ValueType { get; init; }

    /// <summary>True for <c>IReadOnlyList&lt;T&gt;</c> parameters, which take several values.</summary>
    public bool IsList { get; init; }

    /// <summary>True for C# <c>required</c> properties.</summary>
    public bool IsRequired { get; init; }

    /// <summary>The position of a positional argument, or null.</summary>
    public int? Position { get; init; }

    /// <summary>The role that marks the value, or null.</summary>
    public Role? Role { get; init; }

    /// <summary>True for option words.</summary>
    public bool IsOption { get; init; }

    /// <summary>The keyword's words, empty when the parameter isn't a keyword.</summary>
    public IReadOnlyList<string> Keywords { get; init; } = [];

    /// <summary>True for the raw argument list of <c>Run &lt;program&gt;</c>.</summary>
    public bool IsRawTail { get; init; }

    /// <summary>True when a definite "doesn't exist" makes the line not runnable.</summary>
    public bool MustExist { get; init; }

    /// <summary>True for a path parameter whose files and folders the command recycles: the safety classifier checks
    /// them (§3.4, §3.6).</summary>
    public bool Recycles { get; init; }

    /// <summary>The command's safety when this option is set (ReadOnly: no change).</summary>
    public Safety RaisesTo { get; init; } = Safety.ReadOnly;

    /// <summary>The one-line summary.</summary>
    public string? Summary { get; init; }

    /// <summary>True for keyword parameters.</summary>
    public bool IsKeyword => Keywords.Count > 0;

    /// <summary>True for options and keywords, which go into an id form's <c>options</c>; false for arguments.</summary>
    public bool IsOptionLike => IsOption || IsKeyword;

    /// <summary>True for options that take no value.</summary>
    public bool IsFlag => IsOption && ValueType == typeof(bool);

    internal ValueTypeInfo? Values { get; init; }

    internal static ParameterDescriptor? FromProperty(PropertyInfo property)
    {
        ArgumentAttribute? argument = property.GetCustomAttribute<ArgumentAttribute>();
        RoleAttribute? role = property.GetCustomAttribute<RoleAttribute>();
        OptionAttribute? option = property.GetCustomAttribute<OptionAttribute>();
        KeywordAttribute? keyword = property.GetCustomAttribute<KeywordAttribute>();
        RawTailAttribute? rawTail = property.GetCustomAttribute<RawTailAttribute>();
        if (argument is null && role is null && option is null && keyword is null && rawTail is null)
        {
            return null;
        }

        Type type = property.PropertyType;
        bool isList = type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IReadOnlyList<>);
        Type valueType = isList ? type.GenericTypeArguments[0] : type;
        ValueTypeInfo? values = null;
        if (valueType != typeof(bool) && rawTail is null)
        {
            values = ValueTypeInfo.For(valueType)
                ?? throw new InvalidOperationException($"{property.DeclaringType?.Name}.{property.Name}: {valueType.Name} isn't a value type.");
        }

        return new ParameterDescriptor
        {
            Name = property.Name,
            ValueType = valueType,
            IsList = isList,
            IsRequired = property.IsDefined(typeof(RequiredMemberAttribute)),
            Position = argument?.Position,
            Role = role?.Role,
            IsOption = option is not null,
            Keywords = keyword?.Words ?? [],
            IsRawTail = rawTail is not null,
            MustExist = property.IsDefined(typeof(MustExistAttribute)),
            Recycles = property.IsDefined(typeof(RecyclesAttribute)),
            RaisesTo = option?.Safety ?? Safety.ReadOnly,
            Summary = argument?.Summary ?? role?.Summary ?? option?.Summary ?? keyword?.Summary ?? rawTail?.Summary,
            Values = values,
        };
    }
}

/// <summary>Reads command descriptors from attributed classes. Reflection in v1 (AQ-03).</summary>
public sealed class CommandRegistry
{
    private readonly Dictionary<string, CommandDescriptor> _byId = new(StringComparer.Ordinal);
    private readonly List<CommandDescriptor> _commands = [];

    /// <summary>All registered commands, in registration order.</summary>
    public IReadOnlyCollection<CommandDescriptor> Commands => _commands;

    /// <summary>Registers every <see cref="ICommand"/> with a <see cref="CommandAttribute"/> in an assembly.</summary>
    /// <param name="assembly">The assembly to scan.</param>
    public void AddAssembly(Assembly assembly)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        foreach (Type type in assembly.GetTypes())
        {
            if (type.GetCustomAttribute<CommandAttribute>() is not null && typeof(ICommand).IsAssignableFrom(type))
            {
                Add(CommandDescriptor.FromType(type));
            }
        }
    }

    /// <summary>Registers one attributed command class.</summary>
    /// <param name="commandType">The command class.</param>
    public void Add(Type commandType) => Add(CommandDescriptor.FromType(commandType));

    /// <summary>Registers one attributed command class with the provenance its loader gives it (§3.4).</summary>
    /// <param name="commandType">The command class.</param>
    /// <param name="provenance">Where the command comes from.</param>
    public void Add(Type commandType, Provenance provenance) => Add(CommandDescriptor.FromType(commandType) with { Provenance = provenance });

    /// <summary>Registers one descriptor. Ids must be unique.</summary>
    /// <param name="descriptor">The descriptor.</param>
    public void Add(CommandDescriptor descriptor)
    {
        ArgumentNullException.ThrowIfNull(descriptor);
        if (!_byId.TryAdd(descriptor.Id, descriptor))
        {
            throw new InvalidOperationException($"A command with id '{descriptor.Id}' is already registered.");
        }

        _commands.Add(descriptor);
    }

    /// <summary>Finds a command by its stable id.</summary>
    /// <param name="id">The id.</param>
    public CommandDescriptor? Find(string id) => _byId.GetValueOrDefault(id);
}
