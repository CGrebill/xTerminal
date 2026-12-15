namespace XTerminal.Extensibility;

/// <summary>Reports a command's progress (architecture §3.9). The block shows each lane; a UI coalesces updates to its
/// frame. Preview API (D-032, AQ-34).</summary>
public interface IProgressReporter
{
    /// <summary>Starts a lane: one bar with a label and counts.</summary>
    /// <param name="label">What is going on, e.g. <c>Copying</c>.</param>
    /// <param name="total">The total amount, e.g. bytes, or null when it isn't known.</param>
    /// <returns>The lane. Dispose it to end it.</returns>
    IProgressLane Begin(string label, long? total = null);
}

/// <summary>One progress lane (architecture §3.9). Disposing it ends it. Preview API (D-032, AQ-34).</summary>
public interface IProgressLane : IDisposable
{
    /// <summary>Reports how much is done.</summary>
    /// <param name="done">The amount done so far, in the unit of the total.</param>
    /// <param name="detail">What is being worked on, e.g. a file name, or null.</param>
    void Report(long done, string? detail = null);
}
