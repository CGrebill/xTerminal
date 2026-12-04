using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace XTerminal.Bench;

/// <summary>Where the run happened. Holds no machine name, user name or absolute path, so a result file can be committed
/// or uploaded as it is.</summary>
/// <param name="Label">The label given with <c>--label</c> (for example <c>container</c>, <c>windows-latest</c>, <c>owner</c>).</param>
/// <param name="TakenUtc">When the run finished, UTC, ISO 8601.</param>
/// <param name="Commit">The commit the measured code was built from (from the assembly's informational version; uncommitted
/// changes are not shown), or null.</param>
/// <param name="Os">The operating system description.</param>
/// <param name="Runtime">The .NET runtime the harness ran on.</param>
/// <param name="Architecture">The process architecture.</param>
/// <param name="LogicalProcessors">The logical processor count.</param>
/// <param name="Processor">The processor's model name, or null when it can't be read.</param>
/// <param name="Configuration">The build configuration of the harness.</param>
internal sealed record RunEnvironment(
    string Label,
    string TakenUtc,
    string? Commit,
    string Os,
    string Runtime,
    string Architecture,
    int LogicalProcessors,
    string? Processor,
    string Configuration)
{
    /// <summary>Describes this process, for a run with the given label.</summary>
    /// <param name="label">The run's label.</param>
    /// <param name="measured">An assembly of the measured code; its informational version carries the commit.</param>
    public static RunEnvironment Current(string label, Assembly measured) => new(
        label,
        DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture),
        CommitOf(measured),
        RuntimeInformation.OSDescription,
        RuntimeInformation.FrameworkDescription,
        RuntimeInformation.ProcessArchitecture.ToString(),
        Environment.ProcessorCount,
        ProcessorName(),
#if DEBUG
        "Debug");
#else
        "Release");
#endif

    private static string? CommitOf(Assembly assembly)
    {
        string? version = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        int plus = version?.IndexOf('+', StringComparison.Ordinal) ?? -1;
        return plus < 0 ? null : version![(plus + 1)..];
    }

    private static string? ProcessorName()
    {
        try
        {
            if (OperatingSystem.IsWindows())
            {
                using Microsoft.Win32.RegistryKey? key = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0");
                return (key?.GetValue("ProcessorNameString") as string)?.Trim();
            }

            if (OperatingSystem.IsLinux() && File.Exists("/proc/cpuinfo"))
            {
                string? line = File.ReadLines("/proc/cpuinfo").FirstOrDefault(l => l.StartsWith("model name", StringComparison.Ordinal));
                return line?[(line.IndexOf(':', StringComparison.Ordinal) + 1)..].Trim();
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
        catch (System.Security.SecurityException)
        {
        }

        return null;
    }

    /// <summary>The environment as Markdown table rows.</summary>
    public IEnumerable<string> MarkdownRows()
    {
        yield return $"| Label | `{Label}` |";
        yield return $"| Taken (UTC) | {TakenUtc} |";
        yield return $"| Commit | {(Commit is null ? "unknown" : $"`{Commit}`")} |";
        yield return $"| OS | {Os} |";
        yield return $"| Runtime | {Runtime} ({Architecture}) |";
        yield return $"| Processor | {Processor ?? "unknown"} |";
        yield return $"| Logical processors | {LogicalProcessors.ToString(CultureInfo.InvariantCulture)} |";
        yield return $"| Harness build | {Configuration} |";
    }
}

/// <summary>Options and files shared by the benchmark tools: the label, the results folder and the writers.</summary>
internal static class BenchResults
{
    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>The label used when none is given.</summary>
    public const string DefaultLabel = "local";

    /// <summary>Checks a label: lowercase letters, digits and hyphens, so it can be part of a file name.</summary>
    /// <param name="label">The label.</param>
    public static bool IsValidLabel(string label) =>
        label.Length is > 0 and <= 40 && label.All(c => c is (>= 'a' and <= 'z') or (>= '0' and <= '9') or '-');

    /// <summary>The repository root: the nearest folder above the current folder or the tool's folder that holds
    /// <c>xTerminal.slnx</c>, or null.</summary>
    public static string? RepositoryRoot()
    {
        foreach (string start in new[] { Environment.CurrentDirectory, AppContext.BaseDirectory })
        {
            for (DirectoryInfo? folder = new(start); folder is not null; folder = folder.Parent)
            {
                if (File.Exists(Path.Combine(folder.FullName, "xTerminal.slnx")))
                {
                    return folder.FullName;
                }
            }
        }

        return null;
    }

    /// <summary>The results folder: the one given, else <c>bench/results</c> in the repository, else <c>bench-results</c>
    /// in the current folder.</summary>
    /// <param name="given">The folder given with <c>--results</c>, or null.</param>
    public static string ResultsFolder(string? given)
    {
        string folder = given is not null ? Path.GetFullPath(given)
            : RepositoryRoot() is { } root ? Path.Combine(root, "bench", "results")
            : Path.Combine(Environment.CurrentDirectory, "bench-results");
        Directory.CreateDirectory(folder);
        return folder;
    }

    /// <summary>A path for display: relative to the repository when it is inside it, else only its file name.</summary>
    /// <param name="path">The path.</param>
    public static string Display(string path)
    {
        string full = Path.GetFullPath(path);
        if (RepositoryRoot() is { } root)
        {
            string relative = Path.GetRelativePath(root, full);
            if (!relative.StartsWith("..", StringComparison.Ordinal) && !Path.IsPathRooted(relative))
            {
                return relative.Replace('\\', '/');
            }
        }

        return Path.GetFileName(full);
    }

    /// <summary>Writes <c>&lt;name&gt;.&lt;label&gt;.json</c> and <c>&lt;name&gt;.&lt;label&gt;.md</c> into the folder and
    /// returns their paths.</summary>
    /// <param name="folder">The results folder.</param>
    /// <param name="name">The result name (<c>benchmarks</c>, <c>latency</c>).</param>
    /// <param name="label">The run's label.</param>
    /// <param name="result">The result, serialized as JSON.</param>
    /// <param name="markdown">The Markdown text.</param>
    public static (string Json, string Markdown) Write<T>(string folder, string name, string label, T result, string markdown)
    {
        string json = Path.Combine(folder, $"{name}.{label}.json");
        string md = Path.Combine(folder, $"{name}.{label}.md");
        File.WriteAllText(json, JsonSerializer.Serialize(result, Json) + "\n", new UTF8Encoding(false));
        File.WriteAllText(md, markdown.ReplaceLineEndings("\n"), new UTF8Encoding(false));
        return (json, md);
    }

    /// <summary>A percentile of sorted values, by linear interpolation between closest ranks
    /// (the method of Excel's <c>PERCENTILE.INC</c>).</summary>
    /// <param name="sorted">The values, sorted ascending; at least one.</param>
    /// <param name="percent">The percentile, 0 to 100.</param>
    public static double Percentile(IReadOnlyList<double> sorted, double percent)
    {
        ArgumentOutOfRangeException.ThrowIfZero(sorted.Count);
        double rank = percent / 100.0 * (sorted.Count - 1);
        int low = (int)Math.Floor(rank);
        int high = Math.Min(low + 1, sorted.Count - 1);
        return sorted[low] + ((rank - low) * (sorted[high] - sorted[low]));
    }

    /// <summary>Formats a number with the invariant culture.</summary>
    /// <param name="value">The number.</param>
    /// <param name="format">The format, for example <c>F1</c>.</param>
    public static string Number(double value, string format) => value.ToString(format, CultureInfo.InvariantCulture);
}
