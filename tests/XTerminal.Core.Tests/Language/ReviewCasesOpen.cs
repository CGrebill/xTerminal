using System.Diagnostics;
using XTerminal.Core.Language;

namespace XTerminal.Core.Tests.Language;

// Review cases whose expected behaviour was a design call for the owner (AGENTS.md: don't settle a design question
// in code). They were skipped with the question as the skip reason; D-078 answered them, and each now asserts that
// answer. The item of D-078 is named above each case. See ReviewCases.cs for the groups.
[Trait("Review", "Decided")]
public sealed class ReviewCasesOpen
{
    // D-078 item 1: two plugin packs that define the same spelling open the chooser. Nothing depends on load order.
    [Fact]
    public void Two_plugin_packs_with_the_same_spelling_open_the_chooser()
    {
        const string first = """{ "pack": "plugin.a", "spellings": [ { "match": "zz", "id": "system.show-usage" } ] }""";
        const string second = """{ "pack": "plugin.b", "spellings": [ { "match": "zz", "id": "core.show-history" } ] }""";
        ParseContext context = ReviewHost.Context() with { Vocabulary = ReviewHost.Build(null, [first, second]) };

        Interpretation result = ReviewHost.Language.Interpret("zz", context);

        Assert.Equal(EnterAction.Chooser, result.Enter);
        Assert.Contains(result.Choices, c => c.Form.Id == "system.show-usage");
        Assert.Contains(result.Choices, c => c.Form.Id == "core.show-history");
    }

    // D-078 item 1, for word spellings.
    [Fact]
    public void Two_plugin_packs_with_the_same_word_spelling_open_the_chooser()
    {
        const string first = """{ "pack": "plugin.a", "words": { "Zap": "Status" } }""";
        const string second = """{ "pack": "plugin.b", "words": { "Zap": "Clear" } }""";
        ParseContext context = ReviewHost.Context() with { Vocabulary = ReviewHost.Build(null, [first, second]) };

        Interpretation result = ReviewHost.Language.Interpret("Zap", context);

        Assert.Equal(EnterAction.Chooser, result.Enter);
        Assert.Contains(result.Choices, c => c.Form.Id == "git.status");
        Assert.Contains(result.Choices, c => c.Form.Id == "console.clear");
    }

    // D-078 item 2: an operator inside an escaped quote in a Run tail still opens the chooser, with no parts. Safe
    // beats clever: the language's quotes and the argv rules disagree about this line.
    [Fact]
    public void Escaped_quote_around_an_operator_in_a_Run_tail_opens_the_chooser_with_no_parts()
    {
        Interpretation result = ReviewHost.Interpret("Run git commit -m \"fix \\\"a && b\\\"\"");

        Assert.Equal(EnterAction.Chooser, result.Enter);
        Assert.Equal(ChooserReason.ShellOperators, result.ChooserReason);
        Assert.Empty(result.Choices);
    }

    // D-078 item 2: the two quoting rules can find the same number of operators, or even the same operators, at
    // different places. Parts are offered only when both find the same operators at the same places.
    [Theory]
    [InlineData("Run git \"x\\\" && y\" || echo")]
    [InlineData("Run a \"b\\\" && c\" && d")]
    public void Operators_the_two_quoting_rules_place_differently_open_the_chooser_with_no_parts(string line)
    {
        Interpretation result = ReviewHost.Interpret(line);

        Assert.Equal(EnterAction.Chooser, result.Enter);
        Assert.Equal(ChooserReason.ShellOperators, result.ChooserReason);
        Assert.Empty(result.Choices);
    }

    // D-078 item 3: 1> and 2> join AQ-78's operator list.
    [Theory]
    [InlineData("Run dotnet build 2> err.txt")]
    [InlineData("Run dotnet build 1> out.txt")]
    public void Standalone_numbered_redirect_is_flagged(string line)
    {
        Interpretation result = ReviewHost.Interpret(line);

        Assert.Equal(EnterAction.Chooser, result.Enter);
        Assert.Equal(ChooserReason.ShellOperators, result.ChooserReason);
    }

    // D-078 item 4: block references must exist. `Undo #999` is a diagnostic, not a run.
    [Theory]
    [InlineData("Undo #999")]
    [InlineData("Run #999")]
    [InlineData("Undo Logs#999")]
    [InlineData("Undo #12-#999")]
    public void Reference_to_a_missing_block_does_not_run(string line)
    {
        Interpretation result = ReviewHost.Interpret(line);

        Assert.NotEqual(EnterAction.Run, result.Enter);
        Assert.Contains(result.Diagnostics, d => d.Code == "NotFound" && d.Message == "There is no block #999.");
    }

    // D-078 item 5: a pack-level "arrow": "never" is valid. Pack spellings keep the arrow on rows that change things
    // (§4.5), and lose it on ReadOnly rows.
    [Fact]
    public void Pack_arrow_set_to_never_keeps_the_arrow_on_rows_that_change_things()
    {
        ParseContext context = ReviewHost.Context() with { Vocabulary = ReviewHost.Build("""{ "version": 1, "packs": { "teaching.shell": { "arrow": "never" } } }""") };

        Interpretation changes = ReviewHost.Language.Interpret("rm bin", context);
        Interpretation reads = ReviewHost.Language.Interpret("ls", context);

        Assert.NotNull(changes.Top?.Arrow);
        Assert.Equal("files.list", reads.Top?.Form.Id);
        Assert.Null(reads.Top?.Arrow);
    }

    // D-078 item 6: when an update adds a default word equal to a user's word, the row is flagged and the default
    // word wins. Until the Settings panel brings the notice channel (M1), the flag is in IVocabulary.Notices, which
    // `Show diagnostics` reports.
    [Fact]
    public void Update_that_adds_a_users_word_flags_the_row_instead_of_failing()
    {
        IVocabulary vocabulary = ReviewHost.Build("""{ "version": 1, "commands": { "git.status": { "name": "Restore" } } }""");
        ParseContext context = ReviewHost.Context() with { Vocabulary = vocabulary };

        Interpretation result = ReviewHost.Language.Interpret("Restore", context);

        Assert.Equal("project.restore", result.Top?.Form.Id);
        Assert.Equal("git.status", ReviewHost.Language.Interpret("Status", context).Top?.Form.Id);
        Assert.Equal("Status", vocabulary.WordFor("git.status"));
        Assert.Contains(vocabulary.Notices, n => n.Contains("'Restore'", StringComparison.Ordinal) && n.Contains("git.status", StringComparison.Ordinal));
    }

    // D-078 item 7: a spelling pattern must start with a literal word. A capture-only head is a validation error.
    [Fact]
    public void Spelling_whose_head_is_a_capture_is_refused()
    {
        Assert.Throws<VocabularyException>(() => ReviewHost.Build("""{ "version": 1, "commands": { "files.delete": { "spellings": [ { "match": "{Targets}" } ] } } }"""));
    }

    // Keyword collisions rebind the whole line once per keyword token: `Navigate Up` × 2000 took ~1.5 s
    // (quadratic). It was a plain defect, fixed in step 4, so it was never an owner decision.
    [Fact]
    public void Many_keywords_stay_fast()
    {
        string line = "Navigate " + string.Concat(Enumerable.Repeat("Up ", 2000));
        var stopwatch = Stopwatch.StartNew();

        _ = ReviewHost.Interpret(line);

        Assert.True(stopwatch.ElapsedMilliseconds < 200, $"{stopwatch.ElapsedMilliseconds} ms");
    }
}
