using System.Text;
using XTerminal.Core.Processes;
using XTerminal.Extensibility;

namespace XTerminal.Core.Tests.Processes;

/// <summary>Feeds recorded bytes to one stream's pipeline in reads of a given size.</summary>
internal static class PipelineHarness
{
    public static List<OutputChunk> Feed(byte[] bytes, int readSize, OutputStream stream = OutputStream.Stdout, Encoding? encoding = null,
        int codePage = 437, int maxLineLength = 1_048_576, int maxUnitBytes = OutputDecoder.MaxUnitBytes)
    {
        var pipeline = new OutputPipeline(stream, encoding, codePage, maxLineLength, maxUnitBytes);
        var chunks = new List<OutputChunk>();
        for (int offset = 0; offset < bytes.Length; offset += readSize)
        {
            pipeline.Feed(bytes.AsSpan(offset, Math.Min(readSize, bytes.Length - offset)), chunks);
        }

        pipeline.Complete(chunks);
        return chunks;
    }

    /// <summary>The finished lines.</summary>
    public static List<string> Lines(IEnumerable<OutputChunk> chunks) =>
        [.. chunks.Where(c => c.Kind == OutputChunkKind.Line).Select(c => c.Text)];

    /// <summary>The same finished lines for every read size from 1 byte up to the whole recording.</summary>
    public static List<string> LinesForEveryReadSize(byte[] bytes, Encoding? encoding = null, int codePage = 437, int maxLineLength = 1_048_576)
    {
        List<string> whole = Lines(Feed(bytes, Math.Max(1, bytes.Length), encoding: encoding, codePage: codePage, maxLineLength: maxLineLength));
        int[] sizes = bytes.Length <= 64 ? [.. Enumerable.Range(1, Math.Max(1, bytes.Length))] : [1, 2, 3, 5, 7, 16, 64, 1000, bytes.Length];
        foreach (int size in sizes)
        {
            List<string> lines = Lines(Feed(bytes, size, encoding: encoding, codePage: codePage, maxLineLength: maxLineLength));
            Assert.True(whole.SequenceEqual(lines), $"Read size {size} gave [{string.Join(" | ", lines)}], not [{string.Join(" | ", whole)}].");
        }

        return whole;
    }

    public static byte[] Utf8(string text) => Encoding.UTF8.GetBytes(text);
}
