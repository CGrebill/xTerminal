using XTerminal.Spikes.S07.Runner;

// Spike S-07: see README.md. Usage: S07.Runner [--out file.md] [--note text] [--spike-dir path]
string? outPath = null;
string? note = null;
string? spikeDir = null;
for (var i = 0; i < args.Length; i++)
{
    switch (args[i])
    {
        case "--out": outPath = Path.GetFullPath(args[++i]); break;
        case "--note": note = args[++i]; break;
        case "--spike-dir": spikeDir = Path.GetFullPath(args[++i]); break;
        default: Console.Error.WriteLine($"Unknown option '{args[i]}'."); return 2;
    }
}

spikeDir ??= Spike.FindSpikeDir();
outPath ??= Path.Combine(spikeDir, "results", $"S07-{(OperatingSystem.IsWindows() ? "windows" : "linux")}-{DateTime.UtcNow:yyyyMMdd-HHmm}.md");
var work = Path.Combine(Path.GetTempPath(), "xt-s07-" + Guid.NewGuid().ToString("N")[..8]);
Directory.CreateDirectory(work);
try
{
    var report = await Spike.RunAsync(spikeDir, work, note).ConfigureAwait(false);
    Directory.CreateDirectory(Path.GetDirectoryName(outPath)!);
    await File.WriteAllTextAsync(outPath, report).ConfigureAwait(false);
    Console.WriteLine($"[S-07] report written to {outPath}");
    return 0;
}
finally
{
    try
    {
        Directory.Delete(work, recursive: true);
    }
    catch (IOException)
    {
        Console.WriteLine($"[S-07] could not delete {work}");
    }
}
