using XTerminal.Spikes.S12.GitStatus;

// Spike S-12: see README.md.
// Usage: S12.GitStatus [--files 10000] [--ignored 5000] [--runs 10] [--dir parent] [--out file.md] [--note text] [--keep]
var options = new Options();
for (var i = 0; i < args.Length; i++)
{
    switch (args[i])
    {
        case "--files": options.Files = int.Parse(args[++i], System.Globalization.CultureInfo.InvariantCulture); break;
        case "--ignored": options.Ignored = int.Parse(args[++i], System.Globalization.CultureInfo.InvariantCulture); break;
        case "--runs": options.Runs = int.Parse(args[++i], System.Globalization.CultureInfo.InvariantCulture); break;
        case "--dir": options.Parent = Path.GetFullPath(args[++i]); break;
        case "--out": options.Out = Path.GetFullPath(args[++i]); break;
        case "--note": options.Note = args[++i]; break;
        case "--keep": options.Keep = true; break;
        default: Console.Error.WriteLine($"Unknown option '{args[i]}'."); return 2;
    }
}

// The changed scenario writes untracked files into Module000 to Module009 (100 files a folder), and each row
// reports the first run apart from the statistics over the other runs.
if (options.Files < 1000)
{
    Console.Error.WriteLine("--files must be at least 1000 (the changed scenario uses 10 folders of 100 files).");
    return 2;
}

if (options.Runs < 2)
{
    Console.Error.WriteLine("--runs must be at least 2 (the first run is reported on its own, the statistics use the rest).");
    return 2;
}

options.Out ??= Path.Combine(Spike.FindSpikeDir(), "results", $"S12-{(OperatingSystem.IsWindows() ? "windows" : "linux")}-{DateTime.UtcNow:yyyyMMdd-HHmm}.md");
var report = await Spike.RunAsync(options).ConfigureAwait(false);
Directory.CreateDirectory(Path.GetDirectoryName(options.Out)!);
await File.WriteAllTextAsync(options.Out, report).ConfigureAwait(false);
Console.WriteLine($"[S-12] report written to {options.Out}");
return 0;
