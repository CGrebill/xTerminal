using System.Globalization;
using System.Text;
using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Diagnosers;
using BenchmarkDotNet.Reports;
using BenchmarkDotNet.Running;
using XTerminal.Bench;
using XTerminal.Core.Language;

namespace XTerminal.Benchmarks;

/// <summary>Runs the benchmarks and writes <c>benchmarks.&lt;label&gt;.md</c> and <c>.json</c> to the results folder.
/// BenchmarkDotNet's own artifacts go to <c>bench/results/raw/</c>, which git ignores.</summary>
internal static class Program
{
    private static readonly string Usage = """
        Usage: dotnet run -c Release --project bench/XTerminal.Benchmarks -- [--label <label>] [--results <folder>] [BenchmarkDotNet options]
          --label     names the result files (lowercase letters, digits, hyphens); default: local
          --results   the results folder; default: bench/results
          Every other option goes to BenchmarkDotNet, for example --filter '*Tokenize*' or --job short.
        """;

    public static int Main(string[] args)
    {
        string label = BenchResults.DefaultLabel;
        string? results = null;
        var rest = new List<string>();
        for (int i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--label" when i + 1 < args.Length:
                    label = args[++i];
                    break;
                case "--results" when i + 1 < args.Length:
                    results = args[++i];
                    break;
                case "--help" or "-h" or "-?":
                    Console.WriteLine(Usage);
                    return 0;
                default:
                    rest.Add(args[i]);
                    break;
            }
        }

        if (!BenchResults.IsValidLabel(label))
        {
            Console.Error.WriteLine($"The label '{label}' isn't valid: use lowercase letters, digits and hyphens.");
            return 2;
        }

        string folder = BenchResults.ResultsFolder(results);
        IConfig config = DefaultConfig.Instance
            .AddDiagnoser(MemoryDiagnoser.Default)
            .WithArtifactsPath(Path.Combine(folder, "raw", "benchmarks"))
            .WithOptions(ConfigOptions.JoinSummary);

        Summary[] summaries = BenchmarkRunner.Run(typeof(Program).Assembly, config, [.. rest]);
        BenchmarkRow[] rows = [.. summaries.SelectMany(s => s.Reports).Select(Row)];
        if (rows.Length == 0)
        {
            Console.Error.WriteLine("No benchmark ran (check --filter).");
            return 1;
        }

        var result = new BenchmarkResult(RunEnvironment.Current(label, typeof(CommandLanguage).Assembly), rows);
        (string json, string md) = BenchResults.Write(folder, "benchmarks", label, result, Markdown(result));
        Console.WriteLine($"Wrote {BenchResults.Display(md)} and {BenchResults.Display(json)}.");
        return rows.All(r => r.MeanNs is not null) ? 0 : 1;
    }

    private static BenchmarkRow Row(BenchmarkReport report)
    {
        string method = report.BenchmarkCase.Descriptor.WorkloadMethod.Name;
        OperationUnits units = Units.For(method);
        var statistics = report.ResultStatistics;
        return new BenchmarkRow(
            report.BenchmarkCase.Descriptor.Type.Name,
            method,
            report.BenchmarkCase.Job.DisplayInfo,
            units.Count,
            units.Unit,
            statistics?.Mean,
            statistics?.Median,
            statistics?.Percentiles.P95,
            statistics?.StandardDeviation,
            statistics?.Mean / units.Count,
            report.GcStats.GetBytesAllocatedPerOperation(report.BenchmarkCase));
    }

    private static string Markdown(BenchmarkResult result)
    {
        var text = new StringBuilder();
        text.AppendLine(CultureInfo.InvariantCulture, $"# Benchmarks: {result.Environment.Label}");
        text.AppendLine();
        text.AppendLine("BenchmarkDotNet (architecture §10.7 Performance row). One operation covers the units shown; " +
            "\"per unit\" divides the mean by them. Times are the mean, median and p95 of BenchmarkDotNet's iteration means. " +
            "Written by `bench/XTerminal.Benchmarks`.");
        text.AppendLine();
        text.AppendLine("| Benchmark | Units per op | Mean | Median | P95 | Per unit | Allocated per op |");
        text.AppendLine("| --- | --- | --- | --- | --- | --- | --- |");
        foreach (BenchmarkRow row in result.Benchmarks)
        {
            text.AppendLine(CultureInfo.InvariantCulture, $"| {row.Class}.{row.Method} | {row.Units} {row.Unit}{(row.Units == 1 ? string.Empty : "s")} | " +
                $"{Time(row.MeanNs)} | {Time(row.MedianNs)} | {Time(row.P95Ns)} | {Time(row.MeanPerUnitNs)} | {Bytes(row.AllocatedBytesPerOp)} |");
        }

        text.AppendLine();
        text.AppendLine("| Environment | |");
        text.AppendLine("| --- | --- |");
        foreach (string line in result.Environment.MarkdownRows())
        {
            text.AppendLine(line);
        }

        text.AppendLine(CultureInfo.InvariantCulture, $"| Job | {string.Join(", ", result.Benchmarks.Select(b => b.Job).Distinct())} |");
        return text.ToString();
    }

    private static string Time(double? ns) => ns switch
    {
        null => "not measured",
        < 1_000 => $"{BenchResults.Number(ns.Value, "F1")} ns",
        < 1_000_000 => $"{BenchResults.Number(ns.Value / 1_000, "F2")} µs",
        _ => $"{BenchResults.Number(ns.Value / 1_000_000, "F3")} ms",
    };

    private static string Bytes(long? bytes) => bytes switch
    {
        null => "n/a",
        < 1024 => $"{bytes} B",
        < 1024 * 1024 => $"{BenchResults.Number(bytes.Value / 1024.0, "F1")} KB",
        _ => $"{BenchResults.Number(bytes.Value / (1024.0 * 1024.0), "F2")} MB",
    };
}

/// <summary>The benchmarks result file.</summary>
/// <param name="Environment">Where the run happened.</param>
/// <param name="Benchmarks">One row per benchmark.</param>
internal sealed record BenchmarkResult(RunEnvironment Environment, IReadOnlyList<BenchmarkRow> Benchmarks);

/// <summary>One benchmark's numbers. Times are in nanoseconds per operation; null when the benchmark failed.</summary>
/// <param name="Class">The benchmark class.</param>
/// <param name="Method">The benchmark method.</param>
/// <param name="Job">BenchmarkDotNet's job.</param>
/// <param name="Units">How many units one operation covers.</param>
/// <param name="Unit">The unit.</param>
/// <param name="MeanNs">The mean.</param>
/// <param name="MedianNs">The median.</param>
/// <param name="P95Ns">The 95th percentile of the iteration means.</param>
/// <param name="StdDevNs">The standard deviation.</param>
/// <param name="MeanPerUnitNs">The mean divided by the units.</param>
/// <param name="AllocatedBytesPerOp">Bytes allocated per operation.</param>
internal sealed record BenchmarkRow(
    string Class,
    string Method,
    string Job,
    int Units,
    string Unit,
    double? MeanNs,
    double? MedianNs,
    double? P95Ns,
    double? StdDevNs,
    double? MeanPerUnitNs,
    long? AllocatedBytesPerOp);
