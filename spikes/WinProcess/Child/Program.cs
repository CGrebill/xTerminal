using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;

namespace XTerminal.Spikes.WinProcess.Child;

/// <summary>
/// The spike's child program. Modes (first argument):
/// wait | ignore | read | prompt | tree N | holders N MS | sleep MS | exit CODE [MS] | conin | conout |
/// readkey | console-info | grandchild-info | oem | list DIR | echo-args ARGS... | edit FILE |
/// ctrl-signal PID c|break [GROUP]. With XT_SPIKE_ROLE=askpass it acts as git's askpass.
/// The portable modes (wait, read, prompt, holders, sleep, exit, echo-args) also run on Linux.
/// </summary>
internal static class Program
{
    private static readonly ManualResetEventSlim Signalled = new();

    public static int Main(string[] args)
    {
        if (Environment.GetEnvironmentVariable("XT_SPIKE_ROLE") == "askpass")
        {
            return AskPass(args);
        }

        string mode = args.Length > 0 ? args[0] : "help";
        string[] rest = args.Length > 1 ? args[1..] : [];
        return mode switch
        {
            "wait" => Wait(ignore: false),
            "ignore" => Wait(ignore: true),
            "read" => Read(),
            "prompt" => Prompt(),
            "tree" => Tree(Int(rest, 0, 2)),
            "holders" => Holders(Int(rest, 0, 2), Int(rest, 1, 3000)),
            "sleep" => Sleep(Int(rest, 0, 1000)),
            "exit" => ExitWith(Int(rest, 0, 0), Int(rest, 1, 0)),
            "conin" => ConIn(),
            "conout" => ConOut(),
            "readkey" => ReadKey(),
            "console-info" => ConsoleInfo(),
            "grandchild-info" => GrandchildInfo(),
            "oem" => Oem(),
            "list" => List(rest.Length > 0 ? rest[0] : "."),
            "echo-args" => EchoArgs(rest),
            "edit" => Edit(rest.Length > 0 ? rest[^1] : ""),
            "ctrl-signal" => CtrlSignal(rest),
            _ => Usage(),
        };
    }

    private static int Usage()
    {
        Console.Error.WriteLine("usage: Child <mode> [args]; see Program.cs");
        return 2;
    }

    private static int Int(string[] args, int index, int fallback) =>
        args.Length > index && int.TryParse(args[index], NumberStyles.Integer, CultureInfo.InvariantCulture, out int value) ? value : fallback;

    private static void Say(string text)
    {
        Console.Out.WriteLine(text);
        Console.Out.Flush();
    }

    private static int Wait(bool ignore)
    {
        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true;
            if (ignore)
            {
                Say($"ignored {e.SpecialKey}");
            }
            else
            {
                Say($"got {e.SpecialKey}, exiting");
                Signalled.Set();
            }
        };
        Say($"ready pid={Environment.ProcessId}");
        Signalled.Wait();
        return 130;
    }

    private static int Read()
    {
        Say("ready, reading stdin");
        string? line;
        while ((line = Console.In.ReadLine()) is not null)
        {
            Say($"read: {line}");
        }

        Say("stdin EOF");
        return 0;
    }

    private static int Prompt()
    {
        Console.Out.Write("Name: ");
        Console.Out.Flush();
        string? name = Console.In.ReadLine();
        if (name is null)
        {
            Say("no input (EOF)");
            return 4;
        }

        Say($"Hello, {name}");
        return 0;
    }

    private static Process StartSelf(params string[] args)
    {
        string path = Environment.ProcessPath!;
        var psi = new ProcessStartInfo(path) { UseShellExecute = false };
        if (Path.GetFileNameWithoutExtension(path).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
        {
            psi.ArgumentList.Add(typeof(Program).Assembly.Location);
        }

        foreach (string arg in args)
        {
            psi.ArgumentList.Add(arg);
        }

        return Process.Start(psi)!;
    }

    private static int Tree(int count)
    {
        var pids = new List<int>();
        for (int i = 0; i < count; i++)
        {
            using Process p = StartSelf("wait");
            pids.Add(p.Id);
        }

        Say($"grandchildren {string.Join(",", pids)}");
        return Wait(ignore: false);
    }

    private static int Holders(int count, int ms)
    {
        var pids = new List<int>();
        for (int i = 0; i < count; i++)
        {
            using Process p = StartSelf("sleep", ms.ToString(CultureInfo.InvariantCulture));
            pids.Add(p.Id);
        }

        Say($"started holders {string.Join(",", pids)}; root exits now");
        return 0;
    }

    private static int Sleep(int ms)
    {
        Thread.Sleep(ms);
        return 0;
    }

    private static int ExitWith(int code, int ms)
    {
        if (OperatingSystem.IsWindows())
        {
            // S-05: where did our standard handles go? (The separate window's own console, or inherited pipes.)
            SpikeLog(ConsoleInfoText());
        }

        Say($"exit-test pid={Environment.ProcessId}: exits with {code} after {ms} ms");
        Thread.Sleep(ms);
        return code;
    }

    private static int ConIn()
    {
        IntPtr h = NativeChild.CreateFileW("CONIN$", NativeChild.GenericRead | NativeChild.GenericWrite, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
        if (h == new IntPtr(-1))
        {
            Say($"CONIN$ open failed: error {Marshal.GetLastPInvokeError()}");
            return 5;
        }

        Say("CONIN$ opened; reading one byte (this blocks on an invisible console)");
        unsafe
        {
            byte b;
            bool ok = NativeChild.ReadFile(h, &b, 1, out uint read, IntPtr.Zero);
            Say($"CONIN$ read returned ok={ok} bytes={read}");
        }

        return 0;
    }

    private static int ConOut()
    {
        using var stream = new FileStream("CONOUT$", FileMode.Open, FileAccess.Write);
        byte[] text = Encoding.ASCII.GetBytes("text written to CONOUT$\r\n");
        stream.Write(text);
        Say("wrote one line to CONOUT$ (not to stdout)");
        return 0;
    }

    private static int ReadKey()
    {
        try
        {
            ConsoleKeyInfo key = Console.ReadKey(intercept: true);
            Say($"readkey returned {key.Key}");
            return 0;
        }
        catch (InvalidOperationException ex)
        {
            Say($"readkey threw InvalidOperationException: {ex.Message}");
            return 3;
        }
    }

    private static string FileTypeName(int std)
    {
        uint type = NativeChild.GetFileType(NativeChild.GetStdHandle(std));
        return type switch { 1 => "disk", 2 => "char", 3 => "pipe", _ => "unknown" };
    }

    private static string ConsoleInfoText()
    {
        IntPtr hwnd = NativeChild.GetConsoleWindow();
        bool visible = hwnd != IntPtr.Zero && NativeChild.IsWindowVisible(hwnd);
        return $"console-info pid={Environment.ProcessId} consoleWindow=0x{hwnd:X} visible={visible} " +
            $"inputCP={NativeChild.GetConsoleCP()} outputCP={NativeChild.GetConsoleOutputCP()} " +
            $"stdin={FileTypeName(-10)} stdout={FileTypeName(-11)} stderr={FileTypeName(-12)}";
    }

    private static int ConsoleInfo()
    {
        Say(ConsoleInfoText());
        return 0;
    }

    private static int GrandchildInfo()
    {
        ConsoleInfo();
        using Process p = StartSelf("console-info");
        p.WaitForExit();
        return 0;
    }

    internal const string Sample = "café ü ß € Ωμέγα 日本 😀";

    private static int Oem()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        int oem = (int)NativeChild.GetOEMCP();
        int ansi = (int)NativeChild.GetACP();
        using Stream stdout = Console.OpenStandardOutput();
        void Line(string label, Encoding encoding)
        {
            stdout.Write(Encoding.ASCII.GetBytes(label + ": "));
            stdout.Write(encoding.GetBytes(Sample));
            stdout.Write("\r\n"u8);
        }

        Line($"oem{oem}", Encoding.GetEncoding(oem));
        Line($"ansi{ansi}", Encoding.GetEncoding(ansi));
        Line("utf8", new UTF8Encoding(false));
        stdout.Flush();
        Console.Error.WriteLine($"GetOEMCP={oem} GetACP={ansi} GetConsoleOutputCP={NativeChild.GetConsoleOutputCP()}");
        return 0;
    }

    private static int List(string dir)
    {
        Console.Error.WriteLine($"Console.OutputEncoding={Console.OutputEncoding.WebName} (cp {Console.OutputEncoding.CodePage}) " +
            $"GetConsoleOutputCP={NativeChild.GetConsoleOutputCP()} GetOEMCP={NativeChild.GetOEMCP()} GetACP={NativeChild.GetACP()}");
        foreach (string entry in Directory.EnumerateFileSystemEntries(dir).Order(StringComparer.Ordinal))
        {
            Console.Out.WriteLine(Path.GetFileName(entry));
        }

        Console.Out.Flush();
        return 0;
    }

    private static int EchoArgs(string[] args)
    {
        using Stream stdout = Console.OpenStandardOutput();
        stdout.Write(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(args, ChildJson.Default.StringArray) + "\n"));
        return 0;
    }

    private static void SpikeLog(string text)
    {
        string? log = Environment.GetEnvironmentVariable("XT_SPIKE_LOG");
        if (!string.IsNullOrEmpty(log))
        {
            File.AppendAllText(log, text + Environment.NewLine, Encoding.UTF8);
        }
    }

    private static int Edit(string file)
    {
        SpikeLog($"edit {file}");
        File.WriteAllText(file, "S-16 spike commit\n", new UTF8Encoding(false));
        return 0;
    }

    private static int AskPass(string[] args)
    {
        string prompt = args.Length > 0 ? args[0] : "";
        SpikeLog($"askpass {prompt.Trim()}");
        using Stream stdout = Console.OpenStandardOutput();
        stdout.Write("xt-spike\n"u8);
        return 0;
    }

    /// <summary>
    /// The ctrl-signal helper of architecture §7.7: leave our own console, attach to the target's,
    /// swallow the event ourselves, send it to the whole console (group 0) or one group, leave.
    /// Exit codes: 0 sent, 10 attach failed, 11 send failed, 2 usage.
    /// </summary>
    private static unsafe int CtrlSignal(string[] args)
    {
        if (args.Length < 2 || !uint.TryParse(args[0], CultureInfo.InvariantCulture, out uint pid))
        {
            return Usage();
        }

        uint ctrlEvent = args[1] == "break" ? 1u : 0u;
        uint group = args.Length > 2 && uint.TryParse(args[2], CultureInfo.InvariantCulture, out uint g) ? g : 0;
        NativeChild.FreeConsole();
        if (!NativeChild.AttachConsole(pid))
        {
            Console.Error.WriteLine($"AttachConsole({pid}) failed: error {Marshal.GetLastPInvokeError()}");
            return 10;
        }

        NativeChild.SetConsoleCtrlHandler(&Swallow, 1);
        bool sent = NativeChild.GenerateConsoleCtrlEvent(ctrlEvent, group);
        int error = Marshal.GetLastPInvokeError();
        NativeChild.FreeConsole();
        if (!sent)
        {
            Console.Error.WriteLine($"GenerateConsoleCtrlEvent failed: error {error}");
            return 11;
        }

        return 0;
    }

    [UnmanagedCallersOnly]
    private static int Swallow(uint ctrlType) => 1;
}

[System.Text.Json.Serialization.JsonSerializable(typeof(string[]))]
internal sealed partial class ChildJson : System.Text.Json.Serialization.JsonSerializerContext;

internal static unsafe partial class NativeChild
{
    internal const uint GenericRead = 0x80000000;
    internal const uint GenericWrite = 0x40000000;

    [LibraryImport("kernel32.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    internal static partial IntPtr CreateFileW(string name, uint access, uint share, IntPtr security, uint disposition, uint flags, IntPtr template);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool ReadFile(IntPtr file, byte* buffer, uint toRead, out uint read, IntPtr overlapped);

    [LibraryImport("kernel32.dll")]
    internal static partial IntPtr GetStdHandle(int std);

    [LibraryImport("kernel32.dll")]
    internal static partial uint GetFileType(IntPtr handle);

    [LibraryImport("kernel32.dll")]
    internal static partial IntPtr GetConsoleWindow();

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool IsWindowVisible(IntPtr hwnd);

    [LibraryImport("kernel32.dll")]
    internal static partial uint GetConsoleCP();

    [LibraryImport("kernel32.dll")]
    internal static partial uint GetConsoleOutputCP();

    [LibraryImport("kernel32.dll")]
    internal static partial uint GetOEMCP();

    [LibraryImport("kernel32.dll")]
    internal static partial uint GetACP();

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool FreeConsole();

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool AttachConsole(uint processId);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool SetConsoleCtrlHandler(delegate* unmanaged<uint, int> handler, int add);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool GenerateConsoleCtrlEvent(uint ctrlEvent, uint processGroupId);
}
