# Proposal: native command environment

> **Proposed.** Implements the direction accepted in D-044. Its questions N-01..N-08 are all resolved
> (§7). Research in progress: `research/process-hosting.md`, `research/prior-art.md`,
> `research/structured-tools.md`.

> **Direction accepted (D-044); superseded in detail by `architecture/`, kept as rationale.**
> Do not implement from this page. Where it differs, the architecture and later decisions win:
> - `?` is the only free-text trigger for the AI (D-063); free text without `?` opens the index
>   chooser (architecture §4.3).
> - The AI gets five flat tools and writes command lines, not one tool per command (§8.3, AQ-30).
> - **Naming is superseded by D-070 and D-072.** Commands are one word, normally a verb, followed
>   by arguments (`Status`, `Commit "Fix login"`, `Copy src ToHere`, `Delete branch feature`), and
>   their words are defaults in a renamable Vocabulary (`proposals/vocabulary.md`). The two-word
>   names on this page (`Copy Folder ToHere`, `Help Copy Folder`, `Git Status`, `Git Commit`,
>   `Git Log`, `Open Separate Window`, `Navigate Projects`) and the `Find Files *.cs | Count`
>   example are historical; see architecture §4 and §9.6 for the current words. git runs through
>   its CLI, not LibGit2Sharp (§7.8, AQ-28).
> - dotnet runs out of process; never in-process MSBuild (§7.8).
> - Commands write to a push `IResultWriter`, not `IAsyncEnumerable<Result>` (Design rationale).
> - State is per Console, with no session variables (AQ-14); no "workspaces" (AQ-41).
> - §5(b)'s colour question is answered by AQ-21 (strip all escapes; D-067).

## 1. The idea in one paragraph

xTerminal is a window where you type commands and get results. A command is **C# code running
inside xTerminal**: built in, from a plugin, or a C# script you wrote. It receives typed
arguments and returns **structured results**, which xTerminal draws with real UI controls. Results
include text, tables, file lists, trees, images, diffs, progress bars, errors and links. Nothing
pretends to be a 1970s video terminal: no escape codes, no character grid, no cursor addressing.

## 2. How a command runs

```mermaid
flowchart LR
    A[You type: Copy Folder ToHere] --> B[Parser: matches the text to a command definition]
    B --> C[Binder: converts arguments to typed parameters]
    C --> D{Safety check}
    D -->|safe or approved| E[Command runs in-process, async]
    E --> F[Streams results: progress, items, messages]
    F --> G[Result block in the UI]
    E --> H[Status: success / failed / cancelled]
    H --> I[Edge pulse + notifications]
```

- **Each command is a block** in the session: the input, live output while it runs, the final
  result, the duration and the status. Blocks can be collapsed, copied, re-run, shared with the
  AI or exported.
- **Async and cancellable:** every command gets a `CancellationToken` (Ctrl+C or a stop button)
  and a progress reporter. Long commands never freeze the UI.
- **Session context:** current directory ("Here"), variables, history and environment
  variables, per tab.

## 3. Defining a command (sketch, not final code)

```csharp
[Command("Copy", "Folder", Safety = Safety.Modifies,
         Summary = "Copies a folder and its contents.")]
public sealed class CopyFolder : ICommand
{
    [Argument(0, Summary = "Folder to copy")]       public required DirectoryPath Source { get; init; }
    [Argument(1, Summary = "Where to put the copy")] public required DirectoryPath Destination { get; init; }
    [Option("Overwrite")]                            public bool Overwrite { get; init; }

    public async IAsyncEnumerable<Result> RunAsync(CommandContext ctx, [EnumeratorCancellation] CancellationToken ct)
    {
        // ctx.Here, ctx.Progress, ctx.Confirm(...), ctx.Ai, ctx.Settings ...
        yield return Result.Progress(...);
        yield return Result.Message($"Copied {n} files.");
    }
}
```

All of this follows from the metadata:
- **Completion and highlighting:** the parser knows every command, argument and type, so
  completion is exact: folder names for `DirectoryPath`, enum values, option names.
- **Help:** `Help Copy Folder` is generated.
- **AI tools:** every command is a tool the AI can call, with its schema. `Safety` drives the
  approval policy (D-012, D-038) with no guessing from command text.
- **Plugins and scripts:** a plugin assembly (D-032) or a C# script (D-030 layer 4) just
  contributes more command classes. The built-in commands use the same API.
- **Command palette (D-016):** UI actions and commands share one registry.

## 4. Command syntax

**Principle accepted (D-045): self-descriptive words.** Historical: the Verb-Noun word order
below is superseded by D-070 (one word, followed by arguments); the grammar is in architecture §4.

The owner's example is `Copy Folder ToHere`. The design questions:

| Topic | Options |
| --- | --- |
| Word order | Verb-Noun-arguments (`Copy Folder src ToHere`), like PowerShell's Verb-Noun but space-separated |
| Special words | Keywords such as `Here`, `ToHere`, `Desktop`, `Clipboard`, `Last` (the previous result) |
| Arguments | Positional; named (`Overwrite`, `-Overwrite`, `Overwrite:true`?); quoting for spaces |
| Case | Case-insensitive matching, with the canonical casing shown |
| Composition | Pass one command's result to another? (`Find Files *.cs \| Count`), or use `Last` instead of pipes |
| Scripting | Loops and conditions in this syntax, or "for anything beyond one command, write C#" |
| Natural language | Free text goes to the AI, which proposes a real command for you to confirm |

**Leaning:**
- Keep the command line simple and predictable: verb, noun and arguments, with exact completion.
- C# is the scripting language. Multi-step logic is a C# script command, not a new
  mini-language.
- The AI covers the fuzzy "just say what you want" case.

## 5. External programs: the one hard problem

`dotnet`, `git`, `npm`, `winget` and every other `.exe` are separate programs that write bytes. They
were written assuming a terminal. Three mechanisms, which can be combined:

### (a) Native wrappers: structured, the preferred path
xTerminal commands that talk to tools through their **libraries or APIs**, not their console
output:
- **git** through a git library (e.g. LibGit2Sharp, licence check pending) or git's
  machine-readable output (`--porcelain`). Results are real objects: changed files, commits,
  branches, diffs. This is where D-020 lives: `Git Status`, `Git Commit`, `Git Log`.
- **dotnet** through MSBuild/NuGet/test-platform APIs. Build errors become real error objects
  with clickable locations, and test results become a table. This is where D-009 lives.
- Over time: the commands a .NET developer uses daily get native wrappers.

### (b) Run any program, captured: the generic path
`Run npm install`, or just typing a program name, starts it as a child process with its output
captured through plain pipes.
- Output appears as text in the block. stdin is a simple input box for line-based questions
  (y/n, "package name:").
- **Colour:** programs either emit plain text, or can be asked for colour (env vars and flags,
  research pending). xTerminal would interpret **colour codes only**: no cursor movement, no
  screen. Render colours, or strip them? **Answered: strip** (N-04, AQ-21, D-067).
- **Progress bars** that redraw a line with `\r` are shown as a single updating line.
- **git's editor and pager** are redirected to xTerminal itself: `GIT_EDITOR` opens a built-in
  editor panel and waits; the pager is disabled or replaced by a viewer. Research is
  confirming the details.
- Ctrl+C stops the process tree (Job Objects).

### (c) Hand off to a real console window: the escape hatch
Some programs need a real console: full-screen tools, some password prompts, anything that
talks to the console API directly. For those, xTerminal opens them **in a separate console
window** (outside xTerminal) and records the exit code in the block when it closes. xTerminal
itself still contains no terminal emulation.

**Decided (D-046):** native wrappers first. (b) and (c) are fallbacks for programs that have no
wrapper.

## 6. What carries over from earlier decisions

| Earlier decision | Status under this model |
| --- | --- |
| D-004/D-008/D-010/D-012 AI | **Stronger.** Commands are typed tools with schemas and safety levels; context is structured blocks, not scraped text |
| D-005/D-029 ReadyToRun, self-contained | Unchanged. JIT is needed for plugins and C# scripts |
| D-007 embeddable core / IDE door | **Simpler.** The core is the command engine plus the session model; the IDE door is the same JSON-RPC API |
| D-009 .NET integration | **Core of the product** via native wrappers |
| D-013 Avalonia | Stays. No grid renderer; blocks are Avalonia controls (virtualized list) |
| D-014 Performance/Glass | Stays |
| D-015 panels, D-016 palette | Stay |
| D-017 edge pulse | Stays, driven by command status. The "bell" event is dropped |
| D-018 command library | Stays. Entries are real commands with parameters |
| D-019 JSON settings, D-040 location | Stay |
| D-020 git scope | Stays, via native wrappers |
| D-022 performance | Redefine: typing latency, command start time, large-result rendering (virtualization) |
| D-023 editing keys, multi-line, ghost text | Stay, now for xTerminal's own command line |
| D-024 profiles | Rethink. No shells to preset; perhaps "workspaces" (folder, environment, variables) |
| D-025 themes/fonts | Stays. Monospace is used where it helps (code, tables), not everywhere |
| D-026 output highlighting | Mostly automatic from structured results; still applies to captured text from (b) |
| D-030 extension layers | Stays. Layer 4 (C# scripts) becomes central |
| D-032 in-process plugins | Stays: plugins are command packs |
| D-038 security/a11y | Stays, minus VT-specific items. Accessibility gets easier: real controls, not a grid |

## 7. Open questions (to discuss)

All of N-01..N-08 are now resolved. The related questions AQ-78, AQ-79 and AQ-87
(`architecture/open-questions.md` §13.9) are Accepted (D-069).

- **N-01:** **Resolved (D-045):** self-descriptive syntax.
- **N-02:** **Resolved (D-046):** native wrappers first.
- **N-03:** **Resolved (D-047):** C# is the scripting language.
- **N-08:** **Resolved (D-049):** task-centric names; familiar spellings are teaching aliases
  (then `git status → Show Changes`; now `git status → Status`, D-070, D-072).
- **N-04:** Colour from captured external programs: render or strip?
  **Resolved (D-067, AQ-21, owner answer):** strip every escape sequence and set `NO_COLOR`.
  Captured programs show plain text; rich output comes from native wrappers.
- **N-05:** Is the escape hatch (c) acceptable for programs that need a real console?
  **Resolved (D-046):** yes, programs that need a real console open in a separate window.
  Its names are AQ-22, **accepted as recommended (D-067 default):** the "separate window" names
  (`Run <program> InSeparateWindow`, `Open Separate Window`), because "Console" now means the
  panel (D-057). Under D-070 the second is `Open window`. Related: AQ-87 (interactive CLIs on the
  captured route), Accepted (D-069).
- **N-06:** Which native wrappers come first (git, dotnet, file operations, ...)?
  **Resolved by AQ-27, accepted as recommended (D-067 default):** Files (built in), git, dotnet
  (build, test, run, project awareness), NuGet, then System, in that order. Everything else runs
  captured until a wrapper earns its place.
- **N-07:** Composition: pipes between commands, a `Last` reference, or neither?
  **Resolved by AQ-11, accepted as recommended (D-067 default):** no pipes. Commands combine
  through `Last`, `Selection`, collections, actions and script commands; `|` stays reserved.
  Related: AQ-78 (shell operators typed in a line) and AQ-79 (multi-step library entries), both
  Accepted (D-069).

## 8. Additions agreed after the first draft

- D-050: actions on results, undo and preview, parallel commands, AI-written commands.
- D-051: no remote/SSH for now.
- D-052: elevation through a small elevated helper.
- D-053: shortest self-descriptive form (e.g. `Navigate Projects`, `Navigate Up`). Superseded in
  part by D-070: one word is now the default, and `Navigate` stays.
