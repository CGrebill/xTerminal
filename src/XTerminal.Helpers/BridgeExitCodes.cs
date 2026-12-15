namespace XTerminal.Helpers;

/// <summary>The exit codes of <c>xterminal-bridge ctrl-signal &lt;pid&gt;</c> (build plan 7.4, §7.7): the exit code is the
/// bridge's only failure channel. Platform.Windows source-links this file (§2.2: a source-linked message file, not an
/// assembly).</summary>
internal static class BridgeExitCodes
{
    /// <summary>Ctrl+C was sent to the target's console.</summary>
    public const int Sent = 0;

    /// <summary>The arguments weren't <c>ctrl-signal &lt;pid&gt;</c>.</summary>
    public const int BadArguments = 2;

    /// <summary>The bridge runs only on Windows.</summary>
    public const int NotWindows = 3;

    /// <summary><c>AttachConsole</c> failed: the process is gone or has no console.</summary>
    public const int AttachFailed = 10;

    /// <summary><c>GenerateConsoleCtrlEvent</c> failed.</summary>
    public const int SendFailed = 11;
}
