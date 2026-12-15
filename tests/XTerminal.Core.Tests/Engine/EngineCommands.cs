using XTerminal.Extensibility;

namespace XTerminal.Core.Tests.Engine;

// Runnable test commands for the engine tests. Core.Tests must not reference XTerminal.Modules, so these stand in for
// the real Navigate and List; Modules.Tests tests the real ones.

/// <summary>A test Navigate on the session's serial queue.</summary>
[Command("Navigate", Id = "test.navigate", Summary = "Changes Here.", Traits = Traits.SessionState)]
[Example("Navigate src", "Makes src Here.")]
internal sealed class TestNavigate : ICommand
{
    [Argument(0, Summary = "The folder to go to"), MustExist] public FolderPath? Target { get; init; }

    [Keyword("Up", Summary = "Go to the parent folder")] public bool Up { get; init; }

    [Keyword("Back", Summary = "Go to the previous folder")] public bool Back { get; init; }

    [Keyword("Home", Summary = "Go to the home folder")] public bool Home { get; init; }

    public async ValueTask RunAsync(CommandContext context, CancellationToken cancellationToken)
    {
        ISessionMutator session = context.SessionState!;
        if (Back)
        {
            string folder = await session.BackAsync(cancellationToken) ?? throw new CommandException("There is no earlier folder.", "core.no-earlier-folder");
            context.Out.Summary("Here is now " + folder);
            return;
        }

        string target = Up ? context.Files.ParentOf(context.Session.Here)! : Home ? context.Session.Home : Target!.Value;
        if (await context.Files.GetAsync(target, cancellationToken) is not { IsFolder: true })
        {
            throw new CommandException($"There is no folder {target}.", "files.not-found");
        }

        await session.NavigateAsync(target, cancellationToken);
        context.Out.Summary("Here is now " + target);
    }
}

/// <summary>A test List.</summary>
[Command("List", Id = "test.list", Summary = "Lists a folder's contents.")]
[Example("List", "Lists Here.")]
internal sealed class TestList : ICommand
{
    [Argument(0, Summary = "The folder; Here by default"), MustExist] public FolderPath? Folder { get; init; }

    [Option(Summary = "Include hidden files")] public bool IncludeHidden { get; init; }

    public async ValueTask RunAsync(CommandContext context, CancellationToken cancellationToken)
    {
        await foreach (FileEntry entry in context.Files.ListAsync(Folder?.Value ?? context.Session.Here, new FileListOptions(IncludeHidden), cancellationToken))
        {
            context.Out.Write(entry);
        }
    }
}

/// <summary>Fails the expected way.</summary>
[Command("Refuse", Id = "test.refuse", Summary = "Fails with a command exception.")]
[Example("Refuse", "Fails.")]
internal sealed class Refuse : ICommand
{
    public ValueTask RunAsync(CommandContext context, CancellationToken cancellationToken) =>
        throw new CommandException("It can't be done.", "test.refused", "Try something else.", ["List"]);
}

/// <summary>Fails with a bug.</summary>
[Command("Crash", Id = "test.crash", Summary = "Throws an unexpected exception.")]
[Example("Crash", "Crashes.")]
internal sealed class Crash : ICommand
{
    public ValueTask RunAsync(CommandContext context, CancellationToken cancellationToken) =>
        throw new InvalidOperationException("A bug.");
}

/// <summary>Writes three items, then waits until stopped.</summary>
[Command("Wait", Id = "test.wait", Summary = "Writes three items and waits.")]
[Example("Wait", "Waits.")]
internal sealed class Wait : ICommand
{
    private static readonly string[] Items = ["a", "b", "c"];

    public async ValueTask RunAsync(CommandContext context, CancellationToken cancellationToken)
    {
        context.Out.WriteMany(Items);
        await Task.Delay(Timeout.Infinite, cancellationToken);
    }
}

/// <summary>Writes an item and two per-item errors, then finishes.</summary>
[Command("Report", Id = "test.report", Summary = "Writes items and per-item errors.")]
[Example("Report", "Reports.")]
internal sealed class Report : ICommand
{
    public ValueTask RunAsync(CommandContext context, CancellationToken cancellationToken)
    {
        context.Out.Write("ok");
        context.Out.Write(new ErrorItem("One item failed."));
        context.Out.Write(new ErrorItem("Another item failed."));
        context.Out.Summary("1 of 3 done");
        return ValueTask.CompletedTask;
    }
}

/// <summary>A reversible change: records an undo step; with <c>Hold</c>, then waits until stopped.</summary>
[Command("Change", Id = "test.change", Summary = "Records an undo step.", Safety = Safety.Modifies, Reversible = Reversible.WhenJournaled)]
[Example("Change", "Changes something.")]
internal sealed class Change : ICommand
{
    [Option(Summary = "Wait until stopped")] public bool Hold { get; init; }

    public async ValueTask RunAsync(CommandContext context, CancellationToken cancellationToken)
    {
        await context.Effects.RecordUndoAsync(new NoUndo(), cancellationToken);
        if (Hold)
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
        }
    }

    private sealed class NoUndo : IUndoAction
    {
        public string Description => "Puts it back.";

        public ValueTask<UndoCheck> CanUndoAsync(CancellationToken cancellationToken) => ValueTask.FromResult(new UndoCheck(true));

        public ValueTask UndoAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;
    }
}

/// <summary>A destructive command.</summary>
[Command("Erase", Id = "test.erase", Summary = "Erases something for good.", Safety = Safety.Destructive)]
[Example("Erase", "Erases.")]
internal sealed class Erase : ICommand
{
    public ValueTask RunAsync(CommandContext context, CancellationToken cancellationToken) => ValueTask.CompletedTask;
}

/// <summary>A user-only command.</summary>
[Command("Trust", Id = "test.trust", Summary = "Trusts something.", UserOnly = true)]
[Example("Trust", "Trusts.")]
internal sealed class TrustIt : ICommand
{
    public ValueTask RunAsync(CommandContext context, CancellationToken cancellationToken) => ValueTask.CompletedTask;
}

/// <summary>An elevated, long-running, networked command with two examples.</summary>
[Command("Fetch", Id = "test.fetch", Summary = "Fetches with admin rights.", Traits = Traits.Elevated | Traits.Network | Traits.LongRunning)]
[Example("Fetch", "Fetches.")]
[Example("Fetch Quickly", "Fetches quickly.")]
internal sealed class FetchIt : ICommand
{
    [Option(Summary = "Go quickly")] public bool Quickly { get; init; }

    public ValueTask RunAsync(CommandContext context, CancellationToken cancellationToken) => ValueTask.CompletedTask;
}

/// <summary>The engine test commands as one module.</summary>
internal sealed class EngineTestModule : IModule
{
    public ModuleInfo Info { get; } = new("test", "1.0");

    public void Register(IModuleBuilder builder) => builder.AddCommands(
        typeof(TestNavigate), typeof(TestList), typeof(Refuse), typeof(Crash), typeof(Wait), typeof(Report),
        typeof(Change), typeof(Erase), typeof(TrustIt), typeof(FetchIt));
}

/// <summary>Two modules sharing this assembly, each registering only its own types (D-089 item 6).</summary>
internal sealed class NavigationTestModule : IModule
{
    public ModuleInfo Info { get; } = new("core", "1.0");

    public void Register(IModuleBuilder builder) => builder.AddCommands(typeof(TestNavigate));
}

/// <summary>The second module of the pair.</summary>
internal sealed class ListingTestModule : IModule
{
    public ModuleInfo Info { get; } = new("files", "1.0");

    public void Register(IModuleBuilder builder) => builder.AddCommands(typeof(TestList));
}
