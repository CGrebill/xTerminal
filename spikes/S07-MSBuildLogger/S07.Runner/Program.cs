using System.Text;
using XTerminal.Spikes.S07.Runner;

// Spike S-07: see README.md. Usage: S07.Runner [--out file.md] [--note text] [--spike-dir path] [--inherit-env]
// The report is written to --out (default results/S07-<os>-<date>.md) and to stdout; progress goes to stderr.
// Exit codes: 0 the report was written (whatever the builds did; the fixture's Broken project fails on purpose),
// 1 the harness failed (the logger didn't build, no SDK 10 or later, an exception), 2 bad arguments.
Console.OutputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
string? outPath = null;
string? note = null;
string? spikeDir = null;
for (var i = 0; i < args.Length; i++)
{
    switch (args[i])
    {
        case "--out" when i + 1 < args.Length: outPath = Path.GetFullPath(args[++i]); break;
        case "--note" when i + 1 < args.Length: note = args[++i]; break;
        case "--spike-dir" when i + 1 < args.Length: spikeDir = Path.GetFullPath(args[++i]); break;

        // Diagnostic only: children inherit the runner's MSBuild variables, which reproduces the SDK-leak fault.
        case "--inherit-env": CleanEnvironment.Enabled = false; break;
        default: Console.Error.WriteLine($"Unknown option or missing value: '{args[i]}'."); return 2;
    }
}

var work = Path.Combine(Path.GetTempPath(), "xt-s07-" + Guid.NewGuid().ToString("N")[..8]);
try
{
    spikeDir ??= Spike.FindSpikeDir();
    outPath ??= Path.Combine(spikeDir, "results", $"S07-{(OperatingSystem.IsWindows() ? "windows" : "linux")}-{DateTime.UtcNow:yyyyMMdd-HHmm}.md");
    Directory.CreateDirectory(work);
    var report = await Spike.RunAsync(spikeDir, work, note).ConfigureAwait(false);
    Directory.CreateDirectory(Path.GetDirectoryName(outPath)!);
    await File.WriteAllTextAsync(outPath, report).ConfigureAwait(false);
    Console.Error.WriteLine($"[S-07] report written to {outPath}");
    Console.Out.Write(report);
    return 0;
}
#pragma warning disable CA1031 // Any failure of the harness itself becomes exit code 1 with its message.
catch (Exception ex)
#pragma warning restore CA1031
{
    Console.Error.WriteLine($"[S-07] harness failure: {ex}");
    return 1;
}
finally
{
    try
    {
        if (Directory.Exists(work))
        {
            Directory.Delete(work, recursive: true);
        }
    }
    catch (IOException)
    {
        Console.Error.WriteLine($"[S-07] could not delete {work}");
    }
}
