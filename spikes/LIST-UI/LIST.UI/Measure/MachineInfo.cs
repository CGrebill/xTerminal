using System.Reflection;
using System.Reflection.PortableExecutable;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace XTerminal.Spikes.List.Measure;

/// <summary>What the report says about the machine and the build.</summary>
public static class MachineInfo
{
    public static IEnumerable<(string Name, string Value)> Describe()
    {
        yield return ("OS", RuntimeInformation.OSDescription);
        yield return ("CPU", $"{CpuName()} ({Environment.ProcessorCount} logical processors)");
        yield return ("GPU", GpuName());
        yield return ("Memory", $"{GC.GetGCMemoryInfo().TotalAvailableMemoryBytes / (1024.0 * 1024 * 1024):F1} GB visible to .NET");
        yield return (".NET", $"{RuntimeInformation.FrameworkDescription}, {RuntimeInformation.ProcessArchitecture}");
        yield return ("Avalonia", typeof(Avalonia.Visual).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "?");
        yield return ("Build", BuildKind());
    }

    /// <summary>Self-contained or framework-dependent, and whether the spike's own assembly is ReadyToRun.</summary>
    public static string BuildKind()
    {
        var selfContained = File.Exists(Path.Combine(AppContext.BaseDirectory, "System.Private.CoreLib.dll"));
        return $"{(selfContained ? "self-contained" : "framework-dependent")}; LIST.UI.dll ReadyToRun: {(IsReadyToRun(typeof(MachineInfo).Assembly.Location) ? "yes" : "no")}; " +
            $"Avalonia.Base.dll ReadyToRun: {(IsReadyToRun(typeof(Avalonia.Visual).Assembly.Location) ? "yes" : "no")}";
    }

    private static bool IsReadyToRun(string path)
    {
        try
        {
            using var reader = new PEReader(File.OpenRead(path));
            return reader.PEHeaders.CorHeader?.ManagedNativeHeaderDirectory.Size > 0;
        }
        catch (IOException)
        {
            return false;
        }
    }

    private static string CpuName()
    {
        if (OperatingSystem.IsWindows())
        {
            return Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0", "ProcessorNameString", null) as string ?? "?";
        }

        if (File.Exists("/proc/cpuinfo"))
        {
            var line = File.ReadLines("/proc/cpuinfo").FirstOrDefault(l => l.StartsWith("model name", StringComparison.Ordinal));
            return line?.Split(':', 2)[1].Trim() ?? "?";
        }

        return "?";
    }

    private static string GpuName()
    {
        if (!OperatingSystem.IsWindows())
        {
            return "not detected (note it with --note)";
        }

        return WindowsGpuName();
    }

    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    private static string WindowsGpuName()
    {
        const string Display = @"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}";
        using var key = Registry.LocalMachine.OpenSubKey(Display);
        var names = key?.GetSubKeyNames()
            .Where(n => n.Length == 4 && n.All(char.IsDigit))
            .Select(n => key.OpenSubKey(n)?.GetValue("DriverDesc") as string)
            .OfType<string>()
            .Distinct()
            .ToList() ?? [];
        return names.Count == 0 ? "?" : string.Join(", ", names);
    }
}
