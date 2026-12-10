using Microsoft.Build.Framework;

namespace XTerminal.Spikes.S07.Logger;

/// <summary>
/// The node half of <c>-distributedlogger:JsonLogger,S07.Logger.dll;pipe=NAME*JsonForwardingLogger,S07.Logger.dll</c>.
/// Runs in every MSBuild node and forwards only what the app needs: build, project and diagnostic events.
/// </summary>
public sealed class JsonForwardingLogger : IForwardingLogger
{
    /// <summary>Prefix of the message each node sends once, so the central logger can count the nodes.</summary>
    public const string Marker = "[S07-forwarder] ";

    private bool _markerSent;

    /// <inheritdoc />
    public IEventRedirector BuildEventRedirector { get; set; }

    /// <inheritdoc />
    public int NodeId { get; set; }

    /// <inheritdoc />
    public LoggerVerbosity Verbosity { get; set; } = LoggerVerbosity.Normal;

    /// <inheritdoc />
    public string Parameters { get; set; }

    /// <inheritdoc />
    public void Initialize(IEventSource eventSource, int nodeCount) => Initialize(eventSource);

    /// <inheritdoc />
    public void Initialize(IEventSource eventSource)
    {
        Compat.ThrowIfNull(eventSource, nameof(eventSource));

        eventSource.BuildStarted += (sender, e) => Forward(e);
        eventSource.BuildFinished += (sender, e) => Forward(e);
        eventSource.ProjectStarted += (sender, e) =>
        {
            SendMarker(e);
            Forward(e);
        };
        eventSource.ProjectFinished += (sender, e) => Forward(e);
        eventSource.WarningRaised += (sender, e) => Forward(e);
        eventSource.ErrorRaised += (sender, e) => Forward(e);
    }

    /// <inheritdoc />
    public void Shutdown()
    {
    }

    private void Forward(BuildEventArgs e) => BuildEventRedirector?.ForwardEvent(e);

    private void SendMarker(ProjectStartedEventArgs e)
    {
        if (_markerSent)
        {
            return;
        }

        _markerSent = true;
        var message = new BuildMessageEventArgs(
            Marker + "node " + NodeId + ", pid " + Compat.ProcessId(),
            helpKeyword: null,
            senderName: nameof(JsonForwardingLogger),
            MessageImportance.Low)
        {
            BuildEventContext = e.BuildEventContext,
        };
        Forward(message);
    }
}

/// <summary>A logger whose <c>Initialize</c> throws, to see what MSBuild does when a logger can't start.</summary>
public sealed class ThrowingLogger : ILogger
{
    /// <inheritdoc />
    public LoggerVerbosity Verbosity { get; set; }

    /// <inheritdoc />
    public string Parameters { get; set; }

    /// <inheritdoc />
    public void Initialize(IEventSource eventSource) => throw new LoggerException("S07 ThrowingLogger fails on purpose.");

    /// <inheritdoc />
    public void Shutdown()
    {
    }
}
