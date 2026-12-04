using System.Diagnostics;
using System.Text;

namespace XTerminal.Spikes.S12.GitStatus;

/// <summary>Timings of one git run, in ms after the process was started.</summary>
/// <param name="FirstByteMs">First byte on stdout (with --branch, a header line).</param>
/// <param name="FirstItemMs">First complete entry record (not a # header); null when there are no entries.</param>
/// <param name="ExitMs">Process exit.</param>
/// <param name="Entries">Entry records (changed, unmerged, untracked or ignored paths).</param>
/// <param name="Bytes">Bytes on stdout.</param>
/// <param name="ExitCode">git's exit code.</param>
internal sealed record GitSample(double? FirstByteMs, double? FirstItemMs, double ExitMs, int Entries, long Bytes, int ExitCode);

/// <summary>Runs git with redirected output, as the app's process layer would (no console, no shell).</summary>
internal static class Git
{
    /// <summary>Runs git and returns its stdout as text; throws if it fails.</summary>
    public static async Task<string> RunAsync(string? workingDirectory, params string[] args)
    {
        using var process = Start(workingDirectory, args);
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync().ConfigureAwait(false);
        var output = await stdout.ConfigureAwait(false);
        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException($"git {string.Join(' ', args)} failed ({process.ExitCode}): {await stderr.ConfigureAwait(false)}");
        }

        return output;
    }

    /// <summary>Runs git and times its NUL-separated porcelain v2 output as it streams in.</summary>
    public static async Task<GitSample> TimeAsync(string workingDirectory, params string[] args)
    {
        var clock = Stopwatch.StartNew();
        using var process = Start(workingDirectory, args);
        var stderr = process.StandardError.ReadToEndAsync();
        var stream = process.StandardOutput.BaseStream;
        var buffer = new byte[64 * 1024];
        double? firstByte = null;
        double? firstItem = null;
        var entries = 0;
        long bytes = 0;
        var atRecordStart = true;
        var skipNextRecord = false;
        var inEntry = false;
        int read;
        while ((read = await stream.ReadAsync(buffer).ConfigureAwait(false)) > 0)
        {
            firstByte ??= clock.Elapsed.TotalMilliseconds;
            bytes += read;
            for (var i = 0; i < read; i++)
            {
                var b = buffer[i];
                if (atRecordStart)
                {
                    atRecordStart = false;
                    if (skipNextRecord)
                    {
                        // The original path of a rename ("2" record) is a record of its own.
                        skipNextRecord = false;
                    }
                    else if (b != (byte)'#')
                    {
                        entries++;
                        inEntry = true;
                        skipNextRecord = b == (byte)'2';
                    }
                }

                if (b == 0)
                {
                    if (inEntry)
                    {
                        firstItem ??= clock.Elapsed.TotalMilliseconds;
                        inEntry = false;
                    }

                    atRecordStart = true;
                }
            }
        }

        await process.WaitForExitAsync().ConfigureAwait(false);
        var exit = clock.Elapsed.TotalMilliseconds;
        await stderr.ConfigureAwait(false);
        return new GitSample(firstByte, firstItem, exit, entries, bytes, process.ExitCode);
    }

    private static Process Start(string? workingDirectory, string[] args)
    {
        var start = new ProcessStartInfo("git")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
        };
        if (workingDirectory is not null)
        {
            start.WorkingDirectory = workingDirectory;
        }

        foreach (var arg in args)
        {
            start.ArgumentList.Add(arg);
        }

        start.Environment["GIT_TERMINAL_PROMPT"] = "0";
        var process = Process.Start(start) ?? throw new InvalidOperationException("Could not start git.");
        process.StandardInput.Close();
        return process;
    }
}
