// Language golden tests: architecture §10.7 (Language layer), roadmap M0 exit criterion 3
// ("the skeleton runs the §4.4 examples as headless golden tests"). The cases are data, in
// LanguageGolden.json; the spelling packs they use are fixtures in Packs/*.jsonc; the commands are
// the test descriptors in TestCommands.cs; the fake Here is FakeHere.cs.
//
// =================================================================================================
// TARGET API (a sketch for the implementer; none of it exists yet). Namespace XTerminal.Core.Language
// unless noted. Names follow architecture §4.3 (ICommandLanguage, ParseContext) and §4.10
// (CommandForm, id forms). PROPOSED marks additions the spec doesn't name.
// =================================================================================================
//
//   public interface ICommandLanguage                                     // §4.3, unchanged
//   {
//       ParseResult Parse(string text, ParseContext context);             // synchronous, < 2 ms
//       BindResult Bind(ParseCandidate candidate, ParseContext context);
//       ValueTask<CompletionList> CompleteAsync(string text, int caret, ParseContext context, CancellationToken cancellationToken);
//       string ToCanonicalText(CommandForm form, ParseContext context);   // must round-trip (§4.10)
//
//       // PROPOSED: the whole of §4.3 in one synchronous call: parse, bind every candidate from
//       // every source, rank, apply the Enter rule and render the strip. Used by the input
//       // editor (strip + Enter), these tests and, later, the AI harness and RPC.
//       Interpretation Interpret(string text, ParseContext context);
//   }
//
//   public sealed class CommandLanguage : ICommandLanguage { public CommandLanguage(); }
//
//   // §4.3 "ParseContext (session, registry and Vocabulary snapshots)".
//   public sealed record ParseContext(CommandRegistry Registry, IVocabulary Vocabulary, HereSnapshot Here);
//
//   // §4.5: one immutable snapshot. PROPOSED builder: packs are the texts of built-in and plugin
//   // packs in the teaching.*.jsonc shape (§4.5); userLayer is data\vocabulary.json text or null.
//   // Runs the XT0108 validation; throws VocabularyException (with the reasons) when it fails.
//   public interface IVocabulary { }
//   public static class VocabularySnapshot
//   {
//       public static IVocabulary Build(CommandRegistry registry, IReadOnlyList<string> packs, string? userLayer);
//   }
//
//   // §4.2 Existence: synchronous reads of caches, tri-state. Paths are relative to Here or
//   // absolute, and resolved with Windows rules (case-insensitive, \ and /) on every OS.
//   public enum Existence { No, Yes, Unknown }
//   public enum PathKind { None, File, Folder, Unknown }
//   public interface IPathCache
//   {
//       PathKind Probe(string path);
//       bool HoldsProject(string folder);                 // provider dispatch and the Run tie (§4.2)
//       IReadOnlyList<string> ListFolders(string folder); // fuzzy "did you mean" suggestions
//   }
//   public interface IGitCache { bool InRepository { get; } Existence BranchExists(string name); }
//   public interface IProgramCache { Existence IsOnPath(string program); }
//   public interface IPackageCache { Existence IsReferenced(string packageId); }
//   public interface IBlockCache { BlockInfo? Find(int id); BlockInfo? Last { get; } }
//   public enum BlockState { Running, Completed, Failed, Canceled }
//   public sealed record BlockInfo(int Id, BlockState State, int ItemCount, string? ItemType);
//   public sealed record HereSnapshot(string Folder, string Home, IPathCache Paths, IGitCache Git,
//       IProgramCache Programs, IPackageCache Packages, IBlockCache Blocks);   // frozen per line
//
//   // The result of one line.
//   public enum EnterAction { Run, Confirm, Chooser, Complete, None, Ask }
//   //   Run: Enter runs Top. Confirm: Top is Destructive, Enter shows the inline confirmation.
//   //   Chooser: Enter opens the chooser with Choices. Complete: a required argument is missing and
//   //   nothing is proposed, Enter opens completion for it (§4.2). None: nothing to do but the
//   //   diagnostics. Ask: a `?` line; AiRequest goes to the AI harness (D-063).
//   public enum ChooserReason { Collision, Tie, NoPlainReading, Fuzzy, SearchIndex, ShellOperators, Teaching }
//   public enum CandidateSource { Command, UserSpelling, PluginSpelling, BuiltInSpelling, ExistingPath, Program, Fuzzy, SearchIndex }
//   public sealed record Interpretation(
//       EnterAction Enter,
//       Candidate? Top,                                   // also set when it isn't runnable
//       Candidate? RunnerUp,                              // from another source (§4.3)
//       ChooserReason? ChooserReason,
//       IReadOnlyList<Candidate> Choices,                 // ranked; each in its explicit form
//       bool RememberOffered,                             // C11: only for heads that aren't command words
//       IReadOnlyList<LanguageDiagnostic> Diagnostics,    // binding errors, kind and cross-word hints, warnings, notes
//       IReadOnlyList<string> Strip,                      // the interpretation strip as text lines (§4.8)
//       string? ChooserFooter,                            // e.g. an empty index result names Show commands and F1 (§4.3)
//       string? AiRequest,
//       string? Teaching);                                // a teaching-only row's explanation
//   public sealed record Candidate(
//       CandidateSource Source,
//       CommandForm Form,                                 // unbound id form (§4.10)
//       string Text,                                      // explicit form in default words, e.g. "Run project app"
//       Safety Safety,                                    // effective, after the classifier (§3.4)
//       bool Runnable,
//       IReadOnlyList<string> Missing,                    // required parameters not bound, by C# property name
//       string? Spelling,                                 // match text of the spelling row used (§4.10 history)
//       string? Arrow);                                   // "git status → Status" in the user's words, or null
//   public sealed record LanguageDiagnostic(string Code, Severity Severity, string Message,
//       IReadOnlyList<string> Suggestions, int Start, int Length);             // Suggestions: whole lines, default words
//   public enum Severity { Info, Warning, Error }        // PROPOSED; Extensibility may already want one (§3.2 IResultWriter.Message)
//   // Codes used here (PROPOSED): MissingArgument, NotFound, KindHint, CrossWordHint, ShellOperators,
//   // SingleQuotes, LiteralEnvSyntax, NoDescriptiveForm, FlagWithoutMeaning (one per flag; the
//   // message names the flag, then gives the pack's note).
//
//   // §4.10 unbound id form. Parameter names are C# property names; values are as written
//   // ("src", "Here", "Last", "#12"), lists for collection parameters; keywords and flags are
//   // options set to true.
//   public sealed record CommandForm(string Id, ...)
//   {
//       public string ToJson();   // { "id": "files.delete", "args": { "Targets": ["bin"] }, "options": { "Permanently": false } }
//   }
//
//   // XTerminal.Core.CommandRegistry, PROPOSED: register one attributed type (the tests register
//   // only TestCommands.All, so no other test command shares a word). CommandDescriptor grows the
//   // parameters, KindOptional, Reversible and UserOnly that the language needs.
//   public void Add(Type commandType);
//
// The Extensibility members the test descriptors assume are listed in TestCommands.cs.
// =================================================================================================

using System.Text.Json.Nodes;
using XTerminal.Core.Language;
using XTerminal.Extensibility;

namespace XTerminal.Core.Tests.Language;

public sealed class LanguageGoldenTests
{
    private static readonly HashSet<string> ShellOperators = ["&&", "||", "|", ">", ">>", "<", "2>&1", "&", ";"];

    public static TheoryData<string> AllCases => GoldenFile.Names();

    public static TheoryData<string> RunCases => GoldenFile.Names(c => (string?)c.Expect["enter"] == "run");

    [Theory]
    [MemberData(nameof(AllCases))]
    public void Line_resolves_as_documented(string name)
    {
        GoldenCase golden = GoldenFile.Current.Case(name);

        Interpretation result = new CommandLanguage().Interpret(golden.Input, LanguageTestHost.Context(golden));

        GoldenAssert.Matches(golden, result);
    }

    // §10.7: an id form rendered in default words (and in renamed words) parses back to the same form (§4.10).
    [Theory]
    [MemberData(nameof(RunCases))]
    public void Rendered_text_parses_back_to_the_same_form(string name)
    {
        GoldenCase golden = GoldenFile.Current.Case(name);
        ParseContext context = LanguageTestHost.Context(golden);
        var language = new CommandLanguage();
        CommandForm form = language.Interpret(golden.Input, context).Top!.Form;

        string rendered = language.ToCanonicalText(form, context);
        Interpretation again = language.Interpret(rendered, context);

        Assert.NotNull(again.Top);
        Assert.Equal(form.ToJson(), again.Top.Form.ToJson());
        Assert.Equal(CandidateSource.Command, again.Top.Source);
    }

    [Fact]
    public void Golden_file_is_consistent_with_the_test_commands()
    {
        var ids = TestCommands.All
            .Select(t => ((CommandAttribute)Attribute.GetCustomAttribute(t, typeof(CommandAttribute))!).Id)
            .ToHashSet(StringComparer.Ordinal);

        Assert.NotEmpty(GoldenFile.Current.Cases);
        Assert.Equal(GoldenFile.Current.Cases.Count, GoldenFile.Current.Cases.Select(c => c.Name).Distinct().Count());
        foreach (GoldenCase golden in GoldenFile.Current.Cases)
        {
            foreach (JsonObject form in GoldenAssert.ExpectedForms(golden.Expect))
            {
                Assert.True(ids.Contains((string)form["id"]!), $"{golden.Name}: unknown id {form["id"]}");
            }
        }
    }

    [Fact]
    public void Default_vocabulary_builds_from_the_test_commands_and_packs()
    {
        var registry = LanguageTestHost.Registry();

        IVocabulary vocabulary = VocabularySnapshot.Build(registry, GoldenFile.Current.Packs, userLayer: null);

        Assert.NotNull(vocabulary);
    }

    /// <summary>Compares an <see cref="Interpretation"/> with a case's <c>expect</c> object.</summary>
    private static class GoldenAssert
    {
        public static IEnumerable<JsonObject> ExpectedForms(JsonObject expect)
        {
            foreach (string key in new[] { "top", "runnerUp" })
            {
                if (expect[key] is JsonObject form)
                {
                    yield return form;
                }
            }

            if (expect["chooser"] is JsonObject chooser)
            {
                foreach (JsonNode? node in Concat(chooser["candidates"], chooser["excludes"]))
                {
                    yield return node!.AsObject();
                }
            }
        }

        public static void Matches(GoldenCase golden, Interpretation result)
        {
            JsonObject expect = golden.Expect;
            string label = golden.ToString();

            if ((string?)expect["enter"] is { } enter)
            {
                CheckEnter(label, enter, (bool?)expect["confirm"] == true, result.Enter);
            }

            if (expect["top"] is JsonObject top)
            {
                Assert.True(result.Top is not null, $"{label}: no top candidate");
                CheckCandidate(label + " (top)", top, result.Top, exactArgs: true);
            }

            if (expect["runnerUp"] is JsonObject runnerUp)
            {
                Assert.True(result.RunnerUp is not null, $"{label}: no runner-up");
                CheckCandidate(label + " (runner-up)", runnerUp, result.RunnerUp, exactArgs: true);
            }

            if (expect["chooser"] is JsonObject chooser)
            {
                CheckChooser(label, chooser, result);
            }

            if (expect["arrow"] is JsonNode arrow)
            {
                Assert.Equal((string)arrow!, result.Top?.Arrow);
            }

            if ((bool?)expect["noArrow"] == true)
            {
                Assert.True(result.Top?.Arrow is null, $"{label}: unexpected arrow '{result.Top?.Arrow}'");
            }

            if ((bool?)expect["hasArrow"] == true)
            {
                Assert.True(result.Top?.Arrow is not null, $"{label}: arrow expected");
            }

            foreach (JsonNode? node in Items(expect["diagnostics"]))
            {
                CheckDiagnostic(label, node!.AsObject(), result.Diagnostics);
            }

            foreach (JsonNode? code in Items(expect["absentDiagnostics"]))
            {
                Assert.DoesNotContain(result.Diagnostics, d => d.Code == (string)code!);
            }

            if (expect["strip"] is JsonObject strip)
            {
                CheckStrip(label, strip, result.Strip);
            }

            if (expect["ai"] is JsonNode ai)
            {
                Assert.Equal((string)ai!, result.AiRequest);
            }

            if (expect["teach"] is JsonNode teach)
            {
                Assert.Contains((string)teach!, result.Teaching ?? string.Empty, StringComparison.Ordinal);
            }

            if ((bool?)expect["noOperatorArgv"] == true)
            {
                foreach (Candidate candidate in result.Choices.Append(result.Top).OfType<Candidate>())
                {
                    Assert.DoesNotContain(Values(JsonNode.Parse(candidate.Form.ToJson())!["args"]), ShellOperators.Contains);
                }
            }
        }

        private static void CheckEnter(string label, string expected, bool confirm, EnterAction actual)
        {
            switch (expected)
            {
                case "run":
                    Assert.True(actual == (confirm ? EnterAction.Confirm : EnterAction.Run), $"{label}: Enter is {actual}");
                    break;
                case "chooser":
                    Assert.True(actual == EnterAction.Chooser, $"{label}: Enter is {actual}");
                    break;
                case "complete":
                    Assert.True(actual == EnterAction.Complete, $"{label}: Enter is {actual}");
                    break;
                case "ask":
                    Assert.True(actual == EnterAction.Ask, $"{label}: Enter is {actual}");
                    break;
                case "noRun":
                    Assert.True(actual is not (EnterAction.Run or EnterAction.Confirm or EnterAction.Ask), $"{label}: Enter is {actual}");
                    break;
                default:
                    Assert.Fail($"{label}: unknown enter '{expected}'");
                    break;
            }
        }

        private static void CheckCandidate(string label, JsonObject expected, Candidate actual, bool exactArgs)
        {
            Assert.True(FormMatches(expected, actual, exactArgs), $"{label}: expected {expected.ToJsonString()}, got {actual.Form.ToJson()} ({actual.Text})");

            if ((string?)expected["source"] is { } source)
            {
                Assert.True(string.Equals(source, actual.Source.ToString(), StringComparison.OrdinalIgnoreCase), $"{label}: source {actual.Source}");
            }

            if ((string?)expected["safety"] is { } safety)
            {
                Assert.Equal(safety, actual.Safety.ToString());
            }

            if ((string?)expected["spelling"] is { } spelling)
            {
                Assert.Equal(spelling, actual.Spelling);
            }

            if (expected["missing"] is JsonArray missing)
            {
                Assert.Equal(missing.Select(n => (string)n!), actual.Missing);
            }
        }

        // id equal; args exact (or a subset for chooser candidates); only the listed options, where false also matches absent.
        private static bool FormMatches(JsonObject expected, Candidate actual, bool exactArgs)
        {
            JsonObject form = JsonNode.Parse(actual.Form.ToJson())!.AsObject();
            if ((string?)form["id"] != (string?)expected["id"])
            {
                return false;
            }

            if ((string?)expected["text"] is { } text && text != actual.Text)
            {
                return false;
            }

            JsonObject actualArgs = form["args"] as JsonObject ?? [];
            if (expected["args"] is JsonObject args)
            {
                if (exactArgs && args.Count != actualArgs.Count)
                {
                    return false;
                }

                if (args.Any(pair => !JsonNode.DeepEquals(pair.Value, actualArgs[pair.Key])))
                {
                    return false;
                }
            }

            JsonObject actualOptions = form["options"] as JsonObject ?? [];
            if (expected["options"] is JsonObject options)
            {
                foreach ((string key, JsonNode? value) in options)
                {
                    JsonNode? actualValue = actualOptions[key];
                    bool falseOrAbsent = value is JsonValue v && v.TryGetValue(out bool b) && !b && actualValue is null;
                    if (!falseOrAbsent && !JsonNode.DeepEquals(value, actualValue))
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        private static void CheckChooser(string label, JsonObject expected, Interpretation result)
        {
            if ((string?)expected["reason"] is { } reason)
            {
                Assert.True(string.Equals(reason, result.ChooserReason?.ToString(), StringComparison.OrdinalIgnoreCase), $"{label}: chooser reason {result.ChooserReason}");
            }

            if ((bool?)expected["rememberOffered"] is { } remember)
            {
                Assert.Equal(remember, result.RememberOffered);
            }

            JsonObject[] candidates = [.. Items(expected["candidates"]).Select(n => n!.AsObject())];
            if ((bool?)expected["exact"] == true)
            {
                Assert.True(candidates.Length == result.Choices.Count, $"{label}: {result.Choices.Count} choices: {Describe(result.Choices)}");
            }

            bool ordered = (bool?)expected["ordered"] == true;
            int from = 0;
            foreach (JsonObject candidate in candidates)
            {
                int index = IndexOf(result.Choices, candidate, ordered ? from : 0);
                Assert.True(index >= 0, $"{label}: no choice {candidate.ToJsonString()} in {Describe(result.Choices)}");
                from = index + 1;
            }

            foreach (JsonNode? fragment in Items(expected["footer"]))
            {
                Assert.Contains((string)fragment!, result.ChooserFooter ?? string.Empty, StringComparison.Ordinal);
            }

            foreach (JsonNode? excluded in Items(expected["excludes"]))
            {
                Assert.True(IndexOf(result.Choices, excluded!.AsObject(), 0) < 0, $"{label}: unexpected choice {excluded.ToJsonString()}");
            }
        }

        private static int IndexOf(IReadOnlyList<Candidate> choices, JsonObject expected, int from)
        {
            for (int i = from; i < choices.Count; i++)
            {
                if (FormMatches(expected, choices[i], exactArgs: false))
                {
                    return i;
                }
            }

            return -1;
        }

        private static void CheckDiagnostic(string label, JsonObject expected, IReadOnlyList<LanguageDiagnostic> diagnostics)
        {
            string code = (string)expected["code"]!;
            string[]? suggestions = expected["suggestions"]?.AsArray().Select(n => (string)n!).ToArray();
            string? text = (string?)expected["contains"];

            bool found = diagnostics.Any(d =>
                d.Code == code
                && (suggestions is null || suggestions.SequenceEqual(d.Suggestions))
                && (text is null || d.Message.Contains(text, StringComparison.Ordinal)));

            string actual = string.Join("; ", diagnostics.Select(d => $"{d.Code}: {d.Message} [{string.Join(" | ", d.Suggestions)}]"));
            Assert.True(found, $"{label}: no diagnostic matching {expected.ToJsonString()} in {actual}");
        }

        private static void CheckStrip(string label, JsonObject expected, IReadOnlyList<string> strip)
        {
            if ((string?)expected["line"] is { } line)
            {
                Assert.True(strip.Count > 0, $"{label}: empty strip");
                Assert.Equal(line, strip[0]);
            }

            string all = string.Join('\n', strip);
            foreach (JsonNode? fragment in Items(expected["contains"]))
            {
                Assert.True(all.Contains((string)fragment!, StringComparison.Ordinal), $"{label}: strip lacks '{fragment}':\n{all}");
            }
        }

        private static string Describe(IEnumerable<Candidate> choices) => string.Join(" | ", choices.Select(c => c.Text));

        private static JsonArray Items(JsonNode? array) => array?.AsArray() ?? [];

        private static IEnumerable<JsonNode?> Concat(JsonNode? first, JsonNode? second) => Items(first).Concat(Items(second));

        private static IEnumerable<string> Values(JsonNode? args) =>
            (args as JsonObject ?? []).SelectMany(pair => pair.Value switch
            {
                JsonArray list => list.Select(n => n?.ToString() ?? string.Empty),
                null => [],
                JsonNode value => [value.ToString()],
            });
    }
}

/// <summary>Builds the <see cref="ParseContext"/> of a golden case: test commands, fixture packs, the case's user layer and fake Here.</summary>
internal static class LanguageTestHost
{
    public static CommandRegistry Registry()
    {
        var registry = new CommandRegistry();
        foreach (Type type in TestCommands.All)
        {
            registry.Add(type);
        }

        return registry;
    }

    public static ParseContext Context(GoldenCase golden)
    {
        ArgumentNullException.ThrowIfNull(golden);
        CommandRegistry registry = Registry();
        IVocabulary vocabulary = VocabularySnapshot.Build(registry, GoldenFile.Current.Packs, golden.UserVocabularyJson);
        GoldenFixture fixture = golden.Fixture;
        var here = new HereSnapshot(
            fixture.Here,
            fixture.Home,
            new FakeFileSystem(fixture),
            new FakeGitState(fixture),
            new FakePrograms(fixture),
            new FakePackages(fixture),
            new FakeBlocks(fixture));
        return new ParseContext(registry, vocabulary, here);
    }
}
