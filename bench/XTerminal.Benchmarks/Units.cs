namespace XTerminal.Benchmarks;

/// <summary>What one benchmark operation covers, so the result files can give a time per line.</summary>
/// <param name="Count">How many units one operation covers.</param>
/// <param name="Unit">The unit, singular.</param>
internal sealed record OperationUnits(int Count, string Unit);

/// <summary>The units of each benchmark method.</summary>
internal static class Units
{
    /// <summary>The units of a benchmark method, by its name.</summary>
    public static OperationUnits For(string method) => method switch
    {
        nameof(InterpretBenchmarks.InterpretGoldenCorpus) or nameof(TokenizerBenchmarks.TokenizeGoldenCorpus) =>
            new(GoldenCorpus.Lines().Count, "line"),
        _ => new(1, "build"),
    };
}
