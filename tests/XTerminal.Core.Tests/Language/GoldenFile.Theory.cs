namespace XTerminal.Core.Tests.Language;

/// <summary>The xUnit part of <see cref="GoldenFile"/>, kept apart so the benchmarks can link the loader without xUnit.</summary>
internal sealed partial class GoldenFile
{
    /// <summary>Case names as theory data, so each case is its own named test.</summary>
    public static TheoryData<string> Names(Func<GoldenCase, bool>? filter = null)
    {
        var data = new TheoryData<string>();
        foreach (GoldenCase golden in Current.Cases.Where(filter ?? (_ => true)))
        {
            data.Add(golden.Name);
        }

        return data;
    }
}
