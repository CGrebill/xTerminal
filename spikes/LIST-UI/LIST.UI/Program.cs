using XTerminal.Spikes.List.Measure;

namespace XTerminal.Spikes.List;

/// <summary>Spike LIST (S-18) and the GPU/latency parts of S-08 (roadmap M0). Throwaway code.</summary>
public static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        var options = new Args(args);
        switch (options.Command)
        {
            case "report":
                return Report.Run(options);
            case "headless":
                return HeadlessBench.Run(options);
            case "bench":
            case "startup":
            case "show":
                return Desktop.Run(options);
            default:
                Console.Error.WriteLine("""
                    Usage: LIST.UI [report|bench|startup|show|headless] [options]
                      report    run everything (startup runs, one bench process per configuration, headless) and write --out <file.md>
                      bench     one configuration in a real window: --composition <mode> --window opaque|acrylic|mica --text segments|region|inline
                      startup   start, report time to first rendered frame with the input focused, then idle memory, and exit
                      show      open the window with the block list to look at (F1 window mode, F2 backdrop blur, F3 flood, F4 200k table)
                      headless  Avalonia.Headless measurements (memory with the block list, append throughput); no GPU, no display
                    See README.md for every option.
                    """);
                return 2;
        }
    }
}
