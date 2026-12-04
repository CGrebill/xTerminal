using XTerminal.Core.Language;
using XTerminal.Extensibility;

namespace XTerminal.Core.Tests.Language;

/// <summary>D-079: quotes turn special characters off, and a quoted path under <c>~</c> is still under Home. The fixture
/// is the golden <c>app</c> folder: Here is <c>C:\src\app</c>, Home is <c>C:\Users\me</c>.</summary>
[Trait("Decision", "D-079")]
public sealed class QuoteDecisionTests
{
    private static readonly CommandLanguage Language = ReviewHost.Language;

    private static ParseContext Context(params string[] entries) => ReviewHost.Context(entries: entries);

    // ---- Item 1: a token's special shape comes only from its unquoted characters ---------------------------

    [Theory]
    [InlineData("""Undo "#"12""")]
    [InlineData("""Undo "#1"2""")]
    [InlineData("""Undo "#12" """)]
    [InlineData("""Undo Build"#"3""")]
    public void Quoted_hash_is_text_not_a_block_reference(string line)
    {
        Interpretation result = Language.Interpret(line, Context());

        Assert.NotEqual(EnterAction.Run, result.Enter);
        Assert.DoesNotContain(Readings(result), c => c.Form.Id == "core.undo" && c.Form.Get("Target") is not null);
    }

    [Theory]
    [InlineData("""Run "#"14""", "#14")]
    [InlineData("""Run Build"#"3""", "Build#3")]
    public void Run_with_a_quoted_hash_is_not_a_block_command(string line, string text)
    {
        Interpretation result = Language.Interpret(line, Context());

        Assert.NotEqual(EnterAction.Run, result.Enter);
        Assert.DoesNotContain(Readings(result), c => c.Form.Id == "console.run");
        Assert.DoesNotContain(result.Strip, s => s.Contains("stops " + text, StringComparison.Ordinal));
    }

    // A plain text option declines an unquoted leading #; a quoted one is text, also when only the # is quoted.
    [Theory]
    [InlineData("""Build Configuration "#"x""")]
    [InlineData("""Build Configuration "#x" """)]
    public void Quoted_leading_hash_in_a_text_option_is_text(string line)
    {
        Interpretation result = Language.Interpret(line, Context());

        Assert.Equal(EnterAction.Run, result.Enter);
        Assert.Equal("project.build", result.Top!.Form.Id);
        Assert.Equal("#x", result.Top.Form.Get("Configuration"));
    }

    [Theory]
    [InlineData("Undo #12", "core.undo", "Target", "#12")]
    [InlineData("Undo #\"12\"", "core.undo", "Target", "#12")]
    [InlineData("Run #14", "console.run", "Block", "#14")]
    [InlineData("Find *.cs", "files.find", "Pattern", "*.cs")]
    [InlineData("Find *\".cs\"", "files.find", "Pattern", "*.cs")]
    [InlineData("Set NAME=value", "environment.set", "Assignment", "NAME=value")]
    public void Unquoted_special_characters_keep_their_meaning(string line, string id, string parameter, string value)
    {
        Interpretation result = Language.Interpret(line, Context());

        Assert.Equal(EnterAction.Run, result.Enter);
        Assert.Equal(id, result.Top!.Form.Id);
        Assert.Equal(value, result.Top.Form.Get(parameter));
    }

    // Find "*".cs reads like Find "*.cs": text, which means contents (§4.2).
    [Theory]
    [InlineData("""Find "*".cs""")]
    [InlineData("""Find "*.cs" """)]
    public void Partly_quoted_pattern_reads_like_the_quoted_text(string line)
    {
        ParseContext context = Context();

        Interpretation result = Language.Interpret(line, context);

        Assert.Equal(EnterAction.Run, result.Enter);
        Assert.Equal(Language.Interpret("""Find "*.cs" """, context).Top!.Form.ToJson(), result.Top!.Form.ToJson());
        Assert.Equal("files.find-text", result.Top.Form.Id);
    }

    // A quoted ? is text as well: each line reads like the same text wholly quoted.
    [Theory]
    [InlineData("""Find "?".cs""", """Find "?.cs" """)]
    [InlineData("""Find a"?"b""", """Find "a?b" """)]
    [InlineData("""Find "a"?b""", "Find a?b")]
    public void Partly_quoted_question_mark_reads_by_its_unquoted_characters(string line, string same)
    {
        ParseContext context = Context();

        Interpretation result = Language.Interpret(line, context);

        Assert.Equal(EnterAction.Run, result.Enter);
        Assert.Equal(Language.Interpret(same, context).Top!.Form.ToJson(), result.Top!.Form.ToJson());
    }

    // The = is unquoted, so these are assignments; quoted special characters in the value don't change that.
    [Theory]
    [InlineData("""$env:A="b c" """, "A=b c")]
    [InlineData("""Set A="b c" """, "A=b c")]
    [InlineData("""Set "A"=b""", "A=b")]
    [InlineData("""Set A="x?" """, "A=x?")]
    [InlineData("""Set A="*" """, "A=*")]
    [InlineData("""Set A="#1" """, "A=#1")]
    [InlineData("""Set A=b"=c" """, "A=b=c")]
    public void Assignment_with_an_unquoted_equals_sign_is_an_assignment_and_renders_back(string line, string assignment)
    {
        ParseContext context = Context();

        Interpretation result = Language.Interpret(line, context);
        RenderResult rendered = Language.ToCanonicalText(result.Top!.Form, context);

        Assert.Equal(EnterAction.Run, result.Enter);
        Assert.Equal("environment.set", result.Top.Form.Id);
        Assert.Equal(assignment, result.Top.Form.Get("Assignment"));
        Assert.True(rendered.Succeeded, rendered.Problem);
        Assert.Equal(result.Top.Form.ToJson(), Language.Interpret(rendered.Text!, context).Top?.Form.ToJson());
    }

    [Theory]
    [InlineData("""Set A"="b""")]
    [InlineData("""Set "A=b" """)]
    [InlineData("""Set "a=b"*""")]
    [InlineData("""Set A"="*""")]
    [InlineData("""$env:A"="b""")]
    public void Quoted_equals_sign_is_text_not_an_assignment(string line)
    {
        Interpretation result = Language.Interpret(line, Context());

        Assert.NotEqual(EnterAction.Run, result.Enter);
        Assert.DoesNotContain(Readings(result), c => c.Form.Id == "environment.set" && c.Form.Get("Assignment") is not null);
    }

    // ---- Item 2: ~ means Home in a path value, quoted or not ----------------------------------------------

    // Quoted and unquoted forms give the same stored form and the same Enter action, also when .\Home\src exists.
    [Theory]
    [InlineData("""Navigate "~" """, "Navigate ~")]
    [InlineData("""Navigate "~\src" """, @"Navigate ~\src")]
    [InlineData("""Navigate ~"\src" """, @"Navigate ~\src")]
    [InlineData("""Navigate ~\"src" """, @"Navigate ~\src")]
    [InlineData("""Navigate "~/src" """, "Navigate ~/src")]
    [InlineData("""List "~" """, "List ~")]
    [InlineData("""List "~\src" """, @"List ~\src")]
    [InlineData("""Delete "~\src" """, @"Delete ~\src")]
    [InlineData("""cd "~" """, "cd ~")]
    [InlineData("""cd "~\src" """, @"cd ~\src")]
    public void Quoted_tilde_reads_like_the_unquoted_tilde(string quoted, string unquoted)
    {
        // Also with a folder named ~ here: the quoted form must open the same chooser, or run, as the unquoted one.
        foreach (ParseContext context in new[] { Context(@"C:\Users\me\src\"), Context(@"C:\Users\me\src\", @"Home\src\", @"Home\"), Context(@"C:\Users\me\src\", @"~\") })
        {
            Interpretation typed = Language.Interpret(quoted, context);
            Interpretation plain = Language.Interpret(unquoted, context);

            Assert.Equal(plain.Top!.Form.ToJson(), typed.Top!.Form.ToJson());
            Assert.Equal(plain.Enter, typed.Enter);
            Assert.Equal(plain.ChooserReason, typed.ChooserReason);
            Assert.Equal(plain.Strip[0], typed.Strip[0]);
        }
    }

    // A spelling capture that only binds as literal text keeps a leading ~ under Home (D-079 item 2).
    [Theory]
    [InlineData(@"git add ~\*.cs")]
    [InlineData("git add ~/*.cs")]
    public void Spelling_capture_with_a_leading_tilde_is_under_Home(string line)
    {
        ParseContext context = Context();

        Interpretation result = Language.Interpret(line, context);
        RenderResult rendered = Language.ToCanonicalText(result.Top!.Form, context);

        Assert.Equal("git.stage", result.Top.Form.Id);
        Assert.Contains(""""Targets":["Home\\*.cs"]"""", result.Top.Form.ToJson(), StringComparison.Ordinal);
        Assert.Equal(@"Stage ""~\*.cs""", rendered.Text);
        Assert.Equal(result.Top.Form.ToJson(), Language.Interpret(rendered.Text!, context).Top?.Form.ToJson());
    }

    [Theory]
    [InlineData("""Navigate "~\src" """)]
    [InlineData(@"Navigate ~\src")]
    public void Tilde_path_runs_when_Home_src_also_exists_here(string line)
    {
        Interpretation result = Language.Interpret(line, Context(@"C:\Users\me\src\", @"Home\src\"));

        Assert.Equal(EnterAction.Run, result.Enter);
        Assert.Equal(@"Home\src", result.Top!.Form.Get("Target"));
    }

    // A folder really named ~ is written .\~; a ~ path that also names one opens the chooser, quoted or not (§4.3).
    [Theory]
    [InlineData("""Navigate "~\src" """)]
    [InlineData(@"Navigate ~\src")]
    public void Tilde_path_that_also_names_a_folder_called_tilde_opens_the_chooser(string line)
    {
        Interpretation result = Language.Interpret(line, Context(@"C:\Users\me\src\", @"~\src\"));

        Assert.Equal(EnterAction.Chooser, result.Enter);
        Assert.Equal(ChooserReason.Collision, result.ChooserReason);
        Assert.Contains(result.Choices, c => (string?)c.Form.Get("Target") == @".\~\src");
        Assert.Contains(result.Choices, c => (string?)c.Form.Get("Target") == @"Home\src");
    }

    [Theory]
    [InlineData(@"Navigate .\~", @".\~")]
    [InlineData(@"Navigate .\~\src", @".\~\src")]
    public void Folder_named_tilde_is_written_with_a_dot(string line, string target)
    {
        ParseContext context = Context(@"~\src\");

        Interpretation result = Language.Interpret(line, context);
        RenderResult rendered = Language.ToCanonicalText(result.Top!.Form, context);

        Assert.Equal(EnterAction.Run, result.Enter);
        Assert.Equal(target, result.Top.Form.Get("Target"));
        Assert.Equal(line, rendered.Text);
    }

    // The owner's line: a path with spaces goes in quotes as a whole. The rest is kept as typed; the strip shows the full path.
    [Theory]
    [InlineData("""Open "~/My Docs/Document.docx" """, "Target", "Home\\My Docs/Document.docx")]
    [InlineData("""View "~\My Docs\Document.docx" """, "File", "Home\\My Docs\\Document.docx")]
    [InlineData("""View ~"\My Docs\Document.docx" """, "File", "Home\\My Docs\\Document.docx")]
    [InlineData("""View ~\"My Docs"\Document.docx""", "File", "Home\\My Docs\\Document.docx")]
    public void Quoted_path_under_Home_with_a_space(string line, string parameter, string value)
    {
        Interpretation result = Language.Interpret(line, Context(@"C:\Users\me\My Docs\Document.docx"));

        Assert.Equal(EnterAction.Run, result.Enter);
        Assert.Equal(value, result.Top!.Form.Get(parameter));
        Assert.Contains(@"(C:\Users\me\My Docs\Document.docx)", result.Strip[0], StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("""Navigate "~\My Docs" """)]
    [InlineData("""Navigate ~"\My Docs" """)]
    [InlineData("""Navigate ~\"My Docs" """)]
    [InlineData("cd ~/My Docs")]
    public void Every_way_of_quoting_a_Home_path_with_a_space_stores_the_same_form(string line)
    {
        Interpretation result = Language.Interpret(line, Context(@"C:\Users\me\My Docs\"));

        Assert.Equal(EnterAction.Run, result.Enter);
        Assert.Equal("core.navigate", result.Top!.Form.Id);
        Assert.Equal(@"Home\My Docs", result.Top.Form.Get("Target"));
    }

    // Unchanged by D-079: %NAME% inside quotes and a quoted special word stay literal.
    [Theory]
    [InlineData("""Navigate "~\%USERPROFILE%" """, @"Home\%USERPROFILE%")]
    [InlineData("""Navigate "Home\src" """, @".\Home\src")]
    [InlineData("""Navigate "%USERPROFILE%\src" """, @"%USERPROFILE%\src")]
    [InlineData("""Navigate "~src" """, "~src")]
    public void Only_the_leading_tilde_is_translated_in_a_quoted_path(string line, string target)
    {
        ParseContext context = Context() with { Environment = new Dictionary<string, string> { ["USERPROFILE"] = @"C:\Users\me" } };

        Interpretation result = Language.Interpret(line, context);

        Assert.Equal(target, result.Top!.Form.Get("Target"));
    }

    // ---- Rendering: Home\… when it reads back, otherwise ~\…, quoted when needed ---------------------------

    [Theory]
    [InlineData("core.navigate", "Target", @"Home\src", "", @"Navigate Home\src")]
    [InlineData("core.navigate", "Target", @"Home\src", @"Home\src\", @"Navigate ~\src")]
    [InlineData("core.navigate", "Target", @"Home\My Docs", "", @"Navigate ""~\My Docs""")]
    [InlineData("files.list", "Folder", "Home", "", "List Home")]
    [InlineData("files.list", "Folder", "Home", @"Home\", "List ~")]
    [InlineData("files.list", "Folder", @"Home\My Docs", @"Home\My Docs\", @"List ""~\My Docs""")]
    public void Home_path_renders_as_text_that_reads_back(string id, string parameter, string value, string entry, string expected)
    {
        string[] entries = [@"C:\Users\me\src\", @"C:\Users\me\My Docs\"];
        ParseContext context = Context(entry.Length > 0 ? [.. entries, entry] : entries);
        var form = new CommandForm(id, [new(parameter, value)], []);

        RenderResult rendered = Language.ToCanonicalText(form, context);

        Assert.True(rendered.Succeeded, rendered.Problem);
        Assert.Equal(expected, rendered.Text);
        Interpretation again = Language.Interpret(rendered.Text!, context);
        Assert.Equal(form.ToJson(), again.Top?.Form.ToJson());
        Assert.Equal(EnterAction.Run, again.Enter);
    }

    // The strip's missing-value line writes a Home path with a space as "~\…": "Home\…" would read as .\Home\….
    [Fact]
    public void Strip_writes_a_Home_path_with_a_space_with_tilde()
    {
        Interpretation result = Language.Interpret("""Copy "~\My Docs" """, Context(@"C:\Users\me\My Docs\"));

        Assert.Contains(result.Strip, s => s.Contains("""Copy "~\My Docs" To ‹Destination›""", StringComparison.Ordinal));
    }

    // Home\src while .\Home\src exists here is written ~\src; other values keep their plainest text.
    [Theory]
    [InlineData("files.copy", @"Home\src", "out", @"Copy ~\src To out")]
    [InlineData("files.copy", @"Home\src", "Permanently", @"Copy ~\src To Permanently")]
    [InlineData("files.delete", "Permanently", @"Home\src", @"Delete ""Permanently"" ""~\src""")]
    public void Home_path_beside_another_value_renders_with_tilde_only_where_needed(string id, string first, string second, string expected)
    {
        ParseContext context = Context(@"C:\Users\me\src\", @"Home\src\", @"out\", "Permanently");
        CommandForm form = id == "files.copy"
            ? new CommandForm(id, [new("Targets", (IReadOnlyList<string>)[first]), new("Destination", second)], [])
            : new CommandForm(id, [new("Targets", (IReadOnlyList<string>)[first, second])], []);

        RenderResult rendered = Language.ToCanonicalText(form, context);

        Assert.True(rendered.Succeeded, rendered.Problem);
        Assert.Equal(expected, rendered.Text);
        Assert.Equal(form.ToJson(), Language.Interpret(rendered.Text!, context).Top?.Form.ToJson());
    }

    // Bare Home beside a value that needs every value quoted: Home, or ~ when .\Home exists here (D-079 item 2).
    [Theory]
    [InlineData("", @"Delete ""Permanently"" Home")]
    [InlineData(@"~\", @"Delete ""Permanently"" Home")]
    [InlineData(@"Home\", @"Delete ""Permanently"" ~")]
    public void Bare_Home_beside_a_value_that_needs_quotes_renders_back(string entry, string expected)
    {
        ParseContext context = entry.Length > 0 ? Context("Permanently", entry) : Context("Permanently");
        var form = new CommandForm("files.delete", [new("Targets", (IReadOnlyList<string>)["Permanently", "Home"])], []);

        RenderResult rendered = Language.ToCanonicalText(form, context);

        Assert.True(rendered.Succeeded, rendered.Problem);
        Assert.Equal(expected, rendered.Text);
        Assert.Equal(form.ToJson(), Language.Interpret(rendered.Text!, context).Top?.Form.ToJson());
    }

    // A Home path that needs quotes is written "~\…" also when another value needs every value quoted.
    [Fact]
    public void Home_path_with_a_space_renders_with_tilde_beside_a_value_that_needs_quotes()
    {
        ParseContext context = Context("Permanently", @"C:\Users\me\My Docs\");
        var form = new CommandForm("files.delete", [new("Targets", (IReadOnlyList<string>)["Permanently", @"Home\My Docs"])], []);

        RenderResult rendered = Language.ToCanonicalText(form, context);

        Assert.True(rendered.Succeeded, rendered.Problem);
        Assert.Equal(@"Delete ""Permanently"" ""~\My Docs""", rendered.Text);
        Assert.Equal(form.ToJson(), Language.Interpret(rendered.Text!, context).Top?.Form.ToJson());
    }

    // The two forms LANG.md left without text: a Home path with a space, and Home\src while .\Home\src exists.
    [Fact]
    public void Home_path_typed_with_tilde_renders_back_when_Home_src_exists_here()
    {
        ParseContext context = Context(@"C:\Users\me\src\", @"Home\src\");
        CommandForm form = Language.Interpret(@"Navigate ~\src", context).Top!.Form;

        RenderResult rendered = Language.ToCanonicalText(form, context);

        Assert.True(rendered.Succeeded, rendered.Problem);
        Assert.Equal(@"Navigate ~\src", rendered.Text);
    }

    private static IEnumerable<Candidate> Readings(Interpretation result) =>
        result.Top is null ? result.Choices : result.Choices.Append(result.Top);
}
