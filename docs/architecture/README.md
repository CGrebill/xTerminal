> **Reflects decisions D-001..D-074** in design/decisions.md (superseded entries and superseded clauses
> excluded). D-067 records the owner's answers to AQ-01..AQ-76, D-068 answers AQ-67 (Windows 11
> only), D-069 answers AQ-77..AQ-95 and adopts OP-15..OP-19, D-070 makes commands one word followed
> by arguments, D-071 answers AQ-93, and D-072 puts command words in a customizable Vocabulary.
> D-073 answers AQ-96..AQ-100 and approves AQ-48's word list (9.6). D-074 lets the assistant change
> settings through `Set`, with approval (8.4, 10.1). **No AQ is open.** The panel list follows
> `design/panels.md` (Agreed rows). D-082 and D-083 bring in the M0 results: Stop, git sign-in,
> startup and memory (D-082), and technical defaults for 2.2, 3.6, 4.9, 6.3, 7.3, 7.4, 7.8, 10.6
> and 10.8 (D-083).

# xTerminal architecture

**Status: Proposed; AQ-01 to AQ-100 answered (D-067 to D-069, D-071, D-073). No AQ is open.** Design only.
This document merges three independent architecture proposals (a lean engine-first proposal, a
user-experience-first proposal and an extensibility-first proposal) into one design. Where they
disagreed, one option was chosen; the choices are listed in the Design rationale.

**How to read it**

- Every design table has a **Status** column or a status line. It holds **Decided (D-xxx)**,
  **Accepted (AQ-nn, D-067)** (an AQ the owner answered; AQ-67 cites D-068, AQ-77 to AQ-95 cite
  D-069 or D-071, AQ-96 to AQ-100 and AQ-48's word list cite D-073) or **Accepted (D-075)**.
  No marker reads "needs owner decision" any more: every AQ is answered.
- **Accepted (D-075)** marks the details of the one-word command language (D-070) and the
  Vocabulary (D-072). Their principles are Accepted, and so are the word choices (AQ-96 to AQ-100)
  and the word list (AQ-48), by D-073; the owner accepted the other details as one spec (D-075). Where
  the spec changes an earlier Accepted answer, the status says "amended, Accepted (D-075, Cn)" and the conflict is listed in
  13.10. OP-15 to OP-19 in section 14 are Accepted (D-069), except OP-17, which D-088 cuts. Each AQ is listed in section 13 with
  its recommendation and status.
- D-003, D-004, D-005, D-007, D-008, D-009 and D-033 (its milestone order superseded by D-067) are
  **Provisional** in `design/decisions.md`, and so are parts of others: D-010 (to be validated by a
  benchmark spike), D-015 (placement and v1 cut), D-040 (install location) and D-059 (Editor
  scope and placement). D-044, D-045, D-061, D-062 and D-064 are Accepted as principles with their details Proposed in
  `design/proposals/` or here. D-070, D-072 and D-074 are Accepted with their details (D-075;
  D-070 and D-072: sections 4 and 9.6; D-074: sections 8.3, 8.4 and 10.1). D-070 supersedes D-045's Verb + Noun naming and D-053's noun rule;
  D-072 supersedes aliases as a separate system (D-064). D-065 (new, not
  retro) is an accepted guiding principle, and D-066 (five doc audiences) is accepted in purpose
  with its structure Proposed. All are honoured here but could still move.
- **D-065 review question.** Conventions kept from terminals and shells (Ctrl+C to cancel, `%VAR%`
  in paths, Nerd Font glyphs; scheme import is cut, D-086) carry a one-line merit note where they appear. Familiar
  spellings are translated (teaching spellings, `?`, hints), never emulated.
- Superseded decisions (D-001, D-002, D-027, D-034, D-035, D-036, D-037, D-043) are not relied on,
  nor is the "chat history per tab" clause of D-008 (superseded by D-058: one shared AI Chat).
  D-067 supersedes D-033's milestone order, D-024's profiles and D-023's AI ghost text.
  D-082 supersedes AQ-20's Stop timing (7.6) and the precision of D-022's memory row (10.6).
  D-084 supersedes the Roslyn compile route of AQ-35 and D-067 (9.3, 2.2). D-086 supersedes
  D-014's Performance/Glass setting (only Glass ships), D-055's timing of HUD mode (Later; floating
  panels inside the window come first) and D-025's scheme import. D-087 supersedes D-030's "first
  version" for out-of-process extensions and MCP (after v1) and cuts part of D-018 (community
  cheat sheets, curated library packs). D-088 moves OP-04's generic engine to Later and cuts OP-17.
  Partly stale decisions (D-013 grid renderer, D-017 bell, D-022 targets, D-026, the VT items of
  D-038) are used only for the parts D-044 leaves standing. Rewordings are in section 11.3
  (accepted, AQ-47).
- **Accepted decisions that conflict with each other** are never settled here; they are raised as
  open questions (for example D-023 AI ghost text vs. D-063, AQ-68, which D-067 settled: no AI
  ghost text).
- Section 14 lists **opportunities**: ideas that fit the vision but no decision requires. OP-01 to
  OP-14 are adopted (AQ-69, D-067), and OP-15 to OP-19 too (D-069), except OP-17, which D-088
  cuts. D-087 narrows OP-06 to the restore format, and D-088 moves OP-04's generic engine to
  Later. Sections 1-12 don't depend on any of them.
- **No PTY, ConPTY, VT/ANSI emulation, character grid or hosted shell appears anywhere in this
  design, not even as a hidden fallback (D-044).** Captured programs get text normalisation only:
  every escape sequence is dropped, never interpreted.
- Research findings that were never run on Windows are treated as **spikes** (S-xx, section 12.2),
  not as facts. Each spike has a fallback.
- Code is signature sketches only. Command names follow D-070's one-word style (`Status`,
  `Stage`, `Delete branch`). The word list (9.6) is Accepted (AQ-48, D-073), and every word is a
  default the user can rename (D-072).

---

## Pages

The architecture is split into one page per top-level section. Section numbers never change, so
"§4.3" or "section 4.3" always means subsection 4.3, on the page for §4.

| § | Page | Contents |
| --- | --- | --- |
| - | This page | How to read it; design rationale (how the three proposals were merged, conflicts resolved) |
| 1 | This page | Product summary: 1.1 vision, 1.2 core concepts, 1.3 what it feels like, 1.4 the spine (shared mechanisms) |
| 2 | [modules.md](modules.md) | Module and assembly layout: 2.1 assembly rule, 2.2 assemblies, 2.3 dependency direction, 2.4 embeddable core, 2.5 platform seams |
| 3 | [command-model.md](command-model.md) | The command model: 3.1 front-ends, 3.2 defining a command, 3.3 binding, 3.4 metadata, 3.5 effects and preview, 3.6 undo records, 3.7 elevation, 3.8 approval, 3.9 cancellation and errors, 3.10 result items and actions, 3.11 one model for every source |
| 4 | [language.md](language.md) | The command language (D-070): 4.1 grammar, 4.2 shapes and binding, 4.3 resolution and the Enter rule, 4.4 worked examples, 4.5 Vocabulary and other spellings, 4.6 completion, 4.7 highlighting, 4.8 interpretation strip, 4.9 input editor, 4.10 stored forms |
| 5 | [engine.md](engine.md) | Execution engine: 5.1 objects, 5.2 run pipeline, 5.3 parallel commands, 5.4 undo journal, 5.5 cancellation, 5.6 error model, 5.7 history |
| 6 | [results-and-ui.md](results-and-ui.md) | Results and UI: 6.1 Console and blocks, 6.2 result views, 6.3 large results, 6.4 one registry, 6.5 panels and layouts, 6.6 status bar and attention, 6.7 themes, fonts and Glass, 6.8 first run |
| 7 | [external-programs.md](external-programs.md) | External programs: 7.1 three routes, 7.2 process runner, 7.3 captured host, 7.4 program profiles, 7.5 environment, 7.6 cancellation ladder, 7.7 separate window and helpers, 7.8 native wrappers |
| 8 | [ai.md](ai.md) | AI subsystem: 8.1 one harness, 8.2 context, 8.3 commands as tools, 8.4 safety and approval, 8.5 assistant surfaces, 8.6 AI-written scripts, 8.7 MCP |
| 9 | [extensibility.md](extensibility.md) | Extensibility: 9.1 layers, 9.2 modules and plugins, 9.3 script commands, 9.4 out-of-process extensions and control API, 9.5 versioning, 9.6 naming guidelines and the word list |
| 10 | [cross-cutting.md](cross-cutting.md) | Cross-cutting concerns: 10.1 settings, 10.2 data folder, 10.3 logging, 10.4 security, 10.5 accessibility, 10.6 performance, 10.7 testing, 10.8 packaging, 10.9 crash recovery, 10.10 built-in docs |
| 11 | [cohesion-map.md](cohesion-map.md) | Cohesion map: 11.1 notes and requirements, 11.2 decisions and ideas, 11.3 stale wording |
| 12 | [risks.md](risks.md) | Risks and mitigations: 12.1 risks, 12.2 spikes, 12.3 first slices |
| 13 | [open-questions.md](open-questions.md) | Owner questions AQ-01..AQ-69 (13.1-13.8), AQ-77..AQ-95 (13.9), AQ-96..AQ-100 (13.10). All answered |
| 14 | [opportunities.md](opportunities.md) | Opportunities OP-01..OP-19. All Accepted, except OP-17 (cut, D-088); OP-04 and OP-06 narrowed (D-087, D-088) |

---

## Design rationale

The base structure is the **engine-first proposal**: its module and assembly rules, its
`BoundCommand` as the single invocation object, its bind-time snapshot rules and its status-tagged
tables. Grafted onto it:

- from the **experience-first proposal**: the shared-mechanism spine (status stream, prompt service),
  the interpretation strip, panels as live views of commands, a visible runner-up instead of a
  chooser on every line, teaching-spelling display modes, built-in ownership of command words, first run, and a
  separate askpass executable;
- from the **extensibility-first proposal**: the effects service (one path for preview, undo,
  elevation and test fakes), preview fidelity levels, program profiles (one data table instead of
  four), the provenance floor for AI auto-run, the RPC permission model, the separate wire-contract
  assembly, and the versioning and compatibility rules.

Conflicts resolved (chosen option first):

| Conflict | Chosen | Rejected | Deciding constraint |
| --- | --- | --- | --- |
| Result streaming signature | Push writer (`IResultWriter`), with a `Command<TItem>` base class that adapts `IAsyncEnumerable<TItem>` | `IAsyncEnumerable` as the only signature | Most real sources are callbacks (`CopyFile2` progress, process chunk readers, MSBuild logger events, MTP updates), and C# can't `yield` inside `try/catch` |
| Preview mechanism | **Effects service** with three fidelity levels (Exact, Described, Invocation), plus a guard that holds an approved run to its preview | Mandatory `Plan/Apply` pair on every modifying command; `IPreviewable` only | D-050 requires a preview for *every* modifying command, including wrappers and out-of-process extensions. Effects give it, plus undo journaling, for free; Plan/Apply makes every author write a plan type |
| AI tool shape | **Five flat tools**; the AI acts by writing command lines that go through the normal parser | One AI tool per command (top-k), as sketched in `design/proposals/ai-harness.md` | One execution path to secure and teach (D-012), and a ~2B model's grammar-constrained output supports only a flat schema subset (prior-art.md §4). D-062 asks for one harness, so the two proposals are reconciled in AQ-30 |
| When Here is captured | **At bind time** | When the command starts | Approval can wait; what was approved must be what runs |
| Routing list, allowlist patterns, encodings, exit-code maps | **One program-profile table** | Four separate lists | D-048 |
| Module UI parts | **One `XTerminal.Modules.UI` assembly** beside one UI-free `XTerminal.Modules` | A `*.UI` assembly per module; a folder inside the module assembly | D-007's UI-free core must be enforceable by the compiler; one assembly per module adds projects without adding a boundary (D-048) |
| Session/pane model | **A Console panel shows one session** (D-055, D-057) | Pane groups with tabs; pane = session | D-055 made the command area an ordinary panel; any tab/pane model of its own would duplicate the panel host |
| Undo scope | One app-wide journal; `Undo` targets the target Console's latest entry | Per-session journal; global most-recent | The file system is global, but users expect `Undo` to mean "what I just did here" (AQ-16) |
| AI chat ownership | **One app-level AI Chat with a conversation store** (D-058) | A chat per session | D-058 supersedes D-008's per-tab chat |
| Preview guard | **Digest check just before the approved run** | Pausing mid-run at the first effect not in the plan | Pausing leaves half-applied operations waiting on a prompt and misfires on harmless non-determinism (AQ-05) |
| Actions on results | Create **visible compact blocks** | Run silently | Every action is then recorded, undoable and teaches its command (D-049, D-050) (AQ-17) |
| Pasted multi-line input | Offer "Create script command from these lines" | Offer to run them in sequence | D-047: the command line runs single commands |
| Askpass helper | **Separate `xterminal-askpass.exe`** | A mode of one helper (`helper.exe askpass`) | git calls `GIT_ASKPASS` "with a suitable prompt as command-line argument" (process-hosting.md §3), so the variable must name a bare program |
| Captured colour | **Strip all escapes**; no SGR stage designed | Optional SGR stage | D-044's firm rejection of VT interpretation; N-04 answered: strip (AQ-21, D-067) |
| AI pre-approval of modifying commands | **Not offered** | User allowlist of Modifies commands | D-012 and D-038 allow only read-only commands without asking (AQ-31) |
| Extension layer timing | API used by built-ins from day one; third-party loading follows D-030's "later", scripts first among the later items | Moving layers 3 and 4 into the first version | D-030 is Accepted; timing Accepted as recommended (AQ-34, D-067) |

---

## 1. Product summary

### 1.1 The vision in one paragraph

xTerminal is a fast, good-looking, dark Windows-first command environment for .NET developers
(D-003, D-044, D-054). In a **Console** (D-057) you type a short command, one word followed by its
arguments (`Status`, `Navigate src`, `Copy src ToHere`), or the spelling your fingers already know
(`git status`), and xTerminal shows what it understood before it runs: `git status → Status`
(D-045, D-049, D-053, D-064, D-070). The words are defaults in a Vocabulary you can rename
(D-072). C# code inside xTerminal runs the command
and streams **typed result items** (files, commits, build errors, tests, diffs, images) into a
**block**, drawn with real Avalonia controls (D-013). Every item offers the commands that apply to
it, and modifying commands can be previewed and undone (D-050). Built-ins, plugins, C# script
commands and native wrappers for git, dotnet and NuGet all use one command model and one registry
(D-016, D-030, D-032, D-046, D-047), which also feeds completion, highlighting, the palette, menus,
keybindings, the built-in docs (D-061), the AI's tools and the JSON-RPC API used by extensions and
a future IDE (D-007). Saved and curated commands live in the **Command Index**, searchable from
the palette (D-018, D-057). Programs without a wrapper still run, captured as text, or in a
separate window when they need a real console (D-046). Every surface is a panel that tiles inside
one window or floats over it (D-055, D-086; a desktop-wide HUD comes later): Consoles, the Command Index, Git, Problems,
the Editor, Activity, System Monitor and the rest (D-059). A coloured **edge pulse** tells you when
something finishes or needs you (D-017). One shared **AI Chat** (D-058) works on the focused
Console; a local model (LLamaSharp with Gemma 4 E2B behind `IChatClient`, D-010, D-062) reads the
same structured blocks, proposes real commands, previews them and asks before anything that
changes state (D-012, D-050). In a Console, a line starting with `?` asks it for a command, which
it puts in the input line for you (D-063).

### 1.2 Core concepts

**Glossary rule.** *Console* is the only user-facing word for the command area panel (D-057).
*Session* is the UI-free model object behind one Console (M6). *console* (lower case) appears only
for Windows' own console machinery (the invisible per-child console, `AttachConsole`); the
external-window escape hatch is called the **separate window** and never uses the word Console
(AQ-22).

| Concept | Definition |
| --- | --- |
| **Command** | A named, typed operation implemented in C# (or by an out-of-process extension). It is described by an immutable, serializable **command descriptor**: stable id (`files.copy`), command word, optional kind word, parameters, safety, traits, reversibility, supported platforms, produced item types, summary, remarks and examples. |
| **Command word / kind word** | A command's name is one word, normally a verb (`Copy`, `Delete`, `Status`), from the approved list (section 9.6). The kind of thing comes from the typed arguments; when they can't tell kinds apart, a **kind word** comes first, as an argument: `Delete branch feature`, `Show history` (D-070, 4.1). Both are default labels in the Vocabulary; the user can rename them (D-072). |
| **Argument** | A value bound to a typed parameter: **positional** (`Copy src`), **role-marked** (`To C:\out`, `From Clipboard`) or an **option word** (`Overwrite`, `Depth 3`). |
| **Value type** | The type of a parameter (`FolderPath`, `Branch`, `PackageId`, `Text`, ...). One object parses, completes, validates, formats, converts result items into values, and describes itself as a flat JSON schema. It is what makes completion, actions, `Last`/`Selection` and AI schemas work. |
| **Special word** | A value resolved from context at bind time: `Here`, `Last`, `Selection`, `Clipboard`, `Home`, `Desktop`, `Downloads`. |
| **BoundCommand** | The single invocation object: descriptor, typed argument values, resolved special words, its id form (4.10), Here snapshot, invoker and origin. Typed text, palette entries, keybindings, actions, AI tool calls, RPC requests, undo, history re-run and library templates all produce one. |
| **Result** | Everything one run produces: a stream of result items, messages, progress and inline prompts, plus the block's final state (`BlockState`, section 5.2). |
| **Result item** | One typed, JSON-serializable record with a stable type id (`xt.files.entry`). Core kinds (text, message, error, progress, planned change, code, diff, image, link, properties, tree node, series point) live in the public API; modules add domain kinds (`FileEntry`, `GitChange`, `Commit`, `Diagnostic`, `TestResult`, `PackageInfo`). Its type selects its view and the actions it offers. |
| **`ErrorItem` vs `Diagnostic`** | `ErrorItem` = a command failed (or one item of it). `Diagnostic` = a located code issue from a build or compiler, shown in the **Problems** panel. |
| **Block** | The UI and storage unit of one run: input as typed, the canonical form rendered in the user's words (with the spelling arrow), Here, invoker, live progress, items, inline prompts, state, duration and actions. Blocks are numbered per Console (`#12`). |
| **Session** | The UI-free state behind one **Console**: a user-visible, renameable **name** (`app`, `Logs`), its own Here, navigation stack, environment overlay, block list, `Last` and history cursor. What D-038 and D-053 call a "tab" (AQ-14). |
| **Console** | The panel that shows one session: blocks, input editor, interpretation strip and running tray (D-057). A layout may hold none, one or several. |
| **Target Console** | The Console an invocation applies to when it does not come from typing in a Console: the last-focused Console (focus tracker, section 6.5), or the one a panel is pinned to (AQ-55 covers layouts with none). |
| **Here** | The session's current folder (D-053). Changed only by `Navigate` and its variants. A command sees the Here frozen into its BoundCommand. |
| **Vocabulary, spelling, alias** | The **Vocabulary** is one table of the words for every command id: default word, the user's own word, other spellings and the arrow setting; kind, option and role words have rows too (D-072, 4.5). A **spelling** (the user-facing word stays **alias**) maps a familiar form (`git status`, `cd ..`, `ls`), a shortcut (`gs`) or a synonym (`Erase`) to **one** command line. Spellings come in packs: built-in teaching packs, plugin packs and the user's own, each switchable; shown as `typed → Canonical` (D-049, D-064). |
| **Action** | A command offered on a result item or a block: because its subject parameter's value type can be bound from that item's type, because it is registered for it, or because its subject is a `BlockRef` (`Run #12`, `Copy #12`, `Save #12`). Every action is a registry command (D-016, D-050). |
| **Effect** | A side effect performed through the effects service (copy, delete to Recycle Bin, write, move, run a changing process, elevated operation). Effects are what preview records, what undo journals and what tests fake. |
| **Attention** | Any moment the app needs the user: an approval, a confirmation, a choice, a text or secret prompt, captured stdin, an editor handoff. Every one raises `AttentionNeeded` and later `AttentionResolved` on the status stream (section 6.6). A **notification** is any status event marked user-visible; it is logged to the Activity panel's notification history (D-087). A **pulse** is an optional visual of a notification, never a separate source. |
| **Conversation** | One thread in the shared **AI Chat** (D-058), kept by the app-level conversation store, with the Consoles it referenced. |
| **AppState** | The app-wide state (one per process): layout, panels, sessions, conversations. *Session restore* (D-024) restores the layout, its panels and each Console's session. |
| **Workspace** | Not introduced. Named layouts (D-055) and session restore cover what D-024 profiles did (AQ-41). |
| **Module** | A unit of features (commands, value types, item types, spelling packs, settings sections, program profiles and optionally panels, views and status items) registered through `IModule`. Built-ins are modules on the public API (D-032). A module is an interface boundary; it is an assembly only when section 2.1 says so. |
| **Plugin** | A third-party in-process module loaded from `data\plugins\<id>` into its own `AssemblyLoadContext` (D-032). |
| **Script command** | A `.cs` file in `data\commands` holding command classes written against the same API, compiled with the user's installed .NET SDK (D-084) and loaded into a collectible load context (D-047). AI-written commands are script commands (D-050). |
| **Wrapper** | A module whose commands drive an external tool through a library, an API or a documented machine format, and return domain items (D-046). Each wrapper is its own module. |
| **Panel** | Any surface (D-055), per `design/panels.md`: Console, AI Chat, Command Index, Files, Git, .NET Project, Problems, Test Results, Settings, Editor, Diff, Activity (which also holds notifications, D-087), System Monitor, System Info, Docs. Most panels are **live views**: a read-only command re-run on triggers. Panels tile in one window or float inside it; HUD windows come later (D-086). |
| **Invoker and provenance** | Invoker: who started a BoundCommand (User, Palette, Keybinding, Action, Undo, Rerun, LiveView, AI, RPC client, MCP client, Extension, Script). Provenance: where the command came from (Core, BuiltIn, Plugin, Script, AiScript, Extension). The approval policy uses both. |

### 1.3 What it feels like

| You do | xTerminal does | Mechanism |
| --- | --- | --- |
| Type `git st` | Completion offers `git status → Status`. The interpretation strip reads *Status of C:\src\app (read-only)*. | Registry, Vocabulary, parser |
| Press Enter | A block `git status → Status` streams a file list with git badges. | Runner, item views |
| Right-click `Program.cs` (or Ctrl+.) | Open, Compare (with the last commit), Stage, Discard (red, destructive), Copy Path, Explain. | Applicability |
| Choose **Discard** | A new block `Discard src\Program.cs` shows the preview diff and asks inline. | Effects, prompt service |
| Type `? delete the bin folders` | The `?` prefix asks the assistant (D-063). It puts `Delete **\bin Preview` into the input for you to edit or run; for a modifying proposal `Preview` is added by the harness, not left to the model (AQ-90). Without the `?`, the strip says no command matches, lists the nearest commands and mentions `?`. | Parser, AI harness, parser |
| Start `Build`, keep typing | The build streams progress in its block; new commands open new blocks. | Parallel runner |
| Build fails while another panel has focus | Red pulse on the Console's edge (and window edge if unfocused); `Diagnostic` items are clickable. | Status stream, pulse |
| Open the Problems panel | It shows diagnostics from all builds, grouped by build, and refreshes after each build. | Live view |
| Check what's running while Consoles are hidden | The Activity panel lists every running and recent command across Consoles, with Stop and "go to block". | Activity feed |
| Type `Undo` | Before Enter, the strip names the target and what will be reversed ("Undo → #7 Copy templates ToHere: delete 3 copies to the Recycle Bin"); if that isn't the newest block, Enter asks first (AQ-83). | Undo journal |

### 1.4 The spine: shared mechanisms

Status: Accepted (AQ-01, D-067); the split into small mechanisms follows D-048.

Every feature in this document combines these. Each sits behind one small interface (D-048).

| Code | Mechanism | Interface | Used by |
| --- | --- | --- | --- |
| **M1** | Registry: command, value-type, item-type and settings descriptors, plus the Vocabulary (D-072) | `ICommandRegistry` | Parser, completion, palette, menus, keybindings, actions, help, AI, MCP, RPC, library, settings panel |
| **M2** | Language: text to ranked candidates to `BoundCommand` | `ICommandLanguage` | Input editor, palette, keybindings, library, AI, RPC |
| **M3** | Runner and safety policy: approve, preview, run, stream, journal | `ICommandRunner`, `ISafetyPolicy` | Every invocation, whatever its source |
| **M4** | Value types and item types (applicability) | `IValueType<T>`, `IItemTypeCatalog`, `IActionResolver` | Binding, completion, actions, `Last`/`Selection`, views, AI context, RPC serialization |
| **M5** | Effects service: preview, undo, elevation, test fakes | `IEffects` | File and tool commands, undo, AI approval |
| **M6** | Sessions and blocks (UI-free, observable), plus the activity feed projected from them | `ISession`, `IBlock`, `IActivityFeed` | Consoles, live views, Activity panel, restore, AI context, RPC |
| **M7** | Status stream, including attention events | `IObservable<StatusEvent>` | Edge pulse, Activity panel (notifications), status bar, tray and taskbar signals, accessibility announcer, RPC events |
| **M8** | Prompt service (inline questions in a block) and focus arbitration | `IUserInteraction` | Confirmations, captured stdin, askpass/editor bridge, AI approval |
| **M9** | Process host, program profiles and the base environment | `IProcessRunner`, `IEnvironmentSource` | Wrappers, `Run`, separate-window hand-off, elevated runs |
| **M10** | Module API and data packs | `IModule`, pack loader | Built-ins, plugins, scripts, themes, spelling packs, profiles, library |
| **M11** | Change feed: one debounced, ref-counted file watcher per root | `IChangeFeed` | Live views, git status item, project data, settings and script hot reload |
