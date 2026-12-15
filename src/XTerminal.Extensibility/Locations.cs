namespace XTerminal.Extensibility;

/// <summary>An item that names a file or a folder (architecture §3.10, §6.2): its type's default action takes the path.
/// Preview API (D-032, AQ-34).</summary>
public interface IHasPath
{
    /// <summary>The absolute Windows path.</summary>
    string Path { get; }
}

/// <summary>An item that points at a place in a file (architecture §3.10, AQ-86). From S7 the Editor opens there.
/// Preview API (D-032, AQ-34).</summary>
public interface IHasLocation : IHasPath
{
    /// <summary>The line, counted from 1.</summary>
    int Line { get; }

    /// <summary>The column, counted from 1, or null for the whole line.</summary>
    int? Column { get; }
}
