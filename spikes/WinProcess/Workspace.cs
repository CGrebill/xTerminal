using System.Net;
using System.Net.Sockets;
using System.Text;

namespace XTerminal.Spikes.WinProcess;

internal sealed record Options
{
    public string Command { get; init; } = "all";

    public string? Out { get; init; }

    public string? Helper { get; init; }

    public string? Child { get; init; }

    public bool Offline { get; init; }

    public bool Keep { get; init; }

    public bool AllVolumes { get; init; }

    public List<string> Paths { get; init; } = [];

    public List<string> Only { get; init; } = [];
}

/// <summary>A temporary folder with everything the cases need: fixtures, tools, the child and the logger.</summary>
internal sealed class Workspace : IDisposable
{
    public Workspace(Options options)
    {
        Options = options;
        Root = Path.Combine(Path.GetTempPath(), "xt-winprocess-" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(Root);
        string baseDir = AppContext.BaseDirectory;
        Child = Path.GetFullPath(options.Child ?? FindExe(baseDir, "Child"));
        Helper = options.Helper is null ? Child : Path.GetFullPath(options.Helper);
        Logger = Path.Combine(baseDir, "XtSpikeLogger.dll");
        EmptyGitConfig = Path.Combine(Root, "empty.gitconfig");
        File.WriteAllText(EmptyGitConfig, "");
        foreach (string tool in (string[])["git", "dotnet", "npm", "npx", "node", "docker", "gh", "az", "winget", "pip", "python", "pwsh", "powershell"])
        {
            Tools[tool] = CmdLine.Resolve(tool);
        }
    }

    public Options Options { get; }

    /// <summary>
    /// Drops tools that are only stubs: Windows 11's `python.exe` App Execution Alias opens the
    /// Microsoft Store when Python isn't installed, so python and pip must answer `--version` first.
    /// </summary>
    public async Task ProbeAsync()
    {
        foreach (string tool in (string[])["python", "pip"])
        {
            if (Tools[tool] is not string path)
            {
                continue;
            }

            await using CapturedRun run = await CapturedRun.RunAsync(LaunchSpec.For(path, "--version"), 20000).ConfigureAwait(false);
            if (run.ExitCode != 0 || run.AllText.Contains("Microsoft Store", StringComparison.OrdinalIgnoreCase))
            {
                Log.Write($"  {tool} at {path} is not a working install; skipped");
                Tools[tool] = null;
            }
        }
    }

    public string Root { get; }

    public string Child { get; }

    public string Helper { get; }

    public string Logger { get; }

    public string EmptyGitConfig { get; }

    public Dictionary<string, string?> Tools { get; } = new(StringComparer.OrdinalIgnoreCase);

    public static string FindExe(string dir, string name)
    {
        string exe = Path.Combine(dir, OperatingSystem.IsWindows() ? name + ".exe" : name);
        return File.Exists(exe) ? exe : Path.Combine(dir, name + ".dll");
    }

    /// <summary>A spec that runs the child program (through `dotnet Child.dll` if there is no apphost).</summary>
    public LaunchSpec ChildSpec(params string[] args) => ExeSpec(Child, args);

    public static LaunchSpec ExeSpec(string path, params string[] args) =>
        path.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)
            ? new LaunchSpec { Program = CmdLine.Resolve("dotnet") ?? "dotnet", Arguments = [path, .. args] }
            : new LaunchSpec { Program = path, Arguments = args };

    public string Dir(string name)
    {
        string path = Path.Combine(Root, name);
        Directory.CreateDirectory(path);
        return path;
    }

    /// <summary>git with no user or system config (no editor, signing or credential helper of the owner's).</summary>
    public Dictionary<string, string?> GitEnv(Dictionary<string, string?>? extra = null)
    {
        var env = new Dictionary<string, string?>
        {
            ["GIT_CONFIG_GLOBAL"] = EmptyGitConfig,
            ["GIT_CONFIG_NOSYSTEM"] = "1",
            ["GIT_AUTHOR_NAME"] = "xt-spike",
            ["GIT_AUTHOR_EMAIL"] = "xt-spike@example.invalid",
            ["GIT_COMMITTER_NAME"] = "xt-spike",
            ["GIT_COMMITTER_EMAIL"] = "xt-spike@example.invalid",
            ["GIT_TERMINAL_PROMPT"] = null,
            ["GIT_ASKPASS"] = null,
            ["SSH_ASKPASS"] = null,
            ["GIT_EDITOR"] = null,
            ["GCM_INTERACTIVE"] = null,
            ["NO_COLOR"] = "1",
            ["NO_PROXY"] = "127.0.0.1,localhost",
        };
        foreach ((string key, string? value) in extra ?? [])
        {
            env[key] = value;
        }

        return env;
    }

    public async Task<string> GitRepoAsync(string name)
    {
        string dir = Dir(name);
        await using CapturedRun init = await CapturedRun.RunAsync(
            LaunchSpec.For(Tools["git"]!, "init", "-q", "-b", "main") with { WorkingFolder = dir, Environment = GitEnv() }, 20000).ConfigureAwait(false);
        return dir;
    }

    public string ClassLibrary(string name)
    {
        string dir = Dir(name);
        File.WriteAllText(Path.Combine(dir, name + ".csproj"),
            "<Project Sdk=\"Microsoft.NET.Sdk\">\n  <PropertyGroup>\n    <TargetFramework>net11.0</TargetFramework>\n  </PropertyGroup>\n</Project>\n");
        File.WriteAllText(Path.Combine(dir, "Class1.cs"), "namespace Spike;\n\npublic static class Class1\n{\n    public static int Answer => 42;\n}\n");
        return dir;
    }

    public string ConsoleApp(string name)
    {
        string dir = Dir(name);
        File.WriteAllText(Path.Combine(dir, name + ".csproj"),
            "<Project Sdk=\"Microsoft.NET.Sdk\">\n  <PropertyGroup>\n    <OutputType>Exe</OutputType>\n    <TargetFramework>net11.0</TargetFramework>\n    <ImplicitUsings>enable</ImplicitUsings>\n  </PropertyGroup>\n</Project>\n");
        File.WriteAllText(Path.Combine(dir, "Program.cs"),
            "Console.CancelKeyPress += (_, e) => Console.WriteLine($\"got {e.SpecialKey}\");\nConsole.WriteLine(\"ready\");\nThread.Sleep(Timeout.Infinite);\n");
        return dir;
    }

    public string NpmDevProject()
    {
        string dir = Dir("npm-dev");
        File.WriteAllText(Path.Combine(dir, "package.json"),
            "{ \"name\": \"xt-spike\", \"version\": \"1.0.0\", \"private\": true, \"scripts\": { \"dev\": \"node server.js\" } }\n");
        File.WriteAllText(Path.Combine(dir, "server.js"),
            "console.log('ready');\nprocess.on('SIGINT', () => { console.log('got SIGINT'); process.exit(130); });\nsetInterval(() => {}, 1000);\n");
        return dir;
    }

    public string PythonLoop()
    {
        string path = Path.Combine(Root, "loop.py");
        File.WriteAllText(path,
            "import time\nprint('ready', flush=True)\ntry:\n    while True:\n        time.sleep(0.05)\nexcept KeyboardInterrupt:\n    print('got KeyboardInterrupt', flush=True)\n");
        return path;
    }

    public void Dispose()
    {
        if (Options.Keep)
        {
            return;
        }

        for (int attempt = 0; attempt < 3; attempt++)
        {
            try
            {
                if (Directory.Exists(Root))
                {
                    foreach (string file in Directory.EnumerateFiles(Root, "*", SearchOption.AllDirectories))
                    {
                        File.SetAttributes(file, FileAttributes.Normal);
                    }

                    Directory.Delete(Root, recursive: true);
                }

                return;
            }
            catch (IOException)
            {
                Thread.Sleep(500);
            }
            catch (UnauthorizedAccessException)
            {
                Thread.Sleep(500);
            }
        }
    }
}

/// <summary>
/// A local HTTP endpoint that answers every request with 401 + Basic, so git asks for credentials
/// without any network or real account (S-01, S-16).
/// </summary>
internal sealed class LocalAuthServer : IDisposable
{
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly CancellationTokenSource _cts = new();
    private int _requests;
    private int _withCredentials;

    public LocalAuthServer()
    {
        _listener.Start();
        _ = Task.Run(AcceptLoopAsync);
    }

    public string Url => $"http://127.0.0.1:{((IPEndPoint)_listener.LocalEndpoint).Port}/spike/repo.git";

    public int Requests => _requests;

    public int RequestsWithCredentials => _withCredentials;

    public void Dispose()
    {
        _cts.Cancel();
        _listener.Stop();
        _listener.Dispose();
        _cts.Dispose();
    }

    private async Task AcceptLoopAsync()
    {
        while (!_cts.IsCancellationRequested)
        {
            try
            {
                using TcpClient client = await _listener.AcceptTcpClientAsync(_cts.Token).ConfigureAwait(false);
                using NetworkStream stream = client.GetStream();
                var request = new StringBuilder();
                byte[] buffer = new byte[4096];
                while (!request.ToString().Contains("\r\n\r\n", StringComparison.Ordinal))
                {
                    int n = await stream.ReadAsync(buffer, _cts.Token).ConfigureAwait(false);
                    if (n == 0)
                    {
                        break;
                    }

                    request.Append(Encoding.ASCII.GetString(buffer, 0, n));
                }

                Interlocked.Increment(ref _requests);
                if (request.ToString().Contains("Authorization:", StringComparison.OrdinalIgnoreCase))
                {
                    Interlocked.Increment(ref _withCredentials);
                }

                byte[] response = Encoding.ASCII.GetBytes(
                    "HTTP/1.1 401 Unauthorized\r\nWWW-Authenticate: Basic realm=\"xt-spike\"\r\nContent-Length: 0\r\nConnection: close\r\n\r\n");
                await stream.WriteAsync(response, _cts.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (IOException)
            {
            }
            catch (SocketException)
            {
            }
            catch (ObjectDisposedException)
            {
                return;
            }
        }
    }
}
