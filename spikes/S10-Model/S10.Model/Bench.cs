using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using LLama;
using LLama.Native;

namespace XTerminal.Spikes.S10.Model;

/// <summary>Options for one mode, run in its own process (a native backend can be loaded once per process).</summary>
internal sealed record ModeOptions(
    string Mode, string Backend, ModelSettings Settings, int GenTokens, int Runs, int EvalLimit, bool NoGrammarEval, bool ChatClient,
    string SectionOut, string SummaryOut);

/// <summary>The numbers the parent puts in the summary table.</summary>
internal sealed record ModeSummary
{
    public string Mode { get; init; } = "";
    public string Library { get; init; } = "";
    public string Offloaded { get; init; } = "";
    public double LoadMs { get; init; }
    public double WorkingSetAfterLoadMiB { get; init; }
    public double PrivateAfterLoadMiB { get; init; }
    public double PeakWorkingSetMiB { get; init; }
    public double DeviceBuffersMiB { get; init; }
    public double PromptTokensPerSecond { get; init; }
    public double TokensPerSecond { get; init; }
    public double ColdTtftMs { get; init; }
    public double CachedTtftMs { get; init; }
    public double CachedTotalMs { get; init; }
    public string EvalGrammar { get; init; } = "";
    public string EvalNoGrammar { get; init; } = "";
    public double QueueAloneMs { get; init; }
    public double QueueFifoMs { get; init; }
    public double QueuePreemptMs { get; init; }
}

/// <summary>Runs every measurement for one mode and writes a Markdown section and a JSON summary.</summary>
internal static class Bench
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    internal const string SpeedPrompt = "Explain how git rebase works, step by step, with a small example.";

    internal const string ChatPrompt = "Explain in detail how branches, merges and rebases work in git, and when to use each.";

    public static async Task<int> RunAsync(ModeOptions o)
    {
        var log = new LlamaLog();
        NativeLibraryConfig.All.WithCuda(false).WithVulkan(o.Backend == "vulkan").WithAutoFallback(false).WithLogCallback(log.Write);

        var md = new StringBuilder();
        var memory = new List<MemorySnapshot> { MemorySnapshot.Take("before load") };
        var mp = o.Settings.MainParams();

        var clock = Stopwatch.StartNew();
        using var weights = LLamaWeights.LoadFromFile(mp);
        var loadMs = clock.Elapsed.TotalMilliseconds;
        clock.Restart();
        var context = weights.CreateContext(mp);
        var contextMs = clock.Elapsed.TotalMilliseconds;
        memory.Add(MemorySnapshot.Take("after load (weights and context)"));

        var library = NativeApi.GetLoadedNativeLibrary(NativeLibraryName.LLama)?.Metadata;
        var libraryText = library is null ? "unknown" : $"{(library.UseVulkan ? "Vulkan" : library.UseCuda ? "CUDA" : "CPU")}, AVX level {library.AvxLevel}";
        var devices = BackendDevices();

        md.AppendLine(Inv, $"## Mode `{o.Mode}`");
        md.AppendLine();

        // A GPU mode that silently ran on the CPU would be worse than no row: stop if no GPU device is there.
        if (o.Settings.GpuLayers > 0 && devices.All(d => d.StartsWith("CPU", StringComparison.Ordinal)))
        {
            md.AppendLine(Inv, $"**Not measured:** GPU layers were requested, but ggml found no GPU device (devices: {string.Join(", ", devices)}; library: {libraryText}; offload line: {log.Offloaded() ?? "none"}). Check the graphics driver and that Vulkan works (`vulkaninfo`).");
            md.AppendLine();
            context.Dispose();
            await File.WriteAllTextAsync(o.SectionOut, md.ToString()).ConfigureAwait(false);
            return 3;
        }

        md.AppendLine("| Setting | Value |");
        md.AppendLine("| --- | --- |");
        md.AppendLine(Inv, $"| Native library loaded | {libraryText} |");
        md.AppendLine(Inv, $"| ggml devices | {string.Join("; ", devices)} |");
        md.AppendLine(Inv, $"| Devices used for the model (llama.cpp log) | {string.Join("; ", log.Devices().DefaultIfEmpty("none reported (CPU only)"))} |");
        md.AppendLine(Inv, $"| GPU layers requested | {o.Settings.GpuLayers} of {weights.NativeHandle.LayerCount} |");
        md.AppendLine(Inv, $"| Offload (llama.cpp log) | {log.Offloaded() ?? "not reported"} |");
        md.AppendLine(Inv, $"| Context | {context.ContextSize} tokens, 2 sequences, unified KV, full SWA cache, batch {context.BatchSize} |");
        md.AppendLine(Inv, $"| Threads (generation / batch) | {context.GenerationThreads} / {context.BatchThreads} |");
        md.AppendLine(Inv, $"| Load time | weights {loadMs:F0} ms, context {contextMs:F0} ms |");
        md.AppendLine();

        using var generator = new Generator(weights, context);
        var sw = Stopwatch.StartNew();

        // First request after load: includes first-use costs (Vulkan pipeline compilation, page faults).
        using (var first = generator.Start(0, Gemma4Prompt.Format(null, "Say hello."), new RequestOptions(8)).Complete())
        {
            md.AppendLine(Inv, $"First request after load (8 tokens): time to first token {first.TimeToFirstTokenMs:F0} ms, total {first.TotalMs:F0} ms.");
            md.AppendLine();
        }

        // Speed: fixed-length unconstrained generation, cold prompt each run.
        md.AppendLine("### Speed (unconstrained, end of generation blocked, cold prompt)");
        md.AppendLine();
        md.AppendLine("| Run | Prompt tokens | Prompt eval ms | Prompt tokens/s | Time to first token ms | Generated | Tokens/s |");
        md.AppendLine("| --- | --- | --- | --- | --- | --- | --- |");
        var speed = new List<(double PromptTps, double Ttft, double Tps)>();
        for (var run = 1; run <= o.Runs; run++)
        {
            generator.Clear(0);
            using var r = generator.Start(0, Gemma4Prompt.Format(null, SpeedPrompt), new RequestOptions(o.GenTokens, BlockEndOfGeneration: true)).Complete();
            var promptTps = (r.PromptTokens - r.ReusedTokens) / (r.PromptEvalMs / 1000);
            speed.Add((promptTps, r.TimeToFirstTokenMs, r.TokensPerSecond));
            md.AppendLine(Inv, $"| {run} | {r.PromptTokens} | {r.PromptEvalMs:F0} | {promptTps:F1} | {r.TimeToFirstTokenMs:F0} | {r.GeneratedTokens} | {r.TokensPerSecond:F2} |");
        }

        md.AppendLine();
        memory.Add(MemorySnapshot.Take("after speed runs"));

        // A long preamble: cold time to first token for a `?` request (nothing cached).
        var shortlistA = Catalogue.Shortlists["A"];
        var grammars = Catalogue.Shortlists.ToDictionary(kv => kv.Key, kv => Prompts.Grammar(kv.Value));
        md.AppendLine("### Per-request grammar");
        md.AppendLine();
        md.AppendLine("Built from the shortlist for each request: one alternative per shortlisted id, each with its own `args` object.");
        md.AppendLine();
        md.AppendLine("| Shortlist | Ids | Grammar size (chars) | Build ms | Accepted by llama.cpp |");
        md.AppendLine("| --- | --- | --- | --- | --- |");
        foreach (var (name, ids) in Catalogue.Shortlists)
        {
            var b = Stopwatch.StartNew();
            var g = Prompts.Grammar(ids);
            var buildMs = b.Elapsed.TotalMilliseconds;
            var error = GrammarCheck.Validate(weights, g);
            md.AppendLine(Inv, $"| {name} | {string.Join(", ", ids)} | {g.Length} | {buildMs:F2} | {(error is null ? "yes" : "no: " + Report.OneLine(error, 120))} |");
        }

        md.AppendLine();
        md.AppendLine("<details><summary>Grammar for shortlist A</summary>");
        md.AppendLine();
        md.AppendLine("```gbnf");
        md.Append(grammars["A"]);
        md.AppendLine("```");
        md.AppendLine();
        md.AppendLine("</details>");
        md.AppendLine();

        md.AppendLine("### Time to first token for a `?` request");
        md.AppendLine();
        var cold = new List<double>();
        var coldPromptTokens = 0;
        for (var run = 0; run < Math.Max(1, o.Runs); run++)
        {
            generator.Clear(1);
            using var r = generator.Start(1, Gemma4Prompt.Format(Prompts.System(shortlistA), Catalogue.Eval[7].Request),
                new RequestOptions(48, grammars["A"])).Complete();
            cold.Add(r.TimeToFirstTokenMs);
            coldPromptTokens = r.PromptTokens;
        }

        // Eval with the per-request grammar. The preamble of each shortlist stays cached on sequence 1.
        var items = Catalogue.Eval.Take(o.EvalLimit).ToList();
        var withGrammar = new List<(EvalItem Item, Request Result)>();
        foreach (var item in items)
        {
            var shortlist = Catalogue.Shortlists[item.Shortlist];
            var r = generator.Start(1, Gemma4Prompt.Format(Prompts.System(shortlist), item.Request), new RequestOptions(48, Prompts.Grammar(shortlist)));
            withGrammar.Add((item, r.Complete()));
        }

        // Cached-preamble numbers: requests whose shortlist matched the previous request's (the preamble was reused).
        var cached = withGrammar.Where(x => x.Result.ReusedTokens > x.Result.PromptTokens / 2).Select(x => x.Result).ToList();
        md.AppendLine("| Case | Requests | Prompt tokens | Evaluated tokens | Time to first token ms (median / p95) | Total ms (median) | Grammar setup ms (median) |");
        md.AppendLine("| --- | --- | --- | --- | --- | --- | --- |");
        md.AppendLine(Inv, $"| Cold: nothing cached | {cold.Count} | {coldPromptTokens} | {coldPromptTokens} | {Report.Median(cold):F0} / {Report.P95(cold):F0} | | |");
        if (cached.Count > 0)
        {
            md.AppendLine(Inv,
                $"| Cached preamble (system turn and shortlist in the KV cache) | {cached.Count} | {cached.Average(r => r.PromptTokens):F0} | {cached.Average(r => r.PromptTokens - r.ReusedTokens):F0} | {Report.Median(cached.Select(r => r.TimeToFirstTokenMs)):F0} / {Report.P95(cached.Select(r => r.TimeToFirstTokenMs)):F0} | {Report.Median(cached.Select(r => r.TotalMs)):F0} | {Report.Median(cached.Select(r => r.GrammarSetupMs)):F1} |");
        }

        md.AppendLine();
        md.AppendLine("The grammar setup time is included in the time to first token. A `?` request ends when the JSON object is complete.");
        md.AppendLine();

        // Eval without a grammar, same prompts.
        var noGrammar = new List<Request>();
        if (o.NoGrammarEval)
        {
            foreach (var item in items)
            {
                var shortlist = Catalogue.Shortlists[item.Shortlist];
                noGrammar.Add(generator.Start(1, Gemma4Prompt.Format(Prompts.System(shortlist), item.Request), new RequestOptions(64)).Complete());
            }
        }

        var (evalTable, grammarScore, noGrammarScore) = EvalTable(withGrammar, noGrammar);
        md.Append(evalTable);

        // Does the model write Gemma 4 tool calls when tools are declared in its own format?
        md.AppendLine("### Gemma 4 native tool-call format (this spike's own loop)");
        md.AppendLine();
        generator.Clear(1);
        using (var tool = generator.Start(1, NativeToolPrompt(), new RequestOptions(64, DecodeSpecial: true)).Complete())
        {
            md.AppendLine("Tools declared in the system turn with the GGUF template's `<|tool>declaration:...<tool|>` markers; special tokens shown.");
            md.AppendLine();
            md.AppendLine(Inv, $"Output ({tool.GeneratedTokens} tokens, stop: {tool.StopReason}): `{Report.OneLine(tool.Text, 300)}`");
            md.AppendLine();
            md.AppendLine(Inv, $"Contains a `<|tool_call>call:` marker: {(tool.Text.Contains("<|tool_call>call:", StringComparison.Ordinal) ? "yes" : "no")}.");
            md.AppendLine();
        }

        // Queue: a short `?` request while a long chat generation runs, on one inference thread.
        var (queueTable, alone, fifo, preempt) = Queue(generator, grammars["A"], Math.Max(o.GenTokens * 2, 16));
        md.Append(queueTable);
        memory.Add(MemorySnapshot.Take("after eval and queue"));

        foreach (var (_, r) in withGrammar)
        {
            r.Dispose();
        }

        foreach (var r in noGrammar)
        {
            r.Dispose();
        }

        // Memory, from the process and from the backend's own buffer report.
        md.AppendLine("### Memory");
        md.AppendLine();
        md.AppendLine("Working set includes the memory-mapped model file pages, so it overstates what the model alone costs.");
        md.AppendLine();
        md.AppendLine("| When | Working set MiB | Private MiB | Peak working set MiB |");
        md.AppendLine("| --- | --- | --- | --- |");
        foreach (var m in memory)
        {
            md.AppendLine(Inv, $"| {m.Label} | {m.WorkingSetMiB:F0} | {m.PrivateMiB:F0} | {m.PeakWorkingSetMiB:F0} |");
        }

        md.AppendLine();
        var buffers = log.Buffers();
        md.AppendLine("Buffers reported by llama.cpp (device, kind, MiB). VRAM is the sum of the GPU device's buffers; `CPU` and `*_Host` buffers are RAM.");
        md.AppendLine();
        md.AppendLine("| Device | Kind | MiB |");
        md.AppendLine("| --- | --- | --- |");
        foreach (var (device, kind, mib) in buffers)
        {
            md.AppendLine(Inv, $"| {device} | {kind} | {mib:F1} |");
        }

        var deviceMiB = buffers.Where(b => !b.Device.StartsWith("CPU", StringComparison.Ordinal) && !b.Device.EndsWith("_Host", StringComparison.Ordinal)).Sum(b => b.MiB);
        md.AppendLine();
        md.AppendLine(Inv, $"GPU device buffers in total: {deviceMiB:F0} MiB.");
        md.AppendLine();

        if (o.ChatClient)
        {
            md.AppendLine("### LLamaSharp `IChatClient` and tool calls");
            md.AppendLine();
            md.AppendLine(Inv, $"`executor.AsChatClient(...)` on a `StatelessExecutor`, `ChatOptions.Tools` = `search_commands`, `run_command`; request: \"{ChatClientCheck.Question}\".");
            md.AppendLine();
            md.AppendLine("| Adapter setup | Prompt the adapter built (start) | `FunctionCallContent` items | Tool names | Response text or error |");
            md.AppendLine("| --- | --- | --- | --- | --- |");
            foreach (var line in await ChatClientCheck.RunAsync(weights, o.Settings).ConfigureAwait(false))
            {
                md.AppendLine(line);
            }

            md.AppendLine();
        }

        md.AppendLine(Inv, $"Mode run time: {sw.Elapsed.TotalSeconds:F0} s.");
        md.AppendLine();
        md.AppendLine("<details><summary>llama.cpp log (info and above)</summary>");
        md.AppendLine();
        md.AppendLine("```text");
        md.AppendLine(log.Text.Replace(Path.GetDirectoryName(o.Settings.ModelPath)!, "<model folder>", StringComparison.Ordinal).TrimEnd());
        md.AppendLine("```");
        md.AppendLine();
        md.AppendLine("</details>");
        md.AppendLine();

        var after = memory.First(m => m.Label.StartsWith("after load", StringComparison.Ordinal));
        var summary = new ModeSummary
        {
            Mode = o.Mode,
            Library = libraryText,
            Offloaded = log.Offloaded() ?? "",
            LoadMs = loadMs + contextMs,
            WorkingSetAfterLoadMiB = after.WorkingSetMiB,
            PrivateAfterLoadMiB = after.PrivateMiB,
            PeakWorkingSetMiB = memory.Max(m => m.PeakWorkingSetMiB),
            DeviceBuffersMiB = deviceMiB,
            PromptTokensPerSecond = Report.Median(speed.Select(s => s.PromptTps)),
            TokensPerSecond = Report.Median(speed.Select(s => s.Tps)),
            ColdTtftMs = Report.Median(cold),
            CachedTtftMs = cached.Count > 0 ? Report.Median(cached.Select(r => r.TimeToFirstTokenMs)) : 0,
            CachedTotalMs = cached.Count > 0 ? Report.Median(cached.Select(r => r.TotalMs)) : 0,
            EvalGrammar = grammarScore,
            EvalNoGrammar = noGrammarScore,
            QueueAloneMs = alone,
            QueueFifoMs = fifo,
            QueuePreemptMs = preempt,
        };

        await File.WriteAllTextAsync(o.SectionOut, md.ToString()).ConfigureAwait(false);
        await File.WriteAllTextAsync(o.SummaryOut, JsonSerializer.Serialize(summary)).ConfigureAwait(false);
        return 0;
    }

    private static List<string> BackendDevices()
    {
        var list = new List<string>();
        var count = (int)NativeApi.ggml_backend_dev_count();
        for (var i = 0; i < count; i++)
        {
            list.Add(Marshal.PtrToStringUTF8(NativeApi.ggml_backend_dev_name(NativeApi.ggml_backend_dev_get((nuint)i))) ?? "?");
        }

        return list;
    }

    private static (string Table, string GrammarScore, string NoGrammarScore) EvalTable(List<(EvalItem Item, Request Result)> withGrammar, List<Request> noGrammar)
    {
        var md = new StringBuilder();
        md.AppendLine("### Eval: request to command id (first set)");
        md.AppendLine();
        md.AppendLine("Greedy decoding. \"Args\" means every expected argument value appears in the answer's value (case-insensitive).");
        md.AppendLine();
        md.AppendLine("| # | Request | Shortlist | Expected | With grammar | Id | Args | ms | Without grammar | Valid JSON | Id |");
        md.AppendLine("| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |");
        int idOk = 0, argsOk = 0, valid = 0, inList = 0, ngValid = 0, ngInList = 0, ngIdOk = 0;
        for (var i = 0; i < withGrammar.Count; i++)
        {
            var (item, r) = withGrammar[i];
            var shortlist = Catalogue.Shortlists[item.Shortlist];
            var parsed = Prompts.Parse(r.Text);
            var ok = parsed?.Id == item.ExpectedId;
            var argOk = ok && item.ExpectedArgs.All(e => parsed!.Value.Args.TryGetValue(e.Key, out var v) && v.Contains(e.Value, StringComparison.OrdinalIgnoreCase));
            valid += parsed is null ? 0 : 1;
            inList += parsed is not null && shortlist.Contains(parsed.Value.Id) ? 1 : 0;
            idOk += ok ? 1 : 0;
            argsOk += argOk ? 1 : 0;
            var ng = i < noGrammar.Count ? noGrammar[i] : null;
            var ngParsed = ng is null ? null : Prompts.Parse(ng.Text);
            var ngOk = ngParsed?.Id == item.ExpectedId;
            ngValid += ngParsed is null ? 0 : 1;
            ngInList += ngParsed is not null && shortlist.Contains(ngParsed.Value.Id) ? 1 : 0;
            ngIdOk += ngOk ? 1 : 0;
            md.AppendLine(Inv,
                $"| {i + 1} | {item.Request} | {item.Shortlist} | `{item.ExpectedId}` | `{Report.OneLine(r.Text, 90)}` | {Mark(ok)} | {Mark(argOk)} | {r.TotalMs:F0} | {(ng is null ? "not run" : $"`{Report.OneLine(ng.Text, 90)}`")} | {(ng is null ? "" : Mark(ngParsed is not null))} | {(ng is null ? "" : Mark(ngOk))} |");
        }

        var n = withGrammar.Count;
        var grammarScore = $"{idOk}/{n} ids, {argsOk}/{n} with args";
        var noGrammarScore = noGrammar.Count == 0 ? "not run" : $"{ngIdOk}/{n} ids";
        md.AppendLine();
        md.AppendLine("| | With grammar | Without grammar |");
        md.AppendLine("| --- | --- | --- |");
        md.AppendLine(Inv, $"| Valid JSON with an id | {valid}/{n} | {(noGrammar.Count == 0 ? "not run" : $"{ngValid}/{n}")} |");
        md.AppendLine(Inv, $"| Id in the shortlist | {inList}/{n} | {(noGrammar.Count == 0 ? "not run" : $"{ngInList}/{n}")} |");
        md.AppendLine(Inv, $"| Expected id | {idOk}/{n} | {(noGrammar.Count == 0 ? "not run" : $"{ngIdOk}/{n}")} |");
        md.AppendLine(Inv, $"| Expected id and args | {argsOk}/{n} | |");
        md.AppendLine();
        return (md.ToString(), grammarScore, noGrammarScore);
    }

    private static string Mark(bool ok) => ok ? "yes" : "**no**";

    private static string NativeToolPrompt()
    {
        static string Tool(string name, string description, string parameter, string parameterDescription) =>
            $"<|tool>declaration:{name}{{description:<|\"|>{description}<|\"|>,parameters:{{properties:{{{parameter}:{{description:<|\"|>{parameterDescription}<|\"|>,type:<|\"|>STRING<|\"|>}}}},required:[<|\"|>{parameter}<|\"|>],type:<|\"|>OBJECT<|\"|>}}}}<tool|>";

        var system = ChatClientCheck.ToolSystem
            + Tool("search_commands", "Find xTerminal commands that match what the user wants to do.", "query", "What the user wants to do")
            + Tool("run_command", "Run one xTerminal command line, after the user approves it.", "commandLine", "The command line in xTerminal's own syntax, e.g. Delete bin");
        return $"<|turn>system\n{system}<turn|>\n<|turn>user\n{ChatClientCheck.Question}<turn|>\n<|turn>model\n";
    }

    /// <summary>
    /// One inference thread, two sequences. A long chat generation runs on sequence 0; after a quarter of its tokens a
    /// short `?` request (cached preamble, grammar) arrives for sequence 1. FIFO runs it after the chat; preemption
    /// runs it at the next token boundary and then resumes the chat.
    /// </summary>
    private static (string Table, double Alone, double Fifo, double Preempt) Queue(Generator generator, string grammar, int longTokens)
    {
        var shortPrompt = Gemma4Prompt.Format(Prompts.System(Catalogue.Shortlists["A"]), Catalogue.Eval[7].Request);
        var longPrompt = Gemma4Prompt.Format(null, ChatPrompt);
        var submitAt = Math.Max(1, longTokens / 4);

        // Prime sequence 1 with the preamble, then measure the short request alone.
        using (generator.Start(1, shortPrompt, new RequestOptions(48, grammar)).Complete())
        {
        }

        using var alone = generator.Start(1, shortPrompt, new RequestOptions(48, grammar)).Complete();
        generator.Clear(0);
        using var longAlone = generator.Start(0, longPrompt, new RequestOptions(longTokens, BlockEndOfGeneration: true)).Complete();

        var rows = new List<(string Name, double Wait, double Ttft, double Total, double LongTotal)>();
        foreach (var preempt in new[] { false, true })
        {
            generator.Clear(0);
            var clock = Stopwatch.StartNew();
            using var chat = generator.Start(0, longPrompt, new RequestOptions(longTokens, BlockEndOfGeneration: true));
            Request? interactive = null;
            double submitted = 0, started = 0, firstToken = 0, finished = 0;
            while (!chat.Done || (interactive is { Done: false }))
            {
                if (interactive is null && chat.GeneratedTokens >= submitAt)
                {
                    submitted = clock.Elapsed.TotalMilliseconds;
                    interactive = generator.Start(1, shortPrompt, new RequestOptions(48, grammar));
                }

                var runInteractive = interactive is { Done: false } && (preempt || chat.Done);
                if (runInteractive)
                {
                    if (interactive!.GeneratedTokens == 0)
                    {
                        started = clock.Elapsed.TotalMilliseconds;
                    }

                    interactive.Step();
                    if (interactive.GeneratedTokens == 1 && firstToken == 0)
                    {
                        firstToken = clock.Elapsed.TotalMilliseconds;
                    }

                    if (interactive.Done)
                    {
                        finished = clock.Elapsed.TotalMilliseconds;
                    }
                }
                else
                {
                    chat.Step();
                }
            }

            rows.Add((preempt ? "Preempt at the next token boundary" : "FIFO (after the chat turn)", started - submitted, firstToken - submitted, finished - submitted, chat.TotalMs));
            interactive?.Dispose();
        }

        var md = new StringBuilder();
        md.AppendLine("### Queue: a short `?` request during a long chat generation");
        md.AppendLine();
        md.AppendLine(Inv, $"One inference thread. The chat turn generates {longTokens} tokens on sequence 0; the `?` request (\"{Catalogue.Eval[7].Request}\", grammar, preamble cached on sequence 1) arrives after {submitAt} chat tokens. Times are from its arrival.");
        md.AppendLine();
        md.AppendLine("| Policy | Wait ms | Time to first token ms | Done ms | Chat turn total ms |");
        md.AppendLine("| --- | --- | --- | --- | --- |");
        md.AppendLine(Inv, $"| `?` request alone (no chat running) | 0 | {alone.TimeToFirstTokenMs:F0} | {alone.TotalMs:F0} | |");
        md.AppendLine(Inv, $"| Chat turn alone | | | | {longAlone.TotalMs:F0} |");
        foreach (var r in rows)
        {
            md.AppendLine(Inv, $"| {r.Name} | {r.Wait:F0} | {r.Ttft:F0} | {r.Total:F0} | {r.LongTotal:F0} |");
        }

        md.AppendLine();
        return (md.ToString(), alone.TotalMs, rows[0].Total, rows[1].Total);
    }
}
