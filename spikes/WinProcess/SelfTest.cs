using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;

namespace XTerminal.Spikes.WinProcess;

/// <summary>
/// Checks that run anywhere, including Linux: the escaping rules, the $I parser, the report writer,
/// the x64 sizes of the interop structs, and launch and drain against the child's portable modes.
/// </summary>
internal static class SelfTest
{
    public static async Task<bool> RunAsync(Workspace ws, Report r)
    {
        Log.Write("selftest");
        r.Heading(2, "Self-test");
        var rows = new List<IReadOnlyList<string>>();
        void Check(string name, bool ok, string detail) => rows.Add([name, ok ? "pass" : "FAIL", detail]);

        (string Arg, string Expected)[] batch =
        [
            ("pkg@^1", "\"pkg@^1\""), ("a b", "\"a b\""), ("plain-arg_1.txt", "plain-arg_1.txt"), ("", "\"\""),
            ("C:\\dir\\", "\"C:\\dir\\\\\""), ("a\"b", "\"a\"\"b\""), ("100%", "\"100%%cd:~,%\""), ("日本", "日本"), ("a&b", "\"a&b\""),
        ];
        foreach ((string arg, string expected) in batch)
        {
            var sb = new StringBuilder();
            CmdLine.AppendBatchArgument(sb, arg);
            Check($"batch escape `{arg}`", sb.ToString() == expected, $"`{sb}`");
        }

        bool refused = false;
        try
        {
            CmdLine.AppendBatchArgument(new StringBuilder(), "a\nb");
        }
        catch (ArgumentException)
        {
            refused = true;
        }

        Check("batch escape refuses a newline", refused, "");
        string full = CmdLine.ForBatch(@"C:\x\npm.cmd", ["install", "react@^18"]);
        Check("ForBatch command line", full == "/e:ON /v:OFF /d /c \"\"C:\\x\\npm.cmd\" install \"react@^18\"\"", $"`{full}`");

        (string Arg, string Expected)[] msvcrt = [("a", "a"), ("a b", "\"a b\""), ("", "\"\""), ("a\"b", "\"a\\\"b\""), ("c:\\d e\\", "\"c:\\d e\\\\\"")];
        foreach ((string arg, string expected) in msvcrt)
        {
            var sb = new StringBuilder();
            CmdLine.AppendArgument(sb, arg);
            Check($"MSVCRT quote `{arg}`", sb.ToString() == expected, $"`{sb}`");
        }

        var deleted = new DateTime(2026, 12, 4, 10, 30, 0, DateTimeKind.Utc);
        var parsed = RecycleBin.ParseInfo(RecycleBin.BuildInfoV2(@"C:\Users\x\Documents\notes ü.txt", 1234, deleted));
        Check("$I v2 parse", parsed is { } p && p.Path == @"C:\Users\x\Documents\notes ü.txt" && p.Size == 1234 && p.Deleted == deleted, parsed?.ToString() ?? "null");
        byte[] v1 = new byte[24 + 520];
        v1[0] = 1;
        Encoding.Unicode.GetBytes(@"D:\a.txt").CopyTo(v1, 24);
        Check("$I v1 parse", RecycleBin.ParseInfo(v1)?.Path == @"D:\a.txt", RecycleBin.ParseInfo(v1)?.Path ?? "null");

        var report = new Report();
        report.Table(["a", "b"], [["x|y", "line1\nline2"]]);
        Check("report table escapes | and newlines", report.ToString().Contains("x\\|y | line1<br>line2", StringComparison.Ordinal), "");
        Check("excerpt strips escape sequences", Report.Excerpt("\u001b[31mred\u001b[0m\r\nnext") == "`red` / `next`", Report.Excerpt("\u001b[31mred\u001b[0m\r\nnext"));

        if (IntPtr.Size == 8)
        {
            (string Name, int Actual, int Expected)[] sizes =
            [
                ("STARTUPINFOW", Unsafe.SizeOf<StartupInfoW>(), 104),
                ("PROCESS_INFORMATION", Unsafe.SizeOf<ProcessInformation>(), 24),
                ("SECURITY_ATTRIBUTES", Unsafe.SizeOf<SecurityAttributes>(), 24),
                ("JOBOBJECT_BASIC_LIMIT_INFORMATION", Unsafe.SizeOf<JobBasicLimitInformation>(), 64),
                ("IO_COUNTERS", Unsafe.SizeOf<IoCounters>(), 48),
                ("JOBOBJECT_EXTENDED_LIMIT_INFORMATION", Unsafe.SizeOf<JobExtendedLimitInformation>(), 144),
                ("JOBOBJECT_BASIC_ACCOUNTING_INFORMATION", Unsafe.SizeOf<JobBasicAccountingInformation>(), 48),
                ("SHFILEOPSTRUCTW", Unsafe.SizeOf<ShFileOpStructW>(), 56),
                ("SHQUERYRBINFO", Unsafe.SizeOf<ShQueryRbInfo>(), 24),
            ];
            foreach ((string name, int actual, int expected) in sizes)
            {
                Check($"sizeof {name} (x64)", actual == expected, $"{actual} (x64 header size {expected})");
            }
        }

        await LaunchChecksAsync(ws, Check).ConfigureAwait(false);
        r.Table(["Check", "Result", "Detail"], rows);
        int failed = rows.Count(row => row[1] != "pass");
        r.Para($"{rows.Count - failed} of {rows.Count} checks pass.");
        Log.Write($"selftest: {rows.Count - failed} of {rows.Count} pass");
        return failed == 0;
    }

    private static async Task LaunchChecksAsync(Workspace ws, Action<string, bool, string> check)
    {
        string[] args = ["a b", "say \"hi\"", "", "trail\\", "日本語 ü", "C:\\dir with space\\"];
        await using (CapturedRun run = await CapturedRun.RunAsync(ws.ChildSpec(["echo-args", .. args]), 20000).ConfigureAwait(false))
        {
            string expected = JsonSerializer.Serialize(args, HarnessJson.Default.StringArray);
            check("launch: argv round-trips through ArgumentList", run.Stdout.Trim() == expected, run.StartError ?? $"`{run.Stdout.Trim()}`");
        }

        await using (CapturedRun run = await CapturedRun.RunAsync(ws.ChildSpec("holders", "2", "1500"), 20000, drainMs: 250, eofCapMs: 6000).ConfigureAwait(false))
        {
            double eof = Math.Max(run.StdoutEofMs, run.StderrEofMs);
            bool ok = run.ExitCode == 0 && run.EofReached && eof - run.RootExitMs > 1000;
            check("drain: root exit comes before EOF when grandchildren hold the pipe", ok,
                $"root exit {Cases.Ms(run.RootExitMs)}, EOF {Cases.Ms(eof)}, exit {run.ExitText}");
        }

        await using (CapturedRun run = await CapturedRun.RunAsync(ws.ChildSpec("prompt"), 20000, async r =>
        {
            bool seen = await r.WaitForTextAsync("Name: ", 10000).ConfigureAwait(false);
            await r.WriteLineAsync(seen ? "Ada" : "late").ConfigureAwait(false);
        }).ConfigureAwait(false))
        {
            check("prompt: the partial line is seen before any input, then the answer", run.Stdout.Contains("Hello, Ada", StringComparison.Ordinal),
                $"first output {Cases.Ms(run.FirstOutputMs)}; {Report.Excerpt(run.Stdout)}");
        }

        await using (CapturedRun run = CapturedRun.Start(ws.ChildSpec("read")))
        {
            await run.WaitForTextAsync("ready", 10000).ConfigureAwait(false);
            double t0 = run.NowMs;
            run.CloseInput();
            bool exited = await run.WaitExitAsync(5000).ConfigureAwait(false);
            check("close stdin: a reading child exits on EOF", exited && run.ExitCode == 0, $"exit {run.ExitText} {Cases.Ms(run.RootExitMs - t0)} after close");
        }
    }
}
