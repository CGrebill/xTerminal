using System.Globalization;
using XTerminal.Extensibility;

namespace XTerminal.Modules.Core;

/// <summary><c>Run</c>: runs a program captured, attached to its block (architecture §7, build plan 7.5). A bare program
/// line (<c>git status</c>) is this command's program reading, shown with the arrow (D-065).</summary>
[Command("Run", Kind = "program", KindOptional = true, Id = "core.run-program", Summary = "Runs a program and shows its output.",
    Safety = Safety.Modifies, Reversible = Reversible.Never, Traits = Traits.ExternalProcess | Traits.LongRunning)]
[Example("Run dotnet build", "Builds the project in Here with dotnet.")]
[Example("Run git status", "Shows git's status of Here.")]
[Example("Run npm install \"is-number@^7\"", "Installs a package with npm; the quotes keep the version range one argument.")]
[Example(@"Run .\build.cmd Release", "Runs the batch file build.cmd in Here.")]
public sealed class Run : ICommand
{
    /// <summary>A program word looked up on PATH, or a path to a program.</summary>
    [Argument(0, Summary = "A program word or the path to a program")]
    public required ProgramRef Program { get; init; }

    /// <summary>The program's arguments, split by the Windows rules; <c>%NAME%</c> is already expanded.</summary>
    [RawTail(Summary = "The program's arguments, split by the Windows rules")]
    public IReadOnlyList<string> Arguments { get; init; } = [];

    /// <summary>Run in a separate window. Arrives in a later build.</summary>
    [Option(Summary = "Run the program in a separate window")]
    public bool InSeparateWindow { get; init; }

    /// <inheritdoc/>
    public async ValueTask RunAsync(CommandContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (InSeparateWindow)
        {
            throw new CommandException("Running in a separate window arrives in a later build.", "core.not-yet");
        }

        // The first match is what runs. None: the run's own resolving gives the error, with the hint when Here has it.
        IReadOnlyList<string> matches = await context.Processes.FindProgramAsync(Program.Value, context.Session.Here, cancellationToken)
            .ConfigureAwait(false);
        string program = matches.Count > 0 ? matches[0] : Program.Value;
        var spec = new ProcessSpec(program, Arguments, context.Session.Here, AllowInput: true);
        ProcessExit exit = await context.Effects.RunChangingAsync(spec, null, cancellationToken).ConfigureAwait(false);
        Report(context, exit, cancellationToken);
    }

    /// <summary>The run's outcome becomes the block's (build plan 7.5).</summary>
    internal static void Report(CommandContext context, ProcessExit exit, CancellationToken cancellationToken)
    {
        string code = Code(exit.ExitCode);
        string seconds = Seconds(exit.Duration);
        switch (exit.Outcome)
        {
            case ProcessOutcome.Previewed:
                return;
            case ProcessOutcome.Succeeded:
                context.Out.Summary(exit.Label is { Length: > 0 } label
                    ? $"{label} · exit code {code} · {seconds}"
                    : $"Exit code {code} · {seconds}");
                return;
            case ProcessOutcome.Warnings:
                context.Out.Message(Severity.Warning, exit.Label is { Length: > 0 } warning ? $"{warning} (exit code {code})" : $"Exit code {code}");
                context.Out.Summary($"Exit code {code} · {seconds}");
                return;
            case ProcessOutcome.Failed:
                throw new CommandException(exit.Label is { Length: > 0 } failure ? $"Exit code {code}: {failure}" : $"Exit code {code}",
                    "core.exit-code");
            default:
                // Stopped or force-stopped: the block ends Cancelled, whatever the exit code (§7.3).
                context.Out.Summary(exit.StopSummary ?? $"Stopped after {seconds}");
                cancellationToken.ThrowIfCancellationRequested();
                throw new OperationCanceledException(exit.StopSummary);
        }
    }

    /// <summary>The exit code as the block shows it: decimal, or hex for a Windows status or exception code
    /// (<c>0xC0000005</c>). The rule of Core's <c>ExitCodes.Format</c>; modules see only Extensibility, so it is repeated here.</summary>
    internal static string Code(int exitCode) =>
        unchecked((uint)exitCode) is >= 0xC0000000 and <= 0xEFFFFFFF
            ? "0x" + unchecked((uint)exitCode).ToString("X8", CultureInfo.InvariantCulture)
            : exitCode.ToString(CultureInfo.InvariantCulture);

    private static string Seconds(TimeSpan duration) =>
        duration.TotalSeconds.ToString(duration.TotalSeconds < 10 ? "0.#" : "0", CultureInfo.InvariantCulture) + " s";
}
