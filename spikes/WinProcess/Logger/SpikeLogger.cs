using Microsoft.Build.Framework;

namespace XTerminal.Spikes.WinProcess.Logger;

/// <summary>
/// Writes one line to the file named by the logger parameters when MSBuild loads it, and one
/// when the build finishes. The harness checks the file.
/// </summary>
public sealed class SpikeLogger : ILogger
{
    private string _path = "";

    /// <inheritdoc />
    public LoggerVerbosity Verbosity { get; set; }

    /// <inheritdoc />
    public string? Parameters { get; set; }

    /// <inheritdoc />
    public void Initialize(IEventSource eventSource)
    {
        ArgumentNullException.ThrowIfNull(eventSource);
        _path = Parameters ?? "";
        Append($"loaded from {typeof(SpikeLogger).Assembly.Location}");
        eventSource.BuildFinished += (_, e) => Append($"build finished, succeeded={e.Succeeded}");
    }

    /// <inheritdoc />
    public void Shutdown()
    {
    }

    private void Append(string line)
    {
        if (_path.Length > 0)
        {
            File.AppendAllText(_path, line + Environment.NewLine);
        }
    }
}
