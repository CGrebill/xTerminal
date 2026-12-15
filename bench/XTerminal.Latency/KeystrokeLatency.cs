using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Rendering.Composition;
using Avalonia.Threading;
using XTerminal.Core.Engine;
using XTerminal.Core.Language;
using XTerminal.Modules.Tests.Fixtures;
using XTerminal.UI;

namespace XTerminal.Latency;

/// <summary>The keystroke result. Headless: see <see cref="KeystrokeLatency.Covers"/>.</summary>
/// <param name="Measured">True when every keystroke was checked and timed.</param>
/// <param name="Reason">Why it wasn't measured, or null.</param>
/// <param name="Kind">Always <c>headless</c>: this is not keystroke-to-photon.</param>
/// <param name="Covers">What each interval covers.</param>
/// <param name="Lines">The lines typed, one character per keystroke.</param>
/// <param name="Rounds">How many times every line was typed after the warm-up round.</param>
/// <param name="InputToStripMs">From the text-input event to the strip text being set.</param>
/// <param name="InputToFrameMs">From the text-input event to the next headless frame being rendered.</param>
internal sealed record KeystrokeResult(
    bool Measured,
    string? Reason,
    string Kind,
    IReadOnlyDictionary<string, string> Covers,
    IReadOnlyList<string> Lines,
    int Rounds,
    Distribution? InputToStripMs,
    Distribution? InputToFrameMs);

/// <summary>Types lines into the Console over the fixture session (the real modules over in-memory files at
/// <c>C:\src\app</c>) under Avalonia.Headless, one character per keystroke, and times
/// each keystroke until the interpretation strip is updated and until the next frame is rendered.</summary>
internal static class KeystrokeLatency
{
    /// <summary>Lines typed: every command's examples, spellings with the arrow and a diagnostic. Nothing is run.</summary>
    public static IReadOnlyList<string> Lines { get; } =
    [
        .. FixtureHost.Build().Registry.Commands.SelectMany(c => c.Examples).Select(e => e.Text),
        "ls", "dir -a", "cd ..", "cd src", "Navigate nowhere",
    ];

    /// <summary>What the two intervals cover.</summary>
    public static IReadOnlyDictionary<string, string> Covers { get; } = new Dictionary<string, string>
    {
        ["inputToStripMs"] = "TextInput routed event raised on the focused input line (as the keyboard device raises it) -> TextBox " +
            "updates its text -> the Console interprets the line (Core Interpret) -> strip text set. Synchronous on the UI thread.",
        ["inputToFrameMs"] = "inputToStripMs, then the headless render timer driven until the next composition batch is rendered: " +
            "layout, commit and a Skia frame drawn on the CPU into the headless framebuffer. No OS input queue, GPU, swap chain, " +
            "desktop compositor or display: not keystroke-to-photon.",
    };

    /// <summary>Measures in a headless session.</summary>
    /// <param name="rounds">Rounds after the warm-up round.</param>
    public static async Task<KeystrokeResult> MeasureAsync(int rounds)
    {
        await using HeadlessUnitTestSession session = HeadlessUnitTestSession.StartNew(typeof(HeadlessApp));
        try
        {
            (List<double> toStrip, List<double> toFrame) = await session.Dispatch(() => Type(rounds), CancellationToken.None);
            return new KeystrokeResult(true, null, "headless", Covers, Lines, rounds, Distribution.Of(toStrip), Distribution.Of(toFrame));
        }
        catch (InvalidOperationException e)
        {
            return new KeystrokeResult(false, e.Message, "headless", Covers, Lines, rounds, null, null);
        }
    }

    private static readonly TimeSpan FrameTimeout = TimeSpan.FromSeconds(5);

    private static (List<double> ToStrip, List<double> ToFrame) Type(int rounds)
    {
        CommandHost host = FixtureHost.Build();
        ICommandLanguage language = host.Language;
        ISession session = host.CreateSession("app", FixtureHost.Here);
        if (!session.Ready.Wait(FrameTimeout))
        {
            throw new InvalidOperationException("The fixture session's first listing wasn't cached in time.");
        }

        string[] prefixes = [.. Lines.SelectMany(line => Enumerable.Range(1, line.Length).Select(n => line[..n])).Distinct(StringComparer.Ordinal)];
        SettleCaches(language, session, prefixes);

        var window = new MainWindow(new ConsoleView(language, session));
        window.Show();
        window.Console.FocusInput();
        Compositor compositor = ElementComposition.GetElementVisual(window)?.Compositor
            ?? throw new InvalidOperationException("The headless window has no compositor.");
        RenderFrame(compositor);
        if (window.FocusManager?.GetFocusedElement() != window.Console.InputBox)
        {
            throw new InvalidOperationException("The Console's input line doesn't have the focus.");
        }

        // What the strip must show after each prefix, worked out before timing (the check is not timed).
        ParseContext context = session.CreateParseContext();
        Dictionary<string, string> expected = prefixes
            .ToDictionary(prefix => prefix, prefix => string.Join('\n', language.Interpret(prefix, context).Strip), StringComparer.Ordinal);

        var toStrip = new List<double>();
        var toFrame = new List<double>();
        string? previousFrame = null;
        for (int round = 0; round <= rounds; round++)
        {
            bool warmup = round == 0;
            foreach (string line in Lines)
            {
                for (int i = 0; i < line.Length; i++)
                {
                    string typed = line[..(i + 1)];
                    TextBox input = window.Console.InputBox;

                    // The text-input event as the keyboard device raises it on the focused element (tunnel, then bubble).
                    // Not the KeyTextInput helper of Avalonia.Headless: it runs dispatcher jobs and a render tick before it
                    // returns, so it can't separate the strip time from the frame time.
                    var keystroke = new TextInputEventArgs { RoutedEvent = InputElement.TextInputEvent, Text = line[i].ToString(), Source = input };
                    Interpretation? before = window.Console.Current;
                    long start = Stopwatch.GetTimestamp();
                    input.RaiseEvent(keystroke);
                    long strip = Stopwatch.GetTimestamp();

                    // What the Console showed at the strip stamp, read before the frame step runs dispatcher jobs (not timed).
                    string? textAtStrip = input.Text;
                    string stripAtStrip = window.Console.StripText;
                    Interpretation? interpretedAtStrip = window.Console.Current;
                    long frameStart = Stopwatch.GetTimestamp();
                    RenderFrame(compositor);
                    long frame = Stopwatch.GetTimestamp();

                    // Guard against timing a no-op: at the strip stamp the line is the typed prefix, the Console has
                    // interpreted it anew and the strip is Core's strip for it; then a new frame was rendered.
                    if (textAtStrip != typed)
                    {
                        throw new InvalidOperationException($"The input holds '{textAtStrip}', not '{typed}': the keystroke didn't reach it.");
                    }

                    if (ReferenceEquals(interpretedAtStrip, before) || stripAtStrip != expected[typed])
                    {
                        throw new InvalidOperationException($"When the keystroke '{line[i]}' returned, the strip wasn't Core's strip for '{typed}'.");
                    }

                    if (window.Console.StripText != expected[typed])
                    {
                        throw new InvalidOperationException($"After the frame, the strip for '{typed}' isn't Core's strip for that line.");
                    }

                    string rendered = FrameHash(window);
                    if (rendered == previousFrame)
                    {
                        throw new InvalidOperationException($"No new frame was rendered after typing '{typed}'.");
                    }

                    previousFrame = rendered;
                    if (!warmup)
                    {
                        toStrip.Add(Stopwatch.GetElapsedTime(start, strip).TotalMilliseconds);
                        toFrame.Add(Stopwatch.GetElapsedTime(start, strip).TotalMilliseconds + Stopwatch.GetElapsedTime(frameStart, frame).TotalMilliseconds);
                    }
                }

                // Clear the line for the next one (not timed).
                window.Console.InputBox.Text = string.Empty;
                RenderFrame(compositor);
                previousFrame = FrameHash(window);
            }
        }

        window.Close();
        return (toStrip, toFrame);
    }

    /// <summary>Interprets every prefix until the Here cache stops learning: a probe of a folder that isn't listed yet
    /// starts its listing, and the strip would change when it lands. Afterwards every strip is stable.</summary>
    private static void SettleCaches(ICommandLanguage language, ISession session, IReadOnlyList<string> prefixes)
    {
        int changes = 0;
        void OnChanged(object? sender, EventArgs e) => Interlocked.Increment(ref changes);
        session.CachesChanged += OnChanged;
        try
        {
            for (int pass = 0; pass < 20; pass++)
            {
                int before = Volatile.Read(ref changes);
                Dictionary<string, string> first = Strips(language, session, prefixes);
                Thread.Sleep(50);
                Dictionary<string, string> second = Strips(language, session, prefixes);
                if (Volatile.Read(ref changes) == before && first.All(strip => second[strip.Key] == strip.Value))
                {
                    return;
                }
            }
        }
        finally
        {
            session.CachesChanged -= OnChanged;
        }

        throw new InvalidOperationException("The fixture session's caches didn't settle.");
    }

    private static Dictionary<string, string> Strips(ICommandLanguage language, ISession session, IReadOnlyList<string> prefixes)
    {
        ParseContext context = session.CreateParseContext();
        return prefixes.ToDictionary(prefix => prefix, prefix => string.Join('\n', language.Interpret(prefix, context).Strip), StringComparer.Ordinal);
    }

    /// <summary>Asks for a composition batch and drives the headless render timer until that batch is rendered: the
    /// layout pass, the commit and the Skia frame.</summary>
    internal static void RenderFrame(Compositor compositor)
    {
        Task rendered = compositor.RequestCompositionBatchCommitAsync().Rendered;
        long deadline = Stopwatch.GetTimestamp() + (long)(FrameTimeout.TotalSeconds * Stopwatch.Frequency);
        while (!rendered.IsCompleted)
        {
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Dispatcher.UIThread.RunJobs();
            if (Stopwatch.GetTimestamp() > deadline)
            {
                throw new InvalidOperationException($"No frame was rendered within {FrameTimeout.TotalSeconds:F0} s.");
            }
        }
    }

    /// <summary>A hash of the last rendered frame's pixels, to check that a keystroke produced a new frame.</summary>
    private static string FrameHash(TopLevel window)
    {
        using WriteableBitmap frame = window.GetLastRenderedFrame() ?? throw new InvalidOperationException("The headless window rendered no frame.");
        using ILockedFramebuffer buffer = frame.Lock();
        byte[] pixels = new byte[buffer.RowBytes * buffer.Size.Height];
        Marshal.Copy(buffer.Address, pixels, 0, pixels.Length);
        return Convert.ToHexString(SHA256.HashData(pixels));
    }
}
