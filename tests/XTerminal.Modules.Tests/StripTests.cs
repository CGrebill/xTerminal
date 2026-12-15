using XTerminal.Core.Engine;
using XTerminal.Core.Language;
using XTerminal.Core.Tests.Fakes;
using XTerminal.Modules.Tests.Fixtures;

namespace XTerminal.Modules.Tests;

/// <summary>What the strip says about <c>Undo</c> and about deletes that may be permanent (AQ-83, build plan 5.7). These
/// live here rather than in Core.Tests because they read the real modules' declarations ([Recycles], core.undo).</summary>
public sealed class StripTests : IDisposable
{
    private readonly InMemoryFileSystem _files = FixtureHost.Files();
    private readonly CommandHost _host;

    public StripTests() => _host = FixtureHost.Build(_files);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public void Dispose() => _host.Dispose();

    [Fact]
    public async Task Strip_names_the_undo_target()
    {
        ISession session = await FixtureHost.SessionAsync(_host, cancellationToken: Token);

        Interpretation nothing = await InterpretAsync(session, "Undo");
        Assert.Equal(EnterAction.Run, nothing.Enter);
        Assert.Contains("Nothing to undo in this Console", nothing.Strip);

        await FixtureHost.RunAsync(_host, session, "Create folder one", Token);
        await FixtureHost.RunAsync(_host, session, "Create folder two", Token);
        await FixtureHost.RunAsync(_host, session, "List", Token);

        Interpretation latest = await InterpretAsync(session, "Undo");
        Assert.Equal(EnterAction.Run, latest.Enter);
        Assert.Contains("▸ Undo · #2 Create folder two (1 step) · Modifies · Preview", latest.Strip);

        Interpretation older = await InterpretAsync(session, "Undo #1");
        Assert.Equal(EnterAction.Run, older.Enter);
        Assert.Contains("▸ Undo · #1 Create folder one (1 step) · Modifies · Preview", older.Strip);
        Assert.Contains("#1 isn't the newest block: Enter asks first. Newer blocks stay as they are: #2, #3", older.Strip);

        Interpretation none = await InterpretAsync(session, "Undo #3");
        Assert.Contains("#3 has nothing to undo", none.Strip);
    }

    [Fact]
    public async Task Strip_notes_unc_delete_without_changing_enter()
    {
        _files.AddFile(@"\\server\share\x.txt", 5);
        ISession session = await FixtureHost.SessionAsync(_host, cancellationToken: Token);

        Interpretation interpretation = await InterpretAsync(session, @"Delete \\server\share\x.txt");

        Assert.Equal("files.delete", interpretation.Top!.Form.Id);
        Assert.Equal(EnterAction.Run, interpretation.Enter);
        Assert.Contains(@"May be permanent: \\server\share has no Recycle Bin", interpretation.Strip);
    }

    private Task<Interpretation> InterpretAsync(ISession session, string line) => FixtureHost.InterpretAsync(_host, session, line, Token);
}
