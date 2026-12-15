using XTerminal.Core.Language;
using System.Diagnostics;
using XTerminal.Core.Engine;
using XTerminal.Core.Processes;
using XTerminal.Extensibility;
using static XTerminal.Platform.Windows.Tests.ProcessTestSupport;

namespace XTerminal.Platform.Windows.Tests;

/// <summary>Stop on Windows (build plan 7.7; D-082 item 2, D-083 item 7): one press closes the input and sends Ctrl+C
/// together; a program that ignores both is force-stopped after 3 s. Windows only.</summary>
public sealed class StopTests
{
    private static void Record(string text) => TestContext.Current.TestOutputHelper?.WriteLine(text);

    [Theory]
    [InlineData("signal")]
    [InlineData("read")]
    public async Task Stop_visible_under_300_ms(string mode)
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), WindowsOnly);
        string bridge = RequireBridge();
        var times = new List<double>();
        for (int run = 0; run < 50; run++)
        {
            using WindowsLaunchedProcess process = Launch(bridge, mode);
            var output = new RawReader(process.StandardOutput);
            Assert.True(await output.WaitForAsync("ready"), output.Text);

            // One press of Stop: end of input and Ctrl+C at the same moment.
            var clock = Stopwatch.StartNew();
            await process.StandardInput.DisposeAsync();
            ValueTask<InterruptResult> interrupt = process.InterruptAsync();
            await process.RootExited.WaitAsync(LongWait, Token);
            times.Add(clock.Elapsed.TotalMilliseconds);
            InterruptResult sent = await interrupt;
            // signal never reads its input, so only Ctrl+C ends it: this row times the Ctrl+C path (D-083 item 7).
            Assert.True(mode == "read" || sent == InterruptResult.Sent, $"Ctrl+C wasn't sent: {sent}.");
            process.Terminate();
        }

        double[] sorted = [.. times.Order()];
        double p95 = sorted[(int)Math.Ceiling(sorted.Length * 0.95) - 1];
        Record($"{mode}: median {sorted[sorted.Length / 2]:F0} ms, p95 {p95:F0} ms, max {sorted[^1]:F0} ms over {sorted.Length} runs");
        Assert.True(p95 < 300, $"p95 {p95:F0} ms");
    }

    [Fact]
    public async Task Stop_ignored_ctrl_c_is_forced_in_3_s()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), WindowsOnly);
        string bridge = RequireBridge();
        string folder = Directory.CreateTempSubdirectory("xt-stop-").FullName;
        try
        {
            using CommandHost host = Host(folder, bridge);
            ISession session = host.CreateSession("stop", folder);
            IBlock block = await StartAsync(host, session, RunChild("ignore"));
            Assert.True(await WaitForTextAsync(block, "ready"), BlockText(block));

            var clock = Stopwatch.StartNew();
            block.Stop();
            await block.Completion.WaitAsync(TimeSpan.FromSeconds(10), Token);
            Record($"Force-stopped after {clock.Elapsed.TotalSeconds:F2} s: {block.Summary}");

            Assert.Equal(BlockState.Cancelled, block.State);
            Assert.True(clock.Elapsed < TimeSpan.FromSeconds(4), clock.Elapsed.ToString());
            Assert.Contains("ignored Ctrl+C", BlockText(block), StringComparison.Ordinal);
            Assert.Empty(block.Lingering);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public async Task Npm_run_dev_stops()
    {
        // S-02: a batch file running a long program stops with one press, with no "Terminate batch job (Y/N)?" hang:
        // its input is closed at the same moment, so cmd.exe reads no and ends.
        Assert.SkipUnless(OperatingSystem.IsWindows(), WindowsOnly);
        string bridge = RequireBridge();
        string folder = Directory.CreateTempSubdirectory("xt-dev-").FullName;
        try
        {
            // The program never reads its input, as a dev server: only Ctrl+C stops it, then cmd.exe's "Terminate batch
            // job (Y/N)?" reads the closed input as no.
            await File.WriteAllTextAsync(Path.Combine(folder, "dev.cmd"), $"@echo off\r\n\"{ChildPath}\" signal\r\necho after the program\r\n", Token);
            using CommandHost host = Host(folder, bridge);
            ISession session = host.CreateSession("dev", folder);
            IBlock block = await StartAsync(host, session, @"Run .\dev.cmd");
            Assert.True(await WaitForTextAsync(block, "ready"), BlockText(block));

            var clock = Stopwatch.StartNew();
            block.Stop();
            await block.Completion.WaitAsync(TimeSpan.FromSeconds(10), Token);
            Record($"Stopped after {clock.Elapsed.TotalSeconds:F2} s: {block.Summary}");

            Assert.Equal(BlockState.Cancelled, block.State);
            Assert.True(clock.Elapsed < TimeSpan.FromSeconds(2.5), $"{clock.Elapsed.TotalSeconds:F2} s: {block.Summary}");
            Assert.DoesNotContain("Force", block.Summary ?? string.Empty, StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public async Task Start_window_closes()
    {
        // Triage miss 10, Q7: is the window a `start` opened still there after Stop ends the job? Recorded either way; the
        // answer goes into §7.3 and the Stop docs. Fails only on a crash.
        Assert.SkipUnless(OperatingSystem.IsWindows(), WindowsOnly);
        string folder = Directory.CreateTempSubdirectory("xt-start-").FullName;
        string[] hosts = ["OpenConsole", "WindowsTerminal", "conhost", "cmd"];
        HashSet<int> before = Snapshot(hosts);
        try
        {
            string script = Path.Combine(folder, "opens.cmd");
            await File.WriteAllTextAsync(script, "@echo off\r\nstart \"\" cmd /k echo hi\r\necho started\r\nping -n 30 127.0.0.1 >nul\r\n", Token);
            using WindowsLaunchedProcess process = LaunchFile(null, ProcessLauncherTests.CommandShell(), [], BatchCommandLine.Build(script, []));
            var output = new RawReader(process.StandardOutput);
            Assert.True(await output.WaitForAsync("started"), output.Text);
            await Task.Delay(1000, Token);
            IReadOnlyList<LingeringProcess> inJob = process.ListJob();
            HashSet<int> opened = Snapshot(hosts);
            opened.ExceptWith(before);
            Record($"In the job before Stop: {string.Join(", ", inJob.Select(p => $"{p.Name}({p.ProcessId})"))}");
            Record($"New window-host processes: {string.Join(", ", opened.Select(Describe))}");

            process.Terminate();
            await EventuallyAsync(() => process.Job.ActiveProcesses() == 0, TimeSpan.FromSeconds(5));
            await Task.Delay(500, Token);
            int[] left = [.. opened.Where(IsAlive)];
            Record(left.Length == 0
                ? "After Terminate: every process the start opened is gone; the window closed."
                : $"After Terminate, still running: {string.Join(", ", left.Select(Describe))}");
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private static HashSet<int> Snapshot(string[] names)
    {
        var ids = new HashSet<int>();
        foreach (string name in names)
        {
            foreach (Process process in Process.GetProcessesByName(name))
            {
                ids.Add(process.Id);
                process.Dispose();
            }
        }

        return ids;
    }

    private static string Describe(int processId)
    {
        try
        {
            using Process process = Process.GetProcessById(processId);
            return $"{process.ProcessName}({processId})";
        }
        catch (ArgumentException)
        {
            return $"exited({processId})";
        }
    }
}
