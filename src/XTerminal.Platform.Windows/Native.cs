using System.Runtime.InteropServices;

namespace XTerminal.Platform.Windows;

// Win32 declarations. Every struct is blittable (no string or bool fields), so LibraryImport needs no marshalling.
// SHFILEOPSTRUCTW and SHQUERYRBINFO are the spike's (spikes/WinProcess/Native.cs, sizes checked there on x64).

/// <summary>SHFILEOPSTRUCTW.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct ShFileOpStructW
{
    public IntPtr Hwnd;
    public uint Func;
    public IntPtr From;
    public IntPtr To;
    public ushort Flags;
    public int AnyOperationsAborted;
    public IntPtr NameMappings;
    public IntPtr ProgressTitle;
}

/// <summary>SHQUERYRBINFO.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct ShQueryRbInfo
{
    public uint Size;
    public long TotalBytes;
    public long NumItems;
}

/// <summary>RM_UNIQUE_PROCESS: a process id and its start time (a FILETIME as two DWORDs).</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct RmUniqueProcess
{
    public uint ProcessId;
    public uint StartTimeLow;
    public uint StartTimeHigh;
}

/// <summary>RM_PROCESS_INFO (restartmanager.h): 668 bytes, 4-byte aligned.</summary>
[StructLayout(LayoutKind.Sequential)]
internal unsafe struct RmProcessInfo
{
    /// <summary>CCH_RM_MAX_APP_NAME + 1.</summary>
    public const int AppNameLength = 256;

    /// <summary>CCH_RM_MAX_SVC_NAME + 1.</summary>
    public const int ServiceNameLength = 64;

    public RmUniqueProcess Process;
    public fixed char AppName[AppNameLength];
    public fixed char ServiceShortName[ServiceNameLength];
    public int ApplicationType;
    public uint AppStatus;
    public uint TsSessionId;
    public int Restartable;
}

/// <summary>STARTUPINFOW (x64: 104 bytes; the spike's layout, size checked on windows-latest).</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct StartupInfoW
{
    public uint Cb;
    public IntPtr Reserved;
    public IntPtr Desktop;
    public IntPtr Title;
    public uint X;
    public uint Y;
    public uint XSize;
    public uint YSize;
    public uint XCountChars;
    public uint YCountChars;
    public uint FillAttribute;
    public uint Flags;
    public ushort ShowWindow;
    public ushort Reserved2Size;
    public IntPtr Reserved2;
    public IntPtr StdInput;
    public IntPtr StdOutput;
    public IntPtr StdError;
}

/// <summary>PROCESS_INFORMATION (x64: 24 bytes).</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct ProcessInformation
{
    public IntPtr Process;
    public IntPtr Thread;
    public uint ProcessId;
    public uint ThreadId;
}

/// <summary>JOBOBJECT_BASIC_ACCOUNTING_INFORMATION (x64: 48 bytes).</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct JobBasicAccountingInformation
{
    public long TotalUserTime;
    public long TotalKernelTime;
    public long ThisPeriodTotalUserTime;
    public long ThisPeriodTotalKernelTime;
    public uint TotalPageFaultCount;
    public uint TotalProcesses;
    public uint ActiveProcesses;
    public uint TotalTerminatedProcesses;
}

internal static unsafe partial class Native
{
    internal const uint DriveRemovable = 2;
    internal const uint DriveFixed = 3;
    internal const uint DriveRemote = 4;
    internal const uint DriveCdRom = 5;
    internal const uint DriveRamDisk = 6;

    internal const uint FoDelete = 3;
    internal const ushort FofSilent = 0x0004;
    internal const ushort FofNoConfirmation = 0x0010;
    internal const ushort FofAllowUndo = 0x0040;
    internal const ushort FofNoErrorUi = 0x0400;

    internal const int ErrorSuccess = 0;
    internal const int ErrorMoreData = 234;

    /// <summary>KF_FLAG_DEFAULT: follow redirection, don't create the folder.</summary>
    internal const uint KfFlagDefault = 0;

    /// <summary>CCH_RM_SESSION_KEY + 1.</summary>
    internal const int RmSessionKeyLength = 33;

    // Processes and jobs (build plan 7.4; from spikes/WinProcess).
    internal const uint DetachedProcess = 0x00000008;
    internal const uint CreateNoWindow = 0x08000000;
    internal const int JobObjectBasicAccountingInformation = 1;
    internal const int JobObjectBasicProcessIdList = 3;
    internal const uint ProcessQueryLimitedInformation = 0x1000;
    internal const uint WaitObject0 = 0;
    internal const uint StillActive = 259;

    [LibraryImport("kernel32.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    internal static partial uint GetDriveTypeW(string rootPathName);

    [LibraryImport("kernel32.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool GetVolumePathNameW(string fileName, char* volumePathName, uint length);

    [LibraryImport("kernel32.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    internal static partial uint GetLongPathNameW(string shortPath, char* longPath, uint length);

    [LibraryImport("kernel32.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool GetVolumeNameForVolumeMountPointW(string mountPoint, char* volumeName, uint length);

    [LibraryImport("shell32.dll", StringMarshalling = StringMarshalling.Utf16)]
    internal static partial int SHQueryRecycleBinW(string? rootPath, ref ShQueryRbInfo info);

    [LibraryImport("shell32.dll")]
    internal static partial int SHFileOperationW(ref ShFileOpStructW fileOp);

    [LibraryImport("rstrtmgr.dll")]
    internal static partial int RmStartSession(out uint sessionHandle, uint sessionFlags, char* sessionKey);

    [LibraryImport("rstrtmgr.dll")]
    internal static partial int RmRegisterResources(uint sessionHandle, uint fileCount, IntPtr* fileNames, uint applicationCount,
        IntPtr applications, uint serviceCount, IntPtr serviceNames);

    [LibraryImport("rstrtmgr.dll")]
    internal static partial int RmGetList(uint sessionHandle, out uint processInfoNeeded, ref uint processInfo, RmProcessInfo* affectedApps,
        out uint rebootReasons);

    [LibraryImport("rstrtmgr.dll")]
    internal static partial int RmEndSession(uint sessionHandle);

    [LibraryImport("shell32.dll")]
    internal static partial int SHGetKnownFolderPath(in Guid folderId, uint flags, IntPtr token, out char* path);

    [LibraryImport("kernel32.dll")]
    internal static partial uint GetACP();

    [LibraryImport("kernel32.dll")]
    internal static partial uint GetOEMCP();

    [LibraryImport("kernel32.dll", SetLastError = true)]
    internal static partial IntPtr CreateJobObjectW(IntPtr jobAttributes, IntPtr name);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool QueryInformationJobObject(IntPtr job, int infoClass, void* info, uint length, out uint returnLength);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool AssignProcessToJobObject(IntPtr job, IntPtr process);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool TerminateJobObject(IntPtr job, uint exitCode);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool IsProcessInJob(IntPtr process, IntPtr job, [MarshalAs(UnmanagedType.Bool)] out bool result);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool CloseHandle(IntPtr handle);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    internal static partial IntPtr OpenProcess(uint access, [MarshalAs(UnmanagedType.Bool)] bool inheritHandle, uint processId);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool TerminateProcess(IntPtr process, uint exitCode);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    internal static partial uint WaitForSingleObject(IntPtr handle, uint milliseconds);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool GetExitCodeProcess(IntPtr process, out uint exitCode);

    [LibraryImport("kernel32.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool CreateProcessW(
        string? applicationName, char* commandLine, IntPtr processAttributes, IntPtr threadAttributes,
        [MarshalAs(UnmanagedType.Bool)] bool inheritHandles, uint creationFlags, IntPtr environment, string? currentDirectory,
        ref StartupInfoW startupInfo, out ProcessInformation processInformation);
}
