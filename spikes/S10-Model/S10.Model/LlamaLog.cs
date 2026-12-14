using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using LLama.Native;

namespace XTerminal.Spikes.S10.Model;

/// <summary>
/// Captures llama.cpp's log. It is the only place the backend reports where memory went (model, KV and compute
/// buffers per device), how many layers were offloaded, and which devices it saw.
/// </summary>
internal sealed partial class LlamaLog
{
    private readonly StringBuilder _all = new();
    private readonly StringBuilder _line = new();
    private readonly Lock _gate = new();

    public void Write(LLamaLogLevel level, string message)
    {
        lock (_gate)
        {
            if (level != LLamaLogLevel.Debug)
            {
                _all.Append(message);
            }
        }
    }

    public string Text
    {
        get
        {
            lock (_gate)
            {
                return _all.ToString();
            }
        }
    }

    /// <summary>Buffer sizes in MiB per (device, kind), for example ("Vulkan0", "model").</summary>
    public List<(string Device, string Kind, double MiB)> Buffers()
    {
        var list = new List<(string, string, double)>();
        foreach (Match m in BufferRegex().Matches(Text))
        {
            list.Add((m.Groups["dev"].Value, m.Groups["kind"].Value, double.Parse(m.Groups["mib"].Value, CultureInfo.InvariantCulture)));
        }

        return list;
    }

    /// <summary>"offloaded 35/36 layers to GPU", if the backend printed it.</summary>
    public string? Offloaded() => OffloadRegex().Match(Text) is { Success: true } m ? m.Value : null;

    /// <summary>The devices llama.cpp chose for the model, with the free memory it reported.</summary>
    public List<string> Devices() => [.. DeviceRegex().Matches(Text).Select(m => m.Value.Trim())];

    [GeneratedRegex(@"(?<dev>[A-Za-z_]+[A-Za-z0-9_]*)\s+(?<kind>model|KV|compute|RS|output)\s+buffer size\s*=\s*(?<mib>[0-9.]+)\s*MiB")]
    private static partial Regex BufferRegex();

    [GeneratedRegex(@"offloaded \d+/\d+ layers to GPU")]
    private static partial Regex OffloadRegex();

    [GeneratedRegex(@"using device [^\n]*")]
    private static partial Regex DeviceRegex();
}

/// <summary>Process memory at one moment. Working set includes the memory-mapped model file pages.</summary>
internal sealed record MemorySnapshot(string Label, double WorkingSetMiB, double PrivateMiB, double PeakWorkingSetMiB)
{
    public static MemorySnapshot Take(string label)
    {
        using var p = Process.GetCurrentProcess();
        p.Refresh();
        const double MiB = 1024 * 1024;
        return new MemorySnapshot(label, p.WorkingSet64 / MiB, p.PrivateMemorySize64 / MiB, p.PeakWorkingSet64 / MiB);
    }
}
