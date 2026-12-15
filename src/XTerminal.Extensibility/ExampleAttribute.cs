namespace XTerminal.Extensibility;

/// <summary>An example line for a command, in default words (architecture §3.4, D-061, XT0107). Every command has at
/// least one. The example's expected id is the id of the class it decorates: the registry validation checks that
/// the line parses and binds to it. Preview API (D-032, AQ-34).</summary>
/// <param name="text">The line as a user types it, in default words, e.g. <c>Navigate src</c>.</param>
/// <param name="description">What the line does, one short sentence.</param>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
public sealed class ExampleAttribute(string text, string description) : Attribute
{
    /// <summary>The line as a user types it, in default words.</summary>
    public string Text { get; } = text;

    /// <summary>What the line does, one short sentence.</summary>
    public string Description { get; } = description;
}
