using XTerminal.Core.Engine;
using XTerminal.Core.Language;
using XTerminal.Core.Tests.Fakes;
using XTerminal.Extensibility;

namespace XTerminal.Core.Tests.Engine;

/// <summary>The paths a line names: what the strip shows is what runs (§4.2, §7.3 Paths).</summary>
public sealed class PathTests
{
    [Theory]
    [InlineData(@"\onlyroot", @"C:\onlyroot")]
    [InlineData(@"/onlyroot", @"C:\onlyroot")]
    [InlineData(@"\", @"C:\")]
    [InlineData("D:", @"D:\")]
    [InlineData("d:", @"d:\")]
    [InlineData(@"D:\", @"D:\")]
    [InlineData(@"D:\x\..", @"D:\")]
    [InlineData(@"\\server\share", @"\\server\share")]
    [InlineData("//server/share", @"\\server\share")]
    [InlineData(@"\/server/share/x", @"\\server\share\x")]
    [InlineData(@"..\..", @"C:\")]
    [InlineData("src", @"C:\src\app\src")]
    public void Full_reads_paths_as_windows_does(string path, string expected) =>
        Assert.Equal(expected, XTerminal.Core.Language.WindowsPath.Full(EngineHost.Here, path));

    [Theory]
    [InlineData(@"List \onlyroot", @"(C:\onlyroot)", @"C:\src\app\onlyroot")]
    [InlineData(@"List \", @"(C:\)", @"(C:\src\app)")]
    [InlineData(@"List D:\", @"folder D:\", "(D:)")]
    [InlineData("List D:", @"(D:\)", "here")]
    public async Task The_strip_shows_the_folder_that_runs(string line, string shown, string notShown)
    {
        InMemoryFileQueries files = EngineHost.Files().AddFolder(@"C:\onlyroot").AddFolder(@"D:\data");
        CommandHost host = EngineHost.Build(files);
        ISession session = await EngineHost.SessionAsync(host);

        Interpretation interpretation = await EngineHost.InterpretAsync(host, session, line, settled: true);
        string strip = string.Join('\n', interpretation.Strip);

        Assert.Equal(EnterAction.Run, interpretation.Enter);
        Assert.Contains(shown, strip, StringComparison.Ordinal);
        Assert.DoesNotContain(notShown, strip, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Navigate D:", @"D:\")]
    [InlineData(@"Navigate \onlyroot", @"C:\onlyroot")]
    [InlineData("Navigate //server/share", @"\\server\share")]
    public async Task Navigate_goes_where_the_strip_says(string line, string expected)
    {
        InMemoryFileQueries files = EngineHost.Files().AddFolder(@"C:\onlyroot").AddFolder(@"D:\data").AddFolder(@"\\server\share\x");
        CommandHost host = EngineHost.Build(files);
        ISession session = await EngineHost.SessionAsync(host);

        IBlock block = await EngineHost.RunAsync(host, session, line);

        Assert.Equal(BlockState.Succeeded, block.State);
        Assert.Equal(expected, session.Here);
    }

    [Theory]
    [InlineData(@"Here\..\..", @"C:\")]
    [InlineData(@"Home\..\..", @"C:\")]
    [InlineData("Here", @"C:\src\app")]
    [InlineData(@"Home\x", @"C:\Users\demo\x")]
    public async Task Special_words_probe_the_folder_that_runs(string value, string expected)
    {
        CommandHost host = EngineHost.Build();
        ISession session = await EngineHost.SessionAsync(host);
        ParseContext context = session.CreateParseContext();
        var binder = new Binder((VocabularySnapshot)context.Vocabulary, context.Here, context.Environment);

        // C: alone would be the drive's current folder on Windows, which the Here cache never lists.
        Assert.Equal(expected, binder.Locate(value));
    }
}
