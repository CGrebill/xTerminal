using System.Text.RegularExpressions;

namespace XTerminal.Spikes.WinProcess;

/// <summary>S-01: captured programs without a visible console; git prompts; the CLI matrix (§7.3, AQ-87).</summary>
internal static partial class S01Console
{
    private sealed record MatrixCase(string Tool, string[] Args, int TimeoutMs, bool Network = false, string? Folder = null, string Note = "");

    public static async Task RunAsync(Workspace ws, Report r)
    {
        r.Heading(2, "S-01 Captured programs without a console");
        await ConsoleBasicsAsync(ws, r).ConfigureAwait(false);
        await GitAsync(ws, r).ConfigureAwait(false);
        await MatrixAsync(ws, r).ConfigureAwait(false);
    }

    private static string[] Row(string name, CapturedRun run, WindowWatch watch, string extra = "") =>
    [
        name, run.StartError ?? run.ExitText, Cases.Ms(run.RootExitMs), Cases.Ms(run.FirstOutputMs), watch.Summary(),
        Report.Excerpt(run.AllText, 2) + (extra.Length > 0 ? "; " + extra : ""),
    ];

    private static async Task<string[]> WatchedAsync(string name, LaunchSpec spec, int timeoutMs, Func<CapturedRun, Task>? interact = null, Func<CapturedRun, string>? extra = null)
    {
        CapturedRun? current = null;
        using var watch = new WindowWatch(pid => current?.Job?.ContainsPid(pid) == true);
        current = CapturedRun.Start(spec);
        await using CapturedRun run = current;
        if (run.StartError is null)
        {
            if (interact is not null)
            {
                await interact(run).ConfigureAwait(false);
            }

            if (!await run.WaitExitAsync(timeoutMs).ConfigureAwait(false))
            {
                run.TimedOut = true;
                run.Kill();
                await run.WaitExitAsync(3000).ConfigureAwait(false);
            }

            await run.WaitEofAsync(250).ConfigureAwait(false);
        }

        await Task.Delay(150).ConfigureAwait(false);
        return Row(name, run, watch, extra?.Invoke(run) ?? "");
    }

    private static readonly string[] Headers = ["Case", "Exit", "Root exit", "First output", "New visible windows", "Output (last lines)"];

    private static async Task ConsoleBasicsAsync(Workspace ws, Report r)
    {
        Log.Write("S-01: console basics");
        r.Heading(3, "The invisible console");
        var rows = new List<IReadOnlyList<string>>();
        rows.Add(await Cases.RowAsync("Child console-info", 6, async () => await WatchedAsync("Child console-info", ws.ChildSpec("console-info"), 10000).ConfigureAwait(false)).ConfigureAwait(false));
        rows.Add(await Cases.RowAsync("Child grandchild-info", 6, async () => await WatchedAsync("Child grandchild-info (console grandchild, no flags)", ws.ChildSpec("grandchild-info"), 10000).ConfigureAwait(false)).ConfigureAwait(false));
        rows.Add(await Cases.RowAsync("Child conin", 6, async () => await WatchedAsync("Child conin (reads CONIN$ directly; 5 s cap)", ws.ChildSpec("conin"), 5000).ConfigureAwait(false)).ConfigureAwait(false));
        rows.Add(await Cases.RowAsync("Child conout", 6, async () => await WatchedAsync("Child conout (writes CONOUT$)", ws.ChildSpec("conout"), 10000).ConfigureAwait(false)).ConfigureAwait(false));
        rows.Add(await Cases.RowAsync("Child readkey", 6, async () => await WatchedAsync("Child readkey (Console.ReadKey)", ws.ChildSpec("readkey"), 5000).ConfigureAwait(false)).ConfigureAwait(false));
        rows.Add(await Cases.RowAsync("Child prompt", 6, async () => await WatchedAsync("Child prompt (partial line, then `Ada`)", ws.ChildSpec("prompt"), 10000,
            async run =>
            {
                bool seen = await run.WaitForTextAsync("Name: ", 5000).ConfigureAwait(false);
                await run.WriteLineAsync(seen ? "Ada" : "late").ConfigureAwait(false);
            }).ConfigureAwait(false)).ConfigureAwait(false));
        r.Table(Headers, rows);
    }

    private static async Task GitAsync(Workspace ws, Report r)
    {
        r.Heading(3, "git prompts and editors");
        if (ws.Tools["git"] is not string git)
        {
            r.Para("Skipped: git not found.");
            return;
        }

        Log.Write("S-01: git");
        r.Para("git runs with no user or system config (`GIT_CONFIG_GLOBAL` = an empty file, `GIT_CONFIG_NOSYSTEM=1`), " +
            "so the owner's editor, signing and credential helper are not used. The remote is a local endpoint " +
            "that answers 401 + Basic to every request; nothing goes to the network.");
        using var server = new LocalAuthServer();
        string repo = await ws.GitRepoAsync("git-s01").ConfigureAwait(false);
        string log = Path.Combine(ws.Root, "askpass-s01.log");
        var rows = new List<IReadOnlyList<string>>();

        async Task Add(string name, string[] args, Dictionary<string, string?> env, int timeoutMs)
        {
            int before = server.Requests;
            int beforeCredentials = server.RequestsWithCredentials;
            rows.Add(await Cases.RowAsync(name, 6, async () => await WatchedAsync(name,
                LaunchSpec.For(git, args) with { WorkingFolder = repo, Environment = ws.GitEnv(env) }, timeoutMs,
                extra: _ => $"401s served: {server.Requests - before}, with credentials: {server.RequestsWithCredentials - beforeCredentials}").ConfigureAwait(false)).ConfigureAwait(false));
        }

        string[] lsRemote = ["-c", "credential.helper=", "ls-remote", server.Url];
        await Add("git ls-remote (401), no askpass, prompts allowed; 10 s cap", lsRemote, [], 10000).ConfigureAwait(false);
        await Add("git ls-remote (401), GIT_TERMINAL_PROMPT=0", lsRemote, new() { ["GIT_TERMINAL_PROMPT"] = "0" }, 10000).ConfigureAwait(false);
        await Add("git ls-remote (401), GIT_ASKPASS = Child", lsRemote, new()
        {
            ["GIT_TERMINAL_PROMPT"] = "0",
            ["GIT_ASKPASS"] = ws.Child,
            ["XT_SPIKE_ROLE"] = "askpass",
            ["XT_SPIKE_LOG"] = log,
        }, 10000).ConfigureAwait(false);
        string asked = File.Exists(log) ? string.Join(" / ", File.ReadAllLines(log)) : "askpass not called";
        await Add("git commit, GIT_EDITOR=vi (git's own vim); 8 s cap", ["commit", "--allow-empty"], new() { ["GIT_EDITOR"] = "vi" }, 8000).ConfigureAwait(false);
        await Add("git commit, GIT_EDITOR = Child edit", ["commit", "--allow-empty"], new() { ["GIT_EDITOR"] = $"\"{ws.Child.Replace('\\', '/')}\" edit" }, 15000).ConfigureAwait(false);
        await Add("git alias running Child console-info through sh (console grandchild)",
            ["-c", $"alias.xtinfo=!\"{ws.Child.Replace('\\', '/')}\" console-info", "xtinfo"], [], 15000).ConfigureAwait(false);
        r.Table(Headers, rows);
        r.Para("Askpass prompts received: " + asked + ".");
    }

    private static List<MatrixCase> Matrix(Workspace ws) =>
    [
        new("git", ["--version"], 20000),
        new("dotnet", ["--version"], 30000),
        new("dotnet", ["new", "console", "-o", Path.Combine(ws.Root, "new-console"), "--force"], 180000),
        new("npm", ["--version"], 30000),
        new("npm", ["init"], 15000, Folder: ws.Dir("npm-init"), Note: "interactive questionnaire"),
        new("npm", ["init", "-y"], 30000, Folder: ws.Dir("npm-init-y")),
        new("npx", ["--version"], 30000),
        new("npx", ["--no-install", "xt-spike-nonexistent-zzz"], 30000, Folder: ws.Dir("npx-a")),
        new("npx", ["xt-spike-nonexistent-zzz"], 60000, Network: true, Folder: ws.Dir("npx-b"), Note: "does it ask before installing?"),
        new("docker", ["version"], 30000),
        new("docker", ["login"], 15000, Network: true, Note: "no credentials are given"),
        new("docker", ["run", "-it", "--rm", "--pull", "never", "hello-world"], 15000),
        new("gh", ["--version"], 20000),
        new("gh", ["auth", "status"], 30000, Network: true),
        new("gh", ["auth", "login"], 15000, Note: "never answered"),
        new("az", ["--version"], 90000),
        new("az", ["account", "show"], 90000),
        new("az", ["configure"], 30000, Note: "interactive; never answered"),
        new("winget", ["--version"], 30000),
        new("winget", ["list", "--count", "1"], 60000, Network: true),
        new("winget", ["list", "--count", "1", "--disable-interactivity"], 60000, Network: true),
        new("pip", ["--version"], 30000),
        new("pip", ["list", "--disable-pip-version-check"], 60000),
        new("pip", ["uninstall", "xt-spike-nonexistent-zzz"], 30000),
        new("python", ["-c", "import sys; print(sys.stdin.isatty(), sys.stdout.isatty(), sys.stdout.encoding)"], 20000),
        new("python", [], 5000, Note: "no arguments: the REPL on a pipe"),
    ];

    private static async Task MatrixAsync(Workspace ws, Report r)
    {
        r.Heading(3, "CLI matrix");
        r.Para("Each row runs captured with stdin left open (as in a block with its input line), `NO_COLOR=1`, and the " +
            "row's cap. `.cmd` shims run through cmd.exe with the escaping rule. Observed is a heuristic for " +
            "review: waits = killed at the cap; refuses = non-zero exit with tty/terminal/interactive wording. " +
            "The suggested route is for review, not a decision. `az login` is never run.");
        var rows = new List<IReadOnlyList<string>>();
        var skipped = new SortedSet<string>(StringComparer.Ordinal);
        foreach (MatrixCase c in Matrix(ws))
        {
            if (ws.Tools[c.Tool] is not string path)
            {
                skipped.Add(c.Tool);
                continue;
            }

            string name = $"{c.Tool} {string.Join(' ', c.Args.Select(a => a.Contains(' ', StringComparison.Ordinal) ? $"\"{a}\"" : a))}".Trim();
            if (c.Network && ws.Options.Offline)
            {
                rows.Add([name, "skipped (--offline)", "", "", "", "", "", ""]);
                continue;
            }

            Log.Write($"  matrix: {name}");
            rows.Add(await Cases.RowAsync(name, 8, async () =>
            {
                CapturedRun? current = null;
                using var watch = new WindowWatch(pid => current?.Job?.ContainsPid(pid) == true);
                LaunchSpec spec = LaunchSpec.For(path, c.Args) with
                {
                    WorkingFolder = c.Folder ?? ws.Root,
                    Environment = new Dictionary<string, string?> { ["NO_COLOR"] = "1" },
                };
                current = CapturedRun.Start(spec);
                await using CapturedRun run = current;
                if (run.StartError is null && !await run.WaitExitAsync(c.TimeoutMs).ConfigureAwait(false))
                {
                    run.TimedOut = true;
                    run.Kill();
                    await run.WaitExitAsync(3000).ConfigureAwait(false);
                }

                await run.WaitEofAsync(250).ConfigureAwait(false);
                await Task.Delay(150).ConfigureAwait(false);
                string observed = Observe(run, c.TimeoutMs) + (watch.NewWindows.Count > 0 ? "; window shown" : "");
                string route = observed.StartsWith("runs", StringComparison.Ordinal) && watch.NewWindows.Count == 0
                    ? "captured (default)"
                    : $"`{{ \"program\": \"{c.Tool}\", \"args\": [{string.Join(", ", c.Args.Take(2).Select(a => $"\"{a}\""))}], \"mode\": \"separate\" }}`";
                return [name + (c.Note.Length > 0 ? $" ({c.Note})" : ""), observed, run.StartError ?? run.ExitText, Cases.Ms(run.RootExitMs),
                    watch.Summary(), run.LingeringAtExit is { Length: > 0 } l ? l : "none", Report.Excerpt(run.AllText, 2), route];
            }).ConfigureAwait(false));
        }

        r.Table(["Command", "Observed", "Exit", "Root exit", "New visible windows", "Left in the job at root exit", "Output (last lines)", "Suggested route (review)"], rows);
        if (skipped.Count > 0)
        {
            r.Para("Not installed, skipped: " + string.Join(", ", skipped) + ".");
        }
    }

    private static string Observe(CapturedRun run, int timeoutMs)
    {
        if (run.StartError is not null)
        {
            return "not started";
        }

        if (run.TimedOut)
        {
            return $"waits (killed at {timeoutMs / 1000} s)";
        }

        if (run.ExitCode != 0)
        {
            return NoTtyWords().IsMatch(run.AllText) ? "refuses without a console" : "fails";
        }

        return "runs";
    }

    [GeneratedRegex("tty|terminal|interactive|console|prompt", RegexOptions.IgnoreCase)]
    private static partial Regex NoTtyWords();
}
