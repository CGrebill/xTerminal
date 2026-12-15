using XTerminal.Core.Engine;
using XTerminal.Core.Language;
using XTerminal.Core.Tests.Fakes;
using XTerminal.Extensibility;

namespace XTerminal.Core.Tests.Engine;

/// <summary>Slice 3's seams in the engine: the content guard (AQ-85), known folders and patterns at bind (§4.2).</summary>
public sealed class ContentSeamTests
{
    [Fact]
    public async Task Guard_refuses_cloud_content_without_ReadsContent()
    {
        InMemoryFileSystem files = EngineHost.Files().AddCloudPlaceholder(@"C:\src\app\cloud.txt", 5, "hello"u8.ToArray());
        CommandHost host = EngineHost.Builder(files, new ContentTestModule()).Build();
        ISession session = await EngineHost.SessionAsync(host);
        await EngineHost.RunAsync(host, session, "List");

        // Listing and stat never open content.
        Assert.Equal(0, files.ReadCount);

        IBlock sample = await EngineHost.RunAsync(host, session, "Sample cloud.txt");
        Assert.Equal(BlockState.Failed, sample.State);
        ErrorItem error = Assert.IsType<ErrorItem>(Assert.Single(sample.Items.Slice(0, int.MaxValue)));
        Assert.Equal("files.cloud-only", error.Code);
        Assert.Equal("cloud.txt is in the cloud and not on this PC, so Sample doesn't read it.", error.Message);
        Assert.Equal(0, files.ReadCount);

        IBlock read = await EngineHost.RunAsync(host, session, "Read cloud.txt");
        Assert.Equal(BlockState.Succeeded, read.State);
        Assert.Equal("hello", read.Summary);
        Assert.Equal(1, files.ReadCount);

        // A file on the disk reads either way.
        Assert.Equal(BlockState.Succeeded, (await EngineHost.RunAsync(host, session, "Sample README.md")).State);
    }

    [Theory]
    [InlineData("List Desktop", "Folder", @"C:\Users\demo\Desktop")]
    [InlineData("List Downloads", "Folder", @"C:\Users\demo\Downloads")]
    [InlineData(@"List Desktop\old", "Folder", @"C:\Users\demo\Desktop\old")]
    [InlineData("Copy README.md Downloads", "Destination", @"C:\Users\demo\Downloads")]
    [InlineData("Copy README.md To Desktop", "Destination", @"C:\Users\demo\Desktop")]
    public async Task Known_folders_bind(string line, string parameter, string bound)
    {
        CommandHost host = EngineHost.Builder(EngineHost.Files(), new ContentTestModule()).Build();
        ISession session = await EngineHost.SessionAsync(host);

        BoundCommand command = await EngineHost.BindAsync(host, session, line);

        Assert.Equal(bound, command.Bound.Get(parameter));
        Assert.DoesNotContain(@"C:\", (string)command.Unbound.Get(parameter)!, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Known_folders_come_from_the_seam_and_show_in_the_strip()
    {
        CommandHost host = EngineHost.Builder(EngineHost.Files(), new ContentTestModule()).UseKnownFolders(new OnlyDesktop()).Build();
        ISession session = await EngineHost.SessionAsync(host);

        Assert.Equal(@"D:\Desk", (await EngineHost.BindAsync(host, session, "List Desktop")).Bound.Get("Folder"));
        Interpretation interpretation = await EngineHost.InterpretAsync(host, session, "List Desktop");
        Assert.Contains(interpretation.Strip, part => part.Contains(@"Desktop (D:\Desk)", StringComparison.Ordinal));

        foreach (string line in new[] { "List Downloads", @"Find Downloads\*.cs", "List Last" })
        {
            Interpretation refused = await EngineHost.InterpretAsync(host, session, line);
            BindResult result = host.Language.Bind(refused.Top!, session.CreateParseContext());
            Assert.Null(result.Command);
            Assert.Equal("NotYetSupported", Assert.Single(result.Diagnostics).Code);
        }

        Interpretation downloads = await EngineHost.InterpretAsync(host, session, "List Downloads");
        Assert.Equal("Downloads isn't available on this PC.", Assert.Single(host.Language.Bind(downloads.Top!, session.CreateParseContext()).Diagnostics).Message);
        Assert.Equal(new Dictionary<string, string> { ["Desktop"] = @"D:\Desk" }, host.KnownFolders);
    }

    [Theory]
    [InlineData(@"Find ~\*.cs", "Pattern", @"Home\*.cs", @"C:\Users\demo\*.cs")]
    [InlineData(@"Find Desktop\*.cs", "Pattern", @"Desktop\*.cs", @"C:\Users\demo\Desktop\*.cs")]
    [InlineData(@"Find src\*.csproj", "Pattern", @"src\*.csproj", @"C:\src\app\src\*.csproj")]
    [InlineData(@"Find %ROOT%\*.cs", "Pattern", @"C:\root\*.cs", @"C:\root\*.cs")]
    [InlineData(@"Find ..\*.cs", "Pattern", @"..\*.cs", @"C:\src\*.cs")]
    [InlineData(@"Find C:\*.cs", "Pattern", @"C:\*.cs", @"C:\*.cs")]
    [InlineData("Find *.cs", "Pattern", "*.cs", "*.cs")]
    [InlineData("Find README", "Pattern", "README", "README")]
    [InlineData("Find \"x\" Matching *.cs", "Matching", "*.cs", "*.cs")]
    public async Task Bind_resolves_pattern_folder_part(string line, string parameter, string unbound, string bound)
    {
        CommandHost host = EngineHost.Builder(EngineHost.Files(), new ContentTestModule()).Build();
        ISession session = await EngineHost.SessionAsync(host);

        BoundCommand command = await EngineHost.BindAsync(host, session, line);

        Assert.Equal(unbound, command.Unbound.Get(parameter));
        Assert.Equal(bound, command.Bound.Get(parameter));
        Assert.Equal(bound, command.CreateInstance() switch
        {
            TestFind find => find.Pattern.Value,
            TestFindText text => text.Matching!.Value,
            _ => null,
        });
    }

    [Fact]
    public async Task Runner_gives_commands_the_codec_and_the_shell()
    {
        var shell = new FakeShellOpen();
        CommandHost host = EngineHost.Builder(EngineHost.Files(), new ContentTestModule()).UseShellOpen(shell).Build();
        ISession session = await EngineHost.SessionAsync(host);

        IBlock block = await EngineHost.RunAsync(host, session, "Open README.md");

        Assert.Equal(BlockState.Succeeded, block.State);
        Assert.Equal([@"C:\src\app\README.md"], shell.Opened);
        Assert.IsType<XTerminal.Core.Content.TextFileCodec>(host.TextCodec);

        // The default shell opens nothing and says so.
        CommandHost plain = EngineHost.Builder(EngineHost.Files(), new ContentTestModule()).Build();
        ISession other = await EngineHost.SessionAsync(plain);
        IBlock refused = await EngineHost.RunAsync(plain, other, "Open README.md");
        Assert.Equal(BlockState.Failed, refused.State);
        Assert.Equal("files.open-unavailable", Assert.IsType<ErrorItem>(Assert.Single(refused.Items.Slice(0, int.MaxValue))).Code);
    }

    private sealed class OnlyDesktop : IKnownFolders
    {
        public string? Find(KnownFolder folder) => folder == KnownFolder.Desktop ? @"D:\Desk" : null;
    }
}
