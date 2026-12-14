using System.Diagnostics;
using System.Text.Json;
using XTerminal.Spikes.S06.Host;

var mainStarted = Stopwatch.GetTimestamp();

if (args.Length == 0)
{
    Console.Error.WriteLine("Usage: S06.Host report [--variant label=path]... [--out file.md] [--note text] [--cold n] [--warm n] [--reloads n]");
    Console.Error.WriteLine("       S06.Host child cold|warm|cache|unload|errors ...   (started by report)");
    return 2;
}

if (args[0] == "report")
{
    return Report.Run(args[1..]);
}

if (args[0] != "child" || args.Length < 2)
{
    Console.Error.WriteLine($"Unknown mode '{args[0]}'.");
    return 2;
}

var result = args[1] switch
{
    "cold" => Children.Cold(mainStarted, args[2]),
    "warm" => Children.Warm(args[2], int.Parse(args[3], System.Globalization.CultureInfo.InvariantCulture)),
    "cache" => Children.Cache(mainStarted, args[2]),
    "unload" => Children.Unload(int.Parse(args[2], System.Globalization.CultureInfo.InvariantCulture)),
    "errors" => Children.Errors(),
    _ => throw new ArgumentException($"Unknown child mode '{args[1]}'."),
};
Console.WriteLine(result.ToJsonString(new JsonSerializerOptions { WriteIndented = false }));
return 0;
