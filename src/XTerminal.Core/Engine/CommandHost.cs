using System.Reflection;
using XTerminal.Core.Content;
using XTerminal.Core.Data;
using XTerminal.Core.Language;
using XTerminal.Core.Processes;
using XTerminal.Extensibility;

namespace XTerminal.Core.Engine;

/// <summary>The embeddable core (architecture §2.4): the registry and Vocabulary built from modules, the language,
/// the runner and the undo journal. The App builds one; tests and benchmarks build their own. Disposing it closes
/// the journal file.</summary>
public sealed class CommandHost : IDisposable
{
    internal CommandHost(CommandRegistry registry, IVocabulary vocabulary, FileServices files, string home,
        IReadOnlyDictionary<string, string> environment, ISafetyPolicy policy, ISafetyClassifier classifier, DataFolder? data,
        HostContent content, HostProcesses processes)
    {
        Registry = registry;
        Vocabulary = vocabulary;
        Files = files.Queries;
        Home = home;
        Environment = environment;
        Data = data;
        ItemTypes = content.ItemTypes;
        TextCodec = content.Text;
        Shell = content.Shell;
        KnownFolders = content.KnownFolders;
        Journal = new UndoJournal(data is null ? null : new JournalStore(data), files);
        Processes = new ProcessHost(processes.Launcher, processes.Settings, processes.Time, files.Queries, environment,
            new BuiltInProgramProfiles(), data);
        CommandRunner = new CommandRunner(policy, classifier, files.Queries, Journal, home, content.Text, content.Shell, Processes);
        Ready = AfterJournalAsync();
    }

    /// <summary>Completes when the journal is open and the programs on PATH are listed. Sessions don't wait for it.</summary>
    internal Task Ready { get; }

    /// <summary>The process services: the launcher, the program cache and resolver, the block cache (build plan 7.3).</summary>
    internal ProcessHost Processes { get; }

    /// <summary>The commands.</summary>
    public CommandRegistry Registry { get; }

    /// <summary>The Vocabulary: the modules' default words and spelling packs.</summary>
    public IVocabulary Vocabulary { get; }

    /// <summary>The command language.</summary>
    public ICommandLanguage Language { get; } = new CommandLanguage();

    /// <summary>The runner.</summary>
    public ICommandRunner Runner => CommandRunner;

    /// <summary>The app-wide undo journal: kept in the data folder when there is one, else in memory only.</summary>
    public UndoJournal Journal { get; }

    /// <summary>The data folder, or null when nothing is kept between runs.</summary>
    public DataFolder? Data { get; }

    /// <summary>The file system queries commands use.</summary>
    public IFileQueries Files { get; }

    /// <summary>The user's home folder.</summary>
    public string Home { get; }

    /// <summary>The environment new sessions start with.</summary>
    public IReadOnlyDictionary<string, string> Environment { get; }

    /// <summary>The item types the modules registered (§3.10), with schema columns for the rest.</summary>
    public ItemTypeRegistry ItemTypes { get; }

    /// <summary>The shared text codec commands get as <see cref="CommandContext.Text"/> (§7.7).</summary>
    public ITextFileCodec TextCodec { get; }

    /// <summary>Opens files in their default apps; commands get it as <see cref="CommandContext.Shell"/>.</summary>
    public IShellOpen Shell { get; }

    /// <summary>The known folders by special word (<c>Desktop</c>, <c>Downloads</c>), read once at <c>Build</c> (§4.2).
    /// A folder this PC doesn't have is left out.</summary>
    public IReadOnlyDictionary<string, string> KnownFolders { get; }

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

    /// <summary>Closes the journal file and deletes this run's block cache folder.</summary>
    public void Dispose()
    {
        Journal.Dispose();
        Processes.DeleteRunFolder();
    }

    /// <summary>Once the journal is open, its holder clears block cache folders a crashed run left (build plan 7.3).</summary>
    private async Task AfterJournalAsync()
    {
        try
        {
            await Journal.Ready.ConfigureAwait(false);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            return;
        }

        if (Journal.OwnsFile)
        {
            await Task.Run(Processes.DeleteCrashedRuns).ConfigureAwait(false);
        }
    }
}

/// <summary>Builds a <see cref="CommandHost"/> (architecture §2.4).</summary>
public sealed class CommandHostBuilder
{
    private readonly List<(IModule Module, Provenance Provenance)> _modules = [];
    private IFileQueries? _files;
    private IFileOperations? _operations;
    private IRecycleBin? _recycleBin;
    private IFileErrorExplainer? _explainer;
    private ISafetyClassifier? _classifier;
    private DataFolder? _data;
    private string? _home;
    private IReadOnlyDictionary<string, string> _environment = new Dictionary<string, string>();
    private ISafetyPolicy _policy = new SafetyPolicy();
    private ITextFileCodec? _text;
    private IShellOpen? _shell;
    private IKnownFolders? _knownFolders;
    private string? _userLayer;
    private IProcessLauncher? _launcher;
    private TimeProvider _time = TimeProvider.System;
    private ProcessSettings _processSettings = ProcessSettings.Default;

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

    /// <summary>The file system changes effects make. Default: <see cref="PhysicalFileOperations"/>.</summary>
    /// <param name="operations">The operations.</param>
    public CommandHostBuilder UseFileOperations(IFileOperations operations)
    {
        _operations = operations ?? throw new ArgumentNullException(nameof(operations));
        return this;
    }

    /// <summary>The Recycle Bin. Default: <see cref="NoRecycleBin"/>; the App passes the Windows one.</summary>
    /// <param name="recycleBin">The Recycle Bin.</param>
    public CommandHostBuilder UseRecycleBin(IRecycleBin recycleBin)
    {
        _recycleBin = recycleBin ?? throw new ArgumentNullException(nameof(recycleBin));
        return this;
    }

    /// <summary>Explains file errors. Default: <see cref="BasicFileErrorExplainer"/>.</summary>
    /// <param name="explainer">The explainer.</param>
    public CommandHostBuilder UseFileErrorExplainer(IFileErrorExplainer explainer)
    {
        _explainer = explainer ?? throw new ArgumentNullException(nameof(explainer));
        return this;
    }

    /// <summary>The data folder for the undo journal and its blobs. Default: none, so the journal is in memory only.</summary>
    /// <param name="data">The data folder.</param>
    public CommandHostBuilder UseDataFolder(DataFolder data)
    {
        _data = data ?? throw new ArgumentNullException(nameof(data));
        return this;
    }

    /// <summary>The safety classifier. Default: <see cref="SafetyClassifier"/> over the file queries and Recycle Bin.</summary>
    /// <param name="classifier">The classifier.</param>
    public CommandHostBuilder UseSafetyClassifier(ISafetyClassifier classifier)
    {
        _classifier = classifier ?? throw new ArgumentNullException(nameof(classifier));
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

    /// <summary>The shared text codec (§7.7). Default: <see cref="TextFileCodec"/> with the culture's ANSI code page; the
    /// App passes Windows' one.</summary>
    /// <param name="codec">The codec.</param>
    public CommandHostBuilder UseTextCodec(ITextFileCodec codec)
    {
        _text = codec ?? throw new ArgumentNullException(nameof(codec));
        return this;
    }

    /// <summary>Opens files in their default apps (§2.5). Default: <see cref="NoShellOpen"/>; the App passes the Windows one.</summary>
    /// <param name="shell">The shell.</param>
    public CommandHostBuilder UseShellOpen(IShellOpen shell)
    {
        _shell = shell ?? throw new ArgumentNullException(nameof(shell));
        return this;
    }

    /// <summary>Where the known folders are (§2.5, §4.2), read once at <see cref="Build"/>. Default:
    /// <see cref="HomeKnownFolders"/> under the home folder; the App passes the Windows one.</summary>
    /// <param name="folders">The known folders.</param>
    public CommandHostBuilder UseKnownFolders(IKnownFolders folders)
    {
        _knownFolders = folders ?? throw new ArgumentNullException(nameof(folders));
        return this;
    }

    /// <summary>Starts programs for <c>Run</c> and <see cref="CommandContext.Processes"/> (build plan 7.3). Default: none, so
    /// running a program fails with <c>core.processes-unavailable</c>; the App passes the Windows one.</summary>
    /// <param name="launcher">The launcher.</param>
    public CommandHostBuilder UseProcessLauncher(IProcessLauncher launcher)
    {
        _launcher = launcher ?? throw new ArgumentNullException(nameof(launcher));
        return this;
    }

    /// <summary>The clock for process timers: the hints, the drain, the force-stop deadline. Default: the system clock.</summary>
    /// <param name="time">The clock.</param>
    public CommandHostBuilder UseTimeProvider(TimeProvider time)
    {
        _time = time ?? throw new ArgumentNullException(nameof(time));
        return this;
    }

    /// <summary>The process timings and limits. Default: <see cref="ProcessSettings.Default"/>.</summary>
    /// <param name="settings">The settings.</param>
    public CommandHostBuilder UseProcessSettings(ProcessSettings settings)
    {
        _processSettings = settings ?? throw new ArgumentNullException(nameof(settings));
        return this;
    }

    /// <summary>The user's Vocabulary layer (§4.5), as the text of <c>data\vocabulary.json</c>. For tests until the
    /// Vocabulary commands arrive.</summary>
    /// <param name="userLayer">The layer's JSON.</param>
    internal CommandHostBuilder UseVocabularyLayer(string userLayer)
    {
        _userLayer = userLayer ?? throw new ArgumentNullException(nameof(userLayer));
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
    /// <exception cref="InvalidOperationException">Two commands or item types share an id, or an item type's default
    /// action doesn't name a command whose subject is a path.</exception>
    public CommandHost Build()
    {
        var registry = new CommandRegistry();
        var itemTypes = new ItemTypeRegistry();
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

            foreach (ItemTypeDescriptor type in builder.ItemTypes)
            {
                itemTypes.Add(type);
            }

            (provenance is Provenance.Core or Provenance.BuiltIn ? builtInPacks : pluginPacks).AddRange(builder.Packs);
        }

        // After every module: a default action may name another module's command.
        itemTypes.Validate(registry);

        IVocabulary vocabulary = VocabularySnapshot.Build(registry, builtInPacks, pluginPacks, _userLayer);
        var environment = new Dictionary<string, string>(_environment, StringComparer.OrdinalIgnoreCase);
        string home = _home ?? System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile);
        IFileQueries queries = _files ?? new PhysicalFileQueries();
        IRecycleBin recycleBin = _recycleBin ?? new NoRecycleBin();
        var files = new FileServices(queries, _operations ?? new PhysicalFileOperations(), recycleBin,
            _explainer ?? new BasicFileErrorExplainer(), BlobStore.For(_data));
        string fullHome = WindowsPath.Full(home, ".");
        IKnownFolders knownFolders = _knownFolders ?? new HomeKnownFolders(fullHome);
        var known = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (KnownFolder folder in Enum.GetValues<KnownFolder>())
        {
            if (knownFolders.Find(folder) is { Length: > 0 } path && WindowsPath.IsAbsolute(path))
            {
                known[folder.ToString()] = WindowsPath.Full(path, ".");
            }
        }

        var content = new HostContent(itemTypes, _text ?? new TextFileCodec(), _shell ?? new NoShellOpen(), known.AsReadOnly());
        return new CommandHost(registry, vocabulary, files, fullHome, environment.AsReadOnly(), _policy,
            _classifier ?? new SafetyClassifier(queries, recycleBin), _data, content,
            new HostProcesses(_launcher ?? new NoProcessLauncher(), _processSettings, _time));
    }

    private sealed class ModuleBuilder(IModule module) : IModuleBuilder
    {
        public List<Type> CommandTypes { get; } = [];

        public List<string> Packs { get; } = [];

        public List<ItemTypeDescriptor> ItemTypes { get; } = [];

        public IModuleBuilder AddItemType<T>(string id, Action<IItemTypeBuilder<T>> describe)
            where T : IResultItem
        {
            ArgumentException.ThrowIfNullOrEmpty(id);
            ArgumentNullException.ThrowIfNull(describe);
            var builder = new ItemTypeBuilder<T>(id, module.Info);
            describe(builder);
            ItemTypes.Add(builder.Build());
            return this;
        }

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

/// <summary>What the host gives commands besides files: item types, the codec, the shell and the known folders.</summary>
internal sealed record HostContent(ItemTypeRegistry ItemTypes, ITextFileCodec Text, IShellOpen Shell, IReadOnlyDictionary<string, string> KnownFolders);

/// <summary>What the host runs programs with.</summary>
internal sealed record HostProcesses(IProcessLauncher Launcher, ProcessSettings Settings, TimeProvider Time);
