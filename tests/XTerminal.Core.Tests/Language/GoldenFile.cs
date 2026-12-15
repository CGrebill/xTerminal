using System.Text.Json;
using System.Text.Json.Nodes;

namespace XTerminal.Core.Tests.Language;

/// <summary>One golden case of <c>LanguageGolden.json</c>. The format is described in the file's <c>$comment</c>.</summary>
internal sealed record GoldenCase(
    string Name,
    string Source,
    string Basis,
    GoldenFixture Fixture,
    string? VocabularyName,
    string? UserVocabularyJson,
    string Input,
    JsonObject Expect,
    string? Note)
{
    public override string ToString() => $"{Name}: {Input}";
}

/// <summary>A block in the fixture's Console.</summary>
internal sealed record GoldenBlock(int Id, string State, int Items, string? ItemType);

/// <summary>A fake Here: what exists, what is on PATH, the repository and the Console's blocks.</summary>
internal sealed record GoldenFixture(
    string Name,
    string Here,
    string Home,
    bool Repository,
    IReadOnlyList<string> Entries,
    IReadOnlyList<string> Unknown,
    IReadOnlyList<string> Branches,
    IReadOnlyList<string> Programs,
    IReadOnlyList<string> Packages,
    IReadOnlyList<GoldenBlock> Blocks);

/// <summary>Loads <c>Language/LanguageGolden.json</c> and the fixture spelling packs from the test output folder.
/// Shared with bench/XTerminal.Benchmarks (linked there), so the xUnit part lives in GoldenFile.Theory.cs.</summary>
internal sealed partial class GoldenFile
{
    private static readonly Lazy<GoldenFile> Instance = new(() => Load(Path.Combine(AppContext.BaseDirectory, "Language")));

    private readonly Dictionary<string, GoldenCase> _cases;

    private GoldenFile(IReadOnlyList<GoldenCase> cases, IReadOnlyList<string> packs)
    {
        Cases = cases;
        Packs = packs;
        _cases = cases.ToDictionary(c => c.Name, StringComparer.Ordinal);
    }

    /// <summary>The golden file of this test run.</summary>
    public static GoldenFile Current => Instance.Value;

    /// <summary>Every case, in file order.</summary>
    public IReadOnlyList<GoldenCase> Cases { get; }

    /// <summary>The text of every fixture spelling pack (<c>Packs/*.jsonc</c>, §4.5 shape), sorted by file name.</summary>
    public IReadOnlyList<string> Packs { get; }

    /// <summary>Finds a case by name.</summary>
    public GoldenCase Case(string name) => _cases[name];

    private static GoldenFile Load(string folder)
    {
        var options = new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };
        JsonObject root = JsonNode.Parse(File.ReadAllText(Path.Combine(folder, "LanguageGolden.json")), documentOptions: options)!.AsObject();

        JsonObject fixtures = root["fixtures"]!.AsObject();
        JsonObject vocabularies = root["vocabularies"]!.AsObject();
        var resolved = new Dictionary<string, GoldenFixture>(StringComparer.Ordinal);

        var cases = new List<GoldenCase>();
        foreach (JsonNode? node in root["cases"]!.AsArray())
        {
            JsonObject item = node!.AsObject();
            string fixtureName = (string)item["fixture"]!;
            if (!resolved.TryGetValue(fixtureName, out GoldenFixture? fixture))
            {
                fixture = ResolveFixture(fixtures, fixtureName);
                resolved.Add(fixtureName, fixture);
            }

            string? vocabularyName = (string?)item["vocabulary"];
            string? userVocabulary = vocabularyName is null ? null : vocabularies[vocabularyName]!.ToJsonString();
            cases.Add(new GoldenCase(
                (string)item["name"]!,
                (string)item["source"]!,
                (string)item["basis"]!,
                fixture,
                vocabularyName,
                userVocabulary,
                (string)item["input"]!,
                item["expect"]!.AsObject(),
                (string?)item["note"]));
        }

        string[] packs = Directory.GetFiles(Path.Combine(folder, "Packs"), "*.jsonc")
            .Order(StringComparer.Ordinal)
            .Select(File.ReadAllText)
            .ToArray();
        return new GoldenFile(cases, packs);
    }

    /// <summary>A fixture block's state. The file says <c>completed</c> for a block that finished well, which is
    /// <see cref="Core.Language.BlockState.Succeeded"/> in the §5.2 state set.</summary>
    public static Core.Language.BlockState ParseBlockState(string state) =>
        string.Equals(state, "completed", StringComparison.OrdinalIgnoreCase)
            ? Core.Language.BlockState.Succeeded
            : Enum.Parse<Core.Language.BlockState>(state, ignoreCase: true);

    // A fixture may name a base: its lists are added to the base's, its scalars replace them.
    private static GoldenFixture ResolveFixture(JsonObject fixtures, string name)
    {
        JsonObject own = fixtures[name]!.AsObject();
        GoldenFixture? parent = own["base"] is { } baseName ? ResolveFixture(fixtures, (string)baseName!) : null;

        return new GoldenFixture(
            name,
            (string?)own["here"] ?? parent!.Here,
            (string?)own["home"] ?? parent!.Home,
            (bool?)own["repository"] ?? parent!.Repository,
            Strings(own, "entries", parent?.Entries),
            Strings(own, "unknown", parent?.Unknown),
            Strings(own, "branches", parent?.Branches),
            Strings(own, "programs", parent?.Programs),
            Strings(own, "packages", parent?.Packages),
            [.. parent?.Blocks ?? [], .. Blocks(own)]);
    }

    private static string[] Strings(JsonObject fixture, string key, IReadOnlyList<string>? inherited) =>
        [.. inherited ?? [], .. fixture[key]?.AsArray().Select(n => (string)n!) ?? []];

    private static IEnumerable<GoldenBlock> Blocks(JsonObject fixture) =>
        fixture["blocks"]?.AsArray().Select(n => new GoldenBlock(
            (int)n!["id"]!, (string)n["state"]!, (int?)n["items"] ?? 0, (string?)n["itemType"])) ?? [];
}
