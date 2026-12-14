using Microsoft.Win32;

namespace XTerminal.Spikes.WinProcess;

/// <summary>S-05: the separate window keeps the exit code and the job (§7.7).</summary>
internal static class S05SeparateWindow
{
    private static readonly Dictionary<string, string> KnownTerminals = new(StringComparer.OrdinalIgnoreCase)
    {
        ["{00000000-0000-0000-0000-000000000000}"] = "Let Windows decide",
        ["{B23D10C0-E52E-411E-9D5B-C09FDF709C7D}"] = "Windows Console Host",
        ["{2EACA947-7F5F-4CFA-BA87-8F7FBEEFBE69}"] = "Windows Terminal (console part)",
        ["{E12CFF52-A866-4C77-9A90-F570A7AA2C6B}"] = "Windows Terminal (terminal part)",
        ["{06EC847C-C0A5-46B8-92CB-7C92F6E35CD5}"] = "Windows Terminal Preview (console part)",
        ["{86633F1F-6454-40EC-89CE-DA4EBA977EE2}"] = "Windows Terminal Preview (terminal part)",
    };

    public static async Task RunAsync(Workspace ws, Report r)
    {
        Log.Write("S-05: separate window");
        r.Heading(2, "S-05 Separate window");
        using (RegistryKey? key = Registry.CurrentUser.OpenSubKey(@"Console\%%Startup"))
        {
            string console = key?.GetValue("DelegationConsole") as string ?? "(not set)";
            string terminal = key?.GetValue("DelegationTerminal") as string ?? "(not set)";
            r.Para($"Default terminal (HKCU\\Console\\%%Startup): DelegationConsole = `{console}` ({Known(console)}), " +
                $"DelegationTerminal = `{terminal}` ({Known(terminal)}). Names are from the harness's own table; check them.");
        }

        string log = Path.Combine(ws.Root, "s05-child.log");
        r.Para("Launch: no redirection, `CreateNoWindow = false`, no `UseShellExecute`, not in the backstop " +
            "(`KillOnParentExit = false`), suspended start into an own non-killing job. The harness has no " +
            "console, like the app, so Windows creates a new one.");
        var rows = new List<IReadOnlyList<string>>
        {
            await Cases.RowAsync("exit code", 8, () => ExitCodeAsync("Child exit 7 after 2.5 s", ws.ChildSpec("exit", "7", "2500")
                with { Environment = new Dictionary<string, string?> { ["XT_SPIKE_LOG"] = log } }, 7, log)).ConfigureAwait(false),
            await Cases.RowAsync("cmd exit", 8, () => ExitCodeAsync("cmd /c exit 5 (after ping delay)", new LaunchSpec
            {
                Program = LaunchSpec.CmdExe,
                RawArguments = "/d /c \"ping -n 3 127.0.0.1 >nul & exit 5\"",
            }, 5, null)).ConfigureAwait(false),
        };
        r.Table(["Case", "Exit code recorded", "Expected", "Exit after", "In the job while running", "New visible windows", "Still visible 2 s after exit", "Child's own console (its log)"], rows);
        r.Para("The harness's own standard handles are pipes (to the relaying first process), while the app has none; " +
            "the last column shows whether the child got the new console's handles (`char`) or inherited pipes (`pipe`).");

        var stopRows = new List<IReadOnlyList<string>>
        {
            await Cases.RowAsync("job kill", 6, () => StopAsync(ws, StopMethod.JobTerminate)).ConfigureAwait(false),
            await Cases.RowAsync("ctrl-c helper", 6, () => StopAsync(ws, StopMethod.CtrlCHelper)).ConfigureAwait(false),
        };
        r.Table(["Stop", "Stopped", "Root exit", "Tree gone", "Exit code", "Windows still visible 2 s later"], stopRows);
    }

    private static string Known(string guid) => KnownTerminals.TryGetValue(guid, out string? name) ? name : "unknown";

    private static LaunchSpec Separate(LaunchSpec spec) => spec with { Capture = false, KillOnParentExit = false, UseJob = true };

    private static async Task<IReadOnlyList<string>> ExitCodeAsync(string name, LaunchSpec spec, int expected, string? log)
    {
        CapturedRun? current = null;
        using var watch = new WindowWatch(pid => current?.Job?.ContainsPid(pid) == true);
        current = CapturedRun.Start(Separate(spec));
        await using CapturedRun run = current;
        if (run.StartError is not null)
        {
            return [name, run.StartError, "", "", "", "", "", ""];
        }

        await Task.Delay(1000).ConfigureAwait(false);
        string inJob = run.Job?.Describe() ?? "no job";
        bool exited = await run.WaitExitAsync(20000).ConfigureAwait(false);
        await Task.Delay(2000).ConfigureAwait(false);
        string still = string.Join("; ", watch.StillVisible());
        return [name, exited ? run.ExitText : "did not exit in 20 s", expected.ToString(System.Globalization.CultureInfo.InvariantCulture),
            Cases.Ms(run.RootExitMs), inJob, watch.Summary(), still.Length == 0 ? "none" : still,
            log is null ? "n/a" : File.Exists(log) ? string.Join(" / ", File.ReadAllLines(log)) : "no log written"];
    }

    private static async Task<IReadOnlyList<string>> StopAsync(Workspace ws, StopMethod method)
    {
        using var watch = new WindowWatch();
        await using CapturedRun run = CapturedRun.Start(Separate(ws.ChildSpec("wait")));
        if (run.StartError is not null)
        {
            return [method.ToString(), run.StartError, "", "", "", ""];
        }

        await Task.Delay(1500).ConfigureAwait(false);
        StopResult result = await Stopper.StopAsync(run, method, "separate window").ConfigureAwait(false);
        await Task.Delay(2000).ConfigureAwait(false);
        string still = string.Join("; ", watch.StillVisible());
        return [method.ToString(), Cases.YesNo(result.Stopped) + (result.Detail.Length > 0 ? $" ({result.Detail})" : "") + $"; ended by {result.EndedBy}",
            Cases.Ms(result.RootExitMs), Cases.Ms(result.JobEmptyMs), run.ExitText, still.Length == 0 ? "none" : still];
    }
}
