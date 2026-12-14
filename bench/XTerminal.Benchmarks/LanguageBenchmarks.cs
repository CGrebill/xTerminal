using BenchmarkDotNet.Attributes;
using XTerminal.Core;
using XTerminal.Core.Language;
using XTerminal.Core.Tests.Language;

namespace XTerminal.Benchmarks;

// Benchmark classes are public and not sealed: BenchmarkDotNet generates a class that derives from each one.
// Every method returns a value, so the work can't be optimized away. Units (what one operation covers) are in
// Units.cs; the result files divide by them.

/// <summary><c>Interpret</c> (architecture §4.3: tokenize, dispatch, bind, spellings, the Enter rule, the strip) on
/// every line of the golden corpus. §10.6 target: parse + classify &lt; 2 ms per keystroke.</summary>
[MemoryDiagnoser]
public class InterpretBenchmarks
{
    private readonly CommandLanguage _language = new();
    private (string Line, ParseContext Context)[] _lines = [];

    [GlobalSetup]
    public void Setup() => _lines = GoldenCorpus.LinesWithContexts();

    /// <summary>One operation interprets every golden line once.</summary>
    [Benchmark]
    public int InterpretGoldenCorpus()
    {
        int strip = 0;
        foreach ((string line, ParseContext context) in _lines)
        {
            strip += _language.Interpret(line, context).Strip.Count;
        }

        return strip;
    }
}

/// <summary>The tokenizer (architecture §4.1) on every line of the golden corpus.</summary>
[MemoryDiagnoser]
public class TokenizerBenchmarks
{
    private IReadOnlyList<string> _lines = [];

    [GlobalSetup]
    public void Setup() => _lines = GoldenCorpus.Lines();

    /// <summary>One operation splits every golden line once.</summary>
    [Benchmark]
    public int TokenizeGoldenCorpus()
    {
        int tokens = 0;
        foreach (string line in _lines)
        {
            tokens += Tokenizer.Split(line).Tokens.Count;
        }

        return tokens;
    }
}

/// <summary>Building the Vocabulary snapshot (architecture §4.5): parse the packs and the user's layer, run the XT0108
/// checks, sort the spelling rows. The build is eager: nothing is deferred to the first lookup.</summary>
[MemoryDiagnoser]
public class VocabularyBenchmarks
{
    private CommandRegistry _registry = new();
    private IReadOnlyList<string> _packs = [];
    private string? _userLayer;

    [GlobalSetup]
    public void Setup()
    {
        _registry = LanguageTestHost.Registry();
        _packs = GoldenCorpus.Packs;
        _userLayer = GoldenCorpus.LargestUserLayer();
    }

    /// <summary>The test registry and the fixture packs, no user layer.</summary>
    [Benchmark]
    public IVocabulary BuildSnapshot() => VocabularySnapshot.Build(_registry, _packs, userLayer: null);

    /// <summary>The same with the corpus's largest user layer (renamed words, user spellings).</summary>
    [Benchmark]
    public IVocabulary BuildSnapshotWithUserLayer() => VocabularySnapshot.Build(_registry, _packs, _userLayer);
}
