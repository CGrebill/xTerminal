using System.Globalization;
using XTerminal.Spikes.S10.Model;

// Spike S-10: see README.md.
// Usage: S10.Model --model <file.gguf> [--modes full,partial,cpu] [--partial-layers 18] [--ctx 4096] [--threads N]
//                  [--gen-tokens 128] [--runs 3] [--eval-limit 20] [--skip-no-grammar] [--smoke] [--no-hash]
//                  [--out file.md] [--note text]
// Each mode runs in a child process (--child <mode>), because a native backend is loaded once per process.
var inv = CultureInfo.InvariantCulture;
var options = new Options();
string? child = null, backend = null, section = null, summary = null;
int gpuLayers = 0;
var chatClient = false;
for (var i = 0; i < args.Length; i++)
{
    switch (args[i])
    {
        case "--model": options.Model = args[++i]; break;
        case "--modes": options.Modes = [.. args[++i].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)]; break;
        case "--partial-layers": options.PartialLayers = int.Parse(args[++i], inv); break;
        case "--ctx": options.ContextSize = uint.Parse(args[++i], inv); break;
        case "--threads": options.Threads = int.Parse(args[++i], inv); break;
        case "--gen-tokens": options.GenTokens = int.Parse(args[++i], inv); break;
        case "--runs": options.Runs = int.Parse(args[++i], inv); break;
        case "--eval-limit": options.EvalLimit = int.Parse(args[++i], inv); break;
        case "--skip-no-grammar": options.NoGrammarEval = false; break;
        case "--smoke": options.GenTokens = 16; options.Runs = 1; options.EvalLimit = 3; break;
        case "--no-hash": options.Hash = false; break;
        case "--out": options.Out = Path.GetFullPath(args[++i]); break;
        case "--note": options.Note = args[++i]; break;
        case "--child": child = args[++i]; break;
        case "--backend": backend = args[++i]; break;
        case "--gpu-layers": gpuLayers = int.Parse(args[++i], inv); break;
        case "--section": section = args[++i]; break;
        case "--summary": summary = args[++i]; break;
        case "--chat-client": chatClient = true; break;
        default: Console.Error.WriteLine($"Unknown option '{args[i]}'. See README.md."); return 2;
    }
}

if (options.Model is null || !File.Exists(options.Model))
{
    Console.Error.WriteLine("Give the model file with --model <file.gguf> (see README.md for where to get it).");
    return 2;
}

if (child is not null)
{
    var settings = new ModelSettings(Path.GetFullPath(options.Model), gpuLayers, options.ContextSize, options.Threads);
    var mode = new ModeOptions(child, backend ?? "cpu", settings, options.GenTokens, options.Runs, options.EvalLimit, options.NoGrammarEval,
        chatClient, section!, summary!);
    return await Bench.RunAsync(mode).ConfigureAwait(false);
}

return await Report.RunAsync(options).ConfigureAwait(false);
