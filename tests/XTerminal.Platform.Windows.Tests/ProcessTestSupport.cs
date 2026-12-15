using System.Diagnostics;
using System.Text;
using XTerminal.Core.Engine;
using XTerminal.Core.Language;
using XTerminal.Extensibility;
using XTerminal.Modules.Console;
using XTerminal.Modules.Core;

namespace XTerminal.Platform.Windows.Tests;

/// <summary>What the process tests share (build plan 7.7): the child program, the bridge, raw launches and a real host.
/// Nothing here calls Windows until a test has checked it runs on Windows.</summary>
internal static class ProcessTestSupport
{
    public const string WindowsOnly = "Processes, jobs and consoles are Windows features.";

    public static readonly TimeSpan LongWait = TimeSpan.FromSeconds(30);

    public static CancellationToken Token => TestContext.Current.CancellationToken;

    /// <summary>The child program, built next to the tests.</summary>
    public static string ChildPath => Path.Combine(AppContext.BaseDirectory, "XTerminal.Platform.Windows.Tests.Child.exe");

    /// <summary>The bridge named by <c>XTERMINAL_BRIDGE</c>. A test that needs it skips when it is missing, except on CI
    /// (<c>CI=true</c>), where it fails: CI publishes the bridge first, so it can't pass by skipping.</summary>
    public static string RequireBridge()
    {
        string? path = System.Environment.GetEnvironmentVariable(BridgeClient.Variable);
        if (path is { Length: > 0 } && File.Exists(path))
        {
            return Path.GetFullPath(path);
        }

        string message = $"{BridgeClient.Variable} doesn't name xterminal-bridge.exe ('{path}'). Publish it first: " +
            "dotnet publish src/XTerminal.Helpers -c Release -r win-x64 -o artifacts/helpers";
        if (string.Equals(System.Environment.GetEnvironmentVariable("CI"), "true", StringComparison.OrdinalIgnoreCase))
        {
            Assert.Fail(message);
        }

        Assert.Skip(message);
        return string.Empty;
    }

    /// <summary>The process environment, as a launch gets it.</summary>
    public static Dictionary<string, string> ProcessEnvironment()
    {
        var environment = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (System.Collections.DictionaryEntry entry in System.Environment.GetEnvironmentVariables())
        {
            if (entry.Key is string name && entry.Value is string value)
            {
                environment[name] = value;
            }
        }

        return environment;
    }

    /// <summary>Launches the child with the Windows launcher, outside Core: raw pipes, the job, the bridge.</summary>
    public static WindowsLaunchedProcess Launch(string? bridge, params string[] arguments) =>
        LaunchFile(bridge, ChildPath, arguments);

    /// <summary>Launches a file with the Windows launcher.</summary>
    public static WindowsLaunchedProcess LaunchFile(string? bridge, string file, IReadOnlyList<string> arguments, string? rawArguments = null) =>
        (WindowsLaunchedProcess)new WindowsProcessLauncher(new BridgeClient(bridge))
            .Launch(new Core.Processes.LaunchRequest(file, arguments, rawArguments, Path.GetTempPath(), ProcessEnvironment()));

    /// <summary>True while a process with this id runs.</summary>
    public static bool IsAlive(int processId)
    {
        try
        {
            using Process process = Process.GetProcessById(processId);
            return !process.HasExited;
        }
        catch (ArgumentException)
        {
            return false;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }

    /// <summary>Waits until <paramref name="done"/> holds, or the timeout.</summary>
    public static async Task<bool> EventuallyAsync(Func<bool> done, TimeSpan? within = null)
    {
        var clock = Stopwatch.StartNew();
        while (clock.Elapsed < (within ?? LongWait))
        {
            if (done())
            {
                return true;
            }

            await Task.Delay(10, Token);
        }

        return done();
    }

    /// <summary>A host over the real file system with the Windows launcher, Run, Find program and Stop.</summary>
    public static CommandHost Host(string here, string? bridge) =>
        CommandHost.CreateBuilder()
            .UseFileQueries(new PhysicalFileQueries())
            .UseFileOperations(new PhysicalFileOperations())
            .UseFileErrorExplainer(new WindowsFileErrorExplainer())
            .UseHome(here)
            .UseEnvironment(ProcessEnvironment())
            .UseProcessLauncher(new WindowsProcessLauncher(new BridgeClient(bridge)))
            .AddModule(new CoreModule(), Provenance.Core)
            .AddModule(new ConsoleModule(), Provenance.Core)
            .Build();

    /// <summary>Starts a line in a session; Enter must run it.</summary>
    public static async Task<IBlock> StartAsync(CommandHost host, ISession session, string line)
    {
        await session.Ready.WaitAsync(LongWait, Token);
        Interpretation interpretation = host.Language.Interpret(line, session.CreateParseContext());
        Assert.True(interpretation.Enter == EnterAction.Run, $"Enter doesn't run '{line}': {string.Join(" | ", interpretation.Strip)}");
        return session.Start(interpretation.Top!, line, Invoker.User);
    }

    /// <summary>A line that runs the child with arguments, by its full path.</summary>
    public static string RunChild(string arguments) => $"Run \"{ChildPath}\" {arguments}";

    /// <summary>Waits until the block's text holds <paramref name="text"/>.</summary>
    public static Task<bool> WaitForTextAsync(IBlock block, string text, TimeSpan? within = null) =>
        EventuallyAsync(() => BlockText(block).Contains(text, StringComparison.Ordinal), within);

    /// <summary>Every line of a block's program text, its open lines included.</summary>
    public static string BlockText(IBlock block)
    {
        var text = new StringBuilder();
        foreach (object item in block.Items.Slice(0, block.Items.Count))
        {
            if (item is TextOutput segment)
            {
                text.Append(segment.ToText()).Append('\n');
            }
        }

        BlockTextSnapshot open = block.Text.Snapshot();
        foreach (TextLine line in open.Lines)
        {
            text.Append(line.Text).Append('\n');
        }

        return text.Append(open.StdoutPartial).Append(open.StderrPartial).ToString();
    }

    /// <summary>Reads a raw stream on a thread of its own, as UTF-8.</summary>
    public sealed class RawReader
    {
        private readonly StringBuilder _text = new();

        public RawReader(Stream stream)
        {
            var thread = new Thread(() =>
            {
                byte[] buffer = new byte[4096];
                try
                {
                    int read;
                    while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
                    {
                        lock (_text)
                        {
                            _text.Append(Encoding.UTF8.GetString(buffer, 0, read));
                        }
                    }
                }
                catch (Exception e) when (e is IOException or ObjectDisposedException)
                {
                    // The pipe ended.
                }
            })
            { IsBackground = true };
            thread.Start();
        }

        public string Text
        {
            get
            {
                lock (_text)
                {
                    return _text.ToString();
                }
            }
        }

        public Task<bool> WaitForAsync(string text, TimeSpan? within = null) =>
            EventuallyAsync(() => Text.Contains(text, StringComparison.Ordinal), within);
    }
}
