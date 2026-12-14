using System.Diagnostics;
using System.Globalization;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;
using XTerminal.Spikes.List.Model;
using XTerminal.Spikes.List.Ui;

namespace XTerminal.Spikes.List.Measure;

/// <summary>
/// One bench configuration in a real window, run unattended: transparency check, 500 blocks (build, memory,
/// virtualization), keystroke latency idle and with the backdrop-blur panel, scrolling, the 50 MB/s flood with
/// keystrokes, and the 200k-row table. Returns a Markdown section and key=value pairs for the summary.
/// </summary>
public static class DesktopBench
{
    private const long _mb = 1024 * 1024;

    public static async Task<(string Markdown, Dictionary<string, string> Values)> RunAsync(Window window, ConsoleView console, Args args)
    {
        var label = args.Get("label", "bench");
        var blocks = args.Count("blocks", 500);
        var keys = args.Count("keys", 1000);
        var interval = args.Real("key-interval", 25);
        var floodRate = args.Real("flood-mbps", 50);
        var cap = args.Count("cap-mb", 64) * _mb;
        var tableRows = args.Count("table-rows", 200_000);
        var scrollSeconds = args.Real("scroll-seconds", 6);
        var md = new StringBuilder();
        var kv = new Dictionary<string, string>();
        void Line(string text) => md.AppendLine(text);
        void Row(string what, string value) => md.AppendLine(CultureInfo.InvariantCulture, $"| {what} | {value} |");

        await FrameClock.Rendered(window);
        md.AppendLine(CultureInfo.InvariantCulture, $"### {label}");
        Line("");
        Line("| Setting | Value |");
        Line("| --- | --- |");
        var composition = args.Get("composition", OperatingSystem.IsWindows() ? "lowlatency" : "default");
        Row("Composition mode requested", (composition == "default" ? "default (Avalonia's own order, with fallback)" : $"{composition} (no fallback)") + (OperatingSystem.IsWindows() ? "" : "; Win32 option, ignored on this OS"));
        Row("Window mode", args.Get("window", "opaque"));
        Row("Flooded block text", TextModeDescription(args));
        Row("Window size", $"{window.Bounds.Width:F0} × {window.Bounds.Height:F0} DIP, render scaling {window.RenderScaling:F2}");
        Line("");

        // Transparency: what each hint resolves to in this composition mode.
        var wanted = window.TransparencyLevelHint;
        var levels = new List<string>();
        foreach (var level in new[] { WindowTransparencyLevel.Transparent, WindowTransparencyLevel.Blur, WindowTransparencyLevel.AcrylicBlur, WindowTransparencyLevel.Mica })
        {
            window.TransparencyLevelHint = [level];
            await FrameClock.Settle(window, 5);
            levels.Add($"{level} → {window.ActualTransparencyLevel}");
        }

        window.TransparencyLevelHint = wanted;
        await FrameClock.Settle(window, 5);
        md.AppendLine(CultureInfo.InvariantCulture, $"Transparency hints (requested → actual): {string.Join("; ", levels)}. Running with: **{window.ActualTransparencyLevel}**.");
        Line("");
        kv["actual-transparency"] = window.ActualTransparencyLevel.ToString();

        // 500 blocks.
        var history = BlockFactory.CreateHistory(blocks);
        var dataBytes = history.Sum(b => b.DataBytes);
        var start = Stopwatch.GetTimestamp();
        foreach (var block in history)
        {
            console.Blocks.Add(block);
        }

        await FrameClock.Rendered(window);
        var buildMs = Stats.Ms(start, Stopwatch.GetTimestamp());
        await Task.Delay(2000);
        var idle = Memory.Take(collectFirst: false);
        var idleGc = Memory.Take(collectFirst: true);
        var visuals = window.GetVisualDescendants().Count();
        md.AppendLine(CultureInfo.InvariantCulture, $"**Block list.** {blocks} blocks ({BlockFactory.MixDescription}); {Stats.Mb(dataBytes)} MB of item data.");
        Line("");
        Line("| Measure | Value |");
        Line("| --- | --- |");
        Row("Add 500 blocks → first frame rendered", $"{Stats.F(buildMs)} ms");
        Row("Realized block containers / visuals in the window", $"{console.RealizedBlocks} / {visuals}");
        Row("Memory with 500 blocks, idle 2 s", idle.ToString());
        Row("Same, after a full GC", idleGc.ToString());
        kv["idle500-ws"] = idle.WorkingSet.ToString(CultureInfo.InvariantCulture);
        kv["idle500-private"] = idle.PrivateBytes.ToString(CultureInfo.InvariantCulture);

        // Keystrokes.
        var handle = window.TryGetPlatformHandle()?.Handle ?? 0;
        var inject = args.Get("inject", "auto");
        IKeyInjector injector = OperatingSystem.IsWindows() && handle != 0 && inject != "dispatcher"
            ? new SendInputInjector(handle)
            : new DispatcherInjector(console.Input);
        window.Activate();
        console.Input.Focus();
        await FrameClock.Settle(window, 5);
        for (var wait = 0; wait < 30 && !injector.CanInject(); wait++)
        {
            window.Activate();
            await Task.Delay(100);
        }

        var fellBack = !injector.CanInject();
        if (fellBack)
        {
            injector = new DispatcherInjector(console.Input);
        }

        var probe = new KeystrokeProbe(console.Input, window);
        var focus = new List<string>();
        await EnsureFocus(window, console, focus, "warm-up");
        await probe.RunAsync(injector, 50, interval);
        await EnsureFocus(window, console, focus, "idle");
        var keysIdle = await probe.RunAsync(injector, keys, interval);
        console.Overlay.IsVisible = true;
        await FrameClock.Settle(window, 5);
        await EnsureFocus(window, console, focus, "blur panel");
        var keysOverlay = await probe.RunAsync(injector, Math.Max(100, keys / 2), interval);
        console.Overlay.IsVisible = false;
        Row("Keystroke → render, idle (ms)", KeySummary(keysIdle));
        Row("Keystroke → render, backdrop-blur panel shown (ms)", KeySummary(keysOverlay));
        kv["key-idle-median"] = Num(Stats.Median(keysIdle.ToRender));
        kv["key-idle-p99"] = Num(Stats.P99(keysIdle.ToRender));
        kv["key-overlay-median"] = Num(Stats.Median(keysOverlay.ToRender));

        // Scrolling the block list.
        var scroll = await ScrollAsync(window, console.Scroller, scrollSeconds, 2400);
        Row("Scroll block list at 2,400 px/s, UI frame ticks", Stats.Frames(scroll.TickIntervals, scrollSeconds));
        Row("Same, rendered frames", Stats.Frames(scroll.RenderIntervals, scrollSeconds));
        kv["scroll-fps"] = Num(scroll.RenderIntervals.Count / scrollSeconds);
        kv["scroll-p99"] = Num(Stats.P99(scroll.RenderIntervals));
        Line("");

        // The 200k-row table.
        var rows = BlockFactory.CreateRows(tableRows, 11);
        var saved = window.Content;
        start = Stopwatch.GetTimestamp();
        var table = new BigTableView(rows);
        window.Content = table;
        await FrameClock.Rendered(window);
        var tableMs = Stats.Ms(start, Stopwatch.GetTimestamp());
        await Task.Delay(1000);
        var tableMemory = Memory.Take(collectFirst: true);
        var tableScroll = await ScrollAsync(window, table.Scroller!, scrollSeconds, 3000);
        md.AppendLine(CultureInfo.InvariantCulture, $"**Table.** {tableRows:N0} rows in a stock ListBox (VirtualizingStackPanel, recycled rows of five TextBlocks).");
        Line("");
        Line("| Measure | Value |");
        Line("| --- | --- |");
        Row("Show the table → first frame rendered", $"{Stats.F(tableMs)} ms");
        Row("Realized rows", table.RealizedRows.ToString(CultureInfo.InvariantCulture));
        Row("Memory with the table shown (after GC; the 500 blocks are still held)", tableMemory.ToString());
        Row("Scroll at 3,000 px/s, UI frame ticks", Stats.Frames(tableScroll.TickIntervals, scrollSeconds));
        Row("Same, rendered frames", Stats.Frames(tableScroll.RenderIntervals, scrollSeconds));
        kv["table-fps"] = Num(tableScroll.RenderIntervals.Count / scrollSeconds);
        kv["table-p99"] = Num(Stats.P99(tableScroll.RenderIntervals));
        window.Content = saved;
        console.Input.Focus();
        await FrameClock.Settle(window, 5);
        Line("");

        // Control for the flood: the same per-frame loop (follow mode scrolling every frame), no text.
        console.Scroller.ScrollToEnd();
        var controlClock = new FrameClock(window);
        controlClock.Start(_ => console.Scroller.ScrollToEnd());
        await EnsureFocus(window, console, focus, "frame loop");
        var keysLoop = await probe.RunAsync(injector, Math.Max(100, keys / 2), interval);
        controlClock.Stop();
        await FrameClock.Settle(window, 3);

        // The flood.
        var gcBefore = (GC.CollectionCount(0), GC.CollectionCount(1), GC.CollectionCount(2), GC.GetTotalPauseDuration());
        var flood = new FloodDriver(console, floodRate * _mb, cap, follow: true);
        var floodClock = new FrameClock(window);
        var floodStart = Stopwatch.GetTimestamp();
        flood.Start();
        floodClock.Start(_ => flood.Drain());
        await Task.Delay(500);
        await EnsureFocus(window, console, focus, "flood");
        var keysFlood = await probe.RunAsync(injector, keys, interval);
        floodClock.Stop();
        var floodSeconds = Stats.Ms(floodStart, Stopwatch.GetTimestamp()) / 1000;
        var peak = Memory.Take(collectFirst: false);
        var produced = flood.Source.ProducedBytes;
        var drained = flood.DrainedBytes;
        var maxQueued = flood.Source.MaxQueuedBytes;
        var filled = flood.BlocksFilled;
        flood.Dispose();
        var gcAfter = (GC.CollectionCount(0), GC.CollectionCount(1), GC.CollectionCount(2), GC.GetTotalPauseDuration());
        md.AppendLine(CultureInfo.InvariantCulture, $"**Flood.** Target {floodRate} MB/s of raw program output for {floodSeconds:F1} s while {keys} keystrokes are typed (one every {interval} ms); per-block cap {cap / _mb} MB, then the block is dropped and a new one starts.");
        Line("");
        Line("| Measure | Value |");
        Line("| --- | --- |");
        Row("Keystroke → render during the flood (ms)", KeySummary(keysFlood));
        Row("Keystroke → TextInput handler during the flood (ms)", Stats.Summary(keysFlood.ToHandler));
        Row("Control: keystroke → render with a frame callback every frame and no text (ms)", KeySummary(keysLoop));
        Row("Raw bytes produced / stripped text drained into blocks", string.Create(CultureInfo.InvariantCulture, $"{produced / _mb / floodSeconds:F1} MB/s / {drained / _mb / floodSeconds:F1} MB/s"));
        Row("Queue high-water mark (not yet drained)", $"{Stats.Mb(maxQueued)} MB");
        Row("Blocks filled to the cap", filled.ToString(CultureInfo.InvariantCulture));
        Row("Drain per frame (ms)", Stats.Summary(flood.DrainMs));
        Row("UI frame ticks", Stats.Frames(floodClock.TickIntervals, floodSeconds));
        Row("Rendered frames", Stats.Frames(floodClock.RenderIntervals, floodSeconds));
        Row("Longest UI frame gap", $"{Stats.F(floodClock.TickIntervals.DefaultIfEmpty().Max())} ms");
        Row("GCs gen0/gen1/gen2; total GC pause", $"{gcAfter.Item1 - gcBefore.Item1}/{gcAfter.Item2 - gcBefore.Item2}/{gcAfter.Item3 - gcBefore.Item3}; {(gcAfter.Item4 - gcBefore.Item4).TotalMilliseconds:F0} ms");
        Row("Memory at the end of the flood", peak.ToString());
        kv["key-flood-median"] = Num(Stats.Median(keysFlood.ToRender));
        kv["key-flood-p99"] = Num(Stats.P99(keysFlood.ToRender));
        kv["key-loop-median"] = Num(Stats.Median(keysLoop.ToRender));
        kv["flood-drained-mbps"] = Num(drained / _mb / floodSeconds);
        kv["flood-longest-gap"] = Num(floodClock.TickIntervals.DefaultIfEmpty().Max());
        Line("");

        md.AppendLine(CultureInfo.InvariantCulture, $"Keystrokes sent with: {injector.Name}{(fellBack ? " (SendInput was not used: the window never came to the foreground)" : "")}. Input box focused before each keystroke run: {string.Join(", ", focus)}.");
        Line("");
        return (md.ToString(), kv);
    }

    /// <summary>SendInput goes to the focused control, so check (and restore) focus before each keystroke run.</summary>
    private static async Task EnsureFocus(Window window, ConsoleView console, List<string> log, string run)
    {
        if (console.Input.IsFocused)
        {
            log.Add($"{run} yes");
            return;
        }

        window.Activate();
        console.Input.Focus();
        await FrameClock.Settle(window, 3);
        log.Add($"{run} {(console.Input.IsFocused ? "after refocus" : "NO")}");
    }

    public static string TextModeDescription(Args args) => args.Get("text", "segments") switch
    {
        "region" => $"region: a {args.Count("region-lines", 30)}-line scroll region inside the block, pinned to the newest line",
        "inline" => "inline: one list item as tall as all its lines; the Console scrolls it",
        _ => $"segments: inline, split into list items of {args.Count("segment-lines", 500)} lines",
    };

    private static string KeySummary(KeystrokeResult result)
    {
        var text = Stats.Summary(result.ToRender);
        if (result.Skipped > 0 || result.NoRender > 0)
        {
            text += string.Create(CultureInfo.InvariantCulture, $"; not sent (window not in front): {result.Skipped}; no render within 2 s: {result.NoRender}");
        }

        return text;
    }

    private static async Task<FrameClock> ScrollAsync(TopLevel top, ScrollViewer scroller, double seconds, double pixelsPerSecond)
    {
        var clock = new FrameClock(top);
        var y = 0.0;
        scroller.Offset = new Vector(0, 0);
        await FrameClock.Settle(top, 3);
        clock.Start(dt =>
        {
            y += pixelsPerSecond * dt;
            var max = scroller.Extent.Height - scroller.Viewport.Height;
            if (y > max)
            {
                y = 0;
            }

            scroller.Offset = new Vector(0, y);
        });
        await Task.Delay(TimeSpan.FromSeconds(seconds));
        clock.Stop();
        return clock;
    }

    private static string Num(double value) => value.ToString("F2", CultureInfo.InvariantCulture);
}
