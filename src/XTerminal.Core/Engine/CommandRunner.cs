using XTerminal.Core.Language;
using XTerminal.Extensibility;

namespace XTerminal.Core.Engine;

/// <summary>Runs bound commands as blocks (architecture §5.2).</summary>
public interface ICommandRunner
{
    /// <summary>Creates the block, asks the policy and runs the command off the caller's thread.</summary>
    /// <param name="command">The bound command.</param>
    /// <param name="session">The session the block belongs to; one made by <see cref="CommandHost.CreateSession"/>.</param>
    /// <param name="invocation">Who started it and in which mode. The runner sets the block number and the
    /// provenance, which come from the session and the registry.</param>
    /// <returns>The new block, still Pending or already further.</returns>
    IBlock Start(BoundCommand command, ISession session, InvocationInfo invocation);
}

/// <summary>The run pipeline of §5.2 as far as M1 slice 1 goes: policy, the serial queue for session-state commands,
/// the outcome-to-state mapping of §5.6, and the undo seal. Preview runs, prompts and approvals arrive later.</summary>
internal sealed class CommandRunner(ISafetyPolicy policy, IFileQueries files, UndoJournal journal, string home) : ICommandRunner
{
    /// <summary>How long a finished block waits for Here's listing before it completes anyway (a slow drive).</summary>
    internal static TimeSpan WarmTimeout { get; set; } = TimeSpan.FromSeconds(2);

    public IBlock Start(BoundCommand command, ISession session, InvocationInfo invocation)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(invocation);
        if (session is not Session own)
        {
            throw new ArgumentException("The session must come from CommandHost.CreateSession.", nameof(session));
        }

        return Start(command, own, invocation.Invoker, invocation.Mode, own.Describe(command));
    }

    internal Block Start(BoundCommand command, Session session, Invoker invoker, RunMode mode, BlockText text)
    {
        Block block = session.AddBlock(text, command, invoker);
        var invocation = new InvocationInfo(invoker, command.Descriptor.Provenance, block.Number, mode);
        PolicyDecision decision = policy.Decide(command, invocation);
        if (decision.Verdict != PolicyVerdict.Allow)
        {
            // Confirmation and approval need the prompt service, which arrives with file changes.
            block.Summary = decision.Verdict == PolicyVerdict.Deny
                ? decision.Reason ?? "Not allowed."
                : "Confirmation arrives in a later build.";
            try
            {
                block.SetState(BlockState.Denied);
            }
            finally
            {
                // A throwing StateChanged handler must not leave the block incomplete.
                block.Complete();
            }

            return block;
        }

        if (command.Descriptor.Traits.HasFlag(Traits.SessionState))
        {
            session.Enqueue(() => RunAsync(block, command, session, invocation));
        }
        else
        {
            _ = Task.Run(() => RunAsync(block, command, session, invocation));
        }

        return block;
    }

    private async Task RunAsync(Block block, BoundCommand command, Session session, InvocationInfo invocation)
    {
        string hereBefore = session.Here;
        var effects = new EffectsService(invocation.Mode, journal, session.Name, block.Number, command.Bound);
        BlockState final;
        try
        {
            block.SetState(BlockState.Running);
            var context = new CommandContext
            {
                Session = new SessionSnapshot(session.Name, command.Here, home, command.Environment),
                Invocation = invocation,
                Out = new ResultWriter(block),
                Files = files,
                Effects = effects,
                SessionState = command.Descriptor.Traits.HasFlag(Traits.SessionState) ? new Session.Mutator(session) : null,
            };
            ICommand instance = command.CreateInstance();
            block.Token.ThrowIfCancellationRequested();
            await instance.RunAsync(context, block.Token).ConfigureAwait(false);
            final = block.ErrorCount > 0 ? BlockState.Warnings : BlockState.Succeeded;
        }
        catch (CommandException e)
        {
            block.Append([new ErrorItem(e.Message, e.Code, e.Hint, e.Suggestions)]);
            final = BlockState.Failed;
        }
        catch (OperationCanceledException) when (block.Token.IsCancellationRequested)
        {
            final = BlockState.Cancelled;
        }
#pragma warning disable CA1031 // Any other fault is an internal error of the command, reported in its block (§5.6).
        catch (Exception e)
#pragma warning restore CA1031
        {
            CommandDescriptor descriptor = command.Descriptor;
            string module = descriptor.Module is { } info
                ? $"{info.Id} {info.Version}"
                : $"{descriptor.CommandType.Assembly.GetName().Name} {descriptor.CommandType.Assembly.GetName().Version}";
            block.Append([new ErrorItem($"Internal error in {descriptor.Id} ({module})", "internal-error", e.ToString())]);
            final = BlockState.Failed;
        }

        try
        {
            effects.Seal();
            block.SetState(final);
        }
        finally
        {
            // Even when a StateChanged handler throws, Here is listed again and the block completes.
            try
            {
                // The next line must read a warm cache, so Completion waits for Here's listing.
                await session.AfterBlockAsync(hereBefore).WaitAsync(WarmTimeout).ConfigureAwait(false);
            }
            catch (TimeoutException)
            {
                // A slow drive: the block completes anyway, and the strip fills in when the listing lands.
            }
            finally
            {
                block.Complete();
            }
        }
    }
}
