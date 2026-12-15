using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;

namespace XTerminal.Platform.Windows.Tests.Child;

/// <summary>The child program of the Windows process tests. Modes:
/// <c>wait</c> (prints <c>ready pid=N</c>, exits 130 on Ctrl+C or at end of input),
/// <c>signal</c> (prints <c>ready pid=N</c>, exits 130 on Ctrl+C only; never reads its input, as a dev server),
/// <c>ignore</c> (ignores Ctrl+C and end of input),
/// <c>read</c> (echoes lines until end of input),
/// <c>prompt</c> (<c>Name: </c> without a newline, then <c>Hello, name</c>),
/// <c>tree N</c> (first prints <c>injob=True</c> or <c>injob=False</c> from <c>IsProcessInJob</c>, then starts N
/// grandchildren in <c>wait</c> mode, prints their ids, then waits),
/// <c>names</c> (seven non-ASCII names through <c>Console.Out</c>), <c>utf8</c> (the same names as UTF-8 bytes),
/// <c>echo-args</c> (each argument on its own line, as UTF-8), <c>exit CODE</c>.</summary>
internal static partial class Program
{
    /// <summary>The names <c>names</c> and <c>utf8</c> print.</summary>
    private static readonly string[] Names = ["café", "naïve", "Zürich", "señor", "Ελλάδα", "Москва", "日本語"];

    private static readonly ManualResetEventSlim Signalled = new();

    public static int Main(string[] args)
    {
        string mode = args.Length > 0 ? args[0] : string.Empty;
        string[] rest = args.Length > 1 ? args[1..] : [];
        return mode switch
        {
            "wait" => Wait(ignore: false),
            "signal" => Signal(),
            "ignore" => Wait(ignore: true),
            "read" => Read(),
            "prompt" => Prompt(),
            "tree" => Tree(rest.Length > 0 ? int.Parse(rest[0], CultureInfo.InvariantCulture) : 2),
            "names" => PrintNames(),
            "utf8" => PrintUtf8(),
            "echo-args" => EchoArgs(rest),
            "exit" => rest.Length > 0 ? int.Parse(rest[0], CultureInfo.InvariantCulture) : 0,
            _ => Usage(),
        };
    }

    private static int Usage()
    {
        Console.Error.WriteLine("usage: Child wait|signal|ignore|read|prompt|tree N|names|utf8|echo-args ...|exit CODE");
        return 2;
    }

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
                Say("ignored Ctrl+C");
            }
            else
            {
                Say("got Ctrl+C, exiting");
                Signalled.Set();
            }
        };

        // End of input stops a waiting child too, as the first step of Stop (D-082 item 2) does for many programs.
        var reader = new Thread(() =>
        {
            while (Console.In.ReadLine() is not null)
            {
            }

            if (!ignore)
            {
                Say("end of input, exiting");
                Signalled.Set();
            }
        })
        { IsBackground = true };
        reader.Start();
        Say($"ready pid={Environment.ProcessId.ToString(CultureInfo.InvariantCulture)}");
        Signalled.Wait();
        return 130;
    }

    /// <summary>Waits for Ctrl+C only, and never reads its input, as a dev server does: end of input doesn't stop it.</summary>
    private static int Signal()
    {
        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true;
            Say("got Ctrl+C, exiting");
            Signalled.Set();
        };
        Say($"ready pid={Environment.ProcessId.ToString(CultureInfo.InvariantCulture)}");
        Signalled.Wait();
        return 130;
    }

    private static int Read()
    {
        Say("ready, reading");
        string? line;
        while ((line = Console.In.ReadLine()) is not null)
        {
            Say("read: " + line);
        }

        Say("end of input");
        return 0;
    }

    private static int Prompt()
    {
        Console.Out.Write("Name: ");
        Console.Out.Flush();
        string? name = Console.In.ReadLine();
        Say(name is null ? "no input" : "Hello, " + name);
        return name is null ? 4 : 0;
    }

    private static int Tree(int count)
    {
        // First: was this process in a job when it started running? The launcher assigns the job while it is suspended.
        bool inJob;
        using (Process self = Process.GetCurrentProcess())
        {
            inJob = IsProcessInJob(self.Handle, IntPtr.Zero, out bool result) && result;
        }

        Say("injob=" + (inJob ? "True" : "False"));
        var ids = new List<string>();
        for (int i = 0; i < count; i++)
        {
            var start = new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false };
            if (Path.GetFileNameWithoutExtension(Environment.ProcessPath!).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
            {
                start.ArgumentList.Add(typeof(Program).Assembly.Location);
            }

            start.ArgumentList.Add("wait");
            using Process child = Process.Start(start)!;
            ids.Add(child.Id.ToString(CultureInfo.InvariantCulture));
        }

        Say("grandchildren " + string.Join(",", ids));
        return Wait(ignore: false);
    }

    private static int PrintNames()
    {
        foreach (string name in Names)
        {
            Console.Out.WriteLine(name);
        }

        Console.Out.Flush();
        return 0;
    }

    private static int PrintUtf8()
    {
        using Stream stdout = Console.OpenStandardOutput();
        foreach (string name in Names)
        {
            stdout.Write(Encoding.UTF8.GetBytes(name + "\r\n"));
        }

        return 0;
    }

    private static int EchoArgs(string[] args)
    {
        using Stream stdout = Console.OpenStandardOutput();
        foreach (string arg in args)
        {
            stdout.Write(Encoding.UTF8.GetBytes("[" + arg + "]\r\n"));
        }

        return 0;
    }

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool IsProcessInJob(IntPtr process, IntPtr job, [MarshalAs(UnmanagedType.Bool)] out bool result);
}
