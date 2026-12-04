# Conventions

The rules every command, module and doc follows. The sources are linked; where this summary and a
source differ, the source wins.

## Command naming (D-070, D-072)

The full rules and the word list are in [architecture §9.6](../architecture/extensibility.md).
Status: the principles are Decided (D-070, D-072) and the word list is Accepted (D-073). Kinds,
readings, option rules and the id shape are Proposed (D-070 spec). In short:

- **One word, then arguments.** A command is one word, normally a verb: `Status`,
  `Navigate src`, `Delete bin`, `Commit "Fix login"`. Built-ins use only the 58 approved words
  (Accepted, D-073). Plugins and scripts may add words, with a warning.
- **Kinds come from the arguments.** `Delete bin` deletes a folder because `bin` is a folder.
  When the arguments can't tell kinds apart, a lowercase kind word comes first:
  `Delete branch feature`, `Show history`.
- **No multi-word names.** They are a last resort, each recorded as an exception. There are none.
- **Plain English.** No abbreviations, jargon or program names as words (D-045).
- **Options** are whole PascalCase words, positive (`IncludeHidden`, not `NoHidden`), never single
  letters.
- **Ids, not words.** Every command has a fixed id of the form `<module>.<word>[-<kind>]`
  (`files.delete`, `git.delete-branch`), never derived from its words. Words are default labels
  in the user's Vocabulary. Saved data stores ids (architecture §4.10).

## Analyzers (XT01xx)

| Rule | Checks |
| --- | --- |
| XT0101 | Command word: one word, PascalCase, on the approved list |
| XT0102 | Kind word: one lowercase plain-English word, only when needed |
| XT0103 | Dispatch: no duplicate (word, kind); ties only where recorded (`Run`) |
| XT0104 | Options: whole words, positive booleans, no clash with role or kind words |
| XT0105 | Every command declares `Safety`; modifying commands have a preview path |
| XT0106 | Every command, parameter and item type has a summary |
| XT0107 | Every command has an `[Example]` in default words that parses and binds to its declared id |
| XT0108 | Vocabulary validation |
| XT0109 | Commands that approve, trust, install plugins or change the Vocabulary declare `UserOnly` |
| XT0201 | Item types have a serializable shape and a stable id |

Status: Proposed (D-070 spec). Until third-party loading ships (M5), the registry validation test
checks these for built-ins (architecture §10.7). Then they ship as Roslyn analyzers: errors for
built-ins, warnings for plugins.

## Docs requirements (D-061, D-066)

- Every command needs a summary, a summary for each parameter and at least one example. The build
  will fail without them. This holds for plugin, script and AI-written commands too.
- Examples in descriptors and in shipped Markdown (`user/`, `extending/`) are written in default
  words and declare the id they expect. CI parses and binds each one against a fixture Here.
- Reference pages (commands, settings, panels, keys, errors) are generated from metadata. Don't
  write them by hand (architecture §10.10).
- Every error id has a page.

## Decisions

- Nothing is decided until it is recorded in [design/decisions.md](../design/decisions.md).
- The log is append-only. To change a decision, add a new entry that supersedes the old one.
- IDs are stable and never renumbered. The ID families are listed in the
  [docs index](../README.md) (Conventions).
- Research findings are evidence, not decisions.

## Code and docs style

- Code: `.editorconfig`, `dotnet format`, nullable on, warnings as errors in CI
  ([process.md](process.md)).
- Public API: prefer abstract base classes and records with `init`; add interface members only as
  default members; never change an enum value's meaning (architecture §9.5).
- Docs: plain, short sentences; tables where useful; every spec item has a status.
