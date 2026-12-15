namespace XTerminal.Platform.Windows;

/// <summary>The system's code pages (build plan 6.4): the ANSI code page <c>TextFileCodec</c> reads 8-bit text that isn't
/// UTF-8 with (§7.7).</summary>
public static class WindowsCodePages
{
    /// <summary>The system ANSI code page (<c>GetACP</c>), such as 1252.</summary>
    public static int Ansi => (int)Native.GetACP();
}
