using System.Diagnostics;
using System.Globalization;

namespace XTerminal.Spikes.List.Measure;

/// <summary>Process memory: working set, private bytes, and the managed (GC) heap.</summary>
public sealed record Memory(long WorkingSet, long PrivateBytes, long ManagedHeap)
{
    public static Memory Take(bool collectFirst)
    {
        if (collectFirst)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
        }

        using var process = Process.GetCurrentProcess();
        return new Memory(process.WorkingSet64, process.PrivateMemorySize64, GC.GetTotalMemory(false));
    }

    public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"working set {Stats.Mb(WorkingSet)} MB, private {Stats.Mb(PrivateBytes)} MB, managed heap {Stats.Mb(ManagedHeap)} MB");
}
