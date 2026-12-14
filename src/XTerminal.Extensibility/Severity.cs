namespace XTerminal.Extensibility;

/// <summary>How serious a message is: <c>IResultWriter.Message</c>, message items and language diagnostics
/// (architecture §3.2, D-078).</summary>
public enum Severity
{
    /// <summary>A note or hint.</summary>
    Info,

    /// <summary>Something that probably isn't what was meant.</summary>
    Warning,

    /// <summary>It can't go on as written.</summary>
    Error,
}
