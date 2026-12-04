using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace XTerminal.Spikes.S10.Model;

/// <summary>Options of the whole run (the parent process).</summary>
internal sealed class Options
{
    public string? Model { get; set; }

    public List<string> Modes { get; set; } = OperatingSystem.IsWindows() ? ["full", "partial", "cpu"] : ["cpu"];

    /// <summary>Layers on the GPU in partial mode. About half of Gemma 4 E2B's 35 layers.</summary>
    public int PartialLayers { get; set; } = 18;

    public uint ContextSize { get; set; } = 4096;

    public int? Threads { get; set; }

    public int GenTokens { get; set; } = 128;

    public int Runs { get; set; } = 3;

    public int EvalLimit { get; set; } = int.MaxValue;

    public bool NoGrammarEval { get; set; } = true;

    public bool Hash { get; set; } = true;

    public string? Out { get; set; }

    public string? Note { get; set; }
}

/// <summary>Runs each mode in a child process and merges their sections into one Markdown report.</summary>
internal static class Report
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>The package version pinned in S10.Model.csproj (the assembly itself carries no version).</summary>
    internal const string LlamaSharpPackage = "0.30.0";

    public static async Task<int> RunAsync(Options o)
    {
        var model = Path.GetFullPath(o.Model!);
        var work = Path.Combine(Path.GetTempPath(), $"s10-{Environment.ProcessId}");
        Directory.CreateDirectory(work);
        var md = new StringBuilder();
        var started = DateTime.UtcNow;

        string hash = "not computed (--no-hash)";
        if (o.Hash)
        {
            Console.WriteLine("[S-10] hashing the model file...");
            await using var stream = File.OpenRead(model);
            hash = Convert.ToHexStringLower(await SHA256.HashDataAsync(stream).ConfigureAwait(false));
        }

        var summaries = new List<ModeSummary>();
        var sections = new StringBuilder();
        for (var i = 0; i < o.Modes.Count; i++)
        {
            var mode = o.Modes[i];
            var section = Path.Combine(work, $"{mode}.md");
            var summary = Path.Combine(work, $"{mode}.json");
            var (backend, layers) = mode switch
            {
                "full" => ("vulkan", 999),
                "partial" => ("vulkan", o.PartialLayers),
                "cpu" => ("cpu", 0),
                _ => throw new ArgumentException($"Unknown mode '{mode}' (full, partial, cpu)."),
            };
            var args = new List<string>
            {
                "--child", mode, "--backend", backend, "--gpu-layers", layers.ToString(Inv), "--model", model,
                "--ctx", o.ContextSize.ToString(Inv), "--gen-tokens", o.GenTokens.ToString(Inv), "--runs", o.Runs.ToString(Inv),
                "--eval-limit", o.EvalLimit.ToString(Inv), "--section", section, "--summary", summary,
            };
            if (o.Threads is { } t)
            {
                args.AddRange(["--threads", t.ToString(Inv)]);
            }

            if (!o.NoGrammarEval)
            {
                args.Add("--skip-no-grammar");
            }

            if (i == 0)
            {
                args.Add("--chat-client");
            }

            Console.WriteLine($"[S-10] mode {mode}: {backend} backend, {layers} GPU layers...");
            var exit = await RunChildAsync(args).ConfigureAwait(false);
            if (exit == 0 && File.Exists(section) && File.Exists(summary))
            {
                sections.Append(await File.ReadAllTextAsync(section).ConfigureAwait(false));
                summaries.Add(JsonSerializer.Deserialize<ModeSummary>(await File.ReadAllTextAsync(summary).ConfigureAwait(false))!);
            }
            else if (File.Exists(section))
            {
                sections.Append(await File.ReadAllTextAsync(section).ConfigureAwait(false));
            }
            else
            {
                sections.AppendLine(Inv, $"## Mode `{mode}`").AppendLine();
                sections.AppendLine(Inv, $"Failed: the child process exited with code {exit}. Its console output has the error.").AppendLine();
            }
        }

        md.AppendLine("# Spike S-10: local model (harness output)");
        md.AppendLine();
        md.AppendLine("Written by `spikes/S10-Model`. Evidence only: the go bars (AQ-73) are shown for reference and this report gives no verdict.");
        md.AppendLine();
        md.AppendLine("| | |");
        md.AppendLine("| --- | --- |");
        md.AppendLine(Inv, $"| Date (UTC) | {started:yyyy-MM-dd HH:mm} |");
        md.AppendLine(Inv, $"| Machine | {RuntimeInformation.OSDescription}, {RuntimeInformation.OSArchitecture}; {CpuName()}; {Environment.ProcessorCount} logical processors; {GC.GetGCMemoryInfo().TotalAvailableMemoryBytes / (1024.0 * 1024 * 1024):F1} GiB RAM visible to .NET |");
        md.AppendLine(Inv, $"| .NET | {RuntimeInformation.FrameworkDescription} |");
        md.AppendLine(Inv, $"| LLamaSharp | {LlamaSharpPackage} (packages LLamaSharp, LLamaSharp.Backend.Cpu, LLamaSharp.Backend.Vulkan) |");
        md.AppendLine(Inv, $"| Model file | `{Path.GetFileName(model)}`, {new FileInfo(model).Length / 1e9:F2} GB, sha256 `{hash}` |");
        md.AppendLine(Inv, $"| Settings | context {o.ContextSize} tokens, {o.GenTokens} generated tokens per speed run, {o.Runs} runs, threads {(o.Threads?.ToString(Inv) ?? "llama.cpp default")}, partial mode {o.PartialLayers} GPU layers |");
        if (o.Note is not null)
        {
            md.AppendLine(Inv, $"| Note | {o.Note} |");
        }

        md.AppendLine();
        md.AppendLine("## Summary");
        md.AppendLine();
        md.Append("| Measure | AQ-73 bar (reference only) |");
        foreach (var s in summaries)
        {
            md.Append(Inv, $" `{s.Mode}` |");
        }

        md.AppendLine();
        md.Append("| --- | --- |");
        md.AppendLine(string.Concat(summaries.Select(_ => " --- |")));
        Row(md, summaries, "Native library", "", s => s.Library);
        Row(md, summaries, "Offload (llama.cpp log)", "", s => s.Offloaded);
        Row(md, summaries, "Load: weights and context, ms", "", s => s.LoadMs.ToString("F0", Inv));
        Row(md, summaries, "RAM after load: working set / private, MiB", "", s => $"{s.WorkingSetAfterLoadMiB:F0} / {s.PrivateAfterLoadMiB:F0}");
        Row(md, summaries, "Peak working set, MiB", "", s => s.PeakWorkingSetMiB.ToString("F0", Inv));
        Row(md, summaries, "VRAM: GPU device buffers, MiB (llama.cpp)", "", s => s.DeviceBuffersMiB.ToString("F0", Inv));
        Row(md, summaries, "Prompt eval, tokens/s (median)", "", s => s.PromptTokensPerSecond.ToString("F1", Inv));
        Row(md, summaries, "Generation, tokens/s (median)", "GPU at least 15; CPU-only at least 5", s => s.TokensPerSecond.ToString("F2", Inv));
        Row(md, summaries, "`?` time to first token, cold, ms", "", s => s.ColdTtftMs.ToString("F0", Inv));
        Row(md, summaries, "`?` time to first token, cached preamble, ms (median)", "GPU under 2000", s => s.CachedTtftMs.ToString("F0", Inv));
        Row(md, summaries, "`?` request complete, cached preamble, ms (median)", "", s => s.CachedTotalMs.ToString("F0", Inv));
        Row(md, summaries, "Eval with grammar", "", s => s.EvalGrammar);
        Row(md, summaries, "Eval without grammar", "", s => s.EvalNoGrammar);
        Row(md, summaries, "Queue: `?` done alone / FIFO / preempt, ms", "", s => $"{s.QueueAloneMs:F0} / {s.QueueFifoMs:F0} / {s.QueuePreemptMs:F0}");
        md.AppendLine();
        md.AppendLine("Not measured here: keystroke latency in xTerminal while the model generates (the third GPU bar) and VRAM with xTerminal running; see the README.");
        md.AppendLine();
        md.Append(sections);
        md.AppendLine(Inv, $"Total run time: {(DateTime.UtcNow - started).TotalMinutes:F1} min.");

        o.Out ??= Path.Combine(FindSpikeDir(), "results", $"S10-{(OperatingSystem.IsWindows() ? "windows" : "linux")}-{started:yyyyMMdd-HHmm}.md");
        Directory.CreateDirectory(Path.GetDirectoryName(o.Out)!);
        await File.WriteAllTextAsync(o.Out, md.ToString()).ConfigureAwait(false);
        Directory.Delete(work, recursive: true);
        Console.WriteLine($"[S-10] report written to {o.Out}");
        return summaries.Count == o.Modes.Count ? 0 : 1;
    }

    private static void Row(StringBuilder md, List<ModeSummary> summaries, string name, string bar, Func<ModeSummary, string> value)
    {
        md.Append(Inv, $"| {name} | {bar} |");
        foreach (var s in summaries)
        {
            md.Append(Inv, $" {value(s)} |");
        }

        md.AppendLine();
    }

    private static async Task<int> RunChildAsync(List<string> args)
    {
        var self = Environment.ProcessPath!;
        var start = new ProcessStartInfo { UseShellExecute = false };
        if (Path.GetFileNameWithoutExtension(self).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
        {
            start.FileName = self;
            start.ArgumentList.Add(typeof(Report).Assembly.Location);
        }
        else
        {
            start.FileName = self;
        }

        foreach (var a in args)
        {
            start.ArgumentList.Add(a);
        }

        using var child = Process.Start(start)!;
        await child.WaitForExitAsync().ConfigureAwait(false);
        return child.ExitCode;
    }

    private static string CpuName()
    {
        if (OperatingSystem.IsWindows())
        {
            using var key = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0");
            return (key?.GetValue("ProcessorNameString") as string)?.Trim() ?? "unknown CPU";
        }

        if (File.Exists("/proc/cpuinfo"))
        {
            var line = File.ReadLines("/proc/cpuinfo").FirstOrDefault(l => l.StartsWith("model name", StringComparison.Ordinal));
            return line?.Split(':', 2)[1].Trim() ?? "unknown CPU";
        }

        return "unknown CPU";
    }

    public static string FindSpikeDir()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "S10.Model", "S10.Model.csproj")))
            {
                return dir.FullName;
            }
        }

        return Directory.GetCurrentDirectory();
    }

    public static double Median(IEnumerable<double> values)
    {
        var sorted = values.Order().ToList();
        return sorted.Count == 0 ? 0 : sorted.Count % 2 == 1 ? sorted[sorted.Count / 2] : (sorted[(sorted.Count / 2) - 1] + sorted[sorted.Count / 2]) / 2;
    }

    public static double P95(IEnumerable<double> values)
    {
        var sorted = values.Order().ToList();
        return sorted.Count == 0 ? 0 : sorted[Math.Min(sorted.Count - 1, (int)Math.Ceiling(sorted.Count * 0.95) - 1)];
    }

    /// <summary>Text on one line for a table cell: newlines shown as ⏎, pipes escaped, cut to a length.</summary>
    public static string OneLine(string text, int max)
    {
        var s = text.Replace("\r", "", StringComparison.Ordinal).Replace("\n", "⏎", StringComparison.Ordinal)
            .Replace("|", "\\|", StringComparison.Ordinal).Replace("`", "'", StringComparison.Ordinal);
        return s.Length <= max ? s : s[..max] + "…";
    }
}
