using XTerminal.Core.Engine;
using XTerminal.Core.Language;
using XTerminal.Extensibility;

namespace XTerminal.Core.Tests.Engine;

/// <summary>§4.3's Bind step and the registry's new descriptor fields.</summary>
public sealed class BindTests
{
    [Fact]
    public void Descriptor_reads_traits_examples_and_provenance()
    {
        CommandHost host = CommandHost.CreateBuilder().UseFileQueries(EngineHost.Files()).UseHome(EngineHost.Home)
            .AddModule(new EngineTestModule(), Provenance.Plugin).Build();

        CommandDescriptor fetch = host.Registry.Find("test.fetch")!;

        Assert.Equal(Traits.Elevated | Traits.Network | Traits.LongRunning, fetch.Traits);
        Assert.Equal(["Fetch", "Fetch Quickly"], fetch.Examples.Select(e => e.Text));
        Assert.Equal("Fetches quickly.", fetch.Examples[1].Description);
        Assert.Equal(Provenance.Plugin, fetch.Provenance);
        Assert.Equal(Traits.SessionState, host.Registry.Find("test.navigate")!.Traits);
    }

    [Fact]
    public async Task Bind_keeps_quoting_from_the_candidate()
    {
        CommandHost host = EngineHost.Build();
        ISession session = await EngineHost.SessionAsync(host);

        BoundCommand command = await EngineHost.BindAsync(host, session, "Navigate \"My Docs\"");

        Assert.Equal(@"C:\src\app\My Docs", command.Bound.Get("Target"));
        Assert.Equal("My Docs", command.Unbound.Get("Target"));
    }

    [Fact]
    public async Task Bind_resolves_relative_path_against_frozen_here()
    {
        CommandHost host = EngineHost.Build();
        ISession session = await EngineHost.SessionAsync(host);

        BoundCommand command = await EngineHost.BindAsync(host, session, "Navigate src");

        Assert.Equal(@"C:\src\app\src", command.Bound.Get("Target"));
        Assert.Equal("src", command.Unbound.Get("Target"));
        Assert.Equal(EngineHost.Here, command.Here);
        Assert.Equal("test.navigate", command.Descriptor.Id);
        Assert.Equal(Safety.ReadOnly, command.EffectiveSafety);
        Assert.Equal(@"C:\root", command.Environment["root"]);
    }

    [Theory]
    [InlineData(@"Navigate ~\x", @"Home\x", @"C:\Users\demo\x")]
    [InlineData(@"Navigate %ROOT%\x", @"C:\root\x", @"C:\root\x")]
    [InlineData(@"Navigate ..\..", @"..\..", @"C:\")]
    [InlineData(@"Navigate C:\root\x", @"C:\root\x", @"C:\root\x")]
    public async Task Bind_resolves_home_tilde_and_env(string line, string unbound, string bound)
    {
        CommandHost host = EngineHost.Build();
        ISession session = await EngineHost.SessionAsync(host);

        BoundCommand command = await EngineHost.BindAsync(host, session, line);

        Assert.Equal(unbound, command.Unbound.Get("Target"));
        Assert.Equal(bound, command.Bound.Get("Target"));
    }

    [Fact]
    public async Task Bind_creates_the_command_with_resolved_values()
    {
        CommandHost host = EngineHost.Build();
        ISession session = await EngineHost.SessionAsync(host);

        BoundCommand command = await EngineHost.BindAsync(host, session, "List src IncludeHidden");
        var list = (TestList)command.CreateInstance();

        Assert.Equal(@"C:\src\app\src", list.Folder!.Value);
        Assert.True(list.IncludeHidden);
    }

    [Fact]
    public async Task Bind_reports_last_as_not_yet_supported()
    {
        CommandHost host = EngineHost.Build();
        ISession session = await EngineHost.SessionAsync(host);
        Interpretation interpretation = await EngineHost.InterpretAsync(host, session, "List Last");

        BindResult result = host.Language.Bind(interpretation.Top!, session.CreateParseContext());

        Assert.Null(result.Command);
        Assert.Equal("NotYetSupported", Assert.Single(result.Diagnostics).Code);
        BindException refused = Assert.Throws<BindException>(() => session.Start(interpretation.Top!, "List Last", Invoker.User));
        Assert.Equal("NotYetSupported", Assert.Single(refused.Diagnostics).Code);
        Assert.Empty(session.Blocks);
    }

    [Fact]
    public void Bind_refuses_a_candidate_that_did_not_come_from_the_language()
    {
        CommandHost host = EngineHost.Build();
        var candidate = new Candidate(CandidateSource.Command, new CommandForm("test.list", [], []), "List", Safety.ReadOnly, true, [], null, null);

        BindResult result = host.Language.Bind(candidate, host.CreateSession("app", EngineHost.Here).CreateParseContext());

        Assert.False(result.Succeeded);
        Assert.Equal("NotBindable", Assert.Single(result.Diagnostics).Code);
    }

    [Fact]
    public void Two_modules_in_one_assembly_register_once()
    {
        CommandHost host = CommandHost.CreateBuilder().UseFileQueries(EngineHost.Files()).UseHome(EngineHost.Home)
            .AddModule(new NavigationTestModule(), Provenance.Core)
            .AddModule(new ListingTestModule())
            .Build();

        Assert.Equal(["test.navigate", "test.list"], host.Registry.Commands.Select(c => c.Id));
        Assert.Equal(Provenance.Core, host.Registry.Find("test.navigate")!.Provenance);
        Assert.Equal(Provenance.BuiltIn, host.Registry.Find("test.list")!.Provenance);
    }

    [Fact]
    public void A_module_id_is_added_once()
    {
        CommandHostBuilder builder = CommandHost.CreateBuilder().AddModule(new NavigationTestModule());

        Assert.Throws<InvalidOperationException>(() => builder.AddModule(new NavigationTestModule()));
    }

    [Theory]
    [InlineData("Change Preview", "NotYetSupported")]
    [InlineData("List Desktop", "NotYetSupported")]
    [InlineData("List Downloads", "NotYetSupported")]
    [InlineData("List Selection", "NotYetSupported")]
    [InlineData("List Clipboard", "NotYetSupported")]
    [InlineData("Navigate nowhere", "NotRunnable")]
    public async Task Bind_refuses(string line, string code)
    {
        CommandHost host = EngineHost.Build();
        ISession session = await EngineHost.SessionAsync(host);
        Interpretation interpretation = await EngineHost.InterpretAsync(host, session, line);

        // A preview must never run for real: Session.Start runs every line it binds.
        BindResult result = host.Language.Bind(interpretation.Top!, session.CreateParseContext());
        Assert.Null(result.Command);
        Assert.Equal(code, Assert.Single(result.Diagnostics).Code);
        Assert.Throws<BindException>(() => session.Start(interpretation.Top!, line, Invoker.User));
        Assert.Empty(session.Blocks);
        Assert.Empty(host.Journal.Entries);
    }
}
