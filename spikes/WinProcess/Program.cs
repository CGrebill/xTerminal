using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;

namespace XTerminal.Spikes.WinProcess;

/// <summary>
/// Spikes S-01, S-02, S-04, S-05, S-11 and S-16. Usage:
/// <c>WinProcess [all|selftest|s01|s02|s04|s05|s11|s16][,more] [--out report.md] [--helper path]
/// [--child path] [--offline] [--keep] [--all-volumes] [--path dir]...</c>
/// On Windows the process relaunches itself as a worker that drops its console (like the GUI app)
/// and the first process relays its progress.
/// </summary>
internal static class Program
{
    private static readonly string[] SpikeIds = ["s01", "s02", "s04", "s05", "s11", "s16"];

    public static string HarnessPath =>
        Environment.ProcessPath is string path && !Path.GetFileNameWithoutExtension(path).Equals("dotnet", StringComparison.OrdinalIgnoreCase)
            ? path
            : typeof(Program).Assembly.Location;

    public static async Task<int> Main(string[] args)
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        if (args.Length > 0 && args[0] == "backstop-child")
        {
            return BackstopChild(args.Length > 1 ? args[1] : "DotNet");
        }

        bool worker = args.Contains("--worker");
        if (!TryParse(args.Where(a => a != "--worker").ToArray(), out Options options, out int parentPid, out string? error))
        {
            Console.Error.WriteLine(error);
            Console.Error.WriteLine("usage: WinProcess [all|selftest|s01|s02|s04|s05|s11|s16][,more] [--out file.md] [--helper path] [--child path] [--offline] [--keep] [--all-volumes] [--path dir]...");
            return 2;
        }

        foreach (string? path in (string?[])[options.Helper, options.Child])
        {
            if (path is not null && !File.Exists(path))
            {
                Console.Error.WriteLine($"not found: {path}");
                return 2;
            }
        }

        if (OperatingSystem.IsWindows() && !worker)
        {
            return RunFront(args);
        }

        return await RunWorkerAsync(options, parentPid).ConfigureAwait(false);
    }

    private static bool TryParse(string[] args, out Options options, out int parentPid, out string? error)
    {
        options = new Options();
        parentPid = 0;
        error = null;
        var paths = new List<string>();
        string? command = null;
        for (int i = 0; i < args.Length; i++)
        {
            string arg = args[i];
            string? Next() => i + 1 < args.Length ? args[++i] : null;
            switch (arg)
            {
                case "--out":
                    options = options with { Out = Next() };
                    break;
                case "--helper":
                    options = options with { Helper = Next() };
                    break;
                case "--child":
                    options = options with { Child = Next() };
                    break;
                case "--offline":
                    options = options with { Offline = true };
                    break;
                case "--keep":
                    options = options with { Keep = true };
                    break;
                case "--all-volumes":
                    options = options with { AllVolumes = true };
                    break;
                case "--path":
                    if (Next() is string p)
                    {
                        paths.Add(p);
                    }

                    break;
                case "--parent":
                    parentPid = int.TryParse(Next(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int pid) ? pid : 0;
                    break;
                default:
                    if (arg.StartsWith("--", StringComparison.Ordinal) || command is not null)
                    {
                        error = $"unknown argument: {arg}";
                        return false;
                    }

                    command = arg.ToLowerInvariant();
                    break;
            }
        }

        options = options with { Command = command ?? "all", Paths = paths };
        foreach (string part in options.Command.Split(','))
        {
            if (part is not ("all" or "selftest") && !SpikeIds.Contains(part))
            {
                error = $"unknown command: {part}";
                return false;
            }
        }

        return true;
    }

    /// <summary>Relaunches as a worker with redirected output and relays it, so the worker can drop its console.</summary>
    private static int RunFront(string[] args)
    {
        var psi = new ProcessStartInfo(Environment.ProcessPath!)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        if (HarnessPath != Environment.ProcessPath)
        {
            psi.ArgumentList.Add(HarnessPath);
        }

        psi.ArgumentList.Add("--worker");
        psi.ArgumentList.Add("--parent");
        psi.ArgumentList.Add(Environment.ProcessId.ToString(CultureInfo.InvariantCulture));
        foreach (string arg in args)
        {
            psi.ArgumentList.Add(arg);
        }

        Stopper.Init(); // spike fix: the front shares a console with the worker's children; survive a swallowed Ctrl+C
        Console.OutputEncoding = Encoding.UTF8;
        using Process worker = Process.Start(psi)!;
        worker.OutputDataReceived += (_, e) =>
        {
            if (e.Data is not null)
            {
                Console.WriteLine(e.Data);
            }
        };
        worker.ErrorDataReceived += (_, e) =>
        {
            if (e.Data is not null)
            {
                Console.Error.WriteLine(e.Data);
            }
        };
        worker.BeginOutputReadLine();
        worker.BeginErrorReadLine();
        // With a timeout, WaitForExit doesn't wait for pipe EOF, which a stray grandchild could hold.
        while (!worker.WaitForExit(500))
        {
        }

        Thread.Sleep(200);
        return worker.ExitCode;
    }

    private static async Task<int> RunWorkerAsync(Options options, int parentPid)
    {
        bool windows = OperatingSystem.IsWindows();
        if (windows)
        {
            // Behave like the GUI app: no console of our own.
            Native.FreeConsole();
            Stopper.Init();
            WatchParent(parentPid);
        }

        string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        string outPath = Path.GetFullPath(options.Out ?? Path.Combine(DefaultFolder(), $"WinProcess-report-{stamp}.md"));
        Log.Open(Path.ChangeExtension(outPath, ".log"));
        Log.Write($"report: {outPath}");

        var report = new Report();
        using var ws = new Workspace(options);
        report.AddRedaction(ws.Root, "<workspace>");
        Stopper.HelperPath = ws.Helper;
        if (windows)
        {
            await ws.ProbeAsync().ConfigureAwait(false);
        }

        Header(report, ws, windows);
        string[] commands = options.Command.Split(',').SelectMany(c => c == "all" ? (string[])["selftest", .. SpikeIds] : [c]).Distinct().ToArray();
        bool selfTestPassed = true;
        foreach (string command in commands)
        {
            try
            {
                switch (command)
                {
                    case "selftest":
                        selfTestPassed = await SelfTest.RunAsync(ws, report).ConfigureAwait(false);
                        break;
                    case var id when !windows:
                        report.Heading(2, Title(id));
                        report.Para("Not run: needs Windows (README).");
                        break;
                    case "s01":
                        await S01Console.RunAsync(ws, report).ConfigureAwait(false);
                        break;
                    case "s02":
                        await S02StopAndJobs.RunAsync(ws, report).ConfigureAwait(false);
                        break;
                    case "s04":
                        await S04Encodings.RunAsync(ws, report).ConfigureAwait(false);
                        break;
                    case "s05":
                        await S05SeparateWindow.RunAsync(ws, report).ConfigureAwait(false);
                        break;
                    case "s11":
                        await S11RecycleBin.RunAsync(ws, report).ConfigureAwait(false);
                        break;
                    case "s16":
                        await S16InstallPaths.RunAsync(ws, report).ConfigureAwait(false);
                        break;
                }
            }
#pragma warning disable CA1031 // One spike failing must not lose the others' numbers.
            catch (Exception ex)
#pragma warning restore CA1031
            {
                Log.Write($"{command} failed: {ex}");
                report.Para($"**{command} stopped with an error:** `{ex.GetType().Name}: {ex.Message}`");
            }

            Directory.CreateDirectory(Path.GetDirectoryName(outPath)!);
            await File.WriteAllTextAsync(outPath, report.ToString(), new UTF8Encoding(false)).ConfigureAwait(false);
        }

        Log.Write($"done; report written to {outPath}");
        Log.Close();
        return selfTestPassed ? 0 : 1;
    }

    private static string Title(string id) => id switch
    {
        "s01" => "S-01 Captured programs without a console",
        "s02" => "S-02 Stop ladder and jobs",
        "s04" => "S-04 Encodings",
        "s05" => "S-05 Separate window",
        "s11" => "S-11 Recycle Bin undo",
        "s16" => "S-16 Install paths",
        _ => id,
    };

    private static void Header(Report r, Workspace ws, bool windows)
    {
        r.Line("# WinProcess spike report (S-01, S-02, S-04, S-05, S-11, S-16)");
        r.Line();
        r.Para(windows
            ? "Numbers from this machine. Evidence only: the go/no-go call against the roadmap's go bars is the owner's, written in `docs/design/research/spikes/`."
            : "**Container result (Linux, no GPU) - not the owner's machine; no go/no-go verdict.** Only the self-test runs here; every spike needs Windows.");
        r.Bullet($"Generated: {DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)}");
        r.Bullet($"OS: {RuntimeInformation.OSDescription}{(windows ? " " + WindowsVersion() : "")}, {RuntimeInformation.OSArchitecture}");
        r.Bullet($"CPU: {Cpu()}, {Environment.ProcessorCount} logical processors");
        r.Bullet($".NET: {RuntimeInformation.FrameworkDescription}; harness {(typeof(Program).Assembly.GetName().Version)}; build {BuildFlavour()}");
        if (windows)
        {
            r.Bullet($"Harness: console window after FreeConsole = {(Native.GetConsoleWindow() == IntPtr.Zero ? "none (like the GUI app)" : "present")}; " +
                $"harness itself in a job = {Cases.YesNo(JobObject.SelfInJob())}");
        }

        r.Bullet($"Child: `{ws.Child}`; ctrl-signal helper: `{ws.Helper}`");
        r.Bullet("Tools: " + string.Join(", ", ws.Tools.Select(t => $"{t.Key} {(t.Value is null ? "not found" : "found")}")));
        r.Line();
    }

    private static string BuildFlavour()
    {
#if DEBUG
        return "Debug";
#else
        return "Release";
#endif
    }

    private static string WindowsVersion()
    {
        if (!OperatingSystem.IsWindows())
        {
            return "";
        }

        using RegistryKey? key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion");
        return $"({key?.GetValue("ProductName")} {key?.GetValue("DisplayVersion")}, build {key?.GetValue("CurrentBuild")}.{key?.GetValue("UBR")})";
    }

    private static string Cpu()
    {
        if (OperatingSystem.IsWindows())
        {
            using RegistryKey? key = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0");
            return (key?.GetValue("ProcessorNameString") as string)?.Trim() ?? "unknown";
        }

        try
        {
            string? line = File.ReadLines("/proc/cpuinfo").FirstOrDefault(l => l.StartsWith("model name", StringComparison.Ordinal));
            return line?[(line.IndexOf(':', StringComparison.Ordinal) + 1)..].Trim() ?? "unknown";
        }
        catch (IOException)
        {
            return "unknown";
        }
    }

    /// <summary>spikes/WinProcess/private/ when run from the repository (git-ignored), else the current folder.</summary>
    private static string DefaultFolder()
    {
        for (DirectoryInfo? dir = new(Environment.CurrentDirectory); dir is not null; dir = dir.Parent)
        {
            string spike = Path.Combine(dir.FullName, "spikes", "WinProcess");
            if (File.Exists(Path.Combine(spike, "WinProcess.csproj")))
            {
                return Path.Combine(spike, "private");
            }

            if (File.Exists(Path.Combine(dir.FullName, "WinProcess.csproj")))
            {
                return Path.Combine(dir.FullName, "private");
            }
        }

        return Environment.CurrentDirectory;
    }

    private static void WatchParent(int parentPid)
    {
        if (parentPid <= 0)
        {
            return;
        }

        var thread = new Thread(() =>
        {
            try
            {
                using Process parent = Process.GetProcessById(parentPid);
                parent.WaitForExit();
            }
            catch (ArgumentException)
            {
            }

            // The front process was closed (Ctrl+C in its terminal): stop; the backstop job ends our children.
            Environment.Exit(3);
        })
        { IsBackground = true, Name = "parent watch" };
        thread.Start();
    }

    /// <summary>Internal: starts `Child wait` with a launcher, reports its pid and waits to be killed (S-02 backstop check).</summary>
    private static int BackstopChild(string launcherName)
    {
        Launcher launcher = Enum.TryParse(launcherName, out Launcher parsed) ? parsed : Launcher.DotNet;
        LaunchSpec spec = Workspace.ExeSpec(Workspace.FindExe(AppContext.BaseDirectory, "Child"), "wait") with { Launcher = launcher };
        CapturedRun run = CapturedRun.Start(spec);
        run.LeaveRunning = true;
        Console.Out.WriteLine(run.StartError is null
            ? $"child {run.Pid} (in per-command job: {Cases.YesNo(run.InCommandJob)}, assign: {run.AssignError ?? "ok"})"
            : $"start failed: {run.StartError}");
        Console.Out.Flush();
        Thread.Sleep(Timeout.Infinite);
        return 0;
    }
}
