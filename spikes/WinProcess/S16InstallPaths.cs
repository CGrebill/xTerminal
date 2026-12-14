using Microsoft.Win32;

namespace XTerminal.Spikes.WinProcess;

/// <summary>S-16: helpers and arguments from an install path with spaces and non-ASCII characters (§10.8).</summary>
internal static class S16InstallPaths
{
    public static async Task RunAsync(Workspace ws, Report r)
    {
        Log.Write("S-16: install paths");
        r.Heading(2, "S-16 Install paths");
        string install = ws.Dir(Path.Combine("Program Files", "xTerminal Ünïcödé 日本", "app"));
        string helperName = Path.GetFileNameWithoutExtension(ws.Helper);
        CopyHelper(ws.Helper, install);
        string motw = ws.Dir(Path.Combine("Program Files", "xTerminal Ünïcödé 日本", "downloaded"));
        CopyHelper(ws.Helper, motw);
        foreach (string file in Directory.EnumerateFiles(motw))
        {
            // The Mark of the Web a browser adds to a download (zone 3 = Internet).
            File.WriteAllText(file + ":Zone.Identifier", "[ZoneTransfer]\r\nZoneId=3\r\n");
        }

        if (File.Exists(ws.Logger))
        {
            File.Copy(ws.Logger, Path.Combine(install, Path.GetFileName(ws.Logger)), overwrite: true);
        }

        string child = Workspace.FindExe(install, helperName);
        string nativeAot = File.Exists(Path.ChangeExtension(ws.Helper, ".dll"))
            ? "JIT build, copied with its whole folder (pass --helper with a NativeAOT build)"
            : "no .dll beside it: likely a NativeAOT build, copied alone";
        r.Para($"Install folder: `{install}`. The helper (`{Path.GetFileName(ws.Helper)}`, {nativeAot}) and the logger are copied there. " +
            $"Smart App Control: {SmartAppControl()}.");

        var rows = new List<IReadOnlyList<string>>
        {
            await Cases.RowAsync("helper runs", 3, async () =>
            {
                await using CapturedRun run = await CapturedRun.RunAsync(Workspace.ExeSpec(child, "console-info"), 20000).ConfigureAwait(false);
                return ["Helper runs from the install folder", run.StartError ?? run.ExitText, Report.Excerpt(run.AllText)];
            }).ConfigureAwait(false),
            await Cases.RowAsync("helper with MOTW", 3, async () =>
            {
                await using CapturedRun run = await CapturedRun.RunAsync(Workspace.ExeSpec(Workspace.FindExe(motw, helperName), "console-info"), 20000).ConfigureAwait(false);
                return ["Helper with the Mark of the Web (`Zone.Identifier`, ZoneId=3) on every file", run.StartError ?? run.ExitText, Report.Excerpt(run.AllText)];
            }).ConfigureAwait(false),
        };

        string log = Path.Combine(install, "spike ü.log");
        if (ws.Tools["git"] is string git)
        {
            string repo = await ws.GitRepoAsync("repo with spaces ü").ConfigureAwait(false);
            rows.Add(await Cases.RowAsync("git commit editor", 3, async () =>
            {
                var env = new Dictionary<string, string?> { ["GIT_EDITOR"] = $"\"{child.Replace('\\', '/')}\" edit", ["XT_SPIKE_LOG"] = log };
                await using CapturedRun commit = await CapturedRun.RunAsync(LaunchSpec.For(git, "commit", "--allow-empty") with { WorkingFolder = repo, Environment = ws.GitEnv(env) }, 30000).ConfigureAwait(false);
                await using CapturedRun show = await CapturedRun.RunAsync(LaunchSpec.For(git, "log", "-1", "--format=%s") with { WorkingFolder = repo, Environment = ws.GitEnv() }, 15000).ConfigureAwait(false);
                return ["git commit, GIT_EDITOR = `\"<install>/<helper>\" edit`", commit.StartError ?? commit.ExitText,
                    $"subject: `{show.Stdout.Trim()}`; {Report.Excerpt(commit.AllText)}"];
            }).ConfigureAwait(false));

            using var server = new LocalAuthServer();
            rows.Add(await Cases.RowAsync("git askpass", 3, async () =>
            {
                var env = new Dictionary<string, string?>
                {
                    ["GIT_TERMINAL_PROMPT"] = "0",
                    ["GIT_ASKPASS"] = child,
                    ["XT_SPIKE_ROLE"] = "askpass",
                    ["XT_SPIKE_LOG"] = log,
                };
                await using CapturedRun run = await CapturedRun.RunAsync(
                    LaunchSpec.For(git, "-c", "credential.helper=", "ls-remote", server.Url) with { WorkingFolder = repo, Environment = ws.GitEnv(env) }, 20000).ConfigureAwait(false);
                string asked = File.Exists(log) ? string.Join(" / ", File.ReadAllLines(log).Where(l => l.StartsWith("askpass", StringComparison.Ordinal))) : "askpass not called";
                return ["git ls-remote (local 401), GIT_ASKPASS = `<install>\\<helper>`", run.StartError ?? run.ExitText,
                    $"{asked}; requests with credentials: {server.RequestsWithCredentials}"];
            }).ConfigureAwait(false));
        }
        else
        {
            rows.Add(["git cases", "skipped: git not found", ""]);
        }

        if (ws.Tools["dotnet"] is string dotnet)
        {
            string project = ws.ClassLibrary("Lib with spaces ü");
            string logger = Path.Combine(install, Path.GetFileName(ws.Logger));
            int variant = 0;
            foreach (string loggerArg in (string[])[$"-logger:{logger};{Path.Combine(install, "logger out 1.txt")}", $"-logger:\"{logger}\";\"{Path.Combine(install, "logger out 2.txt")}\""])
            {
                variant++;
                string outFile = Path.Combine(install, $"logger out {variant}.txt");
                string label = variant == 1 ? "`-logger:<path>;<out>` as one argument (ArgumentList quotes it)" : "`-logger:\"<path>\";\"<out>\"` (inner quotes, as typed)";
                rows.Add(await Cases.RowAsync(label, 3, async () =>
                {
                    await using CapturedRun run = await CapturedRun.RunAsync(LaunchSpec.For(dotnet, "build", project, "-nologo", loggerArg), 300000).ConfigureAwait(false);
                    string loaded = File.Exists(outFile) ? string.Join(" / ", File.ReadAllLines(outFile)) : "logger output not written";
                    return ["dotnet build " + label, run.StartError ?? run.ExitText, loaded + "; " + Report.Excerpt(run.AllText)];
                }).ConfigureAwait(false));
            }
        }
        else
        {
            rows.Add(["dotnet build logger", "skipped: dotnet not found", ""]);
        }

        string shim = Path.Combine(install, "shim ü.cmd");
        File.WriteAllText(shim, $"@\"%~dp0{Path.GetFileName(child)}\" echo-args %*\r\n");
        string[] shimArgs = ["a b", "pkg@^1", "日本語", "100%"];
        foreach ((string label, string? folder) in new (string, string?)[] { ("cwd elsewhere", null), ("cwd = install folder", install) })
        {
            rows.Add(await Cases.RowAsync(".cmd shim " + label, 3, async () =>
            {
                await using CapturedRun run = await CapturedRun.RunAsync(LaunchSpec.For(shim, shimArgs) with { WorkingFolder = folder }, 20000).ConfigureAwait(false);
                string expected = System.Text.Json.JsonSerializer.Serialize(shimArgs, HarnessJson.Default.StringArray);
                string got = run.Stdout.Trim();
                return [$"`<install>\\shim ü.cmd` with `{string.Join(" ", shimArgs)}`, {label}", run.StartError ?? run.ExitText,
                    got == expected ? "arguments round-trip" : "differs: " + Report.Excerpt(run.AllText)];
            }).ConfigureAwait(false));
        }

        r.Table(["Case", "Exit", "Result"], rows);
    }

    /// <summary>
    /// A NativeAOT helper is one file. A JIT build needs its folder (a self-contained publish carries
    /// the runtime there), so then the whole folder is copied.
    /// </summary>
    private static void CopyHelper(string helper, string target)
    {
        string source = Path.GetDirectoryName(helper)!;
        string name = Path.GetFileNameWithoutExtension(helper);
        bool jit = File.Exists(Path.Combine(source, name + ".dll"));
        foreach (string file in Directory.EnumerateFiles(source, jit ? "*" : name + ".*", jit ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly))
        {
            string destination = Path.Combine(target, Path.GetRelativePath(source, file));
            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            File.Copy(file, destination, overwrite: true);
        }
    }

    private static string SmartAppControl()
    {
        using RegistryKey? key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\CI\Policy");
        return key?.GetValue("VerifiedAndReputablePolicyState") switch
        {
            0 => "off (VerifiedAndReputablePolicyState = 0)",
            1 => "on, enforcing (VerifiedAndReputablePolicyState = 1)",
            2 => "evaluation (VerifiedAndReputablePolicyState = 2)",
            null => "value not present",
            object other => $"VerifiedAndReputablePolicyState = {other}",
        };
    }
}
