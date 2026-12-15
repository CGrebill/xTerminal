using XTerminal.Core.Engine;
using XTerminal.Core.Language;
using XTerminal.Core.Tests.Fakes;
using XTerminal.Extensibility;
using XTerminal.Modules.Core;
using XTerminal.Modules.Files;

namespace XTerminal.Modules.Tests.Fixtures;

// Shared by source link with UI.Tests and bench/XTerminal.Latency once they move off the demo (S1b), so it uses
// nothing from xUnit.

/// <summary>A <see cref="CommandHost"/> with the real Core and Files modules over an in-memory copy of the walking
/// skeleton's repository at <c>C:\src\app</c>.</summary>
internal static class FixtureHost
{
    public const string Here = @"C:\src\app";
    public const string Home = @"C:\Users\demo";

    /// <summary>How long a reading must stay unchanged before the helpers call it settled.</summary>
    private static readonly TimeSpan QuietWindow = TimeSpan.FromMilliseconds(500);

    /// <summary>The fixture's files: a small .NET repository, with a hidden <c>.gitignore</c>.</summary>
    public static InMemoryFileQueries Files() => new InMemoryFileQueries()
        .AddEntries(Here, @"src\", @"src\App\", @"src\App\App.csproj", @"src\App\Program.cs", @"tests\", @"docs\",
            "app.slnx", "README.md", ".gitignore")
        .AddEntries(Home, @"Documents\");

    public static CommandHost Build(InMemoryFileQueries? files = null, IReadOnlyDictionary<string, string>? environment = null) =>
        CommandHost.CreateBuilder()
            .UseFileQueries(files ?? Files())
            .UseHome(Home)
            .UseEnvironment(environment ?? new Dictionary<string, string>())
            .AddModule(new CoreModule(), Provenance.Core)
            .AddModule(new FilesModule())
            .Build();

    /// <summary>A session at <paramref name="here"/>, once its first listing is cached.</summary>
    public static async Task<ISession> SessionAsync(CommandHost host, string here = Here, CancellationToken cancellationToken = default)
    {
        ISession session = host.CreateSession("app", here);
        await session.Ready.WaitAsync(cancellationToken).ConfigureAwait(false);
        return session;
    }

    /// <summary>Interprets a line, reading it again while the Here cache fills in (§4.2), until Enter runs or confirms it or the
    /// cache has nothing more to say.</summary>
    public static async Task<Interpretation> InterpretAsync(CommandHost host, ISession session, string line, CancellationToken cancellationToken = default)
    {
        for (int attempt = 0; ; attempt++)
        {
            var changed = new TaskCompletionSource();
            void OnChanged(object? sender, EventArgs e) => changed.TrySetResult();
            session.CachesChanged += OnChanged;
            try
            {
                Interpretation interpretation = host.Language.Interpret(line, session.CreateParseContext());
                if (interpretation.Enter is EnterAction.Run or EnterAction.Confirm || attempt == 20)
                {
                    return interpretation;
                }

                // Settled: no listing landed within the quiet window, so the reading won't change.
                if (await Task.WhenAny(changed.Task, Task.Delay(QuietWindow, cancellationToken)).ConfigureAwait(false) != changed.Task)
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
    /// <exception cref="InvalidOperationException">Enter doesn't run the line.</exception>
    public static async Task<IBlock> StartAsync(CommandHost host, ISession session, string line, CancellationToken cancellationToken = default)
    {
        Interpretation interpretation = await InterpretAsync(host, session, line, cancellationToken).ConfigureAwait(false);
        if (interpretation.Enter != EnterAction.Run)
        {
            throw new InvalidOperationException($"Enter doesn't run '{line}': {interpretation.Enter}. {string.Join(" ", interpretation.Strip)}");
        }

        return session.Start(interpretation.Top!, line, Invoker.User);
    }

    /// <summary>Runs a line to completion.</summary>
    public static async Task<IBlock> RunAsync(CommandHost host, ISession session, string line, CancellationToken cancellationToken = default)
    {
        IBlock block = await StartAsync(host, session, line, cancellationToken).ConfigureAwait(false);
        await block.Completion.WaitAsync(TimeSpan.FromSeconds(10), cancellationToken).ConfigureAwait(false);
        return block;
    }
}
