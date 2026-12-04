namespace XTerminal.Spikes.WinProcess;

/// <summary>Keeps one failing case from stopping the run: an exception becomes an "error" row.</summary>
internal static class Cases
{
    public static async Task<IReadOnlyList<string>> RowAsync(string label, int columns, Func<Task<IReadOnlyList<string>>> body)
    {
        try
        {
            return await body().ConfigureAwait(false);
        }
#pragma warning disable CA1031 // A spike records every failure as a row and moves on.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            Log.Write($"  error in {label}: {ex.GetType().Name}: {ex.Message}");
            var row = new List<string> { label, $"error: {ex.GetType().Name}: {ex.Message}" };
            while (row.Count < columns)
            {
                row.Add("");
            }

            return row;
        }
    }

    public static string YesNo(bool value) => value ? "yes" : "no";

    public static string Ms(double value) => Report.Ms(value);
}
