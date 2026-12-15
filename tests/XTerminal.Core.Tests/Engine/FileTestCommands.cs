using XTerminal.Extensibility;

namespace XTerminal.Core.Tests.Engine;

/// <summary>A delete through the effects service: to the Recycle Bin, or for good with <c>Permanently</c>.</summary>
[Command("Delete", Id = "test.delete", Summary = "Deletes files and folders.", Safety = Safety.Modifies, Reversible = Reversible.WhenJournaled)]
[Example("Delete src", "Deletes src.")]
internal sealed class TestDelete : ICommand
{
    [Argument(0, Summary = "What to delete"), MustExist, Recycles] public required IReadOnlyList<FileOrFolder> Targets { get; init; }

    [Option(Summary = "Delete for good", Safety = Safety.Destructive)] public bool Permanently { get; init; }

    public async ValueTask RunAsync(CommandContext context, CancellationToken cancellationToken)
    {
        foreach (FileOrFolder target in Targets)
        {
            await context.Effects.DeleteAsync(target.Value, Permanently ? DeleteMode.Permanent : DeleteMode.RecycleBin, cancellationToken);
        }

        context.Out.Summary("Deleted.");
    }
}

/// <summary>Asks the user from inside the run.</summary>
[Command("Ask", Id = "test.ask", Summary = "Asks a question.", Safety = Safety.Modifies)]
[Example("Ask", "Asks.")]
internal sealed class Ask : ICommand
{
    public async ValueTask RunAsync(CommandContext context, CancellationToken cancellationToken)
    {
        bool yes = await context.User.ConfirmAsync(new ConfirmRequest("Go on?", "Go on"), cancellationToken);
        context.Out.Message(Severity.Info, yes ? "yes" : "no");
    }
}

/// <summary>Reports two progress lanes; with <c>Hold</c>, waits until stopped before it ends them.</summary>
[Command("Progress", Id = "test.progress", Summary = "Reports progress.")]
[Example("Progress", "Reports progress.")]
internal sealed class Progress : ICommand
{
    [Option(Summary = "Wait until stopped")] public bool Hold { get; init; }

    public async ValueTask RunAsync(CommandContext context, CancellationToken cancellationToken)
    {
        using IProgressLane copying = context.Progress.Begin("Copying", 100);
        using IProgressLane hashing = context.Progress.Begin("Hashing");
        copying.Report(40, "a.txt");
        hashing.Report(3);
        if (Hold)
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
        }
    }
}

/// <summary>Says whether it was given the undo journal.</summary>
[Command("Peek", Id = "test.peek", Summary = "Says whether it has the undo journal.")]
[Example("Peek", "Peeks.")]
internal sealed class Peek : ICommand
{
    public ValueTask RunAsync(CommandContext context, CancellationToken cancellationToken)
    {
        context.Out.Message(Severity.Info, context.Undo is null ? "no journal" : "journal");
        return ValueTask.CompletedTask;
    }
}

/// <summary>The file test commands as one module.</summary>
internal sealed class FileTestModule : IModule
{
    public ModuleInfo Info { get; } = new("filetest", "1.0");

    public void Register(IModuleBuilder builder) => builder.AddCommands(typeof(TestDelete), typeof(Ask), typeof(Progress), typeof(Peek));
}
