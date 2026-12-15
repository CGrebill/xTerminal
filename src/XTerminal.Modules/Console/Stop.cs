using System.Globalization;
using XTerminal.Extensibility;

namespace XTerminal.Modules.Console;

/// <summary><c>Stop</c>: one press of Stop on block <c>#n</c>, or on every block that can be stopped (build plan 7.5,
/// D-082). It never guesses: bare <c>Stop</c> names the blocks. A Stop block never stops itself or another Stop block.</summary>
[Command("Stop", Id = "console.stop", Summary = "Stops a running block.", Safety = Safety.Modifies, Reversible = Reversible.Never)]
[Example("Stop All", "Stops every running block.")]
[Example("Stop #1", "Stops block 1: closes its input and sends Ctrl+C; a second Stop ends it.")]
public sealed class StopBlock : ICommand
{
    private const int _named = 3;

    /// <summary>The block to stop.</summary>
    [Argument(0, Summary = "The block to stop")]
    public BlockRef? Block { get; init; }

    /// <summary>Stop every block that can be stopped.</summary>
    [Keyword("All", Summary = "Stop every running block")]
    public bool All { get; init; }

    /// <inheritdoc/>
    public async ValueTask RunAsync(CommandContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        IBlockControl blocks = context.Blocks
            ?? throw new InvalidOperationException("Stop needs the Console's blocks; only core commands get them.");

        if (Block is { } target && !All)
        {
            await StopOneAsync(context, blocks, Number(target), cancellationToken).ConfigureAwait(false);
            return;
        }

        IReadOnlyList<StoppableBlock> stoppable = blocks.Stoppable;
        if (stoppable.Count == 0)
        {
            context.Out.Message(Severity.Info, "Nothing is running");
            context.Out.Summary("Nothing is running");
            return;
        }

        if (!All)
        {
            string named = string.Join(", ", stoppable.Take(_named).Select(b => $"`Stop {Ref(b.BlockNumber)}` ({b.Text})"));
            throw new CommandException($"Stop needs a block: {named} or `Stop All`", "console.stop-which", null,
                [.. stoppable.Take(_named).Select(b => "Stop " + Ref(b.BlockNumber)), "Stop All"]);
        }

        if (context.Invocation.Mode == RunMode.Preview)
        {
            foreach (StoppableBlock block in stoppable)
            {
                Plan(context, block);
            }

            context.Out.Summary(string.Create(CultureInfo.InvariantCulture, $"Would stop {stoppable.Count} {(stoppable.Count == 1 ? "block" : "blocks")}"));
            return;
        }

        StopResult[] results = await Task.WhenAll(stoppable.Select(b => blocks.StopAsync(b.BlockNumber, cancellationToken).AsTask()))
            .ConfigureAwait(false);
        foreach (StopResult result in results)
        {
            context.Out.Message(Severity.Info, $"{Ref(result.BlockNumber)} {result.Text}: {result.Summary}");
        }

        context.Out.Summary(string.Create(CultureInfo.InvariantCulture, $"Stopped {results.Length} {(results.Length == 1 ? "block" : "blocks")}"));
    }

    private static async Task StopOneAsync(CommandContext context, IBlockControl blocks, int number, CancellationToken cancellationToken)
    {
        StoppableBlock block = blocks.Find(number)
            ?? throw new CommandException($"There's no block {Ref(number)}", "console.no-block");
        if (block.NextAction == StopAction.None)
        {
            throw new CommandException($"{Ref(number)} isn't running", "console.not-running");
        }

        if (context.Invocation.Mode == RunMode.Preview)
        {
            Plan(context, block);
            context.Out.Summary($"Would stop {Ref(number)} {block.Text}");
            return;
        }

        StopResult result = await blocks.StopAsync(number, cancellationToken).ConfigureAwait(false);
        context.Out.Summary($"Stopped {Ref(number)} {result.Text}: {result.Summary}");
    }

    private static void Plan(CommandContext context, StoppableBlock block) =>
        context.Out.Write(new PlannedChange(PlannedChangeKind.Stop, $"{Ref(block.BlockNumber)} {block.Text}", Describe(block)));

    /// <summary>What one press does, in words.</summary>
    private static string Describe(StoppableBlock block) => block.NextAction switch
    {
        StopAction.Interrupt => "Ctrl+C, then force-stop after 3 s",
        StopAction.ForceStop => "force-stop",
        StopAction.EndLingering => block.LingeringProcesses == 1
            ? "end 1 background process"
            : string.Create(CultureInfo.InvariantCulture, $"end {block.LingeringProcesses} background processes"),
        StopAction.Deny => "answer No",
        StopAction.Cancel => "cancel",
        _ => "nothing",
    };

    /// <summary>The number of <c>#n</c>. A range (<c>#1-#2</c>) or another Console's block (<c>Logs#1</c>) binds, but Stop
    /// takes one block of this Console.</summary>
    private static int Number(BlockRef block) =>
        block.Value.StartsWith('#') && int.TryParse(block.Value.AsSpan(1), NumberStyles.None, CultureInfo.InvariantCulture, out int number)
            ? number
            : throw new CommandException($"Stop takes one block of this Console, not {block.Value}: `Stop #14` or `Stop All`", "console.no-block");

    private static string Ref(int number) => "#" + number.ToString(CultureInfo.InvariantCulture);
}
