using XTerminal.Core.Language;

namespace XTerminal.Core.Tests.Language;

// Vocabulary layers (architecture §4.5): built-in defaults < plugin < user. The golden file has
// no plugin packs, so the plugin layer is checked here.
public sealed class LanguageLayerTests
{
    private const string _builtInPack = """{ "pack": "test.builtin", "spellings": [ { "match": "zz", "id": "system.show-usage" } ] }""";
    private const string _pluginPack = """{ "pack": "test.plugin", "spellings": [ { "match": "zz", "id": "core.show-history" } ] }""";
    private const string _userLayer = """{ "version": 1, "commands": { "git.status": { "spellings": [ { "match": "zz" } ] } } }""";

    [Theory]
    [InlineData(false, false, "system.show-usage", CandidateSource.BuiltInSpelling)]
    [InlineData(true, false, "core.show-history", CandidateSource.PluginSpelling)]
    [InlineData(true, true, "git.status", CandidateSource.UserSpelling)]
    public void Plugin_rows_beat_built_in_rows_and_lose_to_the_users(bool plugin, bool user, string id, CandidateSource source)
    {
        CommandRegistry registry = LanguageTestHost.Registry();
        IVocabulary vocabulary = VocabularySnapshot.Build(registry, [_builtInPack], plugin ? [_pluginPack] : [], user ? _userLayer : null);
        ParseContext context = LanguageTestHost.Context(GoldenFile.Current.Case("status")) with { Vocabulary = vocabulary };

        Interpretation result = new CommandLanguage().Interpret("zz", context);

        Assert.Equal(EnterAction.Run, result.Enter);
        Assert.Equal(id, result.Top?.Form.Id);
        Assert.Equal(source, result.Top?.Source);
    }

    // Interpret runs on every keystroke, so every prefix of every golden line, and lines that are
    // nothing but punctuation, must interpret without throwing.
    [Fact]
    public void Every_prefix_of_every_golden_line_interprets()
    {
        var language = new CommandLanguage();
        string[] odd = ["", " ", "?", "? ", "\"", "\"abc", "\"\"", "&&", "&& ||", "#", "#0", "#999", "To", "ToHere", "=", "-", "--", "/", "\\", "..", "Run", "Run \"", "$env:", "| x"];
        foreach (GoldenCase golden in GoldenFile.Current.Cases)
        {
            ParseContext context = LanguageTestHost.Context(golden);
            foreach (string line in odd.Concat(Enumerable.Range(0, golden.Input.Length + 1).Select(n => golden.Input[..n])))
            {
                Interpretation result = language.Interpret(line, context);
                Assert.NotNull(result);
            }
        }
    }
}
