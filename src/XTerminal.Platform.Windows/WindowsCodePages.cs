namespace XTerminal.Platform.Windows;

/// <summary>The system's code pages (build plans 6.4 and 7.4): the ANSI code page <c>TextFileCodec</c> reads 8-bit text
/// that isn't UTF-8 with (§7.7), and the OEM code page a new console starts with, which the output decoder falls back to
/// (D-083 item 2).</summary>
public static class WindowsCodePages
{
    /// <summary>The system ANSI code page (<c>GetACP</c>), such as 1252.</summary>
    public static int Ansi => (int)Native.GetACP();

    /// <summary>The system OEM code page (<c>GetOEMCP</c>), such as 437 or 850: what a new console starts with.</summary>
    public static int Oem => (int)Native.GetOEMCP();
}
