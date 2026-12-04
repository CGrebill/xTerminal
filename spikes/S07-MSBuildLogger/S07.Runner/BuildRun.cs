using System.Diagnostics;
using System.IO.Pipes;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace XTerminal.Spikes.S07.Runner;

/// <summary>A JSON line from the logger and when the runner received it, in ms after starting dotnet build.</summary>
internal sealed record LoggerEvent(double ReceivedMs, JsonObject Json)
{
    public string Type => (string?)Json["t"] ?? "?";
}

/// <summary>A canonical <c>file(line,col): error CODE: message [project]</c> line from the console logger.</summary>
internal sealed record ConsoleDiagnostic(string Severity, string Code, string File, int Line, int Column, string Project);

/// <summary>One <c>dotnet build</c> of the fixture, with the logger's events and the console output.</summary>
internal sealed partial class BuildRun
{
    public required string Label { get; init; }

    public int ExitCode { get; private set; }

    public double WallMs { get; private set; }

    public string Output { get; private set; } = string.Empty;

    public List<LoggerEvent> Events { get; } = [];

    public List<ConsoleDiagnostic> ConsoleDiagnostics { get; } = [];

    public bool TimedOut { get; private set; }

    public IEnumerable<LoggerEvent> Of(string type) => Events.Where(e => e.Type == type);

    public JsonObject? Init => Of("init").FirstOrDefault()?.Json;

    public JsonObject? Summary => Of("summary").FirstOrDefault()?.Json;

    /// <summary>Runs <c>dotnet build</c> with the §7.8 console arguments plus <paramref name="loggerArgs"/>.</summary>
    public static async Task<BuildRun> RunAsync(string label, string solution, string? pipeName, IEnumerable<string> loggerArgs, IEnumerable<string>? extraArgs = null)
    {
        var run = new BuildRun { Label = label };
        var start = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = Path.GetDirectoryName(solution)!,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        foreach (var arg in new[] { "build", solution, "-tl:off", "-v:m", "-nr:false", "-clp:NoSummary;ForceNoAlign;DisableConsoleColor" })
        {
            start.ArgumentList.Add(arg);
        }

        foreach (var arg in loggerArgs.Concat(extraArgs ?? []))
        {
            start.ArgumentList.Add(arg);
        }

        start.Environment["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1";
        start.Environment["DOTNET_NOLOGO"] = "1";
        start.Environment["MSBUILDDISABLENODEREUSE"] = "1";
        start.Environment.Remove("CI");

        using var cancel = new CancellationTokenSource();
        var clock = Stopwatch.StartNew();
        Task listen = Task.CompletedTask;
        NamedPipeServerStream? server = null;
        if (pipeName is not null)
        {
            server = new NamedPipeServerStream(pipeName, PipeDirection.In, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
            listen = ListenAsync(server, run, clock, cancel.Token);
        }

        using var process = Process.Start(start) ?? throw new InvalidOperationException("Could not start dotnet.");
        var stdout = process.StandardOutput.ReadToEndAsync(cancel.Token);
        var stderr = process.StandardError.ReadToEndAsync(cancel.Token);
        using (var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(5)))
        {
            try
            {
                await process.WaitForExitAsync(timeout.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                run.TimedOut = true;
                process.Kill(entireProcessTree: true);
                await process.WaitForExitAsync(CancellationToken.None).ConfigureAwait(false);
            }
        }

        run.WallMs = clock.Elapsed.TotalMilliseconds;
        run.ExitCode = process.ExitCode;
        run.Output = await stdout.ConfigureAwait(false) + await stderr.ConfigureAwait(false);

        // The logger closes the pipe in Shutdown, before MSBuild exits; give a slow reader a moment, then stop.
        await Task.WhenAny(listen, Task.Delay(2000, CancellationToken.None)).ConfigureAwait(false);
        await cancel.CancelAsync().ConfigureAwait(false);
        try
        {
            await listen.ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // The logger never connected (a failure case).
        }

        if (server is not null)
        {
            await server.DisposeAsync().ConfigureAwait(false);
        }

        foreach (var line in run.Output.Split('\n'))
        {
            var match = CanonicalLine().Match(line.TrimEnd('\r'));
            if (match.Success)
            {
                run.ConsoleDiagnostics.Add(new ConsoleDiagnostic(
                    match.Groups["sev"].Value,
                    match.Groups["code"].Value,
                    match.Groups["file"].Value.Trim(),
                    int.Parse(match.Groups["line"].Value, System.Globalization.CultureInfo.InvariantCulture),
                    int.Parse(match.Groups["col"].Value, System.Globalization.CultureInfo.InvariantCulture),
                    match.Groups["proj"].Value));
            }
        }

        return run;
    }

    private static async Task ListenAsync(NamedPipeServerStream server, BuildRun run, Stopwatch clock, CancellationToken cancellationToken)
    {
        await server.WaitForConnectionAsync(cancellationToken).ConfigureAwait(false);
        using var reader = new StreamReader(server, Encoding.UTF8, detectEncodingFromByteOrderMarks: false, leaveOpen: true);
        while (await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false) is { } line)
        {
            if (line.Length == 0)
            {
                continue;
            }

            var json = JsonNode.Parse(line)!.AsObject();
            lock (run.Events)
            {
                run.Events.Add(new LoggerEvent(clock.Elapsed.TotalMilliseconds, json));
            }
        }
    }

    [GeneratedRegex(@"^(?<file>[^:(][^(]*?)\((?<line>\d+),(?<col>\d+)(?:,\d+,\d+)?\): (?<sev>error|warning) (?<code>[A-Za-z]+\d+): .*?(?: \[(?<proj>[^\]]+)\])?$")]
    private static partial Regex CanonicalLine();
}
