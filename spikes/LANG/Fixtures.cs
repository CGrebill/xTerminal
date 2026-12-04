using System.Text.Json.Nodes;

namespace XTerminal.Core.Tests.Language;

// The fixture records the linked FakeHere.cs needs. They mirror tests/XTerminal.Core.Tests/Language/GoldenFile.cs,
// which can't be linked because it depends on xUnit.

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

/// <summary>Reads a fixture and the spelling packs from the golden test data copied next to the spike.</summary>
internal static class FixtureFile
{
    public static string Folder => Path.Combine(AppContext.BaseDirectory, "Language");

    public static IReadOnlyList<string> Packs() =>
        [.. Directory.GetFiles(Path.Combine(Folder, "Packs"), "*.jsonc").Order(StringComparer.Ordinal).Select(File.ReadAllText)];

    public static GoldenFixture Load(string name)
    {
        JsonObject fixtures = JsonNode.Parse(File.ReadAllText(Path.Combine(Folder, "LanguageGolden.json")))!["fixtures"]!.AsObject();
        return Resolve(fixtures, name);
    }

    // Same rule as GoldenFile.ResolveFixture: a fixture may name a base; lists add up, scalars replace.
    private static GoldenFixture Resolve(JsonObject fixtures, string name)
    {
        JsonObject own = fixtures[name]?.AsObject() ?? throw new ArgumentException($"No fixture '{name}' in LanguageGolden.json.");
        GoldenFixture? parent = own["base"] is { } baseName ? Resolve(fixtures, (string)baseName!) : null;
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
