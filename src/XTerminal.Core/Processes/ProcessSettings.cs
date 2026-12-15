namespace XTerminal.Core.Processes;

/// <summary>The defaults of the process host (§7.3, D-082, D-083) as values, so the settings registry can expose them
/// later (S12).</summary>
public sealed record ProcessSettings
{
    /// <summary>The defaults.</summary>
    public static ProcessSettings Default { get; } = new();

    /// <summary>How long output is read after the root process exits (§7.3 Completion).</summary>
    public TimeSpan Drain { get; init; } = TimeSpan.FromMilliseconds(250);

    /// <summary>How long after the first Stop the job is ended (D-082 item 2).</summary>
    public TimeSpan ForceStopAfter { get; init; } = TimeSpan.FromSeconds(3);

    /// <summary>How long the bridge has to send Ctrl+C (§7.7).</summary>
    public TimeSpan BridgeTimeout { get; init; } = TimeSpan.FromSeconds(2);

    /// <summary>Silence with an open line before "Waiting for input?" (D-083 item 4).</summary>
    public TimeSpan WaitingForInputAfter { get; init; } = TimeSpan.FromSeconds(3);

    /// <summary>Silence before the quiet hint (D-083 item 4).</summary>
    public TimeSpan QuietAfter { get; init; } = TimeSpan.FromSeconds(10);

    /// <summary>Lines per output segment (D-083 item 8).</summary>
    public int SegmentLines { get; init; } = 500;

    /// <summary>Text kept in a block, counted as UTF-8, before the rest goes to a file (§6.3).</summary>
    public long TextCapBytes { get; init; } = 64L * 1024 * 1024;

    /// <summary>Binary output kept in the cache file (§6.3).</summary>
    public long BinaryCapBytes { get; init; } = 64L * 1024 * 1024;

    /// <summary>The longest line kept; a longer one goes on as a new line (§7.3).</summary>
    public int MaxLineLength { get; init; } = 1_048_576;

    /// <summary>How old a "not on PATH" answer may get before PATH is listed again.</summary>
    public TimeSpan ProgramCacheRecheck { get; init; } = TimeSpan.FromSeconds(30);
}
