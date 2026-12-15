using XTerminal.Core.Engine;
using XTerminal.Core.Language;
using XTerminal.Core.Tests.Fakes;
using XTerminal.Extensibility;
using XTerminal.Modules.Files;
using XTerminal.Modules.Tests.Fixtures;

namespace XTerminal.Modules.Tests;

/// <summary><c>List … Tree</c> (Q15, build plan 6.5) and the S3 teaching rows.</summary>
public sealed class TreeTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("List Tree")]
    [InlineData("tree")]
    public async Task List_tree_writes_parents_before_children(string line)
    {
        CommandHost host = FixtureHost.Build();
        ISession session = await FixtureHost.SessionAsync(host, cancellationToken: Token);

        IBlock block = await FixtureHost.RunAsync(host, session, line, Token);

        Assert.Equal(BlockState.Succeeded, block.State);
        TreeNode[] nodes = [.. block.Items.Slice(0, 100).Cast<TreeNode>()];
        Assert.Equal(
        [
            // A folder is written when it is listed, just before its files; its subfolders wait their turn.
            @"app.slnx <- ", @"README.md <- ", @"src <- ", @"tests <- ", @"docs <- ",
            @"guide.md <- docs", @"guide.old.md <- docs", @"logo.png <- docs",
            @"App <- src", @"App.csproj <- App", @"Program.cs <- App",
        ], nodes.Select(n => $"{((FileEntry)n.Value).Name} <- {(n.ParentKey is null ? string.Empty : Path.GetFileName(n.ParentKey.Replace('\\', '/')))}"));
        Assert.All(nodes, n => Assert.Equal(((FileEntry)n.Value).FullPath, n.Key));
        Assert.DoesNotContain(nodes, n => n.Partial);
        Assert.Equal("4 folders, 7 files", block.Summary);
        Assert.Equal(nameof(TreeNode), block.ItemTypeName);
    }

    [Fact]
    public async Task List_tree_of_a_folder_and_hidden_entries()
    {
        CommandHost host = FixtureHost.Build();
        ISession session = await FixtureHost.SessionAsync(host, cancellationToken: Token);

        IBlock src = await FixtureHost.RunAsync(host, session, "List src Tree", Token);
        IBlock hidden = await FixtureHost.RunAsync(host, session, "List Tree IncludeHidden", Token);

        Assert.Equal(["App", "App.csproj", "Program.cs"], src.Items.Slice(0, 100).Cast<TreeNode>().Select(n => ((FileEntry)n.Value).Name));
        Assert.Contains(hidden.Items.Slice(0, 100).Cast<TreeNode>(), n => ((FileEntry)n.Value).Name == ".gitignore");
    }

    [Fact]
    public async Task List_tree_stops_at_the_cap_and_marks_partial_folders()
    {
        var context = new DirectContext(FixtureHost.Files());

        await new List { Tree = true, MaxTreeEntries = 7 }.RunAsync(context.Context, Token);

        // Seven entries listed: the top five, App under src, and guide.md before docs ran out. App was never listed.
        Assert.Equal(
            ["app.slnx", "README.md", "src", "tests", "docs (partial)", "guide.md", "App (partial)"],
            context.Items.OfType<TreeNode>().Select(n => ((FileEntry)n.Value).Name + (n.Partial ? " (partial)" : string.Empty)));
        Assert.Equal("4 folders, 3 files", context.SummaryText);
        Assert.Equal("Stopped after 7 entries. `List <folder> Tree` shows a smaller part.", context.Items.OfType<MessageItem>().Single().Text);
    }

    [Fact]
    public async Task List_tree_marks_a_folder_it_cannot_read_as_partial()
    {
        InMemoryFileSystem files = FixtureHost.Files();
        files.BeforeList = (folder, _) => folder.EndsWith(@"\docs", StringComparison.OrdinalIgnoreCase)
            ? throw new UnauthorizedAccessException("Access is denied.")
            : ValueTask.CompletedTask;
        var context = new DirectContext(files);

        await new List { Tree = true }.RunAsync(context.Context, Token);

        // Not an empty folder that was fully listed: the error says why, and the node says it wasn't listed.
        TreeNode docs = context.Items.OfType<TreeNode>().Single(n => ((FileEntry)n.Value).Name == "docs");
        Assert.True(docs.Partial);
        Assert.DoesNotContain(context.Items.OfType<TreeNode>(), n => n.ParentKey == docs.Key);
        Assert.Equal("files.access-denied", Assert.Single(context.Items.OfType<ErrorItem>()).Code);
        Assert.DoesNotContain(context.Items.OfType<TreeNode>(), n => n.Partial && n != docs);
    }

    [Fact]
    public async Task List_tree_never_enters_links()
    {
        InMemoryFileSystem files = FixtureHost.Files().AddLink(FixtureHost.Here + @"\linked").AddEntries(FixtureHost.Here, @"linked\inside.txt");
        var context = new DirectContext(files);

        await new List { Tree = true }.RunAsync(context.Context, Token);

        TreeNode[] nodes = [.. context.Items.OfType<TreeNode>()];
        Assert.Contains(nodes, n => ((FileEntry)n.Value).Name == "linked");
        Assert.DoesNotContain(nodes, n => ((FileEntry)n.Value).Name == "inside.txt");
    }

    [Theory]
    [InlineData("tree", "files.list")]
    [InlineData("cat README.md", "files.view")]
    [InlineData("type README.md", "files.view")]
    [InlineData("more README.md", "files.view")]
    [InlineData("less README.md", "files.view")]
    [InlineData("grep -r TODO", "files.find-text")]
    [InlineData("findstr /s TODO", "files.find-text")]
    [InlineData("rg TODO", "files.find-text")]
    [InlineData("Select-String TODO", "files.find-text")]
    [InlineData("sls TODO", "files.find-text")]
    [InlineData("find . -name *.cs", "files.find")]
    public async Task Teaching_rows_reach_S3_ids(string line, string id)
    {
        CommandHost host = FixtureHost.Build();
        ISession session = await FixtureHost.SessionAsync(host, cancellationToken: Token);

        Interpretation interpretation = await FixtureHost.InterpretAsync(host, session, line, Token);

        Assert.Equal(EnterAction.Run, interpretation.Enter);
        Assert.Equal(id, interpretation.Top!.Form.Id);
        Assert.NotNull(interpretation.Top.Spelling);
    }
}
