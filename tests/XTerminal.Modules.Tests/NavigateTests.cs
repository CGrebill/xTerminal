using XTerminal.Core.Engine;
using XTerminal.Core.Language;
using XTerminal.Extensibility;
using XTerminal.Modules.Core;
using XTerminal.Modules.Tests.Fixtures;

namespace XTerminal.Modules.Tests;

/// <summary><c>Navigate</c> (build plan §3.4).</summary>
public sealed class NavigateTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("Navigate src", @"C:\src\app\src")]
    [InlineData("Navigate SRC", @"C:\src\app\src")]
    [InlineData(@"Navigate src\APP", @"C:\src\app\src\App")]
    [InlineData(@"Navigate src\App", @"C:\src\app\src\App")]
    [InlineData(@"Navigate C:\Users\demo\Documents", @"C:\Users\demo\Documents")]
    [InlineData("Navigate ..", @"C:\src")]
    [InlineData("Navigate Up", @"C:\src")]
    [InlineData("Navigate Home", FixtureHost.Home)]
    [InlineData("Navigate ~", FixtureHost.Home)]
    [InlineData("cd src", @"C:\src\app\src")]
    [InlineData("cd ..", @"C:\src")]
    [InlineData("cd ~", FixtureHost.Home)]
    public async Task Navigate_changes_here(string line, string expected)
    {
        CommandHost host = FixtureHost.Build();
        ISession session = await FixtureHost.SessionAsync(host, cancellationToken: Token);

        IBlock block = await FixtureHost.RunAsync(host, session, line, Token);

        Assert.Equal(BlockState.Succeeded, block.State);
        Assert.Equal(expected, session.Here);
        Assert.Equal($"Here is now {expected}", block.Summary);
        Assert.Equal(0, block.Items.Count);
        Assert.Equal([FixtureHost.Here], session.BackStack);
    }

    [Fact]
    public async Task Navigate_up_at_the_root_fails()
    {
        CommandHost host = FixtureHost.Build();
        ISession session = await FixtureHost.SessionAsync(host, @"C:\", Token);

        IBlock block = await FixtureHost.RunAsync(host, session, "Navigate Up", Token);

        Assert.Equal(BlockState.Failed, block.State);
        ErrorItem error = Assert.IsType<ErrorItem>(Assert.Single(block.Items.Slice(0, 10)));
        Assert.Equal(@"Already at the top: C:\", error.Message);
        Assert.Equal("core.at-top", error.Code);
        Assert.Equal(@"C:\", session.Here);
    }

    [Fact]
    public async Task Navigate_back_returns_and_fails_when_empty()
    {
        CommandHost host = FixtureHost.Build();
        ISession session = await FixtureHost.SessionAsync(host, cancellationToken: Token);
        await FixtureHost.RunAsync(host, session, "Navigate src", Token);

        IBlock back = await FixtureHost.RunAsync(host, session, "cd -", Token);
        IBlock empty = await FixtureHost.RunAsync(host, session, "Navigate Back", Token);

        Assert.Equal(BlockState.Succeeded, back.State);
        Assert.Equal(@"Here is now C:\src\app", back.Summary);
        Assert.Equal(BlockState.Failed, empty.State);
        ErrorItem error = Assert.IsType<ErrorItem>(Assert.Single(empty.Items.Slice(0, 10)));
        Assert.Equal("There is no earlier folder in this Console.", error.Message);
        Assert.Equal(FixtureHost.Here, session.Here);
    }

    [Fact]
    public async Task Bare_navigate_says_where_to_go()
    {
        CommandHost host = FixtureHost.Build();
        ISession session = await FixtureHost.SessionAsync(host, cancellationToken: Token);

        IBlock block = await FixtureHost.RunAsync(host, session, "Navigate", Token);

        Assert.Equal(BlockState.Failed, block.State);
        ErrorItem error = Assert.IsType<ErrorItem>(Assert.Single(block.Items.Slice(0, 10)));
        Assert.Equal("Say where to go: `Navigate <folder>`, `Navigate Up`, `Navigate Back` or `Navigate Home`.", error.Message);
        Assert.Equal("core.navigate-where", error.Code);
    }

    [Fact]
    public async Task Navigate_to_two_places_says_one()
    {
        var context = new DirectContext(FixtureHost.Files());

        CommandException error = await Assert.ThrowsAsync<CommandException>(() =>
            new Navigate { Up = true, Home = true }.RunAsync(context.Context, Token).AsTask());

        Assert.Equal("core.navigate-where", error.Code);
        Assert.StartsWith("Say one place to go", error.Message, StringComparison.Ordinal);
        Assert.Equal(FixtureHost.Here, context.Here);
    }

    [Fact]
    public async Task Navigate_to_a_missing_folder_fails_with_not_found()
    {
        var context = new DirectContext(FixtureHost.Files());

        CommandException error = await Assert.ThrowsAsync<CommandException>(() =>
            new Navigate { Target = new FolderPath(@"C:\src\app\gone") }.RunAsync(context.Context, Token).AsTask());

        Assert.Equal(@"There is no folder C:\src\app\gone.", error.Message);
        Assert.Equal("files.not-found", error.Code);
        Assert.Equal(FixtureHost.Here, context.Here);
    }

    [Fact]
    public async Task Navigate_to_a_file_fails_with_the_open_hint()
    {
        var context = new DirectContext(FixtureHost.Files());

        CommandException error = await Assert.ThrowsAsync<CommandException>(() =>
            new Navigate { Target = new FolderPath(@"C:\src\app\README.md") }.RunAsync(context.Context, Token).AsTask());

        Assert.Equal("files.not-a-folder", error.Code);
        Assert.Equal(@"C:\src\app\README.md is a file: `Open C:\src\app\README.md`", error.Hint);
        Assert.Empty(context.Items);
    }

    [Fact]
    public async Task A_typed_missing_or_file_target_is_not_runnable()
    {
        CommandHost host = FixtureHost.Build();
        ISession session = await FixtureHost.SessionAsync(host, cancellationToken: Token);

        Assert.NotEqual(EnterAction.Run, host.Language.Interpret("Navigate gone", session.CreateParseContext()).Enter);
        Assert.NotEqual(EnterAction.Run, host.Language.Interpret("Navigate README.md", session.CreateParseContext()).Enter);
    }
}
