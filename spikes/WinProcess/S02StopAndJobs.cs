using System.Diagnostics;
using System.Globalization;
using System.Text.Json;

namespace XTerminal.Spikes.WinProcess;

/// <summary>S-02: job nesting, the stop ladder, block completion, build servers and .cmd escaping (§7.3, §7.6).</summary>
internal static class S02StopAndJobs
{
    private sealed record Target(string Name, Func<LaunchSpec> Spec, string Marker, int ReadyTimeoutMs);

    public static async Task RunAsync(Workspace ws, Report r)
    {
        r.Heading(2, "S-02 Stop ladder and jobs");
        await NestingAsync(ws, r).ConfigureAwait(false);
        await HelperLatencyAsync(ws, r).ConfigureAwait(false);
        await LadderAsync(ws, r).ConfigureAwait(false);
        await CompletionAsync(ws, r).ConfigureAwait(false);
        await BuildServersAsync(ws, r).ConfigureAwait(false);
        await EscapingAsync(ws, r).ConfigureAwait(false);
    }

    private static async Task NestingAsync(Workspace ws, Report r)
    {
        Log.Write("S-02: job nesting");
        r.Heading(3, "Suspended start, per-command job, nesting under the backstop");
        r.Para("Each launcher starts `Child wait` suspended, assigns it to a new per-command job (no limits, " +
            "not kill-on-close), then resumes it. DotNet = .NET 11 `StartSuspended` + `KillOnParentExit` + " +
            "`SafeProcessHandle.Resume()`; Native = own `CreateProcessW` with `CREATE_SUSPENDED` and an own " +
            "kill-on-close backstop job.");
        var rows = new List<IReadOnlyList<string>>();
        foreach (Launcher launcher in (Launcher[])[Launcher.DotNet, Launcher.Native])
        {
            rows.Add(await Cases.RowAsync(launcher.ToString(), 8, async () =>
            {
                await using CapturedRun run = CapturedRun.Start(ws.ChildSpec("wait") with { Launcher = launcher });
                if (run.StartError is not null)
                {
                    return [launcher.ToString(), run.StartError, "", "", "", "", "", ""];
                }

                bool ready = await run.WaitForTextAsync("ready", 10000).ConfigureAwait(false);
                // Closing the per-command job handle must not kill the command (build servers survive the block).
                int pid = run.Pid;
                run.Job!.Dispose();
                await Task.Delay(500).ConfigureAwait(false);
                bool aliveAfterClose = JobObject.IsAlive(pid);
                KillPid(pid);
                return [launcher.ToString(), run.AssignError ?? "ok", Cases.YesNo(run.InCommandJob), Cases.YesNo(run.InAnyJob),
                    run.ResumeNote, Cases.Ms(run.StartedMs), Cases.YesNo(ready), Cases.YesNo(aliveAfterClose)];
            }).ConfigureAwait(false));
        }

        r.Table(["Launcher", "Assign to per-command job", "In per-command job", "In some job", "Resumed with", "Launch to resumed", "Child printed ready", "Alive 500 ms after the job handle closed"], rows);

        r.Para("Backstop: a sacrificial copy of the harness starts `Child wait` with the launcher, prints its pid, " +
            "and is then killed (only that process). The row says whether the child died with it.");
        rows.Clear();
        foreach (Launcher launcher in (Launcher[])[Launcher.DotNet, Launcher.Native])
        {
            rows.Add(await Cases.RowAsync(launcher.ToString(), 4, async () =>
            {
                LaunchSpec spec = Workspace.ExeSpec(Program.HarnessPath, "backstop-child", launcher.ToString()) with { UseJob = false, KillOnParentExit = false };
                await using CapturedRun parent = CapturedRun.Start(spec);
                if (parent.StartError is not null || !await parent.WaitForTextAsync("child ", 20000).ConfigureAwait(false))
                {
                    return [launcher.ToString(), "sacrificial harness didn't report a child: " + (parent.StartError ?? Report.Excerpt(parent.AllText)), "", ""];
                }

                string line = parent.Stdout.Split('\n').First(l => l.StartsWith("child ", StringComparison.Ordinal));
                int childPid = int.Parse(line["child ".Length..].Split(' ')[0], CultureInfo.InvariantCulture);
                bool aliveBefore = JobObject.IsAlive(childPid);
                using (var p = Process.GetProcessById(parent.Pid))
                {
                    p.Kill(entireProcessTree: false);
                }

                var clock = Stopwatch.StartNew();
                while (JobObject.IsAlive(childPid) && clock.ElapsedMilliseconds < 3000)
                {
                    await Task.Delay(10).ConfigureAwait(false);
                }

                bool aliveAfter = JobObject.IsAlive(childPid);
                if (aliveAfter)
                {
                    KillPid(childPid);
                }

                return [launcher.ToString(), Cases.YesNo(aliveBefore), aliveAfter ? "no: child still running after 3 s (killed by the harness)" : $"yes, within {clock.ElapsedMilliseconds} ms", line.Trim()];
            }).ConfigureAwait(false));
        }

        r.Table(["Launcher", "Child alive before", "Child died with its parent", "Reported"], rows);
    }

    private static async Task HelperLatencyAsync(Workspace ws, Report r)
    {
        Log.Write("S-02: helper latency");
        await using CapturedRun target = CapturedRun.Start(ws.ChildSpec("ignore"));
        if (target.StartError is not null || !await target.WaitForTextAsync("ready", 10000).ConfigureAwait(false))
        {
            r.Para("Helper round trip: the target didn't start: " + (target.StartError ?? Report.Excerpt(target.AllText)));
            return;
        }

        var times = new List<double>();
        var details = new List<string>();
        for (int i = 0; i < 5; i++)
        {
            (bool ok, string detail, double ms) = await Stopper.HelperAsync(target.Pid, ctrlBreak: false, 0).ConfigureAwait(false);
            times.Add(ms);
            if (!ok)
            {
                details.Add(detail);
            }
        }

        await Task.Delay(200).ConfigureAwait(false);
        int delivered = target.Stdout.Split('\n').Count(l => l.StartsWith("ignored", StringComparison.Ordinal));
        times.Sort();
        r.Para($"Helper round trip (start `{Path.GetFileName(ws.Helper)} ctrl-signal`, attach, send CTRL_C, exit), 5 runs against " +
            $"`Child ignore`: median {Cases.Ms(times[2])}, min {Cases.Ms(times[0])}, max {Cases.Ms(times[4])}; " +
            $"events seen by the target: {delivered} of 5" + (details.Count > 0 ? "; failures: " + string.Join("; ", details.Distinct()) : "") + ". " +
            "The shipped helper is NativeAOT; with the default JIT-built child this includes .NET startup. " +
            "Run with `--helper <NativeAOT Child.exe>` for the real figure (README).");
    }

    private static List<Target> Targets(Workspace ws, out List<string> skipped)
    {
        skipped = [];
        var targets = new List<Target>
        {
            new("Child wait (obeys Ctrl+C)", () => ws.ChildSpec("wait"), "ready", 10000),
            new("Child ignore (ignores Ctrl+C)", () => ws.ChildSpec("ignore"), "ready", 10000),
            new("Child read (exits on EOF)", () => ws.ChildSpec("read"), "ready", 10000),
            new("Child tree (2 grandchildren)", () => ws.ChildSpec("tree", "2"), "grandchildren", 10000),
        };
        if (ws.Tools["python"] is string python)
        {
            string loop = ws.PythonLoop();
            targets.Add(new("python loop.py", () => LaunchSpec.For(python, "-u", loop), "ready", 15000));
        }
        else
        {
            skipped.Add("python");
        }

        if (ws.Tools["dotnet"] is string dotnet)
        {
            string app = ws.ConsoleApp("RunApp");
            targets.Add(new("dotnet run (console app)", () => LaunchSpec.For(dotnet, "run", "--no-build", "--project", app), "ready", 60000));
        }
        else
        {
            skipped.Add("dotnet");
        }

        if (ws.Tools["npm"] is string npm)
        {
            string dir = ws.NpmDevProject();
            targets.Add(new("npm run dev (.cmd shim)", () => LaunchSpec.For(npm, "run", "dev") with { WorkingFolder = dir }, "ready", 60000));
        }
        else
        {
            skipped.Add("npm");
        }

        return targets;
    }

    private static async Task LadderAsync(Workspace ws, Report r)
    {
        Log.Write("S-02: stop ladder");
        r.Heading(3, "Stop: each step alone, then the ladder");
        r.Para("Times are from Stop requested. Signal = the step returned (for the helper: helper exited). " +
            "Root exit = the command's own process exited. Tree gone = the per-command job has no active " +
            "process; it is polled, so it is quantised to the Windows timer tick (about 15 ms), while root exit is " +
            "exact. A sibling `Child wait` runs beside each target; it must survive. Cap: 3 s per step, then the job " +
            "is killed and the row says so. Architecture §10.6 asks for Stop visible < 300 ms.");
        List<Target> targets = Targets(ws, out List<string> skipped);
        if (ws.Tools["dotnet"] is string dotnet)
        {
            string app = Path.Combine(ws.Root, "RunApp");
            Log.Write("  building the dotnet run target (not timed)");
            await using CapturedRun build = await CapturedRun.RunAsync(LaunchSpec.For(dotnet, "build", app, "-nologo", "-v", "q"), 300000).ConfigureAwait(false);
            if (build.ExitCode != 0)
            {
                r.Para("The dotnet run target failed to build: " + Report.Excerpt(build.AllText, 3));
            }
        }

        var rows = new List<IReadOnlyList<string>>();
        StopMethod[] methods = [StopMethod.CloseInput, StopMethod.CtrlCHelper, StopMethod.CtrlCInProcess, StopMethod.CtrlBreakGroup, StopMethod.JobTerminate, StopMethod.Ladder];
        foreach (Target target in targets)
        {
            foreach (Launcher launcher in (Launcher[])[Launcher.DotNet, Launcher.Native])
            {
                if (launcher == Launcher.Native && !target.Name.StartsWith("Child", StringComparison.Ordinal))
                {
                    continue;
                }

                foreach (StopMethod method in methods)
                {
                    Log.Write($"  {target.Name} / {launcher} / {method}");
                    rows.Add(await Cases.RowAsync(target.Name, 10, () => OneStopAsync(ws, target, launcher, method)).ConfigureAwait(false));
                }
            }
        }

        r.Table(["Target", "Launcher", "Step", "Stopped", "Signal", "Root exit", "Tree gone", "Ended by", "Sibling alive", "Output after Stop / detail"], rows);
        if (skipped.Count > 0)
        {
            r.Para("Skipped (not installed): " + string.Join(", ", skipped) + ".");
        }
    }

    private static async Task<IReadOnlyList<string>> OneStopAsync(Workspace ws, Target target, Launcher launcher, StopMethod method)
    {
        await using CapturedRun sibling = CapturedRun.Start(ws.ChildSpec("wait"));
        LaunchSpec spec = target.Spec() with { Launcher = launcher, NewProcessGroup = method == StopMethod.CtrlBreakGroup };
        await using CapturedRun run = CapturedRun.Start(spec);
        if (run.StartError is not null)
        {
            return [target.Name, launcher.ToString(), method.ToString(), "not started", "", "", "", "", "", run.StartError];
        }

        if (!await run.WaitForTextAsync(target.Marker, target.ReadyTimeoutMs).ConfigureAwait(false))
        {
            return [target.Name, launcher.ToString(), method.ToString(), "not ready", "", "", "", "", "", Report.Excerpt(run.AllText, 3)];
        }

        int before = run.AllText.Length;
        StopResult result = await Stopper.StopAsync(run, method, target.Name).ConfigureAwait(false);
        await run.WaitEofAsync(300).ConfigureAwait(false);
        string after = run.AllText;
        string output = after.Length > before ? Report.Excerpt(after[before..]) : "(nothing)";
        bool siblingAlive = sibling.StartError is null && !sibling.Exited.IsCompleted;
        string detail = result.Detail.Length > 0 ? output + "; " + result.Detail : output;
        return [target.Name, launcher.ToString(), method.ToString(), Cases.YesNo(result.Stopped), Cases.Ms(result.SignalMs),
            Cases.Ms(result.RootExitMs), Cases.Ms(result.JobEmptyMs), result.EndedBy, Cases.YesNo(siblingAlive), detail];
    }

    private static async Task CompletionAsync(Workspace ws, Report r)
    {
        Log.Write("S-02: completion (root exit vs pipe EOF)");
        r.Heading(3, "Block completion: root exit versus pipe EOF");
        r.Para("Completion is the root's exit plus a 250 ms drain (§7.3). EOF is watched for up to 8 s more.");
        var rows = new List<IReadOnlyList<string>>
        {
            await Cases.RowAsync("Child holders 2 3000", 7, async () =>
            {
                await using CapturedRun run = await CapturedRun.RunAsync(ws.ChildSpec("holders", "2", "3000"), 10000, drainMs: 250, eofCapMs: 8000).ConfigureAwait(false);
                return Completion("Child holders 2 3000 (grandchildren keep the pipe 3 s)", run, "n/a");
            }).ConfigureAwait(false),
        };

        string script = Path.Combine(ws.Root, "start-test.cmd");
        File.WriteAllText(script,
            "@echo off\r\necho starting\r\n" +
            $"start \"\" /b \"{ws.Child}\" sleep 4000\r\n" +
            $"start \"xt-spike start window\" \"{ws.Child}\" exit 0 2500\r\n" +
            "echo cmd done\r\n");
        rows.Add(await Cases.RowAsync(".cmd that runs start", 7, async () =>
        {
            CapturedRun? current = null;
            using var watch = new WindowWatch(pid => current?.Job?.ContainsPid(pid) == true);
            current = CapturedRun.Start(LaunchSpec.For(script));
            await using CapturedRun run = current;
            await run.WaitExitAsync(15000).ConfigureAwait(false);
            await run.WaitEofAsync(250).ConfigureAwait(false);
            string jobAtExit = run.LingeringAtExit;
            await run.WaitEofAsync(8000).ConfigureAwait(false);
            await Task.Delay(300).ConfigureAwait(false);
            return Completion(".cmd that runs `start` (one /b, one new window)", run, watch.Summary(), jobAtExit);
        }).ConfigureAwait(false));
        r.Table(["Case", "Root exit", "EOF", "EOF within the drain", "In the job at root exit", "New visible windows", "Output"], rows);
    }

    private static List<string> Completion(string name, CapturedRun run, string windows, string? lingering = null)
    {
        double eof = Math.Max(run.StdoutEofMs, run.StderrEofMs);
        bool eofReached = run.EofReached;
        return [name, Cases.Ms(run.RootExitMs), eofReached ? Cases.Ms(eof) : "no EOF within the cap",
            Cases.YesNo(eofReached && eof - run.RootExitMs <= 250), (lingering ?? run.LingeringAtExit) is { Length: > 0 } l ? l : "none",
            windows, Report.Excerpt(run.AllText, 3)];
    }

    private static async Task BuildServersAsync(Workspace ws, Report r)
    {
        r.Heading(3, "`dotnet build` twice: build-server survival");
        if (ws.Tools["dotnet"] is not string dotnet)
        {
            r.Para("Skipped: dotnet not found.");
            return;
        }

        Log.Write("S-02: dotnet build twice");
        string lib = ws.ClassLibrary("BuildLib");
        var rows = new List<IReadOnlyList<string>>();
        int[] firstServers = [];
        for (int i = 1; i <= 2; i++)
        {
            int round = i;
            rows.Add(await Cases.RowAsync($"build {round}", 7, async () =>
            {
                await using CapturedRun run = await CapturedRun.RunAsync(LaunchSpec.For(dotnet, "build", lib, "-nologo"), 300000, drainMs: 250, eofCapMs: 15000).ConfigureAwait(false);
                run.LeaveRunning = true;
                int[] inJob = run.Job?.ProcessIds() ?? [];
                string previous = round == 1 ? "n/a" : firstServers.Length == 0 ? "build 1 left none"
                    : string.Join(", ", firstServers.Select(id => $"{JobObject.ProcessName(id)}({id}) {(JobObject.IsAlive(id) ? "alive" : "gone")}"));
                if (round == 1)
                {
                    firstServers = inJob;
                }

                double eof = Math.Max(run.StdoutEofMs, run.StderrEofMs);
                return [$"build {round}", run.ExitText, Cases.Ms(run.RootExitMs), run.EofReached ? Cases.Ms(eof) : "no EOF within 15 s",
                    run.LingeringAtExit is { Length: > 0 } l ? l : "none", inJob.Length == 0 ? "none" : string.Join(", ", inJob.Select(id => $"{JobObject.ProcessName(id)}({id})")), previous];
            }).ConfigureAwait(false));
        }

        r.Table(["Run", "Exit", "Root exit", "EOF", "In the job at root exit", "In the job after the drain (left running)", "Build 1's processes now"], rows);
        r.Para("The job handles are closed without terminating, so the servers keep running; they are still in " +
            "the backstop job and end when the harness exits.");
    }

    private static readonly string[] EscapeCases =
    [
        "pkg@^1", "react@^18", "a b", "say \"hi\"", "100%", "%PATH%", "a&b", "a|b", "<x>", "!bang!", "trail\\",
        "C:\\dir with space\\", "", "日本語 ü", "^caret", "a\"b c\"d", "x,y;z=w", "(paren)",
    ];

    private static async Task EscapingAsync(Workspace ws, Report r)
    {
        Log.Write("S-02: .cmd escaping");
        r.Heading(3, ".cmd escaping");
        string script = Path.Combine(ws.Root, "echo-args.cmd");
        File.WriteAllText(script, $"@\"{ws.Child}\" echo-args %*\r\n");
        r.Para("`echo-args.cmd` runs `Child echo-args %*`, which prints its argv as JSON. Rule = the documented " +
            "rule (`cmd.exe /e:ON /v:OFF /d /c \"\"script\" args\"`, `CmdLine.ForBatch`). Naive = `Process.Start` " +
            "on the .cmd with `ArgumentList` (Windows runs cmd.exe implicitly).");
        var rows = new List<IReadOnlyList<string>>();
        foreach (string arg in EscapeCases)
        {
            rows.Add(await Cases.RowAsync(arg, 3, async () =>
            {
                string rule = await EchoAsync(LaunchSpec.For(script, arg), arg).ConfigureAwait(false);
                string naive = await EchoAsync(new LaunchSpec { Program = script, Arguments = [arg] }, arg).ConfigureAwait(false);
                return ["`" + arg + "`", rule, naive];
            }).ConfigureAwait(false));
        }

        r.Table(["Argument", "Rule", "Naive"], rows);

        if (ws.Tools["npm"] is string npm && !ws.Options.Offline)
        {
            string dir = ws.Dir("npm-install");
            File.WriteAllText(Path.Combine(dir, "package.json"), "{ \"name\": \"xt-spike-install\", \"version\": \"1.0.0\", \"private\": true }\n");
            IReadOnlyList<string> row = await Cases.RowAsync("npm install", 3, async () =>
            {
                await using CapturedRun run = await CapturedRun.RunAsync(
                    LaunchSpec.For(npm, "install", "is-number@^7", "--dry-run", "--no-audit", "--no-fund", "--ignore-scripts") with { WorkingFolder = dir }, 120000).ConfigureAwait(false);
                return ["`npm install \"is-number@^7\" --dry-run` (rule)", run.ExitText, Report.Excerpt(run.AllText, 3)];
            }).ConfigureAwait(false);
            r.Table(["Real npm", "Exit", "Output"], [row]);
        }
        else
        {
            r.Para("Real `npm install \"pkg@^1\"`: skipped (" + (ws.Tools["npm"] is null ? "npm not found" : "--offline") + ").");
        }
    }

    private static async Task<string> EchoAsync(LaunchSpec spec, string expected)
    {
        await using CapturedRun run = await CapturedRun.RunAsync(spec, 10000).ConfigureAwait(false);
        if (run.StartError is not null)
        {
            return "error: " + run.StartError;
        }

        string line = run.Stdout.Split('\n').FirstOrDefault(l => l.StartsWith('[')) ?? "";
        try
        {
            string[]? got = JsonSerializer.Deserialize(line, HarnessJson.Default.StringArray);
            if (got is { Length: 1 } && got[0] == expected)
            {
                return "ok";
            }

            return "wrong: " + (got is null ? "(null)" : "`" + JsonSerializer.Serialize(got, HarnessJson.Default.StringArray) + "`");
        }
        catch (JsonException)
        {
            return "no argv: " + Report.Excerpt(run.AllText);
        }
    }

    private static void KillPid(int pid)
    {
        try
        {
            using var p = Process.GetProcessById(pid);
            p.Kill(entireProcessTree: true);
        }
        catch (ArgumentException)
        {
        }
        catch (InvalidOperationException)
        {
        }
    }
}

[System.Text.Json.Serialization.JsonSerializable(typeof(string[]))]
internal sealed partial class HarnessJson : System.Text.Json.Serialization.JsonSerializerContext;
