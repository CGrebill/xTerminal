using XTerminal.Core.Engine;
using XTerminal.Core.Language;
using XTerminal.Core.Tests.Fakes;
using XTerminal.Extensibility;
using XTerminal.Modules.Files;
using XTerminal.Modules.Tests.Fixtures;

namespace XTerminal.Modules.Tests;

/// <summary><c>List</c> (build plan §3.4).</summary>
public sealed class ListTests
{
    private const string _big = @"C:\src\app\big";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("List", new[] { "src", "tests", "docs", "app.slnx", "README.md" }, "3 folders, 2 files")]
    [InlineData("List IncludeHidden", new[] { "src", "tests", "docs", "app.slnx", "README.md", ".gitignore" }, "3 folders, 3 files")]
    [InlineData("List src", new[] { "App" }, "1 folder, 0 files")]
    [InlineData(@"List src\App", new[] { "App.csproj", "Program.cs" }, "0 folders, 2 files")]
    [InlineData("ls", new[] { "src", "tests", "docs", "app.slnx", "README.md" }, "3 folders, 2 files")]
    [InlineData("ls -a", new[] { "src", "tests", "docs", "app.slnx", "README.md", ".gitignore" }, "3 folders, 3 files")]
    [InlineData("dir src", new[] { "App" }, "1 folder, 0 files")]
    public async Task List_writes_file_entries(string line, string[] names, string summary)
    {
        CommandHost host = FixtureHost.Build();
        ISession session = await FixtureHost.SessionAsync(host, cancellationToken: Token);

        IBlock block = await FixtureHost.RunAsync(host, session, line, Token);

        Assert.Equal(BlockState.Succeeded, block.State);
        Assert.Equal(names, block.Items.Slice(0, 100).Cast<FileEntry>().Select(e => e.Name));
        Assert.Equal(summary, block.Summary);
        Assert.Equal(nameof(FileEntry), block.ItemTypeName);
    }

    [Fact]
    public async Task List_entries_carry_their_details()
    {
        CommandHost host = FixtureHost.Build();
        ISession session = await FixtureHost.SessionAsync(host, cancellationToken: Token);

        IBlock block = await FixtureHost.RunAsync(host, session, "List IncludeHidden", Token);
        FileEntry[] entries = [.. block.Items.Slice(0, 100).Cast<FileEntry>()];

        FileEntry readme = entries.Single(e => e.Name == "README.md");
        Assert.Equal(@"C:\src\app\README.md", readme.FullPath);
        Assert.Equal(readme.FullPath, readme.Key);
        Assert.Equal(".md", readme.Extension);
        Assert.False(readme.IsFolder);
        Assert.NotNull(readme.Length);
        FileEntry src = entries.Single(e => e.Name == "src");
        Assert.True(src.IsFolder);
        Assert.Null(src.Length);
        Assert.Equal(string.Empty, src.Extension);
        Assert.True(entries.Single(e => e.Name == ".gitignore").IsHidden);
    }

    [Fact]
    public async Task List_of_a_missing_folder_fails()
    {
        var context = new DirectContext(FixtureHost.Files());

        CommandException error = await Assert.ThrowsAsync<CommandException>(() =>
            new List { Folder = new FolderPath(@"C:\src\app\gone") }.RunAsync(context.Context, Token).AsTask());

        Assert.Equal("files.not-found", error.Code);
        Assert.Equal(@"There is no folder C:\src\app\gone.", error.Message);
    }

    [Fact]
    public async Task List_of_a_folder_it_cannot_read_fails_with_access_denied()
    {
        InMemoryFileQueries files = FixtureHost.Files();
        files.BeforeList = (_, _) => throw new UnauthorizedAccessException("Access is denied.");
        var context = new DirectContext(files);

        CommandException error = await Assert.ThrowsAsync<CommandException>(() =>
            new List { Folder = new FolderPath(@"C:\src\app\src") }.RunAsync(context.Context, Token).AsTask());

        Assert.Equal("files.access-denied", error.Code);
        Assert.Equal(@"xTerminal can't read C:\src\app\src: access is denied.", error.Message);
        Assert.Empty(context.Items);
    }

    [Fact]
    public async Task List_of_a_file_fails()
    {
        var context = new DirectContext(FixtureHost.Files());

        CommandException error = await Assert.ThrowsAsync<CommandException>(() =>
            new List { Folder = new FolderPath(@"C:\src\app\README.md") }.RunAsync(context.Context, Token).AsTask());

        Assert.Equal("files.not-a-folder", error.Code);
    }

    [Fact]
    public async Task List_cancelled_mid_stream_keeps_partial_items()
    {
        InMemoryFileQueries files = FixtureHost.Files().AddEntries(_big, [.. Enumerable.Range(0, 10).Select(i => $"f{i}.txt")]);
        files.BeforeEntry = async (folder, index, ct) =>
        {
            if (folder == _big && index == 3)
            {
                await Task.Delay(Timeout.Infinite, ct);
            }
        };
        CommandHost host = FixtureHost.Build(files);
        ISession session = await FixtureHost.SessionAsync(host, cancellationToken: Token);

        IBlock block = await FixtureHost.StartAsync(host, session, "List big", Token);
        await WaitForAsync(() => block.Items.Count == 3);
        block.Stop();
        await block.Completion.WaitAsync(TimeSpan.FromSeconds(10), Token);

        Assert.Equal(BlockState.Cancelled, block.State);
        Assert.Equal(["f0.txt", "f1.txt", "f2.txt"], block.Items.Slice(0, 100).Cast<FileEntry>().Select(e => e.Name));
        Assert.Null(block.Summary);
    }

    [Fact]
    public async Task List_writes_the_first_of_10k_entries_before_enumeration_ends()
    {
        InMemoryFileQueries files = FixtureHost.Files().AddEntries(_big, [.. Enumerable.Range(0, 10_000).Select(i => $"f{i:D5}.txt")]);
        var gate = new TaskCompletionSource();
        files.BeforeEntry = async (folder, index, ct) =>
        {
            if (folder == _big && index == 1)
            {
                await gate.Task.WaitAsync(ct);
            }
        };
        CommandHost host = FixtureHost.Build(files);
        ISession session = await FixtureHost.SessionAsync(host, cancellationToken: Token);

        IBlock block = await FixtureHost.StartAsync(host, session, "List big", Token);
        await WaitForAsync(() => block.Items.Count == 1);
        Assert.Equal(BlockState.Running, block.State);
        gate.SetResult();
        await block.Completion.WaitAsync(TimeSpan.FromSeconds(30), Token);

        Assert.Equal(BlockState.Succeeded, block.State);
        Assert.Equal(10_000, block.Items.Count);
        Assert.Equal("0 folders, 10000 files", block.Summary);
    }

    [Fact]
    public async Task List_becomes_last_and_navigate_does_not()
    {
        CommandHost host = FixtureHost.Build();
        ISession session = await FixtureHost.SessionAsync(host, cancellationToken: Token);

        IBlock list = await FixtureHost.RunAsync(host, session, "List", Token);
        await FixtureHost.RunAsync(host, session, "Navigate src", Token);

        BlockInfo last = session.CreateParseContext().Here.Blocks.Last!;
        Assert.Equal(list.Number, last.Id);
        Assert.Equal(5, last.ItemCount);
    }

    private static async Task WaitForAsync(Func<bool> condition)
    {
        DateTime end = DateTime.UtcNow + TimeSpan.FromSeconds(10);
        while (!condition())
        {
            Assert.True(DateTime.UtcNow < end, "Timed out waiting.");
            await Task.Delay(5, Token);
        }
    }
}
