namespace XTerminal.Extensibility;

/// <summary>The Console's blocks, for <c>Stop</c> (§5.5, §7.6). Set on <see cref="CommandContext.Blocks"/> only for
/// commands of <see cref="Provenance.Core"/> (§2.3 rule 1). Preview API (D-032, AQ-34).</summary>
public interface IBlockControl
{
    /// <summary>The blocks Stop can act on, newest first: running, waiting for input or approval, stopping, or ended
    /// with processes still running. Never the calling block, and never a Stop block.</summary>
    IReadOnlyList<StoppableBlock> Stoppable { get; }

    /// <summary>What <c>Stop #n</c> would do to block n.</summary>
    /// <param name="blockNumber">The block's number.</param>
    /// <returns>The block, with <see cref="StopAction.None"/> when it can't be stopped; null when the Console has no
    /// block n.</returns>
    StoppableBlock? Find(int blockNumber);

    /// <summary>One press of Stop on block n. Completes when the block has ended or its lingering processes are gone.</summary>
    /// <param name="blockNumber">The block's number.</param>
    /// <param name="cancellationToken">Stops waiting; the press stays.</param>
    /// <returns>What was done.</returns>
    ValueTask<StopResult> StopAsync(int blockNumber, CancellationToken cancellationToken);
}

/// <summary>What one press of Stop does to a block (§7.3 ladder).</summary>
public enum StopAction
{
    /// <summary>Closes the program's input and sends Ctrl+C; an in-process command's token is cancelled.</summary>
    Interrupt,

    /// <summary>Ends the program and everything it started.</summary>
    ForceStop,

    /// <summary>Answers No to the block's question.</summary>
    Deny,

    /// <summary>Cancels a block that hasn't started.</summary>
    Cancel,

    /// <summary>Ends the processes still running after the block ended.</summary>
    EndLingering,

    /// <summary>Nothing: the block has ended.</summary>
    None,
}

/// <summary>A block Stop can act on.</summary>
/// <param name="BlockNumber">Its number.</param>
/// <param name="Text">Its command in the user's words.</param>
/// <param name="NextAction">What one press of Stop does.</param>
/// <param name="LingeringProcesses">How many of its processes are still running after it ended.</param>
public sealed record StoppableBlock(int BlockNumber, string Text, StopAction NextAction, int LingeringProcesses);

/// <summary>What a press of Stop did.</summary>
/// <param name="BlockNumber">The block's number.</param>
/// <param name="Text">Its command in the user's words.</param>
/// <param name="Action">What the press did.</param>
/// <param name="Summary">How it ended, in words (<c>Stopped by Ctrl+C after 0.1 s</c>).</param>
public sealed record StopResult(int BlockNumber, string Text, StopAction Action, string Summary);
