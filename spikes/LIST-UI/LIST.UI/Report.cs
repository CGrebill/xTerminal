using System.Diagnostics;
using System.Globalization;
using System.Text;
using XTerminal.Spikes.List.Measure;

namespace XTerminal.Spikes.List;

/// <summary>
/// The one command: starts this executable again for every measurement (startup runs, one bench process per
/// configuration because the composition mode is fixed per process, and the headless run) and writes one
/// Markdown report. It prints numbers next to the go bars and never a verdict.
/// </summary>
public static class Report
{
    private static readonly string[] PassThrough =
        ["keys", "key-interval", "flood-mbps", "cap-mb", "blocks", "table-rows", "scroll-seconds", "inject", "segment-lines", "region-lines", "flood-seconds"];

    public static int Run(Args args)
    {
        var windows = OperatingSystem.IsWindows();
        var stamp = DateTime.Now.ToString("yyyyMMdd-HHmm", CultureInfo.InvariantCulture);
        var output = Path.GetFullPath(args.Get("out", $"LIST-{(windows ? "windows" : "linux")}-{stamp}.md"));
        var work = Directory.CreateTempSubdirectory("xterminal-list-").FullName;
        var configs = args.Get("configs", windows
            ? "Performance=lowlatency:opaque:segments;Performance, region=lowlatency:opaque:region;Glass=winui:acrylic:segments;Glass, composition swap chain=winui-swapchain:acrylic:segments;Composition, opaque=winui:opaque:segments"
            : "Default=default:opaque:segments")
            .Split(';', StringSplitOptions.RemoveEmptyEntries)
            .Select(c => c.Split('=', 2))
            .Select(c => (Label: c[0], Parts: c[1].Split(':')))
            .ToList();
        var startupModes = args.Get("startup-configs", windows ? "lowlatency,winui" : "default").Split(',', StringSplitOptions.RemoveEmptyEntries);
        var startupRuns = args.Count("startup-runs", 10);
        var extra = PassThrough.Where(args.Has).SelectMany(name => new[] { "--" + name, args.Get(name, "") }).ToList();

        var md = new StringBuilder();
        md.AppendLine(CultureInfo.InvariantCulture, $"# Spike LIST and S-08 (GPU and latency parts): {(windows ? "Windows" : RuntimeEnvironment())} run, {DateTime.Now:yyyy-MM-dd HH:mm}");
        md.AppendLine();
        if (args.Has("container"))
        {
            md.AppendLine("> **Container result (Linux, no GPU) - not the owner's machine; no go/no-go verdict.**");
            md.AppendLine();
        }

        md.AppendLine("Numbers only. Compare them with the go bars yourself; this report gives no verdict.");
        md.AppendLine();
        md.AppendLine("| Machine | |");
        md.AppendLine("| --- | --- |");
        foreach (var (name, value) in MachineInfo.Describe())
        {
            md.AppendLine(CultureInfo.InvariantCulture, $"| {name} | {value} |");
        }

        if (args.Get("note") is { Length: > 0 } note)
        {
            md.AppendLine(CultureInfo.InvariantCulture, $"| Note | {note} |");
        }

        md.AppendLine(CultureInfo.InvariantCulture, $"| Command | `{string.Join(' ', args.Raw)}` |");
        md.AppendLine();

        // Startup.
        var startup = new StringBuilder();
        var startupValues = new Dictionary<string, (double Median, double Idle)>();
        startup.AppendLine("## Startup and idle memory");
        startup.AppendLine();
        startup.AppendLine(CultureInfo.InvariantCulture, $"Each run starts this executable with an empty Console. \"Wall\" is from `Process.Start` in the parent to the child's READY line; \"in process\" is from the process start time to the first rendered frame with the input focused. Idle memory is read 3 s later. {startupRuns} runs after one first run, which is shown on its own.");
        startup.AppendLine();
        startup.AppendLine("| Composition | First run: wall / in process | Next runs, wall: median / p95 / max | In process: median | Idle working set / private (median) |");
        startup.AppendLine("| --- | --- | --- | --- | --- |");
        foreach (var mode in startupModes)
        {
            Console.WriteLine($"Startup runs ({mode})...");
            var samples = new List<StartupSample>();
            string? failure = null;
            for (var i = 0; i <= startupRuns && failure is null; i++)
            {
                var sample = RunStartup(mode, out failure);
                if (sample is not null)
                {
                    samples.Add(sample);
                }
            }

            if (failure is not null || samples.Count < 2)
            {
                startup.AppendLine(CultureInfo.InvariantCulture, $"| {mode} | failed: {failure} | | | |");
                continue;
            }

            var next = samples.Skip(1).ToList();
            var wall = next.Select(s => s.WallMs).Order().ToList();
            var idleWs = Stats.Median(next.Select(s => (double)s.WorkingSet));
            var idlePrivate = Stats.Median(next.Select(s => (double)s.PrivateBytes));
            startup.AppendLine(CultureInfo.InvariantCulture, $"| {mode} | {Stats.F(samples[0].WallMs)} / {Stats.F(samples[0].InProcessMs)} ms | {Stats.F(Stats.Percentile(wall, 50))} / {Stats.F(Stats.Percentile(wall, 95))} / {Stats.F(wall[^1])} ms | {Stats.F(Stats.Median(next.Select(s => s.InProcessMs)))} ms | {Stats.Mb((long)idleWs)} / {Stats.Mb((long)idlePrivate)} MB |");
            startupValues[mode] = (Stats.Percentile(wall, 50), idleWs);
        }

        startup.AppendLine();

        // Bench configurations.
        var benches = new StringBuilder();
        var values = new List<(string Label, Dictionary<string, string> Values)>();
        benches.AppendLine("## Bench configurations");
        benches.AppendLine();
        benches.AppendLine("Each configuration runs in its own process: the composition mode is chosen at startup (without fallback, except `default`).");
        benches.AppendLine();
        foreach (var (label, parts) in configs)
        {
            Console.WriteLine($"Bench: {label}...");
            var fragment = Path.Combine(work, $"bench-{values.Count}.md");
            var benchArgs = new List<string> { "bench", "--label", label, "--composition", parts[0], "--window", parts[1], "--text", parts[2], "--out", fragment };
            benchArgs.AddRange(extra);
            var (exitCode, errors) = RunChild(benchArgs, TimeSpan.FromMinutes(20));
            benches.AppendLine(File.Exists(fragment) ? File.ReadAllText(fragment) : $"### {label}\n\nThe bench process exited with {exitCode} and wrote nothing.\n");
            if (exitCode != 0 && errors.Length > 0)
            {
                benches.AppendLine(CultureInfo.InvariantCulture, $"Standard error (last lines):\n\n```\n{Tail(errors, 15)}\n```\n");
            }

            values.Add((label, ReadValues(fragment)));
        }

        // Headless.
        var headless = new StringBuilder();
        Dictionary<string, string> headlessValues = [];
        if (!args.Has("no-headless"))
        {
            Console.WriteLine("Headless...");
            var fragment = Path.Combine(work, "headless.md");
            var (exitCode, errors) = RunChild(["headless", "--out", fragment, .. extra], TimeSpan.FromMinutes(20));
            headless.AppendLine("## Headless (Avalonia.Headless, Skia on the CPU, no display)");
            headless.AppendLine();
            headless.AppendLine("Frames are driven by hand, so these are CPU costs of layout and software rendering per frame, not presented frames, and there is no keystroke-to-photon number here.");
            headless.AppendLine();
            headless.AppendLine(File.Exists(fragment) ? File.ReadAllText(fragment) : $"The headless process exited with {exitCode}:\n\n```\n{Tail(errors, 15)}\n```\n");
            headlessValues = ReadValues(fragment);
        }

        // Summary next to the go bars.
        md.AppendLine("## Measured values next to the go bars");
        md.AppendLine();
        md.AppendLine("Go bars from roadmap M0 (Spike LIST, S-08) and architecture §10.6. Rendered-frame rates count composition batches the render thread finished.");
        md.AppendLine();
        md.AppendLine(CultureInfo.InvariantCulture, $"| Metric | Go bar | {string.Join(" | ", values.Select(v => v.Label))} |");
        md.AppendLine(CultureInfo.InvariantCulture, $"| --- | --- |{string.Concat(values.Select(_ => " --- |"))}");
        void Summary(string metric, string bar, Func<Dictionary<string, string>, string> cell) =>
            md.AppendLine(CultureInfo.InvariantCulture, $"| {metric} | {bar} | {string.Join(" | ", values.Select(v => cell(v.Values)))} |");
        Summary("Keystroke → render during the flood, median / p99 (ms)", "< 16 / < 33", v => $"{Get(v, "key-flood-median")} / {Get(v, "key-flood-p99")}");
        Summary("Control: keystroke → render with a frame callback every frame, no text, median (ms)", "(compare)", v => Get(v, "key-loop-median"));
        Summary("Keystroke → render, idle, median / p99 (ms)", "< 16 / < 33 (§10.6)", v => $"{Get(v, "key-idle-median")} / {Get(v, "key-idle-p99")}");
        Summary("Keystroke → render with the backdrop-blur panel, median (ms)", "(compare)", v => Get(v, "key-overlay-median"));
        Summary("Stripped text drained during the flood (MB/s); longest UI frame gap (ms)", "50 MB/s raw without UI freeze (§10.6)", v => $"{Get(v, "flood-drained-mbps")}; {Get(v, "flood-longest-gap")}");
        Summary("Scrolling the block list: rendered fps; p99 interval (ms)", "60 fps", v => $"{Get(v, "scroll-fps")}; {Get(v, "scroll-p99")}");
        Summary("200k table scrolling: rendered fps; p99 interval (ms)", "60 fps (§10.6)", v => $"{Get(v, "table-fps")}; {Get(v, "table-p99")}");
        Summary("Memory with 500 blocks, idle: working set / private (MB)", "< 150", v => $"{MbValue(v, "idle500-ws")} / {MbValue(v, "idle500-private")}");
        Summary("Actual transparency level", "(compare)", v => Get(v, "actual-transparency"));
        md.AppendLine();
        md.AppendLine("| Startup metric | Go bar | " + string.Join(" | ", startupValues.Keys) + " |");
        md.AppendLine("| --- | --- |" + string.Concat(startupValues.Keys.Select(_ => " --- |")));
        md.AppendLine("| Warm start to input ready, wall median (ms) | < 500 | " + string.Join(" | ", startupValues.Values.Select(v => Stats.F(v.Median))) + " |");
        md.AppendLine("| Idle working set, empty Console (MB) | < 150 | " + string.Join(" | ", startupValues.Values.Select(v => Stats.Mb((long)v.Idle))) + " |");
        md.AppendLine();
        if (headlessValues.Count > 0)
        {
            md.AppendLine(CultureInfo.InvariantCulture, $"Headless (CPU only): 500 blocks working set {MbValue(headlessValues, "idle500-ws")} MB, managed heap after GC {MbValue(headlessValues, "idle500-managed")} MB; flood at 50 MB/s with segments drained {Get(headlessValues, "flood-segments-drained-mbps")} MB/s at {Get(headlessValues, "flood-segments-frame-median")} ms CPU per frame (median); unpaced append throughput with segments {Get(headlessValues, "max-segments-drained-mbps")} MB/s.");
            md.AppendLine();
        }

        md.Append(startup).Append(benches).Append(headless);
        Directory.CreateDirectory(Path.GetDirectoryName(output)!);
        File.WriteAllText(output, md.ToString());
        Directory.Delete(work, recursive: true);
        Console.WriteLine($"Report written to {output}");
        return 0;
    }

    private static string RuntimeEnvironment() => OperatingSystem.IsLinux() ? "Linux" : OperatingSystem.IsMacOS() ? "macOS" : "other OS";

    private static string Get(Dictionary<string, string> values, string key) => values.TryGetValue(key, out var value) ? value : "n/a";

    private static string MbValue(Dictionary<string, string> values, string key) =>
        values.TryGetValue(key, out var value) ? Stats.Mb(long.Parse(value, CultureInfo.InvariantCulture)) : "n/a";

    private static Dictionary<string, string> ReadValues(string fragment) =>
        File.Exists(fragment + ".kv")
            ? File.ReadAllLines(fragment + ".kv").Select(l => l.Split('=', 2)).Where(p => p.Length == 2).ToDictionary(p => p[0], p => p[1])
            : [];

    private static string Tail(string text, int lines) => string.Join('\n', text.Split('\n').TakeLast(lines));

    private static ProcessStartInfo Self(IEnumerable<string> arguments)
    {
        var path = Environment.ProcessPath!;
        var info = new ProcessStartInfo(path) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true };
        if (Path.GetFileNameWithoutExtension(path) == "dotnet")
        {
            info.ArgumentList.Add(typeof(Report).Assembly.Location);
        }

        foreach (var argument in arguments)
        {
            info.ArgumentList.Add(argument);
        }

        return info;
    }

    private static (int ExitCode, string Errors) RunChild(IEnumerable<string> arguments, TimeSpan timeout)
    {
        using var process = Process.Start(Self(arguments))!;
        var errors = process.StandardError.ReadToEndAsync();
        var output = process.StandardOutput.ReadToEndAsync();
        if (!process.WaitForExit(timeout))
        {
            process.Kill(entireProcessTree: true);
            return (-1, "timed out");
        }

        return (process.ExitCode, errors.Result + output.Result);
    }

    private static StartupSample? RunStartup(string composition, out string? failure)
    {
        failure = null;
        var clock = Stopwatch.StartNew();
        using var process = Process.Start(Self(["startup", "--composition", composition]))!;
        var errors = process.StandardError.ReadToEndAsync();
        double wall = 0, inProcess = 0;
        long workingSet = 0, privateBytes = 0;
        // A child that never draws (or hangs) must not hang the report.
        using var watchdog = new Timer(_ => { try { process.Kill(entireProcessTree: true); } catch (InvalidOperationException) { } }, null, TimeSpan.FromSeconds(60), Timeout.InfiniteTimeSpan);
        while (process.StandardOutput.ReadLine() is { } line)
        {
            var parts = line.Split(' ');
            if (parts[0] == "READY")
            {
                wall = clock.Elapsed.TotalMilliseconds;
                inProcess = double.Parse(parts[1], CultureInfo.InvariantCulture);
            }
            else if (parts[0] == "IDLE")
            {
                workingSet = long.Parse(parts[1], CultureInfo.InvariantCulture);
                privateBytes = long.Parse(parts[2], CultureInfo.InvariantCulture);
            }
        }

        if (!process.WaitForExit(TimeSpan.FromSeconds(30)))
        {
            process.Kill(entireProcessTree: true);
        }

        if (wall == 0)
        {
            failure = $"exit code {(process.HasExited ? process.ExitCode : -1)}: {Tail(errors.Result, 5).ReplaceLineEndings(" ")}";
            return null;
        }

        return new StartupSample(wall, inProcess, workingSet, privateBytes);
    }

    private sealed record StartupSample(double WallMs, double InProcessMs, long WorkingSet, long PrivateBytes);
}
