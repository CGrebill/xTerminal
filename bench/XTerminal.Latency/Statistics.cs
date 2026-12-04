using XTerminal.Bench;

namespace XTerminal.Latency;

/// <summary>A summary of samples, in the unit named by the property that holds it. Percentiles interpolate between
/// closest ranks (<see cref="BenchResults.Percentile"/>).</summary>
/// <param name="Count">The number of samples.</param>
/// <param name="Median">The median.</param>
/// <param name="P95">The 95th percentile.</param>
/// <param name="P99">The 99th percentile.</param>
/// <param name="Min">The smallest sample.</param>
/// <param name="Max">The largest sample.</param>
/// <param name="Mean">The mean.</param>
internal sealed record Distribution(int Count, double Median, double P95, double P99, double Min, double Max, double Mean)
{
    /// <summary>Summarizes samples; at least one.</summary>
    /// <param name="samples">The samples.</param>
    public static Distribution Of(IEnumerable<double> samples)
    {
        double[] sorted = [.. samples.Order()];
        return new Distribution(
            sorted.Length,
            BenchResults.Percentile(sorted, 50),
            BenchResults.Percentile(sorted, 95),
            BenchResults.Percentile(sorted, 99),
            sorted[0],
            sorted[^1],
            sorted.Average());
    }
}
