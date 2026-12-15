using System.Globalization;
using System.Text;
using XTerminal.Bench;
using XTerminal.Core.Language;

namespace XTerminal.Latency;

/// <summary>The latency result file.</summary>
/// <param name="Environment">Where the run happened.</param>
/// <param name="Startup">The startup result, or null when skipped.</param>
/// <param name="Keystroke">The keystroke result, or null when skipped.</param>
/// <param name="Flood">The flood result, or null unless <c>--flood</c> was given.</param>
internal sealed record LatencyResult(RunEnvironment Environment, StartupResult? Startup, KeystrokeResult? Keystroke, FloodResult? Flood);

/// <summary>Measures startup and keystroke latency of the Console window and writes
/// <c>latency.&lt;label&gt;.md</c> and <c>.json</c> to the results folder.</summary>
internal static class Program
{
    private static readonly string Usage = """
        Usage: dotnet run -c Release --project bench/XTerminal.Latency -- [options]
          --label <label>     names the result files (lowercase letters, digits, hyphens); default: local
          --results <folder>  the results folder; default: bench/results
          --app <path>        xTerminal.exe to launch; default: the Release build in src/XTerminal.App/bin
          --runs <n>          counted startup runs; default: 10
          --warmup <n>        startup runs made first and not counted; default: 1
          --rounds <n>        times every line is typed after a warm-up round; default: 20
          --skip-startup      don't measure startup
          --skip-keystroke    don't measure keystroke latency
          --flood             also measure keystrokes while a program floods its block (headless; build plan 7.6)
          --flood-seconds <n> how long the program floods; default: 1
          --flood-rate <n>    MB per second it tries to write; default: 50. Seconds x rate stays under 60 MB, below the
                              block's 64 MB text cap
        Exits with 1 when a part that was asked for couldn't be measured.
        """;

    public static async Task<int> Main(string[] args)
    {
        string label = BenchResults.DefaultLabel;
        string? results = null;
        string? app = null;
        int runs = 10, warmup = 1, rounds = 20;
        bool startup = true, keystroke = true, flood = false;
        double floodSeconds = 1, floodRate = 50;
        try
        {
            for (int i = 0; i < args.Length; i++)
            {
                string Next() => i + 1 < args.Length ? args[++i] : throw new FormatException($"{args[i]} needs a value.");
                int Count(int min) => int.Parse(Next(), NumberStyles.None, CultureInfo.InvariantCulture) is var n && n >= min
                    ? n : throw new FormatException($"{args[i - 1]} needs a number of at least {min}.");
                switch (args[i])
                {
                    case "--label": label = Next(); break;
                    case "--results": results = Next(); break;
                    case "--app": app = Path.GetFullPath(Next()); break;
                    case "--runs": runs = Count(1); break;
                    case "--warmup": warmup = Count(0); break;
                    case "--rounds": rounds = Count(1); break;
                    case "--skip-startup": startup = false; break;
                    case "--skip-keystroke": keystroke = false; break;
                    case "--flood": flood = true; break;
                    case "--flood-seconds": floodSeconds = Count(1); break;
                    case "--flood-rate": floodRate = Count(1); break;
                    case "--help" or "-h" or "-?":
                        Console.WriteLine(Usage);
                        return 0;
                    default: throw new FormatException($"Unknown option '{args[i]}'.");
                }
            }
        }
        catch (FormatException e)
        {
            Console.Error.WriteLine(e.Message);
            Console.Error.WriteLine(Usage);
            return 2;
        }

        if (floodSeconds * floodRate >= 60)
        {
            Console.Error.WriteLine("--flood-seconds x --flood-rate must stay under 60 MB, below the block's 64 MB text cap.");
            return 2;
        }

        if (!BenchResults.IsValidLabel(label))
        {
            Console.Error.WriteLine($"The label '{label}' isn't valid: use lowercase letters, digits and hyphens.");
            return 2;
        }

        StartupResult? startupResult = null;
        if (startup)
        {
            Console.WriteLine("Startup (xTerminal --startup-probe):");
            startupResult = await StartupLatency.MeasureAsync(app ?? StartupLatency.DefaultApp(), runs, warmup);
            Console.WriteLine(startupResult.Measured ? "  done." : $"  not measured: {startupResult.Reason}");
        }

        KeystrokeResult? keystrokeResult = null;
        if (keystroke)
        {
            Console.WriteLine("Keystroke to strip update (headless):");
            keystrokeResult = await KeystrokeLatency.MeasureAsync(rounds);
            Console.WriteLine(keystrokeResult.Measured ? "  done." : $"  not measured: {keystrokeResult.Reason}");
        }

        FloodResult? floodResult = null;
        if (flood)
        {
            Console.WriteLine($"Keystrokes while a program floods its block at {floodRate} MB/s (headless):");
            floodResult = await FloodLatency.MeasureAsync(floodSeconds, floodRate);
            Console.WriteLine(floodResult.Measured ? "  done." : $"  not measured: {floodResult.Reason}");
        }

        var result = new LatencyResult(RunEnvironment.Current(label, typeof(CommandLanguage).Assembly), startupResult, keystrokeResult, floodResult);
        string folder = BenchResults.ResultsFolder(results);
        (string json, string md) = BenchResults.Write(folder, "latency", label, result, Markdown(result));
        Console.WriteLine($"Wrote {BenchResults.Display(md)} and {BenchResults.Display(json)}.");
        return startupResult is { Measured: false } || keystrokeResult is { Measured: false } || floodResult is { Measured: false } ? 1 : 0;
    }

    private static string Markdown(LatencyResult result)
    {
        var text = new StringBuilder();
        void Line(string line = "") => text.AppendLine(line);
        static string Ms(double value) => BenchResults.Number(value, value < 10 ? "F3" : value < 100 ? "F1" : "F0") + " ms";
        static string Mb(double value) => BenchResults.Number(value, "F1") + " MB";

        Line($"# Latency: {result.Environment.Label}");
        Line();
        Line("Startup and keystroke latency of the Console window (roadmap M0 exit criterion 5; targets: architecture §10.6, " +
            "D-022). Written by `bench/XTerminal.Latency`. Percentiles interpolate between closest ranks. The targets are for the " +
            "owner's machine and a self-contained ReadyToRun build; numbers from elsewhere are not go-bar measurements.");

        if (result.Startup is { } startup)
        {
            Line();
            Line("## Startup");
            Line();
            if (!startup.Measured || startup.StartupMs is null || startup.WorkingSetMb is null)
            {
                Line($"Not measured: {startup.Reason}");
            }
            else
            {
                Line($"`{startup.App}` (**{startup.Build}**), `--startup-probe`: time from process start to the first rendered " +
                    $"frame and the working set then. {startup.Runs.Count} counted runs after {startup.WarmupRuns} warm-up run(s).");
                Line();
                Line("| Metric | Median | P95 | Min | Max | Target |");
                Line("| --- | --- | --- | --- | --- | --- |");
                Distribution ms = startup.StartupMs, mb = startup.WorkingSetMb;
                Line($"| Startup to first frame | {Ms(ms.Median)} | {Ms(ms.P95)} | {Ms(ms.Min)} | {Ms(ms.Max)} | < 500 ms (warm start to input ready) |");
                Line($"| Working set at first frame | {Mb(mb.Median)} | {Mb(mb.P95)} | {Mb(mb.Min)} | {Mb(mb.Max)} | none: not the idle case (the idle aim, about 150 MB, is for one Console with 500 blocks, D-082) |");
            }

            if (startup.Runs.Count > 0)
            {
                Line();
                Line("| Run | Startup | Working set | Exit |");
                Line("| --- | --- | --- | --- |");
                foreach (StartupRun run in startup.Runs)
                {
                    Line(run.Error is not null
                        ? $"| {run.Run} | failed: {run.Error} | | {run.ExitCode?.ToString(CultureInfo.InvariantCulture) ?? "killed"} |"
                        : $"| {run.Run} | {Ms(run.StartupMs!.Value)} | {Mb(run.WorkingSetMb!.Value)} | {run.ExitCode} |");
                }
            }
        }

        if (result.Keystroke is { } keystroke)
        {
            Line();
            Line("## Keystroke to strip update (headless, not keystroke-to-photon)");
            Line();
            if (!keystroke.Measured || keystroke.InputToStripMs is null || keystroke.InputToFrameMs is null)
            {
                Line($"Not measured: {keystroke.Reason}");
            }
            else
            {
                Line($"Avalonia.Headless with Skia. {keystroke.Lines.Count} lines typed one character per keystroke, " +
                    $"{keystroke.Rounds} rounds after a warm-up round: {keystroke.InputToStripMs.Count} keystrokes. Every keystroke is " +
                    "checked, untimed: when the keystroke returns, the input holds the typed prefix, the Console has interpreted it anew " +
                    "and the strip is Core's strip for it; then a new frame was rendered.");
                Line();
                Line("| Interval | Median | P95 | P99 | Max | Mean | Target |");
                Line("| --- | --- | --- | --- | --- | --- | --- |");
                Distribution strip = keystroke.InputToStripMs, frame = keystroke.InputToFrameMs;
                Line($"| Input to strip text | {Ms(strip.Median)} | {Ms(strip.P95)} | {Ms(strip.P99)} | {Ms(strip.Max)} | {Ms(strip.Mean)} | |");
                Line($"| Input to headless frame | {Ms(frame.Median)} | {Ms(frame.P95)} | {Ms(frame.P99)} | {Ms(frame.Max)} | {Ms(frame.Mean)} | " +
                    "< 16 ms median, < 33 ms p99 (keystroke to painted input, photon) |");
                Line();
                foreach ((string name, string covers) in keystroke.Covers)
                {
                    Line($"- `{name}`: {covers}");
                }
            }
        }

        if (result.Flood is { } flood)
        {
            Line();
            Line("## Keystrokes while a program floods (headless; build plan 7.6, triage miss 6)");
            Line();
            if (!flood.Measured || flood.KeystrokeMs is null)
            {
                Line($"Not measured: {flood.Reason}");
            }
            else
            {
                Line($"A fake program wrote {BenchResults.Number(flood.WrittenMb, "F1")} MB of build-log lines (colour escapes, `\\r` " +
                    $"progress) in {BenchResults.Number(flood.Seconds, "F0")} s, aiming at {BenchResults.Number(flood.TargetMbPerSecond, "F0")} MB/s, " +
                    $"into a real captured run shown by the real Console: {flood.Lines} lines. {flood.KeystrokeMs.Count} keystrokes were " +
                    "typed into the Console input meanwhile.");
                Line();
                Line("| Metric | Value | Target |");
                Line("| --- | --- | --- |");
                Distribution keys = flood.KeystrokeMs;
                Line($"| Keystroke to headless frame, median | {Ms(keys.Median)} | < 16 ms (Q9) |");
                Line($"| Keystroke to headless frame, p99 | {Ms(keys.P99)} | |");
                Line($"| Longest frame gap | {Ms(flood.LongestFrameGapMs)} | < 100 ms |");
                Line($"| Pipe high-water mark | {BenchResults.Number(flood.PipeHighWaterKb, "F0")} KB | bounded (the program waits at 1024 KB) |");
                Line($"| Console lag high-water mark | {flood.UiLagHighWaterLines} lines | bounded |");
                Line($"| Drained | {BenchResults.Number(flood.DrainedMbPerSecond, "F1")} MB/s | |");
                Line($"| Working set at the end, peak | {Mb(flood.WorkingSetMb)}, {Mb(flood.PeakWorkingSetMb)} | |");
                Line();
                foreach ((string name, string covers) in flood.Covers)
                {
                    Line($"- `{name}`: {covers}");
                }
            }
        }

        Line();
        Line("| Environment | |");
        Line("| --- | --- |");
        foreach (string row in result.Environment.MarkdownRows())
        {
            Line(row);
        }

        return text.ToString();
    }
}
