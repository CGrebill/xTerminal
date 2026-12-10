using System.Diagnostics;
using System.Globalization;
using System.Text;
using XTerminal.Core;
using XTerminal.Core.Language;
using XTerminal.Core.Tests.Language;

namespace XTerminal.Spikes.Lang;

/// <summary>Spike LANG: reads command lines from files or stdin and prints how each resolves, then a summary.
/// See README.md for the input format and options.</summary>
internal static class Program
{
    internal const string Usage = """
        Usage: LANG [--fixture <name> | --here <folder>] [--user <vocabulary.json>] [--quiet] [<file>...]
          Reads command lines from the files, or from stdin when none is given.
          A line `text<TAB>id` labels the intended command id (or `none`); `//` starts a comment line.
          --fixture <name>  a fixture of LanguageGolden.json (default: app)
          --here <folder>   use the real file system and PATH, with <folder> as Here
          --user <file>     the user's Vocabulary layer (data\vocabulary.json shape)
          --quiet           print only the summary
        """;

    public static int Main(string[] args)
    {
        string fixtureName = "app";
        string? here = null;
        string? userLayer = null;
        bool quiet = false;
        var files = new List<string>();
        for (int i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--fixture" when i + 1 < args.Length:
                    fixtureName = args[++i];
                    break;
                case "--here" when i + 1 < args.Length:
                    here = Path.GetFullPath(args[++i]);
                    break;
                case "--user" when i + 1 < args.Length:
                    userLayer = File.ReadAllText(args[++i]);
                    break;
                case "--quiet":
                    quiet = true;
                    break;
                case "-h" or "--help":
                    Console.WriteLine(Usage);
                    return 0;
                default:
                    files.Add(args[i]);
                    break;
            }
        }

        Console.OutputEncoding = Encoding.UTF8;
        ParseContext context = Context(fixtureName, here, userLayer);
        List<Sample> samples = [.. Read(files)];
        var language = new CommandLanguage();

        // Warm up (JIT, caches), then time each line on its own.
        foreach (Sample sample in samples)
        {
            _ = language.Interpret(sample.Text, context);
        }

        var results = new List<(Sample Sample, Interpretation Result, double Milliseconds)>();
        foreach (Sample sample in samples)
        {
            long start = Stopwatch.GetTimestamp();
            Interpretation result = language.Interpret(sample.Text, context);
            results.Add((sample, result, Stopwatch.GetElapsedTime(start).TotalMilliseconds));
        }

        if (!quiet)
        {
            foreach ((Sample sample, Interpretation result, double ms) in results)
            {
                Print(sample, result, ms);
            }
        }

        Summary(results, here is null ? $"fixture {fixtureName}" : $"real Here {here}");
        return 0;
    }

    private static ParseContext Context(string fixtureName, string? here, string? userLayer)
    {
        var registry = new CommandRegistry();
        foreach (Type type in TestCommands.All)
        {
            registry.Add(type);
        }

        IVocabulary vocabulary = VocabularySnapshot.Build(registry, FixtureFile.Packs(), userLayer);
        if (here is not null)
        {
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            return new ParseContext(registry, vocabulary,
                new HereSnapshot(here, home, new RealPaths(here), new RealGit(here), new RealPrograms(), new UnknownPackages(), new NoBlocks()));
        }

        GoldenFixture fixture = FixtureFile.Load(fixtureName);
        return new ParseContext(registry, vocabulary, new HereSnapshot(fixture.Here, fixture.Home, new FakeFileSystem(fixture),
            new FakeGitState(fixture), new FakePrograms(fixture), new FakePackages(fixture), new FakeBlocks(fixture)));
    }

    private static IEnumerable<Sample> Read(List<string> files)
    {
        IEnumerable<string> lines = files.Count == 0 ? ReadStdin() : files.SelectMany(File.ReadLines);
        foreach (string raw in lines)
        {
            if (raw.TrimStart().StartsWith("//", StringComparison.Ordinal) || raw.Trim().Length == 0)
            {
                continue;
            }

            int tab = raw.IndexOf('\t', StringComparison.Ordinal);
            yield return tab < 0 ? new Sample(raw.Trim(), null) : new Sample(raw[..tab].Trim(), raw[(tab + 1)..].Trim());
        }
    }

    private static IEnumerable<string> ReadStdin()
    {
        while (Console.In.ReadLine() is { } line)
        {
            yield return line;
        }
    }

    /// <summary>How the line resolves, in the four groups of the spike report.</summary>
    private static string Group(Interpretation result) => result.Enter switch
    {
        EnterAction.Run or EnterAction.Confirm => "runs",
        EnterAction.Chooser => "chooser",
        EnterAction.Ask => "ai",
        _ => "diagnostic",
    };

    private static void Print(Sample sample, Interpretation result, double ms)
    {
        var text = new StringBuilder();
        text.Append(CultureInfo.InvariantCulture, $"> {sample.Text}");
        if (sample.Expected is not null)
        {
            text.Append(CultureInfo.InvariantCulture, $"    [intended: {sample.Expected}: {(Hit(sample, result) ? "hit" : "MISS")}]");
        }

        text.AppendLine();
        string detail = result.Enter switch
        {
            EnterAction.Run or EnterAction.Confirm => $"{result.Top!.Text}  [{result.Top.Form.Id}, {result.Top.Safety}{(result.Enter == EnterAction.Confirm ? ", confirms" : "")}]",
            EnterAction.Chooser => $"{result.ChooserReason}: {string.Join(" | ", result.Choices.Take(3).Select(c => c.Text))}{(result.Choices.Count > 3 ? $" (+{result.Choices.Count - 3})" : "")}",
            EnterAction.Ask => result.AiRequest ?? string.Empty,
            _ => string.Join(" / ", result.Diagnostics.Select(d => d.Message)),
        };
        text.AppendLine(CultureInfo.InvariantCulture, $"  {Group(result),-10} {detail}   ({ms:0.000} ms)");
        foreach (string line in result.Strip)
        {
            text.AppendLine(CultureInfo.InvariantCulture, $"  | {line}");
        }

        Console.Write(text.ToString());
    }

    /// <summary>The go bar's test (roadmap Spike LANG): the intended id is the top candidate or in the chooser's top three.</summary>
    private static bool Hit(Sample sample, Interpretation result)
    {
        if (string.Equals(sample.Expected, "none", StringComparison.OrdinalIgnoreCase))
        {
            return result.Enter is not (EnterAction.Run or EnterAction.Confirm);
        }

        return result.Enter == EnterAction.Chooser
            ? result.Choices.Take(3).Any(c => c.Form.Id == sample.Expected)
            : result.Top?.Form.Id == sample.Expected;
    }

    private static void Summary(List<(Sample Sample, Interpretation Result, double Milliseconds)> results, string where)
    {
        int count = results.Count;
        Console.WriteLine();
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"== Spike LANG summary: {count} lines, {where}"));
        if (count == 0)
        {
            return;
        }

        string Percent(int n) => string.Create(CultureInfo.InvariantCulture, $"{n,5} ({100.0 * n / count,5:0.0}%)");
        foreach (string group in new[] { "runs", "chooser", "diagnostic", "ai" })
        {
            Console.WriteLine($"  {group,-12}{Percent(results.Count(r => Group(r.Result) == group))}");
        }

        Console.WriteLine($"  {"has a top",-12}{Percent(results.Count(r => r.Result.Top is not null))}  (a top candidate exists, runnable or not)");
        foreach (IGrouping<ChooserReason?, (Sample, Interpretation Result, double)> reason in results
            .Where(r => r.Result.Enter == EnterAction.Chooser).GroupBy(r => r.Result.ChooserReason).OrderByDescending(g => g.Count()))
        {
            Console.WriteLine($"    chooser: {reason.Key,-16}{Percent(reason.Count())}");
        }

        List<(Sample Sample, Interpretation Result, double)> labelled = [.. results.Where(r => r.Sample.Expected is not null)];
        if (labelled.Count > 0)
        {
            int hits = labelled.Count(r => Hit(r.Sample, r.Result));
            Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"  intended id top or in chooser top 3: {hits} of {labelled.Count} labelled ({100.0 * hits / labelled.Count:0.0}%; go bar 90%)"));
        }

        double[] times = [.. results.Select(r => r.Milliseconds).Order()];
        double Quantile(double q) => times[Math.Min(times.Length - 1, (int)Math.Ceiling(q * times.Length) - 1)];
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"  parse+classify ms: mean {times.Average():0.000}, p50 {Quantile(0.5):0.000}, p95 {Quantile(0.95):0.000}, p99 {Quantile(0.99):0.000}, max {times[^1]:0.000}; over 2 ms: {times.Count(t => t > 2)} (go bar < 2 ms)"));
        (Sample slowest, _, double worst) = results.MaxBy(r => r.Milliseconds);
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"  slowest: {worst:0.000} ms  {slowest.Text}"));
    }

    private sealed record Sample(string Text, string? Expected);
}
