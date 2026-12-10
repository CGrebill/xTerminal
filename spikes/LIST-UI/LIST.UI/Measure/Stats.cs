using System.Diagnostics;
using System.Globalization;

namespace XTerminal.Spikes.List.Measure;

/// <summary>Percentiles and formatting for the report.</summary>
public static class Stats
{
    public static double Ms(long fromTimestamp, long toTimestamp) => (toTimestamp - fromTimestamp) * 1000.0 / Stopwatch.Frequency;

    public static double Percentile(IReadOnlyList<double> sorted, double p)
    {
        if (sorted.Count == 0)
        {
            return double.NaN;
        }

        var rank = p / 100.0 * (sorted.Count - 1);
        var low = (int)Math.Floor(rank);
        var high = (int)Math.Ceiling(rank);
        return sorted[low] + ((sorted[high] - sorted[low]) * (rank - low));
    }

    /// <summary>"n; median / p95 / p99 / max" in milliseconds.</summary>
    public static string Summary(IEnumerable<double> values)
    {
        var sorted = values.Order().ToList();
        if (sorted.Count == 0)
        {
            return "no samples";
        }

        return string.Create(CultureInfo.InvariantCulture, $"n={sorted.Count}; median {F(Percentile(sorted, 50))} / p95 {F(Percentile(sorted, 95))} / p99 {F(Percentile(sorted, 99))} / max {F(sorted[^1])}");
    }

    public static double Median(IEnumerable<double> values) => Percentile(values.Order().ToList(), 50);

    public static double P99(IEnumerable<double> values) => Percentile(values.Order().ToList(), 99);

    public static string F(double value) => double.IsNaN(value) ? "n/a" : value.ToString(value >= 100 ? "F0" : "F1", CultureInfo.InvariantCulture);

    public static string Mb(long bytes) => (bytes / (1024.0 * 1024.0)).ToString("F1", CultureInfo.InvariantCulture);

    /// <summary>Frame interval summary: frames per second and how many intervals exceed one 60 Hz frame (with 25% slack) and 33 ms.</summary>
    public static string Frames(IReadOnlyList<double> intervals, double seconds)
    {
        if (intervals.Count == 0)
        {
            return "no frames";
        }

        var fps = intervals.Count / seconds;
        var over21 = intervals.Count(i => i > 1.25 * (1000.0 / 60));
        var over33 = intervals.Count(i => i > 33.4);
        return string.Create(CultureInfo.InvariantCulture, $"{fps:F1} fps; interval {Summary(intervals)} ms; > 20.8 ms: {over21}; > 33 ms: {over33}");
    }
}
