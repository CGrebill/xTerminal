using System.Text;
using XTerminal.Core.Processes;
using XTerminal.Extensibility;
using static XTerminal.Core.Tests.Processes.PipelineHarness;

namespace XTerminal.Core.Tests.Processes;

public sealed class TextPipelineTests
{
    static TextPipelineTests() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

    [Fact]
    public void Utf8_lines_decode_whatever_the_read_size() =>
        Assert.Equal(["héllo wörld", "日本語", "last"], LinesForEveryReadSize(Utf8("héllo wörld\r\n日本語\nlast")));

    [Theory]
    [InlineData(437)]
    [InlineData(850)]
    public void Oem_lines_decode_in_the_console_code_page(int codePage)
    {
        // dir output with é as 0x82 in both code pages.
        byte[] bytes = [.. Encoding.ASCII.GetBytes(" Directory of C:\\caf"), 0x82, .. Encoding.ASCII.GetBytes("\r\n")];

        Assert.Equal([@" Directory of C:\café"], LinesForEveryReadSize(bytes, codePage: codePage));
    }

    [Fact]
    public void A_stream_mixing_utf8_and_oem_decodes_each_line_right()
    {
        byte[] bytes = [.. Utf8("wörld\n"), .. Encoding.ASCII.GetBytes("caf"), 0x82, (byte)'\n', .. Utf8("ünïcode\n")];

        Assert.Equal(["wörld", "café", "ünïcode"], LinesForEveryReadSize(bytes, codePage: 850));
    }

    [Fact]
    public void A_utf8_character_cut_by_a_read_is_not_shown_half()
    {
        byte[] bytes = Utf8("é");
        var pipeline = new OutputPipeline(OutputStream.Stdout, null, 437, 1000);
        var chunks = new List<OutputChunk>();

        pipeline.Feed(bytes.AsSpan(0, 1), chunks);
        Assert.Empty(chunks);
        pipeline.Feed(bytes.AsSpan(1), chunks);

        Assert.Equal([new OutputChunk(OutputStream.Stdout, OutputChunkKind.Partial, "é")], chunks);
    }

    [Fact]
    public void An_open_line_is_decoded_then_decoded_again_when_finished()
    {
        List<OutputChunk> chunks = Feed(Utf8("Password: \nok\n"), 4);

        Assert.Equal(
        [
            new(OutputStream.Stdout, OutputChunkKind.Partial, "Pass"),
            new(OutputStream.Stdout, OutputChunkKind.Partial, "Password"),
            new(OutputStream.Stdout, OutputChunkKind.Line, "Password: "),
            new(OutputStream.Stdout, OutputChunkKind.Partial, "o"),
            new(OutputStream.Stdout, OutputChunkKind.Line, "ok"),
        ], chunks);
    }

    [Fact]
    public void A_profile_encoding_wins()
    {
        byte[] bytes = [.. Encoding.ASCII.GetBytes("caf"), 0xE9, (byte)'\n'];

        Assert.Equal(["café"], Lines(Feed(bytes, bytes.Length, encoding: Encoding.Latin1)));
    }

    [Fact]
    public void A_long_line_with_no_end_is_passed_on_in_pieces()
    {
        byte[] bytes = Utf8(new string('x', 200 * 1024));
        var pipeline = new OutputPipeline(OutputStream.Stdout, null, 437, 1_048_576);
        var chunks = new List<OutputChunk>();

        for (int offset = 0; offset < bytes.Length; offset += 16 * 1024)
        {
            pipeline.Feed(bytes.AsSpan(offset, Math.Min(16 * 1024, bytes.Length - offset)), chunks);
        }

        // The open line is shown while it grows, and ends as one line.
        Assert.Equal(200 * 1024, chunks.Last().Text.Length);
        pipeline.Complete(chunks);
        Assert.Equal(200 * 1024, Assert.Single(Lines(chunks)).Length);
    }

    [Fact]
    public void A_cr_progress_stream_is_decoded_per_piece_and_ends_as_one_line() =>
        Assert.Equal(["100%"], LinesForEveryReadSize(Utf8("10%\r20%\r100%\n")));

    [Theory]
    [InlineData("\e[31mred\e[0m plain", "red plain")]
    [InlineData("\e[2J\e[H\e[10;20Hmoved", "moved")]
    [InlineData("\e]0;title\atext", "text")]
    [InlineData("\e]0;title\e\\text", "text")]
    [InlineData("\e]8;;https://example.com\e\\link\e]8;;\e\\ after", "link after")]
    [InlineData("\ePq#0;2;0;0;0~-\e\\after", "after")]
    [InlineData("\u009b31mred\u009b0m", "red")]
    [InlineData("\u009d0;title\u009ctext", "text")]
    [InlineData("\e[31\u0018after", "after")]
    [InlineData("\e(Bascii", "ascii")]
    [InlineData("a\e7b\e8c", "abc")]
    public void Escape_sequences_are_stripped(string input, string expected)
    {
        Assert.Equal([expected], LinesForEveryReadSize(Utf8(input + "\n")));
        Assert.Equal(expected, new EscapeStripper().Strip(input));
    }

    [Fact]
    public void An_unterminated_string_ends_after_4096_characters()
    {
        string input = "\e]0;" + new string('t', 5000) + "\n";
        string line = Assert.Single(Lines(Feed(Utf8(input), input.Length)));

        // The string's 5,002 characters ("0;" and the t's): the first 4,096 are dropped, the rest shows.
        Assert.Equal(new string('t', 5002 - EscapeStripper.MaxStringLength), line);
    }

    [Fact]
    public void Every_sequence_cut_at_every_boundary_strips_the_same()
    {
        const string input = "\e[1;32mgreen\e[0m \e]0;t\a\e]8;;u\e\\x\e]8;;\e\\ \u009b1m!\n";
        foreach (int size in Enumerable.Range(1, Utf8(input).Length))
        {
            Assert.Equal(["green x !"], Lines(Feed(Utf8(input), size)));
        }
    }

    [Theory]
    [InlineData("a\r\nb\nc", new[] { "a", "b", "c" })]
    [InlineData("10%\r20%\r100%\n", new[] { "100%" })]
    [InlineData("abc\bd\n", new[] { "abd" })]
    [InlineData("a\tb\n", new[] { "a\tb" })]
    [InlineData("be\all\0\n", new[] { "bell" })]
    public void Lines_are_normalised(string input, string[] expected) =>
        Assert.Equal(expected, LinesForEveryReadSize(Utf8(input)));

    [Fact]
    public void A_crlf_split_across_reads_is_one_line_end()
    {
        var pipeline = new OutputPipeline(OutputStream.Stdout, null, 437, 1000);
        var chunks = new List<OutputChunk>();

        pipeline.Feed(Utf8("one\r"), chunks);
        pipeline.Feed(Utf8("\ntwo\r\n"), chunks);
        pipeline.Complete(chunks);

        Assert.Equal(["one", "two"], Lines(chunks));
    }

    [Fact]
    public void A_prompt_with_no_newline_stays_partial()
    {
        var pipeline = new OutputPipeline(OutputStream.Stdout, null, 437, 1000);
        var chunks = new List<OutputChunk>();

        pipeline.Feed(Utf8("Continue? [y/N] "), chunks);

        Assert.Equal([new OutputChunk(OutputStream.Stdout, OutputChunkKind.Partial, "Continue? [y/N] ")], chunks);
        Assert.Equal("Continue? [y/N] ", pipeline.Partial);
    }

    [Fact]
    public void A_too_long_line_is_cut()
    {
        string input = new string('x', 1_048_577) + "\n";

        // Cut, not dropped: the rest goes on as the next line.
        Assert.Equal([1_048_576, 1], Lines(Feed(Utf8(input), 64 * 1024)).Select(l => l.Length));
    }

    [Theory]
    [InlineData("\r 45%", 45)]
    [InlineData("Restoring\r Restoring 80%", 80)]
    [InlineData("Coverage: 85%", null)]
    [InlineData("x\r 101%", null)]
    public void Percent_progress_is_read_only_from_rewritten_lines(string input, int? expected)
    {
        var pipeline = new OutputPipeline(OutputStream.Stdout, null, 437, 1000);
        var chunks = new List<OutputChunk>();

        pipeline.Feed(Utf8(input), chunks);

        Assert.Equal(expected, pipeline.Progress);
    }

    [Fact]
    public void Percent_progress_clears_when_the_line_ends()
    {
        var pipeline = new OutputPipeline(OutputStream.Stdout, null, 437, 1000);
        var chunks = new List<OutputChunk>();
        pipeline.Feed(Utf8("x\r 45%"), chunks);

        pipeline.Feed(Utf8("\n"), chunks);

        Assert.Null(pipeline.Progress);
    }

    [Fact]
    public void A_typed_answer_ends_the_open_prompt_and_the_next_empty_line_is_dropped()
    {
        var pipeline = new OutputPipeline(OutputStream.Stdout, null, 437, 1000);
        var chunks = new List<OutputChunk>();
        pipeline.Feed(Utf8("Password: "), chunks);

        pipeline.EndOpenLine(chunks);
        pipeline.Feed(Utf8("\r\n\r\nDone\r\n"), chunks);
        pipeline.Complete(chunks);

        Assert.Equal(["Password: ", "", "Done"], Lines(chunks));
        Assert.Equal(string.Empty, pipeline.Partial);
    }

    [Fact]
    public void Ending_the_open_line_does_nothing_when_there_is_none()
    {
        var pipeline = new OutputPipeline(OutputStream.Stdout, null, 437, 1000);
        var chunks = new List<OutputChunk>();
        pipeline.Feed(Utf8("Ready\n"), chunks);

        pipeline.EndOpenLine(chunks);
        pipeline.Feed(Utf8("\nnext\n"), chunks);

        Assert.Equal(["Ready", "", "next"], Lines(chunks));
    }
}
