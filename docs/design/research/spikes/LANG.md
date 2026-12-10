# Spike LANG: the command language

Checked: 2026-12-06. Status: **done for M0** (D-080). The skeleton and the golden tests are done and the golden sample ran on the owner's Windows 11 PC. The history corpus and the 20-task writing test are dropped (D-080); the remaining bars are met on the golden sample. Open edge cases are marked **open** below.

> Roadmap M0, Spike LANG (S-17, AQ-72), and M0 exit criterion 3: "the skeleton runs the §4.4
> examples as headless golden tests". This report gives evidence, not decisions. The go bars are
> in the roadmap's spike table.

## What was built

| Part | Where | Covers |
| --- | --- | --- |
| Value types, parameter attributes and descriptor members | `src/XTerminal.Extensibility/ValueTypes.cs`, `ParameterAttributes.cs`, `CommandAttribute.cs` | §3.3 kinds of parameter, §4.2 shapes |
| Command language | `src/XTerminal.Core/Language/`: `CommandLanguage`, `Resolver`, `Binder`, `Tokenizer`, `Vocabulary`, `Rendering` | The pieces listed below |
| Golden tests | `tests/XTerminal.Core.Tests/Language/`: `LanguageGolden.json` (176 cases; 167 before D-079), fixture packs, fakes for the existence caches | §10.7 language layer |
| Review cases | `ReviewCases.cs`, `ReviewCasesOpen.cs`, `ReviewFollowUps.cs` in the same folder | Adversarial review, step 3 |
| Corpus runner | `spikes/LANG/` ([README](../../../../spikes/LANG/README.md)) | Spike LANG (b) and the writing test |

The command language covers:

- §4.1: the tokenizer and kind words.
- §4.2: one-word dispatch by kind word and shape, the binder, and the existence caches with
  their tri-state results.
- §4.3: source precedence, the Enter rule, collisions and the `Run` tie.
- §4.5: the Vocabulary snapshot with user, plugin and built-in layers, spellings, teaching rows
  and XT0108 validation.
- §4.8: the interpretation strip.
- §4.10: id forms and `ToCanonicalText` with the round-trip check.

`Parse`, `Bind` and `CompleteAsync` (§4.3) are one call, `Interpret`, until the input editor
needs them in M1.

## Golden results

All runs are container results, not the owner's machine: Linux, 4 vCPU Intel Xeon at 2.30 GHz,
.NET 11, Release build.

| Check | Result |
| --- | --- |
| Golden cases (§4.4 worked examples, §4.3 and §4.5 rules) | 167 of 167 pass |
| Review cases the spec decides (step 3) | 37 of 37 pass after the step 4 fixes |
| Review guards (fuzz with 3,000 random lines, 2,000-token lines) and step 4 follow-ups | All pass |
| Review cases that need an owner decision | 1 fixed: the quadratic keyword collision. 10 are skipped with the question as the reason (open questions below). |
| Whole suite: `dotnet test xTerminal.slnx` with `CI=true`, Debug and Release | Core.Tests: 370 passed, 8 skipped (the 10 open cases; skipped, not passed). Architecture.Tests: 3 passed. |

This table is the container run at `a1a5479`, when the golden file had 167 cases. D-079 (`7c392e1`) added 9, so the file now has 176; CI run 47694762156 passed all of them (see "Against the go bar").

The corpus runner was run on the 141 golden inputs that use the `app` fixture and no user layer
(`spikes/LANG/samples/golden-app.txt`):

| Result | Lines |
| --- | --- |
| Runs, or asks to confirm a Destructive command | 118 (83.7%) |
| Opens the chooser | 14 (9.9%): 5 shell operators, 4 search index, 2 fuzzy, 2 teaching, 1 no plain reading |
| Diagnostic only | 8 (5.7%) |
| `?` line, sent to the assistant | 1 (0.7%) |
| Has a top candidate | 136 (96.5%) |
| Intended id is the top candidate or in the chooser's first three | 117 of 117 labelled lines. The labels come from the golden expectations, so this checks the runner, not the go bar. |

## Measured parse time

Container result, not the owner's machine. Each line was interpreted once to warm up, then
timed. The time is the whole `Interpret` call: tokenize, collect and bind candidates, rank, apply
the Enter rule, render candidates with the round-trip check, and build the strip.

| Set | Mean | p50 | p95 | p99 | Max | Over 2 ms |
| --- | --- | --- | --- | --- | --- | --- |
| 141 golden inputs, 3 runs | 0.07-0.08 ms | 0.07 ms | 0.13-0.16 ms | 0.23-0.28 ms | 0.24-0.48 ms | 0 |
| 3,000 random lines (review fuzz guard) | n/a | n/a | n/a | n/a | under 250 ms (guard bound) | n/a |
| Pasted lines of 2,000 tokens; `sudo` × 5,000 | n/a | n/a | n/a | n/a | under 1 s each (guard bound) | n/a |

The go bar is under 2 ms. On the container every golden line is about 5 times under it. Run it
again on the owner's machine.

## Step 4 fixes (review findings the spec decides)

| Finding | Fix |
| --- | --- |
| A quoted special word was read as the special word (`Delete "Last"` deleted #12's files) | A quoted special word in a path value binds as the relative path `.\Last`, so the stored form round-trips (§4.1 Quoting, §4.10). Special words resolve only in path and location values, so `Commit "Last"` is text. |
| A special word that also names an existing folder ran | It opens the collision chooser, like keywords (§4.3 Enter rule), for command readings and for the tokens a spelling binds (`cd Up`, `rm Last`). The alternative reading takes the token as a literal path. |
| `Watch <line>` never interpreted the line | The inner line must run on its own and be ReadOnly, `Build` or `Test`, never Destructive (OP-08). Otherwise the line doesn't run and the strip says why. The Build and Test ids are a provisional list in `LanguageDefaults`. |
| A program with unknown PATH existence ran | It only joins a chooser, beside fuzzy and search results (§4.2 Unknown). |
| An operator hidden from one quoting rule reached argv | Operators are looked for with the language's quotes and with the argv rules. When the two disagree (`\"`), the chooser opens with no parts, so it never offers a cut argument (AQ-78). The argv check runs on every line, not only `Run` tails, so `cd "C:\Program Files\" && dir` now gets the chooser with no parts instead of two translations (see open question 2). |
| A flag was captured as a spelling value (`git add -A` ran `Stage -A`) | A dash flag never fills a capture. An unknown flag after a row makes the row not apply, so the program reading wins (§4.5 leftover rule). |
| Kind, option and role renames weren't checked against each other | XT0108 refuses a user word that is another kind's, option's, keyword's or role's word, default or user. The default option word is always accepted. New: unknown `kinds`, `options` and `roles` keys in the user layer are refused too; they were ignored before. |
| A malformed user layer threw `InvalidOperationException` | Every JSON value is read by shape, and a wrong shape is a Vocabulary problem (`VocabularyException`). |
| `~` wasn't expanded (AQ-61) | A bare `~` in a path value binds as `Home`. D-078 item 8 adds `~\path` and `%VAR%`. |
| Rendering didn't always round-trip (§4.10) | Lone operators in `Run` arguments are quoted, and assignments render as `NAME="a b"`. A form with no round-tripping text renders as text that runs no other command, or else as its id form's JSON. D-078 item 9 replaces both fallbacks with a failed result. |
| `histories` wasn't the other number of `history` | Consonant + `y` becomes `ies`, and back. |
| A long teaching paste overflowed the stack; keyword collisions were quadratic | Suggestions, teaching rows and CommandLine values nest at most 4 levels. Each keyword or special word is checked once. |
| Nits | "Remember this choice" isn't offered for an empty chooser. A spelling that sets one parameter twice is refused. |

## Open questions for the owner

D-078 settled these questions. The review cases that were skipped with them (`ReviewCasesOpen.cs`)
now run and assert the answers; the other D-078 items are covered in `LanguageDecisionTests.cs`.
Points that D-078 doesn't name are still open; they are marked **open** below.

1. Two plugin packs with the same spelling or word spelling. **D-078 item 1:** the chooser opens.
   Plugin rows from different packs that match a line with the same rank and lead to different
   forms, plugin word spellings that lead to different command words, a plugin word spelling and
   another plugin pack's row that read the line differently, and plugin kind spellings that name
   different kinds (`twig` under `Show`) give a `Tie` chooser. Plugin `searchOnly` words and
   teaching rows are still first-wins: they never run anything (open).
2. An escaped quote around an operator in a `Run` tail. **D-078 item 2:** the line still opens the
   chooser with no parts (no change).
3. `1>` and `2>`. **D-078 item 3:** they join AQ-78's operator list.
4. `Undo #999` and `Run #999`. **D-078 item 4:** a block reference must exist. A missing block is
   the diagnostic "There is no block #999." (both ends of a range are checked).
5. A user's pack-level `"arrow": "never"`. **D-078 item 5:** valid. It hides the arrow only on
   ReadOnly readings; pack and plugin spellings keep the arrow on rows that change things (§4.5).
   A row-level `never` in a pack, on a command that changes things, is still refused.
6. An update that adds a built-in word equal to a user word. **D-078 item 6:** the row is flagged.
   `Build` can't tell an update from a rename, so it never refuses: the default word wins, the
   user's word is left out of the snapshot, and `IVocabulary.Notices` lists the row. `Show
   diagnostics` reports it until the Settings panel brings the notice channel (M1).
7. A spelling pattern's head. **D-078 item 7:** it must be a literal word; a capture-only head
   (`{Targets}`) is a validation error. A capture after a literal prefix (`$env:{Assignment}`) is
   still allowed.
8. `~\src` and `%VAR%` (AQ-61). **D-078 item 8:**
   - `~` and `~\path` bind to `Home` and `Home\path` in path values. A path that starts with
     `Home` or `Here` is probed under that folder; under another special word it counts as
     unknown until run time. A quoted path that starts with a special word is relative
     (`"Home\src"` → `.\Home\src`).
   - `%NAME%` expands in unquoted path values from `ParseContext.Environment` (an injectable
     read-only map, empty by default). An unknown name stays as written. The stored form and the
     strip show the expanded value.
   - A token that a quote took part in, even partly, is a literal value (§4.1, item 12):
     `%NAME%` doesn't expand in it (`"%TEMP%\x"` stays `%TEMP%\x`). **D-079 item 2** changed this
     for `~`: a leading `~` means Home whether it is quoted or not.
   - `Run` tails are unchanged (no argv chips yet).
   - A path under Home with a space. **Answered by D-079 item 2:** the whole path goes in quotes,
     and a leading `~` still means Home: `"~\My Docs"`, `~"\My Docs"` and `~\"My Docs"` all bind to
     `Home\My Docs`, with the same Enter action and collision handling as the unquoted form. A stored
     `Home\My Docs` renders as `Navigate "~\My Docs"`. A folder named `~` is written `.\~`; the
     literal side of a `~` collision is `.\~\src`. Still unchanged by D-079 (the owner may revisit):
     `Home\"My Docs"` is `.\Home\My Docs` and `%USERPROFILE%\"My Docs"` stays literal. **Owner
     answer (2026-12-04):** keep it so; a path with a space under a known folder starts from `~`
     (`"~\Downloads\My File.zip"`). A quoted special word stays a folder of that name.
   - A quoted `"~"` also matches a spelling row's literal `~`, so `cd "~"` reads like `cd ~` (D-079
     item 2). `cd ~` is a spelling row mapped to `Home` and runs without the collision check, so it
     runs even when a folder named `~` exists here, while `Navigate ~` opens the chooser. D-079
     doesn't change unquoted `cd ~`; whether the row should check the collision is open.
   - **Answered by the D-079 clarification (2026-12-04):** the first separator after `~`. D-079
     item 2 says separators after `~` are kept as typed; the clarification stores the first one as `\`, and the code does (`Navigate ~/src` stores `Home\src`, so it equals
     `Navigate Home\src`, as the D-078 test `Tilde_path_and_Home_path_store_the_same_form` expects), and keeps the rest as typed:
     `Open "~/My Docs/Document.docx"` stores `Home\My Docs/Document.docx` and renders as
     `Open "~\My Docs/Document.docx"`. Keeping the first `/` would store `Home/src`, a second form
     for the same folder.
   - `Navigate ~\src` while `.\Home\src` also exists. **Answered by D-079 item 2:** the form renders
     as `Navigate ~\src` (rendering tries `~\…` when `Home\…` doesn't read back), so the result
     succeeds.
9. `ToCanonicalText` failure. **D-078 item 9:** it returns `RenderResult`, which fails with a
   reason when no text parses back; the JSON fallback is gone. `Navigate ~` stores the same form
   as `Navigate Home` (the keyword), so it renders back.
10. Contract edits:
    - **D-078 item 10:** the strip shows reversibility for commands that change things: `Undoable`
      or `Can't be undone`. §4.8's example is amended, and `delete-branch-feature` is labelled
      `spec` again.
    - The fixture `ls` row accepting `-l` as having no meaning (AQ-80 names `-la`): **open**.
11. API shape. **D-078 item 11:** `Severity` moved to Extensibility; `OptionAttribute.Safety`,
    `KeywordAttribute`, `RawTailAttribute`, `Role.Format` and `ProgramRef` stand (recorded in
    §3.3). `IValueType` gets a `BindContext` in M1, and Core's existence checks by `typeof` move
    behind value types then. `ValueShape` having no None, Url or Items: **open**.
12. Review nits. **D-078 item 12:**
    - Flags in spelling rows match case-sensitively. A row marks itself case-insensitive with
      `"ignoreCase": true` (the key name is the implementer's; §4.5 doesn't list it yet).
    - A partly quoted token (`Navigate "U"p`) is literal, never a keyword, kind, role, option or
      command word.
    - Value types saw a partly quoted token as unquoted. **Answered by D-079 item 1:** a token's
      special shape (`#n`, `*` or `?`, `=`) comes only from its unquoted characters. The tokenizer
      records which special characters were inside quotes; when a partly quoted token's shape needs
      one of them, it is offered to value types as quoted (literal text). So `Undo "#"12` and
      `Run "#"14` are the text `#12` and `#14`, `Find "*".cs` is `Find "*.cs"`, and `Set A="b c"`
      and `Set "A"=b` stay assignments. The shape is judged in the value types' order (block
      reference, assignment, pattern), so `Set A="x?"` is an assignment. Only the special characters
      count: `Undo #"12"` is still `#12`, a block reference, because its `#` is unquoted.
    - **Open:** a token that mixes quoted and unquoted special characters. Value types see only the
      text and one "quoted" flag (`ValueToken`), not which characters were quoted. When the whole
      text and its unquoted characters give the same shape, the token is offered unquoted, so in
      `Find "*"?.cs` the quoted `*` is still a wildcard (pattern `*?.cs`; Windows names can't
      contain `*` or `?`, so no file name has a literal one). When they differ, it is offered as
      quoted text, so a quoted character never turns live: `Set "a=b"*` and `Set A"="*` are no
      assignments. But then `Find "a=b"*` is a contents search for `a=b*`, not the pattern its
      unquoted `*` asks for: `PathPattern` declines assignment-shaped text (unquoted `Find a=b*`
      runs the program `Find`). Fixing both needs value types to see which characters were quoted,
      an Extensibility API change for the owner.
    - `Watch` can't watch another `Watch` (compared by default word).
    - Still **open**: `Force` on `Push` and `Delete branch` waits for the safety classifier;
      `build.cmd` opens with its default app; an unterminated quote closes at the end of the line.
13. Ids. **D-078 item 13:** ids follow `<module>.<word>[-<kind>]` (C1), and the M0 ids stand. A
    test checks that each test command's id starts with its module and word, and that a kind, if
    any, is the suffix.
14. **D-078 item 14:** §4.1's `Last = #12, 34 files` now reads `Last (#12, 14 files)`, as in §4.8.

## Windows 11 result (owner's machine, 2026-12-06)

**Machine (all Windows runs, 2026-12-06):** Windows 11 Pro Insider Preview, build 26320; AMD Ryzen 5 5600 (6 cores, 12 threads); 15.9 GB RAM; AMD Radeon RX 6500 XT (4 GB, driver 32.0.21045.29003); 1920x1080 at 100 Hz; .NET SDK 11.0.100 (10.0.404 also installed); repository at commit `997ce47`. Antivirus and power state were not checked unless a row says so. Not installed: node/npm, Python (only the Microsoft Store stub), docker, az, PowerShell 7, the Visual Studio C++ build tools, the .NET 8 SDK.

Run: `dotnet run --project spikes/LANG -c Release -- --quiet spikes/LANG/samples/golden-app.txt`. This is the public golden sample only (141 lines, fixture `app`).

| Measure | Result | Go bar |
| --- | --- | --- |
| Runs / chooser / diagnostic / `?` | 118 / 14 / 8 / 1 of 141 | |
| Has a top candidate | 136 (96.5%) | |
| Intended id on top or in the chooser's first three | 117 of 117 labelled | 90% (but the labels are the golden expectations, so this checks the runner, not the bar) |
| Parse and classify: mean / p50 / p95 / p99 / max | 0.102 / 0.099 / 0.163 / 0.197 / 0.207 ms; none over 2 ms | < 2 ms |

**Not run:** the private history corpus (go bar 90%) and the 20-task writing test (go bar 18 of 20), both dropped by D-080, and the AQ-80 public spelling list (the file does not exist yet). Nothing is under `spikes/LANG/private/`. No raw file of this run is committed.

### Against the go bar

| Bar | Result |
| --- | --- |
| Parse time < 2 ms | **Met** on this machine for the golden sample (0.21 ms max). |
| Every §4.4 example resolves as documented | **Met**: all 176 golden cases pass in the `build-and-test` jobs on `windows-latest` and `ubuntu-latest` (CI run 47694762156: Core.Tests 522 passed, 0 failed, 0 skipped, on both). |
| No ambiguous line auto-runs | **Met** on the golden cases: each asserts what Enter does (`expect.enter`: run, chooser, noRun and others), and the 18 that expect the chooser pass. On the golden sample, 14 of 141 lines open the chooser. |
| 90% on the history corpus | **Dropped** (D-080 item 1). |
| 18 of 20 writing test | **Dropped** (D-080 item 2): replaced by the owner's daily use from M1 and the issue templates. |

## What the owner still has to do

1. ~~**History corpus.**~~ Dropped (D-080 item 1). The runner keeps its `--here` and `private/`
   support for anyone who wants to run it.
2. **Public common-spellings list (Spike LANG (c)).** Run the AQ-80 list through the spike once
   it exists as a file. The M1 checklist in [m0-triage.md](../m0-triage.md) adds it as a fixture.
3. ~~**20-task writing test.**~~ Dropped (D-080 item 2): the owner uses xTerminal daily from M1
   on, and gaps come in through the "couldn't find" and "confusing name" issue templates.
4. **Parse time on your machine.** Done for the golden inputs (see the Windows 11 result). The
   corpus part is dropped with the corpus.
5. **Decide the open questions above.** Done in D-078 and D-079, except the points marked open.

The research index lists this report.
