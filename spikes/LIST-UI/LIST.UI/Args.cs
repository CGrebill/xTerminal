using System.Globalization;

namespace XTerminal.Spikes.List;

/// <summary>Minimal "--name value" command-line options.</summary>
public sealed class Args(string[] args)
{
    public string[] Raw => args;

    public string Command => args.Length > 0 && !args[0].StartsWith("--", StringComparison.Ordinal) ? args[0] : "report";

    public string Get(string name, string fallback)
    {
        var index = Array.IndexOf(args, "--" + name);
        return index >= 0 && index + 1 < args.Length ? args[index + 1] : fallback;
    }

    public string? Get(string name) => Has(name) ? Get(name, "") : null;

    public bool Has(string name) => Array.IndexOf(args, "--" + name) >= 0;

    public int Count(string name, int fallback) => int.Parse(Get(name, fallback.ToString(CultureInfo.InvariantCulture)), CultureInfo.InvariantCulture);

    public double Real(string name, double fallback) => double.Parse(Get(name, fallback.ToString(CultureInfo.InvariantCulture)), CultureInfo.InvariantCulture);
}
