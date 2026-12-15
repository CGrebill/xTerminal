using System.Text;
using XTerminal.Core.Engine;
using XTerminal.Core.Language;
using XTerminal.Core.Tests.Fakes;
using XTerminal.Extensibility;
using XTerminal.Modules.Files;
using XTerminal.Modules.Tests.Fixtures;

namespace XTerminal.Modules.Tests;

/// <summary><c>Compare</c> and its line diff (build plan 6.5).</summary>
public sealed class CompareTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Compare_writes_a_diff_document()
    {
        CommandHost host = FixtureHost.Build();
        ISession session = await FixtureHost.SessionAsync(host, cancellationToken: Token);

        IBlock block = await FixtureHost.RunAsync(host, session, @"Compare docs\guide.old.md docs\guide.md", Token);

        Assert.Equal(BlockState.Succeeded, block.State);
        DiffDocument diff = Assert.IsType<DiffDocument>(Assert.Single(block.Items.Slice(0, 10)));
        DiffHunk hunk = Assert.Single(diff.Hunks);
        Assert.Equal((1, 2, 1, 3), (hunk.LeftStart, hunk.LeftCount, hunk.RightStart, hunk.RightCount));
        Assert.Equal(@"C:\src\app\docs\guide.md", hunk.Path);
        Assert.Equal(1, hunk.Line);
        Assert.Equal("@@ -1,2 +1,3 @@", hunk.Header);
        Assert.Equal(
            "--- C:\\src\\app\\docs\\guide.old.md\n+++ C:\\src\\app\\docs\\guide.md\n@@ -1,2 +1,3 @@\n # Guide\n Step one\n+TODO: step two\n",
            diff.ToText());
        Assert.Equal("1 change: +1 −0 line", block.Summary);
    }

    [Theory]
    [InlineData("Compare")]
    [InlineData("Compare README.md")]
    [InlineData("Compare #1 #1")]
    public async Task Compare_needs_two_files(string line)
    {
        CommandHost host = FixtureHost.Build();
        ISession session = await FixtureHost.SessionAsync(host, cancellationToken: Token);

        Interpretation interpretation = await FixtureHost.InterpretAsync(host, session, line, Token);

        Assert.NotEqual(EnterAction.Run, interpretation.Enter);
        if (!line.Contains('#', StringComparison.Ordinal))
        {
            Assert.Equal("files.compare", interpretation.Top?.Form.Id);
        }
    }

    [Theory]
    [InlineData("a\r\nb\r\n", "a\r\nb\r\n", null, "The files are the same")]
    [InlineData("a\r\nb\r\n", "a\nb\n", null, "Only line endings differ (CRLF, LF)")]
    [InlineData("a\nb\n", "a\nb", null, "Only the line end after the last line differs")]
    [InlineData("a\nb\n", "a\nb\n", "UTF-16 LE", "Only the encoding differs (UTF-8, UTF-16 LE)")]
    [InlineData("a\r\nb\r\n", "a\nb\n", "UTF-16 LE", "Only the line endings and the encoding differ (CRLF, LF; UTF-8, UTF-16 LE)")]
    [InlineData("a\r\nb\nc", "a\nb\r\nc", null, "Only line endings differ")]
    [InlineData("a\r\nb\nc\n", "a\nb\r\nc", null, "Only line endings differ")]
    [InlineData("a\r\nb\nc\n", "a\r\nb\nc\n", null, "The files are the same")]
    public async Task Compare_explains_files_whose_lines_are_the_same(string left, string right, string? rightEncoding, string summary)
    {
        InMemoryFileSystem files = new InMemoryFileSystem().AddText(@"C:\r\a.txt", left);
        files = rightEncoding is null ? files.AddText(@"C:\r\b.txt", right) : files.AddText(@"C:\r\b.txt", right, Encoding.Unicode, bom: true);
        var context = new DirectContext(files, @"C:\r");

        await Compare(@"C:\r\a.txt", @"C:\r\b.txt").RunAsync(context.Context, Token);

        Assert.Equal(summary, context.SummaryText);
        if (summary == "The files are the same")
        {
            Assert.Equal("The files are the same.", Assert.IsType<MessageItem>(Assert.Single(context.Items)).Text);
        }
        else
        {
            DiffDocument diff = Assert.IsType<DiffDocument>(Assert.Single(context.Items));
            Assert.Empty(diff.Hunks);
            Assert.Equal(summary, diff.Note);
            Assert.Equal(summary, diff.ToText());
        }
    }

    [Theory]
    [InlineData("\n", "\n", 0xE9, 0xE8, "The files differ in bytes that aren't valid UTF-8 text")]
    [InlineData("\r\n", "\n", 0xE9, 0xE9, "Only line endings differ (CRLF, LF)")]
    [InlineData("\n", "\n", 0xE9, 0xE9, "The files are the same")]
    public async Task Compare_checks_bytes_that_read_the_same(string leftEnd, string rightEnd, byte leftByte, byte rightByte, string summary)
    {
        // Over 64 KB of ASCII reads as UTF-8; the byte after it isn't valid UTF-8, so both sides read U+FFFD.
        static byte[] File(string end, byte last) =>
            [.. Encoding.ASCII.GetBytes(string.Concat(Enumerable.Repeat("abcdefghij" + end, 7_000))), .. "caf"u8, last, .. Encoding.ASCII.GetBytes(end)];
        var context = new DirectContext(new InMemoryFileSystem().AddBytes(@"C:\r\a.txt", File(leftEnd, leftByte)).AddBytes(@"C:\r\b.txt", File(rightEnd, rightByte)), @"C:\r");

        await Compare(@"C:\r\a.txt", @"C:\r\b.txt").RunAsync(context.Context, Token);

        Assert.Equal(summary, context.SummaryText);
        if (summary != "The files are the same")
        {
            DiffDocument diff = Assert.IsType<DiffDocument>(Assert.Single(context.Items));
            Assert.Empty(diff.Hunks);
            Assert.Equal(summary, diff.Note);
        }
    }

    [Fact]
    public async Task Compare_checks_utf16_units_that_read_the_same()
    {
        // A lone surrogate reads as U+FFFD; two different ones must not pass for a line-ending difference.
        static byte[] File(string end, byte surrogate) =>
            [0xFF, 0xFE, .. Encoding.Unicode.GetBytes(string.Concat(Enumerable.Repeat("x" + end, 1_000))), surrogate, 0xD8, .. Encoding.Unicode.GetBytes(end)];
        var differ = new DirectContext(new InMemoryFileSystem().AddBytes(@"C:\r\a.txt", File("\n", 0x00)).AddBytes(@"C:\r\b.txt", File("\n", 0x01)), @"C:\r");
        var endings = new DirectContext(new InMemoryFileSystem().AddBytes(@"C:\r\a.txt", File("\r\n", 0x00)).AddBytes(@"C:\r\b.txt", File("\n", 0x00)), @"C:\r");

        await Compare(@"C:\r\a.txt", @"C:\r\b.txt").RunAsync(differ.Context, Token);
        await Compare(@"C:\r\a.txt", @"C:\r\b.txt").RunAsync(endings.Context, Token);

        Assert.Equal("The files differ in bytes that aren't valid UTF-16 LE text", differ.SummaryText);
        Assert.Equal("Only line endings differ (CRLF, LF)", endings.SummaryText);
    }

    [Theory]
    [InlineData("a\nb\n", "a\nc\n", null)]
    [InlineData("a\r\nb\r\n", "a\nc\n", "Line endings also differ (CRLF, LF)")]
    public async Task Compare_notes_what_its_hunks_do_not_show(string left, string right, string? note)
    {
        var context = new DirectContext(new InMemoryFileSystem().AddText(@"C:\r\a.txt", left).AddText(@"C:\r\b.txt", right), @"C:\r");
        var encoding = new DirectContext(new InMemoryFileSystem().AddText(@"C:\r\a.txt", left).AddText(@"C:\r\b.txt", right, Encoding.Unicode, bom: true), @"C:\r");

        await Compare(@"C:\r\a.txt", @"C:\r\b.txt").RunAsync(context.Context, Token);
        await Compare(@"C:\r\a.txt", @"C:\r\b.txt").RunAsync(encoding.Context, Token);

        DiffDocument diff = Assert.IsType<DiffDocument>(Assert.Single(context.Items));
        Assert.Single(diff.Hunks);
        Assert.Equal(note, diff.Note);
        Assert.Equal(
            note is null ? "The encoding also differs (UTF-8, UTF-16 LE)" : "The line endings and the encoding also differ (CRLF, LF; UTF-8, UTF-16 LE)",
            Assert.IsType<DiffDocument>(Assert.Single(encoding.Items)).Note);
    }

    [Theory]
    [InlineData("access", null, @"xTerminal can't read C:\r\b.txt: access is denied.", "files.access-denied")]
    [InlineData("in use", null, @"xTerminal can't read C:\r\b.txt: another program is using it.", "files.in-use")]
    [InlineData("gone", null, @"There is no file C:\r\b.txt.", "files.not-found")]
    [InlineData("network", 4, @"xTerminal couldn't read C:\r\b.txt: The network path was not found.", null)]
    [InlineData("access", 70_000, @"xTerminal can't read C:\r\b.txt: access is denied.", "files.access-denied")]
    public async Task Compare_explains_a_file_it_cannot_read(string failure, int? after, string message, string? code)
    {
        string text = string.Concat(Enumerable.Repeat("line\n", 20_000));
        var files = new FailingReads(new InMemoryFileSystem().AddText(@"C:\r\a.txt", text).AddText(@"C:\r\b.txt", text + "more\n"))
            .Fail(@"C:\r\b.txt", ReadFailure(failure), after);
        var context = new DirectContext(files, @"C:\r");

        CommandException error = await Assert.ThrowsAsync<CommandException>(() => Compare(@"C:\r\a.txt", @"C:\r\b.txt").RunAsync(context.Context, Token).AsTask());

        Assert.Equal((message, code), (error.Message, error.Code));
    }

    /// <summary>The failures a read can meet on Windows.</summary>
    internal static Exception ReadFailure(string failure) => failure switch
    {
        "access" => new UnauthorizedAccessException("Access to the path is denied."),
        "in use" => new IOException("The process cannot access the file because it is being used by another process.", unchecked((int)0x80070020)),
        "gone" => new FileNotFoundException("Could not find the file."),
        _ => new IOException("The network path was not found."),
    };

    [Theory]
    [InlineData(new byte[] { 0, 1, 2, 3 }, new byte[] { 0, 1, 2, 3 }, "The files are the same")]
    [InlineData(new byte[] { 0, 1, 2, 3 }, new byte[] { 0, 1, 2, 4 }, "Binary files differ")]
    [InlineData(new byte[] { 0, 1, 2, 3 }, new byte[] { 0, 1, 2 }, "Binary files differ")]
    public async Task Compare_compares_binary_files_by_bytes(byte[] left, byte[] right, string summary)
    {
        var context = new DirectContext(new InMemoryFileSystem().AddBytes(@"C:\r\a.bin", left).AddBytes(@"C:\r\b.bin", right), @"C:\r");

        await Compare(@"C:\r\a.bin", @"C:\r\b.bin").RunAsync(context.Context, Token);

        Assert.Equal(summary, context.SummaryText);
    }

    [Fact]
    public async Task Compare_compares_large_binary_files_past_the_sample()
    {
        byte[] left = new byte[200_000];
        left[0] = 0;
        left[150_000] = 1;
        byte[] right = [.. left];
        var same = new DirectContext(new InMemoryFileSystem().AddBytes(@"C:\r\a.bin", left).AddBytes(@"C:\r\b.bin", right), @"C:\r");
        await Compare(@"C:\r\a.bin", @"C:\r\b.bin").RunAsync(same.Context, Token);
        Assert.Equal("The files are the same", same.SummaryText);

        right[190_000] = 7;
        var differ = new DirectContext(new InMemoryFileSystem().AddBytes(@"C:\r\a.bin", left).AddBytes(@"C:\r\b.bin", right), @"C:\r");
        await Compare(@"C:\r\a.bin", @"C:\r\b.bin").RunAsync(differ.Context, Token);
        Assert.Equal("Binary files differ", differ.SummaryText);
    }

    [Fact]
    public async Task Compare_counts_changes_and_lines()
    {
        string left = string.Join("\n", Enumerable.Range(1, 30).Select(i => "line " + i));
        string right = left.Replace("line 2\n", "line two\n", StringComparison.Ordinal).Replace("line 25\n", string.Empty, StringComparison.Ordinal);
        var context = new DirectContext(new InMemoryFileSystem().AddText(@"C:\r\a.txt", left).AddText(@"C:\r\b.txt", right), @"C:\r");

        await Compare(@"C:\r\a.txt", @"C:\r\b.txt").RunAsync(context.Context, Token);

        DiffDocument diff = Assert.IsType<DiffDocument>(Assert.Single(context.Items));
        Assert.Equal(["@@ -1,5 +1,5 @@", "@@ -22,7 +22,6 @@"], diff.Hunks.Select(h => h.Header));
        Assert.Equal("2 changes: +1 −2 lines", context.SummaryText);
    }

    [Theory]
    [InlineData(@"C:\r\gone.txt", "files.not-found")]
    [InlineData(@"C:\r\sub", "files.not-a-file")]
    public async Task Compare_needs_files_that_exist(string path, string code)
    {
        var context = new DirectContext(new InMemoryFileSystem().AddText(@"C:\r\a.txt", "a").AddFolder(@"C:\r\sub"), @"C:\r");

        CommandException error = await Assert.ThrowsAsync<CommandException>(() => Compare(@"C:\r\a.txt", path).RunAsync(context.Context, Token).AsTask());

        Assert.Equal(code, error.Code);
    }

    [Fact]
    public async Task Compare_refuses_files_over_its_limits()
    {
        var files = new InMemoryFileSystem().AddText(@"C:\r\a.txt", "1\n2\n3\n4\n").AddText(@"C:\r\b.txt", "1\n");
        var context = new DirectContext(files, @"C:\r");

        CommandException lines = await Assert.ThrowsAsync<CommandException>(() =>
            new Compare { Left = new FilePath(@"C:\r\a.txt"), Right = new FilePath(@"C:\r\b.txt"), MaxLines = 3 }.RunAsync(context.Context, Token).AsTask());
        CommandException bytes = await Assert.ThrowsAsync<CommandException>(() =>
            new Compare { Left = new FilePath(@"C:\r\a.txt"), Right = new FilePath(@"C:\r\b.txt"), MaxBytes = 4 }.RunAsync(context.Context, Token).AsTask());

        Assert.Equal("files.too-large-to-compare", lines.Code);
        Assert.Equal("a.txt is too large to compare: it has more than 3 lines. Compare takes files up to 64 MB and 3 lines.", lines.Message);
        Assert.Equal("files.too-large-to-compare", bytes.Code);
        Assert.Equal("a.txt is too large to compare: it is 8 bytes. Compare takes files up to 4 bytes and 2,000,000 lines.", bytes.Message);
    }

    [Fact]
    public void LineDiff_is_minimal_and_rebuilds_both_sides()
    {
        var random = new Random(1234);
        for (int round = 0; round < 500; round++)
        {
            string[] left = Random(random);
            string[] right = random.Next(3) == 0 ? Mutate(random, left) : Random(random);

            IReadOnlyList<DiffLine> lines = LineDiff.Compute(left, right, Token);

            Assert.Equal(left, lines.Where(l => l.Kind != DiffLineKind.Added).Select(l => l.Text));
            Assert.Equal(right, lines.Where(l => l.Kind != DiffLineKind.Removed).Select(l => l.Text));
            Assert.Equal(Enumerable.Range(1, left.Length).Select(i => (int?)i), lines.Where(l => l.Kind != DiffLineKind.Added).Select(l => l.LeftLine));
            Assert.Equal(Enumerable.Range(1, right.Length).Select(i => (int?)i), lines.Where(l => l.Kind != DiffLineKind.Removed).Select(l => l.RightLine));
            int changes = lines.Count(l => l.Kind != DiffLineKind.Context);
            Assert.Equal(left.Length + right.Length - (2 * Lcs(left, right)), changes);
        }
    }

    [Theory]
    [InlineData("", "", "")]
    [InlineData("", "a b", "+a +b")]
    [InlineData("a b", "", "-a -b")]
    [InlineData("a b c", "a x c", "a -b +x c")]
    [InlineData("a b c d", "a b x c d", "a b +x c d")]
    [InlineData("p a b c s", "p a c s", "p a -b c s")]
    public void LineDiff_writes_removed_before_added(string left, string right, string expected)
    {
        IReadOnlyList<DiffLine> lines = LineDiff.Compute(Words(left), Words(right), Token);

        Assert.Equal(expected, string.Join(" ", lines.Select(l => l.ToText().TrimStart())));
    }

    [Fact]
    public void LineDiff_hunks_follow_diff_u()
    {
        string[] left = [.. Enumerable.Range(1, 20).Select(i => i.ToString(System.Globalization.CultureInfo.InvariantCulture))];

        // Two changes 6 lines apart merge; 7 apart they don't.
        Assert.Single(Hunks(left, [.. left.Where(l => l is not "5" and not "12")]));
        Assert.Equal(2, Hunks(left, [.. left.Where(l => l is not "5" and not "13")]).Count);

        // An insertion at the top, and a deletion of everything.
        DiffHunk top = Assert.Single(Hunks(["a"], ["new", "a"]));
        Assert.Equal("@@ -0,0 +1 @@", Hunks([], ["new"])[0].Header);
        Assert.Equal("@@ -1 +1,2 @@", top.Header);
        Assert.Equal("@@ -1,2 +0,0 @@", Assert.Single(Hunks(["a", "b"], [])).Header);
        Assert.Empty(Hunks(left, left));
    }

    [Fact]
    public void LineDiff_stays_valid_past_its_cost_limit()
    {
        // Past the cost limit the search splits at the furthest point it reached: the script must still rebuild both
        // sides. Two different 40,000-line files took 4.5 s without the limit.
        string[] left = [.. Enumerable.Range(0, 40_000).Select(i => "a" + i)];
        string[] right = [.. Enumerable.Range(0, 40_000).Select(i => "b" + i)];
        AssertRebuilds(left, right, LineDiff.Compute(left, right, Token, out long steps));

        // Without the limit the search takes 1.6 billion steps here; with it, about 80 million.
        Assert.InRange(steps, 1, 200_000_000L);

        // Every tenth line changed: far more than the limit, yet the split points follow the unchanged lines.
        string[] old = [.. Enumerable.Range(0, 100_000).Select(i => "line " + i)];
        string[] changed = [.. old.Select((l, i) => i % 10 == 0 ? l + " changed" : l)];
        IReadOnlyList<DiffLine> lines = LineDiff.Compute(old, changed, Token);
        AssertRebuilds(old, changed, lines);
        Assert.Equal(20_000, lines.Count(l => l.Kind != DiffLineKind.Context));
    }

    [Fact]
    public void LineDiff_can_be_cancelled()
    {
        string[] left = [.. Enumerable.Range(0, 20_000).Select(i => "a" + i)];
        string[] right = [.. Enumerable.Range(0, 20_000).Select(i => "b" + i)];
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();

        Assert.ThrowsAny<OperationCanceledException>(() => LineDiff.Compute(left, right, cancelled.Token));
    }

    private static void AssertRebuilds(string[] left, string[] right, IReadOnlyList<DiffLine> lines)
    {
        Assert.Equal(left, lines.Where(l => l.Kind != DiffLineKind.Added).Select(l => l.Text));
        Assert.Equal(right, lines.Where(l => l.Kind != DiffLineKind.Removed).Select(l => l.Text));
    }

    private static IReadOnlyList<DiffHunk> Hunks(string[] left, string[] right) =>
        LineDiff.Hunks(LineDiff.Compute(left, right, CancellationToken.None), "x");

    private static string[] Words(string text) => text.Split(' ', StringSplitOptions.RemoveEmptyEntries);

    private static Compare Compare(string left, string right) => new() { Left = new FilePath(left), Right = new FilePath(right) };

    private static string[] Random(Random random) =>
        [.. Enumerable.Range(0, random.Next(0, 30)).Select(_ => ((char)('a' + random.Next(4))).ToString())];

    private static string[] Mutate(Random random, string[] lines)
    {
        var result = lines.ToList();
        for (int i = random.Next(1, 5); i > 0; i--)
        {
            if (result.Count > 0 && random.Next(2) == 0)
            {
                result.RemoveAt(random.Next(result.Count));
            }
            else
            {
                result.Insert(random.Next(result.Count + 1), "z" + random.Next(3));
            }
        }

        return [.. result];
    }

    private static int Lcs(string[] a, string[] b)
    {
        int[,] table = new int[a.Length + 1, b.Length + 1];
        for (int i = a.Length - 1; i >= 0; i--)
        {
            for (int j = b.Length - 1; j >= 0; j--)
            {
                table[i, j] = a[i] == b[j] ? table[i + 1, j + 1] + 1 : Math.Max(table[i + 1, j], table[i, j + 1]);
            }
        }

        return table[0, 0];
    }
}
