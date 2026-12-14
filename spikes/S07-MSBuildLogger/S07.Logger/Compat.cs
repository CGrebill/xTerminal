using System.Diagnostics;

namespace XTerminal.Spikes.S07.Logger;

/// <summary>Small helpers that differ between netstandard2.0 and .NET.</summary>
internal static class Compat
{
    public static void ThrowIfNull(object value, string name)
    {
#if NETSTANDARD2_0
        if (value == null)
        {
            throw new ArgumentNullException(name);
        }
#else
        ArgumentNullException.ThrowIfNull(value, name);
#endif
    }

    public static int ProcessId()
    {
#if NETSTANDARD2_0
        using (var process = Process.GetCurrentProcess())
        {
            return process.Id;
        }
#else
        return Environment.ProcessId;
#endif
    }
}
