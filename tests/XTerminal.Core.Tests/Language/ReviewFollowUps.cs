using System.Diagnostics;
using XTerminal.Core.Language;

namespace XTerminal.Core.Tests.Language;

/// <summary>Step 4 follow-ups to the adversarial review: the edges next to each fixed finding, and the stack guard that
/// couldn't be a test before the fix.</summary>
[Trait("Review", "FollowUp")]
public sealed class ReviewFollowUps
{
    // Finding 1, other side: special words are resolved only by path values, so a commit message "Last" is text.
    [Fact]
    public void Special_word_in_a_text_value_is_text()
    {
        Interpretation result = ReviewHost.Interpret("Commit \"Last\"");

        Assert.Equal("git.commit", result.Top?.Form.Id);
        Assert.Equal("Last", result.Top!.Form.Get("Message"));
        Assert.False(ReviewHost.ResolvesSpecialWord(result), string.Join('\n', result.Strip));
    }

    // ... and a package named Last is still checked against the package cache ([MustExist]).
    [Fact]
    public void Special_word_in_a_package_value_is_checked()
    {
        Interpretation result = ReviewHost.Interpret("Remove Last");

        Assert.NotEqual(EnterAction.Run, result.Enter);
        Assert.Contains(result.Diagnostics, d => d.Code == "NotFound");
    }

    // Finding 1: the literal form is stored as .\Last, which renders and parses back unchanged (§4.10).
    [Fact]
    public void Quoted_special_word_is_stored_as_a_relative_path()
    {
        ParseContext context = ReviewHost.Context(entries: ["Last\\"]);

        Interpretation result = ReviewHost.Language.Interpret("Delete \"Last\"", context);

        Assert.Equal([""".\Last"""], (IEnumerable<string>)result.Top!.Form.Get("Targets")!);
        Assert.Equal("""Delete .\Last""", ReviewHost.Language.ToCanonicalText(result.Top.Form, context).Text);
    }

    // Finding 2 through a spelling: the leftover tokens of `cd` and `rm` bind like a command's, collisions included.
    [Theory]
    [InlineData("cd Up", "Up\\")]
    [InlineData("rm Last", "Last\\")]
    public void Spelling_with_a_colliding_word_opens_the_chooser(string line, string entry)
    {
        Interpretation result = ReviewHost.Interpret(line, entries: [entry]);

        Assert.Equal(EnterAction.Chooser, result.Enter);
        Assert.Equal(ChooserReason.Collision, result.ChooserReason);
    }

    // Finding 3: a line Watch may repeat still runs.
    [Theory]
    [InlineData("Watch Test")]
    [InlineData("Watch Status")]
    public void Watch_runs_a_line_it_may_repeat(string line)
    {
        Interpretation result = ReviewHost.Interpret(line);

        Assert.Equal(EnterAction.Run, result.Enter);
        Assert.Equal("core.watch", result.Top?.Form.Id);
    }

    // Finding 4: with a cold PATH cache the program reading is offered, not dropped and not run.
    [Fact]
    public void Program_with_unknown_existence_is_offered_in_the_chooser()
    {
        Interpretation result = ReviewHost.Interpret("frobnicate now", programs: new ReviewHost.UnknownPrograms());

        Assert.Equal(EnterAction.Chooser, result.Enter);
        Assert.Contains(result.Choices, c => c.Form.Id == "core.run-program");
    }

    // Nit: "Remember this choice" needs something to remember.
    [Fact]
    public void Empty_chooser_offers_no_remember()
    {
        Interpretation result = ReviewHost.Interpret("zqzqzq");

        Assert.Empty(result.Choices);
        Assert.False(result.RememberOffered);
    }

    // Nit: a spelling whose args and capture name the same parameter is refused instead of overwriting the typed value.
    [Fact]
    public void Spelling_that_sets_a_parameter_twice_is_refused()
    {
        Assert.Throws<VocabularyException>(() => ReviewHost.Build(
            """{ "version": 1, "commands": { "files.delete": { "spellings": [ { "match": "nuke {Targets}", "args": { "Targets": "5" } } ] } } }"""));
    }

    // Finding 7: renaming a role to another word of the same role is allowed; the default word still binds.
    [Fact]
    public void Role_renamed_within_its_role_keeps_the_default_word()
    {
        Interpretation? result = ReviewHost.InterpretWith("""{ "version": 1, "roles": { "To": { "name": "Into" } } }""", "Copy a.txt To src");

        Assert.Equal("files.copy", result?.Top?.Form.Id);
        Assert.Equal(EnterAction.Run, result!.Enter);
    }

    // Finding 8 kept the arrow modes of §4.5: Inherit is one of them.
    [Fact]
    public void Inherit_arrow_still_builds()
    {
        _ = ReviewHost.Build("""{ "version": 1, "commands": { "git.status": { "spellings": [ { "match": "gs", "arrow": "inherit" } ] } } }""");
    }

    // The stack guard the reviewer couldn't commit: teaching rows nest suggestions at most a few levels deep.
    [Fact]
    public void Long_teaching_paste_does_not_exhaust_the_stack()
    {
        string line = string.Concat(Enumerable.Repeat("sudo ", 5000));
        var stopwatch = Stopwatch.StartNew();

        Interpretation result = ReviewHost.Interpret(line);

        Assert.Equal(ChooserReason.Teaching, result.ChooserReason);
        Assert.True(stopwatch.ElapsedMilliseconds < 1000, $"{stopwatch.ElapsedMilliseconds} ms");
    }
}
