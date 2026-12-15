using XTerminal.Core.Engine;
using XTerminal.Core.Language;
using XTerminal.Core.Tests.Fakes;
using XTerminal.Extensibility;
using XTerminal.Modules.Files;
using XTerminal.Modules.Tests.Fixtures;

namespace XTerminal.Modules.Tests;

/// <summary><c>Find</c> by name and by text (build plan 6.5).</summary>
public sealed class FindTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("Find README", new[] { @"C:\src\app\README.md" }, "1 match in 5 folders")]
    [InlineData("Find *.cs", new[] { @"C:\src\app\src\App\Program.cs" }, "1 match in 5 folders")]
    [InlineData(@"Find src\*.csproj", new[] { @"C:\src\app\src\App\App.csproj" }, "1 match in 2 folders")]
    [InlineData("Find app", new[] { @"C:\src\app\app.slnx", @"C:\src\app\src\App", @"C:\src\app\src\App\App.csproj" }, "3 matches in 5 folders")]
    [InlineData("Find *.MD", new[] { @"C:\src\app\README.md", @"C:\src\app\docs\guide.md", @"C:\src\app\docs\guide.old.md" }, "3 matches in 5 folders")]
    [InlineData("find . -name *.cs", new[] { @"C:\src\app\src\App\Program.cs" }, "1 match in 5 folders")]
    [InlineData("Find guide.???.md", new[] { @"C:\src\app\docs\guide.old.md" }, "1 match in 5 folders")]
    public async Task Find_matches_names_breadth_first(string line, string[] paths, string summary)
    {
        IBlock block = await RunAsync(FixtureHost.Files(), line);

        Assert.Equal(BlockState.Succeeded, block.State);
        Assert.Equal(paths, Items(block).Cast<FileEntry>().Select(e => e.FullPath));
        Assert.Equal(summary, block.Summary);
    }

    [Fact]
    public async Task Find_with_no_match_points_to_the_text_search()
    {
        IBlock block = await RunAsync(FixtureHost.Files(), "Find gitignore");

        // The hidden .gitignore is skipped.
        Assert.Equal(BlockState.Succeeded, block.State);
        MessageItem message = Assert.IsType<MessageItem>(Assert.Single(Items(block)));
        Assert.Equal("No names match gitignore. To search inside files: `Find \"gitignore\"`", message.Text);
        Assert.Equal("No matches in 5 folders", block.Summary);
    }

    [Fact]
    public async Task Find_resolves_the_folder_part_of_a_pattern()
    {
        InMemoryFileSystem files = FixtureHost.Files().AddText(FixtureHost.Home + @"\Documents\notes.txt", "notes");

        IBlock block = await RunAsync(files, @"Find ~\*.txt");

        Assert.Equal([FixtureHost.Home + @"\Documents\notes.txt"], Items(block).Cast<FileEntry>().Select(e => e.FullPath));
    }

    [Fact]
    public async Task Find_searches_bin_and_obj_but_not_links()
    {
        InMemoryFileSystem files = FixtureHost.Files()
            .AddEntries(FixtureHost.Here, @"src\App\bin\", @"src\App\bin\App.dll", @"src\App\obj\", @"src\App\obj\App.dll")
            .AddLink(FixtureHost.Here + @"\linked")
            .AddEntries(FixtureHost.Here, @"linked\Other.dll");

        IBlock block = await RunAsync(files, "Find *.dll");

        Assert.Equal([@"C:\src\app\src\App\bin\App.dll", @"C:\src\app\src\App\obj\App.dll"], Items(block).Cast<FileEntry>().Select(e => e.FullPath));
    }

    [Fact]
    public async Task Find_reports_a_folder_it_cannot_read_and_goes_on()
    {
        InMemoryFileSystem files = FixtureHost.Files();
        files.BeforeList = (folder, _) => folder.EndsWith(@"\docs", StringComparison.OrdinalIgnoreCase)
            ? throw new UnauthorizedAccessException("Access is denied.")
            : ValueTask.CompletedTask;

        IBlock block = await RunAsync(files, "Find *.cs");

        Assert.Equal(BlockState.Warnings, block.State);
        ErrorItem error = Assert.Single(Items(block).OfType<ErrorItem>());
        Assert.Equal(@"xTerminal can't read C:\src\app\docs: access is denied.", error.Message);
        Assert.Equal("files.access-denied", error.Code);
        Assert.Contains(Items(block), i => i is FileEntry { Name: "Program.cs" });
    }

    [Fact]
    public async Task Find_stopped_keeps_what_it_found()
    {
        InMemoryFileSystem files = FixtureHost.Files();
        CommandHost host = FixtureHost.Build(files);
        ISession session = await FixtureHost.SessionAsync(host, cancellationToken: Token);
        var reached = new TaskCompletionSource();
        var never = new TaskCompletionSource();
        files.BeforeList = async (folder, cancellationToken) =>
        {
            if (string.Equals(folder, @"C:\src\app\src\App", StringComparison.OrdinalIgnoreCase))
            {
                reached.TrySetResult();
                await never.Task.WaitAsync(cancellationToken);
            }
        };

        IBlock block = await FixtureHost.StartAsync(host, session, "Find *.md", Token);
        await reached.Task.WaitAsync(TimeSpan.FromSeconds(10), Token);
        block.Stop();
        await block.Completion.WaitAsync(TimeSpan.FromSeconds(10), Token);

        Assert.Equal(BlockState.Cancelled, block.State);
        Assert.Equal(["README.md", "guide.md", "guide.old.md"], Items(block).OfType<FileEntry>().Select(e => e.Name));
    }

    [Theory]
    [InlineData(@"C:\src\app\s*\x.cs", "files.invalid-pattern", @"Wildcards go in the last part: `Find src\*.cs`")]
    [InlineData(@"C:\src\app\gone\*.cs", "files.not-found", @"There is no folder C:\src\app\gone.")]
    public async Task Find_refuses_bad_patterns(string pattern, string code, string message)
    {
        var context = new DirectContext(FixtureHost.Files());

        CommandException error = await Assert.ThrowsAsync<CommandException>(() =>
            new Find { Pattern = new PathPattern(pattern) }.RunAsync(context.Context, Token).AsTask());

        Assert.Equal(code, error.Code);
        Assert.Equal(message, error.Message);
    }

    [Fact]
    public async Task Find_text_writes_one_match_per_line()
    {
        IBlock block = await RunAsync(FixtureHost.Files(), "Find \"TODO\"");

        Assert.Equal(BlockState.Succeeded, block.State);
        TextMatch match = Assert.IsType<TextMatch>(Assert.Single(Items(block)));
        Assert.Equal(new TextMatch(@"C:\src\app\docs\guide.md", 3, 1, 4, "TODO: step two"), match);
        Assert.Equal(@"C:\src\app\docs\guide.md:3", match.Key);
        Assert.Equal(@"C:\src\app\docs\guide.md:3:1: TODO: step two", match.ToText());
        // The fixture's S1 files are NUL-filled, so they count as binary along with logo.png.
        Assert.Equal("1 match in 1 file; 7 files searched (5 binary skipped)", block.Summary);
        Assert.Equal(nameof(TextMatch), block.ItemTypeName);
    }

    [Theory]
    [InlineData("Find \"step\"", new[] { "guide.md:2", "guide.md:3", "guide.old.md:2" })]
    [InlineData("Find \"Step\" CaseSensitive", new[] { "guide.md:2", "guide.old.md:2" })]
    [InlineData("Find \"todo\" CaseSensitive", new string[0])]
    [InlineData("Find \"^#|TODO\" Regex", new[] { "guide.md:1", "guide.md:3", "guide.old.md:1" })]
    [InlineData("Find \"Step\" In docs Matching *.old.md", new[] { "guide.old.md:2" })]
    [InlineData("grep -r TODO", new[] { "guide.md:3" })]
    [InlineData("rg TODO", new[] { "guide.md:3" })]
    [InlineData("sls TODO", new[] { "guide.md:3" })]
    [InlineData("findstr /s TODO", new[] { "guide.md:3" })]
    public async Task Find_text_options(string line, string[] matches)
    {
        IBlock block = await RunAsync(FixtureHost.Files(), line);

        Assert.Equal(BlockState.Succeeded, block.State);
        Assert.Equal(matches, Items(block).Cast<TextMatch>().Select(m => $"{Path.GetFileName(m.Path.Replace('\\', '/'))}:{m.Line}"));
    }

    [Fact]
    public async Task Find_text_skips_bin_obj_hidden_cloud_binary_and_large_files()
    {
        InMemoryFileSystem files = new InMemoryFileSystem()
            .AddText(@"C:\r\a.txt", "TODO a")
            .AddText(@"C:\r\big.txt", "TODO big " + new string('x', 200))
            .AddText(@"C:\r\bin\b.txt", "TODO in bin")
            .AddText(@"C:\r\sub\obj\c.txt", "TODO in obj")
            .AddCloudPlaceholder(@"C:\r\cloud.txt", 10, "TODO cloud"u8.ToArray())
            .AddBytes(@"C:\r\data.bin", [(byte)'T', (byte)'O', (byte)'D', (byte)'O', 0, 1, 2])
            .AddFolder(@"C:\r\.git", hidden: true)
            .AddText(@"C:\r\.git\d.txt", "TODO hidden");
        var context = new DirectContext(files, here: @"C:\r");

        await new FindText { Text = new SearchText("TODO"), MaxFileBytes = 100 }.RunAsync(context.Context, Token);

        Assert.Equal([@"C:\r\a.txt"], context.Items.Cast<TextMatch>().Select(m => m.Path));
        Assert.Equal("1 match in 1 file; 4 files searched (1 binary, 1 in the cloud, 1 over 100 bytes skipped)", context.SummaryText);
    }

    [Fact]
    public async Task Find_text_through_the_host_never_downloads_a_cloud_file()
    {
        InMemoryFileSystem files = new InMemoryFileSystem().AddFolder(@"C:\r").AddCloudPlaceholder(@"C:\r\cloud.txt", 10, "TODO cloud"u8.ToArray());
        using CommandHost host = FixtureHost.Build(files);
        ISession session = await FixtureHost.SessionAsync(host, @"C:\r", Token);

        IBlock block = await FixtureHost.RunAsync(host, session, "Find \"TODO\"", Token);

        Assert.Equal("No matches in 1 file (1 in the cloud skipped)", block.Summary);
        Assert.Equal(0, files.ReadCount);
    }

    [Theory]
    [InlineData("(", true, null, "files.invalid-pattern")]
    [InlineData("TODO", false, @"docs\*.md", "files.invalid-pattern")]
    public async Task Find_text_refuses_bad_expressions_and_name_patterns(string text, bool regex, string? matching, string code)
    {
        var context = new DirectContext(FixtureHost.Files());
        var command = new FindText { Text = new SearchText(text), Regex = regex, Matching = matching is null ? null : new PathPattern(matching) };

        CommandException error = await Assert.ThrowsAsync<CommandException>(() => command.RunAsync(context.Context, Token).AsTask());

        Assert.Equal(code, error.Code);
        if (matching is not null)
        {
            Assert.Equal("`Matching` takes a name; the folder goes after `In`", error.Hint);
        }
    }

    [Fact]
    public async Task Find_text_skips_a_file_whose_match_times_out()
    {
        InMemoryFileSystem files = new InMemoryFileSystem()
            .AddText(@"C:\r\slow.txt", new string('a', 40) + "!")
            .AddText(@"C:\r\fast.txt", "b");
        var context = new DirectContext(files, here: @"C:\r");

        await new FindText { Text = new SearchText("^(a+)+$|b"), Regex = true, MatchTimeout = TimeSpan.FromMilliseconds(10) }
            .RunAsync(context.Context, Token);

        Assert.Contains(context.Items, i => i is ErrorItem { Message: @"Matching took too long in C:\r\slow.txt, so the file was skipped." });
        Assert.Contains(context.Items, i => i is TextMatch { Path: @"C:\r\fast.txt" });
    }

    [Fact]
    public async Task Find_text_explains_each_file_it_cannot_read_and_goes_on()
    {
        InMemoryFileSystem inner = new InMemoryFileSystem()
            .AddText(@"C:\r\locked.txt", "TODO")
            .AddText(@"C:\r\denied.txt", "TODO")
            .AddText(@"C:\r\gone.txt", "TODO")
            .AddText(@"C:\r\fine.txt", "TODO");
        var files = new FailingReads(inner)
            .Fail(@"C:\r\locked.txt", CompareTests.ReadFailure("in use"))
            .Fail(@"C:\r\denied.txt", CompareTests.ReadFailure("access"))
            .Fail(@"C:\r\gone.txt", CompareTests.ReadFailure("gone"));
        var context = new DirectContext(files, @"C:\r");

        await new FindText { Text = new SearchText("TODO") }.RunAsync(context.Context, Token);

        // A file deleted after it was listed is skipped quietly; the others are explained, and the search goes on.
        Assert.Equal(
            [(@"xTerminal can't read C:\r\denied.txt: access is denied.", "files.access-denied"),
             (@"xTerminal can't read C:\r\locked.txt: another program is using it.", "files.in-use")],
            context.Items.OfType<ErrorItem>().Select(e => (e.Message, e.Code)).Order());
        Assert.Equal(@"C:\r\fine.txt", Assert.Single(context.Items.OfType<TextMatch>()).Path);
    }

    [Fact]
    public void Find_text_gives_a_regular_expression_one_second() =>
        Assert.Equal(TimeSpan.FromSeconds(1), new FindText { Text = new SearchText("x") }.MatchTimeout);

    [Theory]
    [InlineData("Find \"two\"", 3, 12, 3)]
    [InlineData("Find \"s\\w+p\" Regex", 2, 1, 4)]
    [InlineData("Find \"step t\" Regex", 3, 7, 6)]
    public async Task Find_text_reports_the_column_and_length_of_the_match(string line, int number, int column, int length)
    {
        IBlock block = await RunAsync(FixtureHost.Files(), line);

        TextMatch match = Items(block).OfType<TextMatch>().First();
        Assert.Equal((number, column, length), (match.Line, match.Column, match.Length));
    }

    [Fact]
    public async Task Find_text_keeps_the_column_of_a_match_in_a_cut_line()
    {
        var context = new DirectContext(new InMemoryFileSystem().AddText(@"C:\r\long.txt", new string('x', 1000) + "TODO" + new string('y', 1000)), @"C:\r");

        await new FindText { Text = new SearchText("TODO") }.RunAsync(context.Context, Token);

        TextMatch match = Assert.IsType<TextMatch>(Assert.Single(context.Items));
        Assert.Equal((1001, 4, 400), (match.Column, match.Length, match.Preview.Length));
        Assert.Contains("TODO", match.Preview, StringComparison.Ordinal);
    }

    [Fact]
    public void Find_text_cuts_long_lines_around_the_match()
    {
        string line = new string('x', 1000) + "TODO" + new string('y', 1000);

        string preview = FindText.Preview(line, 1000, 4);

        Assert.Equal(400, preview.Length);
        Assert.Contains("TODO", preview, StringComparison.Ordinal);
        Assert.Equal("short", FindText.Preview("short", 0, 5));
        Assert.Equal(400, FindText.Preview(line, 0, 4).Length);
        Assert.StartsWith("xxxx", FindText.Preview(line, 0, 4), StringComparison.Ordinal);
    }

    private static async Task<IBlock> RunAsync(InMemoryFileSystem files, string line)
    {
        CommandHost host = FixtureHost.Build(files);
        ISession session = await FixtureHost.SessionAsync(host, cancellationToken: Token);
        return await FixtureHost.RunAsync(host, session, line, Token);
    }

    private static IReadOnlyList<object> Items(IBlock block) => block.Items.Slice(0, int.MaxValue);
}
