using XTerminal.Extensibility;

namespace XTerminal.Core.Engine;

/// <summary>What the safety policy says about a run (architecture §5.2).</summary>
public enum PolicyVerdict
{
    /// <summary>Run it.</summary>
    Allow,

    /// <summary>The user confirms inline, with a preview (§3.8).</summary>
    Confirm,

    /// <summary>The user approves, with a preview (§3.8).</summary>
    Approve,

    /// <summary>Don't run it.</summary>
    Deny,
}

/// <summary>The policy's verdict and why.</summary>
/// <param name="Verdict">The verdict.</param>
/// <param name="Reason">Why, in plain words, or null.</param>
public sealed record PolicyDecision(PolicyVerdict Verdict, string? Reason = null);

/// <summary>Decides whether a bound command may run for an invoker (architecture §3.8, §5.2).</summary>
public interface ISafetyPolicy
{
    /// <summary>Decides.</summary>
    /// <param name="command">The bound command, with its effective safety.</param>
    /// <param name="invocation">Who started it.</param>
    PolicyDecision Decide(BoundCommand command, InvocationInfo invocation);
}

/// <summary>The §3.8 policy as far as M1 goes: the user column and live views. The AI, RPC, MCP, extension and script
/// rows arrive with those invokers (M3, M5); until then they are denied. It fails closed. A Preview changes nothing, so
/// what would be confirmed is allowed as a preview; what is denied stays denied.</summary>
public sealed class SafetyPolicy : ISafetyPolicy
{
    /// <inheritdoc/>
    public PolicyDecision Decide(BoundCommand command, InvocationInfo invocation)
    {
        PolicyDecision decision = DecideRun(command, invocation);
        return invocation.Mode == RunMode.Preview && decision.Verdict is PolicyVerdict.Confirm or PolicyVerdict.Approve
            ? new(PolicyVerdict.Allow)
            : decision;
    }

    private static PolicyDecision DecideRun(BoundCommand command, InvocationInfo invocation)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(invocation);
        CommandDescriptor descriptor = command.Descriptor;
        bool user = IsUser(invocation.Invoker);
        if (descriptor.UserOnly && !user)
        {
            return new(PolicyVerdict.Deny, "Only you can run this command.");
        }

        if (user)
        {
            // Allow only the known safe values, so an unknown safety level asks rather than runs.
            bool elevated = descriptor.Traits.HasFlag(Traits.Elevated);
            if (command.EffectiveSafety is Safety.ReadOnly or Safety.Modifies && !elevated)
            {
                return new(PolicyVerdict.Allow);
            }

            return new(PolicyVerdict.Confirm, elevated ? "Commands that need administrator rights need your confirmation."
                : command.EffectiveSafety == Safety.Destructive ? "Destructive commands need your confirmation."
                : "This command needs your confirmation.");
        }

        if (invocation.Invoker == Invoker.LiveView)
        {
            return command.EffectiveSafety == Safety.ReadOnly && (descriptor.Traits & (Traits.Elevated | Traits.SessionState)) == 0
                ? new(PolicyVerdict.Allow)
                : new(PolicyVerdict.Deny, "Live views run only read-only commands.");
        }

        return new(PolicyVerdict.Deny, $"Commands started by {Starter(invocation.Invoker)} arrive in a later build.");
    }

    /// <summary>Who started a command, in plain words.</summary>
    private static string Starter(Invoker invoker) => invoker switch
    {
        Invoker.Ai => "the assistant",
        Invoker.Rpc or Invoker.Mcp => "other programs",
        Invoker.Extension => "extensions",
        Invoker.Script => "scripts",
        _ => "this source",
    };

    /// <summary>The user family of §3.8: typed, palette, keybinding, action, undo and re-run.</summary>
    /// <param name="invoker">The invoker.</param>
    public static bool IsUser(Invoker invoker) =>
        invoker is Invoker.User or Invoker.Palette or Invoker.Keybinding or Invoker.Action or Invoker.Undo or Invoker.Rerun;
}
