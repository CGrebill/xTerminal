using XTerminal.Core.Language;
using XTerminal.Core.Processes;
using XTerminal.Extensibility;

namespace XTerminal.Core.Engine;

/// <summary>Runs bound commands as blocks (architecture §5.2).</summary>
public interface ICommandRunner
{
    /// <summary>Creates the block and returns it at once; classification, the policy, the preview, the confirmation
    /// and the run happen on the block's task.</summary>
    /// <param name="command">The bound command.</param>
    /// <param name="session">The session the block belongs to; one made by <see cref="CommandHost.CreateSession"/>.</param>
    /// <param name="invocation">Who started it and in which mode. The runner sets the block number and the
    /// provenance, which come from the session and the registry.</param>
    /// <returns>The new block, still Pending or already further.</returns>
    IBlock Start(BoundCommand command, ISession session, InvocationInfo invocation);
}

/// <summary>The run pipeline of §5.2 (build plan 5.3): classify, ask the policy, preview, confirm with a digest
/// recheck, run, map the outcome to a state (§5.6) and seal the undo entry. Session-state commands run on the
/// session's serial queue, in the order they were started.</summary>
internal sealed class CommandRunner(ISafetyPolicy policy, ISafetyClassifier classifier, IFileQueries files, UndoJournal journal, string home,
    ITextFileCodec text, IShellOpen shell, ProcessHost processHost)
    : ICommandRunner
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

        // A line that asked for Preview never runs for real, whatever mode the caller passed: it fails closed (§3.5).
        RunMode mode = command.Preview ? RunMode.Preview : invocation.Mode;
        return Start(command, own, invocation.Invoker, mode, own.Describe(command));
    }

    internal Block Start(BoundCommand command, Session session, Invoker invoker, RunMode mode, BlockLine text)
    {
        Block block = session.AddBlock(text, command, invoker, mode);
        var invocation = new InvocationInfo(invoker, command.Descriptor.Provenance, block.Number, mode);

        // Queued now, so session-state lines keep the order they were entered in (§5.3).
        if (command.Descriptor.Traits.HasFlag(Traits.SessionState))
        {
            session.Enqueue(() => PipelineAsync(block, command, session, invocation));
        }
        else
        {
            _ = Task.Run(() => PipelineAsync(block, command, session, invocation));
        }

        return block;
    }

    private async Task PipelineAsync(Block block, BoundCommand command, Session session, InvocationInfo invocation)
    {
        string hereBefore = session.Here;
        BlockState final;
        bool ran = false;
        try
        {
            // 2. Classify: a recycle that would be permanent raises the command to Destructive (§3.4).
            if (command.Descriptor.Parameters.Any(p => p.Recycles))
            {
                command = await classifier.ClassifyAsync(command, block.Token).ConfigureAwait(false);
                block.SetSafety(command.EffectiveSafety, command.SafetyReasons);
            }

            // 3. The policy (§3.8).
            PolicyDecision decision = policy.Decide(command, invocation);
            if (decision.Verdict == PolicyVerdict.Deny)
            {
                block.Summary = decision.Reason ?? "Not allowed.";
                final = BlockState.Denied;
            }
            else if (invocation.Mode == RunMode.Preview)
            {
                // 4. Preview only: the plan is the block's content. A preview changes nothing, so it never confirms.
                block.SetState(BlockState.Running);
                BlockState outcome = await PassAsync(block, command, session, invocation, RunMode.Preview, block.Plan, permanent: false).ConfigureAwait(false);
                final = outcome is BlockState.Succeeded or BlockState.Warnings ? BlockState.Previewed : outcome;
            }
            else
            {
                BlockState? stopped = decision.Verdict == PolicyVerdict.Allow
                    ? null
                    : await ConfirmAsync(block, command, session, invocation, decision).ConfigureAwait(false);
                if (stopped is { } state)
                {
                    final = state;
                }
                else
                {
                    // 6. Run. A permanent delete is allowed only after the user confirmed a Destructive block.
                    ran = true;
                    block.SetState(BlockState.Running);
                    bool permanent = decision.Verdict != PolicyVerdict.Allow && command.EffectiveSafety == Safety.Destructive;
                    final = await PassAsync(block, command, session, invocation, RunMode.Run, plan: null, permanent).ConfigureAwait(false);
                }
            }
        }
        catch (OperationCanceledException) when (block.Token.IsCancellationRequested)
        {
            final = BlockState.Cancelled;
        }
#pragma warning disable CA1031 // A fault before the run (the classifier, a state handler) is reported in the block (§5.6).
        catch (Exception e)
#pragma warning restore CA1031
        {
            block.Append([InternalError(command, e)]);
            final = BlockState.Failed;
        }

        try
        {
            block.SetState(final);
        }
        finally
        {
            // Even when a StateChanged handler throws, Here is listed again and the block completes.
            try
            {
                if (ran)
                {
                    // The next line must read a warm cache, so Completion waits for Here's listing.
                    await session.AfterBlockAsync(hereBefore).WaitAsync(WarmTimeout).ConfigureAwait(false);
                }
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

    /// <summary>5. The inline confirmation (§3.8): a Preview pass fills the plan, the block waits for a yes, and a second
    /// pass checks the plan's digest before the run (§3.5). Returns null for yes, else the final state.</summary>
    private async Task<BlockState?> ConfirmAsync(Block block, BoundCommand command, Session session, InvocationInfo invocation, PolicyDecision decision)
    {
        BlockState first = await PassAsync(block, command, session, invocation, RunMode.Preview, block.Plan, permanent: false).ConfigureAwait(false);
        if (first is BlockState.Failed or BlockState.Cancelled)
        {
            return first;
        }

        string digest = PlanDigest.Compute(block.Plan.Slice(0, int.MaxValue));
        while (true)
        {
            BlockPrompt prompt = Question(block, command, decision);
            bool yes;
            // The state first, so whoever sees the prompt sees the block waiting.
            block.SetState(BlockState.AwaitingApproval);
            block.OpenPrompt(prompt);
            try
            {
                yes = await prompt.Answered.WaitAsync(block.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (block.Token.IsCancellationRequested)
            {
                yes = false;
            }
            finally
            {
                prompt.Answer(false);
                block.ClosePrompt(prompt);
            }

            if (!yes)
            {
                block.Summary = "Not run: you said no";
                return BlockState.Denied;
            }

            // Checked once (§3.5): the files may have changed while the prompt was open.
            var recheck = new ResultBuffer();
            BlockState again = await PassAsync(block, command, session, invocation, RunMode.Preview, recheck, permanent: false).ConfigureAwait(false);
            if (again is BlockState.Failed or BlockState.Cancelled)
            {
                return again;
            }

            string now = PlanDigest.Compute(recheck.Slice(0, int.MaxValue));
            if (string.Equals(now, digest, StringComparison.Ordinal))
            {
                return null;
            }

            digest = now;
            block.ReplacePlan(recheck);
        }
    }

    /// <summary>The confirmation's question and button: <c>Delete 2 items permanently? They can't be undone.</c></summary>
    private static BlockPrompt Question(Block block, BoundCommand command, PolicyDecision decision)
    {
        string word = block.CanonicalText.Split(' ', 2)[0];
        PlannedChange[] changes = [.. block.Plan.Slice(0, int.MaxValue).OfType<PlannedChange>()];
        if (command.EffectiveSafety != Safety.Destructive)
        {
            return new BlockPrompt(PromptKind.Confirm, $"{block.CanonicalText}? {decision.Reason}", word, "Cancel", command.EffectiveSafety);
        }

        bool permanently = changes.Any(c => c.Kind == PlannedChangeKind.Delete && c.Detail?.StartsWith("permanently", StringComparison.Ordinal) == true);
        string question = changes.Length == 0
            ? $"{block.CanonicalText}? It can't be undone."
            : $"{word} {changes.Length} {(changes.Length == 1 ? "item" : "items")}{(permanently ? " permanently" : string.Empty)}? {(changes.Length == 1 ? "It" : "They")} can't be undone.";
        return new BlockPrompt(PromptKind.Confirm, question, permanently ? word + " permanently" : word, "Cancel", Safety.Destructive);
    }

    /// <summary>One pass of the command: a Run, or a Preview into <paramref name="plan"/>. Returns its outcome (§5.6).</summary>
    private async Task<BlockState> PassAsync(Block block, BoundCommand command, Session session, InvocationInfo invocation, RunMode mode,
        ResultBuffer? plan, bool permanent)
    {
        IResultWriter writer = plan is null ? new ResultWriter(block) : new PlanWriter(block, plan);
        CommandDescriptor descriptor = command.Descriptor;
        var scope = new EffectsScope(session.Name, block.Number, command.Bound, command.Unbound, block.CanonicalText,
            descriptor.Module?.Id ?? descriptor.CommandType.Assembly.GetName().Name ?? descriptor.Id);
        var processes = new ProcessRunner(processHost, block, session.Name, command.Environment, mode, command.EffectiveSafety);
        var effects = new EffectsService(mode, journal, scope, writer, processes) { PermanentAllowed = permanent && mode == RunMode.Run };
        InvocationInfo pass = invocation with { Mode = mode };
        BlockState final;
        try
        {
            var context = new CommandContext
            {
                Session = new SessionSnapshot(session.Name, command.Here, home, command.Environment),
                Invocation = pass,
                Out = writer,
                Files = new ContentGuardFileQueries(files, descriptor.Traits.HasFlag(Traits.ReadsContent), block.CanonicalText.Split(' ', 2)[0]),
                Effects = effects,
                Text = text,
                Shell = mode == RunMode.Run ? shell : PreviewShellOpen.Instance,
                SessionState = mode == RunMode.Run && descriptor.Traits.HasFlag(Traits.SessionState) ? new Session.Mutator(session) : null,
                Progress = new ProgressReporter(block),
                User = new BlockInteraction(block, pass),
                Undo = descriptor.Provenance == Provenance.Core ? new UndoService(journal, session.Name, block.Number, mode, session.Render) : null,
                Processes = processes,
                Blocks = descriptor.Provenance == Provenance.Core ? session.ControlFor(block.Number) : null,
            };
            ICommand instance = command.CreateInstance();
            block.Token.ThrowIfCancellationRequested();
            await instance.RunAsync(context, block.Token).ConfigureAwait(false);

            // A no to ConfirmAsync cancels the block, also when the command returns without checking its token.
            final = block.Token.IsCancellationRequested ? BlockState.Cancelled
                : block.ErrorCount > 0 ? BlockState.Warnings
                : BlockState.Succeeded;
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
            block.Append([InternalError(command, e)]);
            final = BlockState.Failed;
        }

        effects.Seal(final);
        return final;
    }

    private static ErrorItem InternalError(BoundCommand command, Exception e)
    {
        CommandDescriptor descriptor = command.Descriptor;
        string module = descriptor.Module is { } info
            ? $"{info.Id} {info.Version}"
            : $"{descriptor.CommandType.Assembly.GetName().Name} {descriptor.CommandType.Assembly.GetName().Version}";
        return new ErrorItem($"Internal error in {descriptor.Id} ({module})", "internal-error", e.ToString());
    }
}
