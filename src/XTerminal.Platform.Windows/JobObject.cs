using System.ComponentModel;
using System.Runtime.InteropServices;

namespace XTerminal.Platform.Windows;

/// <summary>A per-command Win32 job object (build plan 7.4; ported from <c>spikes/WinProcess/JobObject.cs</c>). It has no
/// limits and is never kill-on-close, so closing it leaves lingering processes running; the app-level backstop
/// (<c>KillOnParentExit</c>) still ends them when xTerminal exits.</summary>
internal sealed unsafe class JobObject : IDisposable
{
    private readonly object _gate = new();
    private IntPtr _handle;

    private JobObject(IntPtr handle) => _handle = handle;

    /// <summary>Creates a job.</summary>
    /// <exception cref="Win32Exception">Windows refused.</exception>
    public static JobObject Create()
    {
        IntPtr handle = Native.CreateJobObjectW(IntPtr.Zero, IntPtr.Zero);
        return handle == IntPtr.Zero ? throw new Win32Exception(Marshal.GetLastPInvokeError()) : new JobObject(handle);
    }

    /// <summary>Puts a process in the job.</summary>
    /// <param name="process">A process handle.</param>
    /// <exception cref="Win32Exception">Windows refused.</exception>
    public void Assign(IntPtr process)
    {
        lock (_gate)
        {
            if (_handle == IntPtr.Zero || !Native.AssignProcessToJobObject(_handle, process))
            {
                throw new Win32Exception(_handle == IntPtr.Zero ? 6 : Marshal.GetLastPInvokeError());
            }
        }
    }

    /// <summary>True when the process is in this job.</summary>
    /// <param name="process">A process handle.</param>
    public bool Contains(IntPtr process)
    {
        lock (_gate)
        {
            return _handle != IntPtr.Zero && Native.IsProcessInJob(process, _handle, out bool result) && result;
        }
    }

    /// <summary>The ids of the processes in the job; empty once it is closed.</summary>
    public int[] ProcessIds()
    {
        lock (_gate)
        {
            if (_handle == IntPtr.Zero)
            {
                return [];
            }

            // JOBOBJECT_BASIC_PROCESS_ID_LIST: two DWORDs, then the ids as ULONG_PTRs.
            const int capacity = 1024;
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
    }

    /// <summary>How many processes in the job are still running; 0 once it is closed.</summary>
    public int ActiveProcesses()
    {
        lock (_gate)
        {
            if (_handle == IntPtr.Zero)
            {
                return 0;
            }

            JobBasicAccountingInformation info;
            return Native.QueryInformationJobObject(_handle, Native.JobObjectBasicAccountingInformation, &info, (uint)sizeof(JobBasicAccountingInformation), out _)
                ? (int)info.ActiveProcesses
                : 0;
        }
    }

    /// <summary>Ends every process in the job. Idempotent; does nothing once the job is closed.</summary>
    public void Terminate()
    {
        lock (_gate)
        {
            if (_handle != IntPtr.Zero)
            {
                Native.TerminateJobObject(_handle, 1);
            }
        }
    }

    /// <summary>Closes the job's handle. With no kill-on-close limit the processes in it keep running.</summary>
    public void Dispose()
    {
        lock (_gate)
        {
            if (_handle != IntPtr.Zero)
            {
                Native.CloseHandle(_handle);
                _handle = IntPtr.Zero;
            }
        }
    }
}
