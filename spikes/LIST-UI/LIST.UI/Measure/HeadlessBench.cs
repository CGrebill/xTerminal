using System.Diagnostics;
using System.Globalization;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Avalonia.VisualTree;
using XTerminal.Spikes.List.Model;
using XTerminal.Spikes.List.Ui;

namespace XTerminal.Spikes.List.Measure;

/// <summary>
/// Avalonia.Headless variant (no display, no GPU; Skia renders into memory on the CPU): block-list memory,
/// per-frame cost while appending captured text, append throughput, and the 200k table. Frames are driven by
/// hand (render timer tick, then dispatcher jobs), so the numbers are CPU costs of layout and render, not
/// keystroke-to-photon or presented frame rates.
/// </summary>
public static class HeadlessBench
{
    private const long _mb = 1024 * 1024;

    public static int Run(Args args)
    {
        var output = args.Get("out", "LIST-headless.md");
        using var session = HeadlessUnitTestSession.StartNew(typeof(HeadlessApp));
        var (markdown, values) = session.Dispatch(() => Measure(args), CancellationToken.None).GetAwaiter().GetResult();
        File.WriteAllText(output, markdown);
        File.WriteAllLines(output + ".kv", values.Select(p => $"{p.Key}={p.Value}"));
        Console.WriteLine($"Headless report written to {Path.GetFullPath(output)}");
        return 0;
    }

    private static (string Markdown, Dictionary<string, string> Values) Measure(Args args)
    {
        var blocks = args.Count("blocks", 500);
        var floodRate = args.Real("flood-mbps", 50);
        var floodSeconds = args.Real("flood-seconds", 10);
        var cap = args.Count("cap-mb", 64) * _mb;
        var tableRows = args.Count("table-rows", 200_000);
        var md = new StringBuilder();
        var kv = new Dictionary<string, string>();
        void Row(string what, string value) => md.AppendLine(CultureInfo.InvariantCulture, $"| {what} | {value} |");

        var before = Memory.Take(collectFirst: true);
        var console = new ConsoleView(0);
        var window = new Window { Width = 1280, Height = 800, Content = console, Background = Look.OpaqueSurface };
        window.Show();
        Frame();
        var empty = Memory.Take(collectFirst: true);

        md.AppendLine("| Measure | Value |");
        md.AppendLine("| --- | --- |");
        Row("Process after the headless session started (after GC)", before.ToString());
        Row("Empty Console window shown, one frame (after GC)", empty.ToString());

        var history = BlockFactory.CreateHistory(blocks);
        var dataBytes = history.Sum(b => b.DataBytes);
        var start = Stopwatch.GetTimestamp();
        foreach (var block in history)
        {
            console.Blocks.Add(block);
        }

        Frame();
        var buildMs = Stats.Ms(start, Stopwatch.GetTimestamp());
        for (var i = 0; i < 10; i++)
        {
            Frame();
        }

        var idle = Memory.Take(collectFirst: false);
        var idleGc = Memory.Take(collectFirst: true);
        var visuals = window.GetVisualDescendants().Count();
        Row(string.Create(CultureInfo.InvariantCulture, $"Add {blocks} blocks ({Stats.Mb(dataBytes)} MB of item data) → first frame"), $"{Stats.F(buildMs)} ms");
        Row("Realized block containers / visuals in the window", $"{console.RealizedBlocks} / {visuals}");
        Row($"Memory with {blocks} blocks", idle.ToString());
        Row("Same, after a full GC", idleGc.ToString());
        kv["idle500-ws"] = idle.WorkingSet.ToString(CultureInfo.InvariantCulture);
        kv["idle500-managed"] = idleGc.ManagedHeap.ToString(CultureInfo.InvariantCulture);

        // Scrolling: CPU cost of a frame that moves the list by 40 px (2,400 px/s at 60 Hz).
        var scrollCosts = new List<double>();
        var y = 0.0;
        for (var i = 0; i < 300; i++)
        {
            y += 40;
            if (y > console.Scroller.Extent.Height - console.Scroller.Viewport.Height)
            {
                y = 0;
            }

            start = Stopwatch.GetTimestamp();
            console.Scroller.Offset = new Vector(0, y);
            Frame();
            scrollCosts.Add(Stats.Ms(start, Stopwatch.GetTimestamp()));
        }

        Row("Scroll the block list 40 px per frame: CPU per frame (ms)", Stats.Summary(scrollCosts));
        kv["scroll-frame-median"] = Num(Stats.Median(scrollCosts));

        // 200k table.
        var rows = BlockFactory.CreateRows(tableRows, 11);
        start = Stopwatch.GetTimestamp();
        var table = new BigTableView(rows);
        window.Content = table;
        Frame();
        var tableMs = Stats.Ms(start, Stopwatch.GetTimestamp());
        Frame();
        var tableMemory = Memory.Take(collectFirst: true);
        var tableCosts = new List<double>();
        var scroller = table.Scroller!;
        y = 0;
        for (var i = 0; i < 300; i++)
        {
            y += 50;
            start = Stopwatch.GetTimestamp();
            scroller.Offset = new Vector(0, y);
            Frame();
            tableCosts.Add(Stats.Ms(start, Stopwatch.GetTimestamp()));
        }

        Row(string.Create(CultureInfo.InvariantCulture, $"Table of {tableRows:N0} rows → first frame"), $"{Stats.F(tableMs)} ms; realized rows {table.RealizedRows}");
        Row("Memory with the table shown (after GC; the 500 blocks are still held)", tableMemory.ToString());
        Row("Scroll the table 50 px per frame: CPU per frame (ms)", Stats.Summary(tableCosts));
        kv["table-frame-median"] = Num(Stats.Median(tableCosts));
        window.Content = console;
        Frame();

        // Flood, paced to 60 frames per second. Last, because the memory it takes is not given back promptly.
        foreach (var name in new[] { "segments", "region", "inline" })
        {
            var floodConsole = Desktop.CreateConsole(new Args(["headless", "--text", name]));
            window.Content = floodConsole;
            foreach (var block in history)
            {
                floodConsole.Blocks.Add(block);
            }

            Frame();
            var (summary, values) = Flood(floodConsole, floodRate, floodSeconds, cap, paced: true);
            Row($"Flood at {floodRate} MB/s for {floodSeconds} s, 60 frames/s; {DesktopBench.TextModeDescription(new Args(["headless", "--text", name]))}", summary);
            foreach (var (key, value) in values)
            {
                kv[$"flood-{name}-{key}"] = value;
            }

            if (name != "inline")
            {
                var (maxSummary, maxValues) = Flood(floodConsole, 100_000, 5, cap, paced: false);
                Row($"Append throughput, unpaced (the program writes as fast as it can, the UI drains and renders back to back); {name}", maxSummary);
                foreach (var (key, value) in maxValues)
                {
                    kv[$"max-{name}-{key}"] = value;
                }
            }
        }

        window.Close();
        return (md.ToString(), kv);
    }

    private static (string Summary, Dictionary<string, string> Values) Flood(ConsoleView console, double rate, double seconds, long cap, bool paced)
    {
        var frameCosts = new List<double>();
        var driver = new FloodDriver(console, rate * _mb, cap, follow: true);
        var clock = Stopwatch.StartNew();
        driver.Start();
        var frames = 0;
        while (clock.Elapsed.TotalSeconds < seconds)
        {
            if (paced)
            {
                var due = frames * (1000.0 / 60);
                while (clock.Elapsed.TotalMilliseconds < due)
                {
                    Thread.Sleep(clock.Elapsed.TotalMilliseconds < due - 2 ? 1 : 0);
                }
            }

            var start = Stopwatch.GetTimestamp();
            driver.Drain();
            Frame();
            frameCosts.Add(Stats.Ms(start, Stopwatch.GetTimestamp()));
            frames++;
        }

        var elapsed = clock.Elapsed.TotalSeconds;
        var produced = driver.Source.ProducedBytes;
        var drained = driver.DrainedBytes;
        var maxQueued = driver.Source.MaxQueuedBytes;
        var filled = driver.BlocksFilled;
        var memory = Memory.Take(collectFirst: false);
        driver.Dispose();
        var overBudget = frameCosts.Count(c => c > 1000.0 / 60);
        var summary = paced ? string.Create(
            CultureInfo.InvariantCulture,
            $"produced {produced / _mb / elapsed:F1} MB/s raw, drained {drained / _mb / elapsed:F1} MB/s stripped text; {frames / elapsed:F0} frames/s; CPU per frame (drain + layout + render) {Stats.Summary(frameCosts)} ms; frames over 16.7 ms: {overBudget}; queue high-water {Stats.Mb(maxQueued)} MB; blocks filled to the {cap / _mb} MB cap: {filled}; {memory}")
            : string.Create(
                CultureInfo.InvariantCulture,
                $"produced {produced / _mb / elapsed:F1} MB/s raw, drained {drained / _mb / elapsed:F1} MB/s stripped text; queue high-water {Stats.Mb(maxQueued)} MB (the program blocks above 256 MB); blocks filled to the {cap / _mb} MB cap: {filled}");
        var values = new Dictionary<string, string>
        {
            ["drained-mbps"] = Num(drained / _mb / elapsed),
            ["frame-median"] = Num(Stats.Median(frameCosts)),
            ["frame-p99"] = Num(Stats.P99(frameCosts)),
        };
        return (summary, values);
    }

    private static void Frame()
    {
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        Dispatcher.UIThread.RunJobs();
    }

    private static string Num(double value) => value.ToString("F2", CultureInfo.InvariantCulture);
}

/// <summary>Headless application: Fluent, dark, Skia rendering into memory.</summary>
public sealed class HeadlessApp : Application
{
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<HeadlessApp>()
        .UseSkia()
        .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false })
        .WithInterFont();

    public override void Initialize()
    {
        Styles.Add(new FluentTheme());
        RequestedThemeVariant = ThemeVariant.Dark;
    }
}
