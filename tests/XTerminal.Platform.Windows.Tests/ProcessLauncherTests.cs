using XTerminal.Core.Language;
using System.Diagnostics;
using System.Globalization;
using XTerminal.Core.Engine;
using XTerminal.Core.Processes;
using XTerminal.Extensibility;
using static XTerminal.Platform.Windows.Tests.ProcessTestSupport;

namespace XTerminal.Platform.Windows.Tests;

/// <summary>The Windows launcher (build plan 7.4, 7.7): a suspended start in a job of its own, the job's cleanup, the
/// lingering report, launch errors and the batch rule. Windows only; they skip elsewhere.</summary>
public sealed class ProcessLauncherTests
{
    private static void Record(string text) => TestContext.Current.TestOutputHelper?.WriteLine(text);

    [Fact]
    public async Task Launch_is_suspended_then_jobbed()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), WindowsOnly);
        using WindowsLaunchedProcess process = Launch(null, "tree", "2");
        var output = new RawReader(process.StandardOutput);
        try
        {
            // Assigned while suspended, so it is in its job before it ran; its grandchildren are in it too. The child's first
            // line is its own IsProcessInJob; .NET's startup takes long enough that a resume before the assignment could
            // still read True, so this checks membership from the first line on, not the order of the two calls.
            Assert.Contains(process.ProcessId, process.Job.ProcessIds());
            Assert.True(await output.WaitForAsync("grandchildren "), output.Text);
            Assert.StartsWith("injob=True", output.Text, StringComparison.Ordinal);
            int[] grandchildren = [.. output.Text.Split("grandchildren ")[1].Split('\r', '\n')[0].Split(',').Select(id => int.Parse(id, CultureInfo.InvariantCulture))];
            Assert.Equal(2, grandchildren.Length);
            Assert.True(await EventuallyAsync(() => grandchildren.All(id => process.Job.ProcessIds().Contains(id))), string.Join(",", process.Job.ProcessIds()));
            Assert.Equal(grandchildren.Order(), process.ListJob().Select(p => p.ProcessId).Order());
            Assert.All(process.ListJob(), p => Assert.Equal("XTerminal.Platform.Windows.Tests.Child", p.Name));
        }
        finally
        {
            process.Terminate();
        }
    }

    [Fact]
    public async Task Job_cleanup()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), WindowsOnly);
        string folder = Directory.CreateTempSubdirectory("xt-job-").FullName;
        string script = Path.Combine(folder, "starts.cmd");

        // A grandchild through `start /b` and the child's own grandchildren: Terminate ends them all.
        await File.WriteAllTextAsync(script, $"@echo off\r\nstart /b \"\" \"{ChildPath}\" wait\r\n\"{ChildPath}\" tree 2\r\n", Token);
        try
        {
            using WindowsLaunchedProcess process = LaunchFile(null, CommandShell(), [], BatchCommandLine.Build(script, []));
            var output = new RawReader(process.StandardOutput);
            Assert.True(await output.WaitForAsync("grandchildren "), output.Text);
            Assert.True(await EventuallyAsync(() => process.ListJob().Count(p => p.Name.StartsWith("XTerminal", StringComparison.Ordinal)) >= 4),
                string.Join(", ", process.ListJob()));
            int[] ids = [process.ProcessId, .. process.ListJob().Select(p => p.ProcessId)];

            process.Terminate();

            Assert.True(await EventuallyAsync(() => process.RootExited.IsCompleted && process.Job.ActiveProcesses() == 0), "The job didn't empty.");
            Assert.Empty(process.ListJob());
            Assert.True(await EventuallyAsync(() => !ids.Any(IsAlive)), "A process of the job is still running.");
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void Launch_errors()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), WindowsOnly);
        string folder = Directory.CreateTempSubdirectory("xt-launch-").FullName;
        try
        {
            ProcessLaunchException missing = Assert.Throws<ProcessLaunchException>(() => LaunchFile(null, Path.Combine(folder, "missing.exe"), []));
            Assert.Equal("core.program-not-found", missing.Code);

            string fake = Path.Combine(folder, "notes.exe");
            File.WriteAllText(fake, "not a program");
            ProcessLaunchException notProgram = Assert.Throws<ProcessLaunchException>(() => LaunchFile(null, fake, []));
            Assert.True(notProgram.Code == "core.not-a-program", $"Windows error {notProgram.Win32Error}: {notProgram.Message}");
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public async Task Arguments_reach_the_program_as_typed()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), WindowsOnly);
        string[] arguments = ["a b", "say \"hi\"", string.Empty, @"trail\", "日本語 ü", "is-number@^7", "100%"];
        using WindowsLaunchedProcess process = Launch(null, ["echo-args", .. arguments]);
        var output = new RawReader(process.StandardOutput);
        Assert.Equal(0, await process.RootExited.WaitAsync(LongWait, Token));
        Assert.True(await output.WaitForAsync("[100%]"), output.Text);

        Assert.Equal(arguments.Select(a => "[" + a + "]"), output.Text.Split("\r\n", StringSplitOptions.RemoveEmptyEntries));
    }

    [Fact]
    public async Task Npm_install_with_caret()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), WindowsOnly);
        string folder = Directory.CreateTempSubdirectory("xt-npm-").FullName;
        try
        {
            using CommandHost host = Host(folder, null);
            ISession session = host.CreateSession("npm", folder);
            await session.Ready.WaitAsync(LongWait, Token);
            IReadOnlyList<string> npm = await FindAsync(host, folder, "npm");
            Assert.SkipWhen(npm.Count == 0, "npm isn't on this machine's PATH.");

            IBlock block = await StartAsync(host, session, "Run npm install \"is-number@^7\" --dry-run");
            await block.Completion.WaitAsync(TimeSpan.FromMinutes(3), Token);

            Assert.True(block.State == BlockState.Succeeded, BlockText(block));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public async Task Lingering_and_build_server()
    {
        // Triage miss 9: records whether the compiler and MSBuild nodes are in the job and outlive the block. It fails
        // only when the build or the block itself fails.
        Assert.SkipUnless(OperatingSystem.IsWindows(), WindowsOnly);
        string folder = Directory.CreateTempSubdirectory("xt-build-").FullName;
        try
        {
            using CommandHost host = Host(folder, null);
            ISession session = host.CreateSession("build", folder);
            Assert.SkipWhen((await FindAsync(host, folder, "dotnet")).Count == 0, "dotnet isn't on this machine's PATH.");
            await RunToEndAsync(host, session, "Run dotnet build-server shutdown");
            await File.WriteAllTextAsync(Path.Combine(folder, "app.csproj"),
                "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><TargetFramework>net11.0</TargetFramework><OutputType>Library</OutputType></PropertyGroup></Project>", Token);
            await File.WriteAllTextAsync(Path.Combine(folder, "Class1.cs"), "namespace App; public static class Class1 { }", Token);

            var clock = Stopwatch.StartNew();
            IBlock block = await RunToEndAsync(host, session, "Run dotnet build");
            TimeSpan ended = clock.Elapsed;

            Assert.True(block.State == BlockState.Succeeded, BlockText(block));
            string[] servers = ["VBCSCompiler", "MSBuild", "dotnet"];
            IReadOnlyList<LingeringProcess> lingering = block.Lingering;
            Record($"Block ended after {ended.TotalSeconds:F1} s with {lingering.Count} lingering: {string.Join(", ", lingering.Select(p => $"{p.Name}({p.ProcessId})"))}");
            foreach (string name in servers)
            {
                Process[] running = Process.GetProcessesByName(name);
                Record($"{name}: {running.Length} running system-wide; in the block's job: {lingering.Count(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase))}");
                foreach (Process process in running)
                {
                    process.Dispose();
                }
            }

            if (lingering.Count > 0)
            {
                block.Stop();
                Assert.True(await EventuallyAsync(() => block.Lingering.Count == 0), "Stop didn't end the lingering processes.");
            }
        }
        finally
        {
            await RunQuietlyAsync("dotnet", "build-server", "shutdown");
            try
            {
                Directory.Delete(folder, recursive: true);
            }
            catch (IOException)
            {
                // A build server may still hold a file for a moment.
            }
        }
    }

    internal static string CommandShell() =>
        System.Environment.GetEnvironmentVariable("ComSpec") is { Length: > 0 } comSpec ? comSpec : Path.Combine(System.Environment.SystemDirectory, "cmd.exe");

    internal static async Task<IBlock> RunToEndAsync(CommandHost host, ISession session, string line)
    {
        IBlock block = await StartAsync(host, session, line);
        await block.Completion.WaitAsync(TimeSpan.FromMinutes(3), Token);
        return block;
    }

    private static async Task<IReadOnlyList<string>> FindAsync(CommandHost host, string folder, string program)
    {
        ISession session = host.CreateSession("find", folder);
        IBlock block = await RunToEndAsync(host, session, "Find program " + program);
        return block.State == BlockState.Succeeded ? [.. block.Items.Slice(0, block.Items.Count).OfType<FileEntry>().Select(f => f.FullPath)] : [];
    }

    private static async Task RunQuietlyAsync(string program, params string[] arguments)
    {
        try
        {
            var start = new ProcessStartInfo(program) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
            foreach (string argument in arguments)
            {
                start.ArgumentList.Add(argument);
            }

            using Process process = Process.Start(start)!;
            _ = process.StandardOutput.ReadToEndAsync(Token);
            _ = process.StandardError.ReadToEndAsync(Token);
            await process.WaitForExitAsync(Token).WaitAsync(TimeSpan.FromMinutes(1), Token);
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or TimeoutException or InvalidOperationException)
        {
            // Best effort.
        }
    }
}
