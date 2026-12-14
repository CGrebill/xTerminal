using System.Runtime.InteropServices;

namespace XTerminal.Spikes.WinProcess;

/// <summary>
/// Watches for visible top-level windows that appear while a run is in progress (S-01: "no visible
/// windows"). It takes a baseline, polls every 100 ms and records new visible windows with their
/// process. A window counts whether or not its process is in the command's job, because a default
/// terminal (Windows Terminal) hosts consoles in its own process.
/// </summary>
internal sealed class WindowWatch : IDisposable
{
    private readonly HashSet<IntPtr> _baseline;
    private readonly Dictionary<IntPtr, string> _seen = [];
    private readonly Func<int, bool>? _inJob;
    private readonly CancellationTokenSource _cts = new();
    private readonly Task _poll;

    public WindowWatch(Func<int, bool>? inJob = null)
    {
        _inJob = inJob;
        _baseline = Snapshot().Select(w => w.Hwnd).ToHashSet();
        _poll = Task.Run(PollAsync);
    }

    public IReadOnlyCollection<string> NewWindows
    {
        get
        {
            lock (_seen)
            {
                return [.. _seen.Values];
            }
        }
    }

    /// <summary>New windows that are still visible now.</summary>
    public IReadOnlyCollection<string> StillVisible()
    {
        HashSet<IntPtr> now = Snapshot().Select(w => w.Hwnd).ToHashSet();
        lock (_seen)
        {
            return [.. _seen.Where(kv => now.Contains(kv.Key)).Select(kv => kv.Value)];
        }
    }

    public string Summary() => NewWindows.Count == 0 ? "none" : string.Join("; ", NewWindows);

    public void Dispose()
    {
        _cts.Cancel();
        try
        {
            _poll.Wait(500);
        }
        catch (AggregateException)
        {
        }

        _cts.Dispose();
    }

    private async Task PollAsync()
    {
        while (!_cts.IsCancellationRequested)
        {
            foreach ((IntPtr hwnd, int pid, string title) in Snapshot())
            {
                if (_baseline.Contains(hwnd))
                {
                    continue;
                }

                lock (_seen)
                {
                    if (!_seen.ContainsKey(hwnd))
                    {
                        string job = _inJob is null ? "" : _inJob(pid) ? ", in job" : ", not in job";
                        _seen[hwnd] = $"{JobObject.ProcessName(pid)}({pid}{job}) \"{Truncate(title)}\"";
                    }
                }
            }

            try
            {
                await Task.Delay(100, _cts.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    private static string Truncate(string s) => s.Length > 60 ? s[..60] + "…" : s;

    public static unsafe List<(IntPtr Hwnd, int Pid, string Title)> Snapshot()
    {
        var list = new List<(IntPtr, int, string)>();
        GCHandle handle = GCHandle.Alloc(list);
        try
        {
            _ = Native.EnumWindows(&Callback, GCHandle.ToIntPtr(handle));
        }
        finally
        {
            handle.Free();
        }

        return list;
    }

    [UnmanagedCallersOnly]
    private static unsafe int Callback(IntPtr hwnd, IntPtr lParam)
    {
        if (!Native.IsWindowVisible(hwnd))
        {
            return 1;
        }

        var list = (List<(IntPtr, int, string)>)GCHandle.FromIntPtr(lParam).Target!;
        Native.GetWindowThreadProcessId(hwnd, out uint pid);
        char* buffer = stackalloc char[256];
        int length = Native.GetWindowTextW(hwnd, buffer, 256);
        list.Add((hwnd, (int)pid, new string(buffer, 0, Math.Max(0, length))));
        return 1;
    }
}
