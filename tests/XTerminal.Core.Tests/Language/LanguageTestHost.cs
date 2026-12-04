using XTerminal.Core.Language;

namespace XTerminal.Core.Tests.Language;

// Shared with bench/XTerminal.Benchmarks (linked there), so it uses nothing from xUnit.

/// <summary>Builds the <see cref="ParseContext"/> of a golden case: test commands, fixture packs, the case's user layer and fake Here.</summary>
internal static class LanguageTestHost
{
    public static CommandRegistry Registry()
    {
        var registry = new CommandRegistry();
        foreach (Type type in TestCommands.All)
        {
            registry.Add(type);
        }

        return registry;
    }

    public static ParseContext Context(GoldenCase golden)
    {
        ArgumentNullException.ThrowIfNull(golden);
        CommandRegistry registry = Registry();
        IVocabulary vocabulary = VocabularySnapshot.Build(registry, GoldenFile.Current.Packs, golden.UserVocabularyJson);
        GoldenFixture fixture = golden.Fixture;
        var here = new HereSnapshot(
            fixture.Here,
            fixture.Home,
            new FakeFileSystem(fixture),
            new FakeGitState(fixture),
            new FakePrograms(fixture),
            new FakePackages(fixture),
            new FakeBlocks(fixture));
        return new ParseContext(registry, vocabulary, here);
    }
}
