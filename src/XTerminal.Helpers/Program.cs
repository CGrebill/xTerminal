using System.Globalization;
using System.Runtime.InteropServices;
using XTerminal.Helpers;

// xterminal-bridge ctrl-signal <pid> (build plan 7.4, §7.7). The exact recipe: the bridge is started with
// DETACHED_PROCESS, so it has no console of its own and needs no FreeConsole; it attaches to the target's console,
// ignores the Ctrl+C it is about to send, and sends it to every process on that console (group 0). The exit code is the
// failure channel.
if (!OperatingSystem.IsWindows())
{
    return BridgeExitCodes.NotWindows;
}

if (args is not ["ctrl-signal", var text] || !uint.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out uint pid))
{
    return BridgeExitCodes.BadArguments;
}

if (!BridgeNative.AttachConsole(pid))
{
    return BridgeExitCodes.AttachFailed;
}

BridgeNative.SetConsoleCtrlHandler(IntPtr.Zero, true);
return BridgeNative.GenerateConsoleCtrlEvent(BridgeNative.CtrlCEvent, 0) ? BridgeExitCodes.Sent : BridgeExitCodes.SendFailed;

/// <summary>The three console calls of §7.7.</summary>
internal static partial class BridgeNative
{
    /// <summary>CTRL_C_EVENT.</summary>
    public const uint CtrlCEvent = 0;

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool AttachConsole(uint processId);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool SetConsoleCtrlHandler(IntPtr handler, [MarshalAs(UnmanagedType.Bool)] bool add);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool GenerateConsoleCtrlEvent(uint ctrlEvent, uint processGroupId);
}
