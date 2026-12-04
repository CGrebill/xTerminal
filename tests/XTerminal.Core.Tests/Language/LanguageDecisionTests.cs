using System.Text.RegularExpressions;
using XTerminal.Core.Language;
using XTerminal.Extensibility;

namespace XTerminal.Core.Tests.Language;

/// <summary>D-078 items that the review cases in <c>ReviewCasesOpen.cs</c> don't cover. The fixture is the golden
/// <c>app</c> folder: Here is <c>C:\src\app</c>, Home is <c>C:\Users\me</c>.</summary>
[Trait("Decision", "D-078")]
public sealed partial class LanguageDecisionTests
{
    private static ParseContext Context(params string[] entries) => ReviewHost.Context(entries: entries);

    // ---- Item 1: plugin packs that spell the same thing open the chooser, in any load order ------------------

    private const string _rowA = """{ "pack": "plugin.a", "spellings": [ { "match": "zz", "id": "system.show-usage" } ] }""";
    private const string _rowB = """{ "pack": "plugin.b", "spellings": [ { "match": "zz", "id": "core.show-history" } ] }""";
    private const string _wordA = """{ "pack": "plugin.a", "words": { "zz": "Status" } }""";
    private const string _wordB = """{ "pack": "plugin.b", "words": { "zz": "Clear" } }""";
    private const string _kindA = """{ "pack": "plugin.a", "kinds": { "Show": { "twig": "branches" } } }""";
    private const string _kindB = """{ "pack": "plugin.b", "kinds": { "Show": { "twig": "commits" } } }""";

    public static TheoryData<string, string, string, string, string> PackClashes => new()
    {
        { _rowA, _rowB, "zz", "system.show-usage", "core.show-history" },
        { _rowB, _rowA, "zz", "system.show-usage", "core.show-history" },
        { _wordA, _wordB, "zz", "git.status", "console.clear" },
        { _wordB, _wordA, "zz", "git.status", "console.clear" },
        { _wordA, _rowB, "zz", "git.status", "core.show-history" },
        { _rowB, _wordA, "zz", "git.status", "core.show-history" },
        { _kindA, _kindB, "Show twig", "git.show-branches", "git.show-commits" },
        { _kindB, _kindA, "Show twig", "git.show-branches", "git.show-commits" },
    };

    [Theory]
    [MemberData(nameof(PackClashes))]
    public void Two_plugin_packs_that_spell_a_line_differently_open_the_chooser_in_either_order(
        string first, string second, string line, string one, string other)
    {
        ParseContext context = Context() with { Vocabulary = ReviewHost.Build(null, [first, second]) };

        Interpretation result = ReviewHost.Language.Interpret(line, context);

        Assert.Equal(EnterAction.Chooser, result.Enter);
        Assert.Equal(ChooserReason.Tie, result.ChooserReason);
        Assert.Contains(result.Choices, c => c.Form.Id == one);
        Assert.Contains(result.Choices, c => c.Form.Id == other);
    }

    // One pack's own word spelling and row for the same head are the author's choice, not a clash.
    [Fact]
    public void Word_spelling_and_row_of_one_pack_do_not_clash()
    {
        const string pack = """{ "pack": "plugin.a", "words": { "zz": "Status" }, "spellings": [ { "match": "zz", "id": "core.show-history" } ] }""";
        ParseContext context = Context() with { Vocabulary = ReviewHost.Build(null, [pack]) };

        Interpretation result = ReviewHost.Language.Interpret("zz", context);

        Assert.Equal(EnterAction.Run, result.Enter);
    }

    // ---- Item 5: only a pack-level never is valid; a pack row may not hide the arrow of a change (§4.5) -----

    // A plugin pack's own top-level never (not the user's packs override): ReadOnly readings lose the arrow, readings
    // that change things keep it, through rows and word spellings alike.
    [Theory]
    [InlineData("lsq", false)]
    [InlineData("rmq bin", true)]
    [InlineData("Wipe bin", true)]
    public void Plugin_pack_with_arrow_never_hides_it_only_on_ReadOnly_readings(string line, bool arrow)
    {
        const string pack = """
            { "pack": "plugin.quiet", "arrow": "never", "words": { "Wipe": "Delete" },
              "spellings": [ { "match": "lsq", "id": "files.list" }, { "match": "rmq {Targets}", "id": "files.delete" } ] }
            """;
        ParseContext context = Context() with { Vocabulary = ReviewHost.Build(null, [pack]) };

        Interpretation result = ReviewHost.Language.Interpret(line, context);

        Assert.Equal(EnterAction.Run, result.Enter);
        Assert.Equal(arrow, result.Top!.Arrow is not null);
    }

    [Fact]
    public void Pack_row_that_hides_the_arrow_of_a_change_is_refused()
    {
        const string pack = """{ "pack": "plugin.quiet", "spellings": [ { "match": "nuke", "id": "files.delete", "arrow": "never" } ] }""";

        Assert.Throws<VocabularyException>(() => ReviewHost.Build(null, [pack]));
    }

    // ---- Item 7: a spelling must start with a literal word, in a plugin pack too ----------------------------

    [Fact]
    public void Plugin_row_whose_head_is_a_capture_is_refused()
    {
        const string pack = """{ "pack": "plugin.c", "spellings": [ { "match": "{Targets} gone", "id": "files.delete" } ] }""";

        VocabularyException error = Assert.Throws<VocabularyException>(() => ReviewHost.Build(null, [pack]));
        Assert.Contains(error.Problems, p => p.Contains("must start with a literal word", StringComparison.Ordinal));
    }

    // ---- Item 8: ~ and %VAR% in path values (AQ-61) -------------------------------------------------------

    [Fact]
    public void Tilde_path_binds_under_Home_and_the_strip_shows_where()
    {
        Interpretation result = ReviewHost.Language.Interpret(@"Navigate ~\src", Context(@"C:\Users\me\src\"));

        Assert.Equal(EnterAction.Run, result.Enter);
        Assert.Equal(@"Home\src", result.Top!.Form.Get("Target"));
        Assert.Contains(@"folder Home\src (C:\Users\me\src)", result.Strip[0], StringComparison.Ordinal);
    }

    [Fact]
    public void Tilde_path_and_Home_path_store_the_same_form()
    {
        ParseContext context = Context(@"C:\Users\me\src\");

        string tilde = ReviewHost.Language.Interpret("Navigate ~/src", context).Top!.Form.ToJson();
        string home = ReviewHost.Language.Interpret(@"Navigate Home\src", context).Top!.Form.ToJson();

        Assert.Equal(home, tilde);
    }

    [Fact]
    public void Home_path_that_does_not_exist_is_not_found_under_Home_and_the_strip_shows_where()
    {
        Interpretation result = ReviewHost.Language.Interpret(@"Navigate ~\nope", Context());

        Assert.NotEqual(EnterAction.Run, result.Enter);
        Assert.Contains(@"Home\nope (C:\Users\me\nope)", result.Strip[0], StringComparison.Ordinal);
        Assert.Contains(result.Diagnostics, d => d.Code == "NotFound" && d.Message == @"No folder `Home\nope` at C:\Users\me\nope.");
    }

    // Typed Home\src means the folder under Home; when .\Home\src exists too, the chooser opens (§4.3 collision).
    [Fact]
    public void Home_path_that_also_exists_under_Here_opens_the_chooser()
    {
        ParseContext context = Context(@"Home\src\", @"C:\Users\me\src\");

        Interpretation typed = ReviewHost.Language.Interpret(@"Delete Home\src", context);
        Interpretation tilde = ReviewHost.Language.Interpret(@"Navigate ~\src", context);

        Assert.Equal(EnterAction.Chooser, typed.Enter);
        Assert.Equal(ChooserReason.Collision, typed.ChooserReason);
        Assert.Contains(typed.Choices, c => c.Form.ToJson().Contains(@".\\Home\\src", StringComparison.Ordinal));
        Assert.Equal(EnterAction.Run, tilde.Enter);
    }

    // Only the literal folder exists: a special-word prefix, in any casing, still never auto-runs either reading (§4.3).
    [Theory]
    [InlineData(@"Delete Home\src", @"Home\src\")]
    [InlineData(@"Navigate Home\src", @"Home\src\")]
    [InlineData(@"Navigate home\src", @"Home\src\")]
    [InlineData(@"Delete Desktop\old", @"Desktop\old\")]
    public void Special_word_prefix_that_exists_here_opens_the_chooser(string line, string entry)
    {
        Interpretation result = ReviewHost.Language.Interpret(line, Context(entry));

        Assert.Equal(EnterAction.Chooser, result.Enter);
        Assert.Equal(ChooserReason.Collision, result.ChooserReason);
    }

    // A quoted path that starts with a special word is a literal relative path, like a quoted special word.
    [Fact]
    public void Quoted_path_that_starts_with_a_special_word_is_relative()
    {
        ParseContext context = Context(@"Home\src\");

        Interpretation result = ReviewHost.Language.Interpret("""Navigate "Home\src" """, context);

        Assert.Equal(EnterAction.Run, result.Enter);
        Assert.Equal(@".\Home\src", result.Top!.Form.Get("Target"));
    }

    [Fact]
    public void Percent_variable_expands_from_the_session_environment()
    {
        ParseContext context = Context(@"C:\Users\me\src\") with
        {
            Environment = new Dictionary<string, string> { ["USERPROFILE"] = @"C:\Users\me" },
        };

        Interpretation result = ReviewHost.Language.Interpret(@"Navigate %userprofile%\src", context);

        Assert.Equal(EnterAction.Run, result.Enter);
        Assert.Equal(@"C:\Users\me\src", result.Top!.Form.Get("Target"));
        Assert.Contains(@"C:\Users\me\src", result.Strip[0], StringComparison.Ordinal);
    }

    [Fact]
    public void Unknown_percent_variable_stays_as_written()
    {
        Interpretation result = ReviewHost.Language.Interpret("List %NOPE%", Context());

        Assert.Equal("%NOPE%", result.Top!.Form.Get("Folder"));
    }

    [Fact]
    public void Percent_variable_in_text_is_text()
    {
        ParseContext context = Context() with { Environment = new Dictionary<string, string> { ["USERPROFILE"] = @"C:\Users\me" } };

        Interpretation result = ReviewHost.Language.Interpret("""Commit "%USERPROFILE%" """, context);

        Assert.Equal("%USERPROFILE%", result.Top!.Form.Get("Message"));
    }

    // §4.1: a token that a quote took part in is a literal value, so %NAME% and ~ never expand in it.
    [Theory]
    [InlineData("""Navigate "%USERPROFILE%\src" """, @"%USERPROFILE%\src")]
    [InlineData("""Navigate %USERPROFILE%"\src" """, @"%USERPROFILE%\src")]
    [InlineData("""Navigate "~" """, "~")]
    [InlineData("""Navigate "~\src" """, @"~\src")]
    [InlineData("""Navigate ~"\src" """, @"~\src")]
    public void Quoted_path_is_literal_and_never_expands(string line, string target)
    {
        ParseContext context = Context(@"C:\Users\me\src\") with
        {
            Environment = new Dictionary<string, string> { ["USERPROFILE"] = @"C:\Users\me" },
        };

        Interpretation result = ReviewHost.Language.Interpret(line, context);

        Assert.NotEqual(EnterAction.Run, result.Enter);
        Assert.Equal(target, result.Top!.Form.Get("Target"));
    }

    // A stored literal %NAME% path renders as text that reads back to it, also when the variable is set.
    [Fact]
    public void Literal_percent_path_renders_back_while_the_variable_is_set()
    {
        ParseContext context = Context(@"%TEMP%\", @"C:\Temp\") with { Environment = new Dictionary<string, string> { ["TEMP"] = @"C:\Temp" } };
        var form = new CommandForm("core.navigate", [new("Target", "%TEMP%")], []);

        RenderResult rendered = ReviewHost.Language.ToCanonicalText(form, context);

        Assert.True(rendered.Succeeded, rendered.Problem);
        Assert.Equal(form.ToJson(), ReviewHost.Language.Interpret(rendered.Text, context).Top?.Form.ToJson());
        Assert.Equal(@"C:\Temp", ReviewHost.Language.Interpret("Navigate %TEMP%", context).Top?.Form.Get("Target"));
    }

    // ---- Item 9: rendering can fail; ~ and Home store the same form ---------------------------------------

    [Fact]
    public void Tilde_and_Home_store_the_same_form_and_render_back()
    {
        ParseContext context = Context();
        CommandForm tilde = ReviewHost.Language.Interpret("Navigate ~", context).Top!.Form;

        RenderResult rendered = ReviewHost.Language.ToCanonicalText(tilde, context);

        Assert.Equal(ReviewHost.Language.Interpret("Navigate Home", context).Top!.Form.ToJson(), tilde.ToJson());
        Assert.True(rendered.Succeeded, rendered.Problem);
        Assert.Equal("Navigate Home", rendered.Text);
    }

    [Fact]
    public void Form_of_an_unknown_command_does_not_render()
    {
        RenderResult rendered = ReviewHost.Language.ToCanonicalText(new CommandForm("nowhere.nothing", [], []), Context());

        Assert.False(rendered.Succeeded);
        Assert.NotNull(rendered.Problem);
    }

    // ---- Item 10: the strip shows reversibility -----------------------------------------------------------

    [Theory]
    [InlineData("Delete bin", "· Modifies · Undoable · Preview")]
    [InlineData("Delete bin Permanently", "· Destructive · Can't be undone · Preview")]
    [InlineData("Push", "· Modifies · Can't be undone · Preview")]
    public void Strip_shows_whether_the_change_can_be_undone(string line, string ending)
    {
        Interpretation result = ReviewHost.Interpret(line);

        Assert.EndsWith(ending, result.Strip[0], StringComparison.Ordinal);
    }

    [Fact]
    public void Strip_of_a_ReadOnly_command_says_nothing_about_undo()
    {
        Interpretation result = ReviewHost.Interpret("Status");

        Assert.DoesNotContain("undo", result.Strip[0], StringComparison.OrdinalIgnoreCase);
    }

    // ---- Item 11: Severity lives in Extensibility ---------------------------------------------------------

    [Fact]
    public void Severity_is_an_extensibility_type()
    {
        Assert.Equal(typeof(Safety).Assembly, typeof(Severity).Assembly);
    }

    // ---- Item 12: flag case, partly quoted tokens, Watch --------------------------------------------------

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Spelling_flags_match_exactly_unless_the_row_ignores_case(bool ignoreCase)
    {
        string pack = $$"""{ "pack": "plugin.windows", "spellings": [ { "match": "lsx", "id": "files.list", "ignoreCase": {{(ignoreCase ? "true" : "false")}}, "flags": { "-a": "IncludeHidden" } } ] }""";
        ParseContext context = Context() with { Vocabulary = ReviewHost.Build(null, [pack]) };

        Interpretation result = ReviewHost.Language.Interpret("lsx -A", context);

        if (ignoreCase)
        {
            Assert.Equal(EnterAction.Run, result.Enter);
            Assert.Equal(true, result.Top!.Form.Get("IncludeHidden"));
        }
        else
        {
            Assert.NotEqual(EnterAction.Run, result.Enter);
            Assert.NotEqual("files.list", result.Top?.Form.Id);
        }
    }

    // Flag literals in the pattern and the accepted map follow the row's case rule too, row by row in one pack.
    [Theory]
    [InlineData("fsi /s foo", true)]
    [InlineData("fsc /s foo", false)]
    [InlineData("fsc /S foo", true)]
    [InlineData("rmi bin -R", true)]
    [InlineData("rmc bin -R", false)]
    [InlineData("rmc bin -r", true)]
    public void Pattern_and_accepted_flags_follow_the_rows_case_rule(string line, bool runs)
    {
        const string pack = """
            { "pack": "plugin.windows", "spellings": [
              { "match": "fsi /S {Text}", "id": "files.find-text", "ignoreCase": true },
              { "match": "fsc /S {Text}", "id": "files.find-text" },
              { "match": "rmi {Targets}", "id": "files.delete", "ignoreCase": true, "accepted": { "-r": "Delete always removes a folder with its contents." } },
              { "match": "rmc {Targets}", "id": "files.delete", "accepted": { "-r": "Delete always removes a folder with its contents." } } ] }
            """;
        ParseContext context = Context() with { Vocabulary = ReviewHost.Build(null, [pack]) };

        Interpretation result = ReviewHost.Language.Interpret(line, context);

        Assert.Equal(runs, result.Enter == EnterAction.Run && result.Top?.Source == CandidateSource.PluginSpelling);
    }

    [Fact]
    public void Partly_quoted_token_is_literal_never_a_keyword()
    {
        Interpretation result = ReviewHost.Interpret("Navigate \"U\"p");

        Assert.Null(result.Top?.Form.Get("Up"));
        Assert.NotEqual(EnterAction.Run, result.Enter);
    }

    [Fact]
    public void Watch_cannot_watch_another_Watch()
    {
        Interpretation result = ReviewHost.Interpret("Watch Watch Status");

        Assert.NotEqual(EnterAction.Run, result.Enter);
        Assert.Contains(result.Diagnostics, d => d.Message.Contains("can't watch another Watch", StringComparison.Ordinal));
    }

    // Compared by default word: a renamed Watch is still a Watch.
    [Fact]
    public void Watch_cannot_watch_a_renamed_Watch()
    {
        ParseContext context = Context() with { Vocabulary = ReviewHost.Build("""{ "version": 1, "commands": { "core.watch": { "name": "Observe" } } }""") };

        Interpretation result = ReviewHost.Language.Interpret("Watch Observe Status", context);

        Assert.NotEqual(EnterAction.Run, result.Enter);
        Assert.Contains(result.Diagnostics, d => d.Message.Contains("can't watch another Watch", StringComparison.Ordinal));
    }

    // ---- Item 13: command ids follow <module>.<word>[-<kind>] (C1) -----------------------------------------

    [Fact]
    public void Command_ids_start_with_module_and_word()
    {
        foreach (CommandDescriptor command in LanguageTestHost.Registry().Commands)
        {
            Match match = IdShape().Match(command.Id);
            Assert.True(match.Success, command.Id);
            Assert.Equal(command.Word.ToLowerInvariant(), match.Groups["word"].Value);
            if (command.Kind is not null)
            {
                Assert.Equal(command.Kind.ToLowerInvariant(), match.Groups["kind"].Value);
            }
        }
    }

    [GeneratedRegex("^[a-z]+\\.(?<word>[a-z]+)(-(?<kind>[a-z]+))?$")]
    private static partial Regex IdShape();
}
