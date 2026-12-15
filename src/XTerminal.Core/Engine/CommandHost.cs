using System.Reflection;
using XTerminal.Core.Language;
using XTerminal.Extensibility;

namespace XTerminal.Core.Engine;

/// <summary>The embeddable core (architecture §2.4): the registry and Vocabulary built from modules, the language,
/// the runner and the undo journal. The App builds one; tests and benchmarks build their own.</summary>
public sealed class CommandHost
{
    internal CommandHost(CommandRegistry registry, IVocabulary vocabulary, IFileQueries files, string home,
        IReadOnlyDictionary<string, string> environment, ISafetyPolicy policy)
    {
        Registry = registry;
        Vocabulary = vocabulary;
        Files = files;
        Home = home;
        Environment = environment;
        CommandRunner = new CommandRunner(policy, files, Journal, home);
    }

    /// <summary>The commands.</summary>
    public CommandRegistry Registry { get; }

    /// <summary>The Vocabulary: the modules' default words and spelling packs.</summary>
    public IVocabulary Vocabulary { get; }

    /// <summary>The command language.</summary>
    public ICommandLanguage Language { get; } = new CommandLanguage();

    /// <summary>The runner.</summary>
    public ICommandRunner Runner => CommandRunner;

    /// <summary>The app-wide undo journal.</summary>
    public UndoJournal Journal { get; } = new();

    /// <summary>The file system queries commands use.</summary>
    public IFileQueries Files { get; }

    /// <summary>The user's home folder.</summary>
    public string Home { get; }

    /// <summary>The environment new sessions start with.</summary>
    public IReadOnlyDictionary<string, string> Environment { get; }

    internal CommandRunner CommandRunner { get; }

    /// <summary>Starts building a host.</summary>
    public static CommandHostBuilder CreateBuilder() => new();

    /// <summary>Creates a session. Listing Here starts at once; <see cref="ISession.Ready"/> completes when it lands.</summary>
    /// <param name="name">The Console's name.</param>
    /// <param name="here">The first Here, an absolute Windows path.</param>
    public ISession CreateSession(string name, string here)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        ArgumentException.ThrowIfNullOrEmpty(here);
        if (!WindowsPath.IsAbsolute(here) && !(here.Length == 2 && here[1] == ':'))
        {
            throw new ArgumentException($"Here must be an absolute path: {here}", nameof(here));
        }

        return new Session(this, name, WindowsPath.Full(here, "."));
    }
}

/// <summary>Builds a <see cref="CommandHost"/> (architecture §2.4).</summary>
public sealed class CommandHostBuilder
{
    private readonly List<(IModule Module, Provenance Provenance)> _modules = [];
    private IFileQueries? _files;
    private string? _home;
    private IReadOnlyDictionary<string, string> _environment = new Dictionary<string, string>();
    private ISafetyPolicy _policy = new SafetyPolicy();

    internal CommandHostBuilder()
    {
    }

    /// <summary>The file system queries. Default: <see cref="PhysicalFileQueries"/>.</summary>
    /// <param name="files">The queries.</param>
    public CommandHostBuilder UseFileQueries(IFileQueries files)
    {
        _files = files ?? throw new ArgumentNullException(nameof(files));
        return this;
    }

    /// <summary>The user's home folder. Default: the user profile folder.</summary>
    /// <param name="home">An absolute Windows path.</param>
    public CommandHostBuilder UseHome(string home)
    {
        ArgumentException.ThrowIfNullOrEmpty(home);
        _home = home;
        return this;
    }

    /// <summary>The environment sessions start with. Default: empty.</summary>
    /// <param name="environment">The variables.</param>
    public CommandHostBuilder UseEnvironment(IReadOnlyDictionary<string, string> environment)
    {
        _environment = environment ?? throw new ArgumentNullException(nameof(environment));
        return this;
    }

    /// <summary>The safety policy. Default: <see cref="SafetyPolicy"/>.</summary>
    /// <param name="policy">The policy.</param>
    public CommandHostBuilder UsePolicy(ISafetyPolicy policy)
    {
        _policy = policy ?? throw new ArgumentNullException(nameof(policy));
        return this;
    }

    /// <summary>Adds a module.</summary>
    /// <param name="module">The module.</param>
    /// <param name="provenance">Where its commands come from (§3.4): the loader says, never the module.</param>
    public CommandHostBuilder AddModule(IModule module, Provenance provenance = Provenance.BuiltIn)
    {
        ArgumentNullException.ThrowIfNull(module);
        if (_modules.Any(m => string.Equals(m.Module.Info.Id, module.Info.Id, StringComparison.Ordinal)))
        {
            throw new InvalidOperationException($"A module with id '{module.Info.Id}' is already added.");
        }

        _modules.Add((module, provenance));
        return this;
    }

    /// <summary>Builds the host: the registry from the modules' commands, the Vocabulary from their spelling packs.</summary>
    /// <exception cref="VocabularyException">A spelling pack breaks a Vocabulary rule.</exception>
    public CommandHost Build()
    {
        var registry = new CommandRegistry();
        var builtInPacks = new List<string>();
        var pluginPacks = new List<string>();
        foreach ((IModule module, Provenance provenance) in _modules)
        {
            var builder = new ModuleBuilder(module);
            module.Register(builder);
            foreach (Type type in builder.CommandTypes)
            {
                registry.Add(CommandDescriptor.FromType(type) with { Provenance = provenance, Module = module.Info });
            }

            (provenance is Provenance.Core or Provenance.BuiltIn ? builtInPacks : pluginPacks).AddRange(builder.Packs);
        }

        IVocabulary vocabulary = VocabularySnapshot.Build(registry, builtInPacks, pluginPacks, userLayer: null);
        var environment = new Dictionary<string, string>(_environment, StringComparer.OrdinalIgnoreCase);
        string home = _home ?? System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile);
        return new CommandHost(registry, vocabulary, _files ?? new PhysicalFileQueries(), WindowsPath.Full(home, "."),
            environment.AsReadOnly(), _policy);
    }

    private sealed class ModuleBuilder(IModule module) : IModuleBuilder
    {
        public List<Type> CommandTypes { get; } = [];

        public List<string> Packs { get; } = [];

        public IModuleBuilder AddCommands(Assembly assembly)
        {
            ArgumentNullException.ThrowIfNull(assembly);
            CommandTypes.AddRange(assembly.GetTypes().Where(t => t.GetCustomAttribute<CommandAttribute>() is not null && typeof(ICommand).IsAssignableFrom(t)));
            return this;
        }

        public IModuleBuilder AddCommands(params Type[] commandTypes)
        {
            ArgumentNullException.ThrowIfNull(commandTypes);
            CommandTypes.AddRange(commandTypes);
            return this;
        }

        public IModuleBuilder AddAliases(string resourceName)
        {
            ArgumentException.ThrowIfNullOrEmpty(resourceName);
            Assembly assembly = module.GetType().Assembly;
            using Stream stream = assembly.GetManifestResourceStream(resourceName)
                ?? throw new InvalidOperationException($"Module '{module.Info.Id}': no resource '{resourceName}' in {assembly.GetName().Name}.");
            using var reader = new StreamReader(stream);
            Packs.Add(reader.ReadToEnd());
            return this;
        }
    }
}
