namespace XTerminal.Extensibility;

/// <summary>Who started a command (architecture §1.2, §3.8). The safety policy reads it. Preview API (D-032, AQ-34).</summary>
public enum Invoker
{
    /// <summary>The user typed it in a Console.</summary>
    User,

    /// <summary>The user picked it in the command palette.</summary>
    Palette,

    /// <summary>The user pressed a keybinding.</summary>
    Keybinding,

    /// <summary>The user clicked an item's or a block's action.</summary>
    Action,

    /// <summary>The user's <c>Undo</c>.</summary>
    Undo,

    /// <summary>The user's <c>Run #n</c>.</summary>
    Rerun,

    /// <summary>A live view refreshing (§6.5). Only ReadOnly commands may run.</summary>
    LiveView,

    /// <summary>The assistant.</summary>
    Ai,

    /// <summary>A control API client (§9.4).</summary>
    Rpc,

    /// <summary>An MCP client (§8.7).</summary>
    Mcp,

    /// <summary>An out-of-process extension.</summary>
    Extension,

    /// <summary>A script command running another command.</summary>
    Script,
}

/// <summary>Where a command comes from (architecture §3.4). Set by the loader, never by the command. Preview API.</summary>
public enum Provenance
{
    /// <summary>xTerminal's core commands.</summary>
    Core,

    /// <summary>Built-in modules.</summary>
    BuiltIn,

    /// <summary>An installed plugin.</summary>
    Plugin,

    /// <summary>A user's script command.</summary>
    Script,

    /// <summary>A script command the assistant wrote.</summary>
    AiScript,

    /// <summary>An out-of-process extension.</summary>
    Extension,
}

/// <summary>How a command runs (architecture §3.5). Preview API (D-032, AQ-34).</summary>
public enum RunMode
{
    /// <summary>For real.</summary>
    Run,

    /// <summary>Effects are recorded as planned changes and nothing changes.</summary>
    Preview,
}

/// <summary>Who started a run, where the command comes from, its block and its mode (architecture §3.2).
/// Preview API (D-032, AQ-34).</summary>
/// <param name="Invoker">Who started it; nested commands inherit the root invoker (§3.8).</param>
/// <param name="Provenance">Where the command comes from.</param>
/// <param name="BlockNumber">The block's number in its Console (<c>#n</c>).</param>
/// <param name="Mode">Run or Preview.</param>
public sealed record InvocationInfo(Invoker Invoker, Provenance Provenance, int BlockNumber, RunMode Mode);
