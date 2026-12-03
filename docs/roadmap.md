# Roadmap

> **Reflects decisions D-001..D-068.** Replaces the terminal-emulator roadmap (obsolete since
> D-044).

**Status: Accepted (AQ-70, D-067).** The owner adopted milestones M0 to M5 and the slice map in
place of D-033's milestone order; D-033's release rule stays. This plan follows `architecture.md`
and its suggested slices (architecture §12.3, AQ-46). Where it departs from those slices, the
departure is stated. AQ-01 to AQ-76 are decided (D-067, D-068); AQ-77 to AQ-95 are still open, and
scope items that depend on them say so.

**How to read it**

- Every milestone has a goal, a scope (with architecture sections as `§n.n` and decisions as
  `D-xxx`), exit criteria and key risks. Scope items settled by an owner answer carry
  **Accepted (AQ-nn, D-067)**; items that wait on an open AQ (AQ-77 to AQ-95) carry
  **Proposed - needs owner decision (AQ-nn)**.
- **AQ numbering continues the architecture's series** (AQ-01 to AQ-69 live in architecture §13).
  Questions that exist only because of this plan are **AQ-70 to AQ-76** (section "Open questions
  for the owner"). **AQ-77 onwards** (the daily-use and first-week review) live in architecture
  §13.9, so every AQ id in the docs means one thing.
- Spikes S-01 to S-18 are the architecture's (§12.2). This plan added two of them, now in §12.2
  (AQ-72, D-067): **Spike LANG** is S-17 (the command language) and **Spike LIST** is S-18 (the
  Console's block list). This plan keeps their names.
- Opportunities OP-01 to OP-19 (architecture §14) appear only in the milestone their "Fits slice"
  column points to, through the slice map below. **OP-01 to OP-14 are adopted (AQ-69, D-067)** and
  planned in that milestone. **OP-15 to OP-19 are still Proposed - needs owner decision** (D-067
  doesn't cover them). No exit criterion depends on any of them.
- There are **no dates or effort estimates**: none have been decided.
- Command names (`Show Changes`, `Save Changes`, ...) are illustrative until the verb list and
  names are approved, before the first module (AQ-48, accepted, D-067).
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
| **New, not retro** | Familiar spellings arrive as teaching aliases (`cd`, `ls`, `git status`), never as emulation. | D-049, D-064, D-065 |
| **The assistant is optional at run time** | Every milestone works with no model installed; AI surfaces appear in M3 and degrade to "Set up the assistant". | D-004 |

---

## Overview

```mermaid
flowchart LR
    M0["M0<br/>Spikes and walking skeleton"] --> M1["M1<br/>Core environment:<br/>files, navigation, programs"]
    M1 --> M2["M2<br/>Developer core:<br/>git, .NET, NuGet"]
    M2 --> M3["M3<br/>Assistant and<br/>script commands"]
    M3 --> M4["M4<br/>Look, layouts, HUD<br/>and the machine"]
    M4 --> M5["M5<br/>Extensibility and<br/>the IDE door"]
    M5 --> L["Later"]
    S0["M0 spikes:<br/>S-01..S-08, S-10, S-11,<br/>S-12, S-16, LANG, LIST"] -.gates.-> M1
    S0 -.gates.-> M2
    S0 -.gates.-> M3
    S1["S-09, S-15"] -.start of.-> M1
    S2["S-13"] -.start of.-> M2
    S3["S-14"] -.start of.-> M4
```

| Milestone | Goal in one line | Release | Status |
| --- | --- | --- | --- |
| **M0** | Run the risky spikes on the owner's machine; stand up the skeleton, CI and the release pipeline | Walking-skeleton build, not announced | Accepted (AQ-70, AQ-71, D-067) |
| **M1** | Use xTerminal every day for files, folders and running any program | First installer release (0.x pre-release) | Accepted (AQ-70, D-067) |
| **M2** | Do daily git and .NET work through native wrappers with structured results | 0.x pre-release | Accepted (AQ-70, D-067) |
| **M3** | The local assistant, AI-written commands and C# script commands | 0.x; first announced preview (AQ-75) | Accepted (AQ-70, AQ-75, D-067) |
| **M4** | Glass, themes, named layouts, HUD mode, System panels, elevation | 0.x | Accepted (AQ-70, D-067) |
| **M5** | Out-of-process extensions, the control API, MCP, third-party plugins | 0.x | Accepted (AQ-70, AQ-46, D-067) |

### Slice map (architecture §12.3 → milestones)

The architecture suggests five slices (AQ-46). This plan keeps their content but re-cuts it so the
core command set comes before polish, and places items §12.3 leaves out. The whole map is
**Accepted (AQ-70, D-067)**.

| Architecture slice | Milestone | Moved elsewhere, and why |
| --- | --- | --- |
| 1. Spikes S-01 to S-05, S-08, S-16; `Extensibility` and `Core` skeleton | **M0** | Added to M0: S-06, S-07, S-10, S-11, S-12, Spike LANG, Spike LIST, so script compilation, the MSBuild logger, the model, Recycle Bin undo, git status cost, the grammar and the block list are known before the milestones that need them (AQ-72). The release pipeline starts here (S-16 needs an installer). |
| 2. Usable core and first release | **M1** | To **M4** (polish): Glass mode, scheme import, theme packs beyond the defaults, background images and GIFs, expressive motion, named layouts, settings live preview. |
| 3. Developer wrappers and panels | **M2** | To **M1**: the askpass and `xterminal-bridge` helpers and a basic Editor module, because captured `Run git commit` must not hang in M1 (§12.1) and the stop ladder already needs `xterminal-bridge ctrl-signal` (§7.6). To **M4**: System Monitor, System Info and the chart view (look-and-feel and HUD widgets, not command coverage); OP-10 is adopted, so the chart view stays in M2. |
| 4. AI | **M3** | Adds the Scripting module, which AI-written commands need (§8.6), and opens hand-written script commands in the same milestone (AQ-34). |
| 5. Extensibility and HUD | **M5** (extensibility), **M4** (HUD) | HUD goes with the other look-and-layout work in M4, still after Tiled mode and after S-08 (§6.5, AQ-37). |
| Not placed by §12.3 | | Session restore (D-024) and crash recovery → **M1**; command library (D-018) → **M2** (AI-saved entries in M3); image results (R-013) → **M1**, animated GIFs and background images (R-014) → **M4**; accessibility (D-038) → **M1**; result actions, undo, preview and parallel commands (D-050) → **M1**; elevated helper (D-052) → **M4**; the Tiled taskbar flash and overlay badge (AQ-66) → **M1**, because the IDE often sits in front of xTerminal from the first day. |

---

## M0: Spikes and walking skeleton

**Goal.** Answer the questions that could change the architecture, measured on the owner's
machine, and stand up the skeleton every later milestone builds on: the public API, the UI-free
core running headless golden tests, CI, the benchmark harness and the release pipeline.

**The machine.** Windows, a Ryzen-class CPU, an AMD Radeon RX 6500 XT with 4 GB VRAM, 16 GB RAM
(D-022). Spikes run on a self-contained ReadyToRun build (D-005, D-029), not under the debugger.
Every spike writes a short report with its numbers (in `docs/research/`, or its successor under
D-066) and, where it settles an AQ, a proposed decision entry.

### Scope

**Spikes.** The set and the go/no-go bars are Accepted (AQ-72, AQ-73, D-067). The fallbacks are
the architecture's (§12.2).

| Spike | Question (short) | Go bar | If it fails | Gates |
| --- | --- | --- | --- | --- |
| **S-01** Captured git without hooks | Does git hang on the invisible `CONIN$`; does `GIT_TERMINAL_PROMPT=0` make it fail fast; do console grandchildren stay windowless? With S-02: a matrix of daily CLIs (git, dotnet, npm/npx, docker, gh, az, winget, pip), recording which refuse, change behaviour or wait without a console (§7.3; AQ-87) | Fast, explained failure; no visible windows; every matrix row has a routing entry | Route affected programs to the separate window; extend profiles | M1 captured `Run` |
| **S-02** Stop ladder and jobs | `ctrl-signal` reaches only the command's tree for `dotnet run`, `npm run dev`, `python`; suspended start + per-command job nested under `KillOnParentExit`; `dotnet build` twice (build-server survival); `.cmd` escaping (`npm install "pkg@^1"`) (§7.3, §7.6) | Stop visible < 300 ms (§10.6); no orphaned processes; build servers survive | `CreateNewProcessGroup` + CTRL_BREAK; else close stdin → job kill | M1 |
| **S-03** Askpass and GCM | Win32-OpenSSH honours `SSH_ASKPASS_REQUIRE=force` without a console; GCM dialogs parent to the window (`GCM_MODAL_PARENTHWND`) | `git fetch` over HTTPS and SSH prompts in the block or in a parented GCM dialog | Route those git operations to the separate window | M1, M2 |
| **S-04** Encodings | Bytes written by `cmd /c dir`, a .NET console app and Python for non-ASCII names under `CreateNoWindow` | Correct text with per-program profile entries | Per-program encoding entries (already the design) | M1 |
| **S-05** Separate window | With Windows Terminal as the default terminal application: exit code and job membership kept (§7.7) | Exit code recorded in the block; Stop works | `hold` wrapper relays the exit code over the child channel | M1 |
| **S-06** Script commands | Roslyn compile → collectible load context → unload; cold and warm compile latency (Roslyn ReadyToRun); Roslyn size; shipped reference assemblies vs implementation assemblies (§9.3) | Compiles and loads; latency and size recorded; startup never loads Roslyn | Restart hint after N reloads (the default anyway); rely on the cache | M3 |
| **S-07** MSBuild logger | Which TFM every supported SDK loads; behaviour when it can't load; central vs distributed logger with worker nodes (§7.8) | Per-project progress and `Diagnostic`s from logger events on the installed SDKs | Console-logger canonical lines and SARIF; binlog replay | M2 |
| **S-08** Avalonia 12 on net11.0 (D-013) | Self-contained R2R startup and memory; AvaloniaEdit and TextMateSharp on Avalonia 12; virtualizing table at the 200k cap; composition mode per process or per window; transparency on the low-latency swap chain; keystroke-to-photon in both modes; in-app blur over Mica/Acrylic (§6.7) | Warm start < 500 ms and idle < 150 MB (D-022 kept, §10.6); keystroke < 16 ms median | Adjust targets; plain `TextBox` input; another table control; AQ-37 options | M1, M4 |
| **S-10** Local model | Gemma 4 E2B-it GGUF (text-only, no vision projector) on Vulkan, partial offload and CPU: time to first token, tokens/s, RAM and VRAM with xTerminal running; per-request grammar through LLamaSharp; whether its `IChatClient` emits tool calls; interactive latency during a chat turn; shortlist accuracy on a first eval set (§8.1, §8.3) | See AQ-73 | CPU fallback; smaller shortlist; plain-text command lines without grammar | M3 |
| **S-11** Recycle Bin undo | Programmatic restore from the Recycle Bin; does `CanRecycle` predict the shell on UNC, USB, oversized and long paths (§3.6) | Restore works; prediction matches on every tested case | Undo opens the Recycle Bin with the item selected ("assisted"); unknown volumes treated as Destructive | M1 |
| **S-12** git status cost | `git --no-optional-locks status --porcelain=v2 -z` on a large repository (§7.8) | First items < 300 ms on a 10k-file repo (§10.6) | git's built-in fsmonitor; `--untracked-files=no` for the status-bar count | M2 |
| **S-16** Install paths | Install to a path with spaces and non-ASCII characters: git commit (editor), git fetch (askpass), `dotnet build` (logger argument), `.cmd` shims; are unsigned NativeAOT helpers blocked by Smart App Control or antivirus (§10.8) | All four work; helpers run | Quote and escape per route; helper self-test routes affected operations to the separate window | M1 |
| **Spike LANG** Command language | A prototype of the tokenizer, candidate generation, binder, alias matcher and strip text (§4.1-§4.5, §4.8) against (a) every worked example of §4.4, (b) a corpus of real command lines from the owner's own history, redacted and kept out of the public repo, and (c) the public common-spellings list (AQ-80), including pasted lines with shell operators (AQ-78). Then the owner writes 20 everyday tasks with only completion and the strip to help (the "easy to read, hard to write" check, prior-art.md §4) | Every §4.4 example resolves as documented; no ambiguous line auto-runs; parse + classify < 2 ms; for at least 90% of corpus lines the intended command is the top candidate or in the chooser's top three; the owner completes at least 18 of 20 tasks unaided; ideally the same 20 tasks with 3-5 developers who haven't seen the docs (AQ-93) | Change the grammar rules (AQ-07, AQ-08) before M1, not after | M1 |
| **Spike LIST** Block list | The Console's block list in Avalonia 12: 500 mixed blocks (text, table, file list) with collapsed and off-screen blocks holding data, not controls; one block ingesting captured text at 50 MB/s while the user types; frame-batched appends (§6.3) | Keystroke < 16 ms median and < 33 ms p99 during the flood; scrolling at 60 fps; idle < 150 MB with 500 blocks (§10.6) | Collapse finished blocks to summaries by default; per-block scroll regions; a custom virtualizing panel | M1 |

S-09, S-13, S-14 and S-15 run at the start of the milestone that needs them (M1, M2, M4, M1).

**Skeleton** (kept, not thrown away; the spike code itself is throwaway):

- `XTerminal.Extensibility` with the command contracts of §3.2 and §3.10, marked *preview*
  (D-032, AQ-34), and `XTerminal.Core` with the registry, language and runner interfaces
  (§1.4, §2.2). Built-ins compile only against the public API from the first commit (§2.3 rule 1).
- `CommandHost` running headless (§2.4), so the embeddable, UI-free core (D-007, D-060) exists
  from day one and the language golden tests (§10.7) run without UI.
- Architecture tests for the dependency rules of §2.3; the core built and tested on Windows and
  Linux (D-003, §2.5).
- CI per `process.md`, which runs the test layers of §10.7 (AQ-46, D-067).
- The benchmark harness (D-022 consequence; §10.3 `EventSource` counters, §10.7 performance row),
  nightly, with trends kept.
- Release pipeline: self-contained ReadyToRun publish, NativeAOT helper projects, and a per-user
  installer build (D-029, D-031, D-040, D-042; tool per AQ-49), first used by S-16.
- `AGENTS.md` and the contributor docs skeleton (D-066).

**Opportunities.** OP-05 (script object model) is adopted (AQ-69, D-067). Its shape is best
settled while the API skeleton is built, since built-ins compile against it (§14, slices 1-2).

### Exit criteria

1. Every spike in the table has a report with numbers from the owner's machine, and each failed
   go bar has its fallback written into the affected architecture section.
2. The shaping AQs that M1 depends on are decided (see "Decisions needed before each milestone").
3. The skeleton runs the §4.4 examples as headless golden tests on Windows and Linux CI.
4. A tagged build produces an installer that installs per-user to a path with spaces, starts, and
   uninstalls while asking about `data\`.
5. The benchmark harness reports startup and keystroke latency for the skeleton window.

### Key risks

| Risk | Mitigation |
| --- | --- |
| Avalonia 12 has no official .NET 11 statement (ui-rendering.md) | S-08 first; if it fails outright, the owner decides between pinning and reporting upstream and changing the TFM (R-010) |
| 4 GB VRAM shared with the desktop and Avalonia (§12.1) | S-10 measures full, partial and CPU modes; the text-only model; one request queue (§8.1) |
| The grammar reads well but writes badly (AppleScript lesson) | Spike LANG with real history and an unaided writing test before any command is built on the grammar |
| Spike scope grows into M1 work | Each spike answers its question and stops; only the skeleton is kept |

---

## M1: Core environment: files, navigation and programs

**Goal.** The owner can use xTerminal as the place where daily file work and program runs happen:
navigate, list, find, copy, move, rename, delete with undo, open and edit files, and run any
program captured or in a separate window. This is the first installer release.

**Start-of-milestone spikes:** S-09 (screen reader on captured text and tables), S-15 (working
folders longer than `MAX_PATH`).

### Scope

**Command engine and language**

- Registry, descriptors from attributes, value types, item types and actions (§3.1-§3.4, §3.10;
  D-016, D-050).
- The language: grammar, binding, resolution and the Enter rule, completion, syntax highlighting,
  the interpretation strip and the chooser (§4.1-§4.4, §4.6-§4.8; D-045, D-053; R-011, R-019).
  A line that doesn't parse opens the index chooser, with no model involved (§4.3, AQ-13).
- Aliases: built-in teaching packs for shell spellings (`cd`, `ls`, `dir`, `cls`, ...) and
  My Aliases, with the arrow (§4.5; D-049, D-064). The git and .NET CLI packs come with their
  wrappers in M2; until then `git status` resolves as a program and runs captured
  (`git status → Run git status`), which is the normal precedence rule (§4.3). The shell pack
  covers the public common-spellings list with teaching-only entries for habits that have no
  single command (`sudo`, `export`), `rm -r` → `Delete Folder`, viewer spellings → `Show File`,
  and bundled flags (§4.5): Proposed - needs owner decision (AQ-80).
- Shell operators in a typed line or `Run` tail (`&&`, `|`, `>`) are flagged and translated, never
  passed to the program as arguments (§4.1): Proposed - needs owner decision (AQ-78). A multi-line
  paste becomes a visible queue, one command per Enter (§4.9): Proposed - needs owner decision
  (AQ-79).
- Runner, safety policy for user invokers, preview (effects service, three fidelity levels),
  undo journal, parallel commands with bind-time snapshots and concurrency keys (§3.5-§3.9,
  §5.2-§5.6; D-050). AI rows of the approval table arrive in M3.
- History (§5.7), cancellation and Ctrl+C rules (§5.5, AQ-18), including Ctrl+C with the caret in
  the input line, with the target named in the strip (AQ-77). The `Undo` target shown before Enter
  (§5.4, AQ-83); Re-run replays the frozen binding and `Clear Console` is a view operation (§5.3,
  AQ-84). One generated input-editor key table (AQ-82).

**Commands** (names per AQ-48)

| Area | Commands | Source |
| --- | --- | --- |
| Navigation | `Navigate <folder>`, `Navigate Up`, `Navigate Back`, `Navigate Home`; the Here chip | D-053, §4.9 |
| Files | `Show Files` (name per AQ-81), `Find Files`, `Find Text` (content search, AQ-85), `Copy File`, `Copy Folder`, `Move`, `Rename`, `Delete File`, `Delete Folder` (Recycle Bin; `Permanently` is Destructive), `Create Folder`, `Open`, `Show File` (text and images, R-013), `Edit File`, `Compare Files`, `Find Program`, `Clear Console` | §7.8 Files; D-044, D-050 |
| Undo and preview | `Undo`, `Undo Block #n`, `Show Undo History`; `Preview` on every modifying command | §3.5, §5.4; D-050 |
| Programs | `Run <program> ...` (captured), `Run <program> ... InSeparateWindow`, `Open Separate Window`, "Re-run in separate window" | §7.1-§7.7; D-046, D-051 (`ssh` routed to the separate window by its profile) |
| Environment | `Set Environment`, `Refresh Environment`; `Show Environment`, `Import Environment`, `Use Developer Environment` (AQ-61, D-067) | §7.3, AQ-61 |
| Blocks | `Rerun Block`, `Copy Block` (text, JSON, CSV), `Save Block To Library` (enabled in M2), `Make Alias`, `Stop All` | §3.10, §6.1; AQ-17 |
| Aliases and settings | `New Alias`, `Remove Alias`, `Show Aliases`, `Set Setting` | §4.5, §10.1 |
| App | `Help`, `Show Commands`, `New Console`, `Close Console`, `Open Panel`, `Focus Panel`, `Show Welcome`, `Show Hints`, `Show Keys`, `Show Log`, `Show Diagnostics`, `Export Diagnostics`, `Open Data Folder`, `Check For Updates`, `Show What's New` | §6.4, §6.8, §10.2, §10.3, §10.8 |

**External programs**

- The captured host: launch recipe, base environment, path rules, output text pipeline (escapes
  stripped, never interpreted), stdin line, masking, "Waiting for input?" (§7.3; AQ-20, AQ-21).
- Program profiles and environment injection (§7.4, §7.5; AQ-23), the stop ladder (§7.6), the
  separate-window route (§7.7; AQ-22).
- Helpers `xterminal-askpass.exe` and `xterminal-bridge.exe` (`edit`, `ctrl-signal`, `hold`) on
  the child channel with per-block tokens (§7.7, §10.4; AQ-24). Moved here from slice 3 (see the
  slice map): with them, `Run git commit` opens the Editor and `Run git fetch` prompts in the block.
- Shipped profile entries from the S-01/S-02 CLI matrix, refusal detectors with "Always for this",
  and a warning before "Re-run in separate window" repeats a modifying run (§7.3, §7.7):
  Proposed - needs owner decision (AQ-87). `destructive` patterns for `rm`, so `Run rm -rf` asks
  first (§7.4, AQ-23).

**Results and UI**

- Console: virtualized block list of real Avalonia controls (D-013, no grid renderer), input
  editor, strip, running tray, inline prompts, focus arbitration, copy/drag/drop through
  `IItemTransfer` (§6.1, §6.3, §4.9; D-023, D-057).
- Views: text, message, error, table, file list, tree, code, plan, progress, link, properties,
  a plain unified diff for `Compare Files` and previews, image (static; GIF frames animate only
  from M4) (§6.2). Syntax-highlighted and side-by-side diffs come with git in M2.
- Tiled panel host with one default layout: a Console and a side panel, split, resize, stack
  (§6.5; D-015, D-055). Floating tiles and named layouts are M4.
- Live views and the change feed (§6.5, §1.4 M11; AQ-36), used by the **Files**, **Activity** and
  **Notifications** panels. Also the **Settings** panel (generated from the settings registry,
  without live preview of looks), the **Docs** panel with F1 and `Help` (D-061), and a basic
  **Editor** panel (open, save, find, go to line, encoding and line endings kept; D-059, §7.7).
  `IEditorService.OpenAsync` takes a line and column, so items with a location open at the line
  (§3.10, §7.7; AQ-86).
- Follow mode for streaming blocks and a Markdown copy format (§6.1, §6.3; AQ-45, AQ-17).
- Command palette, keybindings as canonical command text, menu button (§6.4; D-016; R-018).
- Status stream, the attention model and the edge pulse with the D-017 events and settings, in
  the AQ-38 hues: violet for approval and needs-input, purple for AI is working (§6.6; D-067). The
  breathing animation and other expressive motion come in M4. The Tiled taskbar
  flash and an overlay badge for failed or needs-input blocks come here, moved from M4 (§6.6):
  Accepted (AQ-66, AQ-70, D-067).
- Performance mode only (D-014); the default dark theme with cyan accent and the high-contrast
  theme as token packs; Inter and JetBrains Mono; Fluent icons (D-025, D-054, D-056; §6.7).
- First run: the welcome block, no wizard (§6.8; AQ-53). Its "Set up the assistant" card appears
  from M3 and its Performance/Glass choice from M4. Until M3, a line starting with `?` opens the
  index chooser for the text after `?`, with "the assistant isn't in this version yet" as the last
  row, and the unparsed-line hint doesn't mention `?` (D-004, D-063, §8.1): Accepted (AQ-70,
  D-067). The welcome text follows what this milestone can do (no "`git status` teaches" before
  M2), the default side panel is Files, and the first chooser, Destructive
  confirm, needs-input chip and Ctrl+C in the input get one-time hints (§6.8): Proposed - needs
  owner decision (AQ-92).

**Platform and data**

- Data folder next to the app, settings JSON with comments and hot reload, the settings registry,
  the comment-preserving patcher (§10.1, §10.2; D-019, D-040, D-056).
- Declarative packs (D-030 layer 1, "first version"): the loader serves the built-in theme, alias
  and profile packs and user packs in `data\packs\` (§9.1).
- Session restore of the default layout and each Console's name, Here, navigation and
  environment overlay; results off by default; names-only variables come back unset with a "Set"
  action (§10.2; D-024; AQ-42).
- The docs pipeline (§10.10; D-061, D-066): generated reference, shipped `docs/user` Markdown,
  load-time indexing, F1 targets, Markdown examples tested in CI. Pack-format docs (JSON alias,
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

**Opportunities** (§14; OP-01 to OP-14 adopted, AQ-69, D-067; OP-15 to OP-19 Proposed - needs
owner decision, not covered by D-067)

| OP | Part placed here | Status |
| --- | --- | --- |
| OP-01 | `ItemQuery` and the Table view's sort and filter (slice 2); the filter and sort commands (slices 2-3), starting here | Accepted (AQ-69, D-067) |
| OP-03 | `#n` binds collection parameters (slice 2; a grammar change, with AQ-07) | Accepted (AQ-69, D-067) |
| OP-04 | The generic `ResultDiff` engine: "Re-run and compare", `Compare Blocks` (slice 2) | Accepted (AQ-69, D-067) |
| OP-05 | Script object model, if not settled in M0 (slices 1-2) | Accepted (AQ-69, D-067) |
| OP-06 | The `BlockRecord` format, used by restore (slice 2) | Accepted (AQ-69, D-067) |
| OP-07 | Undo groups and checkpoints (slice 2); the script-run group kind is used once scripts exist (M3) | Accepted (AQ-69, D-067) |
| OP-14 | `--data <path>` for dev builds (slice 2) | Accepted (AQ-69, D-067) |
| OP-15 | "View As Json" on captured output, the `exitCodes` map with labels, the `NN%` progress detector (slices 2-3), starting here | Proposed - needs owner decision |
| OP-16 | `--input "<line>"` on the instance channel's `open` message (slice 2) | Proposed - needs owner decision |
| OP-18 | A Restart block action (slice 2) | Proposed - needs owner decision |
| OP-19 | An opt-in Tiled "bring forward and focus input" hotkey (slice 2) | Proposed - needs owner decision |

### Exit criteria

1. **Daily-use checklist** (AQ-76): for one working week the owner does all file and folder work
   and all program runs in xTerminal: navigate projects; list and find files; copy, move, rename
   and delete, then undo; open and edit files; `Run git commit` (Editor opens), `Run git fetch`
   (askpass or GCM), `Run dotnet build`, `Run dotnet test`, `Run npm install`, a Python script;
   search text in files (`Find Text`, if AQ-85 is accepted); stop `npm run dev` with Ctrl+C from
   the input line (AQ-77); open vim and ssh in a separate window. Every time the owner has
   to leave xTerminal, an issue is filed and triaged before the release.
2. **No hangs:** no captured program blocks forever; Stop always ends the tree (§7.6).
3. **Language:** all in-scope §4.4 examples pass as golden tests; `Parse(ToCanonicalText(b)) == b`
   holds for every built-in example; no ambiguous line runs on Enter (§10.7).
4. **Performance** (§10.6, Accepted: AQ-44, D-067): warm start < 500 ms;
   keystroke < 16 ms median, < 33 ms p99; parse + classify < 2 ms; Enter to block < 50 ms;
   captured ingest 50 MB/s without a UI freeze; Stop visible < 300 ms; `Show Files` on 10k entries
   first items < 100 ms; idle < 150 MB with one Console and 500 blocks.
5. **Tests:** the §10.7 layers for language, registry validation (XT0101-XT0107, XT0201),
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
| Captured programs hang on invisible prompts | Spiked in M0 (S-01 to S-03); profile hooks; askpass and editor bridge; "Waiting for input?"; Stop always works; "Re-run in separate window" (§12.1) |
| Tools behave differently without a TTY (`npx` assumes `--yes`) | Profile notes; approval cards repeat them once the AI arrives (§7.3) |
| Effects-based preview diverges from the real run | Authoring rule (Exact only without self-dependent queries), digest check, effect-recorder tests (§3.5, §10.7) |
| M1 is the largest milestone | It ships only what the daily checklist needs; panels are live views of commands, so most cost nothing beyond their command (§6.5) |
| The grammar still surprises in daily use | Runner-up always visible; the chooser instead of guessing; "Remember this choice" writes an alias (§4.3) |
| Shell habits reach programs as typed (`a && b`, `> out.txt`, `rm -rf` with rm.exe on PATH) | Operator diagnostics (AQ-78); `rm` profile patterns and the `rm -r` → `Delete Folder` row (§7.4, AQ-80) |
| Interactive CLIs refuse or wait without a console | CLI matrix in S-01/S-02; routing entries and refusal detectors (AQ-87) |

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
  `Show Diagnostics`.

  | D-020 item | Commands (illustrative, AQ-48) | Panel and status |
  | --- | --- | --- |
  | Branch and status in the status bar | Status item fed by `Show Changes` | Status bar |
  | Changed-files panel | `Show Changes` | Git panel, Changes tab |
  | Stage, unstage and commit | `Stage File`, `Unstage File`, `Save Changes "msg"` (Editor without a message), `Stage Hunk` | Changes tab |
  | Syntax-highlighted diffs | `Show Diff [File]` | Diff panel |
  | History/log graph | `Show Commit History` | History tab, commit graph view |
  | Branch switching | `Switch Branch`, `Create Branch`, `Show Branches` | Branches tab |
  | Stash | `Stash Changes`, `Restore Stash`, `Show Stashes` | Stash tab |

  Also `Trust Repository` for "dubious ownership" (§7.3). Undo per §3.6 (AQ-28).
  `Pull Changes`, `Push Changes` and `Fetch Changes` go beyond D-020's list: Accepted (AQ-74,
  D-067). Before they land, `Run git pull/push/fetch` works captured with askpass (M1).
  `Save Changes` commits staged changes only and never makes an empty commit (§7.8). Conflicts:
  an Unmerged change kind with "Mark Resolved", and a merge or rebase in progress shown with
  Continue and Abort; `Create Branch` switches only with a `Switch` option: Proposed - needs owner
  decision (AQ-88).
- **.NET wrapper** (§7.8 .NET; D-009; AQ-29): project awareness and the .NET status item;
  `Show Project`, `Build Project` (out-of-process logger, console-logger fallback, SARIF),
  `Run Tests` (MTP server mode, VSTest TRX, text fallback), `Run Project`, `Watch Project`,
  `Clean`, `Publish`, `Restore Packages`, `Create Project`, `Show SDKs`; raw `dotnet` completion
  from `--cli-schema` and `dotnet complete`. Task commands dispatch through providers (§3.1;
  D-049). Never in-process MSBuild. `Run Project` takes `Profile` and a one-run `Environment`
  (AQ-29). `Run Tests Filter <TestFilter>` and the `TestResult → TestFilter` conversion, so
  "Run this test" and the Agreed "re-run failed" have a mechanism: Proposed - needs owner decision
  (AQ-89).
- **NuGet module** (§7.8 NuGet; AQ-27): `Find Package`, `Add Package`, `Remove Package`,
  `Show Packages` (`Outdated`, `Vulnerable`), `Update Package`; completion from the local cache
  first; online search per AQ-63.
- **Teaching alias packs** for git and the .NET CLI spellings (`git status → Show Changes`,
  `dotnet build → Build Project`), with the leftover-token rule (§4.5; D-049, D-064; AQ-10). The
  .NET CLI pack maps `--filter`, `-c`, `-f`, `--no-build` and `--no-restore` (AQ-89).
- **Panels** (live views, §6.5): Git (one per repository, four tabs), .NET Project (one per
  solution), Problems, Test Results, Diff; the Command Index with **All Commands** and
  **My Library** (§6.4; D-057).
- **Command library** (D-018): user snippets with typed placeholders, the built-in curated library
  in descriptive syntax, history, community cheat sheets after a per-source licence check (D-011),
  one search index with source labels, import/export as packs, `Save Block To Library` (§10.2).
  AI-saved entries arrive with M3. Cheat-sheet lines that don't resolve to a canonical template
  are reference-only (AQ-95). **Steps** entries ("Save blocks #12-#15 as steps"): Proposed - needs
  owner decision (AQ-79).
- **Editor**: syntax highlighting (TextMate grammars, candidate TextMateSharp after S-08 and a
  licence check), used by `Show File`, the Code and Diff views and git's editor (§6.2, §7.7;
  AQ-51); standalone launch `xTerminal.exe edit <file> [--wait]` through the instance channel
  (D-059; AQ-59).
- **Clickable locations:** D-026 detectors on captured text only (paths, `file(line,col)`, URLs,
  stack frames, canonical MSBuild diagnostics) (§6.2, §7.3). Every location opens at the line; the
  "Open code locations with" setting (built-in Editor or an external command template) is
  Proposed - needs owner decision (AQ-86).
- **`Find Text`** gains `.gitignore` awareness inside a repository (AQ-85).

**Opportunities** (§14; OP-01 to OP-14 adopted, AQ-69, D-067; OP-15 to OP-19 Proposed - needs
owner decision, not covered by D-067)

| OP | Part placed here | Status |
| --- | --- | --- |
| OP-01 | Filter and sort commands, finished (slices 2-3) | Accepted (AQ-69, D-067) |
| OP-04 | Test and diagnostic deltas: "3 newly failing, 2 fixed" (slice 3) | Accepted (AQ-69, D-067) |
| OP-08 | `Watch <command line>` for read-only commands, `Build Project` and `Run Tests` (slice 3) | Accepted (AQ-69, D-067) |
| OP-09 | The .NET workspace model and the `FilePath → ProjectPath` conversion (slice 3); `TestResult → TestFilter` moves to core if AQ-89 is accepted | Accepted (AQ-69, D-067) |
| OP-15 | JSON view on captured output, finished (slices 2-3) | Proposed - needs owner decision |
| OP-17 | "Copy as tool command" on commit, test filter and build blocks (slice 3) | Proposed - needs owner decision |
| OP-10 | "Chart this column" on any Table header (slice 3). This brings the chart view (§6.2) forward from M4 into M2. | Accepted (AQ-69, D-067) |

### Exit criteria

1. **Daily-use checklist** (AQ-76): for one working week of .NET development in a real repository,
   every D-020 task and every D-009 build, test and package task goes through the wrappers, not
   through `Run git` or `Run dotnet`; any fallback is an issue triaged before the release.
2. git works with hooks, conflicts, renames, non-ASCII paths, `safe.directory`, GCM and SSH
   (askpass), and with status refreshes running during a commit (§10.7 wrapper tests).
3. `Build Project` yields clickable `Diagnostic`s in the Problems panel, through the logger or its
   fallback, on the SDKs installed on the owner's machine and on the latest SDK (nightly),
   including a de-DE MSBuild fixture.
4. `Run Tests` reports live results for MTP and VSTest projects (or the flagged text fallback per
   S-13).
5. `Show Changes` first items < 300 ms on a 10k-file repository; status-bar refresh never blocks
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
  only, loaded lazily and never when AI is off (§8.1, §10.8; D-010, D-062).
- **Model manager:** catalogue as a data pack, free-space check, resumable download with hash
  check through the system proxy, `Import Model`, load on first use and unload when idle, offload
  chosen from detected VRAM; never bundled (§8.1; D-010, D-040). `Set Up Assistant` as a normal
  block; the first-run card (§6.8).
- **Surfaces** (§8.5): `?` fuzzy commands that fill the input and never run (D-063); the shared
  **AI Chat** panel with several conversations and the conversation store (D-058; AQ-54); inline
  Explain on blocks, `ErrorItem`, `Diagnostic` and `TestResult` (D-008, D-009); AI-saved library
  entries (D-018). No AI ghost text (AQ-68, D-067). A `?` proposal that modifies gets
  `Preview` from the harness, names its safety and shows what it used (AQ-90). "Ask AI to fix" on
  Problems per AQ-91. The Docs page "What the assistant can see" (§10.10).
- **Safety:** AI rows of the approval table, preview before approval, the policy store, the
  provenance floor, `Show Approval Rules`, "Always allow" for read-only `Run` patterns only
  (§3.8, §8.4; D-012, D-038, D-050; AQ-31, AQ-32). Destructive and elevated commands always ask.
- **Context and privacy:** blocks of the target Console and Consoles named in the conversation;
  redaction middleware; the chat shows what the AI saw (§8.2; D-038, D-058; AQ-50).
- **Scripting module** (§9.3; D-047): Roslyn compilation into assemblies (not `CSharpScript`),
  the banned-API check, collectible load contexts, the compile cache, `Show Script Errors`.
  - AI-written commands: `Create Command <Name> With Assistant "..."`, reviewed in the Editor,
    saved with provenance AiScript and untrusted until the user marks them trusted (§8.6; D-050).
  - Hand-written script commands (`Create Command <Name>`, files in `data\commands\`) use the same
    machinery. D-030 places layer 4 "later"; opening it here, after the first release, is
    Accepted (AQ-34, D-067).
  - Pasted command lines also get "Create script command from these lines", as the second
    choice after the queue and Steps (§4.9; AQ-12, AQ-79).
  - `Create Command` pre-fills the mandatory summary and example (D-061); `commands.csproj`
    references `app\ref\XTerminal.Extensibility.dll` until the package is published (§9.3,
    AQ-35).
  - Script-command docs ship here (D-066 audience 4).

**Opportunities** (§14; adopted, AQ-69, D-067)

| OP | Part placed here | Status |
| --- | --- | --- |
| OP-02 | The AI queries results (`where`, `orderBy`, `groupBy`, `take` on `read_block`) (slice 4) | Accepted (AQ-69, D-067) |
| OP-07 | "Undo everything the assistant did in this conversation" (slice 4) | Accepted (AQ-69, D-067) |
| OP-13 | Local request → command examples for retrieval and the eval set (slice 4) | Accepted (AQ-69, D-067) |

### Exit criteria

1. With no model installed, every AI surface shows "Set up the assistant" and nothing else
   changes; startup never loads the backend or Roslyn (D-004, §10.6).
2. The policy matrix tests (invoker × provenance × safety) pass, including: the AI never runs a
   Modifies, Destructive or Elevated command without approval; prompts during an AI run reach the
   user; nested commands inherit the root invoker (§3.8, §10.7).
3. The offline eval set (request → expected canonical command) runs nightly across every surface
   and its accuracy, invalid-call rate and latency are reported; it is not a gate, but the owner
   reviews the numbers before the release (§10.7, `proposals/ai-harness.md` §6).
4. Model download survives an interrupted connection and rejects a wrong hash; the model unloads
   after the idle timeout and the memory returns.
5. An AI-written command goes from description to a reviewed, documented, compiled command with
   at least one example that parses (D-061), and asks before every AI run until trusted.
6. Daily-use checklist (AQ-76): a week in which the owner uses `?`, Explain on build failures and
   the AI Chat for real work; accepted and edited proposals are recorded for the eval set.
7. Newcomer test (AQ-93): before this first announced preview, 3-5 developers who know bash or
   PowerShell do the scripted first hour; the misses are triaged before the release.

### Key risks

| Risk | Mitigation |
| --- | --- |
| A ~2B model is weak at choosing commands | Five tools, shortlist, grammar constraint, retries on bind errors, the eval set (§8.3, §12.1) |
| VRAM pressure with Glass and HUD later | S-10 measured headroom; re-measure in M4; CPU fallback |
| Self-declared safety of scripts and AI-written code | Provenance floor; banned-API check limits accidents; classifiers only raise safety (§8.4, §9.3) |
| Roslyn memory and unload leaks | Lazy load, compile cache, scripts limited to commands and aliases, restart hint (S-06) |
| LLamaSharp lags llama.cpp | The backend is one lazily loaded assembly behind `IChatClient` (D-010) |

---

## M4: Look, layouts, HUD and the machine

**Goal.** The look the owner described in the original notes: strong glass, themes, motion,
named layouts and the HUD mode floating over the desktop, plus the System panels and admin rights
through the elevated helper.

**Start-of-milestone spike:** S-14 (elevated pipe authentication under over-the-shoulder UAC).
S-08's rendering answers decide HUD rendering (AQ-37) before HUD work starts.

### Scope

- **Glass mode** with the Mica → Acrylic → tint → opaque fallback, or Acrylic first per AQ-94;
  in-app backdrop blur for floating surfaces with the legibility tint (§6.7; D-014, D-054;
  AQ-37, AQ-94). Rendering per AQ-37.
- **Themes:** theme packs, every visual value a token, settings live preview of looks, Windows
  Terminal and iTerm2 scheme import, Nerd Font fallback (§6.7, §10.1; D-025, D-030 layer 1,
  D-056).
- **Motion:** expressive block state changes and the breathing pulse, off the typing path,
  reduced by reduce motion (D-017, D-054, D-038).
- **Images:** animated GIF results (visible-only, paused under reduce motion) and background
  images and GIFs as a theme layer (§6.2, §6.7; R-013, R-014, D-021; AQ-44).
- **Layouts:** floating tiles, saved and named layouts, `Switch Layout` keeping running commands
  (§6.5; D-015, D-055).
- **HUD mode:** one borderless top-level window per panel, always on top, snapping, per-monitor
  placement, ``Ctrl+` `` registered only in HUD mode, tray icon with no taskbar button, the panel
  switcher and `Gather Panels` (§6.5; D-055, D-057; AQ-37, AQ-65). Showing the HUD puts the caret
  in the last-focused Console's input and hiding it returns focus to the previous window (AQ-65).
  `Switch Mode HUD` / `Switch Mode Tiled`, and the first switch says where the window went
  (AQ-92).
- **Attention when no window is visible:** tray state and optional Windows toasts (§6.6; AQ-66);
  the Tiled taskbar flash and badge already shipped in M1.
- **System panels** (D-059): `Show System Info` over `ISystemInfoSource`, `Show Resource Usage`
  over `IResourceSampler` (PDH, DXGI, WMI), the chart view (already built in M2 for OP-10), and
  the System Monitor ("pop out this graph") and System Info panels (§6.2, §7.8 System; AQ-27).
- **Elevation** (D-052): `xterminal-elevated.exe` with the fixed catalog, the elevated pipe,
  `Traits.Elevated` and `ctx.Effects.Elevated`, "Run elevated" on access-denied file errors for
  commands with an elevated path, the shield badge, `elevated.log` (§3.7, §3.9, §7.7; AQ-25). At
  the first elevation the helper is installed into an admin-only folder, and it exits after a
  short idle timeout (AQ-56, accepted as recommended, D-067).

### Exit criteria

1. Glass and HUD keystroke latency measured against Performance mode, within one frame (AQ-37, D-067); Performance stays the default (D-014).
2. HUD works across two monitors with different DPI, restores clamped to the visible work area,
   and every HUD panel is reachable without a mouse (§6.5, §10.5).
3. A hotkey conflict produces a notification with "Change hotkey" (AQ-65).
4. Strong glass keeps text contrast at accessibility levels on light and busy backgrounds
   (D-054); the high-contrast theme still works everywhere.
5. Every elevated operation appears in `elevated.log`; unknown operations and wrong clients are
   rejected (security tests, §10.7); the helper exits when idle (D-052).
6. With the model loaded, VRAM and token speed are re-measured in Glass and HUD modes (S-10
   follow-up).

### Key risks

| Risk | Mitigation |
| --- | --- |
| Composition mode costs latency or is per process | S-08 answers it first; AQ-37 options (§6.7) |
| HUD misbehaves across monitors | One focus tracker; monitor-relative placement; Avalonia.Headless layout round-trips (§6.5, §10.7) |
| Unsigned elevated helper in a user-writable folder | Installed into an admin-only folder at first elevation (AQ-56, D-067); documented in SECURITY.md (§10.4) |
| ``Ctrl+` `` collides with Visual Studio Code's terminal toggle | Registered only in HUD mode; configurable (AQ-65) |

---

## M5: Extensibility and the IDE door

**Goal.** Other people can extend xTerminal and other programs can drive it: out-of-process
extensions and the control API over one protocol, MCP in both directions, and third-party
in-process plugins on a public API that leaves its preview label.

### Scope

- **`xtp/1` v1** (§9.4; D-007, D-030 layer 2; AQ-58): JSON-RPC with the v1 method set,
  capability flags, the three permission levels with grants in the policy store, extension
  manifests, the control pipe off by default with a token, `Show Extensions`, `Show Connections`.
  `XTerminal.Protocol` published as its own package. D-030 calls layer 2 "first version"; that
  means the first feature-complete release, so `xtp/1` v1 stays in M5 (AQ-46, D-067).
- **MCP** (§8.7; D-030; AQ-33): MCP client (tools as non-typable descriptors, offered to the
  assistant only) and the MCP server through `xterminal-bridge mcp`, off by default. The MCP SDK
  passes a D-011 licence check first.
- **Third-party in-process plugins** (§9.2; D-032; AQ-34, AQ-35): `data\plugins\<id>`, one load
  context each, full-trust consent, compatibility checks, placeholders for missing contributors,
  `Install Plugin`.
- **API stability** (§9.5, §9.6): PublicApiAnalyzers, package validation, the oldest-minor plugin
  load test, naming analyzers XT0101-XT0107 for plugin authors; `XTerminal.Extensibility` and
  `.UI` published and leave *preview*.
- **Extension docs** (D-066 audience 4): plugin SDK, the control API and MCP, shipped in the Docs
  panel. Pack-format docs shipped in M1 and script-command docs in M3, with the features.

**Opportunities** (§14; adopted, AQ-69, D-067)

| OP | Part placed here | Status |
| --- | --- | --- |
| OP-06 | `Export Block #n To file.xtblocks`, opening such files as read-only blocks, and the CSV, JSON, Markdown and HTML exporters (slice 5) | Accepted (AQ-69, D-067) |
| OP-11 | Repository packs in `.xterminal\`, behind a trust prompt (slice 5) | Accepted (AQ-69, D-067) |
| OP-12 | `xtp/1` capabilities `editor.openLocation`, `actions/*` and restricted `ui.approve` (slice 5) | Accepted (AQ-69, D-067) |
| OP-14 | `--plugin <build output>` and the `XTerminal.Extensibility.Testing` package (slice 5) | Accepted (AQ-69, D-067) |

### Exit criteria

1. One contract suite passes against the in-process adapter and a real out-of-process sample
   extension; every message validates against the JSON Schema (§10.7).
2. A sample IDE-style client opens a Console, runs a command and reads structured results over
   the control pipe, with approval for anything beyond trusted read-only commands (§9.4).
3. An external MCP client uses xTerminal's tools under the same policy; xTerminal's assistant uses
   a configured MCP server's tool through the normal runner (§8.7).
4. A sample third-party plugin adding a command and a panel loads, survives a disable, and shows
   placeholders when removed (§9.2).
5. API compatibility tooling runs on every PR (§10.7).

### Key risks

| Risk | Mitigation |
| --- | --- |
| The out-of-process model drifts from in-process | Serializable descriptors are canonical; one contract suite on both transports; sample extension in CI (§12.1) |
| Public API churn | Built-ins used it daily since M0; `[Experimental]`; package validation (§9.5) |
| Plugins are full trust | Consent, safe mode, crash attribution, the out-of-process layer for risky code (§10.9) |
| MCP SDK or StreamJsonRpc licence | D-011 check before adoption |

---

## Decisions needed before each milestone

Architecture AQs that a milestone builds on. Those under "Builds on" are decided: AQ-01 to AQ-76
were answered by D-067 (AQ-67 by D-068). Those under "Still to decide" are open and should be
decided before the milestone starts; starting without them means building on a guess.

| Before | Builds on (decided, D-067/D-068) | Still to decide (open) |
| --- | --- | --- |
| **M0 skeleton** | AQ-01 (assemblies), AQ-02 (public API names), AQ-03 (command model), AQ-04 (output model), AQ-46 (testing strategy and plan), AQ-70, AQ-71, AQ-72, AQ-73 | none |
| **M1** | AQ-05 (effects and preview), AQ-06, AQ-07 and AQ-08 (grammar and resolution, after Spike LANG), AQ-09, AQ-10, AQ-11, AQ-12, AQ-13, AQ-14, AQ-15, AQ-16, AQ-17, AQ-18, AQ-19, AQ-20 to AQ-24 (process host, after S-01 to S-05), AQ-36, AQ-39, AQ-40, AQ-41, AQ-42, AQ-43, AQ-44, AQ-45, AQ-47, AQ-48 (verb list and M1 names), AQ-49, AQ-50, AQ-51, AQ-53, AQ-54 (Console names), AQ-55, AQ-60, AQ-61, AQ-62, AQ-63, AQ-64, AQ-67, AQ-76; AQ-37 (focus tracker and target Console only), AQ-66 (taskbar flash) | AQ-77 (Ctrl+C in the input, gates exit criterion 1), AQ-78, AQ-79 (paste queue), AQ-80, AQ-81, AQ-82, AQ-83, AQ-84, AQ-85, AQ-86 (open at line), AQ-87, AQ-92 |
| **M2** | AQ-26, AQ-27, AQ-28, AQ-29, AQ-48 (git and .NET names), AQ-59, AQ-74 | AQ-79 (Steps), AQ-86 (external editor setting), AQ-88, AQ-89, AQ-95 |
| **M3** | AQ-30, AQ-31, AQ-32, AQ-34 (script timing), AQ-35, AQ-52, AQ-54 (conversations), AQ-57, AQ-68, AQ-75 | AQ-90, AQ-91, AQ-93 |
| **M4** | AQ-25, AQ-37 (HUD parts), AQ-38 (status hues for motion and HUD), AQ-56, AQ-65, AQ-66 (tray and toasts) | AQ-94 |
| **M5** | AQ-33, AQ-34 (plugins), AQ-58 | none |
| **Any time** | AQ-69 (OP-01 to OP-14) | OP-15 to OP-19 (not covered by D-067) |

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
  in the Docs panel (D-061, D-066); `CHANGELOG.md` per `process.md`.
- Decisions taken during the milestone are logged in `decisions.md` (D-041).
- The review question of D-065 for every proposal: "is this here because it's good, or because
  terminals always did it?"

---

## Open questions for the owner

New questions raised by this plan. They continue the architecture's numbering (§13.1-§13.8 end at
AQ-69). Questions the plan merely depends on are listed under "Decisions needed before each
milestone". **AQ-70 to AQ-76 are decided (D-067)**; the Status column records how. The daily-use
and first-week review added **AQ-77 to AQ-95** in architecture §13.9; they are still **Open**, and
the milestones above cite them where they apply.

| ID | Question | Recommendation | Status |
| --- | --- | --- | --- |
| **AQ-70** (shaping) | Adopt milestones M0 to M5 and the slice map in place of D-033's milestone order (spikes → terminal → input editor → developer features → AI → extensibility) and of architecture §12.3? The departures: polish (Glass, themes beyond the defaults, scheme import, motion, background images, named layouts, HUD) after git, .NET and the assistant; the askpass and bridge helpers and a basic Editor in M1; System panels with HUD in M4; the elevated helper in M4; session restore, accessibility and the command library placed explicitly; until M3, a `?` line opens the index chooser with "the assistant isn't in this version yet" as its last row; the Tiled taskbar flash and badge in M1 rather than M4. D-033's release rule (every milestone releasable; the owner declares 1.0) is kept. | Yes. Command coverage is the main risk, so files, programs, git and .NET come first; reword D-033 to point at this plan. | Accepted (D-067): milestones M0 to M5 adopted; polish (glass, themes beyond the defaults, HUD, named layouts) in M4, after git, .NET and the assistant; D-033's milestone order superseded, its release rule kept |
| **AQ-71** | What "releasable" means for M0. M0 delivers spikes and a walking skeleton, not a product anyone would use. | M0 ends with an installable skeleton build from the release pipeline, kept as a CI artifact and not announced. D-033's "usable" applies from M1. | Accepted as recommended (D-067) |
| **AQ-72** | The M0 spike set: architecture slice 1 (S-01 to S-05, S-08, S-16) plus S-06, S-07, S-10, S-11, S-12, Spike LANG and Spike LIST, with the go bars in the M0 table; S-09 and S-15 at the start of M1, S-13 at the start of M2, S-14 at the start of M4. Should Spike LANG and Spike LIST be added to architecture §12.2? | Yes to the set and bars. Add both spikes to §12.2 as S-17 (language) and S-18 (block list) once accepted. The language corpus comes from the owner's own history, redacted, and stays out of the public repository. | Accepted as recommended (D-067) |
| **AQ-73** | Go/no-go bar for S-10 (Gemma 4 E2B on the RX 6500 XT). The architecture sets none. | Measure full Vulkan, partial offload and CPU. Go for GPU: time to first token under 2 s for a typical `?` request with a cached preamble, at least 15 tokens/s, and keystroke latency still within §10.6 while generating. Go for CPU-only (with a message): at least 5 tokens/s. Below that, the owner decides before M3 starts (D-010 is accepted "to be validated by a benchmark spike"); the §12.2 fallbacks (CPU, smaller shortlist, plain-text command lines) answer other failures, not low speed. | Accepted as recommended (D-067) |
| **AQ-74** | Add `Pull Changes`, `Push Changes` and `Fetch Changes` wrappers in M2, beyond D-020's list (branch and status, changed files, stage/unstage and commit, diffs, log graph, branch switching, stash). `Push Changes Force` would be Destructive (§3.4). | Yes. They are daily tasks; until decided, `Run git pull/push/fetch` works captured with askpass. | Accepted as recommended (D-067) |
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
| C# REPL, out of process | Lower priority; stateful submissions don't fit script commands | D-009, AQ-52 |
| winget (COM API), npm and pip (`--json`) wrappers | Captured `Run` covers them until a wrapper earns its place | §7.8, AQ-27 |
| dotnet-counters and trace panels, EF Core, user-secrets, binlog summary | Later wrapper modules | `ideas/dotnet-integration.md`, §11.2 |
| `xtp/1` later capabilities (preview, undo tokens, completion, custom item types, language services) | Added by capability flag without breaking v1 | §3.11, §9.4 |
| Descriptor cache or source generator; lazy plugin loading; composite ReadyToRun | Only if startup measurements need them | §3.1, §9.2, §10.8 |
| Fig-style completion specs imported into packs | Data packs first | §4.6 |
| Embedding search for docs retrieval | Keyword search first | `proposals/documentation.md` |
| Translations of UI strings and docs | English only in v1; strings in resources from day one | AQ-64 |
| arm64 build | Windows 11 x64 first; arm64 after the llama.cpp backend is verified there | AQ-67, D-068 |
| Move to .NET 12 LTS | Soon after it ships | AQ-34, §9.5 |
| Code signing | Revisit when the user base grows | D-042 |
| Remote commands | No remote features for now; `ssh` uses the separate window | D-051 |
| LibGit2Sharp or NuGet.Protocol | Not used in v1 (licence review, lag, no API stability promise) | AQ-28, §7.8 |
| AI ghost text | Not planned: the owner dropped it; the model is only called through `?` and explicit AI actions | AQ-68, D-067 |
