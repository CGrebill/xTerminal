using System.Diagnostics;

namespace XTerminal.Spikes.WinProcess;

/// <summary>A Win32 job object. The per-command job has no limits: it is never kill-on-close.</summary>
internal sealed unsafe class JobObject : IDisposable
{
    private IntPtr _handle;

    private JobObject(IntPtr handle) => _handle = handle;

    public IntPtr Handle => _handle;

    /// <summary>Creates a job. <paramref name="killOnClose"/> is only for the native launcher's own backstop.</summary>
    public static JobObject Create(bool killOnClose = false)
    {
        IntPtr handle = Native.CreateJobObjectW(IntPtr.Zero, IntPtr.Zero);
        if (handle == IntPtr.Zero)
        {
            throw new InvalidOperationException("CreateJobObject failed: " + Native.LastError());
        }

        if (killOnClose)
        {
            var info = new JobExtendedLimitInformation();
            info.BasicLimitInformation.LimitFlags = Native.JobObjectLimitKillOnJobClose | Native.JobObjectLimitBreakawayOk;
            if (!Native.SetInformationJobObject(handle, Native.JobObjectExtendedLimitInformation, &info, (uint)sizeof(JobExtendedLimitInformation)))
            {
                string error = Native.LastError();
                Native.CloseHandle(handle);
                throw new InvalidOperationException("SetInformationJobObject failed: " + error);
            }
        }

        return new JobObject(handle);
    }

    /// <summary>Assigns a process; returns null on success or the Win32 error text.</summary>
    public string? Assign(IntPtr process) =>
        Native.AssignProcessToJobObject(_handle, process) ? null : Native.LastError();

    public bool Contains(IntPtr process) => Native.IsProcessInJob(process, _handle, out int result) && result != 0;

    public bool ContainsPid(int pid)
    {
        IntPtr h = Native.OpenProcess(Native.ProcessQueryLimitedInformation, 0, (uint)pid);
        if (h == IntPtr.Zero)
        {
            return false;
        }

        try
        {
            return Contains(h);
        }
        finally
        {
            Native.CloseHandle(h);
        }
    }

    public int ActiveProcesses()
    {
        if (_handle == IntPtr.Zero)
        {
            return 0;
        }

        JobBasicAccountingInformation info;
        return Native.QueryInformationJobObject(_handle, Native.JobObjectBasicAccountingInformation, &info, (uint)sizeof(JobBasicAccountingInformation), out _)
            ? (int)info.ActiveProcesses
            : -1;
    }

    public int[] ProcessIds()
    {
        if (_handle == IntPtr.Zero)
        {
            return [];
        }

        const int capacity = 512;
        int size = 8 + (capacity * IntPtr.Size);
        byte* buffer = stackalloc byte[size];
        if (!Native.QueryInformationJobObject(_handle, Native.JobObjectBasicProcessIdList, buffer, (uint)size, out _))
        {
            return [];
        }

        int count = (int)((uint*)buffer)[1];
        var ids = new int[count];
        UIntPtr* list = (UIntPtr*)(buffer + 8);
        for (int i = 0; i < count; i++)
        {
            ids[i] = (int)list[i];
        }

        return ids;
    }

    /// <summary>"name(pid)" for every process in the job.</summary>
    public string Describe()
    {
        int[] ids = ProcessIds();
        return ids.Length == 0 ? "(empty)" : string.Join(", ", ids.Select(id => $"{ProcessName(id)}({id})"));
    }

    public bool Terminate(uint exitCode = 1) => _handle != IntPtr.Zero && Native.TerminateJobObject(_handle, exitCode);

    public void Dispose()
    {
        if (_handle != IntPtr.Zero)
        {
            Native.CloseHandle(_handle);
            _handle = IntPtr.Zero;
        }
    }

    public static string ProcessName(int pid)
    {
        try
        {
            using var p = Process.GetProcessById(pid);
            return p.ProcessName;
        }
        catch (ArgumentException)
        {
            return "exited";
        }
        catch (InvalidOperationException)
        {
            return "exited";
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return "?";
        }
    }

    public static bool IsAlive(int pid)
    {
        IntPtr h = Native.OpenProcess(Native.ProcessQueryLimitedInformation, 0, (uint)pid);
        if (h == IntPtr.Zero)
        {
            return false;
        }

        try
        {
            return Native.GetExitCodeProcess(h, out uint code) && code == Native.StillActive;
        }
        finally
        {
            Native.CloseHandle(h);
        }
    }

    /// <summary>Whether the current process is in any job.</summary>
    public static bool SelfInJob() => Native.IsProcessInJob(Native.GetCurrentProcess(), IntPtr.Zero, out int r) && r != 0;
}
