using System.Diagnostics;
using XTerminal.Core.Language;

namespace XTerminal.Core.Tests.Language;

// Review cases that fail today but whose expected behaviour is a design call for the owner (AGENTS.md:
// don't settle a design question in code). Each states the direction the reviewer would expect and why
// the spec doesn't fix it. See ReviewCases.cs for the groups.
[Trait("Review", "Open")]
public sealed class ReviewCasesOpen
{
    // Step 4 skips each open case with the question for the owner, so the suite stays green. Many_keywords_stay_fast
    // was a plain defect (quadratic rebinding) and is fixed, so it runs.
    internal const string Owner = "Owner decision: ";

    // §4.5 says two plugins declaring the same *word or kind* both stay typable and the chooser opens,
    // "nothing is resolved by load order". For two plugin *spellings* (patterns or word spellings) the
    // first pack loaded wins and runs. The sentence covers command words and kinds, not spellings.
    [Fact(Skip = Owner + "do two plugin spellings with the same pattern open the chooser, like words and kinds?")]
    public void Two_plugin_packs_with_the_same_spelling_open_the_chooser()
    {
        const string first = """{ "pack": "plugin.a", "spellings": [ { "match": "zz", "id": "system.show-usage" } ] }""";
        const string second = """{ "pack": "plugin.b", "spellings": [ { "match": "zz", "id": "core.show-history" } ] }""";
        ParseContext context = ReviewHost.Context() with { Vocabulary = ReviewHost.Build(null, [first, second]) };

        Interpretation result = ReviewHost.Language.Interpret("zz", context);

        Assert.Equal(EnterAction.Chooser, result.Enter);
    }

    [Fact(Skip = Owner + "do two plugin word spellings with the same head open the chooser?")]
    public void Two_plugin_packs_with_the_same_word_spelling_open_the_chooser()
    {
        const string first = """{ "pack": "plugin.a", "words": { "Zap": "Status" } }""";
        const string second = """{ "pack": "plugin.b", "words": { "Zap": "Clear" } }""";
        ParseContext context = ReviewHost.Context() with { Vocabulary = ReviewHost.Build(null, [first, second]) };

        Interpretation result = ReviewHost.Language.Interpret("Zap", context);

        Assert.NotEqual(EnterAction.Run, result.Enter);
    }

    // §4.1 `Run` arguments: pasted `git commit -m "fix \"x\""` behaves as elsewhere and quoted operators
    // pass through. Argv reads `fix "a && b"` as one argument, so the reviewer expects a run; but the
    // tokenizer (no backslash escapes) is what §4.1 Quoting specifies for the rest of the language.
    [Fact(Skip = Owner + "which quoting rule decides operators in a Run tail? Today the line opens the chooser with no parts.")]
    public void Escaped_quote_around_an_operator_in_a_Run_tail_runs_as_one_argument()
    {
        Interpretation result = ReviewHost.Interpret("Run git commit -m \"fix \\\"a && b\\\"\"");

        Assert.Equal(EnterAction.Run, result.Enter);
        Assert.Equal(["commit", "-m", "fix \"a && b\""], (IEnumerable<string>)result.Top!.Form.Get("Arguments")!);
    }

    // AQ-78 lists `2>&1`; a standalone `2>` or `1>` is the same redirect and reaches argv silently. The
    // spec's operator list is literal.
    [Theory(Skip = Owner + "add 1> and 2> to AQ-78's operator list?")]
    [InlineData("Run dotnet build 2> err.txt")]
    [InlineData("Run dotnet build 1> out.txt")]
    public void Standalone_numbered_redirect_is_flagged(string line)
    {
        Interpretation result = ReviewHost.Interpret(line);

        Assert.NotEqual(EnterAction.Run, result.Enter);
    }

    // A reference to a block that isn't in the Console binds and runs (`Undo #999`, `Run #999`). IBlockCache
    // is a sync cache (§3.3 Validation), but §4.2 says existence is never consulted for a single-reading
    // command and no parameter declares [MustExist].
    [Theory(Skip = Owner + "§4.2 says single-reading commands never consult existence; should BlockRef declare [MustExist]?")]
    [InlineData("Undo #999")]
    [InlineData("Run #999")]
    public void Reference_to_a_missing_block_does_not_run(string line)
    {
        Interpretation result = ReviewHost.Interpret(line);

        Assert.NotEqual(EnterAction.Run, result.Enter);
    }

    // §4.5: "imported, pack and plugin spellings keep the arrow". A user setting a pack's arrow to never
    // could hide it only where allowed; instead every non-ReadOnly row fails XT0108 and the whole
    // Vocabulary refuses to build. Refusing the setting may be the intent; failing everything isn't.
    [Fact(Skip = Owner + "is a user's pack-level arrow: never refused, ignored for non-ReadOnly rows, or allowed?")]
    public void Pack_arrow_set_to_never_keeps_the_arrow_on_rows_that_change_things()
    {
        ParseContext context = ReviewHost.Context() with { Vocabulary = ReviewHost.Build("""{ "version": 1, "packs": { "teaching.shell": { "arrow": "never" } } }""") };

        Interpretation result = ReviewHost.Language.Interpret("rm bin", context);

        Assert.NotNull(result.Top?.Arrow);
    }

    // §4.5 Clashes between sources: "If an update adds a built-in word equal to a user word ... the other
    // row is flagged: it gets a notice and stays reachable". Build can't tell an update from a rename and
    // throws, so after such an update the whole Vocabulary fails to load. The M0 API has no notice channel.
    [Fact(Skip = Owner + "flagging needs a notice channel and a way to tell an update from a rename; M1 Vocabulary work.")]
    public void Update_that_adds_a_users_word_flags_the_row_instead_of_failing()
    {
        IVocabulary vocabulary = ReviewHost.Build("""{ "version": 1, "commands": { "git.status": { "name": "Restore" } } }""");

        Interpretation result = ReviewHost.Language.Interpret("Restore", ReviewHost.Context() with { Vocabulary = vocabulary });

        Assert.Equal("project.restore", result.Top?.Form.Id);
    }

    // A capture-only head (`{Targets}`) matches every line. As a user or plugin spelling it outranks
    // "existing path", so typing the folder name `bin` deletes it. §4.5 refuses reserved tokens but doesn't
    // say a pattern's head must be a literal word.
    [Fact(Skip = Owner + "must a spelling pattern start with a literal word?")]
    public void Spelling_whose_head_is_a_capture_is_refused()
    {
        Assert.Throws<VocabularyException>(() => ReviewHost.Build("""{ "version": 1, "commands": { "files.delete": { "spellings": [ { "match": "{Targets}" } ] } } }"""));
    }

    // Keyword collisions rebind the whole line once per keyword token: `Navigate Up` × 2000 takes ~1.5 s
    // (quadratic). No budget is set for pasted lines; §4.3's 2 ms is per keystroke.
    [Fact]
    public void Many_keywords_stay_fast()
    {
        string line = "Navigate " + string.Concat(Enumerable.Repeat("Up ", 2000));
        var stopwatch = Stopwatch.StartNew();

        _ = ReviewHost.Interpret(line);

        Assert.True(stopwatch.ElapsedMilliseconds < 200, $"{stopwatch.ElapsedMilliseconds} ms");
    }
}
