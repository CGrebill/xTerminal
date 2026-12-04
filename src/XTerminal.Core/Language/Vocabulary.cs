using System.Text.Json;
using System.Text.Json.Nodes;
using XTerminal.Extensibility;

namespace XTerminal.Core.Language;

/// <summary>The Vocabulary: the words people type, as labels for command ids (D-072, architecture §4.5). One
/// immutable snapshot, rebuilt on any change. Lines in default words always resolve to the same ids.</summary>
public interface IVocabulary
{
    /// <summary>The command word shown for an id: the user's word when set, else the default word.</summary>
    /// <param name="id">The command id.</param>
    string WordFor(string id);

    /// <summary>The kind word shown for a kind: the user's word when set, else the default.</summary>
    /// <param name="kind">The kind's id, which is its default word.</param>
    string KindWordFor(string kind);

    /// <summary>The option word shown for an option: the user's word when set, else the default.</summary>
    /// <param name="optionName">The option's id, which is its default word (the property name).</param>
    string OptionWordFor(string optionName);

    /// <summary>True when the token is a command word: a default word or a user's word, in any casing.</summary>
    /// <param name="token">The token.</param>
    bool IsCommandWord(string token);

    /// <summary>Rows flagged while building, one line each: a user's word that an app update made another command's
    /// default word. The default word wins and the user's row stays in the file. <c>Show diagnostics</c> lists them
    /// until the Settings panel brings the notice channel (M1, D-078).</summary>
    IReadOnlyList<string> Notices { get; }
}

/// <summary>The Vocabulary failed validation (XT0108, architecture §4.5).</summary>
public sealed class VocabularyException : Exception
{
    /// <summary>Creates the exception.</summary>
    public VocabularyException()
        : this("The Vocabulary is not valid.")
    {
    }

    /// <summary>Creates the exception.</summary>
    /// <param name="message">The message.</param>
    public VocabularyException(string message)
        : this(message, [message])
    {
    }

    /// <summary>Creates the exception.</summary>
    /// <param name="message">The message.</param>
    /// <param name="innerException">The cause.</param>
    public VocabularyException(string message, Exception innerException)
        : base(message, innerException)
    {
        Problems = [message];
    }

    /// <summary>Creates the exception with every problem found.</summary>
    /// <param name="message">The message.</param>
    /// <param name="problems">Each problem, one line each.</param>
    public VocabularyException(string message, IReadOnlyList<string> problems)
        : base(message + Environment.NewLine + string.Join(Environment.NewLine, problems ?? []))
    {
        Problems = problems ?? [];
    }

    /// <summary>Each problem, one line each.</summary>
    public IReadOnlyList<string> Problems { get; }
}

/// <summary>Whether the block header shows <c>typed → Canonical</c> (D-049, D-064).</summary>
internal enum ArrowMode
{
    Always,
    Never,
}

/// <summary>One part of a spelling pattern: literal alternatives (<c>ls|dir</c>), a capture (<c>{Message}</c>)
/// or a capture after a literal prefix (<c>$env:{Assignment}</c>).</summary>
internal sealed record PatternPart(IReadOnlyList<string> Literals, string? Prefix, string? Capture);

/// <summary>A spelling row (architecture §4.5): a pattern that leads to one command line, or a teaching-only row.</summary>
internal sealed record SpellingRow(
    string Match,
    IReadOnlyList<PatternPart> Pattern,
    string? Id,
    string? Teach,
    IReadOnlyList<KeyValuePair<string, JsonNode?>> Args,
    IReadOnlyDictionary<string, string> Flags,
    IReadOnlyDictionary<string, string> Accepted,
    CandidateSource Source,
    ArrowMode Arrow,
    int Order,
    string Pack,
    bool IgnoreCase);

/// <summary>A word spelling: a head token that stands for a command word and all its readings (<c>Erase</c> → <c>Delete</c>).</summary>
internal sealed record WordSpelling(string Spelling, string Word, CandidateSource Source, ArrowMode Arrow, string Pack);

/// <summary>A kind spelling under one command word (<c>log</c> under <c>Show</c> → <c>commits</c>) and the pack it came from.</summary>
internal sealed record KindSpelling(string Kind, CandidateSource Source, string Pack);

/// <summary>The one immutable Vocabulary snapshot (architecture §4.5). Built from the registry (built-in defaults),
/// built-in and plugin spelling packs and the user's layer; <c>Build</c> runs the XT0108 checks.</summary>
public sealed class VocabularySnapshot : IVocabulary
{
    private static readonly JsonDocumentOptions JsonOptions = new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };

    private static readonly (string Word, Role Role)[] DefaultRoles =
    [
        ("To", Role.Goal), ("Into", Role.Goal), ("From", Role.Source), ("In", Role.Position), ("At", Role.Position),
        ("With", Role.Instrument), ("Using", Role.Instrument), ("As", Role.Format),
    ];

    private readonly Dictionary<string, List<CommandDescriptor>> _byDefaultWord = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, List<CommandDescriptor>> _byUserWord = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _userWords = new(StringComparer.Ordinal);
    private readonly Dictionary<string, List<WordSpelling>> _wordSpellings = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Dictionary<string, List<KindSpelling>>> _kindSpellings = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _kindByUserName = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _userKindNames = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _optionByUserName = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _userOptionNames = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Role> _roles = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<Role, string> _userRoleNames = [];
    private readonly Dictionary<string, string> _searchOnly = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<SpellingRow> _spellings = [];
    private readonly List<string> _problems = [];
    private readonly List<string> _notices = [];

    private VocabularySnapshot(CommandRegistry registry)
    {
        Registry = registry;
        foreach (CommandDescriptor command in registry.Commands)
        {
            Group(_byDefaultWord, command.Word).Add(command);
        }

        foreach ((string word, Role role) in DefaultRoles)
        {
            _roles[word] = role;
        }
    }

    internal CommandRegistry Registry { get; }

    internal IReadOnlyList<SpellingRow> Spellings => _spellings;

    /// <summary>Every command word, default and user, with its readings.</summary>
    internal IEnumerable<KeyValuePair<string, List<CommandDescriptor>>> CommandWords => _byDefaultWord.Concat(_byUserWord);

    /// <summary>Builds and validates a snapshot (XT0108) with no plugin packs.</summary>
    /// <param name="registry">The commands; their default words are the built-in layer.</param>
    /// <param name="packs">Spelling packs (built-in teaching and synonym packs), as JSON-with-comments text.</param>
    /// <param name="userLayer">The user's layer (<c>data\vocabulary.json</c>), or null.</param>
    /// <exception cref="VocabularyException">The packs or the user's layer break a Vocabulary rule.</exception>
    public static IVocabulary Build(CommandRegistry registry, IReadOnlyList<string> packs, string? userLayer) =>
        Build(registry, packs, [], userLayer);

    /// <summary>Builds and validates a snapshot (XT0108). Layers: built-in defaults &lt; plugin &lt; user (§4.5).</summary>
    /// <param name="registry">The commands; their default words are the built-in layer.</param>
    /// <param name="packs">Built-in spelling packs (teaching and synonym packs), as JSON-with-comments text.</param>
    /// <param name="pluginPacks">Packs that plugins contribute; their rows beat built-in rows and lose to the user's.</param>
    /// <param name="userLayer">The user's layer (<c>data\vocabulary.json</c>), or null.</param>
    /// <exception cref="VocabularyException">The packs or the user's layer break a Vocabulary rule.</exception>
    public static IVocabulary Build(CommandRegistry registry, IReadOnlyList<string> packs, IReadOnlyList<string> pluginPacks, string? userLayer)
    {
        ArgumentNullException.ThrowIfNull(registry);
        ArgumentNullException.ThrowIfNull(packs);
        ArgumentNullException.ThrowIfNull(pluginPacks);
        var snapshot = new VocabularySnapshot(registry);
        JsonObject? user = snapshot.ParseObject(userLayer, "the user's layer");
        if (user is not null)
        {
            snapshot.LoadUserNames(user);
        }

        // Plugin packs load first: word, kind and search-only entries keep the first one added, so the plugin
        // layer wins over the built-in one; spelling rows are ordered by their source below.
        for (int i = 0; i < pluginPacks.Count; i++)
        {
            if (snapshot.ParseObject(pluginPacks[i], $"plugin pack {i + 1}") is { } pack)
            {
                snapshot.LoadPack(pack, user?["packs"] as JsonObject, CandidateSource.PluginSpelling);
            }
        }

        for (int i = 0; i < packs.Count; i++)
        {
            if (snapshot.ParseObject(packs[i], $"pack {i + 1}") is { } pack)
            {
                snapshot.LoadPack(pack, user?["packs"] as JsonObject, CandidateSource.BuiltInSpelling);
            }
        }

        if (user is not null)
        {
            snapshot.LoadUserSpellings(user);
        }

        snapshot.Validate();
        if (snapshot._problems.Count > 0)
        {
            throw new VocabularyException("The Vocabulary is not valid (XT0108).", snapshot._problems);
        }

        snapshot._spellings.Sort((a, b) => a.Source != b.Source ? a.Source.CompareTo(b.Source)
            : a.Pattern.Count != b.Pattern.Count ? b.Pattern.Count.CompareTo(a.Pattern.Count)
            : a.Order.CompareTo(b.Order));
        return snapshot;
    }

    /// <inheritdoc/>
    public string WordFor(string id) => _userWords.TryGetValue(id, out string? word) ? word : Registry.Find(id)?.Word ?? id;

    /// <inheritdoc/>
    public string KindWordFor(string kind) => _userKindNames.GetValueOrDefault(kind, kind);

    /// <inheritdoc/>
    public string OptionWordFor(string optionName) => _userOptionNames.GetValueOrDefault(optionName, optionName);

    /// <inheritdoc/>
    public bool IsCommandWord(string token) => FindCommandWord(token) is not null;

    /// <inheritdoc/>
    public IReadOnlyList<string> Notices => _notices;

    internal IReadOnlyList<CommandDescriptor>? FindCommandWord(string token) =>
        _byDefaultWord.GetValueOrDefault(token) ?? _byUserWord.GetValueOrDefault(token);

    internal IReadOnlyList<CommandDescriptor> ReadingsOf(string defaultWord) => _byDefaultWord.GetValueOrDefault(defaultWord) ?? [];

    /// <summary>The word spellings of a head token: one, or several when plugin packs disagree (D-078); null when none.</summary>
    internal IReadOnlyList<WordSpelling>? FindWordSpelling(string token) => _wordSpellings.GetValueOrDefault(token);

    internal string? FindSearchOnly(string token) => _searchOnly.GetValueOrDefault(token);

    internal string Word(CommandDescriptor command, bool userWords) => userWords ? WordFor(command.Id) : command.Word;

    internal string? Kind(CommandDescriptor command, bool userWords) =>
        command.Kind is null ? null : userWords ? KindWordFor(command.Kind) : command.Kind;

    internal string Option(ParameterDescriptor parameter, bool userWords) =>
        parameter.IsKeyword ? parameter.Keywords[0] : userWords ? OptionWordFor(parameter.Name) : parameter.Name;

    internal string RoleWord(Role role, bool userWords) =>
        userWords && _userRoleNames.TryGetValue(role, out string? name) ? name : DefaultRoles.First(r => r.Role == role).Word;

    /// <summary>The kinds a token names among a word's readings: the default kind, the user's kind word, a kind
    /// spelling or the other number (§4.1). One, or several when plugin packs spell the token as different kinds
    /// (D-078); empty when none.</summary>
    internal IReadOnlyList<string> FindKinds(IReadOnlyList<CommandDescriptor> readings, string token)
    {
        var kinds = readings.Select(r => r.Kind).OfType<string>().ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (FindOneKind(readings, token) is not { } kind)
        {
            return [];
        }

        bool named = kinds.Contains(token) || (_kindByUserName.TryGetValue(token, out string? user) && kinds.Contains(user));
        if (!named
            && _kindSpellings.TryGetValue(readings[0].Word, out Dictionary<string, List<KindSpelling>>? spellings)
            && spellings.TryGetValue(token, out List<KindSpelling>? spelled) && spelled.Count > 1)
        {
            return [.. spelled.Select(s => s.Kind).Where(kinds.Contains).Select(k => kinds.First(c => string.Equals(c, k, StringComparison.OrdinalIgnoreCase)))];
        }

        return [kind];
    }

    /// <summary>The first kind a token names, in the order of <see cref="FindKinds"/>, or null.</summary>
    private string? FindOneKind(IReadOnlyList<CommandDescriptor> readings, string token)
    {
        var kinds = readings.Select(r => r.Kind).OfType<string>().ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (kinds.Count == 0)
        {
            return null;
        }

        if (kinds.TryGetValue(token, out string? kind))
        {
            return kind;
        }

        if (_kindByUserName.TryGetValue(token, out kind) && kinds.Contains(kind))
        {
            return kinds.First(k => string.Equals(k, kind, StringComparison.OrdinalIgnoreCase));
        }

        if (_kindSpellings.TryGetValue(readings[0].Word, out Dictionary<string, List<KindSpelling>>? spellings)
            && spellings.TryGetValue(token, out List<KindSpelling>? spelled)
            && spelled.Select(s => s.Kind).FirstOrDefault(kinds.Contains) is { } spelledKind)
        {
            return kinds.First(k => string.Equals(k, spelledKind, StringComparison.OrdinalIgnoreCase));
        }

        foreach (string candidate in kinds)
        {
            string name = KindWordFor(candidate);
            foreach (string word in new[] { OtherNumber(candidate), OtherNumber(name) })
            {
                if (string.Equals(word, token, StringComparison.OrdinalIgnoreCase) && !kinds.Contains(word))
                {
                    return candidate;
                }
            }
        }

        return null;
    }

    /// <summary>The option or keyword a token names for a command, or null.</summary>
    internal ParameterDescriptor? FindOption(CommandDescriptor command, string token)
    {
        // The default word is always accepted as well as the user's (§4.5); Build refuses a user word that is another's default.
        string? renamed = _optionByUserName.GetValueOrDefault(token);
        foreach (ParameterDescriptor parameter in command.Parameters)
        {
            if (parameter.IsOption && (string.Equals(parameter.Name, token, StringComparison.OrdinalIgnoreCase)
                || string.Equals(parameter.Name, renamed, StringComparison.OrdinalIgnoreCase)))
            {
                return parameter;
            }

            if (parameter.Keywords.Any(word => string.Equals(word, token, StringComparison.OrdinalIgnoreCase)))
            {
                return parameter;
            }
        }

        return null;
    }

    internal Role? FindRole(string token) => _roles.TryGetValue(token, out Role role) ? role : null;

    /// <summary>Splits a fused role, role word + special word (<c>ToHere</c>), or returns null. <c>Tomato</c> never splits.</summary>
    internal (Role Role, string Special)? SplitFused(string token)
    {
        foreach ((string word, Role role) in _roles)
        {
            if (token.Length > word.Length && token.StartsWith(word, StringComparison.OrdinalIgnoreCase)
                && SpecialWords.Find(token[word.Length..]) is { } special)
            {
                return (role, special);
            }
        }

        return null;
    }

    /// <summary>The other grammatical number of a kind word: <c>branch</c> ↔ <c>branches</c> (§4.1 Number).</summary>
    internal static string OtherNumber(string word)
    {
        if (word.Length > 3 && word.EndsWith("ies", StringComparison.OrdinalIgnoreCase))
        {
            return word[..^3] + "y";
        }

        if (word.Length > 1 && word.EndsWith('y') && "aeiou".IndexOf(char.ToLowerInvariant(word[^2]), StringComparison.Ordinal) < 0)
        {
            return word[..^1] + "ies";
        }

        string[] sibilants = ["ch", "sh", "ss", "x", "z"];
        if (word.EndsWith("es", StringComparison.OrdinalIgnoreCase) && sibilants.Any(s => word[..^2].EndsWith(s, StringComparison.OrdinalIgnoreCase)))
        {
            return word[..^2];
        }

        if (word.EndsWith('s') && !word.EndsWith("ss", StringComparison.OrdinalIgnoreCase))
        {
            return word[..^1];
        }

        return sibilants.Any(s => word.EndsWith(s, StringComparison.OrdinalIgnoreCase)) ? word + "es" : word + "s";
    }

    private static List<CommandDescriptor> Group(Dictionary<string, List<CommandDescriptor>> groups, string word)
    {
        if (!groups.TryGetValue(word, out List<CommandDescriptor>? group))
        {
            group = [];
            groups.Add(word, group);
        }

        return group;
    }

    private static bool IsReserved(string word) =>
        word.Length == 0 || word.Any(c => char.IsWhiteSpace(c) || c is '"' or '=' or '#' or '?' or '\\' or '/' or ':' or '→')
        || word.StartsWith('.') || word.StartsWith('~') || word.Contains("->", StringComparison.Ordinal)
        || char.IsAsciiDigit(word[0]) || SpecialWords.Find(word) is not null;

    private JsonObject? ParseObject(string? text, string what)
    {
        if (text is null)
        {
            return null;
        }

        try
        {
            return JsonNode.Parse(text, documentOptions: JsonOptions) as JsonObject
                ?? throw new JsonException("not a JSON object");
        }
        catch (JsonException e)
        {
            _problems.Add($"{what}: {e.Message}");
            return null;
        }
    }

    // Readers for hand-edited JSON (D-019): a value of the wrong shape is a problem, never an exception.

    private JsonObject? ReadObject(JsonNode? node, string where)
    {
        if (node is null or JsonObject)
        {
            return (JsonObject?)node;
        }

        _problems.Add($"{where}: expected an object.");
        return null;
    }

    private JsonArray? ReadArray(JsonNode? node, string where)
    {
        if (node is null or JsonArray)
        {
            return (JsonArray?)node;
        }

        _problems.Add($"{where}: expected a list.");
        return null;
    }

    private string? ReadString(JsonNode? node, string where)
    {
        if (node is null)
        {
            return null;
        }

        if (node is JsonValue value && value.TryGetValue(out string? text))
        {
            return text;
        }

        _problems.Add($"{where}: expected text.");
        return null;
    }

    private bool? ReadBool(JsonNode? node, string where)
    {
        if (node is null)
        {
            return null;
        }

        if (node is JsonValue value && value.TryGetValue(out bool flag))
        {
            return flag;
        }

        _problems.Add($"{where}: expected true or false.");
        return null;
    }

    private ArrowMode? ReadArrow(JsonNode? node, string where) => ReadString(node, where)?.ToLowerInvariant() switch
    {
        null or "inherit" => null,
        "never" => ArrowMode.Never,
        "always" or "until-learned" => ArrowMode.Always,
        { } other => Problem<ArrowMode?>($"{where}: '{other}' isn't an arrow mode (always, until-learned, never, inherit).", null),
    };

    private T Problem<T>(string problem, T value)
    {
        _problems.Add(problem);
        return value;
    }

    /// <summary>The <c>name</c> of a user rename row (<c>"kinds": { "branch": { "name": "line" } }</c>), or null.</summary>
    private string? ReadName(JsonNode? node, string where) => ReadString(ReadObject(node, where)?["name"], $"{where}.name");

    private void LoadUserNames(JsonObject user)
    {
        foreach ((string id, JsonNode? node) in ReadObject(user["commands"], "commands") ?? [])
        {
            CommandDescriptor? command = Registry.Find(id);
            if (command is null)
            {
                _problems.Add($"commands: unknown id '{id}'.");
                continue;
            }

            if (ReadName(node, $"commands.{id}") is { } name)
            {
                if (IsReserved(name))
                {
                    _problems.Add($"commands.{id}: '{name}' can't be a command word.");
                    continue;
                }

                _userWords[id] = name;
                Group(_byUserWord, name).Add(command);
            }
        }

        var kinds = Registry.Commands.Select(c => c.Kind).OfType<string>().ToHashSet(StringComparer.Ordinal);
        foreach ((string kind, JsonNode? node) in ReadObject(user["kinds"], "kinds") ?? [])
        {
            if (!kinds.Contains(kind))
            {
                _problems.Add($"kinds: unknown kind '{kind}'.");
            }
            else if (ReadName(node, $"kinds.{kind}") is { } name && Rename($"kinds.{kind}", name, _kindByUserName))
            {
                _userKindNames[kind] = name;
                _kindByUserName[name] = kind;
            }
        }

        var options = Registry.Commands.SelectMany(c => c.Parameters).Where(p => p.IsOption).Select(p => p.Name).ToHashSet(StringComparer.Ordinal);
        foreach ((string option, JsonNode? node) in ReadObject(user["options"], "options") ?? [])
        {
            if (!options.Contains(option))
            {
                _problems.Add($"options: unknown option '{option}'.");
            }
            else if (ReadName(node, $"options.{option}") is { } name && Rename($"options.{option}", name, _optionByUserName))
            {
                _userOptionNames[option] = name;
                _optionByUserName[name] = option;
            }
        }

        var roleNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach ((string roleWord, JsonNode? node) in ReadObject(user["roles"], "roles") ?? [])
        {
            if (DefaultRoles.FirstOrDefault(r => string.Equals(r.Word, roleWord, StringComparison.Ordinal)) is not ({ } word, Role role))
            {
                _problems.Add($"roles: unknown role word '{roleWord}'.");
            }
            else if (ReadName(node, $"roles.{roleWord}") is { } name && Rename($"roles.{roleWord}", name, roleNames))
            {
                roleNames[name] = word;
                _userRoleNames[role] = name;
            }
        }

        foreach ((string name, string word) in roleNames)
        {
            // The default role words stay (§4.5): a rename only adds a word, and never takes another role's word.
            Role role = DefaultRoles.First(r => r.Word == word).Role;
            if (_roles.TryGetValue(name, out Role existing) && existing != role)
            {
                _problems.Add($"roles.{word}: '{name}' is already the role word of {existing}.");
                continue;
            }

            _roles[name] = role;
        }
    }

    /// <summary>A user's word for a kind, option or role: not reserved, and not given twice.</summary>
    private bool Rename(string where, string name, Dictionary<string, string> taken)
    {
        if (IsReserved(name))
        {
            _problems.Add($"{where}: '{name}' is a reserved word.");
            return false;
        }

        if (taken.ContainsKey(name))
        {
            _problems.Add($"{where}: '{name}' is already used for another one.");
            return false;
        }

        return true;
    }

    private void LoadPack(JsonObject pack, JsonObject? userPacks, CandidateSource source)
    {
        string name = ReadString(pack["pack"], "pack") ?? "pack";
        JsonObject? settings = ReadObject(userPacks?[name], $"packs.{name}");
        if (ReadBool(settings?["enabled"], $"packs.{name}.enabled") == false)
        {
            return;
        }

        ArrowMode arrow = ReadArrow(settings?["arrow"], $"packs.{name}.arrow") ?? ReadArrow(pack["arrow"], $"{name}: arrow") ?? ArrowMode.Always;
        foreach ((string word, JsonNode? target) in ReadObject(pack["words"], $"{name}: words") ?? [])
        {
            if (ReadString(target, $"{name}: words.{word}") is { } targetWord)
            {
                AddWordSpelling(new WordSpelling(word, targetWord, source, arrow, name));
            }
        }

        foreach ((string word, JsonNode? kinds) in ReadObject(pack["kinds"], $"{name}: kinds") ?? [])
        {
            Dictionary<string, List<KindSpelling>> spellings = _kindSpellings.TryGetValue(word, out Dictionary<string, List<KindSpelling>>? existing)
                ? existing
                : _kindSpellings[word] = new Dictionary<string, List<KindSpelling>>(StringComparer.OrdinalIgnoreCase);
            foreach ((string spelling, JsonNode? kind) in ReadObject(kinds, $"{name}: kinds.{word}") ?? [])
            {
                if (ReadString(kind, $"{name}: kinds.{word}.{spelling}") is { } kindWord)
                {
                    AddKindSpelling(spellings, spelling, new KindSpelling(kindWord, source, name));
                }
            }
        }

        foreach ((string word, JsonNode? target) in ReadObject(pack["searchOnly"], $"{name}: searchOnly") ?? [])
        {
            if (ReadString(target, $"{name}: searchOnly.{word}") is { } targetWord)
            {
                _searchOnly.TryAdd(word, targetWord);
            }
        }

        foreach (JsonNode? node in ReadArray(pack["spellings"], $"{name}: spellings") ?? [])
        {
            if (ReadObject(node, $"{name}: spellings[]") is { } row)
            {
                // A pack-level never is valid; it hides the arrow only on ReadOnly readings (D-078, see Resolver.ToCandidate).
                // A row of a pack may not ask for it on a command that changes things: only the user's own rows may (§4.5).
                string? id = ReadString(row["id"], $"{name}: id");
                ArrowMode? own = ReadArrow(row["arrow"], $"{name}: arrow");
                if (own == ArrowMode.Never && id is not null && Registry.Find(id) is { Safety: not Safety.ReadOnly })
                {
                    _problems.Add($"{name}: spelling '{row["match"]}': only the user's own spellings may hide the arrow of a command that changes things.");
                }

                AddRow(row, id, source, own ?? arrow, name);
            }
        }
    }

    private void LoadUserSpellings(JsonObject user)
    {
        foreach ((string id, JsonNode? node) in ReadObject(user["commands"], "commands") ?? [])
        {
            if (node is not JsonObject command)
            {
                continue; // reported by LoadUserNames
            }

            foreach (JsonNode? item in ReadArray(command["spellings"], $"commands.{id}.spellings") ?? [])
            {
                if (ReadObject(item, $"commands.{id}.spellings[]") is { } row)
                {
                    AddRow(row, id, CandidateSource.UserSpelling, ReadArrow(row["arrow"], $"commands.{id}: arrow") ?? ArrowMode.Always, "user");
                }
            }
        }

        foreach ((string word, JsonNode? target) in ReadObject(user["words"], "words") ?? [])
        {
            if (IsReserved(word))
            {
                _problems.Add($"words: '{word}' can't be a word spelling.");
                continue;
            }

            if (ReadString(target, $"words.{word}") is { } targetWord)
            {
                _wordSpellings[word] = [new WordSpelling(word, targetWord, CandidateSource.UserSpelling, ArrowMode.Always, "user")];
            }
        }
    }

    private void AddRow(JsonObject row, string? id, CandidateSource source, ArrowMode arrow, string pack)
    {
        string match = ReadString(row["match"], $"{pack}: match") ?? string.Empty;
        var pattern = new List<PatternPart>();
        foreach (string part in match.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            int open = part.IndexOf('{', StringComparison.Ordinal);
            pattern.Add(open >= 0 && part.EndsWith('}')
                ? new PatternPart([], open > 0 ? part[..open] : null, part[(open + 1)..^1])
                : new PatternPart(part.Split('|'), null, null));
        }

        if (pattern.Count == 0)
        {
            _problems.Add($"{pack}: a spelling has an empty match.");
            return;
        }

        // A capture-only head would match every line (D-078); a literal prefix such as $env:{Assignment} is a word.
        if (pattern[0] is { Capture: not null, Prefix: null })
        {
            _problems.Add($"{pack}: spelling '{match}' must start with a literal word.");
            return;
        }

        // Flags match exactly unless the row says otherwise (Windows tools such as dir /S, D-078).
        bool ignoreCase = ReadBool(row["ignoreCase"], $"{pack}: ignoreCase") == true;
        StringComparer flagCase = ignoreCase ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
        _spellings.Add(new SpellingRow(
            match,
            pattern,
            id,
            ReadString(row["teach"], $"{pack}: teach"),
            [.. ReadObject(row["args"], $"{pack}: args") ?? []],
            Alternatives(row["flags"], $"{pack}: flags", flagCase),
            Alternatives(row["accepted"], $"{pack}: accepted", flagCase),
            source,
            arrow,
            _spellings.Count,
            pack,
            ignoreCase));
    }

    /// <summary>The first layer to spell a word keeps it (plugin packs load before built-in ones). When two plugin packs
    /// lead the same spelling to different command words, both stay and the chooser opens: nothing depends on load
    /// order (D-078).</summary>
    private void AddWordSpelling(WordSpelling spelling)
    {
        if (!_wordSpellings.TryGetValue(spelling.Spelling, out List<WordSpelling>? existing))
        {
            _wordSpellings[spelling.Spelling] = [spelling];
        }
        else if (spelling.Source == CandidateSource.PluginSpelling && existing.All(s => s.Source == CandidateSource.PluginSpelling
            && s.Pack != spelling.Pack && !string.Equals(s.Word, spelling.Word, StringComparison.OrdinalIgnoreCase)))
        {
            existing.Add(spelling);
        }
    }

    /// <summary>As <see cref="AddWordSpelling"/>, for kind spellings: the first layer keeps a spelling, and two plugin
    /// packs that spell it as different kinds both stay, so the chooser opens (D-078).</summary>
    private static void AddKindSpelling(Dictionary<string, List<KindSpelling>> spellings, string spelling, KindSpelling kind)
    {
        if (!spellings.TryGetValue(spelling, out List<KindSpelling>? existing))
        {
            spellings[spelling] = [kind];
        }
        else if (kind.Source == CandidateSource.PluginSpelling && existing.All(k => k.Source == CandidateSource.PluginSpelling
            && k.Pack != kind.Pack && !string.Equals(k.Kind, kind.Kind, StringComparison.OrdinalIgnoreCase)))
        {
            existing.Add(kind);
        }
    }

    private Dictionary<string, string> Alternatives(JsonNode? node, string where, StringComparer comparer)
    {
        var map = new Dictionary<string, string>(comparer);
        foreach ((string keys, JsonNode? value) in ReadObject(node, where) ?? [])
        {
            if (ReadString(value, $"{where}.{keys}") is not { } text)
            {
                continue;
            }

            foreach (string key in keys.Split('|'))
            {
                map[key] = text;
            }
        }

        return map;
    }

    /// <summary>XT0108: spellings and the user's words never change what a default-word line does, never tie,
    /// and never raise safety to Destructive.</summary>
    private void Validate()
    {
        FlagUserWordsTakenByDefaults();
        foreach (SpellingRow row in _spellings)
        {
            ValidateRow(row);
        }

        foreach (WordSpelling spelling in _wordSpellings.Values.SelectMany(list => list))
        {
            if (FindCommandWord(spelling.Spelling) is not null)
            {
                _problems.Add($"Word spelling '{spelling.Spelling}' is a command word.");
            }

            if (!_byDefaultWord.ContainsKey(spelling.Word))
            {
                _problems.Add($"Word spelling '{spelling.Spelling}' leads to '{spelling.Word}', which isn't a command word.");
            }
        }

        foreach ((string word, List<CommandDescriptor> group) in CommandWords)
        {
            ValidateDispatch(word, group);
        }

        ValidateUserNames();
    }

    /// <summary>A user's word that is another command's default word: an app update added it, or the file was edited by
    /// hand; Build can't tell which. The default word wins, the user's word is dropped from this snapshot so its
    /// commands keep their default words, and the row is flagged in <see cref="Notices"/> (§4.5, D-078).</summary>
    private void FlagUserWordsTakenByDefaults()
    {
        foreach ((string word, List<CommandDescriptor> group) in _byUserWord.ToList())
        {
            if (_byDefaultWord.TryGetValue(word, out List<CommandDescriptor>? defaults) && defaults.Except(group).Any())
            {
                _byUserWord.Remove(word);
                foreach (CommandDescriptor command in group)
                {
                    _userWords.Remove(command.Id);
                }

                _notices.Add($"Your word '{word}' for {string.Join(", ", group.Select(c => c.Id))} is now the default word of "
                    + $"{string.Join(", ", defaults.Except(group).Select(c => c.Id))}. The default word wins; choose another word.");
            }
        }
    }

    /// <summary>Kind, option and role words don't collide (§4.5, XT0104): a user's kind, option or role word may not be
    /// another kind's, option's, keyword's or role's word, default or user's. Defaults stay accepted, so this is
    /// what keeps every default-word line on its id.</summary>
    private void ValidateUserNames()
    {
        var owners = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
        void Own(string word, string owner)
        {
            if (!owners.TryGetValue(word, out HashSet<string>? set))
            {
                owners[word] = set = new HashSet<string>(StringComparer.Ordinal);
            }

            set.Add(owner);
        }

        foreach (CommandDescriptor command in Registry.Commands)
        {
            if (command.Kind is not null)
            {
                Own(command.Kind, "kind " + command.Kind);
            }

            foreach (ParameterDescriptor parameter in command.Parameters)
            {
                if (parameter.IsOption)
                {
                    Own(parameter.Name, "option " + parameter.Name);
                }

                foreach (string keyword in parameter.Keywords)
                {
                    Own(keyword, "keyword " + keyword);
                }
            }
        }

        Own("Preview", "option Preview");
        foreach ((string word, Role role) in DefaultRoles)
        {
            Own(word, "role " + role);
        }

        var users = new List<(string Word, string Owner)>();
        users.AddRange(_userKindNames.Select(k => (k.Value, "kind " + k.Key)));
        users.AddRange(_userOptionNames.Select(o => (o.Value, "option " + o.Key)));
        users.AddRange(_userRoleNames.Select(r => (r.Value, "role " + r.Key)));
        foreach ((string word, string owner) in users)
        {
            Own(word, owner);
        }

        foreach ((string word, string owner) in users)
        {
            if (owners[word].Where(o => o != owner).ToList() is [string other, ..])
            {
                _problems.Add($"'{word}' for the {owner} collides with the {other}.");
            }
        }
    }

    private void ValidateRow(SpellingRow row)
    {
        if (row.Teach is not null)
        {
            return;
        }

        CommandDescriptor? target = row.Id is null ? null : Registry.Find(row.Id);
        if (target is null)
        {
            _problems.Add($"Spelling '{row.Match}' leads to unknown id '{row.Id}'.");
            return;
        }

        if (row.Pattern.Count == 1 && row.Pattern[0].Literals.FirstOrDefault(l => FindCommandWord(l) is not null) is { } word)
        {
            _problems.Add($"Spelling '{row.Match}': a single-token spelling can't be the command word '{word}' (C2).");
        }

        List<string> values = [.. row.Pattern.Select(p => p.Capture).OfType<string>().Concat(row.Args.Select(a => a.Key))];
        foreach (string name in values.Concat(row.Flags.Values.Distinct(StringComparer.OrdinalIgnoreCase))
            .GroupBy(n => n, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1).Select(g => g.Key))
        {
            _problems.Add($"Spelling '{row.Match}' sets '{name}' twice.");
        }

        IEnumerable<string> names = values.Concat(row.Flags.Values);
        foreach (string name in names)
        {
            ParameterDescriptor? parameter = target.Parameters.FirstOrDefault(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));
            if (parameter is null)
            {
                _problems.Add($"Spelling '{row.Match}': {target.Id} has no parameter '{name}'.");
            }
            else if (parameter.RaisesTo == Safety.Destructive)
            {
                _problems.Add($"Spelling '{row.Match}': no spelling may set '{name}', which makes {target.Id} Destructive (AQ-80b).");
            }
        }
    }

    /// <summary>XT0103 as far as the Vocabulary can change it: one (word, kind) pair per id, and plain readings
    /// with pairwise distinct signatures.</summary>
    private void ValidateDispatch(string word, List<CommandDescriptor> group)
    {
        foreach (IGrouping<string, CommandDescriptor> kind in group.Where(c => c.Kind is not null).GroupBy(c => c.Kind!, StringComparer.OrdinalIgnoreCase))
        {
            if (kind.Count() > 1)
            {
                _problems.Add($"'{word} {kind.Key}' reaches {string.Join(" and ", kind.Select(c => c.Id))}.");
            }
        }

        foreach (IGrouping<string, CommandDescriptor> signature in group.Where(c => c.Kind is null || c.KindOptional).GroupBy(Signature, StringComparer.Ordinal))
        {
            if (signature.Count() > 1)
            {
                _problems.Add($"'{word}' has plain readings with the same signature ({signature.Key}): {string.Join(", ", signature.Select(c => c.Id))}.");
            }
        }
    }

    private static string Signature(CommandDescriptor command)
    {
        IEnumerable<ParameterDescriptor> positional = command.Parameters.Where(p => p.Position is not null).OrderBy(p => p.Position);
        return $"({string.Join(", ", positional.Select(p => p.Values?.Shape.ToString() ?? "?"))})/{positional.Count(p => p.IsRequired)}";
    }
}
