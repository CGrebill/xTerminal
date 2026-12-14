using LLama.Common;

namespace XTerminal.Spikes.S10.Model;

/// <summary>The load and context settings of one mode, recorded in the report.</summary>
internal sealed record ModelSettings(string ModelPath, int GpuLayers, uint ContextSize, int? Threads)
{
    /// <summary>
    /// The main context: two sequences (chat and interactive, for the queue test) sharing one unified KV cache, and a
    /// full-size sliding-window cache so a cached preamble survives trimming back to it (Gemma 4 uses SWA layers).
    /// </summary>
    public ModelParams MainParams() => new(ModelPath)
    {
        GpuLayerCount = GpuLayers,
        ContextSize = ContextSize,
        BatchSize = 512,
        UBatchSize = 512,
        SeqMax = 2,
        KVUnified = true,
        SwaFull = true,
        Threads = Threads,
        BatchThreads = Threads,
    };

    /// <summary>A small single-sequence context for the IChatClient check.</summary>
    public ModelParams ContextParams() => new(ModelPath)
    {
        GpuLayerCount = GpuLayers,
        ContextSize = 1024,
        Threads = Threads,
        BatchThreads = Threads,
    };
}
