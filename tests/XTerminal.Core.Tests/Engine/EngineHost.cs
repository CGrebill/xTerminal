using XTerminal.Core.Engine;
using XTerminal.Core.Language;
using XTerminal.Core.Tests.Fakes;
using XTerminal.Extensibility;

namespace XTerminal.Core.Tests.Engine;

/// <summary>Builds hosts and sessions over the in-memory fixture of <c>C:\src\app</c>.</summary>
internal static class EngineHost
{
    public const string Here = @"C:\src\app";
    public const string Home = @"C:\Users\demo";

    /// <summary>How long a reading must stay unchanged before the helpers call it settled.</summary>
    private static readonly TimeSpan QuietWindow = TimeSpan.FromMilliseconds(500);

    public static InMemoryFileSystem Files() => new InMemoryFileSystem()
        .AddEntries(Here, @"src\", @"src\App\", @"src\App\App.csproj", @"a\", @"b\", @"My Docs\", "README.md", ".gitignore")
        .AddEntries(Home, @"x\")
        .AddFolder(@"C:\root\x");

    public static CommandHost Build(InMemoryFileSystem? files = null, IModule? module = null) => Builder(files ?? Files(), module).Build();

    /// <summary>The builder <see cref="Build"/> uses: the files for queries and operations, and a fake Recycle Bin
    /// (or <paramref name="recycleBin"/>) over them.</summary>
    public static CommandHostBuilder Builder(InMemoryFileSystem files, IModule? module = null, FakeRecycleBin? recycleBin = null) =>
        CommandHost.CreateBuilder()
            .UseFileQueries(files)
            .UseFileOperations(files)
            .UseRecycleBin(recycleBin ?? new FakeRecycleBin(files))
            .UseHome(Home)
            .UseEnvironment(new Dictionary<string, string> { ["ROOT"] = @"C:\root" })
            .AddModule(module ?? new EngineTestModule());

    public static async Task<ISession> SessionAsync(CommandHost host, string here = Here)
    {
        ISession session = host.CreateSession("app", here);
        await session.Ready.WaitAsync(TestContext.Current.CancellationToken);
        return session;
    }

    /// <summary>Interprets a line, reading it again while the Here cache fills in (§4.2), until Enter runs or confirms it
    /// or the cache has nothing more to say.</summary>
    /// <param name="host">The host.</param>
    /// <param name="session">The session.</param>
    /// <param name="line">The line.</param>
    /// <param name="settled">Wait until the cache has nothing more to say, even when Enter already runs the line.</param>
    public static async Task<Interpretation> InterpretAsync(CommandHost host, ISession session, string line, bool settled = false)
    {
        for (int attempt = 0; ; attempt++)
        {
            var changed = new TaskCompletionSource();
            void OnChanged(object? sender, EventArgs e) => changed.TrySetResult();
            session.CachesChanged += OnChanged;
            try
            {
                Interpretation interpretation = host.Language.Interpret(line, session.CreateParseContext());
                if ((!settled && interpretation.Enter is EnterAction.Run or EnterAction.Confirm) || attempt == 20)
                {
                    return interpretation;
                }

                // Settled: no listing landed within the quiet window, so the reading won't change.
                if (await Task.WhenAny(changed.Task, Task.Delay(QuietWindow, TestContext.Current.CancellationToken)) != changed.Task)
                {
                    return interpretation;
                }
            }
            finally
            {
                session.CachesChanged -= OnChanged;
            }
        }
    }

    /// <summary>Starts a line that Enter runs.</summary>
    public static async Task<IBlock> StartAsync(CommandHost host, ISession session, string line, Invoker invoker = Invoker.User)
    {
        Interpretation interpretation = await InterpretAsync(host, session, line);
        Assert.Equal(EnterAction.Run, interpretation.Enter);
        return session.Start(interpretation.Top!, line, invoker);
    }

    /// <summary>Runs a line to completion.</summary>
    public static async Task<IBlock> RunAsync(CommandHost host, ISession session, string line)
    {
        IBlock block = await StartAsync(host, session, line);
        await block.Completion.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        return block;
    }

    /// <summary>Binds a line to a command against the session's Here.</summary>
    public static async Task<BoundCommand> BindAsync(CommandHost host, ISession session, string line)
    {
        Interpretation interpretation = await InterpretAsync(host, session, line);
        BindResult result = host.Language.Bind(interpretation.Top!, session.CreateParseContext());
        Assert.True(result.Succeeded, string.Join(" ", result.Diagnostics.Select(d => d.Message)));
        return result.Command!;
    }
}
