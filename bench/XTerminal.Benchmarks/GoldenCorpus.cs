using XTerminal.Core.Language;
using XTerminal.Core.Tests.Language;

namespace XTerminal.Benchmarks;

/// <summary>The language golden corpus (tests/XTerminal.Core.Tests/Language/LanguageGolden.json): every case's line,
/// its context (test commands, fixture packs, the case's user layer and fake Here) and the fixture packs.</summary>
internal static class GoldenCorpus
{
    /// <summary>Every case's input line, in file order.</summary>
    public static IReadOnlyList<string> Lines() => [.. GoldenFile.Current.Cases.Select(c => c.Input)];

    /// <summary>Every case's line with its context, built once as the shell builds the Vocabulary snapshot once per
    /// change, not per keystroke.</summary>
    public static (string Line, ParseContext Context)[] LinesWithContexts() =>
        [.. GoldenFile.Current.Cases.Select(c => (c.Input, LanguageTestHost.Context(c)))];

    /// <summary>The fixture spelling packs (built-in teaching and synonym packs).</summary>
    public static IReadOnlyList<string> Packs => GoldenFile.Current.Packs;

    /// <summary>The largest user layer in the corpus, by length, or null when there is none.</summary>
    public static string? LargestUserLayer() =>
        GoldenFile.Current.Cases.Select(c => c.UserVocabularyJson).OfType<string>().MaxBy(json => json.Length);
}
