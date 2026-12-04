using System.Diagnostics;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Build.Framework;

namespace XTerminal.Spikes.S07.Logger;

/// <summary>
/// The central logger: <c>-logger:JsonLogger,S07.Logger.dll;pipe=NAME</c>, or the central half of
/// <c>-distributedlogger</c>. Writes one JSON line per event of interest to the named pipe the app listens on.
/// </summary>
public sealed class JsonLogger : INodeLogger, IDisposable
{
#if NETSTANDARD2_0
    private const string _builtFor = "netstandard2.0";
#elif NET11_0
    private const string _builtFor = "net11.0";
#elif NET10_0
    private const string _builtFor = "net10.0";
#elif NET8_0
    private const string _builtFor = "net8.0";
#endif

    private readonly object _gate = new object();
    private readonly Dictionary<string, int> _eventCounts = new Dictionary<string, int>(StringComparer.Ordinal);
    private readonly HashSet<int> _nodeIds = new HashSet<int>();
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private NamedPipeClientStream _pipe;
    private StreamWriter _writer;
    private int _nodeCount = 1;

    /// <inheritdoc />
    public LoggerVerbosity Verbosity { get; set; } = LoggerVerbosity.Normal;

    /// <inheritdoc />
    public string Parameters { get; set; }

    /// <inheritdoc />
    public void Initialize(IEventSource eventSource, int nodeCount)
    {
        _nodeCount = nodeCount;
        Initialize(eventSource);
    }

    /// <inheritdoc />
    public void Initialize(IEventSource eventSource)
    {
        Compat.ThrowIfNull(eventSource, nameof(eventSource));

        var pipeName = Parameter("pipe");
        if (string.IsNullOrEmpty(pipeName))
        {
            throw new LoggerException("S07 JsonLogger needs a pipe=<name> parameter.");
        }

        try
        {
            _pipe = new NamedPipeClientStream(".", pipeName, PipeDirection.Out);
            _pipe.Connect(5000);
            _writer = new StreamWriter(_pipe, new UTF8Encoding(false)) { AutoFlush = false };
        }
        catch (Exception ex) when (ex is IOException || ex is TimeoutException || ex is UnauthorizedAccessException)
        {
            throw new LoggerException("S07 JsonLogger could not connect to pipe '" + pipeName + "': " + ex.Message);
        }

        var msbuild = typeof(ILogger).Assembly;
        Write(new Json()
            .Add("t", "init")
            .Add("loggerBuiltFor", _builtFor)
            .Add("runtime", RuntimeInformation.FrameworkDescription)
            .Add("msbuildFrameworkVersion", msbuild.GetName().Version.ToString())
            .Add("msbuildFrameworkFileVersion", FileVersionInfo.GetVersionInfo(msbuild.Location).FileVersion ?? string.Empty)
            .Add("pid", Compat.ProcessId())
            .Add("nodeCount", _nodeCount)
            .Add("parameters", Parameters ?? string.Empty), flush: true);

        eventSource.AnyEventRaised += (sender, e) => Count(e);
        eventSource.BuildStarted += (sender, e) => Write(Event("buildStarted", e), flush: true);
        eventSource.BuildFinished += (sender, e) => Write(Event("buildFinished", e).Add("succeeded", e.Succeeded), flush: true);
        eventSource.ProjectStarted += (sender, e) => Write(ProjectStarted(e), flush: true);
        eventSource.ProjectFinished += (sender, e) => Write(Event("projectFinished", e).Add("project", e.ProjectFile ?? string.Empty).Add("succeeded", e.Succeeded), flush: true);
        eventSource.WarningRaised += (sender, e) => Write(Diagnostic("warning", e, e.Code, e.File, e.LineNumber, e.ColumnNumber, e.EndLineNumber, e.EndColumnNumber, e.ProjectFile, e.Subcategory), flush: true);
        eventSource.ErrorRaised += (sender, e) => Write(Diagnostic("error", e, e.Code, e.File, e.LineNumber, e.ColumnNumber, e.EndLineNumber, e.EndColumnNumber, e.ProjectFile, e.Subcategory), flush: true);
        eventSource.MessageRaised += (sender, e) =>
        {
            // The forwarding logger's marker: which worker processes loaded it.
            if (e.Message != null && e.Message.StartsWith(JsonForwardingLogger.Marker, StringComparison.Ordinal))
            {
                Write(Event("forwarderSeen", e).Add("detail", e.Message.Substring(JsonForwardingLogger.Marker.Length)), flush: true);
            }
        };
    }

    /// <inheritdoc />
    public void Shutdown()
    {
        string counts;
        lock (_gate)
        {
            var json = new Json();
            foreach (var pair in _eventCounts)
            {
                json.Add(pair.Key, pair.Value);
            }

            counts = json.ToString();
        }

        Write(new Json()
            .Add("t", "summary")
            .Add("ms", (long)_clock.Elapsed.TotalMilliseconds)
            .AddRaw("eventCounts", counts)
            .Add("nodeIds", _nodeIds.OrderBy(n => n).Select(n => n.ToString(System.Globalization.CultureInfo.InvariantCulture))), flush: true);
        Dispose();
    }

    /// <inheritdoc />
    public void Dispose()
    {
        lock (_gate)
        {
            _writer?.Dispose();
            _pipe?.Dispose();
            _writer = null;
            _pipe = null;
        }
    }

    private static string Parameter(string parameters, string name)
    {
        foreach (var part in (parameters ?? string.Empty).Split(';'))
        {
            var index = part.IndexOf('=');
            if (index > 0 && string.Equals(part.Substring(0, index).Trim(), name, StringComparison.OrdinalIgnoreCase))
            {
                return part.Substring(index + 1).Trim();
            }
        }

        return null;
    }

    private string Parameter(string name) => Parameter(Parameters, name);

    private void Count(BuildEventArgs e)
    {
        lock (_gate)
        {
            var name = e.GetType().Name;
            _eventCounts.TryGetValue(name, out var count);
            _eventCounts[name] = count + 1;
            if (e.BuildEventContext != null && e.BuildEventContext.NodeId >= 0)
            {
                _nodeIds.Add(e.BuildEventContext.NodeId);
            }
        }
    }

    private Json Event(string type, BuildEventArgs e)
    {
        var context = e.BuildEventContext;
        return new Json()
            .Add("t", type)
            .Add("ms", (long)_clock.Elapsed.TotalMilliseconds)
            .Add("node", context?.NodeId ?? -1)
            .Add("ctx", context?.ProjectContextId ?? -1);
    }

    private Json ProjectStarted(ProjectStartedEventArgs e)
    {
        var json = Event("projectStarted", e)
            .Add("parentCtx", e.ParentProjectBuildEventContext?.ProjectContextId ?? -1)
            .Add("project", e.ProjectFile ?? string.Empty)
            .Add("targets", e.TargetNames ?? string.Empty);
        string targetFramework = null;
        if (e.GlobalProperties != null)
        {
            e.GlobalProperties.TryGetValue("TargetFramework", out targetFramework);
        }

        return json.Add("targetFramework", targetFramework ?? string.Empty);
    }

    private Json Diagnostic(string type, BuildEventArgs e, string code, string file, int line, int column, int endLine, int endColumn, string project, string subcategory) =>
        Event(type, e)
            .Add("code", code ?? string.Empty)
            .Add("file", file ?? string.Empty)
            .Add("line", line)
            .Add("column", column)
            .Add("endLine", endLine)
            .Add("endColumn", endColumn)
            .Add("project", project ?? string.Empty)
            .Add("subcategory", subcategory ?? string.Empty)
            .Add("message", e.Message ?? string.Empty);

    private void Write(Json json, bool flush)
    {
        lock (_gate)
        {
            if (_writer == null)
            {
                return;
            }

            try
            {
                _writer.Write(json.ToString());
                _writer.Write('\n');
                if (flush)
                {
                    _writer.Flush();
                }
            }
            catch (IOException)
            {
                // The app went away. Stop writing; never fail the build because of the logger.
                _writer = null;
            }
        }
    }
}
