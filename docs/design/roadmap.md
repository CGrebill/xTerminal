# Roadmap

> **Reflects decisions D-001..D-088.** Replaces the terminal-emulator roadmap (obsolete since
> D-044).

**Status: Accepted (AQ-70, D-067).** The owner adopted milestones M0 to M5 and the slice map in
place of D-033's milestone order; D-033's release rule stays. This plan follows `architecture/`
and its suggested slices (architecture §12.3, AQ-46); a bare § number here is an architecture
section. Where it departs from those slices, the
departure is stated. AQ-01 to AQ-76 are decided (D-067, D-068); AQ-48's word list, which D-070
reopened, is approved by D-073. AQ-77 to AQ-95 are decided by D-069, except AQ-81, which D-070
replaces, and AQ-93, which D-071 answers. AQ-96 to AQ-100 are decided by D-073. **No AQ is open.**
The one-word command language (D-070) and the Vocabulary (D-072) are Accepted as principles, and
their words are Accepted (D-073); the rest of their design is Accepted (D-075) (architecture
§4, `proposals/vocabulary.md`). D-074 (the assistant changes settings through `Set`, with
approval) is Accepted, with its details accepted by D-075 (architecture §8.3, §8.4, §10.1). Scope
items that depend on them say so.

**How to read it**

- Every milestone has a goal, a scope (with architecture sections as `§n.n` and decisions as
  `D-xxx`), exit criteria and key risks. Scope items settled by an owner answer carry
  **Accepted (AQ-nn, D-067)**, **Accepted (AQ-nn, D-069)** or **Accepted (AQ-nn, D-073)**; items
  that follow details of the language spec carry **Accepted (D-075)**. No item waits on an
  open question any more. Words that were open choices cite their answer, for example
  **(AQ-99, D-073)**.
- **AQ numbering continues the architecture's series** (AQ-01 to AQ-69 live in architecture §13).
  Questions that exist only because of this plan are **AQ-70 to AQ-76** (section "Open questions
  for the owner"). **AQ-77 to AQ-95** (the daily-use and first-week review) live in architecture
  §13.9, and **AQ-96 to AQ-100** (word choices for the one-word commands) in architecture §13.10, so every
  AQ id in the docs means one thing.
- Spikes S-01 to S-18 are the architecture's (§12.2). This plan added two of them, now in §12.2
  (AQ-72, D-067): **Spike LANG** is S-17 (the command language) and **Spike LIST** is S-18 (the
  Console's block list). This plan keeps their names.
- Opportunities OP-01 to OP-19 (architecture §14) appear only in the milestone their "Fits slice"
  column points to, through the slice map below. **OP-01 to OP-14 are adopted (AQ-69, D-067)** and
  planned in that milestone. **OP-15 to OP-19 are adopted (D-069)**, except OP-17, which is cut
  (D-088). OP-04's generic engine moved to Later (D-088). No exit criterion depends on any of them.
- There are **no dates or effort estimates**: none have been decided.
- Command names are **default words** in the one-word style of D-070 (`Status`, `Commit`,
  `Delete branch`). They follow the 58-word list of architecture §9.6, approved by D-073 (AQ-48,
  which D-070 had reopened). Users can rename every word in the
  Vocabulary (D-072); saved things store command ids, so renames never break them.
- **No milestone contains a PTY, ConPTY, VT/ANSI emulation, a character grid or a hosted shell,
  not even as a hidden fallback (D-044).** Programs without a wrapper run captured (text only,
  every escape sequence dropped) or in a separate window outside xTerminal (D-046).

---

## Principles of this plan

| Principle | Consequence for the order | Source |
| --- | --- | --- |
| **Command coverage is the main risk** | Files, navigation, running programs, git and .NET come before any look-and-feel polish. Each early milestone is judged by a daily-use checklist, not by a feature list. | D-046 (wrappers are "a large but incremental body of work"), §12.1; AQ-70 |
| **Prove the risky parts first** | M0 runs spikes on the owner's machine before the code they gate is written. Each spike has a fallback (§12.2), so a failed spike changes the design, not the plan's existence. | D-022 (benchmark harness from the start), D-041 |
| **Every milestone is releasable** | From M1 on, each milestone ends with an installable, usable build with docs and release notes. The owner declares 1.0 (D-033). M0's release is limited (AQ-71). | D-033, D-031, D-041 |
| **Small, modular, swappable** | Each milestone adds modules behind the interfaces of architecture §1.4 and §2. Nothing is built "for later" unless a later milestone needs it and the interface is cheap now (the public API is used by built-ins from M0, D-032). | D-048 |
| **New, not retro** | Familiar spellings arrive as teaching aliases, the Vocabulary's other spellings (`cd`, `ls`, `git status`), never as emulation. | D-049, D-064, D-065, D-072 |
| **The assistant is optional at run time** | Every milestone works with no model installed; AI surfaces appear in M3 and degrade to "Set up the assistant". | D-004 |

---

## Overview

```mermaid
flowchart LR
    M0["M0<br/>Spikes and walking skeleton"] --> M1["M1<br/>Core environment:<br/>files, navigation, programs"]
    M1 --> M2["M2<br/>Developer core:<br/>git, .NET, NuGet"]
    M2 --> M3["M3<br/>Assistant and<br/>script commands"]
    M3 --> M4["M4<br/>Look, layouts<br/>and the machine"]
    M4 --> M5["M5<br/>Extensibility and<br/>the IDE door"]
    M5 --> L["Later"]
    S0["M0 spikes:<br/>S-01, S-02, S-04..S-08, S-10,<br/>S-11, S-12, S-16, LANG, LIST"] -.gates.-> M1
    S0 -.gates.-> M2
    S0 -.gates.-> M3
    S1["S-09, S-15"] -.start of.-> M1
    S4["S-03"] -.during.-> M1
    S2["S-13"] -.start of.-> M2
    S3["S-14"] -.start of.-> M4
```

| Milestone | Goal in one line | Release | Status |
| --- | --- | --- | --- |
| **M0** | Run the risky spikes on the owner's machine; stand up the skeleton, CI and the release pipeline | Walking-skeleton build, not announced | Accepted (AQ-70, AQ-71, D-067) |
| **M1** | Use xTerminal every day for files, folders and running any program | First installer release (0.x pre-release) | Accepted (AQ-70, D-067) |
| **M2** | Do daily git and .NET work through native wrappers with structured results | 0.x pre-release | Accepted (AQ-70, D-067) |
| **M3** | The local assistant, AI-written commands and C# script commands | 0.x; first announced preview (AQ-75) | Accepted (AQ-70, AQ-75, D-067) |
| **M4** | Glass, themes, named layouts, floating panels in the window, System panels, elevation | 0.x | Accepted (AQ-70, D-067); floating panels in place of HUD mode (D-086) |
| **M5** | The control API, third-party in-process plugins | 0.x | Accepted (AQ-70, AQ-46, D-067); out-of-process extensions and MCP moved to Later (D-087) |

### Slice map (architecture §12.3 → milestones)

The architecture suggests five slices (AQ-46). This plan keeps their content but re-cuts it so the
core command set comes before polish, and places items §12.3 leaves out. The whole map is
**Accepted (AQ-70, D-067)**.

| Architecture slice | Milestone | Moved elsewhere, and why |
| --- | --- | --- |
| 1. Spikes S-01 to S-05, S-08, S-16; `Extensibility` and `Core` skeleton | **M0** | Added to M0: S-06, S-07, S-10, S-11, S-12, Spike LANG, Spike LIST, so script compilation, the MSBuild logger, the model, Recycle Bin undo, git status cost, the grammar and the block list are known before the milestones that need them (AQ-72). The release pipeline starts here (S-16 needs an installer). To **M1**: S-03 runs during M1; until it passes, git sign-ins use the separate window (D-082). |
| 2. Usable core and first release | **M1** | To **M4** (polish): Glass, theme packs beyond the defaults, background images and GIFs, expressive motion, named layouts, settings live preview. Scheme import is cut (D-086). |
| 3. Developer wrappers and panels | **M2** | To **M1**: the askpass and `xterminal-bridge` helpers and a basic Editor module, because captured `Run git commit` must not hang in M1 (§12.1) and the stop ladder already needs `xterminal-bridge ctrl-signal` (§7.6). To **M4**: System Monitor, System Info and the chart view (look-and-feel widgets, not command coverage); OP-10 is adopted, so the chart view stays in M2. |
| 4. AI | **M3** | Adds the Scripting module, which AI-written commands need (§8.6), and opens hand-written script commands in the same milestone (AQ-34). Scripts compile with the installed .NET SDK, not a shipped Roslyn (D-084). |
| 5. Extensibility and HUD | **M5** (extensibility), **M4** (floating panels), **Later** (HUD, out-of-process extensions, MCP) | Floating panels inside the window go with the other look-and-layout work in M4, after Tiled mode and after S-08 (§6.5, AQ-37). The desktop-wide HUD moves to Later (D-086). Out-of-process extensions and MCP in and out move to Later (D-087). |
| Not placed by §12.3 | | Session restore (D-024) and crash recovery → **M1**; command library (D-018) → **M2** (AI-saved entries in M3); image results (R-013) → **M1**, animated GIFs and background images (R-014) → **M4**; accessibility (D-038) → **M1**; result actions, undo, preview and parallel commands (D-050) → **M1**; elevated helper (D-052) → **M4**; the Tiled taskbar flash and overlay badge (AQ-66) → **M1**, because the IDE often sits in front of xTerminal from the first day. |

---

## M0: Spikes and walking skeleton

**Goal.** Answer the questions that could change the architecture, measured on the owner's
machine, and stand up the skeleton every later milestone builds on: the public API, the UI-free
core running headless golden tests, CI, the benchmark harness and the release pipeline.

**The machine.** Windows, a Ryzen-class CPU, an AMD Radeon RX 6500 XT with 4 GB VRAM, 16 GB RAM
(D-022). Spikes run on a self-contained ReadyToRun build (D-005, D-029), not under the debugger.
Every spike writes a short report with its numbers (in `research/`) and, where it settles an AQ,
a proposed decision entry.

### Scope

**Spikes.** The set and the go/no-go bars are Accepted (AQ-72, AQ-73, D-067). The fallbacks are
the architecture's (§12.2).

| Spike | Question (short) | Go bar | If it fails | Gates |
| --- | --- | --- | --- | --- |
| **S-01** Captured git without hooks | Does git hang on the invisible `CONIN$`; does `GIT_TERMINAL_PROMPT=0` make it fail fast; do console grandchildren stay windowless? With S-02: a matrix of daily CLIs (git, dotnet, npm/npx, docker, gh, az, winget, pip), recording which refuse, change behaviour or wait without a console (§7.3; AQ-87). Rows for programs the owner doesn't use run on CI `windows-latest` (D-081) | Fast, explained failure; no visible windows; every matrix row has a routing entry | Route affected programs to the separate window; extend profiles | M1 captured `Run` |
| **S-02** Stop ladder and jobs | `ctrl-signal` reaches only the command's tree for `dotnet run`, `npm run dev`, `python`; suspended start + per-command job nested under `KillOnParentExit`; `dotnet build` twice (build-server survival); `.cmd` escaping (`npm install "pkg@^1"`) (§7.3, §7.6). The npm and python rows run on CI `windows-latest` (D-081) | Stop visible < 300 ms (§10.6); no orphaned processes; build servers survive | `CreateNewProcessGroup` + CTRL_BREAK; else close stdin → job kill. The M0 miss (about 0.6 s) is answered by D-082: close input and send Ctrl+C together | M1 |
| **S-03** Askpass and GCM (runs during M1, D-082) | Win32-OpenSSH honours `SSH_ASKPASS_REQUIRE=force` without a console; GCM dialogs parent to the window (`GCM_MODAL_PARENTHWND`) | `git fetch` over HTTPS and SSH prompts in the block or in a parented GCM dialog | Route those git operations to the separate window. In force from M1 until S-03 passes (D-082) | The in-block sign-in in M1 (not M1's start), M2 |
| **S-04** Encodings | Bytes written by `cmd /c dir`, a .NET console app and Python for non-ASCII names under `CreateNoWindow`. The Python and pwsh rows run on CI `windows-latest` (D-081) | Correct text with per-program profile entries | Per-program encoding entries (already the design) | M1 |
| **S-05** Separate window | With Windows Terminal as the default terminal application: exit code and job membership kept (§7.7) | Exit code recorded in the block; Stop works | `hold` wrapper relays the exit code over the child channel | M1 |
| **S-06** Script commands | Roslyn compile → collectible load context → unload; cold and warm compile latency (Roslyn ReadyToRun); Roslyn size; shipped reference assemblies vs implementation assemblies (§9.3) | Compiles and loads; latency and size recorded; startup never loads Roslyn | Restart hint after N reloads (the default anyway); rely on the cache | M3 |
| **S-07** MSBuild logger | Which TFM every supported SDK loads; behaviour when it can't load; central vs distributed logger with worker nodes (§7.8) | Per-project progress and `Diagnostic`s from logger events on the supported SDKs (today SDK 10 and SDK 11), run side by side on CI `windows-latest` (D-081) | Console-logger canonical lines and SARIF; binlog replay | M2 |
| **S-08** Avalonia 12 on net11.0 (D-013) | Self-contained R2R startup and memory; AvaloniaEdit and TextMateSharp on Avalonia 12; virtualizing table at the 200k cap; composition mode per process or per window; transparency on the low-latency swap chain; keystroke-to-photon in both modes; in-app blur over Mica/Acrylic (§6.7) | Warm start < 500 ms and idle < 150 MB (D-022 kept, §10.6; D-082 makes them a goal and a rough aim); keystroke < 16 ms median | Adjust targets; plain `TextBox` input; another table control; AQ-37 options | M1, M4 |
| **S-10** Local model | Gemma 4 E2B-it GGUF (text-only, no vision projector) on Vulkan, partial offload and CPU: time to first token, tokens/s, RAM and VRAM with xTerminal running; per-request grammar through LLamaSharp; whether its `IChatClient` emits tool calls; interactive latency during a chat turn; shortlist accuracy on a first eval set (§8.1, §8.3) | See AQ-73 | CPU fallback; smaller shortlist; plain-text command lines without grammar | M3 |
| **S-11** Recycle Bin undo | Programmatic restore from the Recycle Bin; does `CanRecycle` predict the shell on UNC, USB, oversized and long paths (§3.6) | Restore works; prediction matches on every tested case | Undo opens the Recycle Bin with the item selected ("assisted"); unknown volumes treated as Destructive | M1 |
| **S-12** git status cost | `git --no-optional-locks status --porcelain=v2 -z` on a large repository (§7.8) | First items < 300 ms on a 10k-file repo (§10.6) | git's built-in fsmonitor; `--untracked-files=no` for the status-bar count | M2 |
| **S-16** Install paths | Install to a path with spaces and non-ASCII characters: git commit (editor), git fetch (askpass), `dotnet build` (logger argument), `.cmd` shims; are unsigned NativeAOT helpers blocked by Smart App Control or antivirus (§10.8) | All four work; helpers run | Quote and escape per route; helper self-test routes affected operations to the separate window | M1 |
| **Spike LANG** Command language | A prototype of the tokenizer, the Vocabulary snapshot, one-word dispatch (kind words, shapes, the existence caches and the collision rule), binder, spelling matcher and strip text (§4.1-§4.5, §4.8; D-070, D-072) against (a) every worked example of §4.4, (b) a corpus of real command lines from the owner's own history, redacted and kept out of the public repo, and (c) the public common-spellings list (AQ-80), including pasted lines with shell operators (AQ-78). Then the owner writes 20 everyday tasks with only completion and the strip to help (the "easy to read, hard to write" check, prior-art.md §4) | Every §4.4 example resolves as documented; no ambiguous line auto-runs; parse + classify < 2 ms; for at least 90% of corpus lines the intended command is the top candidate or in the chooser's top three; the owner completes at least 18 of 20 tasks unaided; no arranged newcomer test (AQ-93, D-071); the corpus and the writing test are dropped (D-080) | Change the grammar rules (AQ-07, AQ-08) or the rename map (AQ-48) before M1, not after | M1 |
| **Spike LIST** Block list | The Console's block list in Avalonia 12: 500 mixed blocks (text, table, file list) with collapsed and off-screen blocks holding data, not controls; one block ingesting captured text at 50 MB/s while the user types; frame-batched appends (§6.3) | Keystroke < 16 ms median and < 33 ms p99 during the flood; scrolling at 60 fps; idle < 150 MB with 500 blocks (§10.6; a rough aim since D-082) | Collapse finished blocks to summaries by default; per-block scroll regions; a custom virtualizing panel | M1 |

S-09, S-13, S-14 and S-15 run at the start of the milestone that needs them (M1, M2, M4, M1).
S-03 runs during M1 (D-082). S-06 measured the Roslyn route; D-084 replaces it with the installed
.NET SDK, and M3 measures that route on the owner's PC.

**Skeleton** (kept, not thrown away; the spike code itself is throwaway):

- `XTerminal.Extensibility` with the command contracts of §3.2 and §3.10, marked *preview*
  (D-032, AQ-34), and `XTerminal.Core` with the registry, language and runner interfaces
  (§1.4, §2.2). Built-ins compile only against the public API from the first commit (§2.3 rule 1).
- `CommandHost` running headless (§2.4), so the embeddable, UI-free core (D-007, D-060) exists
  from day one and the language golden tests (§10.7) run without UI.
- Architecture tests for the dependency rules of §2.3; the core built and tested on Windows and
  Linux (D-003, §2.5).
- CI per `contributing/process.md`, which runs the test layers of §10.7 (AQ-46, D-067).
- The benchmark harness (D-022 consequence; §10.3 `EventSource` counters, §10.7 performance row),
  nightly, with trends kept.
- Release pipeline: self-contained ReadyToRun publish, NativeAOT helper projects, and a per-user
  installer build (D-029, D-031, D-040, D-042; tool per AQ-49), first used by S-16.
- `AGENTS.md` and the contributor docs skeleton (D-066). Both exist in outline; M0 fills in the
  build commands and the code layout once the solution exists.

**Opportunities.** OP-05 (script object model) is adopted (AQ-69, D-067). Its shape is best
settled while the API skeleton is built, since built-ins compile against it (§14, slices 1-2).

### Exit criteria

1. Every spike in the table has a report with numbers from the owner's machine, and each failed
   go bar has its fallback written into the affected architecture section. S-03 is the exception:
   it runs during M1, with its fallback in force until then (D-082). Rows for programs the owner
   doesn't use run in CI (D-081).
2. The shaping AQs that M1 depends on are decided (see "Decisions needed before each milestone").
3. The skeleton runs the §4.4 examples as headless golden tests on Windows and Linux CI.
4. A tagged build produces an installer that installs per-user to a path with spaces, starts, and
   uninstalls while asking about `data\`.
5. The benchmark harness reports startup and keystroke latency for the skeleton window.

### Status (2026-12-06)

The spikes ran on the owner's PC and in CI (D-081). The owner answered the open points (D-082).
Details and evidence: `m0-triage.md`.

| # | Done | Remaining to close M0 |
| --- | --- | --- |
| 1 | Reports with owner-PC numbers for every spike but S-03. The tool rows and SDK 10 and 11 ran in CI (D-081); the CI result copies are committed. The LANG corpus and writing test are dropped (D-080). S-03 moves to M1 (D-082). D-083 is recorded, and the architecture is updated with the fallbacks of D-082 and D-083: Stop, startup, memory, arguments, encoding, the job, the quiet hint, routing entries, the logger, the performance terms, segments, the input control, Smart App Control and Delete. | Two failed go bars have no fallback in the architecture yet: the S-12 touched-files case (935 ms against < 300 ms; whether a status may write the index is an owner question for §7.8, S-12.md) and the keystroke median during the 50 MB/s flood (16.76-17.06 ms in 4 of 5 configurations against < 16 ms; M1 work, triage miss 6). Optional: a redacted copy of the owner-PC WinProcess raw report. |
| 2 | Met: no AQ is open (D-075). | Nothing. |
| 3 | Met: all 176 golden cases pass on Windows and Linux CI (CI run 47694762156: Core.Tests 0 failed, 0 skipped). | Nothing. |
| 4 | The CI `installer` job passes: silent install to a path with spaces, start, upgrade, uninstall. | The owner merges to `master` (so `release.yml` is there), pushes a `v*` tag, and does one interactive uninstall that shows the `data\` question. |
| 5 | Met: startup and keystroke latency reported for the skeleton. | Nothing. |

No more speed testing on the owner's PC is needed for M0.

### Key risks

| Risk | Mitigation |
| --- | --- |
| Avalonia 12 has no official .NET 11 statement (ui-rendering.md) | S-08 first; if it fails outright, the owner decides between pinning and reporting upstream and changing the TFM (R-010) |
| 4 GB VRAM shared with the desktop and Avalonia (§12.1) | S-10 measures full, partial and CPU modes; the text-only model; one request queue (§8.1) |
| The grammar reads well but writes badly (AppleScript lesson) | Spike LANG against the §4.4 examples before any command is built on the grammar; the owner's daily use from M1 and the issue templates replace the history and writing tests (D-080) |
| Spike scope grows into M1 work | Each spike answers its question and stops; only the skeleton is kept |

---

## M1: Core environment: files, navigation and programs

**Goal.** The owner can use xTerminal as the place where daily file work and program runs happen:
navigate, list, find, copy, move, rename, delete with undo, open and edit files, and run any
program captured or in a separate window. This is the first installer release.

**Start-of-milestone spikes:** S-09 (screen reader on captured text and tables), S-15 (working
folders longer than `MAX_PATH`). **During M1:** S-03 (askpass and GCM). It gates only the in-block
sign-in, not M1's start; until it passes, git sign-ins use the separate window (D-082).

**From the M0 results.** The engineering points M0 left for M1 (process host, files, UI and
performance, language, release) are the checklist in `m0-triage.md` §3. Each cites its evidence.
They are part of this milestone's scope.

### Scope

**Command engine and language**

- Registry, descriptors from attributes, value types, item types and actions (§3.1-§3.4, §3.10;
  D-016, D-050).
- The language: grammar, binding, resolution and the Enter rule, completion, syntax highlighting,
  the interpretation strip and the chooser (§4.1-§4.4, §4.6-§4.8; D-045, D-053, D-070; R-011,
  R-019). Commands are one word with kind words and typed arguments (D-070): words Accepted
  (AQ-48, D-073); grammar and binding Accepted (D-075).
  A line that doesn't parse opens the index chooser, with no model involved (§4.3, AQ-13).
- The **Vocabulary** (D-072; `proposals/vocabulary.md`, §4.5): one table of command ids, default
  words, the user's words and other spellings, the user layer `data\vocabulary.json` (replacing
  `aliases.json`), validation on save and import, Settings → Vocabulary, and `Rename command`,
  `Create alias`, `Delete alias`, `Show aliases`, `Export vocabulary`, `Import vocabulary`.
  Design Accepted (D-075).
- Aliases as other spellings: built-in teaching packs for shell spellings (`cd`, `ls`, `dir`,
  `cls`, ...) and the user's own, with the arrow (§4.5; D-049, D-064, D-072). The git and .NET CLI
  packs come with their wrappers in M2; until then `git status` resolves as a program and runs
  captured (`git status → Run git status`), which is the normal precedence rule (§4.3). The shell
  pack covers the public common-spellings list (AQ-80, accepted, D-069): teaching-only entries for
  habits that have no single command (`sudo`, `source`, `touch`), one `rm` family → `Delete`
  (Recycle Bin, never `Permanently`), viewer spellings → `View`, `export NAME=value` → `Set`, and
  bundled flags. The row list follows the language spec (Proposed).
- Shell operators in a typed line or `Run` tail (`&&`, `|`, `>`) are flagged and translated, never
  passed to the program as arguments (§4.1): Accepted (AQ-78, D-069). A multi-line paste becomes a
  visible queue, one command per Enter (§4.9): Accepted (AQ-79, D-069).
- Runner, safety policy for user invokers, preview (effects service, three fidelity levels),
  undo journal, parallel commands with bind-time snapshots and concurrency keys (§3.5-§3.9,
  §5.2-§5.6; D-050). AI rows of the approval table arrive in M3.
- History (§5.7), cancellation and Ctrl+C rules (§5.5, AQ-18), including Ctrl+C with the caret in
  the input line, with the target named in the strip (AQ-77). The `Undo` target shown before Enter
  (§5.4, AQ-83); `Run #n` replays the frozen binding (AQ-99, D-073) and `Clear` is a view operation
  (§5.3, AQ-84). One generated input-editor key table (AQ-82). AQ-77, AQ-82, AQ-83 and AQ-84 are
  accepted (D-069). History keeps
  the typed text with unbound and bound command-id forms (§5.7, D-072).

**Commands** (default words from the approved list, architecture §9.6: Accepted, AQ-48, D-073.
One word plus arguments, D-070; AQ-81 is replaced by D-070.)

| Area | Commands | Source |
| --- | --- | --- |
| Navigation | `Navigate <folder>`, `Navigate Up`, `Navigate Back`, `Navigate Home`; the Here chip | D-053, §4.9 |
| Files | `List` (`Tree`, `IncludeHidden`), `Find` (a bare word or pattern searches names; a quoted token searches contents, AQ-85), `Find program`, `Copy` (files and folders; destination required), `Move`, `Rename`, `Delete` (files and folders; Recycle Bin; `Permanently` is Destructive), `Create folder`, `Open`, `View` (text and images, R-013), `Edit`, `Compare` (two files), `Clear`, `Show cleared` | §7.8 Files; D-044, D-050, D-070 |
| Undo, preview and history | `Undo`, `Undo #n`, `Show history Undoable`; `Create checkpoint`, `Undo checkpoint` (OP-07); `Show history`, `Delete history`; `Preview` on every modifying command | §3.5, §5.4, §5.7; D-050 |
| Programs | `Run <program> ...` (captured; also `Run .\build.cmd`), `Run <program> ... InSeparateWindow`, `Open window`, `Run #n InSeparateWindow`; `Run program` and `Run project` force a reading | §7.1-§7.7; D-046, D-051 (`ssh` routed to the separate window by its profile) |
| Environment | `Set NAME=value`, `Refresh environment`; `Show environment`, `Import environment`, `Import environment VisualStudio` (AQ-61, D-067) | §7.3, AQ-61 |
| Blocks | `Run #n` (replays the frozen binding; stops a running block first, AQ-99), `Copy #n` (`As Json`, `As Csv`, `As Markdown`, `As Command`), `Save #n` (to My Library, enabled in M2), the "Make alias…" action (fills `Create alias`), `Stop #n`, `Stop All`, `Stop process`, `Collapse #n`, `Expand #n`, `Watch #n` (live panel for a read-only block, AQ-100) | §3.10, §6.1; AQ-17 |
| Vocabulary and settings | `Rename command`, `Create alias`, `Delete alias`, `Show aliases`, `Export vocabulary`, `Import vocabulary` (D-072); `Set <key> <value>`, `Show settings` | §4.5, §10.1; D-072 |
| App | `Help` (with no argument: the welcome page and hints; a **Report a problem** link, D-071), `Show commands`, `Create console`, `Close`, `Focus`, `Show <panel>` (`Show files`, `Show activity`, `Show notifications` ...; `Open <panel>` spellings), `Show shortcuts`, `Show diagnostics` (with the app log and an "Open data folder" action), `Export diagnostics`, `Show updates` | §6.4, §6.8, §10.2, §10.3, §10.8 |

**External programs**

- The captured host: launch recipe, base environment, path rules, output text pipeline (escapes
  stripped, never interpreted), stdin line, masking, "Waiting for input?" (§7.3; AQ-20, AQ-21).
- Program profiles and environment injection (§7.4, §7.5; AQ-23), the stop ladder (§7.6; Stop
  closes input and sends Ctrl+C together, and the job is terminated after 3 s or on a second Stop,
  D-082), the separate-window route (§7.7; AQ-22).
- Helpers `xterminal-askpass.exe` and `xterminal-bridge.exe` (`edit`, `ctrl-signal`, `hold`) on
  the child channel with per-block tokens (§7.7, §10.4; AQ-24). Moved here from slice 3 (see the
  slice map): with them, `Run git commit` opens the Editor and, once S-03 passes, `Run git fetch`
  prompts in the block. Until then, git sign-ins use the separate window (D-082).
- Shipped profile entries from the S-01/S-02 CLI matrix, refusal detectors with "Always for this",
  and a warning before `Run #n InSeparateWindow` repeats a modifying run (§7.3, §7.7):
  Accepted (AQ-87, D-069). `destructive` patterns for `rm`, so `Run rm -rf` asks
  first (§7.4, AQ-23).

**Results and UI**

- Console: virtualized block list of real Avalonia controls (D-013, no grid renderer), input
  editor, strip, running tray, inline prompts, focus arbitration, copy/drag/drop through
  `IItemTransfer` (§6.1, §6.3, §4.9; D-023, D-057).
- Views: text, message, error, table, file list, tree, code, plan, progress, link, properties,
  a plain unified diff for `Compare a.txt b.txt` and previews, image (static; GIF frames animate only
  from M4) (§6.2). Syntax-highlighted and side-by-side diffs come with git in M2.
- Tiled panel host with one default layout: a Console and a side panel, split, resize, stack
  (§6.5; D-015, D-055). Floating tiles and named layouts are M4.
- Live views and the change feed (§6.5, §1.4 M11; AQ-36), used by the **Files** and **Activity**
  panels. Activity and Notifications are one **Activity** panel with a filter: running and recent
  commands plus the history of pulses, finished background commands and AI requests (D-087). Also
  the **Settings** panel (generated from the settings registry, without live preview of looks),
  the **Docs** panel with F1 and `Help` (D-061), and a basic **Editor** panel (open, save, find,
  go to line, encoding and line endings kept; D-059, §7.7). The Editor picks a text engine that
  can grow into the later C# editor app (D-085).
  `IEditorService.OpenAsync` takes a line and column, so items with a location open at the line
  (§3.10, §7.7; AQ-86, D-069).
- Follow mode for streaming blocks and a Markdown copy format (§6.1, §6.3; AQ-45, AQ-17).
- Command palette, keybindings stored as command ids with their arguments (unbound forms, so a
  rename never breaks them; D-072), menu button (§6.4; D-016; R-018).
- Status stream, the attention model and the edge pulse with the D-017 events and settings, in
  the AQ-38 hues: violet for approval and needs-input, purple for AI is working (§6.6; D-067). The
  breathing animation and other expressive motion come in M4. The Tiled taskbar
  flash and an overlay badge for failed or needs-input blocks come here, moved from M4 (§6.6):
  Accepted (AQ-66, AQ-70, D-067).
- No window glass yet: Glass is the only drawing path and arrives in M4; there is no Performance
  mode (D-086, superseding D-014's setting). The default dark theme with cyan accent and the
  high-contrast theme as token packs; Inter and JetBrains Mono; Fluent icons (D-025, D-054,
  D-056; §6.7).
- First run: the welcome block, no wizard (§6.8; AQ-53). Its "Set up the assistant" card appears
  from M3. It has no Performance/Glass choice: only Glass ships (D-086). Until M3, a line
  starting with `?` opens the index chooser for the text after `?`, with "the assistant isn't in
  this version yet" as the last row, and the unparsed-line hint doesn't mention `?` (D-004, D-063, §8.1): Accepted (AQ-70,
  D-067). The welcome text follows what this milestone can do (no "`git status` teaches" before
  M2), the default side panel is Files, and the first chooser, Destructive
  confirm, needs-input chip and Ctrl+C in the input get one-time hints (§6.8): Accepted (AQ-92,
  D-069).

**Platform and data**

- Data folder next to the app, settings JSON with comments and hot reload, the settings registry,
  the comment-preserving patcher (§10.1, §10.2; D-019, D-040, D-056).
- Declarative packs (D-030 layer 1, "first version"; D-087): the loader serves the built-in theme,
  vocabulary (spelling) and profile packs and user packs in `data\packs\` (§9.1; D-072).
- Session restore of the default layout and each Console's name, Here, navigation and
  environment overlay; results off by default; names-only variables come back unset with a "Set"
  action (§10.2; D-024; AQ-42).
- The docs pipeline (§10.10; D-061, D-066): generated reference, shipped `docs/user` Markdown,
  load-time indexing, F1 targets, Markdown examples tested in CI (written in default words, each
  declaring its command id; shown in the user's words, D-072). Pack-format docs (JSON vocabulary,
  theme and profile packs) ship here, since packs do (D-066 audience 4). Hand-written pages
  "Coming from bash or PowerShell" and "What xTerminal keeps".
- Single instance, instance channel, durability rules, crash recovery with phase sentinels and
  safe mode (§5.1, §10.2, §10.9; AQ-19, AQ-43).
- Accessibility: automation peers on blocks and items, the live-region announcer, keyboard paths,
  reduce motion, high contrast, text zoom (§10.5; D-038).
- Security baseline: secret handling and redaction before history, restore files and logs
  (§10.4; AQ-50); links open with Ctrl+click and show the target (D-038).
- Installer: per-user, `app\` and `data\`, preserves data on upgrade, asks before deleting it,
  "Open xTerminal here", safe-mode entry, unsigned with the SmartScreen note (§10.8; D-031, D-040,
  D-042; AQ-49). Manual updates only (D-031).

**Opportunities** (§14; OP-01 to OP-14 adopted, AQ-69, D-067; OP-15 to OP-19 adopted, D-069, except OP-17, cut by D-088)

| OP | Part placed here | Status |
| --- | --- | --- |
| OP-01 | `ItemQuery` and the Table view's sort and filter (slice 2); `Filter` (filter and sort, slices 2-3), starting here | Accepted (AQ-69, D-067) |
| OP-03 | `#n` binds collection parameters (slice 2; a grammar change, with AQ-07) | Accepted (AQ-69, D-067) |
| OP-04 | Moved to Later: the generic `ResultDiff` engine ("Run again and compare", `Compare #n #m`, live change marks). Result types keep stable item keys and columns it can compare (D-088). | Accepted (AQ-69, D-067); engine moved to Later (D-088) |
| OP-05 | Script object model, if not settled in M0 (slices 1-2) | Accepted (AQ-69, D-067) |
| OP-06 | The `BlockRecord` format, used by restore (slice 2); OP-06 keeps only this restore format (D-087) | Accepted (AQ-69, D-067); narrowed (D-087) |
| OP-07 | Undo groups and checkpoints (`Create checkpoint`, `Undo checkpoint`; slice 2); the script-run group kind is used once scripts exist (M3) | Accepted (AQ-69, D-067) |
| OP-14 | `--data <path>` for dev builds (slice 2) | Accepted (AQ-69, D-067) |
| OP-15 | `View #n As Json` on captured output, the `exitCodes` map with labels, the `NN%` progress detector (slices 2-3), starting here | Accepted (D-069) |
| OP-16 | `--input "<line>"` on the instance channel's `open` message (slice 2) | Accepted (D-069) |
| OP-18 | A Restart block action (slice 2), now `Run #n` on a running block: it stops the block, then runs it again (AQ-99, D-073) | Accepted (D-069) |
| OP-19 | An opt-in Tiled "bring forward and focus input" hotkey (slice 2) | Accepted (D-069) |

### Exit criteria

1. **Daily-use checklist** (AQ-76, D-082): for one working week the owner does all file and
   folder work and all program runs in xTerminal, with the programs they use daily (git, dotnet,
   `cd` and `ls`): navigate projects with `Navigate` (also typed as `cd`); list and find files
   with `List` (also typed as `ls`) and `Find`; copy, move, rename and delete, then undo; open
   and edit files; `Run git commit` (Editor opens); a git sign-in, such as `Run git fetch`,
   through the separate window (D-082); `Run dotnet build`, `Run dotnet test`; search text in
   files (`Find "TODO"`, AQ-85); stop a long-running `Run dotnet run` or `Run dotnet watch` with
   Ctrl+C from the input line (AQ-77). npm, Python, vim and ssh are covered by the CI matrix
   (D-081), not by the owner's week. Every time the owner has to leave xTerminal, an issue is
   filed and triaged before the release.
2. **No hangs:** no captured program blocks forever; Stop always ends the tree (§7.6).
3. **Language:** all in-scope §4.4 examples pass as golden tests; rendering round-trips
   (`Parse(ToCanonicalText(form, vocabulary)) == form`) for every built-in example, in default words
   and under a renamed test vocabulary; default-word lines resolve to the same ids whatever the user
   has renamed; no ambiguous line runs on Enter (§10.7, D-072).
4. **Performance** (§10.6, Accepted: AQ-44, D-067; D-082): keystroke < 16 ms median, < 33 ms
   p99; parse + classify < 2 ms; Enter to block < 50 ms; captured ingest 50 MB/s without a UI
   freeze; Stop visible < 300 ms; `List` on 10k entries first items < 100 ms.
   - Warm start < 500 ms is a goal, not a release gate. M1 works on it, and the owner decides at
     the end of M1 whether a small miss ships (D-082).
   - Idle memory is a rough aim: about 150 MB with one Console and 500 blocks, as Task Manager
     shows it for xTerminal, in round numbers. Only a clear regression (tens of MB) is a finding
     (D-082).
5. **Tests:** the §10.7 layers for language, registry and Vocabulary validation (XT0101-XT0109, XT0201),
   commands, engine, process host (Windows runners), UI (Avalonia.Headless), data durability,
   security and architecture run on every PR.
6. **Accessibility:** a screen reader reads blocks, tables and captured text (S-09 result or its
   fallback peers); every feature is reachable by keyboard.
7. **Release:** installer install, upgrade (data kept) and uninstall verified; `Help` and the Docs
   panel cover getting started, concepts and the generated command reference (D-061, D-066);
   `THIRD-PARTY-NOTICES.md` lists every dependency checked under D-011.

### Key risks

| Risk | Mitigation |
| --- | --- |
| Captured programs hang on invisible prompts | Spiked in M0 (S-01, S-02) and in CI (D-081); S-03 during M1, with git sign-ins in the separate window until it passes (D-082); profile hooks; askpass and editor bridge; "Waiting for input?"; Stop always works; `Run #n InSeparateWindow` (§12.1) |
| Tools behave differently without a TTY (`npx` assumes `--yes`) | Profile notes; approval cards repeat them once the AI arrives (§7.3) |
| Effects-based preview diverges from the real run | Authoring rule (Exact only without self-dependent queries), digest check, effect-recorder tests (§3.5, §10.7) |
| M1 is the largest milestone | It ships only what the daily checklist needs; panels are live views of commands, so most cost nothing beyond their command (§6.5) |
| The grammar still surprises in daily use | Runner-up always visible; the chooser instead of guessing; kind hints (`Delete feature` → `Delete branch feature`); "Remember this choice" writes a spelling, only for heads that aren't command words (§4.3) |
| One-word commands collide with folder names (`build`, `test`) or kind words with values | The command word wins and the strip shows `Navigate build` as the runner-up; a kind word that matches something that exists, or might, opens the chooser (§4.3, language spec) |
| Renamed words drift from docs and shared lines | Default words are always accepted and are a stable contract; docs, scripts and RPC use default words; saved things store ids (D-072) |
| Shell habits reach programs as typed (`a && b`, `> out.txt`, `rm -rf` with rm.exe on PATH) | Operator diagnostics (AQ-78); `rm` profile patterns and the `rm` → `Delete` rows (§7.4, AQ-80) |
| Interactive CLIs refuse or wait without a console | CLI matrix in S-01/S-02, run in full in CI (D-081); routing entries and refusal detectors (AQ-87) |
| Warm start stays over 500 ms: an empty Avalonia window already takes about 530 ms on the owner's PC | Phase timestamps in `--startup-probe`, composite ReadyToRun, deferred work; the owner decides at the end of M1 whether a small miss ships (D-082) |

---

## M2: Developer core: git, .NET and NuGet

**Goal.** Daily git and .NET work runs through native wrappers that return structured results:
changes, diffs, commits, branches and stashes; builds with clickable diagnostics; tests with live
results; packages with undo. This is where D-009 and D-020 live.

**Start-of-milestone spike:** S-13 (MTP server mode across a solution). S-07 and S-12 were run in
M0.

### Scope

- **git wrapper** (§7.8 Git; D-020, D-046; AQ-26, AQ-28): git CLI only, porcelain v2 `-z`,
  `--no-optional-locks` for queries, installed Git for Windows required and explained in
  `Show diagnostics`.

  | D-020 item | Commands (default words, Accepted, AQ-48, D-073) | Panel and status |
  | --- | --- | --- |
  | Branch and status in the status bar | Status item fed by `Status` | Status bar |
  | Changed-files panel | `Status`; `Show repository` | Git panel, Changes tab |
  | Stage, unstage and commit | `Stage src\a.cs`, `Unstage src\a.cs`, `Commit "msg"` (Editor without a message), `Stage src\a.cs:3` (the change containing that line), `Discard` | Changes tab |
  | Syntax-highlighted diffs | `Compare` (working changes), `Compare src\a.cs` (against the last commit) | Diff panel |
  | History/log graph | `Show commits` | History tab, commit graph view |
  | Branch switching | `Switch main`, `Create branch`, `Delete branch`, `Rename branch`, `Show branches` | Branches tab |
  | Stash | `Stash`, `Unstash`, `Show stashes` | Stash tab |

  Also `Trust repository` for "dubious ownership" (§7.3). Undo per §3.6 (AQ-28); undoing
  `Delete branch` recreates the branch at the recorded commit if the name is free.
  `Pull`, `Push` and `Fetch` go beyond D-020's list: Accepted (AQ-74, D-067); `Push Force` is
  Destructive. Before they land, `Run git pull/push/fetch` works captured with askpass (M1).
  `Commit` commits staged changes only and never makes an empty commit (§7.8). Conflicts: an
  Unmerged change kind with a "Mark resolved" action (it runs `Stage <file>`), and a merge or
  rebase in progress shown with `Continue` and `Cancel` (AQ-96, D-073); `Create branch` switches only
  with a `Switch` option: Accepted (AQ-88, D-069).
- **.NET wrapper** (§7.8 .NET; D-009; AQ-29): project awareness and the .NET status item;
  `Show project`, `Build` (out-of-process logger, console-logger fallback, SARIF),
  `Test` (MTP server mode, VSTest TRX, text fallback), `Run` (Here's project), `Watch`,
  `Clean`, `Publish`, `Restore`, `Create project`; the .NET runtimes and SDKs part of
  `Show system` (the rest of `Show system` and its panel come in M4); raw `dotnet` completion
  from `--cli-schema` and `dotnet complete`. Task commands dispatch through providers (§3.1;
  D-049). Never in-process MSBuild. `Run` takes `Profile` and a one-run `Environment`
  (AQ-29). `Test Matching <TestFilter>`, `Test Failed` and the `TestResult → TestFilter`
  conversion, so the "Run this test" action and the Agreed "re-run failed" have a mechanism:
  Accepted (AQ-89, D-069).
- **NuGet module** (§7.8 NuGet; AQ-27): `Find package`, `Add`, `Remove`,
  `Show packages` (`Outdated`, `Vulnerable`), `Update`, dispatched through providers like the
  project tasks (§3.1); completion from the local cache first; online search per AQ-63.
- **Teaching alias packs** (other spellings in the Vocabulary, D-072) for git and the .NET CLI
  (`git status → Status`, `dotnet build → Build`, `git restore a.cs → Discard a.cs`), with the
  leftover-token rule (§4.5; D-049, D-064; AQ-10). No row maps to an option that raises safety to
  Destructive (`git branch -D` and `git clean` fall through to `Run git`). The .NET CLI pack maps
  `--filter`, `-c`, `-f`, `--no-build` and `--no-restore` (AQ-89, D-069).
- **Panels** (live views, §6.5): Git (one per repository, four tabs), .NET Project (one per
  solution), Problems, Test Results, Diff; the Command Index with **All Commands** and
  **My Library** (§6.4; D-057). Typed forms: `Show repository`, `Show project`, `Show problems`,
  `Show tests`, `Show commands`, `Show library` (`panels.md`).
- **Command library** (D-018): user snippets with typed placeholders, history, one search index
  with source labels, import/export as packs, `Save #n` (§10.2). Entries are stored as command ids
  with their arguments, so renames don't break them (D-072). AI-saved entries arrive with M3. The
  built-in curated library packs (owner to confirm, D-087) and community cheat sheets are cut
  (D-087), so AQ-95's reference-only rule for cheat-sheet lines no longer applies. **Steps**
  entries (`Save #12-#15`): Accepted (AQ-79, D-069).
- **Editor**: syntax highlighting (TextMate grammars, candidate TextMateSharp after S-08 and a
  licence check), used by `View`, the Code and Diff views and git's editor (§6.2, §7.7;
  AQ-51), on the text engine chosen in M1 to grow into the C# editor app (D-085); standalone launch `xTerminal.exe edit <file> [--wait]` through the instance channel
  (D-059; AQ-59).
- **Clickable locations:** D-026 detectors on captured text only (paths, `file(line,col)`, URLs,
  stack frames, canonical MSBuild diagnostics) (§6.2, §7.3). Every location opens at the line; the
  "Open code locations with" setting (built-in Editor or an external command template) is
  Accepted (AQ-86, D-069).
- **Content search** (`Find "TODO"`) gains `.gitignore` awareness inside a repository (AQ-85,
  D-069).

**Opportunities** (§14; OP-01 to OP-14 adopted, AQ-69, D-067; OP-15 to OP-19 adopted, D-069, except OP-17, cut by D-088)

| OP | Part placed here | Status |
| --- | --- | --- |
| OP-01 | `Filter`, finished (slices 2-3) | Accepted (AQ-69, D-067) |
| OP-04 | Test and build deltas on a rerun: "2 fixed, 1 newly failing", "1 new error, 4 warnings gone" (slice 3). This is OP-04's first step; the generic engine is Later (D-088). | Accepted (AQ-69, D-067; D-088) |
| OP-08 | `Watch <command line>` for read-only commands, `Watch Build` and `Watch Test` (slice 3) | Accepted (AQ-69, D-067) |
| OP-09 | The .NET workspace model and the `FilePath → ProjectPath` conversion (slice 3); `TestResult → TestFilter` moves to core (AQ-89, D-069) | Accepted (AQ-69, D-067) |
| OP-15 | JSON view on captured output, finished (slices 2-3) | Accepted (D-069) |
| OP-10 | "Chart this column" on any Table header (slice 3). This brings the chart view (§6.2) forward from M4 into M2. | Accepted (AQ-69, D-067) |

### Exit criteria

1. **Daily-use checklist** (AQ-76): for one working week of .NET development in a real repository,
   every D-020 task and every D-009 build, test and package task goes through the wrappers, not
   through `Run git` or `Run dotnet`; any fallback is an issue triaged before the release.
2. git works with hooks, conflicts, renames, non-ASCII paths, `safe.directory`, GCM and SSH
   (askpass), and with status refreshes running during a commit (§10.7 wrapper tests).
3. `Build` yields clickable `Diagnostic`s in the Problems panel, through the logger or its
   fallback, on the supported SDKs (today SDK 10 and SDK 11, D-081) and on the latest SDK
   (nightly), including a de-DE MSBuild fixture.
4. `Test` reports live results for MTP and VSTest projects (or the flagged text fallback per
   S-13).
5. `Status` first items < 300 ms on a 10k-file repository; status-bar refresh never blocks
   input (§10.6, AQ-44).
6. Nightly tests run the wrappers against the latest SDK and git (§10.7).

### Key risks

| Risk | Mitigation |
| --- | --- |
| Wrapper scope creep (D-046) | Only the D-020 list, D-009 priorities and NuGet; everything else stays captured until it earns a wrapper (AQ-27) |
| Tool formats change (MSBuild events, MTP, `--format json`) | Version checks, canonical-line fallback, nightly tests against the latest SDK (§12.1) |
| git process cost and `index.lock` collisions | One debounced query feeds the status bar and the panel; `--no-optional-locks`; fsmonitor (S-12) |
| MTP orchestration across a solution is unproven | S-13 first; the text summary plus exit code is the fallback (§12.2) |
| Teaching aliases mislead (`git status -sb`) | Exact patterns; leftover tokens run the real program with an explanation (§4.5); pack regression tests (§10.7, AQ-80) |
| git and dotnet both use `Restore` and `Clean` | They're the project tasks; `git restore {Path}` maps to `Discard`, `git clean` isn't mapped, and `Restore a.cs` gets a hint (language spec) |

---

## M3: Assistant and script commands

**Goal.** The local assistant helps without ever acting on its own: `?` turns a request into a
real command in the input line, the AI Chat works over the focused Console, failures can be
explained, and the assistant can write new commands as reviewed C# scripts. Hand-written script
commands arrive at the same time (D-047).

**Gate:** S-10 passed its go bar (AQ-73), or the owner decided how to proceed (D-010 is accepted
"to be validated by a benchmark spike").
S-06 was run in M0.

### Scope

- **One harness** in `XTerminal.Ai` with the request queue, context builder, command shortlist,
  the five flat tools and the grammar-constrained JSON action loop (§8.1-§8.3; D-062; AQ-30).
- **Backend:** LLamaSharp with Gemma 4 E2B-it GGUF behind `IChatClient`, CPU and Vulkan natives
  only, loaded lazily and never when AI is off (§8.1, §10.8; D-010, D-062). The Vulkan (GPU)
  engine, about 55 MB, is an optional installer component; without it the assistant runs on the
  CPU engine. The installer and the release notes state its size (D-086).
- **Model manager (D-077):** user-supplied GGUF files added on first run, in Settings or with
  `Install assistant model.gguf`; several models, one active; used in place or copied; fit
  estimate, per-model offload and context settings, Missing/Locate, `Test assistant`; load on
  first use and unload when idle; no in-app download, never bundled (§8.1; D-010, D-040, D-077).
  `Install assistant` as a normal block, `Uninstall assistant`, `Show assistant` (model state and
  learned examples); the first-run card (§6.8).
- **Surfaces** (§8.5): `?` fuzzy commands that fill the input and never run (D-063); the shared
  **AI Chat** panel with several conversations and the conversation store (D-058; AQ-54); inline
  Explain on blocks, `ErrorItem`, `Diagnostic` and `TestResult` (D-008, D-009); AI-saved library
  entries (D-018). No AI ghost text (AQ-68, D-067). A `?` proposal that modifies gets
  `Preview` from the harness, names its safety and shows what it used (AQ-90, D-069). "Ask AI to
  fix" on Problems is an action label over `Explain` with the diagnostic (AQ-91, D-069). Typed forms:
  `Explain #n`, and `Share #n`, which only the user can run. The Docs page "What the assistant can see" (§10.10).
- **Words** (§8.3; D-072): the model works in default words, with a one-line glossary of the user's
  renames; every proposal is shown in the user's words, with explicit kind words, before it fills
  the input or reaches an approval card. The grammar is built per shortlisted command id.
  Accepted (D-075).
- **Settings by request** (§8.3, §8.4, §10.1; D-074): the assistant finds settings through
  `search_commands` (setting rows with type, range, current value and description; still five
  tools) and proposes `Set` lines. Each change shows old value → new value, needs approval,
  previews live for looks, and is undoable. User-only settings (permissions and
  approval rules, trusted plugins, repositories and MCP servers (MCP after v1, D-087), the
  Vocabulary, the AI's own access, data folder and plugin paths; D-074's list) are refused for the AI, and so are the control API settings
  (carried over from the earlier `Security` tag). Principle Accepted (D-074); details and the
  exact key list Proposed. The M1 settings registry carries the `UserOnly` mark from the start.
- **Safety:** AI rows of the approval table, preview before approval, the policy store, the
  provenance floor, `Show permissions`, "Always allow" for read-only `Run` patterns only
  (§3.8, §8.4; D-012, D-038, D-050; AQ-31, AQ-32). Destructive and elevated commands always ask.
  Approval cards answer with `Approve #n`, `Edit #n` and `Deny #n`; approval, trust, plugin and
  vocabulary commands are user-only, never offered to the AI (XT0109). The policy store is keyed
  by command id, so renaming never changes what runs without asking (D-072).
- **Context and privacy:** blocks of the target Console and Consoles named in the conversation;
  redaction middleware; the chat shows what the AI saw (§8.2; D-038, D-058; AQ-50).
- **Scripting module** (§9.3; D-047, D-084): each script is compiled with the user's installed
  .NET SDK (`dotnet build` of a small generated project, SDK 10 or later per D-081) and the result
  is cached; startup never compiles. Roslyn is not shipped. The banned-API check is an analyzer
  that runs inside the SDK's compiler. Collectible load contexts, the compile cache, `Show scripts`
  (errors first). Without an SDK, script commands are unavailable and xTerminal says why. At the
  start of M3, the SDK route is measured on the owner's PC, and the points §9.3 and §2.2 leave
  open are settled: how the generated project and `commands.csproj` reference
  `XTerminal.Extensibility`, and whether `XTerminal.Scripting` stays an assembly.
  - AI-written commands: `Create command <Name> With Assistant "..."`, reviewed in the Editor,
    saved with provenance AiScript and untrusted until the user marks them trusted (§8.6; D-050).
  - Hand-written script commands (`Create command <Name>`, files in `data\commands\`) use the same
    machinery. A script command is one word; on an existing word it needs a kind word
    (`Clean outputs`, §9.3; D-070). D-030 places layer 4 "later"; opening it here, after the first release, is
    Accepted (AQ-34, D-067).
  - Pasted command lines also get "Create script command from these lines", as the second
    choice after the queue and Steps (§4.9; AQ-12, AQ-79, D-069). For blocks that already ran,
    the typed form is `Create command <Name> From #12-#15`.
  - `Create command` pre-fills the mandatory summary and example (D-061); `commands.csproj`
    references `XTerminal.Extensibility` for IntelliSense in an external IDE (§9.3, AQ-35).
    `app\ref\` is not shipped, so how it references the API before the package is published is
    settled when M3 starts (D-084).
  - Script-command docs ship here (D-066 audience 4).

**Opportunities** (§14; adopted, AQ-69, D-067)

| OP | Part placed here | Status |
| --- | --- | --- |
| OP-02 | The AI queries results (`where`, `orderBy`, `groupBy`, `take` on `read_block`) (slice 4) | Accepted (AQ-69, D-067) |
| OP-07 | "Undo everything the assistant did in this conversation" (slice 4) | Accepted (AQ-69, D-067) |
| OP-13 | Local request → command examples for retrieval and the eval set (slice 4) | Accepted (AQ-69, D-067) |

### Exit criteria

1. With no model installed, every AI surface shows "Set up the assistant" and nothing else
   changes; startup never loads the backend or compiles a script (D-004, D-084, §10.6).
2. The policy matrix tests (invoker × provenance × safety) pass, including: the AI never runs a
   Modifies, Destructive or Elevated command without approval; prompts during an AI run reach the
   user; nested commands inherit the root invoker (§3.8, §10.7).
3. The offline eval set (request → expected command id and arguments, in default words) runs nightly across every surface
   and its accuracy, invalid-call rate and latency are reported; it is not a gate, but the owner
   reviews the numbers before the release (§10.7, `proposals/ai-harness.md` §6).
4. Adding, switching and removing GGUF files works from first run, Settings and commands; a moved
   file shows Missing with Locate; the model unloads after the idle timeout and the memory returns.
5. An AI-written command goes from description to a reviewed, documented, compiled command with
   at least one example that parses (D-061), and asks before every AI run until trusted.
6. Daily-use checklist (AQ-76): a week in which the owner uses `?`, Explain on build failures and
   the AI Chat for real work; accepted and edited proposals are recorded for the eval set.
7. Newcomer feedback (AQ-93, D-071): no arranged test. Before this first announced preview, the
   issue templates ("I couldn't find how to…", "this name confused me") and the **Report a
   problem** link in Help are live, and the issues they bring are triaged before each release.

### Key risks

| Risk | Mitigation |
| --- | --- |
| A ~2B model is weak at choosing commands | Five tools, shortlist, grammar constraint, retries on bind errors, the eval set (§8.3, §12.1) |
| VRAM pressure with Glass and floating panels later (D-086) | S-10 measured headroom; re-measure in M4; CPU fallback |
| Self-declared safety of scripts and AI-written code | Provenance floor; banned-API check limits accidents; classifiers only raise safety (§8.4, §9.3) |
| Script compile time with the SDK (about 1.8 s cold and 0.35 s warm in a container, not yet on the owner's PC; D-084) | Compile cache; startup never compiles; measured on the owner's PC at the start of M3 (D-084) |
| Script unload leaks | Compile cache, scripts limited to commands and spellings (Vocabulary rows), restart hint (S-06) |
| LLamaSharp lags llama.cpp | The backend is one lazily loaded assembly behind `IChatClient` (D-010) |

---

## M4: Look, layouts and the machine

**Goal.** The look the owner described in the original notes: strong glass, themes, motion,
named layouts and panels that float over xTerminal's own window, plus the System panels and admin
rights through the elevated helper. The desktop-wide HUD mode moved to Later (D-086).

**Start-of-milestone spike:** S-14 (elevated pipe authentication under over-the-shoulder UAC).
S-08's rendering answers decide the rendering of Glass and floating panels (AQ-37) before that
work starts.

### Scope

- **Glass**, the only drawing path (D-086): desktop blur behind the window, with the Acrylic →
  tint → opaque fallback, Mica optional (AQ-94, D-069); where Windows turns transparency off, the
  window falls back as D-014 describes. In-app backdrop blur for floating surfaces with the
  legibility tint (§6.7; D-014, D-054; AQ-37). Rendering per §6.7 (one path, D-086). There is no
  Performance mode to switch to (D-086, superseding D-014's setting).
- **Themes:** theme packs (JSON), every visual value a token, settings live preview of looks,
  Nerd Font fallback (§6.7, §10.1; D-025, D-030 layer 1, D-056). Windows Terminal and iTerm2
  scheme import is cut: program colours are stripped (D-044), so a 16-colour palette has nothing
  to colour (D-086, superseding that part of D-025).
- **Motion:** expressive block state changes and the breathing pulse, off the typing path,
  reduced by reduce motion (D-017, D-054, D-038).
- **Images:** animated GIF results (visible-only, paused under reduce motion) and background
  images and GIFs as a theme layer (§6.2, §6.7; R-013, R-014, D-021; AQ-44).
- **Layouts:** panels that float over xTerminal's own window, alongside the Tiled layout inside
  it (D-055 stays: panels tile inside the window; D-086), saved and named layouts, `Switch layout`
  keeping running commands (§6.5; D-015, D-055).
- **HUD mode moved to Later** (D-086, superseding D-055's timing, not its concept): separate
  top-level windows per panel, the tray icon and the global show/hide hotkey. See "Later".
- **Attention when no window is visible:** optional Windows toasts (§6.6; AQ-66); tray state
  moves to Later with the HUD (D-086). The Tiled taskbar flash and badge already shipped in M1.
- **System panels** (D-059): `Show system` over `ISystemInfoSource` (its .NET part already
  shipped in M2), `Show usage` (AQ-98, D-073) over `IResourceSampler` (PDH, DXGI, WMI), the chart view (already built in M2 for OP-10), and
  the System Monitor ("pop out this graph") and System Info panels (§6.2, §7.8 System; AQ-27).
- **Elevation** (D-052): `xterminal-elevated.exe` with the fixed catalog, the elevated pipe,
  `Traits.Elevated` and `ctx.Effects.Elevated`, `Run #n Elevated` (the "Run elevated" action) on
  access-denied file errors for commands with an elevated path, the shield badge, `elevated.log` (§3.7, §3.9, §7.7; AQ-25). At
  the first elevation the helper is installed into an admin-only folder, and it exits after a
  short idle timeout (AQ-56, accepted as recommended, D-067).

### Exit criteria

1. Glass and floating-panel keystroke latency is measured (AQ-37, D-067). The old bar, within one
   frame of Performance mode, no longer applies: Glass is the only drawing path, and M0 measured
   no gap between the two paths (D-086).
2. Moved to Later with the HUD (D-086): the HUD across two monitors with different DPI, restore
   clamped to the visible work area, and every HUD panel reachable without a mouse (§6.5, §10.5).
3. Moved to Later with the HUD hotkey (D-086). OP-19's opt-in hotkey (M1) uses the same conflict
   handling (AQ-65).
4. Strong glass keeps text contrast at accessibility levels on light and busy backgrounds
   (D-054); the high-contrast theme still works everywhere.
5. Every elevated operation appears in `elevated.log`; unknown operations and wrong clients are
   rejected (security tests, §10.7); the helper exits when idle (D-052).
6. With the model loaded, VRAM and token speed are re-measured with Glass and floating panels
   (S-10 follow-up; D-086).

### Key risks

| Risk | Mitigation |
| --- | --- |
| Composition mode costs latency or is per process | S-08 answers it first; with one drawing path there is no per-process choice left (§6.7, D-086) |
| Unsigned elevated helper in a user-writable folder | Installed into an admin-only folder at first elevation (AQ-56, D-067); documented in SECURITY.md (§10.4) |

---

## M5: Extensibility and the IDE door

**Goal.** Other programs can drive xTerminal and other people can extend it: the control API over
`xtp/1`, which the C# editor app uses (D-085), and third-party in-process plugins on a public API
that leaves its preview label. Third-party out-of-process extensions and MCP in and out come after
v1 (D-087).

### Scope

- **`xtp/1` v1 as the control API** (§9.4; D-007, D-030 layer 2; AQ-58; D-087): JSON-RPC with
  the v1 method set, capability flags, the three permission levels with grants in the policy
  store, the control pipe off by default with a token, `Show plugins`, `Show connections`. It is
  how another app, first the C# editor app, drives xTerminal (D-085). The contract is versioned
  and kept stable from v1, so third-party out-of-process extensions can be added after v1 without
  a new protocol (D-087). `XTerminal.Protocol` published as its own package. D-030 calls layer 2
  "first version"; D-087 keeps only its control-API part in v1, so `xtp/1` v1 stays in M5 (AQ-46,
  D-067).
- **Moved to Later** (D-087, superseding D-030's "first version" for them): third-party
  out-of-process extensions over `xtp/1` (extension manifests, out-of-process commands that
  declare a kind word on an existing command word, D-070) and MCP in and out (§8.7; AQ-33). See
  "Later".
- **Third-party in-process plugins** (§9.2; D-032; AQ-34, AQ-35): `data\plugins\<id>`, one load
  context each, full-trust consent, compatibility checks, placeholders for missing contributors,
  `Install plugin`, `Uninstall plugin`, `Trust plugin` (user-only). Plugins ship their own
  vocabulary file for their own command ids (D-072).
- **API stability** (§9.5, §9.6): PublicApiAnalyzers, package validation, the oldest-minor plugin
  load test, naming and Vocabulary analyzers XT0101-XT0109 for plugin authors; `XTerminal.Extensibility` and
  `.UI` published and leave *preview*.
- **Extension docs** (D-066 audience 4): plugin SDK and the control API, shipped in the Docs
  panel. Pack-format docs shipped in M1 and script-command docs in M3, with the features. MCP and
  out-of-process extension docs come with those features, after v1 (D-087).

**Opportunities** (§14; adopted, AQ-69, D-067)

| OP | Part placed here | Status |
| --- | --- | --- |
| OP-06 | Cut: `Save #n To file.xtblocks`, opening such files as read-only blocks, and the CSV, JSON, Markdown and HTML exporters (slice 5). The `BlockRecord` format stays for session restore (M1); copy and drag keep their text, JSON and CSV formats (D-087). | Slice 5 cut (D-087) |
| OP-11 | Repository packs in `.xterminal\`, behind a trust prompt (slice 5) | Accepted (AQ-69, D-067) |
| OP-12 | `xtp/1` capabilities `editor.openLocation`, `actions/*` and restricted `ui.approve` (slice 5) | Accepted (AQ-69, D-067) |
| OP-14 | `--plugin <build output>` and the `XTerminal.Extensibility.Testing` package (slice 5) | Accepted (AQ-69, D-067) |

### Exit criteria

1. The contract suite passes against the in-process adapter and a real out-of-process peer (in v1
   the sample IDE-style client of criterion 2; a sample extension once extensions ship after v1,
   D-087); every `xtp/1` message validates against the JSON Schema (§10.7).
2. A sample IDE-style client opens a Console, runs a command and reads structured results over
   the control pipe, with approval for anything beyond trusted read-only commands (§9.4).
3. Moved to Later with MCP (D-087): an external MCP client uses xTerminal's tools under the same
   policy, and xTerminal's assistant uses a configured MCP server's tool through the normal
   runner (§8.7).
4. A sample third-party plugin adding a command and a panel loads, survives a disable, and shows
   placeholders when removed (§9.2).
5. API compatibility tooling runs on every PR (§10.7).

### Key risks

| Risk | Mitigation |
| --- | --- |
| The out-of-process model drifts from in-process before extensions arrive after v1 (D-087) | Serializable descriptors are canonical; the `xtp/1` contract is versioned and kept stable from v1 (D-087); one contract suite on both transports and a sample extension in CI once extensions arrive (§12.1) |
| Public API churn | Built-ins used it daily since M0; `[Experimental]`; package validation (§9.5) |
| Plugins are full trust | Consent, safe mode, crash attribution; the out-of-process layer for risky code comes after v1 (§10.9; D-087) |
| StreamJsonRpc licence (and the MCP SDK's, after v1, D-087) | D-011 check before adoption |

---

## Decisions needed before each milestone

Architecture AQs that a milestone builds on. Those under "Builds on" are decided: AQ-01 to AQ-76
were answered by D-067 (AQ-67 by D-068), AQ-77 to AQ-95 by D-069 (AQ-81 replaced by D-070,
AQ-93 answered by D-071), and AQ-96 to AQ-100 and AQ-48's word list by D-073. **No AQ is open.**
"Still to approve" lists design that is Proposed rather than an open question: the details of the
D-070 language spec, which the owner approves as one spec, and D-074's details. They should be
approved before the milestone starts; starting without them means building on a guess.

| Before | Builds on (decided, D-067 to D-073) | Still to approve (Proposed design, no open AQ) |
| --- | --- | --- |
| **M0 skeleton** | AQ-01 (assemblies), AQ-02 (public API names), AQ-03 (command model), AQ-04 (output model), AQ-46 (testing strategy and plan), AQ-70, AQ-71, AQ-72, AQ-73 | The descriptor and id shape of the language spec (`Word`, `Kind`, `UserOnly`, ids as `<module>.<word>[-<kind>]`), since the skeleton builds the §3.2 contracts; Spike LANG prototypes the rest of the spec (D-070, D-072) |
| **M1** | AQ-05 (effects and preview), AQ-06, AQ-07 and AQ-08 (grammar and resolution, after Spike LANG), AQ-09, AQ-10, AQ-11, AQ-12, AQ-13, AQ-14, AQ-15, AQ-16, AQ-17, AQ-18, AQ-19, AQ-20 to AQ-24 (process host, after S-01 to S-05; AQ-20's Stop timing is superseded by D-082, and S-03 runs during M1), AQ-36, AQ-39, AQ-40, AQ-41, AQ-42, AQ-43, AQ-44, AQ-45, AQ-47, AQ-49, AQ-50, AQ-51, AQ-53, AQ-54 (Console names), AQ-55, AQ-60, AQ-61, AQ-62, AQ-63, AQ-64, AQ-67, AQ-76; AQ-37 (focus tracker and target Console only), AQ-66 (taskbar flash); AQ-77 (Ctrl+C in the input, gates exit criterion 1), AQ-78, AQ-79 (paste queue), AQ-80, AQ-82 to AQ-85, AQ-86 (open at line), AQ-87, AQ-92 (D-069); AQ-81 replaced by D-070; AQ-48 (word list), AQ-99 (`Run #n`), AQ-100 (`Watch #n`) (D-073) | The language spec for D-070 and D-072 (grammar, rename map, Vocabulary; it would amend AQ-08, AQ-09 and AQ-10); the settings registry's `UserOnly` mark (D-074 details) |
| **M2** | AQ-26, AQ-27, AQ-28, AQ-29, AQ-59, AQ-74; AQ-79 (Steps), AQ-86 (external editor setting), AQ-88, AQ-89, AQ-95 (D-069; moot since cheat sheets are cut, D-087); AQ-48 (git, .NET and package words), AQ-96 (`Cancel`) (D-073) | none |
| **M3** | AQ-30, AQ-31, AQ-32, AQ-34 (script timing), AQ-35 (its Roslyn compile route superseded by D-084), AQ-52, AQ-54 (conversations), AQ-57, AQ-68, AQ-75; AQ-90, AQ-91 (D-069); AQ-93 (D-071) | The AI part of the language spec (default-word prompting, per-id grammar; §8.3); D-074's details (setting rows in `search_commands`, the `Set` grammar, the user-only key list) |
| **M4** | AQ-25, AQ-37 (Glass and floating panels; its HUD parts are Later, D-086), AQ-38 (status hues for motion; HUD hues are Later, D-086), AQ-56, AQ-65 (HUD hotkey Later, D-086; its conflict handling is used by OP-19 in M1), AQ-66 (toasts; the tray is Later, D-086); AQ-94 (D-069); AQ-97 (`Switch effects`; moot for Glass/Performance since D-086), AQ-98 (`Show usage`) (D-073) | none |
| **M5** | AQ-33 (the control API; its MCP parts are after v1, D-087), AQ-34 (plugins), AQ-58 | none |
| **Any time** | AQ-69 (OP-01 to OP-14; OP-04's generic engine is Later, D-088); OP-15 to OP-19 (D-069; OP-17 cut, D-088) | none |

AQ-38 also sets the M1 pulse colours: violet for "needs approval" and "needs input", purple for "AI
is working" (D-067). They replace D-017's blue, which D-054 flags as too close to the cyan accent,
so M1 ships them as token defaults. AQ-39 also carries the shape and density defaults (DL-04,
DL-05) that M1's token packs need.

---

## Every milestone, from M0 on

- CI on every PR per §10.7, Windows runners for the process host, Linux for the UI-free core.
- Registry validation: every built-in command has a summary, parameter summaries and an example
  that parses and binds (D-061; XT0106, XT0107).
- Benchmarks nightly with trends kept (D-022 consequence).
- Licence check for every new dependency, recorded in `THIRD-PARTY-NOTICES.md` (D-011).
- User docs for the milestone's commands, generated reference plus hand-written guides, shipped
  in the Docs panel (D-061, D-066); `CHANGELOG.md` per `contributing/process.md`.
- Decisions taken during the milestone are logged in `decisions.md` (D-041).
- The review question of D-065 for every proposal: "is this here because it's good, or because
  terminals always did it?"

---

## Open questions for the owner

New questions raised by this plan. They continue the architecture's numbering (§13.1-§13.8 end at
AQ-69). Questions the plan merely depends on are listed under "Decisions needed before each
milestone". **AQ-70 to AQ-76 are decided (D-067)**; the Status column records how. The daily-use
and first-week review added **AQ-77 to AQ-95** in architecture §13.9; D-069 decides them (AQ-81 is
replaced by D-070, AQ-93 is answered by D-071). The word choices of the one-word command language
are **AQ-96 to AQ-100** in architecture §13.10; D-073 decides them, and approves AQ-48's word list.
**No AQ is open.** The milestones above cite them where they apply. Command names in the questions below use today's default words (D-070).

| ID | Question | Recommendation | Status |
| --- | --- | --- | --- |
| **AQ-70** (shaping) | Adopt milestones M0 to M5 and the slice map in place of D-033's milestone order (spikes → terminal → input editor → developer features → AI → extensibility) and of architecture §12.3? The departures: polish (Glass, themes beyond the defaults, scheme import, motion, background images, named layouts, HUD) after git, .NET and the assistant; the askpass and bridge helpers and a basic Editor in M1; System panels with HUD in M4; the elevated helper in M4; session restore, accessibility and the command library placed explicitly; until M3, a `?` line opens the index chooser with "the assistant isn't in this version yet" as its last row; the Tiled taskbar flash and badge in M1 rather than M4. D-033's release rule (every milestone releasable; the owner declares 1.0) is kept. | Yes. Command coverage is the main risk, so files, programs, git and .NET come first; reword D-033 to point at this plan. | Accepted (D-067): milestones M0 to M5 adopted; polish (glass, themes beyond the defaults, HUD, named layouts) in M4, after git, .NET and the assistant; D-033's milestone order superseded, its release rule kept. Since then, D-086 moved HUD to Later and cut scheme import |
| **AQ-71** | What "releasable" means for M0. M0 delivers spikes and a walking skeleton, not a product anyone would use. | M0 ends with an installable skeleton build from the release pipeline, kept as a CI artifact and not announced. D-033's "usable" applies from M1. | Accepted as recommended (D-067) |
| **AQ-72** | The M0 spike set: architecture slice 1 (S-01 to S-05, S-08, S-16) plus S-06, S-07, S-10, S-11, S-12, Spike LANG and Spike LIST, with the go bars in the M0 table; S-09 and S-15 at the start of M1, S-13 at the start of M2, S-14 at the start of M4. Should Spike LANG and Spike LIST be added to architecture §12.2? | Yes to the set and bars. Add both spikes to §12.2 as S-17 (language) and S-18 (block list) once accepted. The language corpus comes from the owner's own history, redacted, and stays out of the public repository. | Accepted as recommended (D-067) |
| **AQ-73** | Go/no-go bar for S-10 (Gemma 4 E2B on the RX 6500 XT). The architecture sets none. | Measure full Vulkan, partial offload and CPU. Go for GPU: time to first token under 2 s for a typical `?` request with a cached preamble, at least 15 tokens/s, and keystroke latency still within §10.6 while generating. Go for CPU-only (with a message): at least 5 tokens/s. Below that, the owner decides before M3 starts (D-010 is accepted "to be validated by a benchmark spike"); the §12.2 fallbacks (CPU, smaller shortlist, plain-text command lines) answer other failures, not low speed. | Accepted as recommended (D-067) |
| **AQ-74** | Add `Pull`, `Push` and `Fetch` wrappers in M2, beyond D-020's list (branch and status, changed files, stage/unstage and commit, diffs, log graph, branch switching, stash). `Push Force` would be Destructive (§3.4). | Yes. They are daily tasks; until decided, `Run git pull/push/fetch` works captured with askpass. | Accepted as recommended (D-067) |
| **AQ-75** | Which milestone gets the first announced public release? (Pre-releases can be cut at every boundary from M1, D-033.) | Publish GitHub pre-releases from M1; announce the first public preview at the end of M3, when the core, developer wrappers and the assistant from the original pitch are all present. | Accepted as recommended (D-067) |
| **AQ-76** | A daily-use exit gate: for M1, M2 and M3 the owner uses xTerminal for one working week for the milestone's checklist, and every time they have to leave it is filed as an issue and triaged before the release. | Yes. It measures command coverage, the main risk, better than a feature list. | Accepted as recommended (D-067) |

---

## Later

Not scheduled. Each needs a decision or a measured need before it moves into a milestone.

| Item | Why later | Source |
| --- | --- | --- |
| macOS and Linux editions | Windows first; seams and Linux CI keep the door open | D-003, §2.5 |
| Android edition or companion app | "Someday" goal; the core stays ready | D-060 |
| Other AI backends (Ollama, OpenAI-compatible, cloud) | Deferred; `IChatClient` keeps the seam | D-062 |
| Windows ML backend | After a licence check for GPL distribution | D-010 |
| C# REPL, out of process | Lower priority; stateful submissions don't fit script commands. Roslyn is not shipped, so it has no built-in route; its approach is decided when it is planned (D-084) | D-009, AQ-52, D-084 |
| C# editor app | A separate app in the same family, after v1 (after M5). It reuses Core, UI, the AI harness and the MSBuild logger and drives xTerminal through the control API. Building blocks checked when it is planned: an existing C# language server and netcoredbg (MIT) | D-085, D-007 |
| HUD mode (desktop-wide) | Floating panels inside the window come first (M4). Later: one borderless top-level window per panel, always on top, snapping, per-monitor placement, tray icon with no taskbar button, the global show/hide hotkey (``Ctrl+` ``, registered only in HUD mode, configurable because it collides with Visual Studio Code's terminal toggle), the panel switcher, `Gather panels`, `Switch mode HUD` / `Switch mode Tiled`. Its risk, misbehaving across monitors, keeps its mitigation: one focus tracker, monitor-relative placement, Avalonia.Headless layout round-trips (§6.5, §10.7) | D-086, D-055, D-057; AQ-37, AQ-65 |
| Generic compare engine (OP-04) | Test and build deltas come first (M2). Later: compare any two practical results ("Run again and compare", `Compare #12 #18`, live views marking what changed). Result types keep stable item keys and columns it can compare | D-088, AQ-69 |
| Third-party out-of-process extensions over `xtp/1` | After v1. The `xtp/1` contract is stable from v1, so they need no new protocol | D-087, D-030 |
| MCP in and out | After v1: the assistant using MCP servers' tools, and other AIs using xTerminal's commands through `xterminal-bridge mcp`. The MCP SDK passes a D-011 licence check first | D-087, §8.7, AQ-33 |
| winget (COM API), npm and pip (`--json`) wrappers | Captured `Run` covers them until a wrapper earns its place | §7.8, AQ-27 |
| dotnet-counters and trace panels, EF Core, user-secrets, binlog summary | Later wrapper modules | `ideas/dotnet-integration.md`, §11.2 |
| `xtp/1` later capabilities (preview, undo tokens, completion, custom item types, language services) | Added by capability flag without breaking v1 | §3.11, §9.4 |
| Descriptor cache or source generator; lazy plugin loading | Only if startup measurements need them (composite ReadyToRun is tried in M1, D-082) | §3.1, §9.2, §10.8 |
| Fig-style completion specs imported into packs | Data packs first | §4.6 |
| Embedding search for docs retrieval | Keyword search first | `proposals/documentation.md` |
| Translations of UI strings and docs | English only in v1; strings in resources from day one | AQ-64 |
| arm64 build | Windows 11 x64 first; arm64 after the llama.cpp backend is verified there | AQ-67, D-068 |
| Move to .NET 12 LTS | Soon after it ships | AQ-34, §9.5 |
| Code signing | Revisit when the user base grows | D-042 |
| Remote commands | No remote features for now; `ssh` uses the separate window | D-051 |
| LibGit2Sharp or NuGet.Protocol | Not used in v1 (licence review, lag, no API stability promise) | AQ-28, §7.8 |
| AI ghost text | Not planned: the owner dropped it; the model is only called through `?` and explicit AI actions | AQ-68, D-067 |
| Performance drawing mode | Not planned: dropped; only Glass ships, with D-014's fallbacks | D-086 |
| Colour-scheme import (Windows Terminal, iTerm2) | Not planned: cut; program colours are stripped (D-044), so a 16-colour palette has nothing to colour. Themes are JSON packs | D-086 |
| Community cheat sheets and curated library packs | Not planned: cut (curated library: owner to confirm, D-087) | D-087, D-018 |
| `.xtblocks` files and the CSV, JSON, Markdown and HTML exporters (OP-06 slice 5) | Not planned: cut. `BlockRecord` stays for session restore; copy and drag keep text, JSON and CSV | D-087 |
| Copy as tool command (OP-17) | Not planned: cut | D-088 |
