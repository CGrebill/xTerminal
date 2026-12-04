using System.Diagnostics;
using LLama;
using LLama.Native;

namespace XTerminal.Spikes.S10.Model;

/// <summary>
/// The low-level loop the harness would use: one context, several sequences, and the tokens each sequence holds in
/// the KV cache, so a new request reuses the longest common prefix (the cached preamble) and evaluates only the rest.
/// Not thread-safe: one inference thread drives it (the request queue of architecture §8.1).
/// </summary>
internal sealed class Generator(LLamaWeights weights, LLamaContext context) : IDisposable
{
    private readonly LLamaBatch _batch = new();
    private readonly Dictionary<int, List<LLamaToken>> _inCache = [];

    public LLamaWeights Weights { get; } = weights;

    public LLamaContext Context { get; } = context;

    /// <summary>Tokenizes a full prompt. Special markers such as <c>&lt;|turn&gt;</c> become single tokens.</summary>
    public LLamaToken[] Tokenize(string prompt) => Context.Tokenize(prompt, addBos: true, special: true);

    /// <summary>Forgets what a sequence holds, so the next request on it is cold.</summary>
    public void Clear(int seq)
    {
        Context.NativeHandle.MemorySequenceRemove((LLamaSeqId)seq, 0, -1);
        _inCache.Remove(seq);
    }

    /// <summary>Starts a request on a sequence. Nothing is evaluated until the first <see cref="Request.Step"/>.</summary>
    public Request Start(int seq, string prompt, RequestOptions options) => new(this, seq, prompt, options);

    internal int PrepareSequence(int seq, IReadOnlyList<LLamaToken> tokens)
    {
        var cached = _inCache.TryGetValue(seq, out var list) ? list : [];
        var common = 0;
        while (common < cached.Count && common < tokens.Count && cached[common] == tokens[common])
        {
            common++;
        }

        // At least one token must be evaluated to get logits for the first sampled token.
        if (common == tokens.Count)
        {
            common--;
        }

        Context.NativeHandle.MemorySequenceRemove((LLamaSeqId)seq, common, -1);
        _inCache[seq] = [.. tokens.Take(common)];
        return common;
    }

    /// <summary>Decodes tokens at the end of a sequence; returns the logits index of the last one.</summary>
    internal int Decode(int seq, IReadOnlyList<LLamaToken> tokens, int start)
    {
        var cache = _inCache[seq];
        var batchSize = (int)Context.BatchSize;
        var index = -1;
        for (var offset = start; offset < tokens.Count; offset += batchSize)
        {
            _batch.Clear();
            var end = Math.Min(tokens.Count, offset + batchSize);
            for (var i = offset; i < end; i++)
            {
                _batch.Add(tokens[i], cache.Count + (i - offset), (LLamaSeqId)seq, i == tokens.Count - 1);
            }

            var result = Context.NativeHandle.Decode(_batch);
            if (result != DecodeResult.Ok)
            {
                throw new InvalidOperationException($"llama_decode failed: {result}");
            }

            for (var i = offset; i < end; i++)
            {
                cache.Add(tokens[i]);
            }

            index = _batch.TokenCount - 1;
        }

        return index;
    }

    public void Dispose()
    {
        Context.Dispose();
    }
}

/// <summary>How one request is generated.</summary>
/// <param name="MaxTokens">Stop after this many generated tokens.</param>
/// <param name="Grammar">A GBNF grammar (root rule <c>root</c>) that constrains the output, or null.</param>
/// <param name="BlockEndOfGeneration">Forbid end-of-generation tokens, for fixed-length speed runs.</param>
/// <param name="DecodeSpecial">Show special tokens (tool-call markers) in the text.</param>
internal sealed record RequestOptions(int MaxTokens, string? Grammar = null, bool BlockEndOfGeneration = false, bool DecodeSpecial = false);

/// <summary>One request in flight on one sequence, generated one token per <see cref="Step"/>.</summary>
internal sealed class Request : IDisposable
{
    private readonly Generator _generator;
    private readonly int _seq;
    private readonly RequestOptions _options;
    private readonly LLamaToken[] _prompt;
    private readonly StreamingTokenDecoder _decoder;
    private readonly System.Text.StringBuilder _text = new();
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private SafeLLamaSamplerChainHandle? _sampler;
    private int _logitsIndex = -1;
    private LLamaToken _last;
    private double _firstTokenAt;

    internal Request(Generator generator, int seq, string prompt, RequestOptions options)
    {
        _generator = generator;
        _seq = seq;
        _options = options;
        _prompt = generator.Tokenize(prompt);
        _decoder = new StreamingTokenDecoder(generator.Context) { DecodeSpecialTokens = options.DecodeSpecial };
    }

    public bool Done { get; private set; }

    public string Text => _text.ToString();

    public int PromptTokens => _prompt.Length;

    /// <summary>Prompt tokens found in the KV cache and not evaluated again.</summary>
    public int ReusedTokens { get; private set; }

    public double GrammarSetupMs { get; private set; }

    public double PromptEvalMs { get; private set; }

    /// <summary>From the request's creation to the first sampled token.</summary>
    public double TimeToFirstTokenMs { get; private set; }

    public int GeneratedTokens { get; private set; }

    /// <summary>From the first to the last sampled token (decode only).</summary>
    public double DecodeMs => GeneratedTokens > 1 ? _clock.Elapsed.TotalMilliseconds - _firstTokenAt : 0;

    public double TotalMs { get; private set; }

    /// <summary>Generated tokens per second after the first one (decode speed).</summary>
    public double TokensPerSecond => GeneratedTokens > 1 ? (GeneratedTokens - 1) / (DecodeMs / 1000.0) : 0;

    public string StopReason { get; private set; } = "";

    /// <summary>The first call evaluates the prompt and samples the first token; each later call adds one token.</summary>
    public void Step()
    {
        if (Done)
        {
            return;
        }

        if (_sampler is null)
        {
            var setup = Stopwatch.StartNew();
            _sampler = CreateSampler();
            GrammarSetupMs = setup.Elapsed.TotalMilliseconds;
            var evalStart = _clock.Elapsed.TotalMilliseconds;
            ReusedTokens = _generator.PrepareSequence(_seq, _prompt);
            _logitsIndex = _generator.Decode(_seq, _prompt, ReusedTokens);
            PromptEvalMs = _clock.Elapsed.TotalMilliseconds - evalStart;
        }
        else
        {
            _logitsIndex = _generator.Decode(_seq, [_last], 0);
        }

        _last = _sampler.Sample(_generator.Context.NativeHandle, _logitsIndex);
        GeneratedTokens++;
        if (GeneratedTokens == 1)
        {
            _firstTokenAt = _clock.Elapsed.TotalMilliseconds;
            TimeToFirstTokenMs = _firstTokenAt;
        }

        if (_last.IsEndOfGeneration(_generator.Weights.Vocab))
        {
            Finish("end of generation");
            return;
        }

        _decoder.Add(_last);
        _text.Append(_decoder.Read());
        if (GeneratedTokens >= _options.MaxTokens)
        {
            Finish("max tokens");
        }
    }

    /// <summary>Runs to the end.</summary>
    public Request Complete()
    {
        while (!Done)
        {
            Step();
        }

        return this;
    }

    private void Finish(string reason)
    {
        Done = true;
        StopReason = reason;
        TotalMs = _clock.Elapsed.TotalMilliseconds;
    }

    private SafeLLamaSamplerChainHandle CreateSampler()
    {
        var chain = SafeLLamaSamplerChainHandle.Create(LLamaSamplerChainParams.Default());
        if (_options.BlockEndOfGeneration)
        {
            var vocab = _generator.Weights.Vocab;
            var biases = Enumerable.Range(0, vocab.Count)
                .Select(i => (LLamaToken)i)
                .Where(t => t.IsEndOfGeneration(vocab))
                .Select(t => new LLamaLogitBias { Token = t, Bias = float.NegativeInfinity })
                .ToArray();
            chain.AddLogitBias(vocab.Count, biases);
        }

        if (_options.Grammar is not null)
        {
            chain.AddGrammar(_generator.Weights.Vocab, _options.Grammar, "root");
        }

        chain.AddGreedySampler();
        return chain;
    }

    public void Dispose()
    {
        _sampler?.Dispose();
    }
}

/// <summary>Builds the Gemma 4 prompt by hand. LLamaSharp's template support can't apply the Gemma 4 Jinja template.</summary>
internal static class Gemma4Prompt
{
    /// <summary>
    /// The markers of the canonical Gemma 4 template in the GGUF (<c>tokenizer.chat_template</c>), no thinking, no
    /// tools. The BOS token is added by the tokenizer.
    /// </summary>
    public static string Format(string? system, string user) =>
        (system is null ? "" : $"<|turn>system\n{system.Trim()}<turn|>\n") + $"<|turn>user\n{user.Trim()}<turn|>\n<|turn>model\n";
}

/// <summary>Checks that llama.cpp accepts a grammar before it is used.</summary>
internal static class GrammarCheck
{
    /// <summary>Returns null when llama.cpp accepts the grammar, or the error.</summary>
    public static string? Validate(LLamaWeights weights, string gbnf)
    {
        try
        {
            using var chain = SafeLLamaSamplerChainHandle.Create(LLamaSamplerChainParams.Default());
            chain.AddGrammar(weights.Vocab, gbnf, "root");
            return null;
        }
        catch (Exception ex) when (ex is LLama.Exceptions.RuntimeError or InvalidOperationException or ArgumentException)
        {
            return ex.Message;
        }
    }
}
