# AGENTS.md

Rules for AI coding agents working on xTerminal. Human contributors should follow them too.

## What xTerminal is

xTerminal is a Windows 11 command environment for .NET developers, written in C# with Avalonia 12.
You type a one-word command (`Status`, `Navigate src`, `Delete bin`), C# code inside xTerminal
runs it, and it returns typed results that are drawn as real controls. It is not a terminal
emulator and does not host a shell ([vision](docs/design/vision.md), D-044).

## Where we are

**M0 of the [roadmap](docs/design/roadmap.md)** (spikes and walking skeleton). The design phase is
complete (D-075). The solution skeleton exists; most assemblies don't yet, and each is created
only when a milestone needs it (D-076).

## Hard rules

Never break these. If a task seems to need it, stop and ask the owner. Rule 2 (D-065) is the
exception: it is a guiding principle, not a hard rule, so weigh it and ask when in doubt.

1. **No terminal emulation (D-044).** No PTY or ConPTY, no VT/ANSI emulator, no character-cell
   grid, no hosted shell. Not as a fallback, not hidden, not "just for one program". Captured
   programs get plain text: escape sequences are stripped, never interpreted.
2. **New, not retro (D-065).** No compatibility layers that recreate old behaviour. Familiar
   habits are handled by translation, not emulation: other spellings with the `→` arrow
   (`git status → Status`), `?` for the assistant, and help that points to the new way. Keep a
   convention only when it earns its place (Ctrl+C to cancel). D-065 is a guiding principle;
   ask "is this here because it's good, or because terminals always did it?"
3. **No unneeded complexity (D-048).** Every part is a module behind a small interface. A
   module gets its own assembly only when it needs a hard boundary (codes P, U, T, L, X, D in
   [architecture §2.1](docs/architecture/modules.md)). Otherwise it is a namespace. Keep the
   dependency rules of §2.3: built-in modules, plugins and scripts reference only
   `XTerminal.Extensibility` and `XTerminal.Extensibility.UI`; `XTerminal.Core` never references
   Avalonia, LLamaSharp, Roslyn, StreamJsonRpc, the MCP SDK or OS-specific APIs; `App` is the only
   composition root; only the helper exes are NativeAOT.
4. **Safety and approval (D-012, architecture §3.8, §8.4).** Every command declares `Safety`
   (`ReadOnly`, `Modifies`, `Destructive`). For the AI, RPC and MCP, anything beyond trusted
   `ReadOnly` needs approval with a preview; `Destructive` and `Elevated` always ask, whatever the
   settings. Side effects go through `ctx.Effects` and processes through `ctx.Processes`, so
   preview and undo stay honest. Nested commands inherit the root invoker.
5. **User-only stays user-only (architecture §3.4, D-074).** Commands that approve, trust,
   install plugins or change the Vocabulary declare `UserOnly` (`Approve`, `Deny`, `Trust`,
   `Install plugin`, `Uninstall plugin`, `Rename command`, `Create alias`, `Delete alias`,
   `Import vocabulary`, `Share`). Settings that touch safety or trust are user-only keys. The AI
   can read and explain them, never change them. Never add a path that lets the AI, RPC or MCP
   do these things.
6. **One-word commands (D-070, [§9.6](docs/architecture/extensibility.md)).** A command is one
   word, normally a verb. Built-in commands use only the approved 58 words (D-073); plugins and
   scripts may add words, with a warning. The kind of thing comes from the arguments. When the
   arguments can't tell kinds apart, a kind word comes first, as an argument
   (`Delete branch feature`, `Show history`). Words are plain English: no abbreviations, jargon
   or tool names. Options are whole PascalCase words, positive (`IncludeHidden`, not
   `NoHidden`), never single letters. Multi-word names are a recorded exception; there are none.
7. **Store ids, not words (D-072, architecture §4.10).** Every command has a fixed id
   (`files.delete`), never derived from its words. Words are labels in the user's Vocabulary.
   Anything saved (history, library, Steps, scripts) stores ids. Text lines in scripts and over
   `xtp/1` use default words only.
8. **Docs metadata is mandatory (D-061).** Every command has a summary, a summary for each
   parameter and at least one `[Example]` in default words that declares its expected id. Every
   example must parse and bind. This holds for AI-written commands too.
9. **Use the glossary (architecture §1.2).** "Console" is the command panel (never terminal,
   tab or shell). "Here" is the current folder. A run is a "block". The escape hatch for
   programs that need a real console is the "separate window".

Status of these rules: the principles are Accepted. The analyzer rules XT0101-XT0109,
`UserOnly` and the id shape are Accepted (D-075). Until third-party loading ships (M5),
they are checked by the registry validation test, not by analyzers.

## Where things live

| What | Where |
| --- | --- |
| Docs index and conventions | [docs/README.md](docs/README.md) |
| Vision, requirements, decisions, roadmap, panels | [docs/design/](docs/design/README.md) |
| Architecture, one page per section | [docs/architecture/](docs/architecture/README.md) |
| Building, code layout, conventions, process | [docs/contributing/](docs/contributing/README.md) |
| User docs (source of the in-app Docs panel) | [docs/user/](docs/user/README.md) (outline) |
| Extension author docs | [docs/extending/](docs/extending/README.md) (outline) |

**Code layout (D-076):** `xTerminal.slnx` at the root; `src/<Assembly>/` (one project per
assembly of architecture §2.2), `tests/<Assembly>.Tests/`, `tests/XTerminal.Architecture.Tests/`,
`spikes/<Spike>/` (throwaway, never referenced by `src/`, never shipped), `bench/`, `build/`.
Details: [docs/contributing/code-layout.md](docs/contributing/code-layout.md).

## Decisions

- Nothing is decided until it is recorded in
  [docs/design/decisions.md](docs/design/decisions.md). The log is append-only: to change a
  decision, add a new entry that supersedes it.
- IDs (`D-xxx`, `R-xxx`, `AQ-xx`, ...) and architecture section numbers are never renumbered.
- Don't settle a design question in code. If code would conflict with an Accepted decision,
  raise it with the owner. Research pages are evidence, not decisions.
- Never edit `docs/design/notes/original-notes.md`.

## Build and test

| Task | Command | Needs |
| --- | --- | --- |
| Build | `dotnet build xTerminal.slnx` | .NET 11 SDK (pinned in `global.json`) |
| Test | `dotnet test xTerminal.slnx` | .NET 11 SDK; the full app and its integration tests need Windows 11 |
| Format check | `dotnet format xTerminal.slnx --verify-no-changes` | .NET 11 SDK |
| A spike | `dotnet test spikes/<Spike>/<project>.csproj` (or `dotnet run`) | See the spike's README |

Add a package version to `Directory.Packages.props` (central package management) and its licence
to `THIRD-PARTY-NOTICES.md` before using it (D-011). Never commit `bin/`, `obj/` or anything
under `spikes/**/private/`. Set `AVALONIA_TELEMETRY_OPTOUT=1` and `DOTNET_CLI_TELEMETRY_OPTOUT=1`.

Warnings are errors in CI. The UI-free core is built and tested on Linux as well as Windows.
Details: [docs/contributing/building.md](docs/contributing/building.md).

## Commits and pull requests

From [docs/contributing/process.md](docs/contributing/process.md):

- `master` is always releasable. Work on short-lived branches, merged by pull request.
- CI must pass before merging. Feature branches are squash-merged.
- Commit messages are conventional and descriptive.
- Each PR updates `CHANGELOG.md` (Keep a Changelog format) once it exists.
- Check every new dependency's licence for GPL-3.0 compatibility first (D-011). Versions are
  pinned in `Directory.Packages.props`.

## Writing docs

Plain, short sentences; tables where they help; no filler. Every spec item carries a status
(Proposed, Accepted, Decided, Implemented) and cites its decisions. Examples use default words.
Follow the conventions in [docs/README.md](docs/README.md).
