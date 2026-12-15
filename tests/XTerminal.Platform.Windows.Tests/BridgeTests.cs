using XTerminal.Core.Language;
using System.Diagnostics;
using XTerminal.Core.Processes;
using XTerminal.Helpers;
using static XTerminal.Platform.Windows.Tests.ProcessTestSupport;

namespace XTerminal.Platform.Windows.Tests;

/// <summary><c>xterminal-bridge ctrl-signal &lt;pid&gt;</c> (build plan 7.4, 7.7; triage §3: 50 to 100 runs, the exit code
/// is the failure channel). Windows only; CI publishes the bridge and names it in <c>XTERMINAL_BRIDGE</c>.</summary>
public sealed class BridgeTests
{
    [Fact]
    public async Task Bridge_exits_0()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), WindowsOnly);
        var client = new BridgeClient(RequireBridge());
        var failures = new List<string>();
        for (int run = 0; run < 100; run++)
        {
            using WindowsLaunchedProcess process = Launch(client.Path, "wait");
            var output = new RawReader(process.StandardOutput);
            Assert.True(await output.WaitForAsync("ready"), output.Text);

            InterruptResult result = await client.SendAsync(process.ProcessId);
            bool seen = await output.WaitForAsync("got Ctrl+C", TimeSpan.FromSeconds(5));
            if (result != InterruptResult.Sent || client.LastExitCode != BridgeExitCodes.Sent || !seen)
            {
                failures.Add($"run {run}: {result}, exit {client.LastExitCode}, seen {seen}");
            }

            await process.RootExited.WaitAsync(LongWait, Token);
            process.Terminate();
        }

        Assert.Empty(failures);
    }

    [Fact]
    public async Task Bridge_reports_bad_arguments_and_a_dead_process()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), WindowsOnly);
        string bridge = RequireBridge();

        Assert.Equal(BridgeExitCodes.BadArguments, await ExitCodeAsync(bridge, "ctrl-signal"));
        Assert.Equal(BridgeExitCodes.BadArguments, await ExitCodeAsync(bridge, "ctrl-signal", "not-a-number"));
        Assert.Equal(BridgeExitCodes.BadArguments, await ExitCodeAsync(bridge, "edit", "1"));

        // A process that has exited: there is no console to attach to. Through the real client, which starts the bridge
        // without a console (DETACHED_PROCESS): started by Process.Start it would have a console of its own, and
        // AttachConsole would fail for any pid.
        using Process gone = Process.Start(new ProcessStartInfo(ChildPath, "exit 0") { UseShellExecute = false, CreateNoWindow = true })!;
        await gone.WaitForExitAsync(Token);
        var client = new BridgeClient(bridge);
        Assert.Equal(InterruptResult.Failed, await client.SendAsync(gone.Id));
        Assert.Equal(BridgeExitCodes.AttachFailed, client.LastExitCode);
    }

    [Fact]
    public async Task Missing_bridge_is_reported_and_stop_still_ends_the_job()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), WindowsOnly);
        var client = new BridgeClient(Path.Combine(Path.GetTempPath(), "no-such-folder", BridgeClient.FileName));
        using WindowsLaunchedProcess process = Launch(client.Path, "ignore");
        var output = new RawReader(process.StandardOutput);
        Assert.True(await output.WaitForAsync("ready"), output.Text);

        Assert.False(client.IsAvailable);
        Assert.Equal(InterruptResult.BridgeMissing, await process.InterruptAsync());

        process.Terminate();
        await process.RootExited.WaitAsync(LongWait, Token);
    }

    private static async Task<int> ExitCodeAsync(string bridge, params string[] arguments)
    {
        var start = new ProcessStartInfo(bridge) { UseShellExecute = false, CreateNoWindow = true };
        foreach (string argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }

        using Process process = Process.Start(start)!;
        await process.WaitForExitAsync(Token).WaitAsync(LongWait, Token);
        return process.ExitCode;
    }
}
