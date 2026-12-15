namespace XTerminal.Extensibility;

/// <summary>The semantic role of a role-marked parameter (architecture §3.3, §4.1). Command authors pick a
/// role; the role words that mark it are language-level and can be renamed in the Vocabulary.</summary>
public enum Role
{
    /// <summary>Goal: <c>To</c>, <c>Into</c>.</summary>
    Goal,

    /// <summary>Source: <c>From</c>.</summary>
    Source,

    /// <summary>Position: <c>In</c>, <c>At</c>.</summary>
    Position,

    /// <summary>Instrument: <c>With</c>, <c>Using</c>.</summary>
    Instrument,

    /// <summary>Alias or format: <c>As</c>.</summary>
    Format,
}

/// <summary>A positional argument (architecture §3.3). Argument 0 is the subject.</summary>
/// <param name="position">Zero-based position among the command's positional arguments.</param>
[AttributeUsage(AttributeTargets.Property, AllowMultiple = false, Inherited = true)]
public sealed class ArgumentAttribute(int position) : Attribute
{
    /// <summary>Zero-based position among the command's positional arguments.</summary>
    public int Position { get; } = position;

    /// <summary>One-line summary for help, completion and the assistant.</summary>
    public string? Summary { get; init; }
}

/// <summary>A role-marked parameter: <c>To C:\Backups</c>, <c>ToHere</c>, <c>In src</c> (architecture §3.3, §4.1).
/// It may also carry <see cref="ArgumentAttribute"/>, so the value can be given by position too.</summary>
/// <param name="role">The role whose words mark the value.</param>
[AttributeUsage(AttributeTargets.Property, AllowMultiple = false, Inherited = true)]
public sealed class RoleAttribute(Role role) : Attribute
{
    /// <summary>The role whose words mark the value.</summary>
    public Role Role { get; } = role;

    /// <summary>One-line summary for help, completion and the assistant.</summary>
    public string? Summary { get; init; }
}

/// <summary>An option word, named after the property (architecture §3.3): a <see cref="bool"/> is a flag
/// (<c>Overwrite</c>); any other type takes the next token as its value (<c>Depth 3</c>).</summary>
[AttributeUsage(AttributeTargets.Property, AllowMultiple = false, Inherited = true)]
public sealed class OptionAttribute : Attribute
{
    /// <summary>One-line summary for help, completion and the assistant.</summary>
    public string? Summary { get; init; }

    /// <summary>The command's safety when this option is set. It can only raise the declared level
    /// (<c>Delete Permanently</c> is Destructive, architecture §3.4). Spellings may never set an option
    /// that raises safety to <see cref="Safety.Destructive"/> (§4.5).</summary>
    public Safety Safety { get; init; } = Safety.ReadOnly;
}

/// <summary>A per-command keyword on a <see cref="bool"/> property: a closed word that beats values
/// (<c>Navigate Up</c>, <c>Test Failed</c>, architecture §4.1). A keyword may accept two words.</summary>
/// <param name="words">The keyword's words, the default first.</param>
[AttributeUsage(AttributeTargets.Property, AllowMultiple = false, Inherited = true)]
public sealed class KeywordAttribute(params string[] words) : Attribute
{
    /// <summary>The keyword's words, the default first.</summary>
    public IReadOnlyList<string> Words { get; } = words;

    /// <summary>One-line summary for help, completion and the assistant.</summary>
    public string? Summary { get; init; }
}

/// <summary>Marks the argument list of <c>Run &lt;program&gt;</c>: the rest of the line, split by the Windows
/// argv rules (architecture §4.1 <c>program_form</c>). The property is an <c>IReadOnlyList&lt;string&gt;</c>.</summary>
[AttributeUsage(AttributeTargets.Property, AllowMultiple = false, Inherited = true)]
public sealed class RawTailAttribute : Attribute
{
    /// <summary>One-line summary for help, completion and the assistant.</summary>
    public string? Summary { get; init; }
}

/// <summary>The value must name something that exists (architecture §3.3 Validation). A definite "no" from
/// the existence caches makes the line not runnable; unknown existence passes and is checked at run time.</summary>
[AttributeUsage(AttributeTargets.Property, AllowMultiple = false, Inherited = true)]
public sealed class MustExistAttribute : Attribute
{
}

/// <summary>Marks a path parameter whose files and folders the command deletes to the Recycle Bin (architecture §3.4,
/// §3.6). The safety classifier raises the command to Destructive when one of them can't be recycled, so the user
/// confirms a delete that would be permanent.</summary>
[AttributeUsage(AttributeTargets.Property, AllowMultiple = false, Inherited = true)]
public sealed class RecyclesAttribute : Attribute
{
}
