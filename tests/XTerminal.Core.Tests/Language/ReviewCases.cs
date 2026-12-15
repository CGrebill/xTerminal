using System.Diagnostics;
using XTerminal.Core.Language;

namespace XTerminal.Core.Tests.Language;

// Adversarial review of the M0 language (step 3). Three groups:
// - ReviewCases (Trait Review=Confirmed): a rule the spec states, broken by the implementation as
//   reviewed. Each test fails today.
// - ReviewCasesOpen (ReviewCasesOpen.cs, Trait Review=Decided): the expected behaviour was a design
//   call for the owner (AGENTS.md: don't settle a design question in code); D-078 decided each one.
// - ReviewGuards (Trait Review=Guard): robustness guards that pass today.
// Contexts come from the golden fixtures, changed per test (ReviewHost below).
[Trait("Review", "Confirmed")]
public sealed class ReviewCases
{
    // ---- The Enter rule: no ambiguous line auto-runs (§4.3) --------------------------------------

    // §4.1 Quoting: "A quoted token is always a literal value". Binder.Validate, Binder.Exists and the
    // strip treat any token equal to a special word as that special word, quoted or not, and ToForm
    // drops the quoting. `Delete "Last"` (meant: the folder .\Last) deletes block #12's 14 files; the
    // strip says "Last (#12, 14 files)" and the canonical text is `Delete Last`.
    [Theory]
    [InlineData("Delete \"Last\"", "Last\\")]
    [InlineData("Navigate \"Home\"", "Home\\")]
    [InlineData("Copy a.txt To \"Desktop\"", "Desktop\\")]
    public void Quoted_special_word_is_a_literal_value(string line, string entry)
    {
        ParseContext context = ReviewHost.Context(entries: [entry]);

        Interpretation result = ReviewHost.Language.Interpret(line, context);
        string canonical = ReviewHost.Language.ToCanonicalText(result.Top!.Form, context).Text!;
        Interpretation again = ReviewHost.Language.Interpret(canonical, context);

        Assert.False(ReviewHost.ResolvesSpecialWord(result), string.Join('\n', result.Strip));
        Assert.False(ReviewHost.ResolvesSpecialWord(again), $"{canonical}: {string.Join('\n', again.Strip)}");
    }

    // §4.3 Enter runs: "no collision: a special word, keyword or kind word that also names something that
    // exists". Binder.Exists answers No for every special word, so neither collision is ever seen. Home
    // is both a Navigate keyword and a special word.
    [Theory]
    [InlineData("Navigate Home", "Home\\")]
    [InlineData("Delete Last", "Last\\")]
    [InlineData("List Desktop", "Desktop\\")]
    public void Special_word_that_names_an_existing_folder_opens_the_chooser(string line, string entry)
    {
        Interpretation result = ReviewHost.Interpret(line, entries: [entry]);

        Assert.Equal(EnterAction.Chooser, result.Enter);
        Assert.Equal(ChooserReason.Collision, result.ChooserReason);
    }

    // §4.2 Existence: "Unknown (cold cache ...) counts as a possible collision ... Enter never waits and
    // never guesses." With a cold PATH cache, Resolver.ProgramReading treats Unknown as on PATH, and
    // source 5 beats the fuzzy chooser: the typo `Stauts` runs `Run Stauts`.
    [Theory]
    [InlineData("Stauts")]
    [InlineData("frobnicate now")]
    public void Head_with_unknown_PATH_existence_does_not_run_a_program(string line)
    {
        Interpretation result = ReviewHost.Interpret(line, programs: new ReviewHost.UnknownPrograms());

        Assert.NotEqual(EnterAction.Run, result.Enter);
    }

    // OP-08 (Accepted, AQ-69): `Watch <command line>` is "for read-only commands, Build and Test ...
    // never for Destructive commands". The inner line is never interpreted: Watch auto-runs a Destructive
    // line, a Modifies line, an incomplete line, the recorded Run tie and a keyword collision, and the
    // strip says ReadOnly.
    [Theory]
    [InlineData("list", "Watch Delete bin Permanently")]
    [InlineData("list", "Watch Delete bin")]
    [InlineData("list", "Watch Delete branch")]
    [InlineData("run-recorded-tie", "Watch Run app")]
    [InlineData("navigate-up-collision", "Watch Navigate Up")]
    public void Watch_does_not_auto_run_a_command_line_it_may_not_watch(string fixtureCase, string line)
    {
        Interpretation result = ReviewHost.Language.Interpret(line, LanguageTestHost.Context(GoldenFile.Current.Case(fixtureCase)));

        Assert.NotEqual(EnterAction.Run, result.Enter);
    }

    // AQ-78: a line with shell operators "gets a diagnostic, never silent argv". The tokenizer has no
    // backslash escapes, the Run tail is split by CommandLineToArgvW, and operator detection uses the
    // tokenizer: here the tokenizer sees one token, argv gets a lone `&&`, and Enter runs.
    [Fact]
    public void Operator_hidden_from_the_tokenizer_never_reaches_argv()
    {
        Interpretation result = ReviewHost.Interpret("Run git log \\\" && echo \\\"");

        Assert.NotEqual(EnterAction.Run, result.Enter);
        Assert.DoesNotContain(result.Choices.Append(result.Top).OfType<Candidate>(),
            c => c.Form.Get("Arguments") is IEnumerable<string> args && args.Contains("&&"));
    }

    // Same root cause, other direction. `Run git commit -m "fix \"a && b\""` is one argv argument, but the
    // tokenizer sees a standalone `&&`, so the operator chooser opens. Its only choice is the part before
    // `&&`, re-tokenized: `git commit -m 'fix "a'`. One more Enter commits a truncated message. (Whether
    // the line should run as typed is in ReviewCasesOpen.)
    [Fact]
    public void Operator_chooser_never_offers_a_truncated_argument()
    {
        Interpretation result = ReviewHost.Interpret("Run git commit -m \"fix \\\"a && b\\\"\"");

        Assert.DoesNotContain(result.Choices, c => c.Form.Get("Arguments") is IEnumerable<string> args && args.Contains("fix \"a"));
    }

    // §4.5: "Leftover tokens are never guessed or dropped"; teaching rows "map the flags people type". A
    // {Targets} capture takes the flag `-A` as a path, so `git add -A` auto-runs `Stage -A`.
    [Theory]
    [InlineData("git add -A")]
    [InlineData("git add -p")]
    public void A_flag_is_never_captured_as_a_spelling_value(string line)
    {
        Interpretation result = ReviewHost.Interpret(line);

        Assert.False(result.Enter == EnterAction.Run && result.Top?.Form.Id == "git.stage", result.Top?.Form.ToJson());
    }

    // ---- Validation (XT0108, XT0104) ----------------------------------------------------------------

    // §4.5 Validation: "kind, option and role words don't collide"; XT0104: an option can't equal a kind
    // word of its command word. Kind names are checked only against renamed options.
    [Fact]
    public void Kind_renamed_to_an_option_word_is_refused()
    {
        Assert.Throws<VocabularyException>(() => ReviewHost.Build("""{ "version": 1, "kinds": { "branch": { "name": "Permanently" } } }"""));
    }

    // ... and with that rename the default-word line `Delete Permanently bin` (files.delete, Destructive,
    // Confirm) runs git.delete-branch bin. "Every default-word line still resolves to the same id."
    [Fact]
    public void Default_word_line_keeps_its_id_when_a_kind_is_renamed()
    {
        Interpretation? result = ReviewHost.InterpretWith("""{ "version": 1, "kinds": { "branch": { "name": "Permanently" } } }""", "Delete Permanently bin");

        Assert.True(result is null || result.Top?.Form.Id == "files.delete", result?.Top?.Form.ToJson());
    }

    // Option user names are not validated at all (other options' default words, roles, special words,
    // kinds, reserved tokens).
    [Theory]
    [InlineData("""{ "version": 1, "options": { "Permanently": { "name": "Overwrite" } } }""")]
    [InlineData("""{ "version": 1, "options": { "Permanently": { "name": "Here" } } }""")]
    [InlineData("""{ "version": 1, "options": { "Overwrite": { "name": "To" } } }""")]
    public void Option_renamed_to_a_taken_word_is_refused(string user)
    {
        Assert.Throws<VocabularyException>(() => ReviewHost.Build(user));
    }

    // "The default word is always accepted as well" (§4.5). With Permanently renamed to Overwrite,
    // `Copy a.txt b.txt Overwrite` binds Destination = "Overwrite" and doesn't run.
    [Fact]
    public void Default_option_word_still_binds_whatever_the_user_renamed()
    {
        Interpretation? result = ReviewHost.InterpretWith("""{ "version": 1, "options": { "Permanently": { "name": "Overwrite" } } }""", "Copy a.txt b.txt Overwrite");

        Assert.True(result is null || (result.Enter == EnterAction.Run && result.Top?.Form.Id == "files.copy"), result?.Top?.Form.ToJson());
    }

    // Role renames overwrite the closed role table: To renamed In makes `In` a goal, so the default-word
    // line `Find "TODO" In src` no longer binds and auto-runs find.exe (`Run Find TODO In src`).
    [Fact]
    public void Role_renamed_to_another_role_word_is_refused()
    {
        Assert.Throws<VocabularyException>(() => ReviewHost.Build("""{ "version": 1, "roles": { "To": { "name": "In" } } }"""));
    }

    [Fact]
    public void Default_role_word_still_binds_whatever_the_user_renamed()
    {
        Interpretation? result = ReviewHost.InterpretWith("""{ "version": 1, "roles": { "To": { "name": "In" } } }""", "Find \"TODO\" In src");

        Assert.True(result is null || result.Top?.Form.Id == "files.find-text", result?.Top?.Form.ToJson());
    }

    // Build is documented to throw VocabularyException with the reasons. A user layer with a wrong JSON
    // shape (data\vocabulary.json is hand-edited, D-019) escapes as InvalidOperationException.
    [Theory]
    [InlineData("""{ "version": 1, "words": { "Zap": 5 } }""")]
    [InlineData("""{ "version": 1, "commands": { "git.status": "x" } }""")]
    [InlineData("""{ "version": 1, "commands": { "git.status": { "spellings": [ "gs" ] } } }""")]
    [InlineData("""{ "version": 1, "commands": { "git.status": { "name": 5 } } }""")]
    [InlineData("""{ "version": 1, "kinds": { "branch": "x" } }""")]
    [InlineData("""{ "version": 1, "packs": { "teaching.shell": "off" } }""")]
    public void Malformed_user_layer_throws_a_vocabulary_exception(string user)
    {
        Exception? thrown = Record.Exception(() => ReviewHost.Build(user));

        Assert.True(thrown is VocabularyException, thrown?.GetType().Name);
    }

    // ---- Paths (§3.3 Expansion in path values, AQ-61) ---------------------------------------------

    // "FilePath, FolderPath and PathPattern expand %VAR% and a leading ~ while binding ... stored forms
    // keep the translated form (~\src → Home\src)." Nothing was expanded: `Navigate ~` was "No folder `~`
    // here." ~\src and %VAR% (D-078 item 8) are in LanguageDecisionTests.cs.
    [Theory]
    [InlineData("Navigate ~")]
    [InlineData("List ~")]
    public void Leading_tilde_in_a_path_value_is_the_home_folder(string line)
    {
        Interpretation result = ReviewHost.Interpret(line);

        Assert.Equal(EnterAction.Run, result.Enter);
        Assert.DoesNotContain("~", result.Top!.Form.ToJson(), StringComparison.Ordinal);
    }

    // ---- Kind words (§4.1 Number) -------------------------------------------------------------------

    // "The other number is accepted as a kind spelling." OtherNumber("history") is "historys".
    [Fact]
    public void Plural_of_a_y_kind_is_accepted()
    {
        Interpretation result = ReviewHost.Interpret("Show histories");

        Assert.Equal("core.show-history", result.Top?.Form.Id);
        Assert.Equal(EnterAction.Run, result.Enter);
    }

    // ---- Stored forms (§4.10: rendering must round-trip) -------------------------------------------

    // Argv.Quote doesn't quote a lone operator, so the explicit form of `Run findstr ">" a.txt` is
    // `Run program findstr > a.txt`, which opens the operator chooser. The assignment renderer drops the
    // quotes `Set A="b c"` needs.
    [Theory]
    [InlineData("Run findstr \">\" a.txt")]
    [InlineData("Set A=\"b c\"")]
    public void Explicit_form_of_a_running_line_parses_back_to_the_same_form(string line)
    {
        ParseContext context = ReviewHost.Context();
        Interpretation result = ReviewHost.Language.Interpret(line, context);
        Assert.Equal(EnterAction.Run, result.Enter);

        string? rendered = ReviewHost.Language.ToCanonicalText(result.Top!.Form, context).Text;

        Assert.NotNull(rendered);
        Assert.Equal(result.Top.Form.ToJson(), ReviewHost.Language.Interpret(rendered, context).Top?.Form.ToJson());
        Assert.Equal(result.Top.Form.ToJson(), ReviewHost.Language.Interpret(result.Top.Text, context).Top?.Form.ToJson());
    }

    // When no rendering round-trips, RenderChecked returned its last attempt anyway. For a files.find form
    // whose pattern has a space (PathPattern declines quotes), that text is `Find my file*.cs`, which
    // auto-runs the program find.exe. History recall and library entries render stored forms. D-078: the
    // result fails and says why, so the caller reports it.
    [Fact]
    public void Canonical_text_never_reparses_to_a_different_runnable_command()
    {
        ParseContext context = ReviewHost.Context();
        var form = new CommandForm("files.find", [new("Pattern", "my file*.cs")], []);

        RenderResult rendered = ReviewHost.Language.ToCanonicalText(form, context);

        Assert.False(rendered.Succeeded, rendered.Text);
        Assert.Contains("files.find", rendered.Problem, StringComparison.Ordinal);
    }
}

/// <summary>Robustness guards; they pass against the implementation as reviewed.</summary>
[Trait("Review", "Guard")]
public sealed class ReviewGuards
{
    // Random tokens from the language's alphabet never throw, and ToCanonicalText never throws on what
    // Interpret produced.
    [Fact]
    public void Random_lines_never_throw_and_stay_fast()
    {
        string[] pieces =
        [
            "Delete", "branch", "Run", "program", "project", "Copy", "ToHere", "To", "Here", "Last", "Navigate", "Up", "Find", "Show",
            "Help", "Watch", "Test", "Set", "git", "status", "cd", "rm", "-rf", "-", "--", "/s", "#", "#12", "#1-#3", "Logs#2", "=",
            "A=b", "\"", "\"\"", "\"a b\"", "\"x", "x\"", "&&", "|", ">", "2>&1", ";", "&", "?", "*", "*.cs", "a.txt", "src", "src\\",
            "C:\\", "C:", "\\\\server\\share\\x", "..", ".", "~", "%PATH%", "$env:", "$env:X=1", "{", "}", "{X}", "→", "->", "\t", "\n",
            "é", "\u0000", "Permanently", "Preview", "Overwrite", "IncludeHidden", "Matching", "a:3", ":", "Erase", "Rerun", "sudo",
        ];
        var random = new Random(20261204);
        ParseContext context = ReviewHost.Context();
        var stopwatch = new Stopwatch();
        double worst = 0;
        string worstLine = string.Empty;
        for (int round = 0; round < 3000; round++)
        {
            int count = random.Next(0, 8);
            string line = string.Join(random.Next(3) == 0 ? "" : " ", Enumerable.Range(0, count).Select(_ => pieces[random.Next(pieces.Length)]));
            stopwatch.Restart();
            Interpretation result = ReviewHost.Language.Interpret(line, context);
            stopwatch.Stop();
            Assert.NotNull(result);
            double elapsed = stopwatch.Elapsed.TotalMilliseconds;

            // A slow line is timed again, best of 3, so a busy machine (other tests, CI) doesn't fail it.
            for (int retry = 0; retry < 2 && elapsed >= 250; retry++)
            {
                stopwatch.Restart();
                _ = ReviewHost.Language.Interpret(line, context);
                stopwatch.Stop();
                elapsed = Math.Min(elapsed, stopwatch.Elapsed.TotalMilliseconds);
            }

            if (round > 10 && elapsed > worst)
            {
                worst = elapsed;
                worstLine = line;
            }

            if (result.Top is { } top)
            {
                _ = ReviewHost.Language.ToCanonicalText(top.Form, context);
            }
        }

        Assert.True(worst < 250, $"worst line took {worst} ms: {worstLine}");
    }

    // A pasted multi-kilobyte line stays bounded. (`Navigate Up` × 2000 is in ReviewCasesOpen: it takes
    // ~1.5 s. `sudo` × 5000 overflows the stack and kills the process, so it is not a test; see the report.)
    [Theory]
    [InlineData("Delete ", "bin ")]
    [InlineData("Run git ", "x ")]
    [InlineData("frobnicate ", "a && ")]
    [InlineData("", "\"")]
    public void Long_lines_stay_fast(string prefix, string repeated)
    {
        string line = prefix + string.Concat(Enumerable.Repeat(repeated, 2000));
        var stopwatch = Stopwatch.StartNew();

        Interpretation result = ReviewHost.Interpret(line);

        Assert.NotNull(result);
        Assert.True(stopwatch.ElapsedMilliseconds < 1000, $"{stopwatch.ElapsedMilliseconds} ms");
    }
}

/// <summary>Contexts for the review cases: the golden fixture of the <c>list</c> case, changed per test.</summary>
internal static class ReviewHost
{
    public static readonly CommandLanguage Language = new();

    public static Interpretation Interpret(string line, IReadOnlyList<string>? entries = null, IProgramCache? programs = null) =>
        Language.Interpret(line, Context(entries, programs));

    public static ParseContext Context(IReadOnlyList<string>? entries = null, IProgramCache? programs = null)
    {
        GoldenCase golden = GoldenFile.Current.Case("list");
        ParseContext context = LanguageTestHost.Context(golden);
        if (entries is null && programs is null)
        {
            return context;
        }

        GoldenFixture fixture = golden.Fixture with { Entries = [.. golden.Fixture.Entries, .. entries ?? []] };
        HereSnapshot here = context.Here with { Paths = new FakeFileSystem(fixture), Programs = programs ?? context.Here.Programs };
        return context with { Here = here };
    }

    public static IVocabulary Build(string? userLayer, IReadOnlyList<string>? pluginPacks = null) =>
        VocabularySnapshot.Build(LanguageTestHost.Registry(), GoldenFile.Current.Packs, pluginPacks ?? [], userLayer);

    /// <summary>Interprets a line with a user layer, or returns null when the layer is refused (also correct).</summary>
    public static Interpretation? InterpretWith(string userLayer, string line)
    {
        IVocabulary vocabulary;
        try
        {
            vocabulary = Build(userLayer);
        }
        catch (VocabularyException)
        {
            return null;
        }

        return Language.Interpret(line, Context() with { Vocabulary = vocabulary });
    }

    /// <summary>True when the strip shows a special word's meaning: <c>Last (#12 ...)</c>, Home's folder, or <c>To Desktop</c>.</summary>
    public static bool ResolvesSpecialWord(Interpretation result) =>
        result.Strip.Any(s => s.Contains("#12", StringComparison.Ordinal) || s.Contains(@"C:\Users\me", StringComparison.Ordinal)
            || s.Contains("To Desktop", StringComparison.Ordinal));

    /// <summary>A cold PATH cache: nothing is known yet.</summary>
    public sealed class UnknownPrograms : IProgramCache
    {
        public Existence IsOnPath(string program) => Existence.Unknown;
    }
}
