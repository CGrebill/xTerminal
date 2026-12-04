# Spike LANG: the command language

Checked: 2026-12-04. Status: **in progress**. The skeleton and the golden tests are done. The
history corpus and the 20-task writing test are waiting for the owner.

> Roadmap M0, Spike LANG (S-17, AQ-72), and M0 exit criterion 3: "the skeleton runs the §4.4
> examples as headless golden tests". This report gives evidence, not decisions. The go bars are
> in the roadmap's spike table.

## What was built

| Part | Where | Covers |
| --- | --- | --- |
| Value types, parameter attributes and descriptor members | `src/XTerminal.Extensibility/ValueTypes.cs`, `ParameterAttributes.cs`, `CommandAttribute.cs` | §3.3 kinds of parameter, §4.2 shapes |
| Command language | `src/XTerminal.Core/Language/`: `CommandLanguage`, `Resolver`, `Binder`, `Tokenizer`, `Vocabulary`, `Rendering` | The pieces listed below |
| Golden tests | `tests/XTerminal.Core.Tests/Language/`: `LanguageGolden.json` (167 cases), fixture packs, fakes for the existence caches | §10.7 language layer |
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
| `~` wasn't expanded (AQ-61) | A bare `~` in a path value binds as `Home`. |
| Rendering didn't always round-trip (§4.10) | Lone operators in `Run` arguments are quoted, and assignments render as `NAME="a b"`. A form with no round-tripping text renders as text that runs no other command, or else as its id form's JSON. |
| `histories` wasn't the other number of `history` | Consonant + `y` becomes `ies`, and back. |
| A long teaching paste overflowed the stack; keyword collisions were quadratic | Suggestions, teaching rows and CommandLine values nest at most 4 levels. Each keyword or special word is checked once. |
| Nits | "Remember this choice" isn't offered for an empty chooser. A spelling that sets one parameter twice is refused. |

## Open questions for the owner

The skipped review cases (`ReviewCasesOpen.cs`) each carry their question as the skip reason.

1. Two plugin packs with the same spelling or word spelling: should the chooser open, as §4.5
   says for words and kinds? Today the first pack loaded wins.
2. An escaped quote around an operator in a `Run` tail (`Run git commit -m "fix \"a && b\""`):
   which quoting rule decides? Today the line opens the chooser with no parts.
3. Should `1>` and `2>` join AQ-78's operator list?
4. `Undo #999` and `Run #999` run. §4.2 says a single-reading command never consults existence.
   Should `BlockRef` declare `[MustExist]`?
5. A user's pack-level `"arrow": "never"` fails the whole Vocabulary. Should it be refused,
   ignored on non-ReadOnly rows, or allowed?
6. An update that adds a built-in word equal to a user word should flag the row (§4.5). That
   needs a notice channel and a way to tell an update from a rename. Today `Build` refuses.
7. Must a spelling pattern start with a literal word? Today a user row `{Targets}` matches every
   line.
8. `~\src` → `Home\src` and `%VAR%` (AQ-61):
   - Both need a rule for resolving a path that starts with a special word.
   - `%VAR%` also needs the environment in `ParseContext`.
   - Only a bare `~` is done.
9. `ToCanonicalText` has no failure result.
   - A form that no text parses back to, such as a `PathPattern` with a space, renders as its
     JSON.
   - `Navigate ~` stores `Target = Home`, which renders as `Navigate Home`. That parses back as
     the keyword `Home`: the same place, but not the same form.
10. Contract edits to confirm:
    - The strip line of `delete-branch-feature` adds `· Undoable`, which §4.8's literal example
      doesn't show. The case is now labelled `derived`. Amend §4.8, or drop `Undoable` from the
      strip.
    - The fixture `ls` row accepts `-l` as having no meaning (AQ-80 names `-la`).
11. API shape (§3.2, §3.3), for the M1 review:
    - `IValueType` has `Parse(ValueToken)` with no `BindContext`.
    - Module value types live in Extensibility, and Core checks existence by `typeof`.
    - `ValueShape` has no None, Url or Items.
    - These names are invented and need confirming: `Severity` (in Core), `OptionAttribute.Safety`,
      `KeywordAttribute`, `RawTailAttribute`, `Role.Format`, `ProgramRef`.
12. Review nits that were left as they are:
    - `Force` on `Push` and `Delete branch` waits for the safety classifier.
    - `build.cmd` opens with its default app.
    - Windows flags match case-sensitively.
    - An unterminated quote closes at the end of the line.
    - A partly quoted token (`Navigate "U"p`) is still read as the keyword.

## What the owner still has to do

1. **History corpus (go bar: 90% of lines have the intended command on top or in the chooser's
   first three).**
   - Put a redacted export of your command history in `spikes/LANG/private/` (git-ignored).
   - Label a sample with ids.
   - Run it with `--here` in the folder it came from (see the spike README).
   - Record the hit rate and the misses here. Don't copy any private lines in.
2. **Public common-spellings list (Spike LANG (c)).** Run the AQ-80 list through the spike once
   it exists as a file.
3. **20-task writing test (go bar: 18 of 20 unaided).** Write 20 everyday tasks using only the
   strip for help, label them, run them, and record the result here.
4. **Parse time on your machine.** Run `--quiet` on the golden inputs and on the corpus, and
   record the numbers next to the container's.
5. **Decide the open questions above.** Then unskip or correct the matching review cases.

The research index (`docs/design/research/README.md`) doesn't list this report yet.
