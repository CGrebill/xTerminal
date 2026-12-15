using XTerminal.Core.Content;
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

    /// <summary>A valid 4 × 4 PNG: <c>docs\logo.png</c>.</summary>
    public static readonly byte[] Logo = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAQAAAAECAYAAACp8Z5+AAAAEklEQVR4nGP4z8DwHxkzkC4AADxAH+HggXe0AAAAAElFTkSuQmCC");

    /// <summary>The fixture's files: a small .NET repository, with a hidden <c>.gitignore</c>. The files under
    /// <c>docs</c> have content (CRLF text and an image); the others keep their S1 shape.</summary>
    public static InMemoryFileSystem Files() => new InMemoryFileSystem()
        .AddEntries(Here, @"src\", @"src\App\", @"src\App\App.csproj", @"src\App\Program.cs", @"tests\", @"docs\",
            "app.slnx", "README.md", ".gitignore")
        .AddEntries(Home, @"Documents\")
        .AddText(Here + @"\docs\guide.md", "# Guide\r\nStep one\r\nTODO: step two\r\n")
        .AddText(Here + @"\docs\guide.old.md", "# Guide\r\nStep one\r\n")
        .AddBytes(Here + @"\docs\logo.png", Logo);

    /// <summary>A host over the fixture's files (or <paramref name="files"/>), with a fake Recycle Bin and no data folder.</summary>
    public static CommandHost Build(InMemoryFileSystem? files = null, IReadOnlyDictionary<string, string>? environment = null,
        FakeRecycleBin? recycleBin = null, FakeShellOpen? shell = null)
    {
        files ??= Files();
        return Builder(files, recycleBin ?? new FakeRecycleBin(files), environment, shell).Build();
    }

    /// <summary>The builder <see cref="Build"/> uses, for tests that add to it (a data folder). The shell is a
    /// <see cref="FakeShellOpen"/> (or <paramref name="shell"/>), the known folders are under Home, and the ANSI code page is
    /// 1252, so results don't depend on the machine.</summary>
    public static CommandHostBuilder Builder(InMemoryFileSystem files, FakeRecycleBin recycleBin, IReadOnlyDictionary<string, string>? environment = null,
        FakeShellOpen? shell = null) =>
        CommandHost.CreateBuilder()
            .UseFileQueries(files)
            .UseFileOperations(files)
            .UseRecycleBin(recycleBin)
            .UseShellOpen(shell ?? new FakeShellOpen())
            .UseKnownFolders(new HomeKnownFolders(Home))
            .UseTextCodec(new TextFileCodec(1252))
            .UseHome(Home)
            .UseEnvironment(environment ?? new Dictionary<string, string>())
            .AddModule(new CoreModule(), Provenance.Core)
            .AddModule(new FilesModule());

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
    public static Task<IBlock> StartAsync(CommandHost host, ISession session, string line, CancellationToken cancellationToken = default) =>
        StartAsync(host, session, line, confirm: false, cancellationToken);

    /// <summary>Starts a line that Enter runs (or, with <paramref name="confirm"/>, one that Enter confirms).</summary>
    /// <exception cref="InvalidOperationException">Enter doesn't run the line.</exception>
    public static async Task<IBlock> StartAsync(CommandHost host, ISession session, string line, bool confirm, CancellationToken cancellationToken)
    {
        Interpretation interpretation = await InterpretAsync(host, session, line, cancellationToken).ConfigureAwait(false);
        if (interpretation.Enter != EnterAction.Run && !(confirm && interpretation.Enter == EnterAction.Confirm))
        {
            throw new InvalidOperationException($"Enter doesn't run '{line}': {interpretation.Enter}. {string.Join(" ", interpretation.Strip)}");
        }

        return session.Start(interpretation.Top!, line, Invoker.User);
    }

    /// <summary>Runs a line to completion. A prompt fails the call, so a block parked at a prompt never hangs a test.</summary>
    public static Task<IBlock> RunAsync(CommandHost host, ISession session, string line, CancellationToken cancellationToken = default) =>
        RunAsync(host, session, line, answer: null, cancellationToken);

    /// <summary>Runs a line to completion, answering its prompts with <paramref name="answer"/>.</summary>
    public static async Task<IBlock> RunAsync(CommandHost host, ISession session, string line, bool? answer, CancellationToken cancellationToken)
    {
        IBlock block = await StartAsync(host, session, line, confirm: answer is not null, cancellationToken).ConfigureAwait(false);
        await CompleteAsync(block, answer, cancellationToken).ConfigureAwait(false);
        return block;
    }

    /// <summary>Waits for a block, answering each prompt it opens with <paramref name="answer"/>; with null, a prompt
    /// stops the block and the call fails.</summary>
    public static async Task CompleteAsync(IBlock block, bool? answer, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(block);
        string? unexpected = null;
        void OnPrompt(object? sender, EventArgs e)
        {
            if (block.Prompt is { } prompt)
            {
                if (answer is { } yes)
                {
                    prompt.Answer(yes);
                }
                else
                {
                    unexpected = prompt.Question;
                    block.Stop();
                }
            }
        }

        block.PromptChanged += OnPrompt;
        try
        {
            OnPrompt(block, EventArgs.Empty);
            await block.Completion.WaitAsync(TimeSpan.FromSeconds(10), cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            block.PromptChanged -= OnPrompt;
        }

        if (unexpected is not null)
        {
            throw new InvalidOperationException($"#{block.Number} asked: {unexpected}");
        }
    }
}
