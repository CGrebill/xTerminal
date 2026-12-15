using System.Diagnostics;
using System.Globalization;
using System.Reflection.PortableExecutable;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using XTerminal.Bench;

namespace XTerminal.Latency;

/// <summary>One <c>--startup-probe</c> run.</summary>
/// <param name="Run">The run number, from 1; warm-up runs are not listed.</param>
/// <param name="ExitCode">The process's exit code, or null when it was killed after the timeout.</param>
/// <param name="StartupMs">From process start to the first rendered frame, as the probe reports it; null when the run failed.</param>
/// <param name="WorkingSetMb">The working set at that moment; null when the run failed.</param>
/// <param name="Error">Why the run failed, or null.</param>
internal sealed record StartupRun(int Run, int? ExitCode, double? StartupMs, double? WorkingSetMb, string? Error);

/// <summary>The startup result. Every number is null when nothing was measured; <see cref="Reason"/> says why.</summary>
/// <param name="Measured">True when every run produced numbers.</param>
/// <param name="Reason">Why the startup wasn't measured, or null.</param>
/// <param name="App">The app that was launched, relative to the repository when inside it.</param>
/// <param name="Build">The app's build: framework-dependent or self-contained, ReadyToRun or IL only.</param>
/// <param name="WarmupRuns">Runs made first and not counted (they warm the disk cache: the target is a warm start).</param>
/// <param name="Runs">The counted runs.</param>
/// <param name="StartupMs">The startup times of the successful runs.</param>
/// <param name="WorkingSetMb">The working sets of the successful runs, in MB.</param>
internal sealed record StartupResult(
    bool Measured,
    string? Reason,
    string? App,
    string? Build,
    int WarmupRuns,
    IReadOnlyList<StartupRun> Runs,
    Distribution? StartupMs,
    Distribution? WorkingSetMb);

/// <summary>Launches <c>xTerminal.exe --startup-probe</c> several times and collects what it prints
/// (<c>startup-ms=… working-set-mb=…</c>, src/XTerminal.App/StartupProbe.cs).</summary>
internal static partial class StartupLatency
{
    private static readonly TimeSpan RunTimeout = TimeSpan.FromSeconds(90);

    [GeneratedRegex(@"startup-ms=(?<ms>[0-9.]+) working-set-mb=(?<mb>[0-9.]+)")]
    private static partial Regex ProbeLine();

    /// <summary>The app's default path: the Release build of src/XTerminal.App, or null when there is none.</summary>
    public static string? DefaultApp()
    {
        if (BenchResults.RepositoryRoot() is not { } root)
        {
            return null;
        }

        string name = OperatingSystem.IsWindows() ? "xTerminal.exe" : "xTerminal";
        string path = Path.Combine(root, "src", "XTerminal.App", "bin", "Release", "net11.0-windows", name);
        return File.Exists(path) ? path : null;
    }

    /// <summary>Measures the app.</summary>
    /// <param name="app">The app's path, or null when none was given or found.</param>
    /// <param name="runs">The counted runs.</param>
    /// <param name="warmup">The warm-up runs.</param>
    public static async Task<StartupResult> MeasureAsync(string? app, int runs, int warmup)
    {
        if (app is null || !File.Exists(app))
        {
            return NotMeasured(app, warmup, app is null
                ? "No app: build src/XTerminal.App in Release or pass --app <path to xTerminal.exe>."
                : $"The app {BenchResults.Display(app)} doesn't exist.");
        }

        if (OperatingSystem.IsLinux() && string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DISPLAY"))
            && string.IsNullOrEmpty(Environment.GetEnvironmentVariable("WAYLAND_DISPLAY")))
        {
            return NotMeasured(app, warmup, "No display: on Linux run the harness under xvfb-run.");
        }

        string build = DescribeBuild(app);
        for (int i = 0; i < warmup; i++)
        {
            StartupRun warm = await RunOnceAsync(app, 0);
            Console.WriteLine($"  warm-up: {Describe(warm)}");
        }

        var results = new List<StartupRun>();
        for (int i = 1; i <= runs; i++)
        {
            StartupRun run = await RunOnceAsync(app, i);
            Console.WriteLine($"  run {i}: {Describe(run)}");
            results.Add(run);
        }

        StartupRun[] good = [.. results.Where(r => r.StartupMs is not null)];
        bool measured = good.Length == results.Count;
        return new StartupResult(
            measured,
            measured ? null : $"{results.Count - good.Length} of {results.Count} runs failed.",
            BenchResults.Display(app),
            build,
            warmup,
            results,
            measured ? Distribution.Of(good.Select(r => r.StartupMs!.Value)) : null,
            measured ? Distribution.Of(good.Select(r => r.WorkingSetMb!.Value)) : null);
    }

    private static StartupResult NotMeasured(string? app, int warmup, string reason) =>
        new(false, reason, app is null ? null : BenchResults.Display(app), null, warmup, [], null, null);

    private static string Describe(StartupRun run) => run.Error ?? string.Create(
        CultureInfo.InvariantCulture, $"startup {run.StartupMs:F0} ms, working set {run.WorkingSetMb:F1} MB");

    private static async Task<StartupRun> RunOnceAsync(string app, int number)
    {
        var start = new ProcessStartInfo(app, "--startup-probe")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            WorkingDirectory = Path.GetDirectoryName(Path.GetFullPath(app))!,
        };

        // A framework-dependent apphost finds the runtime through DOTNET_ROOT when it isn't installed globally.
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DOTNET_ROOT")))
        {
            start.Environment["DOTNET_ROOT"] = Path.GetFullPath(Path.Combine(RuntimeEnvironment.GetRuntimeDirectory(), "..", "..", ".."));
        }

        using var process = Process.Start(start) ?? throw new InvalidOperationException($"Couldn't start {app}.");
        Task<string> output = process.StandardOutput.ReadToEndAsync();
        Task<string> error = process.StandardError.ReadToEndAsync();
        using var timeout = new CancellationTokenSource(RunTimeout);
        try
        {
            await process.WaitForExitAsync(timeout.Token);
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            await process.WaitForExitAsync();
            return new StartupRun(number, null, null, null, $"no exit within {RunTimeout.TotalSeconds:F0} s; killed");
        }

        string stdout = await output;
        string stderr = await error;
        Match match = ProbeLine().Match(stdout);
        if (process.ExitCode != 0 || !match.Success)
        {
            string first = (stderr + "\n" + stdout).Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .FirstOrDefault() ?? "no output";
            return new StartupRun(number, process.ExitCode, null, null, $"exit {process.ExitCode}: {first}");
        }

        return new StartupRun(
            number,
            process.ExitCode,
            double.Parse(match.Groups["ms"].Value, CultureInfo.InvariantCulture),
            double.Parse(match.Groups["mb"].Value, CultureInfo.InvariantCulture),
            null);
    }

    /// <summary>Framework-dependent or self-contained (from the runtimeconfig), ReadyToRun or IL only (from the
    /// managed native header of xTerminal.dll).</summary>
    private static string DescribeBuild(string app)
    {
        string folder = Path.GetDirectoryName(Path.GetFullPath(app))!;
        string config = Path.Combine(folder, "xTerminal.runtimeconfig.json");
        string deployment = !File.Exists(config) ? "unknown deployment"
            : File.ReadAllText(config).Contains("\"includedFrameworks\"", StringComparison.Ordinal) ? "self-contained"
            : "framework-dependent";

        string code = "unknown code";
        string dll = Path.Combine(folder, "xTerminal.dll");
        if (File.Exists(dll))
        {
            using FileStream stream = File.OpenRead(dll);
            using var pe = new PEReader(stream);
            code = pe.PEHeaders.CorHeader?.ManagedNativeHeaderDirectory.Size > 0 ? "ReadyToRun" : "IL only (JIT)";
        }

        return $"{deployment}, {code}";
    }
}
