using System.Text;
using XTerminal.Extensibility;

namespace XTerminal.Core.Tests.Processes;

// Where the bytes come from (build plan 7.1): each recording is written by hand after the program's documented output;
// none is a byte capture of a run. Real captures can replace them once the Windows tests record some. It uses only the
// public API and nothing from xUnit, so other test projects can link it when they need it.

/// <summary>Output shaped like real programs', byte for byte as a pipe gives it (escape sequences, CR progress, OEM text).</summary>
internal static class Recordings
{
    /// <summary>A recording: its name, the stream, the bytes, the code page they were written in.</summary>
    internal sealed record Recording(string Name, OutputStream Stream, byte[] Bytes, int CodePage = 437);

    static Recordings() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

    /// <summary><c>dotnet build</c> with a terminal logger that ignores NO_COLOR: colours, a cursor hide and CR progress.</summary>
    public static Recording DotnetBuild { get; } = new("dotnet build", OutputStream.Stdout, Encoding.UTF8.GetBytes(
        "\e[?25l  Determining projects to restore...\r\n" +
        "  Restored C:\\src\\app\\App.csproj (in 112 ms).\r\n" +
        "\e[36;1mApp\e[0m \e[33;1mBuilding\e[0m 10%\r" +
        "\e[36;1mApp\e[0m \e[33;1mBuilding\e[0m 55%\r" +
        "\e[2K\e[36;1mApp\e[0m succeeded (1.2s) → \e]8;;file:///C:/src/app/bin/App.dll\e\\bin\\App.dll\e]8;;\e\\\r\n" +
        "\r\n" +
        "Build succeeded in 2.1s\r\n\e[?25h"));

    /// <summary><c>npm install</c> with a spinner on one line, then the summary.</summary>
    public static Recording NpmInstall { get; } = new("npm install", OutputStream.Stdout, Encoding.UTF8.GetBytes(
        "\e[1G\e[0K⠙\e[1G\e[0K⠹\e[1G\e[0K⠸\e[1G\e[0K\n" +
        "added 1 package, and audited 2 packages in 640ms\n" +
        "\n" +
        "found \e[32m\e[1m0\e[22m\e[39m vulnerabilities\n"));

    /// <summary><c>git clone</c>: progress on standard error, rewritten by CR.</summary>
    public static Recording GitClone { get; } = new("git clone", OutputStream.Stderr, Encoding.UTF8.GetBytes(
        "Cloning into 'app'...\n" +
        "remote: Enumerating objects: 120, done.\n" +
        "Receiving objects:  10% (12/120)\r" +
        "Receiving objects:  50% (60/120)\r" +
        "Receiving objects: 100% (120/120), 48.00 KiB | 1.2 MiB/s, done.\n" +
        "Resolving deltas: 100% (40/40), done.\n"));

    /// <summary>A password prompt with no line end.</summary>
    public static Recording PasswordPrompt { get; } = new("password prompt", OutputStream.Stdout, Encoding.UTF8.GetBytes("Password: "));

    /// <summary><c>cmd /c dir</c> on a code page 850 console: <c>é</c> is 0x82.</summary>
    public static Recording CmdDir { get; } = new("cmd /c dir", OutputStream.Stdout,
    [
        .. Encoding.ASCII.GetBytes(" Volume in drive C has no label.\r\n Directory of C:\\src\\caf"), 0x82,
        .. Encoding.ASCII.GetBytes("\r\n\r\n05/01/2026  09:00    <DIR>          .\r\n05/01/2026  09:00               120 r"), 0x82,
        .. Encoding.ASCII.GetBytes("sum"), 0x82, .. Encoding.ASCII.GetBytes(".txt\r\n"),
    ], 850);

    public static IEnumerable<Recording> All => [DotnetBuild, NpmInstall, GitClone, PasswordPrompt, CmdDir];
}
