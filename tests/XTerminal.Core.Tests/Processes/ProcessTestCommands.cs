using XTerminal.Extensibility;

namespace XTerminal.Core.Tests.Processes;

/// <summary>A Run like the core module's: the program reading of the language and the effects' run.</summary>
[Command("Run", Kind = "program", KindOptional = true, Id = "test.run-program", Summary = "Runs a program.", Safety = Safety.Modifies,
    Traits = Traits.ExternalProcess | Traits.LongRunning)]
[Example("Run git status", "Runs git.")]
internal sealed class TestRunProgram : ICommand
{
    [Argument(0, Summary = "The program")] public required ProgramRef Program { get; init; }

    [RawTail(Summary = "Its arguments")] public IReadOnlyList<string> Arguments { get; init; } = [];

    public async ValueTask RunAsync(CommandContext context, CancellationToken cancellationToken)
    {
        ProcessExit exit = await context.Effects.RunChangingAsync(new ProcessSpec(Program.Value, Arguments, context.Session.Here, AllowInput: true),
            null, cancellationToken);
        if (exit.Outcome is ProcessOutcome.Stopped or ProcessOutcome.ForceStopped)
        {
            context.Out.Summary(exit.StopSummary!);
            cancellationToken.ThrowIfCancellationRequested();
        }

        context.Out.Summary($"exit {exit.ExitCode}");
    }
}

/// <summary>A ReadOnly command that starts a program and reads its output.</summary>
[Command("Read", Id = "test.read-program", Summary = "Reads a program's output.")]
[Example("Read git", "Reads git.")]
internal sealed class TestReadProgram : ICommand
{
    [Argument(0, Summary = "The program")] public required ProgramRef Program { get; init; }

    public async ValueTask RunAsync(CommandContext context, CancellationToken cancellationToken)
    {
        await using IRunningProcess process = context.Processes.StartCaptured(new ProcessSpec(Program.Value, ["--version"], context.Session.Here),
            cancellationToken);
        await foreach (OutputChunk chunk in process.Output.WithCancellation(cancellationToken))
        {
            if (chunk.Kind == OutputChunkKind.Line)
            {
                context.Out.Write("read: " + chunk.Text);
            }
        }

        await process.Exited;
    }
}

/// <summary>A Modifies command that starts a program captured, as a plugin might: in a preview it must not start it.</summary>
[Command("Tap", Id = "test.tap-program", Summary = "Starts a program captured from a changing command.", Safety = Safety.Modifies)]
[Example("Tap git", "Taps git.")]
internal sealed class TestTapProgram : ICommand
{
    [Argument(0, Summary = "The program")] public required ProgramRef Program { get; init; }

    public async ValueTask RunAsync(CommandContext context, CancellationToken cancellationToken)
    {
        await using IRunningProcess process = context.Processes.StartCaptured(new ProcessSpec(Program.Value, [], context.Session.Here),
            cancellationToken);
        await process.Exited;
    }
}

/// <summary>The process test commands, with the engine's Wait, Erase and Navigate.</summary>
internal sealed class ProcessTestModule : IModule
{
    public ModuleInfo Info { get; } = new("test", "1.0");

    public void Register(IModuleBuilder builder) => builder.AddCommands(
        typeof(TestRunProgram), typeof(TestReadProgram), typeof(TestTapProgram), typeof(Engine.Wait), typeof(Engine.Erase), typeof(Engine.TestNavigate));
}
