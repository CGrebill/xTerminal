namespace XTerminal.Extensibility;

/// <summary>How much a command can change (D-012, architecture §3.4).</summary>
public enum Safety
{
    /// <summary>Only reads. Runs without asking.</summary>
    ReadOnly,

    /// <summary>Changes something that can be previewed and usually undone. Asks unless the user started it.</summary>
    Modifies,

    /// <summary>Changes something that can't be undone. Always confirms.</summary>
    Destructive,
}

/// <summary>Whether a command's block offers Undo (D-050, architecture §3.4, §3.6).</summary>
public enum Reversible
{
    /// <summary>Always reversible.</summary>
    Always,

    /// <summary>Reversible when its effects were journaled, the usual case for file and git changes.</summary>
    WhenJournaled,

    /// <summary>Never reversible.</summary>
    Never,
}

/// <summary>Declares a command: its one-word name (D-070), optional kind word and stable id (D-072).</summary>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
public sealed class CommandAttribute(string word) : Attribute
{
    /// <summary>The default command word, e.g. <c>Delete</c>. Users can rename it in the Vocabulary.</summary>
    public string Word { get; } = word;

    /// <summary>The kind word, when arguments alone can't tell this command apart from others sharing the word.</summary>
    public string? Kind { get; init; }

    /// <summary>True when the kind word may be left out: only where it forces one side of a recorded tie
    /// (<c>Run program</c>, <c>Run project</c>, architecture §3.4, §4.2).</summary>
    public bool KindOptional { get; init; }

    /// <summary>The stable id, <c>&lt;module&gt;.&lt;word&gt;[-&lt;kind&gt;]</c>. Never changes once shipped.</summary>
    public required string Id { get; init; }

    /// <summary>One-line summary used by help, completion, the Docs panel and the assistant.</summary>
    public required string Summary { get; init; }

    /// <summary>The safety level (D-012).</summary>
    public Safety Safety { get; init; } = Safety.ReadOnly;

    /// <summary>Whether the block offers Undo (D-050). <see cref="Reversible.Never"/> unless declared.</summary>
    public Reversible Reversible { get; init; } = Reversible.Never;

    /// <summary>True for commands only the user may run: refused from the AI, RPC and MCP (architecture §3.4, D-074).</summary>
    public bool UserOnly { get; init; }
}
