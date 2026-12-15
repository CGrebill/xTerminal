using System.Globalization;
using System.Runtime.InteropServices;
using XTerminal.Core.Processes;
using XTerminal.Helpers;

namespace XTerminal.Platform.Windows;

/// <summary>Sends Ctrl+C to a captured program's console through <c>xterminal-bridge ctrl-signal &lt;pid&gt;</c> (build plan
/// 7.4, §7.7). The bridge is started with <c>CreateProcessW</c> and <c>DETACHED_PROCESS</c> (<c>Process.Start</c> can't
/// create a process with no console), inherits no handle, and runs outside the command's job. Its exit code is the answer:
/// 0 is <see cref="InterruptResult.Sent"/>; anything else, or no exit within the timeout, is
/// <see cref="InterruptResult.Failed"/>.</summary>
/// <param name="bridgePath">The full path of <c>xterminal-bridge.exe</c>, or null when it wasn't found.</param>
/// <param name="timeout">How long the bridge has to exit; 2 s by default (§7.7).</param>
public sealed class BridgeClient(string? bridgePath, TimeSpan? timeout = null)
{
    /// <summary>The bridge's file name.</summary>
    public const string FileName = "xterminal-bridge.exe";

    /// <summary>The environment variable that names the bridge in development and CI.</summary>
    public const string Variable = "XTERMINAL_BRIDGE";

    private readonly TimeSpan _timeout = timeout ?? TimeSpan.FromSeconds(2);

    /// <summary>The bridge's path, or null.</summary>
    public string? Path { get; } = bridgePath;

    /// <summary>True when the bridge file is there.</summary>
    public bool IsAvailable => Path is not null && File.Exists(Path);

    /// <summary>The exit code of the last bridge run, or null (no run yet, or it didn't exit in time).</summary>
    public int? LastExitCode { get; private set; }

    /// <summary>Finds the bridge: next to <c>xTerminal.exe</c>, else at <c>XTERMINAL_BRIDGE</c>; null when neither has it.</summary>
    /// <param name="appFolder">The app's folder; <see cref="AppContext.BaseDirectory"/> by default.</param>
    public static string? Find(string? appFolder = null)
    {
        string beside = System.IO.Path.Combine(appFolder ?? AppContext.BaseDirectory, FileName);
        if (File.Exists(beside))
        {
            return beside;
        }

        return Environment.GetEnvironmentVariable(Variable) is { Length: > 0 } named && File.Exists(named) ? System.IO.Path.GetFullPath(named) : null;
    }

    /// <summary>Sends Ctrl+C to the console of <paramref name="processId"/>. Returns at once; the bridge runs and is waited
    /// for on the thread pool, so a Stop pressed on the UI thread never waits for it.</summary>
    /// <param name="processId">A process of the command's job (the caller checks that).</param>
    public ValueTask<InterruptResult> SendAsync(int processId)
    {
        if (!OperatingSystem.IsWindows() || !IsAvailable)
        {
            return ValueTask.FromResult(InterruptResult.BridgeMissing);
        }

        return new ValueTask<InterruptResult>(Task.Run(() => Send(processId)));
    }

    private unsafe InterruptResult Send(int processId)
    {
        string path = Path!;

        // The application name is the full path, so a folder with spaces or non-ASCII characters (the installer's test)
        // can't be misread; the command line quotes it too, as argv[0].
        string commandLine = "\"" + path + "\" ctrl-signal " + processId.ToString(CultureInfo.InvariantCulture);
        char[] buffer = new char[commandLine.Length + 1];
        commandLine.CopyTo(0, buffer, 0, commandLine.Length);
        var startup = new StartupInfoW { Cb = (uint)sizeof(StartupInfoW) };
        ProcessInformation info;
        fixed (char* line = buffer)
        {
            if (!Native.CreateProcessW(path, line, IntPtr.Zero, IntPtr.Zero, inheritHandles: false,
                Native.DetachedProcess | Native.CreateNoWindow, IntPtr.Zero, null, ref startup, out info))
            {
                int error = Marshal.GetLastPInvokeError();
                LastExitCode = null;
                return error is 2 or 3 ? InterruptResult.BridgeMissing : InterruptResult.Failed;
            }
        }

        try
        {
            if (Native.WaitForSingleObject(info.Process, (uint)_timeout.TotalMilliseconds) != Native.WaitObject0)
            {
                // It hangs: end it, so it can't send Ctrl+C late, and report a failure (the ladder then ends the job).
                Native.TerminateProcess(info.Process, 1);
                LastExitCode = null;
                return InterruptResult.Failed;
            }

            if (!Native.GetExitCodeProcess(info.Process, out uint code))
            {
                LastExitCode = null;
                return InterruptResult.Failed;
            }

            LastExitCode = unchecked((int)code);
            return code == BridgeExitCodes.Sent ? InterruptResult.Sent : InterruptResult.Failed;
        }
        finally
        {
            Native.CloseHandle(info.Thread);
            Native.CloseHandle(info.Process);
        }
    }
}
