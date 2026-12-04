> **Reflects decisions D-001..D-072** in decisions.md (superseded entries and superseded clauses
> excluded). D-067 records the owner's answers to AQ-01..AQ-76, D-068 answers AQ-67 (Windows 11
> only), D-069 answers AQ-77..AQ-95 and adopts OP-15..OP-19, D-070 makes commands one word followed
> by arguments, D-071 answers AQ-93, and D-072 puts command words in a customizable Vocabulary.
> AQ-96..AQ-100 (section 13.10) are open, and D-070 reopens AQ-48's word list. The panel list follows `panels.md` (Agreed rows).

# xTerminal architecture

**Status: Proposed; AQ-01 to AQ-95 answered (D-067 to D-069, D-071), except AQ-48's word list, reopened by D-070; AQ-96 to AQ-100 open.** Design only.
This document merges three independent architecture proposals (a lean engine-first proposal, a
user-experience-first proposal and an extensibility-first proposal) into one design. Where they
disagreed, one option was chosen; the choices are listed in the Design rationale.

**How to read it**

- Every design table has a **Status** column or a status line. It holds **Decided (D-xxx)**,
  **Accepted (AQ-nn, D-067)** (an AQ the owner answered; AQ-67 cites D-068, AQ-77 to AQ-95 cite
  D-069 or D-071), **Proposed (D-070 spec)** or **Proposed - needs owner decision (AQ-nn)** (still
  open: AQ-96 to AQ-100, and AQ-48's word list, which D-070 reopens and which is approved with the
  spec).
- **Proposed (D-070 spec)** marks the details of the one-word command language (D-070) and the
  Vocabulary (D-072). Their principles are Accepted; the owner approves the details as one spec,
  apart from the five word choices AQ-96 to AQ-100. Where the spec changes an earlier Accepted
  answer, the status says "amended, Proposed (D-070 spec, Cn)" and the conflict is listed in
  13.10. OP-15 to OP-19 in section 14 are Accepted (D-069). Each AQ is listed in section 13 with
  its recommendation and status.
- D-003, D-004, D-005, D-007, D-008, D-009 and D-033 (its milestone order superseded by D-067) are
  **Provisional** in `decisions.md`, and so are parts of others: D-010 (to be validated by a
  benchmark spike), D-015 (placement and v1 cut), D-040 (install location) and D-059 (Editor
  scope and placement). D-044, D-045, D-061, D-062, D-064, D-070 and
  D-072 are Accepted as principles with their details Proposed in `proposals/` or here (D-070 and
  D-072: sections 4 and 9.6). D-070 supersedes D-045's Verb + Noun naming and D-053's noun rule;
  D-072 supersedes aliases as a separate system (D-064). D-065 (new, not
  retro) is an accepted guiding principle, and D-066 (five doc audiences) is accepted in purpose
  with its structure Proposed. All are honoured here but could still move.
- **D-065 review question.** Conventions kept from terminals and shells (Ctrl+C to cancel, `%VAR%`
  in paths, scheme import, Nerd Font glyphs) carry a one-line merit note where they appear. Familiar
  spellings are translated (teaching spellings, `?`, hints), never emulated.
- Superseded decisions (D-001, D-002, D-027, D-034, D-035, D-036, D-037, D-043) are not relied on,
  nor is the "chat history per tab" clause of D-008 (superseded by D-058: one shared AI Chat).
  D-067 supersedes D-033's milestone order, D-024's profiles and D-023's AI ghost text.
  Partly stale decisions (D-013 grid renderer, D-017 bell, D-022 targets, D-026, the VT items of
  D-038) are used only for the parts D-044 leaves standing. Rewordings are in section 11.3
  (accepted, AQ-47).
- **Accepted decisions that conflict with each other** are never settled here; they are raised as
  open questions (for example D-023 AI ghost text vs. D-063, AQ-68, which D-067 settled: no AI
  ghost text).
- Section 14 lists **opportunities**: ideas that fit the vision but no decision requires. OP-01 to
  OP-14 are adopted (AQ-69, D-067), and OP-15 to OP-19 too (D-069). Sections 1-12 don't depend
  on any of them.
- **No PTY, ConPTY, VT/ANSI emulation, character grid or hosted shell appears anywhere in this
  design, not even as a hidden fallback (D-044).** Captured programs get text normalisation only:
  every escape sequence is dropped, never interpreted.
- Research findings that were never run on Windows are treated as **spikes** (S-xx, section 12.2),
  not as facts. Each spike has a fallback.
- Code is signature sketches only. Command names follow D-070's one-word style (`Status`,
  `Stage`, `Delete branch`). The word list (9.6) is Proposed (D-070 spec), and every word is a
  default the user can rename (D-072).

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
| AI tool shape | **Five flat tools**; the AI acts by writing command lines that go through the normal parser | One AI tool per command (top-k), as sketched in `proposals/ai-harness.md` | One execution path to secure and teach (D-012), and a ~2B model's grammar-constrained output supports only a flat schema subset (prior-art.md §4). D-062 asks for one harness, so the two proposals are reconciled in AQ-30 |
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
one window or floats as a HUD over the desktop (D-055): Consoles, the Command Index, Git, Problems,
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
| **Attention** | Any moment the app needs the user: an approval, a confirmation, a choice, a text or secret prompt, captured stdin, an editor handoff. Every one raises `AttentionNeeded` and later `AttentionResolved` on the status stream (section 6.6). A **notification** is any status event marked user-visible; it is logged to the Notifications panel. A **pulse** is an optional visual of a notification, never a separate source. |
| **Conversation** | One thread in the shared **AI Chat** (D-058), kept by the app-level conversation store, with the Consoles it referenced. |
| **AppState** | The app-wide state (one per process): layout, panels, sessions, conversations. *Session restore* (D-024) restores the layout, its panels and each Console's session. |
| **Workspace** | Not introduced. Named layouts (D-055) and session restore cover what D-024 profiles did (AQ-41). |
| **Module** | A unit of features (commands, value types, item types, spelling packs, settings sections, program profiles and optionally panels, views and status items) registered through `IModule`. Built-ins are modules on the public API (D-032). A module is an interface boundary; it is an assembly only when section 2.1 says so. |
| **Plugin** | A third-party in-process module loaded from `data\plugins\<id>` into its own `AssemblyLoadContext` (D-032). |
| **Script command** | A `.cs` file in `data\commands` holding command classes written against the same API, compiled by xTerminal into a collectible load context (D-047). AI-written commands are script commands (D-050). |
| **Wrapper** | A module whose commands drive an external tool through a library, an API or a documented machine format, and return domain items (D-046). Each wrapper is its own module. |
| **Panel** | Any surface (D-055), per `panels.md`: Console, AI Chat, Command Index, Files, Git, .NET Project, Problems, Test Results, Notifications, Settings, Editor, Diff, Activity, System Monitor, System Info, Docs. Most panels are **live views**: a read-only command re-run on triggers. Panels tile in one window or float as HUD windows. |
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
| Check what's running in HUD mode | The Activity panel lists every running and recent command across Consoles, with Stop and "go to block". | Activity feed |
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
| **M7** | Status stream, including attention events | `IObservable<StatusEvent>` | Edge pulse, Notifications panel, status bar, tray and taskbar signals, accessibility announcer, RPC events |
| **M8** | Prompt service (inline questions in a block) and focus arbitration | `IUserInteraction` | Confirmations, captured stdin, askpass/editor bridge, AI approval |
| **M9** | Process host, program profiles and the base environment | `IProcessRunner`, `IEnvironmentSource` | Wrappers, `Run`, separate-window hand-off, elevated runs |
| **M10** | Module API and data packs | `IModule`, pack loader | Built-ins, plugins, scripts, themes, spelling packs, profiles, library |
| **M11** | Change feed: one debounced, ref-counted file watcher per root | `IChangeFeed` | Live views, git status item, project data, settings and script hot reload |

---

## 2. Module and assembly layout

### 2.1 Rule: an assembly needs a hard boundary

Every part is a module behind a small interface (D-048). A module gets its **own assembly** only
when one of these boundaries must be enforced by the compiler or the loader:

| Code | Boundary |
| --- | --- |
| **P** | Public contract with its own version |
| **U** | Must stay UI-free (embeddable core, D-007) |
| **T** | Different target framework, OS-specific target or NativeAOT |
| **L** | Heavy or native dependency that must load lazily (Roslyn, LLamaSharp) |
| **X** | Separate process |
| **D** | Third-party dependency kept out of the embeddable core (StreamJsonRpc, the MCP SDK) |

Everything else is a namespace behind an interface inside an existing assembly. In particular,
built-in modules (Core commands, Files, Git, DotNet, NuGet, Editor, System, Assistant, Docs) are
namespace-level modules, each registered through its own `IModule`, in two assemblies.
Status: Accepted (AQ-01, D-067).

### 2.2 Assemblies

Status of every row: Accepted (AQ-01, D-067), except where the Status column names a
decision for part of it.

| Assembly | Kind | Boundary | Contents | Status |
| --- | --- | --- | --- | --- |
| `XTerminal.Extensibility` | **Public plugin API**, UI-free | P, U | Attributes, `ICommand`, `Command<TItem>`, `CommandContext`, `IResultWriter`, core item records, read-only views of the activity feed and the notification log (for `Show activity` and `Show notifications`), `IValueType<T>`, completion contracts, `IEffects`, `IUndoAction`, `IProcessRunner`, `IUserInteraction`, `IModule`, settings-section contracts, the `IAssistant` facade, the public platform seams modules consume (2.5). Depends only on the BCL and `Microsoft.Extensions.*.Abstractions`. | Decided (D-032: separate API package); name Accepted (AQ-02, D-067) |
| `XTerminal.Extensibility.UI` | **Public plugin API**, Avalonia | P | `IPanel`, `IResultView`, `IStatusItem`, `IItemTransfer`, theme-token access. Only plugins that draw UI reference it. | Accepted (AQ-02, D-067) |
| `XTerminal.Protocol` | **Public wire contract** | P, U | JSON-RPC DTOs and JSON Schema for `xtp/1`. No dependency on the rest of xTerminal, so an IDE or any .NET client can use it alone. | Decided (D-030: versioned protocol); name Accepted (AQ-02, D-067) |
| `XTerminal.Core` | Internal, **embeddable core**, OS-neutral | U | Language (tokenizer, candidates, binder, Vocabulary snapshot and spelling matcher, completion orchestration, token classes), registry, runner, safety policy, effects service, undo journal, sessions, blocks and activity feed, status stream, prompt service, history, settings and settings registry, change feed, pack loader, module and plugin host, panel layout **model** (no controls), the OS-neutral process layer (contracts, output text pipeline, program profiles, environment composition), `CommandHost` builder. | Decided (D-007, D-060: UI-free, OS-neutral core); split Accepted (AQ-01, D-067) |
| `XTerminal.Platform.Windows` | Internal, `net11.0-windows` | U, T | The Windows implementations of the seams in 2.5: process launcher (`CreateNoWindow`, job objects, ctrl-signal), environment source, Recycle Bin, `CopyFile2`, known folders, shell open, clipboard, file-error explainer, elevation launcher, PDH, DXGI and WMI sources, tray icon, global hotkey, window placement. The only place with Win32 P/Invoke. | Decided (D-003, D-060: OS services behind interfaces) |
| `XTerminal.Scripting` | Internal, lazy | L | Roslyn compilation, banned-API check, compile cache, collectible load contexts | Accepted (AQ-35, D-067) |
| `XTerminal.Ai` | Internal, UI-free | U, D | The one AI harness (D-062): orchestrator, context builder, command shortlist, the five tools, approval bridge, request queue, conversation store, model manager, MCP client | Decided (D-010, D-062: one harness); assembly Accepted (AQ-01, D-067) |
| `XTerminal.Ai.LlamaSharp` | Internal backend, lazy | L | LLamaSharp `IChatClient` backend and llama.cpp native payloads. Never loaded when AI is off (D-004). | Decided (D-010) |
| `XTerminal.Rpc` | Internal, UI-free | U, D | `xtp/1` server and client: out-of-process extensions, IDE control API, MCP server adapter, permission manager | Decided (D-007, D-030: one protocol for both); library and wire shape Accepted (AQ-58, D-067) |
| `XTerminal.Modules` | Built-in modules, UI-free | U | Namespaces, one `IModule` each: Core commands (`Navigate`, `Set`, `Undo`, `Run`, history, library and Vocabulary commands, diagnostics, `Show activity`, `Show notifications`), Files, Git, DotNet, NuGet, Editor (document model and `IEditorService`), System (`Show system`, `Show usage`), Assistant commands, Docs (index, `Help` and F1 targets; the one owner of `Help`, 10.10). References only `Extensibility`. | Decided (D-032, D-046: built-ins are modules on the plugin API, each wrapper its own module) |
| `XTerminal.Modules.UI` | Built-in module UI | n/a | Panels and views of the modules above: Files, Git, .NET Project, Problems, Test Results, Editor, Diff, System Monitor, System Info, AI Chat, Docs, Command Index, and the Activity and Notifications live views (Accepted: AQ-02, D-067); status items. References only `Extensibility.UI` and `Extensibility`. | Decided (D-032: AI chat and other built-in panels on the plugin API) |
| `XTerminal.UI` | Host infrastructure, Avalonia 12 | n/a | Panel hosts (Tiled, HUD), Console (block list, input editor, strip, running tray), palette, Settings panel host, status bar, pulse overlay, themes, built-in core item views. These are the explicit exceptions to rule 1 in 2.3. | Decided (D-013, D-055); moving Activity and Notifications out to `Modules.UI` Accepted (AQ-02, D-067) |
| `XTerminal.App` (`xTerminal.exe`) | Executable | composition root | Startup, single instance (5.1), DI wiring, plugin, script and extension discovery, crash recovery (10.9) | Accepted (AQ-19, D-067) |
| `XTerminal.MSBuild.Logger.dll` | Loaded by the user's MSBuild | T | Custom `-logger:` forwarding build events as JSON lines over a pipe. References nothing of ours. | Accepted (AQ-29, D-067); spike S-07 |
| `xterminal-askpass.exe`, `xterminal-bridge.exe` | Helper exes, NativeAOT, one project published twice | X, T | Askpass prints the user's answer to a prompt (git, ssh). Bridge modes: `edit` (git editor), `ctrl-signal`, `hold`, `mcp`. They share a source-linked message file with the app, not an assembly. | Accepted (AQ-24, D-067) |
| `xterminal-elevated.exe` | Elevated helper, NativeAOT | X, T | Fixed catalog of privileged operations (D-052) | Decided (D-052); catalog Accepted (AQ-25, D-067) |

NativeAOT for sub-components is allowed by D-005.

### 2.3 Dependency direction

Status: Accepted (AQ-01, D-067).

```mermaid
flowchart BT
    subgraph PUB["Public, versioned"]
        EXT["XTerminal.Extensibility<br/>(UI-free plugin API + seams)"]
        EXTUI["XTerminal.Extensibility.UI<br/>(Avalonia plugin API)"]
        PROTO["XTerminal.Protocol<br/>(wire DTOs + schema)"]
    end
    subgraph CORE["Embeddable, UI-free core (D-007, D-060)"]
        COREA["XTerminal.Core<br/>(language, engine, OS-neutral process layer)"]
        RPC["XTerminal.Rpc"]
        SCR["XTerminal.Scripting (lazy)"]
        AI["XTerminal.Ai"]
        AIL["XTerminal.Ai.LlamaSharp (lazy)"]
    end
    WIN["XTerminal.Platform.Windows"]
    subgraph MODS["Built-in modules (public API only)"]
        MOD["XTerminal.Modules"]
        MODUI["XTerminal.Modules.UI"]
    end
    UI["XTerminal.UI (Avalonia 12)"]
    APP["xTerminal.exe (composition root)"]
    HELP["askpass / bridge / elevated helpers"]
    LOG["MSBuild logger (own TFM)"]

    EXTUI --> EXT
    COREA --> EXT
    WIN --> COREA
    RPC --> COREA
    RPC --> PROTO
    SCR --> COREA
    AI --> COREA
    AIL --> AI
    MOD --> EXT
    MODUI --> EXTUI
    UI --> COREA
    UI --> EXTUI
    APP --> UI
    APP --> RPC
    APP --> SCR
    APP --> AIL
    APP --> WIN
    APP --> MOD
    APP --> MODUI
    HELP -. "named pipes (shared message file)" .-> APP
    LOG -. "named pipe" .-> MOD
```

**Rules (checked by architecture tests, section 10.7):**

1. Built-in modules, plugins and scripts reference only `Extensibility` and `Extensibility.UI`.
   If a built-in needs an internal hook, the hook becomes public API or the feature moves into
   Core. This is what proves the plugin API (D-032). The only exceptions are the host
   infrastructure parts of `XTerminal.UI` listed in 2.2 (panel hosts, Console, palette, settings
   host). Activity and Notifications are ordinary live views of `Show activity` and
   `Show notifications` over read-only public views (D-059; Accepted: AQ-02, D-067).
2. `Core` never references Avalonia, LLamaSharp, Roslyn, StreamJsonRpc, the MCP SDK or any
   OS-specific API (D-060). It sees processes, platform services, AI and scripting only through
   interfaces defined in `Extensibility` or `Core`, implemented elsewhere and wired by `App`.
   `UI` and modules reach the AI only through the `IAssistant` facade.
3. `App` is the only composition root.
4. Only the helpers are NativeAOT. Everything else ships ReadyToRun, untrimmed (D-005, D-029).
5. The public API exposes no third-party types except Avalonia (in `Extensibility.UI` only) and
   `Microsoft.Extensions.*.Abstractions`. The AI is exposed as the narrow `IAssistant` facade,
   not `IChatClient` (AQ-02).

### 2.4 The embeddable core (D-007)

| Embedding style | What it uses | Status |
| --- | --- | --- |
| Out-of-process (the stable IDE door) | `xtp/1` over a named pipe: open sessions, run commands, read structured results, subscribe to block events | Decided (D-007, D-030) |
| Headless in-process (IDE, tests) | `Extensibility`, `Core`, `Platform.Windows`, `Modules`; optionally `Ai`, `Scripting`. A combined work under GPL-3.0 (D-011, D-028). The embedding API is marked unstable. | Accepted (AQ-34, D-067) |
| In-process with UI | The above plus the Console control from `XTerminal.UI` | Accepted (AQ-34, D-067) |

```csharp
var host = CommandHost.CreateBuilder()
    .UseDataFolder(dataPath)
    .UsePlatform(WindowsPlatform.Create())            // or fakes in tests
    .AddModule<CoreModule>().AddModule<FilesModule>().AddModule<GitModule>()
    .Build();

ISession session = host.Sessions.Create(name: "app", here: @"C:\src\app");
IBlock block = session.Submit("Status", Invoker.User);         // same path the UI and RPC use
await foreach (BlockEvent e in block.Events) { /* ItemsAppended, Progress, StateChanged ... */ }
```

### 2.5 Platform seams (D-003, D-060)

Interfaces live in `Extensibility` (when modules consume them) or `Core`; implementations live in
`Platform.Windows`. Each has a Windows implementation first. A platform that lacks a seam reports
it through `IPlatformCapabilities`, and the registry hides commands that need it (3.4).
Status: Decided (D-003, D-060: OS services behind interfaces); the seam list is Accepted (AQ-01, D-067).

| Seam | Windows 11 (first; D-068) | Later platforms |
| --- | --- | --- |
| `IProcessLauncher` | Pipes + `CreateNoWindow`, per-command job object, suspended start, ctrl-signal | Process group; SIGINT, SIGTERM, SIGKILL; absent on Android |
| `ISeparateWindowLauncher` | New console shown by the default terminal application | Launch the user's terminal app |
| `IEnvironmentSource` | Machine and user variables from the registry; `WM_SETTINGCHANGE` notifications | Login environment |
| `IRecycleBin` | Shell Recycle Bin, with `CanRecycle(path, size)` (volume, bin present, quota, path length) | Platform trash |
| `IFileErrorExplainer` | Maps common HRESULTs to `ErrorItem`s; Restart Manager names locking processes | Platform equivalents |
| `IElevation` | `xterminal-elevated.exe` via UAC | Not supported at first |
| `IKnownFolders`, `IShellOpen`, `IFileIcons`, `IClipboard` | Shell APIs | Platform equivalents |
| `ISystemInfoSource` | WMI and registry (D-059) | `/proc`, sysctl, Android APIs |
| `IResourceSampler` | PDH counters (CPU, disk, network, GPU engines), DXGI (VRAM) (D-059) | Platform counters |
| `IWindowEffects` | Windows 11 backdrops, no Windows 10 fallbacks (D-068): Glass mode uses Acrylic → tint → opaque, with Mica as an optional "subtle" style (AQ-94, D-069, amending D-014) | Per-OS fallback |
| `IWindowPlacement` | Topmost, snap, per-monitor placement, monitor fingerprint (D-055) | Per-OS |
| `ITrayIcon` | Notification-area icon, menu, state badge (D-057) | Per-OS; absent on Android |
| `IGlobalHotkey` | `RegisterHotKey` (D-057) | Per-OS |
| `IHostfxrLocator` | hostfxr environment info | Platform lookup |
| `IPlatformCapabilities` | Which seams exist (`ExternalProcess`, `Elevation`, `RecycleBin`, `Tray`, ...) | Same contract |

CI builds and tests the UI-free core on Linux as well as Windows, so platform leaks surface early.

---

## 3. The command model

### 3.1 One model, several front-ends

The canonical model is **data**: serializable descriptors and serializable items. C# attributes are
the convenient way to produce it; JSON from an out-of-process extension is the other.

```mermaid
flowchart LR
    A["C# class + attributes<br/>(built-ins, plugins, scripts, wrappers)"] -->|"descriptor reader at load"| D["CommandDescriptor<br/>(serializable)"]
    B["Out-of-process extension<br/>registry/registerCommands (JSON)"] --> D
    C["Packs: spellings, vocabularies,<br/>library templates, keybindings"] -->|"map to existing ids"| D
    D --> R["Registry (M1, D-016)"]
    R --> P["Parser, completion, highlighting"]
    R --> H["Palette, menus, keybindings, Help, Docs (D-061)"]
    R --> X["Runner, safety, preview, undo"]
    R --> AIx["AI shortlist and tool schemas"]
    R --> RPC["RPC registry/query, MCP"]
```

| Choice | Design | Status |
| --- | --- | --- |
| Definition | A sealed class per command. Typed properties are parameters; attributes carry the metadata. | Accepted (AQ-03, D-067) |
| Descriptor production | Reflection at load in v1, measured from the first slice. A descriptor cache or a source generator is added only if startup measurements need it; either emits the same descriptors, so nothing downstream changes. | Accepted (AQ-03, D-067) |
| Everything downstream | Sees only descriptors, never reflection | Accepted (AQ-03, D-067) |
| Stable ids | `<module>.<word>[-<kind>]`: `files.copy`, `git.delete-branch`. Required, never derived from words, and never changed after the first release; ids get a one-time tidy-up to this shape before it (C1). The stable contract is ids, parameter names (C# property names), kind, option and role ids, each value type's invariant `Format`, **and shipped default words**: a changed default keeps its old word as a permanent accepted fallback (C4). Saved things store ids (4.10), so history, keybindings and library entries survive any rename. Words the user chooses are not part of the contract (D-072). | Accepted (AQ-03, D-067); id shape and contract amended, Proposed (D-070 spec, C1, C4) |
| Task-centric dispatch (D-049) | A task command (`Build`, `Test`, `Add`) is defined once and delegates to **providers** chosen by what is in Here (`IBuildProvider.CanHandle`). The .NET module provides the dotnet provider; others can follow without a new name. The package commands (`Add`, `Remove`, `Update`, `Find package`, `Show packages`) use providers too, so an npm plugin adds a provider, not a kind word. If more than one provider applies, the user picks; never a silent choice. Provider dispatch is separate from command-word dispatch (4.2). | Decided (D-049); mechanism Accepted (AQ-03, D-067); package providers Proposed (D-070 spec) |

### 3.2 Defining a command

Status: Accepted (AQ-03, D-067); names follow D-045, D-049 and D-070; the `[Command]` shape
(word, `Kind`, `Id`) Proposed (D-070 spec).

```csharp
[Command("Copy", Id = "files.copy", Summary = "Copies files and folders.",
         Safety = Safety.Modifies, Reversible = Reversible.WhenJournaled, Category = "Files")]
[Produces(typeof(FileEntry))]
public sealed class Copy : ICommand
{
    [Argument(0, Summary = "Files and folders to copy")]     public required IReadOnlyList<FileOrFolder> Targets { get; init; }
    [Argument(1), Role(Role.Goal, Summary = "Where to put the copy")]   // required: a second value, To or ToHere
                                                              public required FolderPath Destination { get; init; }
    [Option(Summary = "Replace files that already exist")]    public bool Overwrite { get; init; }

    public async ValueTask RunAsync(CommandContext ctx, CancellationToken ct)
    {
        await foreach (var file in ctx.Files.EnumerateAsync(Targets, ct))
        {
            FileEntry copy = await ctx.Effects.CopyFileAsync(file, Destination, Overwrite, ct); // previewed + journaled
            ctx.Progress.Advance(file.Length);
            ctx.Out.Write(copy);
        }
    }
}
```

Several commands can share a command word. A **kind word** keeps them apart when shapes can't
(4.1, 4.2):

```csharp
[Command("Delete", Id = "files.delete", Summary = "Moves files and folders to the Recycle Bin.",
         Safety = Safety.Modifies, Reversible = Reversible.WhenJournaled)]          // plain reading
public sealed class Delete : ICommand
{
    [Argument(0)] public required IReadOnlyList<FileOrFolder> Targets { get; init; }
    [Option] public bool Permanently { get; init; }                                 // raises to Destructive
}

[Command("Delete", Kind = "branch", Id = "git.delete-branch", Summary = "Deletes a git branch.",
         Safety = Safety.Modifies, Reversible = Reversible.WhenJournaled)]          // kind word required
public sealed class DeleteBranch : ICommand
{
    [Argument(0)] public required Branch Name { get; init; }
    [Option] public bool Force { get; init; }       // classifier: Force → Destructive (unmerged commits)
}

[Command("Approve", Id = "safety.approve", UserOnly = true)]    // AiVisible = false; refused from RPC/MCP
public sealed class Approve : ICommand { [Argument(0)] public BlockRef Pending { get; init; } }
```

Core contracts (sketch):

```csharp
public interface ICommand { ValueTask RunAsync(CommandContext ctx, CancellationToken ct); }

public abstract class Command<TItem> : ICommand where TItem : notnull   // yield-style adapter
{
    protected abstract IAsyncEnumerable<TItem> RunItemsAsync(CommandContext ctx, CancellationToken ct);
}

public sealed class CommandContext          // the only door to services; every member is fakeable
{
    public ISessionSnapshot Session { get; }   // Here, environment overlay, session id: frozen at bind
    public InvocationInfo Invocation { get; }  // invoker, provenance, block id, mode (Run | Preview)
    public IResultWriter Out { get; }
    public IProgressReporter Progress { get; }
    public IUserInteraction User { get; }      // Confirm, Ask (text/secret), Choose, EditText (M8)
    public IEffects Effects { get; }           // every side effect goes here (M5)
    public IFileQueries Files { get; }         // read-only file system queries
    public IProcessRunner Processes { get; }   // queries; changing runs go through Effects
    public ICommandInvoker Commands { get; }   // run other commands; invoker is inherited
    public ISessionMutator? SessionState { get; } // only for commands with Traits.SessionState
    public IServiceLookup Services { get; }    // module services and provider sets
    public IAssistant? Ai { get; }             // null when AI is off
    public ISettingsSection Settings { get; }  // this module's section
    public ILogger Log { get; }
}

public interface IResultWriter                 // thread-safe; callable from callbacks and workers
{
    void Write<T>(T item) where T : notnull;
    void WriteMany<T>(IEnumerable<T> items) where T : notnull;
    void Message(Severity severity, string text);
    void Summary(string text);                 // one line: header, notifications, AI context
}
```

### 3.3 Parameters and binding

| Aspect | Design | Status |
| --- | --- | --- |
| Kinds | `[Argument(position)]` positional; `[Role(Role.Goal)]` role-marked (role words in section 4.1); `[Option]` option word (bool = flag, other types = word followed by value). Names are whole PascalCase words (D-045). | Accepted (AQ-07, D-067) |
| Subject | The parameter that actions, `Last` and `Selection` bind to: argument 0 unless `[Subject]` marks another. | Accepted (AQ-03, D-067) |
| Required and defaults | C# `required`. Defaults may be special values (`FolderPath.Here`). A missing required argument is never guessed silently (section 4.4). | Accepted (AQ-08, D-067) |
| Collections | `IReadOnlyList<FilePath>` accepts several values, `Last` or `Selection`. | Accepted (AQ-11, D-067) |
| Built-in value types | `Text`, `Secret`, `Number`, `Size` (`10 MB`), `Duration` (`2 days`), `Date`, `Bool`, `Choice<TEnum>`, `FilePath`, `FolderPath`, `FileOrFolder`, `PathPattern`, `Url`, `CommandRef`. Modules add `Branch`, `Commit`, `Remote`, `Stash`, `ProjectPath`, `PackageId`, `PackageVersion`, `TargetFramework`, `TestFilter`. | Accepted (AQ-03, D-067) |
| Validation | Synchronous `Parse` while typing; async checks (path exists, branch exists) run during the strip update and again before running. `[MustExist]`, `[MustNotExist]`, range attributes, and `IValidatableCommand` for cross-parameter rules. | Accepted (AQ-03, D-067) |
| Sensitive values | The `Secret` value type, or `[Sensitive]` on any parameter: redacted in history, logs, session restore and AI context (section 10.4). | Accepted (AQ-50, D-067) |
| Culture | Canonical text, `Format` and `Parse` are **culture-invariant** (`1.5 MB`, ISO dates), because id forms store values as `Format` text (4.10) and docs, scripts and RPC lines in default words must parse on any machine. The strip and views show the user's culture (`1,5 MB` on de-DE); JSON, RPC and AI context use invariant forms. | Accepted (AQ-64, D-067) |
| Expansion in path values | `FilePath`, `FolderPath` and `PathPattern` expand `%VAR%` and a leading `~` while binding, always showing the expanded value in the strip (AQ-61, D-067). These are input spellings the binder translates (`~\src → Home\src`), and stored forms keep the translated form, not the literal `%VAR%` (D-065: translation, not a second syntax). | Accepted (AQ-61, D-067) |
| Command defaults (D-056) | A module declares its defaults as an ordinary settings section (`AddSettingsSection`, 9.2), and a parameter default may name a setting (`Configuration` defaults to `dotnet.defaultConfiguration`). Binding step 4 (4.2) reads it, and the strip shows the value as "from settings". A generic per-parameter override waits until a need appears (D-048). | Decided (D-056: command defaults are settings); mechanism Accepted (AQ-43, D-067) |

```csharp
public interface IValueType<T>
{
    string Name { get; }                                          // "Folder": help, placeholders, errors
    BindResult<T> Parse(ValueToken token, BindContext ctx);       // quoting, special words, diagnostics with spans
    ValueTask<IReadOnlyList<CompletionItem>> CompleteAsync(CompletionRequest req, CancellationToken ct);
    bool TryConvertFrom(ItemRef item, out T value);               // FileEntry -> FolderPath, Diagnostic -> FilePath
    string Format(T value);                                       // canonical text; must round-trip through Parse
    JsonSchemaNode Schema { get; }                                // flat: no $ref, no anyOf (section 8.3)
}
```

`Format` matters because actions, the AI and every stored id form **render command lines**
(4.10). Every value round-trips to text, so every invocation can be shown and edited as text in
the user's words.

### 3.4 Command metadata: safety, platforms, docs

| Field | Values | Effect | Status |
| --- | --- | --- | --- |
| `Safety` | `ReadOnly`, `Modifies`, `Destructive` | Drives AI approval (D-012, D-038) and user confirmation (section 3.8). `Destructive` = irreversible loss or external effect (permanent delete, force push, discard uncommitted changes). | Decided (D-012, D-044); values Accepted (AQ-03, D-067) |
| `Traits` | `ExternalProcess`, `Network`, `Elevated`, `LongRunning`, `SessionState` | `Elevated` always needs approval for the AI (D-052). `SessionState` commands run on the session's serial queue (section 5.3). | Decided (D-052) for Elevated; rest Accepted (AQ-15, D-067) |
| Safety classifier | `ISafetyClassifier.Classify(bound) → Safety` | Refines safety from arguments (`Push Force` is Destructive; a delete whose target has no Recycle Bin is Destructive, 3.6). It may only **raise** the static level. For `Run <program>`, the program profile's patterns act as the classifier (section 7.4). | Accepted (AQ-06, D-067) |
| Provenance | Core, BuiltIn, Plugin, Script, AiScript, Extension | Set by the loader, never by the command. A floor in the AI policy (section 8.4). | Accepted (AQ-32, D-067) |
| `Reversible` | `Always`, `WhenJournaled`, `Never` | Whether the block offers Undo (section 3.6) | Decided (D-050) |
| `[Produces(typeof(T))]` | item types | Action discovery, view pre-selection before the first item, AI descriptions, help | Decided (D-050) |
| `Platforms` | `[SupportedOn(...)]`; default = the module's platforms (default: all) | The registry filters at registration against `IPlatformCapabilities`, so palette, completion, Command Index, Docs, the AI shortlist and RPC `registry/query` all agree. Commands with `Traits.ExternalProcess` or `Traits.Elevated` are automatically limited to platforms that have `IProcessLauncher` or `IElevation`. RPC `registry/query` lists hidden commands with the reason. | Decided (D-060: commands declare platforms); field Accepted (AQ-03, D-067) |
| `Summary`, parameter summaries, `Remarks`, `[Example(text, description)]` | strings | Help, Docs panel, F1, Command Index, completion, `get_help` and `search_docs`. Examples are written in default words and declare their expected id; every example must parse and bind (registry validation, 10.7; XT0107). Mandatory for every command, AI-written ones included. | Decided (D-061: doc metadata mandatory); fields Accepted (AQ-03, D-067) |
| `EnabledWhen`, `Category`, `Keybinding` | predicate, strings | Palette, menu and keybinding enablement and grouping | Decided (D-016) |
| `Word`, `Kind`, `KindOptional` | strings, bool | The default command word (one word, XT0101) and the kind word, if any (a kind's id is its default word). `KindOptional` only where the kind forces one side of a recorded tie (`Run program`, `Run project`). They replace the verb and noun, and `DefaultForVerb` is removed (C6). | Decided (D-070); fields Proposed (D-070 spec) |
| `Id` | `<module>.<word>[-<kind>]` | Required; never derived from words (3.1) | Accepted (AQ-03, D-067); shape Proposed (D-070 spec, C1) |
| `AiVisible` | default true | Hides UI toggles from the AI | Accepted (AQ-30, D-067) |
| `UserOnly` | default false | Implies `AiVisible = false`. Refused from the AI, RPC and MCP; allowed from keybindings, the palette and actions. Declared by `Approve`, `Deny`, `Rename command`, `Create alias`, `Delete alias`, `Import vocabulary`, `Trust`, `Install plugin`, `Uninstall plugin` and `Share`; excluded from AI shortlists and grammars (XT0109). OP-12's `ui.approve` stays a separate, restricted capability. | Proposed (D-070 spec) |
| `Typable` | default true | `false` hides a command from the parser, completion and palette while keeping it in the registry for policy, history and Activity (used for MCP tools, 8.7) | Accepted (AQ-33, D-067) |
| `Presentation` | `Block` (default), `Silent` | UI-only commands (`Create console`, `Show repository`, `Switch layout`, `Collapse #12`) don't create blocks | Accepted (AQ-17, D-067) |

### 3.5 Preview: the effects service (D-050)

`Preview` is a reserved option word on every command whose effective safety is not `ReadOnly`
(`Delete Last Preview`). Every such command has a preview at one of three fidelity levels;
there is no "no preview" case. Status: Decided (D-050: preview exists); mechanism Accepted (AQ-05, D-067).

| Level | Source | Example | Used by |
| --- | --- | --- | --- |
| **Exact** | The runner runs the command with `Mode = Preview`. `ctx.Effects` records planned effects instead of performing them and returns planned results (a `FileEntry` for the copy that would exist). | "Copy 214 files (38 MB) to C:\work\src; 3 would be overwritten" | Commands that do their writes through `ctx.Effects` (files, settings, snapshots) |
| **Described** | The command implements `IPreviewable.DescribeAsync` and returns `PlannedChange` items, often from a tool's dry-run mode. | "Would stage 4 files" (from `git add --dry-run`) | Wrappers with a dry-run; extensions via `command/preview` |
| **Invocation** | Generated by the host from the descriptor and the process plan: program, argument array, working folder, names of injected variables, files the command declares it may touch. | "Would run `git commit -F <message file>` in C:\src\app" | Commands that run a changing external process with no dry-run; `Run <program>` |

```csharp
public interface IEffects
{
    ValueTask<FileEntry> CopyFileAsync(FileEntry source, FolderPath target, bool overwrite, CancellationToken ct);
    ValueTask<FileEntry> MoveAsync(FileOrFolder source, FolderPath target, CancellationToken ct);
    ValueTask DeleteAsync(FileOrFolder target, DeleteMode mode, CancellationToken ct); // RecycleBin | Permanent
    ValueTask WriteFileAsync(FilePath path, ReadOnlyMemory<byte> content, CancellationToken ct);
    ValueTask SnapshotFileAsync(FilePath path, CancellationToken ct);           // before a tool edits it
    ValueTask<ProcessExit> RunChangingAsync(ProcessSpec spec, IProcessObserver? o, CancellationToken ct);
    ValueTask RecordUndo(IUndoAction action);                                   // custom undo (git, packages)
    IElevatedOperations Elevated { get; }                                       // only if Traits.Elevated
}
```

**Read-only work runs in preview too.** Queries (`ctx.Files`, `ctx.Processes.QueryAsync`) run
normally in Preview mode, so a preview is computed from real state. Only effects are simulated.
This gives one limit, stated as an authoring rule in the plugin guide: **an Exact preview is valid
only when the command's queries don't depend on its own earlier effects** (creating a folder and
then listing it; checking "would overwrite" against files it copied a moment ago). A command that
breaks the rule implements `IPreviewable` and previews at the Described level. Analyzers can't
check this; review and tests do.

**The approved preview is a contract, checked once.** When a preview was shown for approval (AI,
RPC, or a user confirmation), the runner recomputes it just before the approved run and compares
a canonical **digest** of the planned effects: sorted targets, kinds and sizes, with no ordering,
temporary names or timestamps. If the digest differs, the block shows the new plan and asks again;
otherwise the command runs unguarded. This covers "the state changed while the approval card was
open" (D-012, D-050) without pausing a half-applied operation mid-run. For Described and
Invocation levels, the digest is the described changes or the process invocation.

**How far a preview can be trusted** depends on provenance:

| Provenance | Preview label on approval cards |
| --- | --- |
| Core, BuiltIn | As computed |
| Script, AiScript | As computed; scripts are compiled with a banned-API check (9.3), so their writes have to go through `ctx.Effects` and `ctx.Processes`. AiScript cards also show the script source. |
| Plugin, Extension | "Reported by the command, not verified": a plugin can call `System.IO` or P/Invoke directly and record no effects. |

The banned-API check limits accidents, not malice: reflection still gets around it, and in-process
code is full trust (D-032).

The registry validation test (rule XT0105) fails any built-in modifying command that has no
effects, no `IPreviewable` and no external-process plan, so the Invocation level always exists.

### 3.6 Reversibility and undo records

```csharp
public interface IUndoAction                         // serializable: type id + JSON payload
{
    string Description { get; }                       // "Restore 3 files from the Recycle Bin"
    ValueTask<UndoCheck> CanUndoAsync(CancellationToken ct);   // preconditions: hash, HEAD, existence
    ValueTask UndoAsync(UndoContext ctx, CancellationToken ct);
}
```

| Effect | Journaled inverse | Status |
| --- | --- | --- |
| Delete (Recycle Bin, the default) | Restore from the Recycle Bin (spike S-11). Only when `IRecycleBin.CanRecycle` holds at bind and preview time (below). | Decided (D-050); precondition Accepted (AQ-05, D-067) |
| Delete permanently | None; the command is `Destructive` | Accepted (AQ-05, D-067) |
| Copy | Delete the created copies to the Recycle Bin, if unchanged (hash; metadata for cloud placeholders) | Accepted (AQ-05, D-067) |
| Move, Rename | Move back, if the target is unchanged | Accepted (AQ-05, D-067) |
| Overwrite file | Restore the saved old content from `data\undo\blobs` (size-capped; above the cap, or for a cloud placeholder, the effect is marked irreversible and the preview says so) | Accepted (AQ-05, D-067) |
| Tool edits a known file (`Add` edits the `.csproj`) | Restore the snapshot, only if the file still has the post-command hash | Accepted (AQ-05, D-067) |
| `Commit` (git commit) | Custom: `git reset --soft <parent>`, only if HEAD is still the new commit | Accepted (AQ-28, D-067) |
| `Stage`, `Switch`, `Add` | `Unstage`; switch back (tree clean); `Remove` | Accepted (AQ-28, D-067) |
| `Delete branch` | Recreate the branch at the recorded commit, if the name is free. `Delete branch Force` on unmerged commits is Destructive. | Proposed (D-070 spec) |
| `Delete history` | None; Destructive, with a preview and a confirm | Proposed (D-070 spec) |
| `Rename command`, other Vocabulary edits and `Import vocabulary` | Restore the previous user layer (4.5) | Proposed (D-070 spec) |

**No silent permanent deletes.** Some targets have no Recycle Bin: network and UNC shares, mapped
drives, many removable drives, items over the bin's quota, some long paths. The effects service
asks `IRecycleBin.CanRecycle(path, size)` while binding and previewing. If it fails, the effective
safety becomes `Destructive`, so the strip and preview say "permanent: \\server\share has no
Recycle Bin" and the confirmation and D-012 "always approve" rules apply on their own. The delete
call itself never lets the shell fall back to a permanent delete or show its own dialog; a
failure becomes a per-item `ErrorItem`. Spike S-11 covers UNC, USB, oversized and long paths.

**Cloud placeholders** (OneDrive, Dropbox): undo preconditions use metadata (file id, size,
last-write time) instead of a content hash, and undo blobs are not saved for them, so neither
preview nor undo triggers a download (7.8).

A cancelled command's completed effects stay journaled, so a half-finished copy can be undone.
Out-of-process extensions return an opaque `undoToken`; the journal stores it and later sends
`command/undo` with it.

### 3.7 Elevation (D-052)

A command that needs admin rights declares `Traits.Elevated` and does its privileged work only
through `ctx.Effects.Elevated`, whose operations are exactly the elevated helper's fixed catalog
(section 7.7). Commands never send code to the helper. The runner starts the helper (one UAC
prompt) before running, and the helper exits when idle (D-052). Elevated commands always need AI
approval (D-052) and get a shield badge.

The helper limits accidents and logs every operation; it is **not** a boundary against code that
already runs as the same user (UAC isn't one either). The unsigned helper in a
user-writable folder is handled by AQ-56 (accepted as recommended, D-067): at the first elevation,
under the UAC prompt that happens anyway, the helper is installed into an admin-only folder
(`%ProgramFiles%\xTerminal\Elevated\`) and always launched from there. It keeps D-052's idle model
with a short idle timeout (60 s). Status: Decided (D-052); catalog Accepted (AQ-25, D-067).

### 3.8 Approval and confirmation per invoker

The AI column is Decided (D-012, D-038, D-050, D-052); the rest is Accepted (AQ-06, D-067). Every "approve" and "confirm" shows the preview first, at the best fidelity available
(3.5); Destructive uses the strongest available.

| Effective safety | User (typed, palette, keybinding, action, undo, re-run) | AI | RPC client / out-of-process extension / MCP client |
| --- | --- | --- | --- |
| ReadOnly, trusted provenance | run | run if allowed by the policy store (seeded by the "trusted ReadOnly" rule, 8.4), else approve with preview | run with `session.run.readonly` permission, else approve with preview |
| ReadOnly, untrusted provenance | run | **approve**, preview shown | approve, preview shown |
| Modifies, reversible | run (Undo is the net) | **approve**, preview shown | approve, preview shown |
| Modifies, irreversible | run | **approve**, preview shown | approve, preview shown |
| Destructive | **confirm inline with preview** | **always approve** with preview, whatever the settings | always approve with preview |
| Elevated | UAC plus confirm with preview | **always approve** with preview | always approve with preview |
| `Run <program>` without a matching profile pattern | run | approve, Invocation preview (counts as Modifies) | approve, Invocation preview |

- **Nested invocations** (`ctx.Commands.RunAsync`) inherit the **root** invoker, so an AI-started
  script that deletes files still asks.
- **Prompts during an AI run** go to the user, never to the model.
- **Live views** (`Invoker.LiveView`) may run only commands whose effective safety is ReadOnly;
  `Watch #n` is disabled for anything else (6.5, AQ-100).
- **`Clipboard` for non-user invokers:** a command bound with the `Clipboard` special word by any
  invoker other than the user needs approval, and the value is redacted in AI context (D-038's
  prompt-gated clipboard reads, applied to xTerminal's own word).
- **User-only commands** (`UserOnly`, 3.4) run only for the user; the AI, RPC and MCP are
  refused.
- **Session-state commands** (`Navigate`, `Set` with an assignment) from a non-user invoker change the
  Here the user's next line binds to. They need approval and the strip announces the change
  (AQ-57, D-067).
- A setting can make the user confirm every `Modifies` command too.
- Every "always allow" or "trust" choice is written to one policy store (8.4).

### 3.9 Cancellation, progress, errors inside a command

| Concern | Design | Status |
| --- | --- | --- |
| Cancellation | `ct` fires on Stop, Ctrl+C (section 5.5), closing the Console, app exit, or RPC `$/cancelRequest`. Commands pass it to I/O and process calls. Partial items are kept. | Accepted (AQ-04, D-067) |
| Progress | `ctx.Progress.Begin(label, total?)` returns a handle; several handles make several lanes (one per project in a solution build). Updates are coalesced to the frame rate. Also drives taskbar progress. | Accepted (AQ-04, D-067) |
| Expected failures | `throw new CommandException(message, code, hint, suggestions)` → `ErrorItem`, state Failed. Suggestions are commands, shown as actions. Every error code links to its Docs page (D-061). | Accepted (AQ-04, D-067) |
| Common file failures | The effects service and the Files module pass I/O exceptions through `IFileErrorExplainer` (2.5), so every file command explains them the same way: a sharing violation names the locking processes (Restart Manager) with `Stop process ‹name›` (Modifies, confirm) and `Run #n` (retry) actions; read-only attribute → `Run #n ClearReadOnly`; access denied → `Run #n Elevated` only if the command has an Elevated path; reserved names (`CON`, `aux`), trailing dots and too-long paths get a plain explanation. | Accepted (AQ-04, D-067) |
| Per-item failures | Write `ErrorItem`s and continue; final status CompletedWithWarnings or Failed with a count ("3 of 120 files failed"). | Accepted (AQ-04, D-067) |
| Inline prompts | `ctx.User.ConfirmAsync`, `AskAsync(prompt, secret: true)`, `ChooseAsync`, `EditTextAsync` (short text inline; long text opens the Editor through `IEditorService`, 7.7). Secret answers are never stored anywhere. Focus rules in 6.1. | Accepted (AQ-04, D-067) |

### 3.10 Result items, views and actions

**Core item kinds** (in `Extensibility`). Every item serializes to JSON and gives `ToText()` for
copy, AI and RPC.

| Item | Purpose | Default view | Status |
| --- | --- | --- | --- |
| `TextOutput(Lines, Stream, LinkSpans)` | Captured program text and plain text | Text (monospace, line-virtualized) | Accepted (AQ-04, D-067) |
| `MessageItem(Severity, Text)` | Info, success, warning lines | Message line | Accepted (AQ-04, D-067) |
| `ErrorItem(Message, Code?, Location?, Hint?, Suggestions, Details?)` | Structured errors | Error card | Accepted (AQ-04, D-067) |
| Progress (handles) | Determinate or indeterminate | Bar in the header | Decided (D-044) |
| `PlannedChange(Kind, Target, Detail?)` | Preview, approval, undo descriptions | Plan list with inline diffs | Decided (D-050) |
| `CodeItem(Text, Language)`, `DiffDocument` | Highlighted code and diffs | Code, diff (side-by-side or unified) | Decided (D-020) |
| `ImageResult(Bytes, MediaType)` | Images and GIFs (R-013) | Image | Decided (D-021, D-044) |
| `LinkItem(Target, Text)` | URLs, files, locations | Link (Ctrl+click, D-038) | Decided (D-038, D-044) |
| `PropertiesItem(pairs)`, `TreeNode(Key, ParentKey?, Value)` | Key/value; streaming trees | Property card; tree | Accepted (AQ-04, D-067) |
| `SeriesPoint(Series, Time, Value)` | Streaming numeric samples (CPU, memory, network) | Chart (line) | Decided (D-059: System Monitor graphs); shape Accepted (AQ-04, D-067) |

**Domain item types** are plain records registered with metadata:

```csharp
builder.AddItemType<FileEntry>("xt.files.entry", t => t
    .Noun("File")                                  // Last/Selection matching, palette scoping
    .Key(f => f.FullPath)
    .Primary(f => f.Name).Icon(f => f.IsFolder ? Icons.Folder : Icons.ForExtension(f.Extension))
    .Column("Size", f => f.Length, Format.Bytes).Column("Modified", f => f.LastWriteTime)
    .DefaultAction("files.open")
    .Json(FilesJsonContext.Default.FileEntry));
```

**Actions (D-050) are derived, not hand-listed.** The commands offered on an item of type `T`:

1. commands whose subject value type `TryConvertFrom`s a `T` (`FilePath` accepts `FileEntry`,
   `GitChange` and the location of a `Diagnostic`); the type declares this statically as
   `ConvertsFrom<T>`, so items dispatch is checked at registration (4.2);
2. plus commands with `[ActionFor(typeof(T))]`, which can also set the default action and a key.

Ranking: explicit default first, then use frequency, then safety (read-only first; destructive last
and red). Running an action builds a BoundCommand with the subject bound:

- complete → it runs as a new compact block, under the policy in section 3.8;
- incomplete → the input editor is filled with its text in the user's words, caret on the first
  missing argument;
- Alt+Enter on any action puts it in the input editor instead of running it.

Multi-selection offers only commands whose subject is a collection.

The default action of any item with a location (`IHasLocation`: a `Diagnostic`, a test failure's
stack frame, a D-026 link span, a `TextMatch`) opens that file **at the line and column**, in the
built-in Editor or the external command the user chose (Accepted, AQ-86, D-069).

**Block actions are commands too.** Footer actions take a `BlockRef` value (`#12` in the
Console it belongs to) as their subject: `Run #12`, `Copy #12 As Json`, `Save #12`,
`Explain #12`, `Undo #12`, `Collapse #12`, `Share #12`. Hunk staging is `Stage` with a location
(`Stage src\a.cs:3`) over a `DiffHunk` item; the Plan view's "Run it" is `Run #12` without
`Preview`; the approval card's Approve, Edit and Deny are `Approve #15`, `Edit #15` and
`Deny #15` (`Approve` and `Deny` are user-only, 3.4). UI-only ones are `Presentation = Silent`. So "action" has one definition, and every action is reachable from the
palette, keybindings, the AI and RPC (D-016, `panels.md` contract).

Status: Decided (D-050, D-016); visible blocks and `BlockRef` Accepted (AQ-17, D-067); the block
command names Proposed (D-070 spec).

### 3.11 One model for every source

| Source | Produces descriptors by | Runs | Provenance | Status |
| --- | --- | --- | --- | --- |
| Core and UI commands (`Navigate`, `Undo`, `Help`, `Create console`, `Show settings`) | Attributes | In-process (UI commands only when a UI exists) | Core | Decided (D-016) |
| Built-in modules (Files, Git, DotNet, library) | Attributes | In-process, default load context | BuiltIn | Decided (D-032) |
| Native wrappers | Attributes (they are modules or plugins) | In-process code driving a tool through `IProcessRunner` | BuiltIn / Plugin | Decided (D-046) |
| Plugins | Attributes | In-process, one load context each | Plugin | Decided (D-032) |
| Script commands | Attributes, after xTerminal compiles the file; one word (`Create command Tidy`), and on an existing word the scaffold asks for a required kind word | In-process, collectible load context | Script / AiScript | Decided (D-047); mechanism Accepted (AQ-35, D-067) |
| Out-of-process extensions | JSON in `registry/registerCommands`; on a shared command word they must declare a required kind word | Extension process; items come back as JSON | Extension | Decided (D-030) |
| Spellings (Vocabulary), library templates, keybindings | Data mapping to existing ids | n/a | Same as the target | Decided (D-018, D-049, D-072) |
| MCP tools | Discovered from configured servers; registered as descriptors `mcp.<server>.<tool>` with `Typable = false` | Through the normal runner, policy, history and Activity; offered to the AI only (their names don't follow D-045) | Extension | Accepted (AQ-33, D-067) |

How each feature works from serializable data alone. Out-of-process support is staged through
`xtp/1` capability flags (AQ-58): the **v1** column is what the first protocol version carries;
the rest arrives as later capabilities without breaking v1 peers.

| Feature | In-process | Out-of-process v1 | Out-of-process later |
| --- | --- | --- | --- |
| Parsing, binding | Descriptor + value types | Same descriptor; parameters typed as text, number, bool or choice, validated by the host | Extension-defined value types via `valueType/validate` |
| Completion | `IValueType<T>.CompleteAsync` | Static choices in the descriptor | `completion/provide` |
| Safety | Descriptor + classifier | Descriptor + provenance floor (an extension's own "read-only" claim never makes it auto-run on its own) | Same |
| Preview | Effects or `IPreviewable` | Host-built Invocation level | `command/preview` |
| Undo | `IUndoAction` | Never reversible | Opaque `undoToken` + `command/undo` |
| Items and views | Records + registered views | Core item kinds only | Custom item types with declarative view descriptors |
| Actions | Subject value-type conversion | On core item kinds only | Item schemas declare value-type conversions |

---

## 4. The command language

Design rule, from the AppleScript and Ubiquity lessons (prior-art.md §4): **strict grammar,
forgiving front end.** The grammar is small and exact. Completion, the interpretation strip,
candidate ranking, other spellings and the AI absorb the fuzziness. Nothing runs on a guess.

**One word, then arguments (D-070).** A line is one **command word**, normally a verb, followed
by its arguments: `Copy src ToHere`, `Delete bin`, `Find "TODO"`, `Commit "Fix login"`,
`Undo #12`. The kind of thing comes from the typed arguments. When the arguments can't tell
kinds apart, a **kind word** comes first: `Delete branch feature`, `Show history`. The words are
labels in the **Vocabulary** (D-072, 4.5); a command itself is identified by its id
(`files.delete`), and saved things store ids (4.10).

Status: the principles are Decided (D-070, D-072). Everything in 4.1 to 4.10 that D-070 changes
is **Proposed (D-070 spec)**. Where it overrides an earlier Accepted answer, the conflict is
listed in 13.10 (C1 to C13). Rules the spec leaves alone keep their status.

### 4.1 Grammar (EBNF sketch)

Three rules:

1. **A line is `Word args...`.** The first token is a command word: one word, normally a verb.
2. **A kind word, if any, comes directly after the command word.** It belongs to a closed set
   declared per command word (`Delete branch feature`, `Show history`). It's an argument, and
   completion offers it.
3. **Otherwise the arguments decide.** Each value type's `Parse` decides whether it accepts a
   token. **Shapes** (4.2) only break ties between plain readings of the same command word. If
   two readings still fit, the chooser opens. Nothing is guessed (AQ-08).

```ebnf
line          = ai_request | invocation | unparsed ;       (* one command per line, D-047 *)
ai_request    = "?" , { any } ;                            (* the only AI trigger, D-063 *)
invocation    = command_word , [ kind_word ] , { argument } ;
command_word  = word ;           (* Vocabulary lookup: user word, default word or word spelling *)
kind_word     = word ;           (* only from the closed kind set of that command word *)
argument      = role_word , value                          (* To C:\Backups   From Clipboard *)
              | fused_role                                 (* ToHere  FromClipboard  IntoDesktop *)
              | option_word , [ value ]                    (* Overwrite   Depth 3   Version 4.0.1 *)
              | keyword                                    (* per command: Up  Back  All  Failed  Changed *)
              | value ;                                    (* positional *)
role_word     = "To" | "Into" | "From" | "In" | "At" | "With" | "Using" | "As" ;   (* defaults; renamable, 4.5 *)
special_word  = "Here" | "Last" | "Selection" | "Clipboard" | "Home" | "Desktop" | "Downloads" ;
fused_role    = role_word , special_word ;                 (* written without a space *)
value         = special_word | block_ref | assignment | quoted | location | path_like | pattern
              | number , [ unit ] | url | word ;
block_ref     = [ console_name ] , "#" , digits , [ "-#" , digits ] ;   (* #12, Logs#12, #12-#15 *)
location      = path_like , ":" , digits ;                 (* src\a.cs:3 *)
assignment    = name , "=" , [ any ] ;                     (* NAME=value, unquoted *)
quoted        = '"' , { any - '"' | '""' } , '"' ;         (* may span lines; "" is a literal quote *)
path_like     = token containing \ / : or starting with . or ~ ;   (* a dot alone never makes a token path-like *)
pattern       = token containing * or ? ;                  (* only for PathPattern parameters *)
program_form  = "Run" , [ "program" ] , ( word | executable_path ) , raw_tail , [ "InSeparateWindow" ] ;
raw_tail      = the rest of the line as raw text, split by CommandLineToArgvW rules ;
unparsed      = anything with no runnable candidate → chooser from the search index ;
```

| Rule | Detail | Status |
| --- | --- | --- |
| Case | Words match case-insensitively. **Display casing:** the command word is capitalised, kind words are lowercase, and options, roles, special words and keywords are PascalCase: `Delete branch feature`, `Copy src ToHere`, `List src Tree`. | Accepted (AQ-07, D-067); display casing Proposed (D-070 spec) |
| Command word | The first token, looked up in the Vocabulary snapshot (4.5): the user's word, the default word or a word spelling. One word; multi-word names only as recorded exceptions, and there are none today (9.6). A token that is a command word is always the command, never a folder of the same name: `build` runs `Build`, the strip shows `Navigate build` as the runner-up, and `.\build` reaches the folder (C10). | Decided (D-070); details Proposed (D-070 spec) |
| Kind words | See the kind-word table below. | Decided (D-070); details Proposed (D-070 spec) |
| Number | Kind words are declared in their natural number (`Show branches`, `Delete branch`). The other number is accepted as a kind spelling unless it's itself a kind of the same command word. This replaces plural folding of nouns; AQ-81's collisions are gone with the nouns (D-070). | Proposed (D-070 spec) |
| Role words | A closed, language-level set following Ubiquity's semantic roles: goal (`To`, `Into`), source (`From`), position (`In`, `At`), instrument (`With`, `Using`), alias/format (`As`). Command authors pick roles; they never invent marker words (AppleScript's terminology lesson). Role words can't be option names. `For` is a valued option, not a role (`Show commands For file`). Users may rename role words in the Vocabulary (4.5); the set stays closed. | Accepted (AQ-07, D-067); renaming Proposed (D-070 spec) |
| Fused roles | A token that is exactly role word + special word is split: `ToHere` = `To Here`. Only the fixed special-word list fuses, so `Tomato` never splits. Displayed fused, as in the owner's `Copy src ToHere`. | Accepted (AQ-07, D-067) |
| Option words | Bare whole words (`Overwrite`, `IncludeHidden`, `Permanently`). Valued options take the next value: `Depth 3`. No dashes, no single letters (D-045). An option can't equal a kind word of its command word or a special word (XT0104). `Test`'s options are `Matching` (the same word as `Find`'s) and the keywords `Failed` and `Changed`; `Last` stays a special word only (C12). | Decided (D-045); valued form Accepted (AQ-07, D-067); new rules Proposed (D-070 spec) |
| Keywords | Per-command closed words that beat values (`Navigate Up`, `Stop All`, `Discard All`, `Test Failed`). A command may declare two words for one keyword: `Import environment VisualStudio` also accepts `Developer`. Special words and keywords can't be renamed for now (4.5). | Accepted (AQ-07, D-067); two-word keywords Proposed (D-070 spec) |
| Quoting | Double quotes only; `""` inside is a literal quote. No backslash escapes, so Windows paths stay literal. **A quoted token is always a literal value**, never a keyword or kind word, and it is offered to every value reading, not only `Text`. | Accepted (AQ-07, D-067) |
| Keyword beats value | A bare word matching a kind word, keyword, option or role of the command word is that word. To pass it as a value, quote it or give a path form: `Navigate "Up"`, `Navigate .\Up`, `Delete ".\branch"`. | Accepted (AQ-07, D-067); kind words added, Proposed (D-070 spec) |
| Token rules | A dot never makes a token path-like on its own: `Microsoft.Extensions.Logging` and `dotnet.defaultConfiguration` are words. `Branch` accepts `/` (`Switch feature/login`, `Delete branch release/1.2`). `PackageId` and `SettingKey` accept dots. `FilePath`, `FolderPath` and `FileOrFolder` accept quoted tokens (`Delete "My Folder"`). | Proposed (D-070 spec) |
| Globbing, variables | No implicit globbing: `*.cs` is a `PathPattern` only for parameters that accept patterns. No environment-variable expansion except inside `Run` arguments; expansion in path values follows AQ-61 (accepted, D-067; 3.3). Special words cover the common cases. | Accepted (AQ-07, D-067) |
| `Run` arguments | Everything after the program token is raw text, split with the Windows argv rules (`CommandLineToArgvW`) into `ArgumentList`, because that is how the target program reads it, so pasted `git commit -m "fix \"x\""` and `dotnet test --filter "Name~A\|B"` behave as they do elsewhere. The strip shows the resulting argv as one chip per argument before anything runs. Single quotes are not quotes on Windows; when the tail contains them, the strip warns. **Shell operators** that stand alone and are unquoted (`&&`, `\|\|`, `\|`, `>`, `>>`, `<`, `2>&1`, `&`, a lone `;`) are flagged: the strip explains that xTerminal runs one command per line and Enter opens the chooser with translations instead of passing them as arguments; characters inside a larger token (`-clp:NoSummary;ForceNoAlign`) and quoted operators pass through unchanged. `%VAR%` expansion shows on the argv chips (D-065 merit note: `%VAR%` is how Windows tools and their docs spell variables, and the expansion is always visible); a `$env:NAME` or leading `~` that will pass through literally gets a strip warning (a bare `$NAME` is a legitimate argument for many programs and passes without a warning). | Accepted (AQ-07, D-067); operators Accepted (AQ-78, D-069); `$env:` warning Accepted (AQ-61, D-067) |
| Sequencing, pipes | None. No `;`, `&&` or `\|`; `\|` stays reserved (D-047, N-07). A line that contains them anyway gets a diagnostic, never silent argv (AQ-78). `set NAME=value` parses natively as `Set`; `export NAME=value` and `$env:NAME="value"` are ordinary teaching spellings of `Set` (4.5, C7), so there is no special translation rule. | Decided (D-047); pipes Accepted (AQ-11, D-067); operator lines Accepted (AQ-78, D-069); `export`/`$env:` as spellings Proposed (D-070 spec) |
| Abbreviations | Prefixes and fuzzy matches feed completion only. Running needs whole words or a spelling in the Vocabulary. | Accepted (AQ-08, D-067) |

**Kind words.** Status: Decided (D-070); details Proposed (D-070 spec).

| Rule | Detail |
| --- | --- |
| What a kind word is | The kind of thing a command acts on, as one plain English word: `branch`, `alias`, `history`, `checkpoint`. It's an argument, not part of the name (D-070). |
| Closed per command word | The set is the union of the kinds declared by that word's commands, and completion lists it with summaries. **Plugins may not add kinds to a built-in word if one of its plain readings takes a bare word that has no existence check** (4.2): `Find`, `Add`, `Commit`, `Stash`, `Help`, `Watch`. There, a new kind would silently change what a default-word line does (`Find cache`). The built-in kind sets of those words **freeze at the first release**. On every other word, a plugin kind that matches something that exists opens the chooser (collision rule below), so it can't change a line's meaning silently. |
| Position | Only directly after the command word. A word later in the line is never read as a kind. |
| Required or optional | **Required** when the subject can't be told apart from a sibling's by shape (a branch name and a folder name are both bare words), or when the bare verb wouldn't say what it acts on (`Refresh environment`, `Gather panels`). It's also required **for safety** on `Stop process`, which kills a process outside xTerminal. **Optional** only where it forces one side of a recorded tie: `Run program`, `Run project`. |
| Default word | The subject item type's noun (`.Noun("Branch")`, 3.10) where there is one. Kinds with no item type (`updates`, `panels`, `usage`) declare their own. |
| Collision with an existing thing | If a plain reading would also bind that token to something that exists, or whose existence is **unknown** (4.2), Enter opens the **chooser** (AQ-08). Kind words are picked to make this rare (9.6). |
| Kind hint | If the plain reading fails and a kinded sibling would bind, the diagnostic suggests the kinded line without running it: `Delete feature` → "No file or folder `feature` here. Did you mean `Delete branch feature`?" |
| Cross-word hints | The same mechanism across words, fired from the token's shape before any network lookup. A path-like token, an extension, or something that exists in Here triggers it: `Remove notes.txt` → "to delete a file: `Delete notes.txt`"; `Add src\a.cs` → "to stage a change: `Stage src\a.cs`"; `Restore a.cs` → "`Discard a.cs`"; `Run` on a test project → "`Test`"; `View src` → "`List src`"; `Cancel` with nothing in progress → "to stop a running command: `Stop #n`"; bare `Update` → "`Update All` for packages; `Show updates` for xTerminal". |

**Special words** (resolved at bind time, section 5.3):

| Word | Meaning |
| --- | --- |
| `Here` | The session's current folder |
| `Last` | The items of the most recent block in this session whose state counts as **completed** (5.2) and that produced items. Live-view refreshes never count. Bound to that block's id, so later blocks can't change it. The strip names it: "Last = #12, 34 files". |
| `Selection` | The selected items in the last-focused result view: a block in this Console or a live panel (Files, Git) bound to it |
| `Clipboard` | Typed items if the clipboard holds xTerminal's private format (6.1), else its file list, else its text. Approval needed for non-user invokers (3.8). |
| `Home`, `Desktop`, `Downloads` | Known folders via `IKnownFolders` |

### 4.2 Shapes, dispatch and binding

`Parse` on each value type decides whether a token is accepted. A **shape** is the class of tokens
a value type accepts, and it is consulted only to keep the plain readings of one command word
apart (XT0103). Status: Proposed (D-070 spec).

| Shape | Tokens | Value types |
| --- | --- | --- |
| None | no positional argument | readings whose subject defaults (`Build` → Here's project) |
| BlockRef | `#n`, `Name#n`, `#n-#m` **only**; never `Last` or `Selection` | `BlockRef`, ranges |
| Assignment | unquoted `NAME=value` | `EnvAssignment` |
| Location | `path:line` | `FileLocation` |
| Path | Path-like tokens, bare words, and patterns containing `*` or `?`. Quoted tokens are accepted by `FilePath`, `FolderPath`, `FileOrFolder`, `ProjectPath` and executable paths. **`PathPattern` declines them.** | `FilePath`, `FolderPath`, `FileOrFolder`, `PathPattern`, `ProjectPath`, executable paths |
| Number | digits with an optional unit | `Number`, `Size`, `Duration` |
| Url | scheme `://` | `Url` |
| Text | quoted tokens (and bare words where Text is the only reading) | `Text`, `Secret`, `SearchText` |
| Items | `Last`, `Selection`, `Clipboard` | types that declare `ConvertsFrom<TItem>` (static, 3.10) |
| CommandLine | a token that is a command word, plus the rest of the line | `CommandRef`, `CommandLine` |
| Word | bare words; dots allowed; `/` allowed for `Branch` | `Branch`, `PackageId`, `SettingKey`, `ConsoleName`, program name |

**Dispatch rules (XT0103):**

- **Distinct signatures.** Plain readings of one command word need pairwise distinct signatures:
  the shapes of their positional arguments in order, with the required count. `Compare` has `()`
  and `(Path)` for git, `(Path, Path)` for files and `(BlockRef, BlockRef)` for runs. A reading
  that is only missing required arguments isn't runnable.
- **Overlapping shapes are refused except as a recorded tie.** Word, Path and Text overlap on bare
  words. There is **one** recorded tie, `Run app`: a folder `app` holds a project, and `app` is a
  program on PATH. Each side can be forced: `Run project app` (or `Run .\app`) and
  `Run program app`. Every recorded tie must have a forcing form for each side.
- **No tie in `Find`.** `Find`'s name reading takes a `PathPattern`, so a bare word or a pattern
  means names. `PathPattern` declines quoted tokens and `SearchText` takes quoted tokens only, so
  a quoted token means contents: `Find "TODO"` has exactly one reading, and `Find "*.cs"`
  searches contents for the literal text `*.cs`.
- **No tie in `Watch`.** Keyword beats value: a token that is a command word starts the
  CommandLine reading (`Watch Test`). A path form forces the project reading (`Watch .\Test`).
- **Items dispatch is static.** Value types declare `ConvertsFrom<TItem>`. For each registered
  item type, at most one plain reading per command word may accept it. `Explain` has a single
  reading whose subject accepts BlockRef, items and paths, so `Explain Last` can't tie.
- **`Copy Last` can't silently copy files.** The destination of `Copy` and `Move` is
  **required**: a second bare positional, or `To`/`ToHere`. So `Copy Last` isn't runnable, and
  the hint offers `Copy Last ToHere` or `Copy #n` (the block).
- **No duplicate (word, kind) pair.**

**Existence.** Path: the stat cache, kept warm by the change feed (M11). Branch: the git module's
cached ref list. PackageId: the project's cached references. ConsoleName: the live registry.
Text never "exists". All lookups are synchronous reads of caches, so `Parse` stays under 2 ms.
**Unknown** (cold cache, slow or network drive) counts as a possible collision: Enter opens the
chooser, which fills in as checks complete. **Enter never waits and never guesses.** Existence
is consulted only for collisions and the `Run` tie, never for a single-reading command:
`Delete \\server\share\x` runs its one reading and validates at run time.

**Three kinds of dispatch, kept apart:**

1. **Command-word dispatch** (this section): kind word or shapes → id, at parse and bind time,
   shown in the strip.
2. **Provider dispatch** (3.1, D-049): the tool behind one task command, chosen by what is in
   Here. It covers `Build`, `Test`, `Run` (project), `Watch` (project), `Clean`, `Publish`,
   `Restore`, `Create project` and the package commands `Add`, `Remove`, `Update`,
   `Find package` and `Show packages`. An npm plugin adds a provider, not a kind word.
3. **`Run` readings:** with no argument or a project path it runs the project; with a word or an
   executable path (`.exe`, `.cmd`, `.bat`, `.ps1` per profile) it runs a program; with `#n` it
   replays block n's frozen binding (AQ-84a), stopping the block first if it's still running, and
   the strip says "stops #14, then runs it again" (AQ-99). `Run program x` and `Run project x`
   force a reading.

**Binding order within one candidate.** Status: Accepted (AQ-07, D-067).

1. Role-marked values fill the parameter with that role.
2. Option words and keywords fill options.
3. Remaining values fill positional arguments in order, by type.
4. Defaults apply (`Configuration` from the `dotnet.defaultConfiguration` setting, 3.3).
5. Special words are resolved by the target parameter's value type.
6. Validation runs; diagnostics attach to token spans.

**Missing required argument:** nothing is guessed.
- The strip shows a placeholder chip: `Copy src To ‹Destination›`.
- If the last-focused result view has a compatible selection, the strip shows
  `Targets = Selection (D:\x)` as a **visible** proposed binding, which Enter accepts.
- Otherwise Enter opens completion for that argument.

### 4.3 Resolution: sources, precedence and the Enter rule

```mermaid
flowchart LR
    T["Text + caret + ParseContext<br/>(session, registry and Vocabulary snapshots)"] --> Q{"Starts with ?"}
    Q -->|yes| AIQ["AI harness: fuzzy command (D-063)<br/>fills the input, never runs"]
    Q -->|no| L["Tokenizer<br/>(quotes, fused words, paths)"]
    L --> S1["1. Commands (command word +<br/>kind word, or plain readings by shape)"]
    L --> S2["2. The user's spellings"]
    L --> S3["3. Plugin and data-pack spellings,<br/>then built-in teaching packs"]
    L --> S4["4. Existing path (item default action;<br/>never for a command word)"]
    L --> S5["5. Program on PATH<br/>(Run program)"]
    L --> S6["6. Fuzzy matches and<br/>index search"]
    S1 & S2 & S3 & S4 & S5 & S6 --> B["Bind each candidate"]
    B --> R["Rank: source precedence,<br/>then score within a source"]
    R --> STRIP["Interpretation strip:<br/>top candidate + runner-up"]
    R --> D{"Top candidate runnable,<br/>unique among its readings,<br/>not fuzzy, collision-free?"}
    D -->|yes| RUN["Enter runs it"]
    D -->|no| CH["Enter opens the chooser"]
```

```csharp
public interface ICommandLanguage
{
    ParseResult Parse(string text, ParseContext ctx);                        // synchronous, < 2 ms
    BindResult Bind(ParseCandidate candidate, ParseContext ctx);            // → BoundCommand or diagnostics
    ValueTask<CompletionList> CompleteAsync(string text, int caret, ParseContext ctx, CancellationToken ct);
    string ToCanonicalText(CommandForm form, ParseContext ctx);             // user's words; round-trips (4.10)
}
```

How a line resolves. Status: Proposed (D-070 spec).

1. Look the head token up in the Vocabulary snapshot (4.5). The result is a set of ids, or a
   spelling expansion.
2. If the next token is an unquoted kind word of that set, keep the commands with that kind.
   Also keep the plain readings if the token binds to something that exists, or whose existence
   is unknown (a collision).
3. Otherwise keep the plain readings, bind each, and break ties by shape (4.2).
4. Enter runs only a candidate that is **runnable**, **unique within its source** (two runnable
   readings of one word are not unique), **not fuzzy** and **collision-free**. Otherwise the
   chooser opens, listing each reading in its explicit form, with bound values, safety and
   preview.

| Rule | Detail | Status |
| --- | --- | --- |
| Source precedence | Commands (core and built-in before plugins and scripts) > the user's spellings > plugin and data-pack spellings > built-in teaching packs (D-064, D-072) > existing path > program on PATH > fuzzy matches. Precedence applies among **valid** candidates: if the command reading fails to bind (`find /i "x" a.txt`), the valid program reading becomes the top candidate and the strip says why. A token that is a command word never falls through to "existing path" (C10). AQ-10's exception for a user alias that shadows a command is dropped: a user spelling can never equal a command word (C2). | Decided (D-064, D-072) for the spelling order; Accepted (AQ-08, D-067); shadow exception removed, Proposed (D-070 spec, C2) |
| Enter runs | Only when the top candidate is **runnable** (all required arguments bound, sync validation passed), **unique** within its source and among the command word's readings, **not a fuzzy correction**, and there is **no collision**: a special word, keyword or kind word that also names something that exists, or whose existence is unknown (`Navigate Up` while a folder `Up` exists; `Delete branch` while a folder `branch` exists). | Accepted (AQ-08, D-067); readings and unknown existence Proposed (D-070 spec) |
| Otherwise | Enter opens the **chooser**: ranked candidates, each in its explicit form with bound values, safety badge and preview button. Up/Down, Enter to run, Tab to copy into the input. A "Remember this choice" toggle writes a spelling for heads that **aren't** command words (typos, unknown words). For a tie between readings of one command word it isn't offered; the chooser teaches the explicit form instead (C11). A line with shell operators also lands here, with translations, never as argv (AQ-78). | Accepted (AQ-08, D-067); remember limited, Proposed (D-070 spec, C11); operator lines Accepted (AQ-78, D-069) |
| Nothing runnable | Enter opens the chooser filled from the **search index** by keyword (commands, spellings, library, docs; D-061), with the search-only words of 9.6 used as synonyms, so `diff` finds `Compare`. No model is involved. An empty result names `Show commands` and F1. The hint always says "start the line with `?` to ask the assistant": documentation, not a trigger (D-063). | Decided (D-063) for the `?` hint; chooser Accepted (AQ-13, D-067) |
| Hints | Kind hints and cross-word hints (4.1) appear in the strip and as diagnostics; they suggest a line and never run it. | Proposed (D-070 spec) |
| `?` lines | Never parsed as commands. The rest of the line goes to the AI harness, which puts a proposed command into the input line with a one-line explanation; the user presses Enter (D-063). | Decided (D-063) |
| Runner-up | The strip always shows the runner-up from another source (`Run git status` under `git status → Status`; `Navigate build` under `build`); Alt+Down then Enter selects it, so Down stays history (4.9). | Accepted (AQ-08, D-067); key Accepted (AQ-82, D-069) |
| `Run` readings | Replace the old `Run` collision rule: project, program or block replay by shape, with `Run program` and `Run project` forcing a side of the one recorded tie (4.2). | Proposed (D-070 spec) |
| Bare program | `npm install` (not a command word, no spelling) resolves through source 5 and shows `npm install → Run npm install`. | Accepted (AQ-08, D-067) |
| Bare path | `..` or `C:\src` navigates; `notes.md` opens. This reuses the item type's default action rather than adding a rule. A token that is a command word is never a bare path (C10). | Accepted (AQ-08, D-067); command-word exception Proposed (D-070 spec, C10) |
| Short forms (D-053) | Replaced by plain readings (C6). AQ-09's guarantee carries over: built-in plain readings are a stable contract, plugins can't add a plain reading to a built-in word, and plugins can't add kinds to built-in words whose plain readings take unchecked bare words (4.1). Stored things hold ids (4.10), so they never change meaning when plugins arrive. | Decided (D-053, superseded in part by D-070); Proposed (D-070 spec, C6) |
| Non-user invokers | AI: a tie comes back as a **tool error listing the explicit forms**, after the harness has waited (with a timeout) for unknown existence (8.3). RPC and keybindings: refused with the same list. | Proposed (D-070 spec) |

### 4.4 Worked examples

Status: illustrates 4.1 to 4.3; Proposed (D-070 spec), on the Accepted rules of AQ-07 and AQ-08.

| Input | Resolution | Outcome |
| --- | --- | --- |
| `Copy src ToHere` | `files.copy`; `src` is a Path | Runs; Here is frozen at bind |
| `Copy a.txt b.txt` | Second positional is the destination | Copies a.txt to b.txt |
| `Copy Last` | Destination missing | Not runnable; hint `Copy Last ToHere`, or `Copy #n` for the block |
| `Navigate Up` | `Up` is a Navigate keyword | Runs. If `.\Up` exists, the chooser opens (collision); `Navigate "Up"` reaches the folder. |
| `Navigate src` | Value relative to Here | Runs if it exists; otherwise an inline diagnostic with fuzzy folder suggestions |
| `Delete bin` | Path | Runs (Recycle Bin, undoable) |
| `Delete bin Permanently` | Destructive option | Inline confirm with preview |
| `Delete branch feature` | Kind word | Runs `git.delete-branch` |
| `Delete feature` (no such file; a branch exists) | Plain reading fails | Kind hint `Delete branch feature`; nothing runs |
| `Delete branch` while a folder `branch` exists | Kind word collides with a value | Chooser |
| `build` typed in a repository with a `build` folder | Command word wins (C10) | Runs `Build`; strip runner-up `Navigate build` |
| `List` / `List src Tree IncludeHidden` | Folder listing | Runs |
| `View notes.txt` / `View src` | File content / cross-word hint | Runs / "src is a folder: `List src`" |
| `Find README` / `Find *.cs` / `Find "TODO" In src Matching *.cs` | Names / names / contents | Runs; an empty name search offers `Find "README"` |
| `Find package Serilog` | Kind word; provider by Here | Package search |
| `Show history` / `Show` | Kind / no plain reading | Runs / chooser listing every `Show` kind |
| `Show changes` | No such kind; spelling `Show changes → Status` | Runs `Status` with the arrow |
| `Status` | git status of Here's repository | Runs; outside a repository it says so |
| `Commit "Fix login"` | Message | Runs (staged changes only, 7.8) |
| `Switch feature/login` / `Switch mode HUD` | Branch / kind | Runs |
| `Stage src\a.cs:3` | Location | Stages the change containing line 3 |
| `Build` / `Test Matching Login` / `Test Failed` / `Run` | Here's project (provider) | Runs |
| `Run npm install` / `Run .\build.cmd` | Program word / executable path | Runs, captured (section 7) |
| `npm install` | Program on PATH | `npm install → Run npm install`, captured |
| `Run app` (folder `app` with a project, and `app.exe` on PATH) | Recorded tie | Chooser: `Run project app`, `Run program app` |
| `Run #14` (still running) | BlockRef | Stops #14, then replays its binding |
| `Watch Test` / `Watch .\Test` / `Watch #12` | CommandLine / project / live panel | Runs |
| `Undo #12` | BlockRef | Runs after showing the target (AQ-83) |
| `Set NAME=value` / `Set dotnet.defaultConfiguration Release` | Assignment / setting key | Environment overlay / setting |
| `git status` | Teaching spelling | `git status → Status`; runner-up `Run git status` |
| `git status -sb` | Spelling pattern doesn't consume `-sb` | Falls back to `Run git status -sb`; block notes "No descriptive form for `-sb`; ran git directly." |
| `git rebase -i main` | No spelling | `Run git rebase -i main`, captured; `GIT_SEQUENCE_EDITOR` opens the todo file in the Editor (D-059) |
| `cd ..` | Teaching spelling | `cd .. → Navigate Up` |
| `rm -rf build` | Teaching spelling | `rm -rf build → Delete build` (Recycle Bin, never `Permanently`) |
| `Copy src ToHere Preview` | Universal option | Preview only; nothing changes |
| `Help` / `Help Delete branch` | No argument / `CommandRef` with kind | Welcome page and hints / help page |
| `how do I undo my last commit` | No runnable candidate | Enter opens the chooser from the search index (`Undo`, docs on commits); the hint mentions `?` |
| `? delete the bin folders` | AI request (D-063) | The input gets `Delete **\bin Preview` (section 8.5); nothing runs until Enter |

### 4.5 Vocabulary and other spellings (D-072, D-064)

Every command has a fixed id. The words people type are labels for those ids, kept in **one
Vocabulary table** that the user can edit (D-072). Aliases are no longer a separate system: every
alias is an entry in a row's **other spellings** column. Teaching packs, pack switches, the `→`
arrow and "until learned" are kept (D-049, D-064). The full design is in
`proposals/vocabulary.md`, which replaces `proposals/aliases.md`. Status: Decided (D-072:
principle); the design below is Proposed (D-070 spec).

| Row type | Key (fixed) | Default word | User's word | Other spellings | Arrow |
| --- | --- | --- | --- | --- | --- |
| Command | id, e.g. `git.delete-branch` | `Delete` (+ kind `branch`) | optional | patterns (`git branch -d {Branch}`), optionally with fixed `args` | Always, Until learned, Never, Inherit |
| Word spelling | head token → **command word** (all its readings) | n/a | n/a | `Erase` → `Delete` | Inherit or per row |
| Kind | `kind:branch` | `branch` | optional | single words (the other number is automatic) | n/a |
| Option | `option:Overwrite` | `Overwrite` | optional | single words | n/a |
| Role | `role:To` | `To` | optional (fused forms follow) | none | n/a |

- **Kind, option and role ids are their default words.** Renaming one renames it in every command
  that uses it. Special words and command keywords can't be renamed for now.
- **`Rename command <word> [kind] <new>`** stores a user word per id. With a kind
  (`Rename command Delete branch Prune`) it renames that one id; with a bare word that has several
  readings (`Rename command Delete Trash`) it renames every id under that word together, and the
  preview lists them. A rename that would make two readings tie is refused with the reason
  (`Delete` → `Remove` is refused while `Remove` is the package word).
- **Layers:** built-in defaults (generated from descriptors at load; teaching and synonym packs
  in `app\defaults\vocabulary\*.jsonc`, replaced on upgrade); plugin and data-pack vocabularies,
  which set default words for **their own ids only** and may add spelling packs for any id; and
  the user's overrides in `data\vocabulary.json`, which replaces `data\aliases.json`. The user's
  word is shown when set, and the **default word is always accepted** as well. Spellings: user >
  plugin and data packs > built-in packs. Arrows: row > pack > global.
- **Clashes between sources:** built-in default words always win. If an update adds a built-in
  word equal to a user word, a user spelling or a plugin word, the other row is **flagged**: it
  gets a notice and stays reachable by id, palette and chooser until the user renames it. Two
  plugins declaring the same word or kind both stay typable and the chooser opens; nothing is
  resolved by load order.
- **One immutable snapshot** (`IVocabulary`) is rebuilt on any change (load, plugin load,
  settings edit, import) and swapped atomically. Lines in default words always resolve to the
  same ids, whatever the user has renamed.

```jsonc
// data\vocabulary.json: the user's layer, overrides only (JSON with comments, D-019)
{
  "version": 1,
  "commands": {
    "git.status":    { "name": "Changes", "spellings": [ { "match": "gs", "arrow": "never" } ] },
    "project.build": { "spellings": [ { "match": "rel", "args": { "Configuration": "Release" } } ] }
  },
  "words":   { "Trash": "Delete" },
  "kinds":   { "branch": { "name": "line" } },
  "options": { "Overwrite": { "name": "Replace" } },
  "packs":   { "teaching.unix": { "enabled": false }, "teaching.git": { "arrow": "until-learned" } }
}
```

```jsonc
// app\defaults\vocabulary\teaching.git.jsonc: a built-in pack
{ "pack": "teaching.git", "title": "git spellings", "arrow": "always",
  "spellings": [
    { "match": "git status",              "id": "git.status" },
    { "match": "git commit -m {Message}", "id": "git.commit" },
    { "match": "git branch -d {Branch}",  "id": "git.delete-branch" },
    { "match": "ls|dir|gci",              "id": "files.list", "flags": { "-a|-Force": "IncludeHidden" } },
    { "match": "sudo", "teach": "xTerminal asks for admin rights itself when a command needs them." }
  ] }
```

| Rule | Status |
| --- | --- |
| A spelling expands to **one** command line; it never expands to another spelling (no chains) and never bypasses parsing, binding, preview or approval. | Decided (D-064, D-072) |
| **A single-token spelling never equals a command word** (default or user, case-insensitive). Multi-token patterns whose head is a command word (`find . -name`, `export NAME=value`, `Show changes`, `Open settings`) are allowed; they apply only when the command reading fails, so they can never change what a valid default-word line does. This drops AQ-10's shadowing (C2). | Proposed (D-070 spec, C2) |
| Patterns match whole tokens; `{Name}` captures one value; `flags` maps known flags to option words. Tokens after the matched part are appended to the expansion (`cd src` → `Navigate src`), or placed with `{1}`, `{*}`. | Accepted (AQ-10, D-067) |
| **Leftover tokens are never guessed or dropped.** If the expansion plus the appended tokens doesn't bind (`git status -sb`), the spelling candidate is invalid and the program reading (`Run git status -sb`) becomes the top candidate by the normal precedence rule (4.3); the block names the nearest descriptive command. | Accepted (AQ-10, D-067) |
| The block header shows `typed → Canonical` (the arrow), rendered in the user's words. It is configurable per row, per pack and globally; built-in packs and the user's spellings default to showing it. A spelling that targets a non-ReadOnly command can set its arrow to `never` only when the user typed it in Settings or with `Create alias`; imported, pack and plugin spellings keep the arrow. | Decided (D-049, D-064, D-072); `never` limit Proposed (D-070 spec) |
| An optional `until learned` mode (stop showing the arrow once the descriptive form has been typed 5 times) | Accepted (AQ-10, D-067) |
| Teaching never rewrites text under the user's fingers; ghost text may suggest the descriptive form. | Accepted (AQ-10, D-067) |
| Spellings reference ids, so renames don't break them; spellings with fixed arguments (the old `line` aliases) are stored as unbound id forms (4.10). F1 on a spelling opens its target's docs (10.10). | Accepted (AQ-03, AQ-10, D-067); id forms Proposed (D-070 spec, C3) |
| **Validation** on save, import, plugin load and upgrade (XT0108): a command word plus kind word, or one plain shape, reaches at most one id; renames may not create a word that has kind words **and** a plain reading taking Path, Word or Text (renaming `files.list` to `Show` would make `Show tests` collide with `tests` folders); every default-word line still resolves to the same id as with no user layer; kind, option and role words don't collide; word spellings aren't common program names (`go`, `make`, `diff`, `sort`); reserved tokens (`?`, `#…`, `→`, `->`, special words, numbers, path-like tokens, quotes, spaces, `=`) are refused. | Proposed (D-070 spec) |
| **Safety.** Renaming never changes behaviour or safety: the policy store, the D-038 allowlist and approval rules are keyed by id (8.4). Approval cards, Destructive confirmations and the strip show the **default** command word, kind word and safety-raising options beside the user's whenever they differ (4.8). **No spelling in any layer may set `args` or `flags` that raise safety to Destructive** (AQ-80b, now every layer). An import preview lists every changed word, and separately asks to confirm spellings that override an existing one or target a Modifies-or-worse command. Vocabulary commands are user-only (3.4), so the AI can't rename commands or create aliases. | Decided (D-072: renaming never changes behaviour or safety); details Proposed (D-070 spec) |
| Managed with `Create alias gs Status`, `Delete alias gs`, `Show aliases`, `Rename command`, `Export vocabulary`, `Import vocabulary`, the "Make alias" action on any block (it fills `Create alias ‹Name› <line>`), and **Settings → Vocabulary**, which replaces Settings → Aliases (tabs: Commands, Words, Kinds, Options and roles, Packs; columns: default word, your word, "Aliases (other spellings)", arrow, safety badge, id). Kinds, options and roles are renamed in Settings only (D-048). The user-facing word stays **alias**. | Accepted (AQ-48, D-067) for managing aliases; names and Vocabulary UI Proposed (D-070 spec) |
| Spellings a pattern can't express: a greedy final path for `Navigate` only (`cd Program Files` binds one path, shown in the strip), an explicit, never auto-run `Run cmd /d /c <line>` candidate in the chooser for unmapped cmd built-ins (a one-shot captured child process, not a hosted shell, D-044), and an offer to join pasted lines that end in `\`, `^` or a backtick. The cmd candidate is never offered for a line with shell operators (AQ-78). D-065 merit note: each keeps pasted or habitual text working once, visibly, without adding shell syntax to the language. | Accepted (AQ-62, D-067) |
| Teaching-pack coverage: a public common-spellings list checked by the registry test; teaching-only entries that explain and suggest but never run (`sudo`, `source`, `touch`); one `rm` row family to `Delete`, never to a Destructive option; explicit rows for Windows name clashes (`find . -name`); viewer spellings (`cat`, `type`, `less`) to `View`; bundled single-letter flags (`-la`) expanded; flags marked as accepted with no meaning. Map the flags people type, never full flag parity. `exit` and `history` are now runnable rows (C9). | Accepted (AQ-80, D-069); amended for one-word names, Proposed (D-070 spec, C9) |

**Teaching rows** (each points at an id; the arrow shows the user's word). Status: Accepted
(AQ-80, D-069) for the coverage; the targets are Proposed (D-070 spec).

| Pack | Spelling | Becomes |
| --- | --- | --- |
| git | `git status` | `Status` |
| git | `git commit -m {Message}` | `Commit {Message}` |
| git | `git add {Path}` / `git restore --staged {Path}` | `Stage {Path}` / `Unstage {Path}` |
| git | `git checkout {Branch}`, `git switch {Branch}` | `Switch {Branch}` |
| git | `git checkout -b {Branch}`, `git switch -c {Branch}` | `Create branch {Branch} Switch` |
| git | `git branch -d {Branch}` | `Delete branch {Branch}`. `-D` isn't mapped: it's destructive and falls through to `Run git`. |
| git | `git branch -m {Old} {New}` | `Rename branch {Old} {New}` |
| git | `git branch`, `git log`, `git stash list` | `Show branches`, `Show commits`, `Show stashes` |
| git | `git diff [{Path}]` | `Compare [{Path}]` |
| git | `git stash`, `git stash pop` | `Stash`, `Unstash` |
| git | `git push`, `git pull`, `git fetch` | `Push`, `Pull`, `Fetch`. Never `Push Force`: no row in any layer maps to an option that raises safety to Destructive. |
| git | `git restore {Path}`, `git checkout -- {Path}` | `Discard {Path}` |
| git | `git merge --continue`, `git rebase --continue` / `git merge --abort`, `git rebase --abort` | `Continue` / `Cancel` (AQ-96) |
| .NET | `dotnet build/run/watch/clean/publish/restore` | `Build`, `Run`, `Watch`, `Clean`, `Publish`, `Restore`; flags as in AQ-89 |
| .NET | `dotnet test`, `dotnet test --filter {Filter}` | `Test`, `Test Matching {Filter}` |
| .NET | `dotnet add package {Id}`, `dotnet remove package {Id}` | `Add {Id}`, `Remove {Id}` |
| .NET | `dotnet new {Template} -n {Name}` | `Create project {Name} Template {Template}` |
| .NET | `dotnet --list-sdks`, `dotnet --info` | `Show system` |
| shell | `cd {Folder}`, `cd ..`, `cd -`, `cd ~` | `Navigate {Folder}`, `Navigate Up`, `Navigate Back`, `Navigate Home` |
| shell | `ls`, `dir`, `gci`; `tree` | `List`; `List Tree` |
| shell | `cat`, `type`, `more`, `less {File}` | `View {File}` |
| shell | `rm`, `del`, `rm -r`, `rm -rf`, `rmdir /s`, `Remove-Item -Recurse` | `Delete {Path}`. One row family, because files and folders are one command. It always goes to the Recycle Bin and never maps to `Permanently`; `-f` is accepted as having no meaning, with a note. |
| shell | `cp`, `mv`, `ren` | `Copy`, `Move`, `Rename` |
| shell | `mkdir`, `md` | `Create folder` |
| shell | `cls` | `Clear` |
| shell | `grep -r`, `findstr /s`, `rg`, `Select-String`, `sls` | `Find "{Text}"` |
| shell | `find . -name {Pattern}` | `Find {Pattern}` |
| shell | `which`, `where {Program}` | `Find program {Program}` |
| shell | `nano`, `notepad {File}` | `Edit {File}` (runner-up `Run notepad`) |
| shell | `start {File}` | `Open {File}` |
| shell | `top`, `htop` | `Show usage` (AQ-98) |
| shell | `history` | `Show history` (runnable now, C9) |
| shell | `export NAME=value`, `$env:NAME="value"` | `Set NAME=value` (C7) |
| shell | `exit` | `Close` (runnable now, C9) |
| shell | `man {X}`, `{X} --help`, `-h`, `/?`, `Get-Help {X}` | `Help {X}` |
| teaching-only | `sudo`, `source`, `touch` | Explain and suggest, never run (AQ-80a, AQ-80g) |
| words | the word spellings in 9.6 | their one target |
| words | `Show changes`; kind spelling `log` under `Show` | `Status`; `Show commits` |
| panels | `Open settings`, `Open chat`, `Open files`, `Open git` ... one per panel kind; `Open panel {Panel}` | `Show settings`, `Show chat`, `Show files`, `Show repository` ... |

### 4.6 Completion

Status: serves R-011 (Accepted in requirements.md); sources by position and template placeholders Accepted (AQ-07, D-067); the positions below Proposed (D-070 spec).

| Position | Sources |
| --- | --- |
| Command-word slot | The user's command words, each with a summary listing its kinds ("Delete: files and folders; branch, alias, history"). Then spellings with their target, library entries, history, and programs on PATH last. Commands not supported on this platform never appear (3.4). |
| After the command word | **Kind words first**, with summaries and a **safety badge** (`Delete history` shows Destructive). Then the plain readings' value completions and keywords. |
| Argument slot | For the chosen reading: the parameter's `IValueType.CompleteAsync` (paths relative to Here, branches, package ids, enum values), accepted special words, unused role and option words |
| After `Run <program>` | Program completion from data in packs; for `dotnet`, `--cli-schema` plus `dotnet complete` (structured-tools.md §2.6); otherwise paths. Fig-style specs (MIT) could be imported into packs later. |

- Every item has a description (fish's discoverability rule), in the user's words.
- Local sources answer synchronously within the keystroke budget; slow ones (git, NuGet) stream in
  and are cancelled by the next keystroke. Completion never waits on the network: NuGet answers
  from the local cache and global packages folder first (10.3).
- Completion inserts quotes when a value needs them.
- **Template ghost text:** once a command is chosen, unfilled required parameters appear as
  placeholders (`Delete branch ‹Name›`, `Copy src To ‹Destination›`); Tab moves between them.
  Library templates (D-018) use the same mechanism.

### 4.7 Syntax highlighting (R-019)

Status: serves R-019 (Accepted in requirements.md); token classes Accepted (AQ-07, D-067); every look is a theme token (D-056); the kind-word class Proposed (D-070 spec).

The classifier runs on every keystroke from `ParseResult.Tokens`; there is no regex grammar.

| Token class | Example | Look (theme token) |
| --- | --- | --- |
| Command word | `Delete` | Accent |
| Kind word | `branch` | Keyword look, accent tint |
| Role, option, command keyword | `To`, `Overwrite`, `Up` | Keyword |
| Special word | `Here`, `Last` | Italic; tooltip shows the resolved value |
| Value: valid / invalid / not yet checked | `src`, `srcx` | Default / wavy underline with message / dimmed |
| Spelling text | `git status` | Dimmed, inline `→ Status` hint |
| Program | `npm` | Program colour |
| Error | Unknown word | Red underline with suggestions |

### 4.8 The interpretation strip

Status: Accepted (AQ-08, D-067); the reading names and default words beside renamed ones Proposed (D-070 spec).

A one-to-three-line area under the input, updated on every keystroke. It never runs anything.

```
 C:\src › app ›  copy C:\templates\web tohere
 ▸ Copy · folder C:\templates\web · To Here (C:\src\app) · Modifies · Undoable · Preview
   Run program copy …   (runner-up)
```

It names the reading in the user's words (`▸ Delete · folder bin (C:\src\app\bin) · Modifies ·
Undoable · Preview`, `▸ Delete branch · feature · Modifies`) with each bound value resolved
(`Here (C:\src\app)`, `Last (#12, 14 files)`), safety, undo and preview availability, the
elevation shield, binding diagnostics at the token, kind hints and cross-word hints (4.1), the
teaching line for spellings, the argv chips of a `Run` tail, the runner-up (`folder build here:
Navigate build`, C10), and the hint "start the line with `?` to ask the assistant" when nothing
matches (D-063). When the user's words differ from the defaults, the strip, approval cards and
Destructive confirmations show the **defaults too**: the command word, the kind word and options
that raise safety (`Trash (default: Delete) bin Forever (default: Permanently)`). It also names
what a key will act on before it acts: the Ctrl+C target when the input has focus (AQ-77), the
`Undo` target (AQ-83), a block that `Run #n` will stop first (AQ-99), and why a line with shell
operators won't run as typed (AQ-78). This is the main defence against "easy to read, hard to
write".

### 4.9 The input editor (D-023)

| Feature | Design | Status |
| --- | --- | --- |
| Control | A real Avalonia text control, so IME and UI Automation come with it. AvaloniaEdit (MIT) is the candidate, shared with the Editor module (D-059); its Avalonia 12 / net11.0 support is unverified (spike S-08), with a plain `TextBox` plus inline highlighting runs as the fallback. | Accepted (AQ-51, D-067) |
| Keys | Arrows, Ctrl+arrows, Home/End, Shift selection, Ctrl+Z. No vi/emacs modes; keybindings come from the registry so keymaps stay possible. | Decided (D-023) |
| Enter / Shift+Enter | Enter runs or opens the chooser. Shift+Enter inserts a newline **within one command** (multi-line quoted values such as commit messages). | Decided (D-023); semantics Accepted (AQ-12, D-067) |
| Paste of several command lines | Not run as a sequence (D-047). The lines become a visible **queue**: line 1 in the input, each Enter fills the next one, one command per line. Also offered: save them as a Steps entry, and, from M3, `Create command ‹Name› From` the lines. | Accepted (AQ-12, D-067); queue and steps Accepted (AQ-79, D-069) |
| Ghost text | History first (prefix match, weighted by the same Here), then library. Accept with → (or Tab when no menu is open). There is no AI ghost text: the model is only called through `?` and explicit AI actions (D-063). | Decided (D-023) for history; no AI ghost text Accepted (AQ-68, D-067) |
| History keys | Up/Down when single-line with no menu: this Console first, then global. Ctrl+R opens history search in the palette component. The runner-up uses Alt+Down, so Down always means history; one generated key table (`Show shortcuts`) lists every input-editor key. | Accepted (AQ-43, D-067); key table Accepted (AQ-82, D-069) |
| Here chip | Breadcrumb left of the input; clicking a segment runs `Navigate <segment>` as a block. | Accepted (AQ-08, D-067) |
| `?` and unparsed text | A leading `?` sends the line to the AI, which fills the input; it never runs anything from here (D-063). Unparsed text without `?` opens the index chooser (4.3). | Decided (D-063); chooser Accepted (AQ-13, D-067) |

### 4.10 Stored forms (D-072)

Saved things store ids, not words (D-072). There are two **id forms** (C3):

- **Unbound:** `{ "id": "files.delete", "args": { "Targets": ["bin"] }, "options": { "Permanently": false } }`.
  Values are as written: relative paths, `Here`, `Last`, placeholders. Parameter names are C#
  property names, and values use the invariant `Format` (3.3).
- **Bound:** the same, plus the resolved values (absolute paths, resolved items, Here, the
  environment snapshot), as in AQ-84a.

Text is **rendered** from an id form in the user's current words whenever it's shown. Rendering
must round-trip: `ToCanonicalText` checks that `Parse(render)` yields the same form, and otherwise
adds the kind word, quotes the value or uses `.\`. Fills for the AI's `?` and approval cards
always keep explicit kind words. Status: Decided (D-072: saved things store ids); the forms below
Proposed (D-070 spec).

| Store | Form |
| --- | --- |
| History (5.7) | Typed text + unbound form + bound form + the spelling used. Up and Ctrl+R recall the **typed text**, or the unbound form rendered if the typed text no longer parses to the same id. Recall binds afresh (AQ-84). |
| My Library entries, Steps (10.2, AQ-79) | Unbound, with placeholders keyed by parameter name |
| Undo journal, `Run #n` replay, session restore, interrupted blocks | Bound (journal descriptions are rendered) |
| Keybindings (6.4) | `{ "key": "F5", "command": { "id": "project.build", "options": { "Configuration": "Release" } } }`, the full unbound form. A hand-written `"line"` is accepted, parsed with default and user words. |
| Named layouts and live panels (6.5) | Unbound for panels and refresh triggers ("command X finished" by id); bound for `Watch #n` |
| `policy.json` `allowedCommands` (8.4) | Command ids, so renaming never changes what auto-runs |
| `policy.json` `allowedRunPatterns` | Unchanged: program words, not vocabulary |
| Spellings with fixed arguments | Unbound |
| AI examples (OP-13), accepted proposals | Unbound; conversation prose stays text |
| Exported blocks (`.xtblocks`) | Bound + rendered text |
| Cheat-sheet imports (AQ-95) | Unbound |
| Docs `[Example]`, script text lines, RPC `session/run` text, MCP | **Default words only**, which are a stable contract (C4, C8). Scripts can also call by id or class. Each docs example declares its expected id; XT0107 parses and binds it against a fixture Here, so it doesn't depend on the build machine's file system. |

---

## 5. Execution engine

### 5.1 Objects

```mermaid
flowchart TB
    APPS["AppState (one per process)"] --> LAY["Layout model (D-055)"]
    LAY --> P1["Console panels"]
    LAY --> P2["Other panels (AI Chat, Git, Problems, Activity, ...)"]
    P1 --> S["Session: name, Here, navigation stack,<br/>environment overlay, Last"]
    S --> B["Blocks: BoundCommand, state, items (ResultBuffer),<br/>invoker, Here snapshot"]
    APPS --> RUN["CommandRunner"]
    APPS --> ACT["Activity feed (all sessions)"]
    APPS --> CONV["Conversation store (AI Chat, D-058)"]
    APPS --> J["UndoJournal (app-wide)"]
    APPS --> H["HistoryStore (app-wide)"]
    APPS --> LK["ResourceLocks"]
    APPS --> ST["Status stream"]
    APPS --> FT["Focus tracker"]
```

| Decision point | Design | Status |
| --- | --- | --- |
| Process model | One app process per data folder. A second launch, "Open xTerminal here" (`--here <path>`) or a standalone Editor launch (AQ-59) forwards over the **instance channel** to the running instance and exits. One writer for history, journal and session stores. | Accepted (AQ-19, D-067) |
| Instance channel | Always on and separate from the control API (which is off by default, 9.4). Its pipe and mutex names derive from a hash of the absolute data-folder path, so a dev build with another data folder is another instance. Current-user ACL, `FILE_FLAG_FIRST_PIPE_INSTANCE`, exactly one message: `open { here, args }`. The running instance also holds an exclusive lock on `data\run\instance.lock`; a process that can't take the lock never writes shared stores. If forwarding gets no answer within about 2 s, the new process says "Another xTerminal is not responding" and offers Wait, Start read-only or End it. | Accepted (AQ-19, D-067) |
| Session vs panel | A session is the state behind a Console (D-057). A layout may hold none, one or several Consoles (D-055). Each session has its own name, Here (D-053) and AI visibility scope (D-038). "Per tab" in D-038 and D-053 is read as "per Console" (AQ-14). | Accepted (AQ-14, D-067) |
| Console names | Every session has a user-visible, renameable name (default: the folder name of its first Here, made unique). The AI Chat uses it to bring other Consoles into context ("in the Logs console...", D-058); RPC and history show it. | Decided (D-058: Consoles referenced by name); naming rule Accepted (AQ-54, D-067) |
| Layouts without a Console | Commands started from the palette, a keybinding, a panel action or the AI still need a session. Core keeps one hidden background session that no Console shows; it is the target when no Console exists, and its blocks appear in Activity with "Open in Console". | Accepted (AQ-55, D-067) |
| Panel state across hosts | Sessions and blocks live in Core, not in controls, so a session survives being moved between Tiled and HUD hosts, or between layouts, with running commands intact (D-055). | Decided (D-055) |

### 5.2 The run pipeline

Status: Accepted (AQ-04, AQ-05, AQ-06, D-067); preview before AI approval is Decided (D-050, D-012).

```mermaid
sequenceDiagram
    participant In as Input / Palette / Action / AI / RPC
    participant Lang as Language (M2)
    participant Run as CommandRunner (M3)
    participant Pol as SafetyPolicy
    participant Cmd as Command
    participant Blk as Block (M6)
    participant St as Status stream (M7)
    In->>Lang: text or BoundCommand data (target session resolved, 6.5)
    Lang-->>Run: BoundCommand (specials resolved, Here frozen)
    Run->>Blk: create block (Pending): input, canonical, Here, invoker
    Run->>Pol: Decide(bound, invocation)
    alt needs preview (Preview option, approval or confirm)
        Run->>Cmd: RunAsync in Preview mode (effects recorded)
        Cmd-->>Blk: PlannedChange items
        opt Preview option only
            Run-->>Blk: status Previewed; stop
        end
        Run-->>Blk: approval card (canonical text + plan + badges), state AwaitingApproval
        Run->>St: AttentionNeeded(approval)
        Blk-->>Run: approve / edit / deny
        Run->>St: AttentionResolved
    end
    opt Traits.Elevated
        Run->>Run: connect elevated helper (UAC once)
    end
    Run->>Run: recompute preview digest if one was approved; differs → ask again
    Run->>St: CommandStarted
    Run->>Cmd: RunAsync in Run mode
    Cmd-->>Blk: items, messages, progress (batched per frame)
    Cmd-->>Run: completes / throws / cancelled
    Run->>Blk: final state, duration, summary; seal undo entry
    Run->>St: CommandFinished(state)
    Run->>Run: append history
```

```csharp
public interface ICommandRunner { IBlock Start(BoundCommand cmd, ISession session, InvocationInfo invocation); }
public interface ISafetyPolicy  { PolicyDecision Decide(BoundCommand cmd, InvocationInfo invocation); } // Allow | Confirm | Approve | Deny
```

**Block state.** One state machine, used by the Console, Activity, pulse rules, the announcer,
`Last`, history and RPC `block/event`. Status: Accepted (AQ-04, D-067).

```mermaid
stateDiagram-v2
    [*] --> Pending
    Pending --> AwaitingApproval: approval or confirm needed
    Pending --> Queued: concurrency key busy
    Pending --> Running
    AwaitingApproval --> Denied
    AwaitingApproval --> Queued
    AwaitingApproval --> Running
    Pending --> Previewed: Preview option
    Queued --> Running
    Running --> NeedsInput: prompt, stdin, askpass, editor
    NeedsInput --> Running
    Running --> Stopping: Stop / Ctrl+C
    NeedsInput --> Stopping
    Running --> Succeeded
    Running --> Warnings
    Running --> Failed
    Stopping --> Cancelled
    Stopping --> Abandoned: in-process, after 5 s
    Running --> Interrupted: app crashed (found at next start)
```

| Final state | Counts as completed (`Last`, `Run #n`) | Pulse | History entry |
| --- | --- | --- | --- |
| Succeeded | Yes | Success rule (6.6) | Yes |
| Warnings (CompletedWithWarnings) | Yes | Success rule; warning rail colour (AQ-38) | Yes |
| Failed | Yes | Failure | Yes |
| Cancelled, Abandoned | Yes, with partial items | None | Yes |
| Denied | No | None | Yes (marked denied) |
| Previewed | No | None | Yes (marked preview) |
| Interrupted | No | None | Yes (marked interrupted, 10.9) |

A block running in a separate window is `Running` with the sub-status "in a separate window".
Live-view refreshes don't create blocks at all (6.5).

### 5.3 Parallel commands and shared state (D-050)

Every block runs as its own task, off the UI thread; the input is never blocked (D-050).
Status: Decided (D-050: parallel commands); rules Accepted (AQ-15, D-067).

| State | Rule |
| --- | --- |
| **Here** | Resolved at **bind time** and frozen into the BoundCommand, shown in the strip and approval card. A `Navigate` issued while a command runs or awaits approval affects only commands bound later. Each block header shows its folder; `Run #n` uses it ("Run again in C:\src\app"). |
| Environment overlay | Same snapshot rule. |
| `Last`, `Selection` | Resolved at bind time to concrete items of a concrete block. History stores the typed text and the unbound and bound id forms (4.10). `Run #n` (and the footer Run action) replays the frozen bound form, items included, stopping the block first if it is still running (AQ-99); a missing item becomes a per-item error, never a substitute. Recalling the text (Up, Ctrl+R, palette) binds afresh, with the new values in the strip (Accepted, AQ-84, D-069). |
| Session-state commands (`Navigate`, `Set` with an assignment, `Close`) | Declare `Traits.SessionState`; run on the session's **serial queue** in submission order; apply atomically; never wait for regular commands. From non-user invokers, see 3.8 and AQ-57. |
| Tool resources | Commands with the same concurrency key queue: `[Concurrency("git:{RepoRoot}")]` for git writes (index.lock), one key per project for build and test. `Run <program>` lines that match no `readOnly` pattern take the key named by the profile's `concurrency` field (7.4), so captured `Run git commit` queues with `Commit`. The waiting block shows "Waiting for Commit…" (state Queued). Reads take no key; git reads run with `--no-optional-locks` so they never take `index.lock` (7.8). |
| Files in general | No locking (D-048). The preview digest check (section 3.5) catches state that changed between approval and run. |
| Undo journal, history | Append-only under an internal lock. |
| Captured processes | No cap by default; a setting can limit simultaneous ones. |
| Off-screen running blocks | The **Activity feed** (`IActivityFeed`, M6) projects every block across sessions: running, awaiting approval, needs input, recently finished. The Activity panel shows all of it (D-059); a Console's running tray is the same feed filtered to that Console, shown as chips with progress. |

### 5.4 Undo journal (D-050)

| Rule | Status |
| --- | --- |
| One app-wide journal (the file system is global). Entry: `{ id, sessionId, blockId, command (bound id form, 4.10), time, actions: IUndoAction[], sealed }`. | Accepted (AQ-16, D-067); id form Proposed (D-070 spec, C3) |
| `Undo` targets the **target Console's most recent sealed entry** that hasn't been undone. Entries are addressed by their block, so there is one numbering: `Undo #12`. `Show history Undoable` lists all sessions' entries marked undoable, with per-entry `Undo` actions. | Accepted (AQ-16, D-067); names Proposed (D-070 spec) |
| The target is resolved at bind time and shown in the strip with what will be reversed, naming newer blocks that can't be undone. If the target isn't the Console's newest block, Enter asks for an inline confirm. | Accepted (AQ-83, D-069) |
| `Undo` is a command: it runs `CanUndoAsync` on every action, previews what will be reversed, and lists failed preconditions as skipped with the reason instead of pretending. It goes through the normal runner, so safety, logging, AI approval and elevation are reused. | Accepted (AQ-16, D-067) |
| Only sealed entries (completed or cancelled commands) can be undone. Entries left unsealed by a crash are sealed as Interrupted at the next start, so their completed effects can be undone through the normal preconditions (10.9). | Accepted (AQ-16, D-067) |
| Persisted to `data\undo\journal.jsonl` plus `data\undo\blobs\`. Retention: 200 entries or 30 days, and a blob size cap. Survives restarts. | Accepted (AQ-16, D-067) |
| Out-of-process entries store the extension id and token; undo is refused with a clear message if the extension isn't available. | Accepted (AQ-16, D-067) |

### 5.5 Cancellation

| Trigger | Effect | Status |
| --- | --- | --- |
| Ctrl+C with any selection (text or items) in the focused element | Copies (6.1, `IItemTransfer`) | Accepted (AQ-18, D-067) |
| Ctrl+C with no selection, or a block's Stop button | Stops the **focused** block if it is running: cancels `ct` and starts the process ladder (section 7.6). Never "the newest running block": a mis-aimed copy must not kill a long build. D-065 merit note: Ctrl+C to cancel earns its place by habit and speed. | Accepted (AQ-18, D-067) |
| Ctrl+C in the input editor with no selection | Empty or unchanged input: stops the block most recently started from this input, if still running; the strip names it beforehand ("Ctrl+C stops #14 npm run dev"). Input holding text: the first press focuses that block and shows "Ctrl+C again stops *name*"; typed text is kept. Other running blocks need explicit focus. | Accepted (AQ-77, D-069) |
| Second Ctrl+C or Stop | External: escalates at once to job termination. In-process: after 5 s the block offers **Abandon**: detached, marked Cancelled, warning logged (threads can't be killed safely). | Accepted (AQ-18, D-067) |
| `Stop All` | Stops everything in the Console | Accepted (AQ-18, D-067) |
| Close a Console or exit with running blocks | Confirm, then cancel all; per-command jobs end attached children (7.3); detached and separate-window programs follow AQ-60 | Accepted (AQ-18, D-067) |

### 5.6 Error model

| Situation | Representation | User sees | Status |
| --- | --- | --- | --- |
| Parse or bind error | Diagnostics on token spans | Squiggle and message in the strip; no block is created | Accepted (AQ-08, D-067) |
| `CommandException` | `ErrorItem`, Failed | Red header, error card with hint and suggested commands as actions (`Create folder X`) | Accepted (AQ-04, D-067) |
| Per-item failures | `ErrorItem`s, CompletedWithWarnings or Failed with a count | Amber or red header, grouped errors | Accepted (AQ-04, D-067) |
| Unexpected exception | Caught by the runner when it flows through the awaited `RunAsync`; faults outside it (timers, `async void`, native code) are handled by crash recovery (10.9) | "Internal error in *command* (*module* *version*)", collapsed details, Copy details, `Show diagnostics`; logged | Accepted (AQ-04, D-067) |
| External non-zero exit | Failed, unless the program profile maps the code (robocopy 0-7). **stderr is not an error signal** (process-hosting.md §4.1). | Exit code in the header | Accepted (AQ-23, D-067) |
| Cancelled | Cancelled, partial items and journaled effects kept | Grey header | Accepted (AQ-18, D-067) |
| Plugin or script fails to load | Disabled for the run; notification | Other commands unaffected | Accepted (AQ-35, D-067) |
| Any failed block | **Explain** (AI, when available) and **Help** for the command | Actions | Decided (D-008) |

### 5.7 History

- Entries in `data\history\history.jsonl`: typed text, unbound and bound id forms (4.10), spelling used,
  Console name, Here, invoker, start time, duration, final state, summary. Resolved `Last` and
  `Selection` values are capped (count plus the first 50). Live-view refreshes write nothing.
- `Secret`/`[Sensitive]` values are replaced with `‹secret›`; nothing typed into a running
  program's stdin is recorded (7.3, D-038); user exclusion patterns drop entries; redaction rules run before
  writing (section 10.4).
- An in-memory index serves Up/Down (this Console first), Ctrl+R, ghost text, the palette and the
  library's history source (D-018).

Status: Accepted (AQ-43, AQ-50, D-067); id forms Proposed (D-070 spec, C3).

---

## 6. Results and UI

### 6.1 The Console and blocks

```
┌ Console: app ────────────────────────────────────────────── ⋯ ┐
│ ▎✓ git status → Status                C:\src\app       0.2s   │
│ ▎    M  src\Program.cs                   +12 −3                │
│ ▎    A  README.md                                              │
│ ▎⟳ Build                              ▓▓▓▓▓▓░░░ 62%            │
│ ▎✗ Test        2 failed · 118 passed                    4.1s   │
│ ▎    ✗ ParserTests.Handles_quotes        [Open] [Explain]      │
│ ├──────────────────────────────────────────────────────────────┤
│  C:\src › app ›  Switch ma                                     │
│  ▸ Switch · branch main   (local · 3 ahead)   Modifies         │
└────────────────────────────────────────────────────────────────┘
```

| Part | Content | Status |
| --- | --- | --- |
| Console | Name (renameable), virtualized list of blocks, the input editor (bottom by default, top as a setting), the interpretation strip, the running tray | Decided (D-044, D-055, D-057) |
| Block header | Status rail and glyph (design-language.md), input as typed, `→` canonical, Here, duration or live elapsed time, invoker badge ("by assistant", "action", or the connected client's name instead of "RPC") | Decided (D-044, D-049); client-name badge text Proposed |
| Block body | One or more **item groups**: consecutive items of one type form a group, and each group gets a view chosen by type. Messages are interleaved. | Accepted (AQ-04, D-067) |
| Inline prompt | Confirm, choose, text, secret, approve, captured-program stdin. Raises `AttentionNeeded` (6.6). Focus rules below. | Accepted (AQ-04, D-067) |
| Footer actions | Run again (`Run #n`: replays the frozen binding, AQ-84), Copy (`Copy #n As …`: text, JSON, CSV, Markdown, command), Undo (if journaled), Preview → Run, Share with assistant (`Share #n`), Explain (if failed), Save (`Save #n`, to My Library), Make alias, Run in separate window (`Run #n InSeparateWindow`, external programs), Collapse (`Collapse #n`), Save to file (`Save #n To ‹file›`). Each is a command over `BlockRef` (3.10). | Decided (D-050, D-018); list Accepted (AQ-17, D-067); names Proposed (D-070 spec) |
| Keyboard | Ctrl+Up/Down between blocks; arrows between items; Space selects; Enter runs the default action; Ctrl+. (or Shift+F10 / Menu key) opens actions; Ctrl+F finds in the block or the Console (6.3); Ctrl+PageDown/PageUp move between the tabs of a Tiled stack | Accepted (AQ-17, D-067); tab keys Accepted (AQ-82, D-069) |
| Copy, paste, drag and drop | One `IItemTransfer` (in `Extensibility.UI`) produces every format from items: plain text (`ToText`), canonical value text (`IValueType.Format`, quoted), CSV, an HTML table, Markdown (fenced text, pipe tables; for issues and chat), a file-drop list (`CF_HDROP` + Preferred DropEffect) for items with a path, and a private JSON format that lets `Clipboard` bind typed items again. Copy, drag and Export all use it. Dropping files on the input inserts quoted paths at the caret; dropping on the block list creates a "Dropped items" block of `FileEntry` items so actions apply (the Files panel's "drag into a Console", `panels.md`); result items drag out to Explorer as files. Dropping a block on the AI Chat is the explicit share D-038 asks for. | Accepted (AQ-17, D-067) |

**Focus arbitration** (commands run in parallel, so prompts appear while the user types):

- A prompt raised by any block other than the one the user just started never takes focus while
  the input editor has focus or a key was pressed in the last second. It shows a "needs input"
  chip in the running tray and in Activity instead. One registry key (default Ctrl+Shift+Enter)
  jumps to the oldest pending prompt.
- Confirm, Approve and Deny buttons ignore keystrokes for about 500 ms after they appear.
- Destructive and Elevated confirmations never accept a bare Enter; they need their explicit
  button key, which the button shows (AQ-82).
- These flows are part of the Avalonia.Headless keyboard tests (10.7).

Status: Accepted (AQ-17, D-067).

### 6.2 Result views

Views are chosen by item type, with data kept separate from view (PowerShell's lesson,
prior-art.md §1.5). Selection order: exact type → base types → capability interfaces (`IHasPath`,
`IHasLocation`, `IHasChildren`) → generic table or property view built from the item schema. No
item is ever unrenderable. Status: Decided (D-044: result types rendered natively).

```csharp
public interface IResultView                       // in Extensibility.UI; in-process only
{
    bool CanRender(Type itemType);
    Control CreateView(IItemGroup group, ViewContext ctx);   // group = observable, virtualizable list
}
```

| View | Items | Notes |
| --- | --- | --- |
| Text | `TextOutput` | Monospace, chunked line store, line-virtualized; display lines longer than about 10k characters are segmented with "line truncated, show full". D-026 detectors (paths, `file(line,col)`, URLs, stack frames, canonical MSBuild diagnostics) run **only here**, producing typed links that actions apply to (AQ-47). |
| Message, Error | `MessageItem`, `ErrorItem` | Icon line; card with hint and suggestion buttons |
| Table | Any homogeneous records (default) | Columns from the item type; sort, filter, resize, column chooser; copy as TSV/JSON; virtualized rows |
| File list | `FileEntry` | Fluent icons (D-054), size, dates, git badge; details/compact |
| Tree | `TreeNode`, `IHasChildren` | Lazy expansion |
| Diff | `DiffDocument` | Unified or side-by-side, syntax-highlighted (D-020), hunk actions (`Stage` with a location) |
| Code | `CodeItem` | Syntax highlighting (TextMate grammars via TextMateSharp, MIT, a candidate; spike S-08) |
| Image | `ImageResult` | SkiaSharp (the version Avalonia pins); size and pixel caps before decode; GIF frames via `SKCodec`, animated only while visible, paused under reduce motion (media.md) |
| Progress | handles | Lanes in the header; taskbar progress |
| Plan | `PlannedChange` | Create/modify/delete/move rows with expandable diffs, "Run it" button |
| Diagnostics | `Diagnostic` | Grouped by project and file, counts by severity, click opens the file at the line and column (3.10, AQ-86) |
| Tests | `TestResult` | Failures first, live counts, durations; stack frames open at the line (AQ-86); `Test Matching ‹name›` and `Test Failed` actions (AQ-89) |
| Commit graph | `Commit` with parent ids | Lane graph for `Show commits`, virtualized |
| Chart | `SeriesPoint`; any group with a time or category column and a numeric column | Line chart (time × number) and bar chart (category × number), drawn with Avalonia primitives or a licence-checked library (D-011). Needed by System Monitor (D-059). |
| Link, properties | `LinkItem`, `PropertiesItem` | Ctrl+click with target shown (D-038); two-column card |

Out-of-process extensions register **declarative view descriptors** (columns, title, icon, grouping).
The virtualizing table and tree controls must pass a licence check under D-011 before adoption.

### 6.3 Large results and virtualization

| Rule | Status |
| --- | --- |
| The block list is virtualized; collapsed and off-screen blocks hold data, not controls. | Accepted (AQ-45, D-067) |
| Each block's items live in an append-only, segmented `ResultBuffer` raising `ItemsAppended(range)` events, which the UI, the AI context builder and RPC subscribers all consume. | Accepted (AQ-45, D-067) |
| The engine queues items; the UI drains the queue once per frame. A flood never starves input. | Accepted (AQ-45, D-067) |
| A collection view shows the first 200 rows plus "Show all 12,345", which opens the full virtualized view inline or in its own panel. | Accepted (AQ-45, D-067) |
| **Caps, no spilling.** Per-block caps (default 200k items or 64 MB of text). Captured text beyond the cap continues into a temporary file (`data\cache\blocks\<id>.txt`); "Open full output" opens it in the Editor (D-059, large-file friendly). Structured items beyond the cap are counted, not kept, and the block says so. | Accepted (AQ-45, D-067) |
| **Follow mode.** A streaming block stays pinned to its newest line unless the user scrolls up; then new lines no longer move the view and a "Jump to latest" chip appears. A general Console rule, not specific to any command. | Accepted (AQ-45, D-067) |
| **Find.** Ctrl+F searches the focused block or the whole Console, over the in-memory buffers, with next/previous and a filter mode for text views. Text beyond the cap is searched in the Editor. | Accepted (AQ-45, D-067) |
| **Binary output.** When NUL bytes or invalid sequences pass a threshold, the decoder stops producing text and the block shows "binary output, N bytes" with "Save to file". The same applies to `View` on a binary file. | Accepted (AQ-45, D-067) |
| **Large copies.** Copy above a size threshold offers `Save #n To ‹file›` instead of the clipboard. | Accepted (AQ-45, D-067) |

### 6.4 One registry feeds every surface (D-016)

```mermaid
flowchart LR
    REG["Registry (M1)<br/>descriptors, EnabledWhen, category, keybinding"]
    ALIAS["Vocabulary (data, D-072)"]
    LIB["Command library (D-018)"]
    HIS["History"]
    SET["Settings registry (D-056)"]
    REG --> LINE["Command line: parse, complete, highlight, strip"]
    ALIAS --> LINE
    REG --> PAL["Command palette"]
    REG --> KEYS["Keybindings"]
    REG --> MENU["Menu button, context menus (R-018)"]
    REG --> ACT["Result actions (M4)"]
    REG --> AIT["AI shortlist and tools"]
    REG --> RPCT["RPC registry/query, MCP server"]
    REG --> HELP["Help, Command Index, Docs (D-061)"]
    REG --> IDX["Search index"]
    ALIAS --> IDX
    LIB --> IDX
    HIS --> IDX
    SET --> IDX
    DOCS["Docs pages (D-061)"] --> IDX
    IDX --> PAL
    IDX --> AIT
```

| Surface | Design | Status |
| --- | --- | --- |
| Palette | Searches commands (in the user's words), spellings (`git status` finds `Status`), library entries, recent history, settings (rows that bind `Set`, 10.1), docs pages, and "Actions on selection". Each row shows kind, safety and keybinding. A command with missing required parameters opens prefilled in the input editor; others run in the target Console. Default key Ctrl+Shift+P. | Decided (D-016); key and behaviour Accepted (AQ-17, D-067) |
| UI actions | `Create console`, `Close`, `Show repository`, `Show activity`, `Focus Logs`, `Switch layout Coding`, `Switch effects Glass` (AQ-97), `Show settings` are commands with `Presentation = Silent` (no block). They can still be typed. | Decided (D-016); silent Accepted (AQ-17, D-067); names Proposed (D-070 spec) |
| Keybindings | Bind keys to an unbound id form, e.g. `{ "key": "F5", "command": { "id": "project.build" } }` (4.10), so a rename never breaks a binding. A hand-written `"line"` (`"Build"`) is accepted and parsed once at load by the same parser, with default and user words (no second action language); `when` clauses use `EnabledWhen`. | Decided (D-016, D-023); form Accepted (AQ-17, D-067); id form Proposed (D-070 spec, C3) |
| Menus | A compact menu button (≡) generated from registry categories (File, Edit, View, Console, Help). It serves R-018 ("File menu"). No classic menu bar unless it earns its keep. | Decided (D-016); content Accepted (AQ-40, D-067) |
| Command Index | One panel with two tabs (D-057). **All Commands** is the live view of `Show commands`: every command on this platform with summary, help and examples, in the user's words, filterable by command word, kind word, source or item type (`Show commands For file` = applicability); rows offer Help, Insert and Try it. **My Library** is the D-018 library with import/export, plus the user's aliases with their targets (`proposals/vocabulary.md`). `Show commands` and `Show library` open or focus the matching tab. User-facing text uses one name for the area, "My Library". | Decided (D-057, D-018); commands Accepted (AQ-48, D-067); names and the one area name Proposed (D-070 spec; AQ-81 was replaced by D-070) |

### 6.5 Panels and layouts (D-015, D-055)

**The panel host is a core module** with one layout model and two hosts that render it (D-055).

```mermaid
flowchart TB
    M["Layout model (Core, UI-free):<br/>tree of splits and tab stacks + floating rectangles,<br/>panel ids + per-panel state"] --> TH["Tiled host (XTerminal.UI):<br/>one window, split / resize / drag / stack as tabs"]
    M --> HH["HUD host (XTerminal.UI):<br/>one borderless top-level window per panel"]
    L["Named layouts: Coding, Files + AI, ...<br/>(stored in the layouts folder)"] --> M
```

| Element | Design | Status |
| --- | --- | --- |
| Everything is a panel | The 16 panels of `panels.md` (table below). The Console is not privileged: a layout may omit it or hold several (D-055). The command palette is an overlay, not a panel. | Decided (D-055, D-057, D-059, D-061) |
| Contract | `IPanel { Id; Title; Icon; Description; Instances (One \| Many \| PerKey); DefaultPlacement; CreateView(IPanelContext); SaveState(); RestoreState(state) }`. `Title`, `Description` and `Icon` feed the "Add panel" picker. Its actions are registry commands; its options are a settings section declared by its module (D-056). Plugins use the same contract (D-032). | Decided (D-015: one contract, open to extensions); members Accepted (AQ-36, D-067) |
| Live views | Most panels are **a read-only command plus refresh triggers** (Manual, Here changed, change-feed event under a root, command X finished, interval), shown with the normal views and actions. Clicking a file in the Git panel behaves exactly like clicking it in a block. Any block whose command is effective-ReadOnly can be opened as a live panel (`Watch #n`, AQ-100); the action is disabled otherwise. Custom `IPanel`s only where a command can't express it: Console, AI Chat, Settings, Editor, Docs. | Accepted (AQ-36, D-067) |
| Live-view runs | Run with `Invoker.LiveView` into a transient result buffer: no block, no history entry, no pulse or announcement, never `Last`, not in Activity. | Accepted (AQ-36, D-067) |
| Change triggers | All from the change feed (M11): one debounced, ref-counted watcher per root that ignores `.git\index.lock`, `.git\objects`, `bin` and `obj`. On a watcher overflow it does one full refresh; on network drives it polls; on very large trees it falls back to manual refresh with a notice. | Accepted (AQ-36, D-067) |
| Instance identity | `PerKey` panels have a key: `git:{RepoRoot}`, `dotnet:{SolutionPath}`, `files:{Folder}`. A panel follows the target Console only while its key still matches; otherwise the matching instance is opened or focused. A panel can be pinned to a Console or a key. | Accepted (AQ-36, D-067) |
| Focus tracker and target Console | One focus tracker in Core records the last-focused panel, Console and result view, so commands, `Selection` and `Here` resolve the same way in both hosts. Every invocation that isn't typed in a Console runs in the **target Console**: the last-focused Console, or the one a panel is pinned to. An AI turn fixes its target Console when the turn starts. With no Console in the layout, see 5.1 (AQ-55). M1 already needs this rule (several panels, palette, target Console), so this part of AQ-37 had to be decided before M1 (done: D-067). | Decided (D-055: palette acts on the last-focused panel); tracker Accepted (AQ-37, D-067) |
| Layouts | Saved and named; switching mode or layout keeps every panel's state, including running commands (state lives in Core). | Decided (D-055) |
| Classic look | The default Tiled layout: one Console with a side panel (the mock-up). The side panel is Files. | Decided (D-055); side panel Accepted (AQ-92, D-069) |
| HUD windows | One borderless top-level window per panel: **always on top by default** (D-057), opacity, snap to screen edges and to each other, per-monitor placement. | Decided (D-055, D-057) |
| HUD hotkey | **``Ctrl+` ``** shows or hides the whole HUD (D-057). Registered through `IGlobalHotkey` only while HUD mode is on. If another app already holds it, a notification says so and offers "Change hotkey" (a normal setting). Showing the HUD puts the caret in the last-focused Console's input; hiding it returns focus to the window that was in front before. | Decided (D-057) for the key; registration, conflicts and focus Accepted (AQ-65, D-067) |
| HUD tray | HUD mode lives in a **tray icon, no taskbar button** (D-057). Tray menu: Show/Hide HUD, Switch layout, Switch to Tiled, Exit. The tray icon also carries an attention state (6.6). `Switch mode HUD` and `Switch mode Tiled` are the commands behind the mode switch; the first switch to HUD says where the window went. | Decided (D-057); menu Accepted (AQ-37, D-067); commands Accepted (AQ-92, D-069) |
| HUD rendering | HUD windows always use the composition rendering mode: tint-only see-through in Performance, desktop blur in Glass. Whether that mode is per process or per window, and its latency cost, are measured by spike S-08 before this is settled. | Accepted (AQ-37, D-067) |
| Status items in HUD | Shown in the Activity panel header; there is no separate status panel. With no Activity panel in the layout, they show in the tray tooltip and tray menu. | Accepted (AQ-37, D-067) |
| Palette in HUD | Opens on the monitor under the mouse cursor and acts on the last-focused panel (D-055). The ≡ menu button has no HUD counterpart: every menu item is a command reachable from the palette and the tray menu. | Decided (D-055) for the palette; menu button Accepted (AQ-37, D-067) |
| Standalone Editor window | `xTerminal.exe edit <file>` (AQ-59) opens a one-panel window of the HUD host's window type, not always on top by default, in either mode. | Accepted (AQ-59, D-067) |
| Monitors and DPI | Each floating and HUD rectangle is stored relative to its monitor (device id plus work-area-relative DIPs), keyed by a fingerprint of the monitor configuration; on restore it is clamped to the visible work area. `Gather panels` brings every window to the current monitor. `Show <panel kind>` (which opens or focuses a panel), `Focus <Console>` and a panel switcher (Ctrl+Tab style) reach HUD panels without a mouse, since tool windows don't appear in Alt+Tab. Remote and software-rendered sessions default to Performance with tint and CPU inference, with a message. | Accepted (AQ-37, D-067) |

Panels (`panels.md`), realised:

| Panel | Realised as | Trigger | Instances |
| --- | --- | --- | --- |
| Console | Custom panel over a session (6.1) | n/a | Many |
| AI Chat | Custom panel over the conversation store (8.5); `Show chat` | n/a | One (D-058) |
| Command Index | Tabs: All Commands = `Show commands`; My Library = `Show library` with a search box and import/export (6.4) | Registry or library changed | One (D-057) |
| Files | `Show files` (a `List Tree` view) for the target Console's Here or a pinned folder (`Show files src`) | Here changed / change feed | PerKey (`files:`) |
| Git | `Show repository`: tabs over `Status` (Stage/Unstage/Discard actions, commit message, Commit), `Show commits` (graph view), `Show branches`, `Show stashes` | Change feed under the repo (debounced) / git command finished | PerKey (`git:`), one per repository |
| .NET Project | `Show project` (TFMs, SDK, projects and references, quick actions Build, Run, Test, Publish, Clean as commands) | Here changed / project file changed | PerKey (`dotnet:`), one per solution |
| Problems | `Show problems`: diagnostics from **all** builds, grouped by build, newest first; items open at the line (AQ-86); "Ask AI to fix" is Explain with the diagnostic and its source span as context, whose answer may propose a command line (AQ-91) | `Build` finished | One |
| Test Results | `Show tests` (tree or table; `Test Failed` through the `TestResult → TestFilter` conversion, AQ-89) | `Test` progress and finish | One |
| Notifications | `Show notifications`: the log of user-visible status events (6.6) | Status event | One |
| Settings | Custom panel generated from the settings registry; includes the model manager, plugins, themes, layouts, keybindings and the Vocabulary (Settings → Vocabulary, 4.5); `Show settings` | n/a | One |
| Editor | Custom panel of the Editor module (`IEditorService`, 7.7) | n/a | Many |
| Diff | Hosts a `DiffDocument` from Git, actions or the AI ("Show the change") | n/a | Many |
| Activity | `Show activity` over the activity feed (M6): running, awaiting approval, needs input and recently finished commands across all Consoles, with progress, Stop and "go to block" | Activity feed | One (D-059) |
| System Monitor | `Show usage` (AQ-98; `SeriesPoint` items, chart view, top processes) over `IResourceSampler`; "pop out this graph" opens a single-metric instance | Interval | Many |
| System Info | `Show system` (`PropertiesItem`s) over `ISystemInfoSource` | Manual | One |
| Docs | Custom panel over the docs index (D-061): search, rendered pages, "Try it" puts an example into the target Console's input; opened by F1 and `Help` | n/a | One |

Panels and commands share one data source (D-059): the panel is the live view of the command, so
the AI and scripts get the same data from `Show activity`, `Show usage` and `Show system`.

### 6.6 Status bar, attention and edge pulse (D-017)

| Item | Design | Status |
| --- | --- | --- |
| Status items | Contributed by modules (`IStatusItem`). Git branch with ahead/behind and dirty count (from the same porcelain query as `Status`) and .NET project/TFM/SDK are Decided; Here, the running-command count (opens Activity) and AI state (not set up / loading / ready / working) are Accepted (AQ-37). In HUD mode they show in the Activity panel header. | Decided (D-020, D-009) for git and .NET items; rest Accepted (AQ-37, D-067) |
| One attention model | Every M8 prompt (approve, confirm, choose, text, secret, stdin, askpass, editor) raises `StatusEvent.AttentionNeeded(kind, blockId, invoker)` and later `AttentionResolved`. A **notification** is any status event marked user-visible, logged to the Notifications panel. A **pulse** is the optional visual of a notification. | Accepted (AQ-38, D-067) |
| Pulse source | The pulse service subscribes to the status stream (M7) and applies settings rules. Extensions raise their own events (`IPulseSource`, `pulse/raise`). | Decided (D-017) |
| Pulse configuration | Per event: enable, colour, scope (window edge, panel edge, both; in HUD mode the panel's own window edge), once or until acknowledged ("breathing", D-054). Reduce motion honoured (D-038). Drawn as a composition overlay, never on the typing path. | Decided (D-017, D-054) |
| Events | Success (green), failure (red), long command finished while its Console isn't visible (amber), AI needs approval and needs input (violet, replacing D-017's blue so it stays clear of the cyan accent; DL-09), and AI is working (purple, the former bell slot) | Decided (D-017); thresholds, bell slot and hues Accepted (AQ-38, D-067) |
| Default conditions | Success pulses only for runs ≥ 3 s or when the Console isn't focused (otherwise `Navigate` would flash green constantly); failures always except bind errors; "long" = 10 s. | Accepted (AQ-38, D-067) |
| When no window is visible | HUD hidden by the hotkey, or the Tiled window minimised or behind another app: pulses reach nobody. Candidate sinks on the same status stream: taskbar flash (`FlashWindowEx`) and a taskbar overlay badge for failed or needs-input in Tiled mode, tray-icon state and badge in HUD mode, optional Windows toasts for configured events (approval always happens in the app). The taskbar flash and badge are cheap and needed as soon as the IDE sits in front of xTerminal, so the roadmap places them in M1. | Accepted (AQ-66, D-067) |

**One mapping from state to every surface** (design-language.md: the rail and the pulse share
meanings). Status: Accepted (AQ-38, D-067).

| Block state or event | Rail colour | Pulse event | Announcer | RPC `block/event` |
| --- | --- | --- | --- | --- |
| Running | `status.running` token, defaulting to the accent (animated); a theme can separate "running" from "focused" (AQ-38) | none | "*command* started" (verbose only) | `stateChanged: running` |
| AwaitingApproval (AI, RPC, MCP, extension) | Violet (approval hue) | AI needs approval | "*command* needs approval" | `attentionNeeded: approval` |
| AwaitingApproval (the user's own Destructive confirm) | Violet (approval hue) | none: the user is looking at it | "Confirm *command*" | `attentionNeeded: confirm` |
| NeedsInput (stdin, askpass, editor, prompt) | Violet (approval hue) | Needs input (violet, AQ-38) | "*command* needs input" | `attentionNeeded: input` |
| Succeeded | Green | Success (default conditions) | "*command* finished" | `stateChanged: succeeded` |
| Warnings | Warning colour (AQ-38) | Success rule | "*command* finished with warnings" | `stateChanged: warnings` |
| Failed | Red | Failure | "*command* failed, *summary*" | `stateChanged: failed` |
| Finished while its Console was hidden | As its final state | Background finished (amber) | As its final state | as above |
| Cancelled, Abandoned, Denied, Previewed, Interrupted | Grey | none | "*command* *state*" | `stateChanged: …` |

### 6.7 Themes, fonts, Performance and Glass

| Item | Design | Status |
| --- | --- | --- |
| Theme tokens | Every visual value is a token (D-056): surfaces (3-4 elevation steps), text, accent (cyan, D-054), status colours, syntax classes (section 4.7), diff colours, git badges, glass strength, tint, blur, corner radius, density, motion intensity. Themes are packs (D-030 layer 1). | Decided (D-054, D-056) |
| Dark only | No light theme; the built-in high-contrast theme stays (D-038, D-054). | Decided (D-054) |
| Scheme import | Windows Terminal and iTerm2 schemes map their 16 colours onto syntax, diff and status tokens. D-065 merit note: a migration convenience for themes people already like; nothing about the terminal behind them comes along. | Decided (D-025) |
| Fonts | Inter (chrome, headers, messages, prose, most table text); JetBrains Mono (input editor, code, diffs, captured text, path and numeric/id columns). Nerd Font glyphs via fallback (D-065 merit note: some CLI tools print these glyphs in captured output, and a fallback costs nothing). OFL texts ship. | Decided (D-025); placement Accepted (AQ-39, D-067) |
| Icons | Fluent UI System Icons (MIT) | Decided (D-054) |
| Performance vs Glass | Performance (default): lowest latency, no desktop blur. Glass: composition mode with Acrylic → tint → opaque, and Mica offered as a "subtle" glass style (AQ-94, D-069, amending D-014's Mica-first order). Floating surfaces (palette, popups, floating tiles) use Avalonia 12.2's in-app backdrop blur in both modes, with a minimum tint behind text (D-054 legibility safeguard). Switched with `Switch effects Glass` / `Switch effects Performance` (AQ-97). | Decided (D-014, D-054); Glass order Accepted (AQ-94, D-069) |
| How Performance is rendered | Avalonia's low-latency swap chain is documented as not offering the transparency of the composition mode (ui-rendering.md), and the composition mode may be fixed per process at startup. Until spike S-08 answers both, Tiled Performance is an **opaque, tinted** window on the low-latency swap chain, and anything see-through (HUD, Glass) uses the composition mode. If the mode is per process, AQ-37 applies (accepted, D-067): option 1 if S-08 shows the latency difference is under one frame, otherwise option 3. In-app backdrop blur over Mica windows is also unverified (S-08). | Accepted (AQ-37, D-067) |
| Motion | Expressive block state changes and breathing pulse; never on the typing path; reduce motion → minimal | Decided (D-054) |
| Background images and GIFs (R-014) | A theme layer (image, opacity, fit). SkiaSharp decode, frames streamed and downscaled, plays only while focused with an FPS cap; first frame only in Performance mode if measurements show an input-latency cost. | Decided (D-021); fallback Accepted (AQ-44, D-067) |
| Zoom | Ctrl+= / Ctrl+- scale all text | Accepted (AQ-44, D-067) |

### 6.8 First run

No wizard. The first Console opens in the home folder (or the folder from "Open xTerminal here")
and shows the welcome block of `Help` (with no argument): three or four commands suited to Here (each fills the input;
nothing runs without Enter), "type what you already know" (`ls`, `cd`, `git status` work and teach),
a "Set up the assistant" card (size about 3.1-3.35 GB, RAM estimate, "runs locally") that runs
`Install assistant` as a normal block, the Performance/Glass toggle, and five keys to know. One-time
inline hints follow (first alias, first failure, first long command). Status: Accepted (AQ-53, D-067).

Additions (Accepted, AQ-92 and AQ-82, D-069): the welcome text follows what the installed
milestone can do (no "`git status` teaches" before the git pack); one line names the palette and
`Show`, which opens panels; the five keys are Ctrl+Shift+P, F1, Tab, Ctrl+. and `?`. More one-time
hints: the first chooser, the first Destructive confirm, the first needs-input chip and the first
Ctrl+C in the input (AQ-77), all replayable with `Help`.

---

## 7. External programs

D-046's order: native wrappers first; programs without a wrapper run captured; programs that need a
real console open in a **separate window**. **None of these is a terminal.** The captured route
reads bytes from pipes and turns them into text lines; the separate-window route hands the program
to Windows' own console host, outside xTerminal (D-044).

### 7.1 Three routes, one decision function

```mermaid
flowchart TB
    A["BoundCommand needs an external tool"] --> W{"Native wrapper command?"}
    W -->|yes| M["Query / changing runs in machine formats<br/>(porcelain v2 -z, MSBuild logger, MTP JSON-RPC, --format json)"]
    W -->|"no: Run program"| P{"Program profile: mode"}
    P -->|"captured (default)"| C["Captured: pipes, hidden per-child console,<br/>text pipeline, stdin line in the block"]
    P -->|separate| K["Separate window: real console shown by the<br/>default terminal application; exit code recorded"]
    C -->|"block action: Run #n InSeparateWindow"| K
```

| Route | Used by | stdout / stderr | stdin | Status |
| --- | --- | --- | --- | --- |
| Machine | Wrappers | Raw bytes to parsers | Closed | Decided (D-046) |
| Captured | `Run <program>`, `Run` (project), unknown programs | Decoded, normalised `TextOutput`, tagged Out/Err | Line box in the block | Decided (D-046) |
| Separate window | Profile `mode: separate`, `InSeparateWindow`, block action, `Open window` (plain console in Here) | Not captured | The real console | Decided (D-046); names and details Accepted (AQ-22, D-067); `Open window` Proposed (D-070 spec) |

### 7.2 Process runner contract

The contract is in `Extensibility`; the OS-neutral layer (output text pipeline, profiles,
environment composition) is in Core; the Windows launcher (`CreateNoWindow`, job objects,
ctrl-signal) is in `Platform.Windows` behind `IProcessLauncher` (2.5, D-060).
Status: Decided (D-046: captured fallback and separate window); contract Accepted (AQ-20, D-067).

```csharp
public sealed record ProcessSpec(
    string Program, IReadOnlyList<string> Arguments,          // ArgumentList, never a joined string
    FolderPath WorkingFolder,
    IReadOnlyDictionary<string, string?>? Environment = null, // on top of base + session overlay + profile
    Encoding? Encoding = null,                                // stdout, stderr and stdin
    bool AllowInput = false, string? Purpose = null);

public interface IProcessRunner
{
    ValueTask<MachineRun> QueryAsync(ProcessSpec spec, CancellationToken ct);       // read-only; runs in Preview too
    IRunningProcess StartCaptured(ProcessSpec spec, CancellationToken ct);         // text pipeline; via Effects when changing
    ValueTask<ProcessExit> RunInSeparateWindowAsync(ProcessSpec spec, CancellationToken ct);
}

public interface IRunningProcess : IAsyncDisposable
{
    IAsyncEnumerable<OutputChunk> Output { get; }      // normalised text events, tagged Stdout/Stderr
    PipeReader RawStandardOutput { get; }              // for wrappers that parse bytes
    ValueTask WriteLineAsync(string line, bool secret = false);   // newline from the profile
    ValueTask CloseInputAsync();
    ValueTask StopAsync(StopLevel level);              // Graceful | Interrupt | Kill (the ladder)
    Task<ProcessExit> Exited { get; }                  // exit code, mapped status, duration, lingering processes
}
```

### 7.3 The captured host (Windows)

**Launch.** Status: Accepted (AQ-20, D-067), pending spikes S-01 to S-04.

| Step | Choice | Why |
| --- | --- | --- |
| Resolve | PATH + PATHEXT from the **session's environment snapshot** (base environment + overlay, below), or an explicit path | Per-session environment overlay |
| Arguments | `ProcessStartInfo.ArgumentList` only. `.cmd`/`.bat` run via `cmd.exe /d /s /c`, with arguments escaped by one documented, tested rule for cmd.exe (the post-"BatBadBut" escaping language runtimes use); only what that rule can't express (newlines) is refused, with an explanation. So `npm install "react@^18"` works. A profile may map a known shim to its real program (`npm` → `node <npm-cli.js>`). `.ps1` runs via `pwsh -NoProfile -File` when present. | PowerShell's argument-passing lesson (prior-art.md §1.6); npm, npx, pnpm, yarn and code are `.cmd` shims |
| Console | Pipes + `CreateNoWindow`: Windows gives each child its own **invisible** console. xTerminal **never reads, renders or parses** it; it exists only because Windows creates one. `StartDetached` is rejected for console tools because console grandchildren may pop windows. | process-hosting.md option A |
| Job | `StartSuspended` → assign to a **per-command job object** → resume. The per-command job does **not** have `KILL_ON_JOB_CLOSE`; it is terminated only by Stop, Stop All, closing the Console or exiting the app. .NET 11's `KillOnParentExit` (itself a shared kill-on-close job, process-hosting.md §5.3) is the single app-level crash backstop, and per-command jobs nest under it. | Nothing escapes Stop; build servers survive the block that started them; one backstop, not two |
| Completion | A captured command completes when its **root process exits**, followed by a bounded drain of the pipes (default 250 ms, a setting), never on pipe EOF alone. Descendants still running (build servers, `npm run dev` children) are reported ("2 background processes still running: VBCSCompiler") and left alive unless the user presses Stop or the profile says `killLingering`; their later output is dropped. | Grandchildren that inherit the pipe would otherwise keep a block running forever |
| Lifetime | Profile `lifetime`: `attached` (default for console tools), `detached` (GUI-subsystem programs, detected from the PE header, plus entries such as `code`), `separate` (separate window). Detached and separate-window programs are created outside the backstop job (breakaway, with a separate non-killing job so Stop still works). Their block completes at launch ("Started Visual Studio Code, pid 1234") with a Stop action. They outlive xTerminal (AQ-60, D-067). | `Run code .` must not wait for the editor or die with xTerminal by accident |
| Reading | stdout and stderr read **concurrently** (Jupyter's deadlock) as raw chunks, never `OutputDataReceived` (line-based, swallows prompts and `\r`) | process-hosting.md §5.1 |
| Encoding | Explicit: UTF-8 by default, per-program override (OEM/ANSI) in the profile, for stdin as well as stdout and stderr; the profile's `newline` (default `\r\n`) ends stdin lines. Never .NET's default, which comes from the parent's console code page, and a GUI app has none. | process-hosting.md §5.1 |
| Environment | Base environment + session overlay + profile `env` + the injected set for this route (7.5) | Below |

**Base environment.** xTerminal is long-lived (single instance, often tray-resident), so it never
reuses the environment it was launched with. `IEnvironmentSource` (2.5) rebuilds a new session's
base from the registry: machine and user variables, expanded, with PATH joined the way Explorer
joins it. Variables of the launching process are kept only through an explicit allowlist, and a
scrub list in the shipped `programs.json` defaults removes known IDE and host variables (MSBuild
and `DOTNET_` host and SDK-resolver variables set by Visual Studio, Rider or `dotnet run`). On
`WM_SETTINGCHANGE` "Environment" (an installer changed PATH), open Consoles show "Environment
changed outside xTerminal: Refresh"; `Refresh environment` is a session-state command, so the
snapshot rules of 5.3 apply, and it invalidates the PATH program cache used by completion.
Status: Accepted (AQ-20, D-067).

**Paths.** Status: Accepted (AQ-20, D-067).

| Case | Rule |
| --- | --- |
| UNC Here with a cmd-routed program (`.cmd`, `.bat` shims) | cmd.exe refuses a UNC current folder and silently falls back to the Windows folder. xTerminal refuses with an explanation and offers `InSeparateWindow`; it never runs the program in the wrong folder. |
| Here longer than `MAX_PATH` | .NET handles it; a child that isn't long-path aware may not. Spike S-15; fallback: the 8.3 short path if one exists, otherwise refuse with a clear error. |
| Offline share, VPN down, unplugged drive | Nothing touches the file system synchronously on the input path. Session restore validates Here asynchronously with a timeout and falls back to the nearest existing parent or Home, saying so in the first block. The git and .NET status items do the same. |
| Junctions and symbolic links | `IFileQueries` and `IEffects` never traverse reparse points by default; the preview lists them as "link, not followed". |
| git "dubious ownership" (`safe.directory`) | The git wrapper maps the failure to an `ErrorItem` whose suggestion is `Trust repository` (Modifies; it edits the global git config). |
| Watching large or remote trees | Change-feed rules in 6.5. |

**Output text pipeline** (pure functions, unit-tested on recorded bytes):

```mermaid
flowchart LR
    R["Raw chunk reads<br/>(stdout, stderr concurrently)"] --> D["Stateful decoder<br/>(per stream, per encoding)"]
    D --> E["Escape stripper: CSI, OSC, DCS,<br/>APC, PM, SOS, two-byte ESC<br/>removed whole, never interpreted"]
    E --> N["Line normaliser: CRLF/LF end a line;<br/>lone CR = next text replaces the line;<br/>BS deletes one char; TAB kept;<br/>other C0 dropped"]
    N --> S["Line store; partial last line<br/>published immediately"]
    S --> DET["Detectors on completed lines<br/>(D-026: file(l,c), URLs, stack frames)"]
    DET --> V["TextOutput with link spans<br/>(+ Diagnostic items where canonical)"]
```

- The `\r` and `\b` rules are text normalisation: no cursor, no screen, no escape semantics. Forced
  progress bars collapse to one updating line.
- **Colour (N-04):** every escape sequence is stripped, and `NO_COLOR=1` is set. Colour in xTerminal
  comes from structured results and detectors. No SGR rendering is designed (AQ-21).
- stdout and stderr stay tagged but **stderr is not styled as an error** (ISE's git-in-red lesson);
  the exit code is the error signal.
- Conversion between structured items and bytes is always explicit (Nushell's lesson); there is no
  implicit "render a table into stdin".

**stdin and prompts.**

| Case | Behaviour |
| --- | --- |
| Line prompts (`y/N`, "Package name:") | The running block shows an input line; Enter writes the line plus newline. The partial last line is visible, so prompts without a newline show. |
| What is recorded | Nothing typed into a running program's stdin is persisted: the block shows each answer as `‹input›`, and it is never written to history, session restore, logs or AI context. This carries D-038's echo-off rule over to a world where xTerminal can't see echo state. |
| Masking | If the open line matches `password\|passphrase\|token\|PIN\|key` (editable in the profile), the box is masked. Every stdin line also has a "mask this input" toggle, because a pattern misses prompts such as localised ones. |
| "Waiting for input?" | After 3 s of silence with an open partial line, a labelled hint appears and the block enters NeedsInput (6.6, AQ-38). A guess, not a signal: a program that reads `CONIN$` directly never sees the line box, so the hint also offers `Run #n InSeparateWindow`. |
| End of input | "Close input (EOF)" action; also ladder step 1. |
| Single-key, full-screen or paging programs | Routed to a separate window by their profile, or `Run #n InSeparateWindow` on the block |
| Interactive CLIs that refuse or change behaviour without a console (`docker login`, `gh auth login`, `npm init`, `npm create`) | Routed before the run by `programs.json` entries with `args`, from the S-01/S-02 matrix of daily CLIs. A few profile detectors recognise well-known non-TTY refusal messages; the block then offers "Run in separate window" and "Always for this", which writes a user override to `data\programs.json`. The Docs say plainly that captured runs behave as the tool does in CI. Accepted (AQ-87, D-069). |
| Tools that assume non-interactive defaults on a pipe | Profile `note` (e.g. `npx` assumes `--yes`); the approval card repeats it for AI runs |

### 7.4 Program profiles: one table (D-048)

Routing, lifetime, environment, encoding, exit-code maps, extra arguments, concurrency keys and the
shipped classification patterns live in **one** data file, `programs.json`. Defaults ship in
`app\defaults`; user overrides live in `data\programs.json`; packs and modules add entries. User
grants ("always allow") never go here; they go to the policy store (8.4). Status: Accepted (AQ-23, D-067).

```jsonc
[
  { "program": "git", "encoding": "utf-8", "concurrency": "git:{RepoRoot}",
    "env": { "GIT_PAGER": "cat", "GIT_TERMINAL_PROMPT": "0", "GIT_FLUSH": "1",
             "GIT_ASKPASS": "{askpass}", "SSH_ASKPASS": "{askpass}", "SSH_ASKPASS_REQUIRE": "force",
             "GIT_EDITOR": "\"{bridge}\" edit", "GIT_SEQUENCE_EDITOR": "\"{bridge}\" edit",
             "GCM_MODAL_PARENTHWND": "{hwnd}" },
    "queryEnv": { "GIT_OPTIONAL_LOCKS": "0" },
    "readOnly":    [["status"], ["log"], ["diff"], ["show"], ["branch", "--list"]],
    "denyArgs":    ["--output", "-o", "--ext-diff", "--exec", "--textconv"],
    "destructive": [["push", "--force"], ["push", "-f"], ["reset", "--hard"], ["clean", "-f"]] },
  { "program": "robocopy", "successExitCodes": [0, 1, 2, 3, 4, 5, 6, 7] },
  { "program": "vim|nvim|nano|less|more|diskpart|top", "mode": "separate" },   // with a file, less/more/nano/top translate (AQ-80)
  { "program": "rm",                                                          // when on PATH (Git for Windows usr\bin, expected, verify; MSYS; coreutils): always permanent
    "destructive": [["-r"], ["-R"], ["-rf"], ["-fr"], ["-f"], ["--recursive"]],
    "note": "permanent: bypasses the Recycle Bin; Delete is undoable" },
  { "program": "ssh", "mode": "separate" },                                  // D-051
  { "program": "netsh|python|node|pwsh|cmd", "whenNoArguments": true, "mode": "separate" },  // REPLs; other interactive CLIs: AQ-87
  { "program": "dotnet", "args": ["fsi"], "mode": "separate" },
  { "program": "code|devenv|notepad", "lifetime": "detached" },
  { "program": "sudo", "mode": "separate", "note": "until tested" },
  { "program": "python", "env": { "PYTHONUNBUFFERED": "1", "PYTHONUTF8": "1" } },
  { "program": "winget", "appendArgs": ["--disable-interactivity"] },
  { "program": "npx", "note": "assumes --yes when stdin is a pipe" }
]
```

| Field | Used by |
| --- | --- |
| `mode` (`captured` default, or `separate`), `whenNoArguments`, `args` | Routing (ISE/Eshell lesson: route instead of refusing; any fixed list is partial, so it's user-editable) |
| `lifetime` (`attached`, `detached`, `separate`), `killLingering` | Process lifetime and block completion (7.3) |
| `env`, `queryEnv`, `encoding`, `newline`, `appendArgs` | Every captured or machine launch of that program; `queryEnv` only for read-only wrapper queries |
| `readOnly`, `denyArgs`, `destructive` | Shipped classification for `Run <program>` (8.4). Shipped `destructive` patterns cover the common deleting tools that can be on PATH (`rm` with recursive or force flags), so `Run rm -rf build` gets the inline Destructive confirm with its Invocation preview (3.8; Accepted: AQ-23, D-067). `readOnly` patterns are **argument-aware**: any argument in `denyArgs` (writes a file, runs another program) drops the match to Modifies, so `git diff --output=x` is not read-only. |
| `concurrency` | The concurrency key for `Run` lines that match no `readOnly` pattern (5.3) |
| `successExitCodes` | Block state |
| `{askpass}`, `{bridge}`, `{hwnd}` | Replaced at launch with helper paths and the main window handle |

### 7.5 Environment injection

| Variable | Value | Why | Status |
| --- | --- | --- | --- |
| `GIT_PAGER` | `cat` | No pager, ever | Accepted (AQ-23, D-067) |
| `GIT_TERMINAL_PROMPT` | `0` | Turns an invisible-console prompt hang into a fast error | Accepted (AQ-23, D-067) |
| `GIT_ASKPASS`, `SSH_ASKPASS` | Full path of `xterminal-askpass.exe`, **no arguments** (git and ssh run it with the prompt as its only argument) | In-block prompt | Accepted (AQ-24, D-067) |
| `SSH_ASKPASS_REQUIRE` | `force` | Askpass even without DISPLAY (spike S-03) | Accepted (AQ-23, D-067) |
| `GIT_EDITOR`, `GIT_SEQUENCE_EDITOR` | `"…\xterminal-bridge.exe" edit` (git runs the editor through its shell, so an argument is fine) | Opens the file in the Editor (D-059), waits | Accepted (AQ-24, D-067) |
| `GIT_OPTIONAL_LOCKS` | `0`, for wrapper queries only | `git status` never takes `index.lock`, so status refreshes can't collide with writes or trigger a refresh loop | Accepted (AQ-28, D-067) |
| `GCM_MODAL_PARENTHWND` | Main window HWND | Credential Manager dialogs parent to xTerminal; `GCM_INTERACTIVE` left unset so its GUI works | Accepted (AQ-23, D-067) |
| `PYTHONUNBUFFERED`, `PYTHONUTF8` | `1` | Prompts flush; UTF-8 before Python 3.15 | Accepted (AQ-23, D-067) |
| `GIT_FLUSH` | `1` | Live streaming | Accepted (AQ-23, D-067) |
| `NO_COLOR` | `1` | Plain text | Accepted (AQ-21, D-067) |
| `TERM`, `FORCE_COLOR` | Not set | Keeps tools on their pipe defaults; forcing brings cursor sequences | Accepted (AQ-21, D-067) |
| `XTERMINAL_BRIDGE_PIPE`, `XTERMINAL_BRIDGE_TOKEN` | Pipe name and a **per-block** token | Helper callbacks correlated to the block | Accepted (AQ-24, D-067) |

**Routes.** The injected set applies to the captured and machine routes only. Separate-window
programs get the base environment, the session overlay and the profile `env` without the askpass,
editor, bridge and GCM variables, because those point at an in-block channel that doesn't exist
there.

### 7.6 Cancellation ladder

```mermaid
stateDiagram-v2
    [*] --> Running
    Running --> InputClosed: Stop / Ctrl+C: close stdin
    InputClosed --> Signalled: after 500 ms: bridge ctrl-signal<br/>(CTRL_C to group 0 of the child's own console)
    Signalled --> Killed: after 3 s, or a second Stop:<br/>TerminateJobObject (whole tree)
    InputClosed --> Exited: process exits
    Signalled --> Exited: process exits
    Killed --> Exited
    Exited --> [*]
```

- Timings are settings. The signal step relies on each `CreateNoWindow` child having its **own**
  console, so group 0 reaches only that command's tree (spike S-02). Fallback: `CreateNewProcessGroup`
  + CTRL_BREAK; second fallback: skip straight to the job.
- Wrappers use the same ladder; git gets the graceful steps so it can clean up `index.lock`.
- `.cmd` shims (`npm run dev`) put cmd.exe in the tree, which is expected (untested) to ask
  "Terminate batch job (Y/N)?" on the invisible console, so for them the ladder may always end in
  the job kill. Spike S-02 checks it; a profile shim mapping (7.3) avoids it.
- The block shows "Stopping… [Force stop]" so the user can skip ahead.
- Status: Accepted (AQ-20, D-067).

### 7.7 Separate-window escape hatch, Editor handoff and helper executables

**Separate window (D-046, D-051).**

| Aspect | Design | Status |
| --- | --- | --- |
| Entry points | Profile `mode: separate`; `Run diskpart InSeparateWindow`; the `Run #n InSeparateWindow` action on every captured block; `Open window` (a plain console in Here). The word Console is reserved for the panel (D-057). `Run #n InSeparateWindow` starts the program again from the beginning; on a run whose effective safety is Modifies it says so first (AQ-87). | Accepted (AQ-22, D-067); the Modifies warning Accepted (AQ-87, D-069); names Proposed (D-070 spec) |
| Launch | No redirection, `CreateNoWindow = false`, no `UseShellExecute`. The GUI parent has no console, so the child gets a new one, shown by the user's default terminal application (Windows Terminal on Windows 11). **Never** launched through `wt.exe`. Created outside the backstop job with its own non-killing job, so Stop works (7.3). | Decided (D-046); details Accepted (AQ-22, D-067) |
| Block | Running, "in a separate window", "Bring window to front", exit code when it closes (spike S-05) | Decided (D-046) |
| Hold | Profile option `hold: true` launches via `xterminal-bridge hold -- prog args`, which prints `[exit code N] Press any key` and returns the same code, so short-lived windows don't vanish. Off by default. | Accepted (AQ-22, D-067) |

**Editor handoff.** Everything that needs a file edited calls one service of the Editor module
(D-059): the bridge's `edit` mode (git's editor), `Edit`, `EditTextAsync` for long text and
the review card of AI-written commands (8.6).

```csharp
public interface IEditorService            // in Extensibility; implemented by the Editor module
{
    ValueTask<EditorOutcome> OpenAsync(FilePath path, EditorLink? block, CancellationToken ct,
                                       TextLocation? at = null);  // Saved | Aborted; at = line and column
}
```

`TextLocation` (line, optional column) lets every item with a location open the built-in Editor at
the line, which already has "go to line". Whether code locations open in the built-in Editor or in
an external editor through a command template (`code -g {path}:{line}:{col}`) is one setting
(Accepted, AQ-86, D-069).

The Editor keeps a file's encoding and line endings: one shared `ITextFileCodec` detects them
(BOM, UTF-16 heuristics, UTF-8 validity, then the profile's or the system ANSI code page; original
end-of-line kept) and is used by `View`, the Compare and Diff views and the Editor. The Editor
saves with the detected encoding and line endings unless the user changes them, and shows both in
its status bar. For the git bridge it writes back byte-compatible UTF-8 and never adds a BOM.
Standalone launch outside a Console (Explorer, other tools) is AQ-59. Status: Decided (D-059: own
module, also standalone); service and codec Accepted (AQ-51, D-067).

**Helpers and IPC.** Status: Accepted (AQ-24, D-067), except the elevated helper's
existence, Decided (D-052).

| Helper | Role | Channel | Surface and security |
| --- | --- | --- | --- |
| `xterminal-askpass.exe <prompt>` | Shows an in-block prompt (masked when the prompt asks for a secret) in the block that launched the program, prints the answer | **Child channel**: one named pipe per app run (current-user ACL) + a **per-block token** from the environment | Exactly two requests exist on this channel: `askpass` and `edit`. A child holding a token can only ask a question **shown in its own block**. The server checks that the client process belongs to that block's job. Tokens are revoked when the block ends. The answer is never logged. |
| `xterminal-bridge.exe edit <file>` | Opens the file in the Editor linked to the block (commit message, rebase todo) and blocks until Save (exit 0) or Abort (exit 1) | Child channel | Same as above |
| `xterminal-bridge.exe ctrl-signal <pid>` | Started with `DETACHED_PROCESS` (or calls `FreeConsole` first, since a process can be attached to only one console), then `AttachConsole(pid)`, `SetConsoleCtrlHandler(NULL, TRUE)`, `GenerateConsoleCtrlEvent(CTRL_C, 0)`, exit | None (exit code) | Started only by the process host, only for processes in the caller's job tree |
| `xterminal-bridge.exe hold -- cmd` | Separate-window hold wrapper | None | n/a |
| `xterminal-bridge.exe mcp` | stdio MCP server bridged to the running app's **control pipe** | Control pipe + token from `data\run\control.json` | Only while the MCP server is enabled (AQ-33); invoker = MCP client |
| `xterminal-elevated.exe` (D-052) | Runs privileged operations from a **fixed catalog** (below); exits when idle | **Elevated pipe**, created by the app with `FILE_FLAG_FIRST_PIPE_INSTANCE`, ACL'd to the launching user's SID; the pipe name and a one-time nonce go on the helper's command line, and both ends verify the peer PID (`GetNamedPipeClientProcessId` / `ServerProcessId`); spike S-14 for over-the-shoulder UAC | No plugin code ever loads elevated; commands never send code; every operation and result logged to `data\logs\elevated.log` and the main log |

```mermaid
sequenceDiagram
    participant G as git (captured child)
    participant B as xterminal-bridge edit
    participant X as xTerminal (child-channel server)
    participant E as Editor module (IEditorService)
    G->>B: run with path to COMMIT_EDITMSG
    B->>X: connect pipe (name + block token from env): edit {path}
    X->>E: OpenAsync(path, linked to the block)
    E-->>X: Saved or Aborted
    X-->>B: ok / abort
    B-->>G: exit 0 / 1
```

**Elevated catalog (D-052; Accepted: AQ-25, D-067):** `FileCopy`, `FileMove`,
`FileDelete` (Recycle Bin or permanent), `CreateDirectory`, `WriteFile`, `RegistrySet`,
`RegistryDelete`, `SetMachineEnvironmentVariable`, `ServiceStart`, `ServiceStop`,
`ServiceConfigure`, and `RunProcess`. Typed, versioned with the app; plugins can't extend it.
Together, `RunProcess`, `WriteFile`, `RegistrySet` and `ServiceConfigure` amount to arbitrary admin
code execution, so the catalog limits accidents, not what an attacker can do. In v1, elevated
`RunProcess` uses only the separate-window route (no capture), which avoids a second process host
at high integrity (jobs, stop ladder, stdin and askpass across integrity levels). `RunProcess` is
further narrowed to programs that commands declare (AQ-25 option (a), D-067).

All helper messages are length-prefixed JSON with source-generated serializers. The helpers inherit
the child's invisible console but never need it.

### 7.8 Native wrappers (D-046)

**Data tiers** (structured-tools.md): (1) in-process library or API, (2) a child process writing a
**documented machine format**, (3) text meant for humans. No wrapper command is designed around
tier 3; tier 3 appears only in the captured fallback. This design reads tier 2 as an "API" in
D-046's sense, because git and builds work better that way (hooks, credential managers, sparse
repositories, the SDK/runtime coupling of in-process MSBuild). Status: Accepted (AQ-26, D-067).

Every wrapper module has the same shape; each part is behind its own interface (D-048):

```mermaid
flowchart LR
    LOC["Tool locator<br/>(git.exe, dotnet, hostfxr)"] --> RUN["Runner<br/>(IProcessRunner, machine formats)"]
    RUN --> PAR["Parsers<br/>(pure, fixture-tested)"]
    PAR --> DOM["Domain records + item types + value types"]
    DOM --> CMD["Task-named commands (D-049)<br/>with safety, preview level, undo"]
    CMD --> ALI["Spelling pack + program profile"]
    DOM --> UIP["Status items, live panels (*.UI)"]
```

**First wrappers and modules, in order** (N-06; Accepted: AQ-27, D-067): Files and
Navigate, git (D-020 scope), .NET project/build/test/run, NuGet (its own `IModule`, sharing the
.NET namespace's helpers), System (D-059). winget (COM API, Windows TFM), npm and pip (`--json` /
`--format json`) later, each its own module. A program earns a wrapper when it keeps showing up in
the AQ-76 "had to leave xTerminal" issues or in captured runs the owner works around, and it has a
machine format (AQ-27).

**Files** (the core of D-044): `Navigate` (`core.navigate`; keywords `Up`, `Back`, `Home`;
D-053), `List` (`files.list`; `Tree`, `IncludeHidden`), `View` (`files.view`), `Find`
(`files.find`: a bare word or pattern searches names), `Copy` and `Move` (`files.copy`,
`files.move`: files and folders, destination required; own recursive copy with `CopyFile2`
progress; links not followed by default), `Rename` (`files.rename`), `Delete` (`files.delete`:
files and folders to the Recycle Bin; the `Permanently` option, or a target without a Recycle Bin,
makes it Destructive, 3.6), `Create folder` (`files.create-folder`), `Open` (`files.open`), `Edit`
(`editor.edit`, opens the Editor), `Compare` with two paths (`files.compare`), `Find program`
(`core.find-program`: where a program on PATH comes from), and `Clear` (`console.clear`, a view
operation, AQ-84; `Show cleared` brings the blocks back). All writes go through `ctx.Effects`,
giving exact preview and undo. Names and ids: Proposed (D-070 spec).

- **Content search** (Accepted, AQ-85, D-069): `Find "pattern" [In <folder>]
  [Matching <PathPattern>] [Regex] [CaseSensitive]` (`files.find-text`): a quoted token searches
  contents (4.2). ReadOnly, declares `ReadsContent`, skips binary files, `bin`, `obj` and offline
  placeholders by default, and streams `TextMatch` items (path, line, column, preview) grouped by
  file. Their location converts to `FilePath`, so open-at-line (AQ-86) and Explain apply. An empty
  name search offers the content search in its footer. `.gitignore` awareness arrives with the
  git module (M2).
- **Finding `data\`:** `Show diagnostics` shows its path, with an "Open data folder" action that
  runs `Open <path>` (10.2); there is no separate command.

- **Cloud placeholders** (OneDrive, Dropbox): `FileEntry` carries `IsCloudPlaceholder` and
  `IsOffline` (from the recall-on-access, recall-on-open and offline attributes) and the view shows
  a cloud badge. File queries never open placeholder content unless the command declares
  `ReadsContent`; its preview then states "would download N MB". Icons, sizes and AI context never
  hydrate a file.
- Reparse points are not followed by default (7.3); errors go through `IFileErrorExplainer` (3.9).

**Git** (D-020): git CLI only, porcelain v2 `-z` and NUL-separated formats; LibGit2Sharp not used
in v1 (licence review of libgit2's GPLv2 linking exception, lag behind libgit2). Installed Git for
Windows is required and not bundled; `Show diagnostics` explains how to install it. Status:
Accepted (AQ-28, D-067).

| D-020 item | Command (id) | git invocation | Items |
| --- | --- | --- | --- |
| Branch and status in the status bar | Status item fed by `Status` (`git.status`) | `--no-optional-locks status --porcelain=v2 -z --branch --show-stash` (debounced by the change feed; spike S-12) | `RepoStatus`, `GitChange` |
| Changed-files panel | `Status` (Changes tab of `Show repository`) | same, with `--no-optional-locks` | `GitChange` |
| Stage, unstage | `Stage`, `Unstage` (`git.stage`, `git.unstage`), with paths or a location such as `src\a.cs:3` for one hunk | `add -- <paths>`, `restore --staged -- <paths>` | Plan + `GitChange` |
| Commit | `Commit "msg"` (`git.commit`) commits **staged** changes only; with nothing staged it says "nothing staged" and offers `Stage`, never an empty commit. Without a message the Editor opens | `commit -F <tempfile>` (hooks and GCM work) | `Commit` |
| Diffs | `Compare` (`git.compare`: no path for the working changes, one path against the last commit) | `diff --no-color` (patch parse) | `DiffDocument` |
| Log graph | `Show commits` (`git.show-commits`) | `log -z --format=%H%x00%P%x00%an%x00%aI%x00%s` (graph computed in-app) | `Commit` + graph view |
| Branches | `Switch main` (`git.switch`), `Create branch` (switches only with a `Switch` option, AQ-88), `Delete branch`, `Rename branch`, `Show branches` | `switch`, `branch -d` / `-m`, `for-each-ref --format` | `GitBranch` |
| Stash | `Stash`, `Unstash`, `Show stashes` | `stash push/pop/list` | `GitStash` |
| Conflicts (beyond D-020; AQ-88) | `GitChange` kind Unmerged with "Open" and "Mark Resolved" (= `Stage`); merge, rebase (n/m) or cherry-pick in progress shown in the status item and a Git-panel banner with `Continue` and `Cancel` (AQ-96) | porcelain v2 `u` lines; git's state files; `rebase/merge --continue/--abort` | `GitChange`, `RepoStatus` |

**.NET project and build** (D-009 priorities: project awareness, smart CLI, rich output, AI with
.NET context). Out-of-process only; never in-process MSBuild (it ties the app to "SDK ≤ app
runtime"). Status: Accepted (AQ-29, D-067).

| Capability | Mechanism | Items |
| --- | --- | --- |
| Project awareness | Upward search for `.sln`, `.slnx`, `.csproj`, `global.json`; `dotnet msbuild -getProperty:… -getItem:PackageReference` JSON, cached by file timestamps; SDKs via hostfxr environment info | `ProjectInfo`, `SdkInfo`, status item |
| `Build` | `dotnet build -tl:off -v:m -clp:NoSummary;ForceNoAlign;DisableConsoleColor -logger:XTerminal.MSBuild.Logger.dll;pipe=<name>`; the logger forwards JSON lines. The minimal console logger stays on and is captured in parallel; its canonical `file(l,c): error CODE` lines are parsed only when no logger events arrive, and deduplicated otherwise. `-p:ErrorLog=<tmp>.sarif,version=2.1` is a second structured source for compiler diagnostics that needs no custom DLL. If the logger assembly can't load, MSBuild is expected to refuse to build at all (spike S-07), so that failure is detected and the build re-run without the logger. Binlog only with `KeepLog` (it contains environment variables). Build-server reuse is kept or turned off by measurement, and the dotnet profile documents the choice. | Per-project progress lanes, `Diagnostic` |
| `Test` | Optional `Matching <TestFilter>`, the keyword `Failed` (re-run the failed tests) and `Changed` (OP-09); a `TestResult` converts to a `TestFilter`, so `Test Matching ‹name›` and `Test Failed` are ordinary actions (AQ-89). MTP projects (detected from `global.json` / `DOTNET_TEST_RUNNER`): build, then the server-mode JSON-RPC client per test app, live; fallback: the captured text summary plus exit code, flagged tier 3 (`--report-trx` needs a package most MTP projects don't have). VSTest: `--logger trx` into a temp folder, parsed at the end. | `TestResult` |
| `Run`, `Watch` (project readings) | Captured (it's the user's program, so it gets a stdin line); Watch gets a status item from text lines (tier 3, flagged fragile). A GUI project is `detached` (7.3). `Run` takes `Profile <name>` (a `launchSettings.json` profile, `--launch-profile`) and `Environment NAME=value` for that run only, both shown in the strip. `Watch` sets dotnet watch's restart-on-rude-edit environment variable (name to verify) instead of needing a key press. Follow mode (6.3) keeps live logs readable. Accepted (AQ-29, D-067). | `TextOutput` |
| `Clean`, `Publish`, `Restore`, `Create project`; SDKs in `Show system` | CLI with JSON where available | Diagnostics, `SdkInfo` |
| Raw `dotnet …` completion | `--cli-schema` plus `dotnet complete` | Completion items |

**NuGet** (its own module, a provider of the package commands, 3.1): `Find package`, `Add`,
`Remove`, `Show packages` (`Outdated`, `Vulnerable` options), `Update` (`Update All`), via `dotnet package search/list --format json`
(respects `nuget.config`). Package-id completion answers from the local cache and the global
packages folder; online search of nuget.org sends typed prefixes off the machine, so when it
happens is part of AQ-63. CLI search for private feeds. `Remove` and `Update` check the package id against the project's references. `Add` snapshots the project file for undo. NuGet.Protocol not
used in v1 (no API stability promise). Status: Accepted (AQ-27, D-067).

**System** (D-059): `Show system` (`PropertiesItem`s from `ISystemInfoSource`: hostname, OS
edition and build, kernel, compositor, CPU, GPU and driver, memory, disks, displays, uptime, .NET
runtimes and SDKs) and `Show usage` (AQ-98; `SeriesPoint` stream from `IResourceSampler`, plus
top processes; `Interval` option). Both declare their platforms (D-060). Status: Decided (D-059);
command shapes Accepted (AQ-27, D-067).

---

## 8. AI subsystem

### 8.1 Structure: one harness (D-004, D-008, D-010, D-058, D-062)

```mermaid
flowchart LR
    subgraph AIM["XTerminal.Ai: the one harness (D-062)"]
        FAC["IAssistant facade<br/>(chat, ? fuzzy command, Explain, write a command)"]
        Q["Request queue<br/>(interactive first, chat next, background last)"]
        CTX["Context builder<br/>(target Console + named Consoles)"]
        SL["Command shortlist<br/>(search index)"]
        TL["Tools: search_commands, get_help, search_docs,<br/>run_command, read_block (+ MCP tools)"]
        CS["Conversation store"]
        MM["Model manager"]
        MCPC["MCP client"]
    end
    CHAT["IChatClient pipeline<br/>(logging, redaction middleware)"]
    LS["XTerminal.Ai.LlamaSharp<br/>Gemma 4 E2B-it GGUF (D-010)"]
    LANG["Language (M2)"]
    RUN["Runner (M3): policy, preview, approval"]
    FAC --> Q --> CTX --> CHAT
    FAC --> CS
    FAC --> SL
    CHAT --> TL
    TL -->|"command line"| LANG --> RUN
    MCPC --> TL
    CHAT --> LS
    MM --> LS
```

| Element | Design | Status |
| --- | --- | --- |
| One harness | AI Chat, `?` fuzzy commands, inline actions (Explain) and AI-written commands are surfaces on one harness: one pipeline, one safety path, one model and one request queue. Plugins reach it only through `IAssistant`. The queue's "background" tier holds only long work the user started (drafting a command with `Create command ... With Assistant`); nothing enters the queue without a user action (D-063). | Decided (D-062); queue tiers Accepted (AQ-30, D-067) |
| Backend seam | `Microsoft.Extensions.AI.IChatClient`; LLamaSharp + Gemma 4 E2B-it GGUF is the only backend for now. Other backends (Ollama, OpenAI-compatible, cloud) are deferred; the seam keeps the door open. | Decided (D-010, D-062) |
| Backend capabilities | What `IChatClient` lacks lives on an app-level `IAssistantBackend`: constrained completion with a per-request grammar (`SupportsGrammar`, `CompleteConstrainedAsync`), load, unload, offload choice. | Accepted (AQ-30, D-067) |
| Placement | In-process for v1, backend assembly loaded lazily; the seam keeps a sidecar process possible if crashes or memory pressure appear. | Accepted (AQ-30, D-067) |
| Model manager | Catalogue (id, URL, SHA-256, size, RAM estimate, licence) shipped as a **data pack** (D-030 layer 1), so a moved download doesn't need an app update. Before downloading: a free-space check (model + 10%). Download into `data\models` (relocatable, D-040) as a normal progress block, to `*.partial` with HTTP range resume, through the system proxy with default credentials; a hash mismatch deletes the partial file and explains. `Install assistant <file.gguf>` registers a file the user already has (hashed; "user-supplied, unverified" when not in the catalogue), and a custom download URL is a setting. Each failure (hash, 401/403/404/429, too large for RAM) maps to an `ErrorItem` with a next step. Load on first use, unload after idle (D-022), Vulkan/CPU/partial offload chosen from detected VRAM with an override (spike S-10); the text-only model without the vision projector by default. Never bundled. "Disable AI" switch. | Decided (D-010, D-040: local model, data folder, never bundled); rest Accepted (AQ-30, D-067) |
| Graceful degradation | No model or weak hardware: every AI surface shows "Set up the assistant"; nothing else changes (D-004). The index chooser (4.3) works without a model. A `?` line with no model ready opens the index chooser for the text after `?`, with "Set up the assistant" (or, before M3, "not in this version") as the last row, so the advertised hint never dead-ends; no model call is involved (D-063). | Decided (D-004); `?` fallback Accepted (AQ-13, D-067) |
| Chat | **One shared AI Chat panel** with several conversations (new, history) (D-058). Conversations live in an app-level `IConversationStore` (list, new, open), each recording the Consoles it referenced; persisted under `data\ai\conversations\` with the history redaction rules. Retention and restore details: AQ-54. | Decided (D-058); store and persistence Accepted (AQ-54, D-067) |

### 8.2 Context from structured blocks

D-008's "read the visible screen and the scrollback" becomes "read the Console's blocks" (AQ-47).

| Rule | Detail | Status |
| --- | --- | --- |
| Scope | The target Console (the focused or last-focused one, fixed when a turn starts), plus Consoles named in the conversation ("in the Logs console...") and blocks the user shares explicitly. A `Clear` marks where the default context of that Console starts; blocks shared or named explicitly still count (AQ-84). | Decided (D-038, D-058); clear boundary Accepted (AQ-84, D-069) |
| Session facts | Here, git branch, detected project and SDK | Accepted (AQ-30, D-067) |
| Per block | Canonical command, Here, state, duration, summary, item counts by type, first N items as compact JSON from the item schema, **all** `ErrorItem`, `Diagnostic` and `PlannedChange` items, captured text tail-truncated. Full results are fetched on demand with `read_block`. | Accepted (AQ-30, D-067) |
| Budget | Newest blocks first; older blocks reduced to one line. Small prompts for a small model. The chat shows what the AI saw ("3 blocks from app, 1 from Logs"); a `?` proposal shows the same as a "used: Here, #12-#14" line, clickable to the redacted context (AQ-90). | Accepted (AQ-30, D-067); `?` line Accepted (AQ-90, D-069) |
| Redaction | `Secret`/`[Sensitive]` values, anything typed into a program's stdin and secret prompt answers never enter context; a redaction middleware strips token-like strings before inference. | Decided (D-038); patterns Accepted (AQ-50, D-067) |

### 8.3 Commands as tools, sized for a ~2B model

A 2B model can't hold hundreds of tool schemas, and llama.cpp converts only a flat subset of JSON
Schema to grammars (no nested `$ref`, no `anyOf` with `properties`, no number bounds; prior-art.md
§4). So the assistant gets **five flat tools** and acts by **writing command lines in xTerminal's
own syntax**. Status: Accepted (AQ-30, D-067), which also reconciles this with the
per-command calls sketched in `proposals/ai-harness.md`.

| Tool | Input | Output |
| --- | --- | --- |
| `search_commands` | `query: string` | Top ≤ 8 descriptors from the search index (commands, library), in default words: template, summary, safety, one example |
| `get_help` | `command: string` | Generated help for one command, with examples |
| `search_docs` | `query: string` | Top doc passages with page ids, which the answer cites as clickable links (D-061) |
| `run_command` | `commandLine: string` | The block summary (section 8.2), after the approval policy |
| `read_block` | `blockId: string` | A block summary, or more items of it |

- **The loop is the harness's own, not MEAI function invocation.** Each step, the orchestrator asks
  the model for exactly one JSON action `{ "tool": ..., "argument": ... }`, constrained by a grammar
  generated for that request through `IAssistantBackend.CompleteConstrainedAsync`. Whether
  LLamaSharp's `IChatClient` adapter emits tool calls for Gemma 4 at all is checked by spike S-10,
  but the design doesn't depend on it.
- **A grammar alternative per shortlisted id.** Inside the grammar, `run_command`'s argument is
  one of the shortlisted ids: its command word; its kind word if it has one, which is then
  **required**, optional kinds included; that command's role, option and keyword words; and
  values, with shape patterns where a shape has one (BlockRef `#\d+`, quoted text, numbers with
  units), otherwise free strings. A plain reading appears only if its own id was shortlisted, and a
  line that binds to an id outside the shortlist (`Delete feature` binding `files.delete` when only
  `git.delete-branch` was shortlisted) is a **tool error**, never an approval card. User-only
  commands (3.4) are never in the shortlist or grammar, and are refused if called anyway.
- **The model works in default words** (C13). The shortlist, `get_help`, `search_docs`, OP-13
  examples and the grammar use default words only, and no spellings are sent. A one-line
  **glossary of the user's renames** (`line = branch`, `Changes = Status`) is added to the prompt,
  so requests phrased in the user's words are understood. The eval set runs once, in default
  words.
- **The user sees their own words** (D-072). Every proposal is re-rendered from its unbound id
  form in the user's words, with explicit kind words (4.10), before it fills the input (`?`) or
  appears on an approval card; this keeps D-063's "propose the real command, not the alias". In
  chat prose, code spans that parse as command lines are re-rendered the same way.
- `run_command`'s argument goes through the **same language and runner** as typed input:
  candidates, binding diagnostics, safety, preview, approval, history, teaching, undo, with
  invoker = AI. There is no second execution path to secure.
- A binding error is returned to the model as a tool error with the diagnostics, so it can fix the
  line (up to 2 retries) before anything reaches the user. A step limit and token budget bound
  every request. The harness waits for unknown existence checks, with a timeout, before
  classifying a result; a remaining tie comes back as a tool error listing the explicit forms
  (4.3), and the cross-word hints of 4.1 come back the same way (`Add file.cs` → `Stage file.cs`;
  `Run` on a test project → `Test`). Both count toward the 2 retries.
- Status: the five tools and one execution path Accepted (AQ-30, D-067); the per-id grammar,
  default-word prompting and re-rendering Proposed (D-070 spec, C13).

**Per-command schemas still exist.** One exporter turns any descriptor into a flat schema (one
property per parameter: string with description, `enum`, `number`/`integer`, `boolean` for option
flags; domain values as strings parsed by their value type). It is used by the MCP server, by
`registry/query` over RPC and by generated docs, keyed by id with parameter names as properties.
Every per-command call from those clients becomes an unbound id form (4.10) and runs through the
same path.

### 8.4 Safety, approval and preview-before-approve (D-012, D-038, D-050, D-052)

```mermaid
flowchart TB
    S["BoundCommand from the AI"] --> E{"Effective safety = max(static,<br/>classifier, profile patterns for Run)"}
    E -->|"Destructive or Elevated"| ASK["Preview (strongest fidelity),<br/>then always ask"]
    E -->|Modifies| ASKP["Preview, then ask"]
    E -->|ReadOnly| PROV{"Provenance trusted?<br/>(Core, BuiltIn, or a plugin / script /<br/>extension the user marked trusted)"}
    PROV -->|no| ASK2["Preview, then ask"]
    PROV -->|yes| AL{"Allowed by the policy store?"}
    AL -->|yes| AUTO["Run without asking"]
    AL -->|no| ASK3["Preview, then ask"]
```

**One policy store.** Everything that decides "may this run without asking" lives in
`data\policy.json` (schema-backed, one Settings page and `Show permissions`), written only
through `ISafetyPolicy.Grant(...)`, which refuses Destructive and Elevated and which the AI can't
call. `programs.json` keeps only the shipped classification (`readOnly`, `denyArgs`,
`destructive`), never user grants.

| Section of `policy.json` | Holds |
| --- | --- |
| `trustedSources` | Plugins, scripts and extensions the user marked trusted (`Trust plugin X`, `Trust command Y`) |
| `allowedCommands` | The D-038 allowlist: the implicit rule "every trusted `ReadOnly` command" plus explicit user exceptions (removals and additions), keyed by command id, so renaming never changes what auto-runs (4.10) |
| `allowedRunPatterns` | Read-only `Run` patterns added by "Always allow" |
| `allowedMcpTools` | MCP tools allowed to run without asking (8.7) |
| `peerGrants` | Per-peer RPC permissions (9.4) |

| Rule | Status |
| --- | --- |
| The D-038 allowlist is the rule "trusted ReadOnly" plus user exceptions, user-editable. Built-in read-only commands added by an update follow the rule, and `Show updates` lists newly auto-runnable commands; they are auto-allowed by the rule (AQ-32, D-067). For `Run <program>`, profile `readOnly` patterns (argument-aware through `denyArgs`) count as allowed and `destructive` patterns force "always ask"; an unmatched external counts as Modifies. | Decided (D-038); rule form Accepted (AQ-32, D-067) |
| **Provenance floor:** self-declared safety of plugins, scripts, extensions and especially AI-written scripts is not trusted for auto-run until the user marks that source trusted. | Accepted (AQ-32, D-067) |
| **Preview before approval (D-050):** every approval card, in the block and in the AI Chat, shows the command text as the user would type it, in the user's words with explicit kind words and the default words beside any renamed ones (4.8), each resolved argument (as in the strip), effective safety with the reason, and the preview at the best fidelity available, labelled per provenance (3.5). `AttentionNeeded` fires. Approve / Edit (opens the text in the input editor) / Deny. | Decided (D-050, D-012) |
| Just before an approved run, the preview digest is checked again; a difference re-asks (3.5). | Accepted (AQ-05, D-067) |
| The card can add a **read-only** `Run` pattern ("Always allow `git log *`"), checked against `denyArgs` so it can't cover `git log --output=x`. Pre-approving `Modifies` commands for the AI would amend D-012 and is **not** offered. | Decided (D-012); Accepted (AQ-31, D-067) |
| Destructive and elevated commands can never be allowlisted. | Decided (D-012, D-038, D-052) |
| Prompts raised during an AI run go to the user, never to the model. | Accepted (AQ-06, D-067) |

### 8.5 Assistant surfaces

All surfaces are on the one harness (D-062) and follow `proposals/ai-harness.md` §8 (Proposed).
`?` is the only **free-text** trigger in the input line (D-063). Named AI commands and result
actions (`Explain #n`, `Create command ... With Assistant`) are explicit, user-initiated
invocations of the surfaces D-062 lists, not automatic calls; this reading is recorded as a wording
clarification in 11.3 (AQ-47).

| Surface | Trigger | Behaviour | Memory | Status |
| --- | --- | --- | --- | --- |
| Fuzzy command | A Console line starting with `?` (D-063); the only trigger, no hotkey, never automatic | The AI **fills the input** with a proposed command and a one-line rationale; the strip interprets it; you press Enter or edit. You see and learn the real command. Logged in the Console's history. A Modifies proposal with an Exact or Described preview gets `Preview` appended by the harness, and the rationale names the safety (AQ-90). | None; "Continue in chat" starts a new conversation seeded with the exchange | Decided (D-063) |
| AI Chat panel | Typing in the one shared chat (D-058) | Conversation with tool use over the target Console and named Consoles. Proposed commands appear as approval cards; executed ones become real blocks in the target Console, badged "by assistant". | Per conversation | Decided (D-058) |
| Inline actions | `Explain #n`, Explain on an `ErrorItem`, `Diagnostic` or `TestResult` (D-008, D-009); user-initiated actions. "Ask AI to fix" on a `Diagnostic` is Explain with its source span, whose answer may propose a command line through the normal approval card or the input line (AQ-91) | A small popover next to the item, with "Continue in chat" | None | Decided (D-008); popover Accepted (AQ-30, D-067); Fix Accepted (AQ-91, D-069) |
| Write a command | `Create command <Name> With Assistant "description"`, or from the chat | Section 8.6 | Per task | Decided (D-050); name Accepted (AQ-48, D-067); one-word form Proposed (D-070 spec) |
| Ghost text | None from the model: it is only called through `?` and explicit AI actions (D-063); history and library ghost text stay (4.9) | n/a | n/a | No AI ghost text: Accepted (AQ-68, D-067) |

### 8.6 AI-written script commands (D-050)

```mermaid
sequenceDiagram
    participant U as User
    participant A as Assistant
    participant S as Scripting (Roslyn)
    participant E as Editor (review)
    U->>A: Create command Tidy With Assistant "clean bin and obj under a folder"
    A->>A: shortlist APIs; draft C# against XTerminal.Extensibility (template + API summary + doc metadata)
    A->>S: compile with the banned-API check (diagnostics only, nothing loaded)
    S-->>A: diagnostics (up to 3 fix rounds)
    A->>E: source + descriptor card (name, parameters, declared safety, examples, warnings)
    U->>E: review, edit, Approve
    E->>S: save to data\commands\ai\Tidy.cs, compile, validate docs, load (provenance AiScript)
    S-->>U: block "New command: Tidy" + Help + Try with Preview
```

Declared safety in a script **can't be verified**: the banned-API check (9.3) makes accidental
direct writes a compile error, but in-process C# can still do anything through reflection. A
script must carry the same doc metadata as any command (summary, parameter summaries, at least one
example) before it can be saved (D-061). AI-written commands start untrusted: whenever the AI wants
to run one, it asks, whatever the declared safety, until the user marks it trusted, and the
approval card shows the source. Status: Accepted (AQ-32, D-067).

### 8.7 MCP (D-030)

| Direction | Design | Status |
| --- | --- | --- |
| Client | Configured servers (`settings.json` → `mcp.servers`). Each tool is registered as a descriptor `mcp.<server>.<tool>` with `Typable = false`, offered to the assistant only (its name doesn't follow D-045), and runs through the normal runner: a block "assistant used *tool* from *server*", history, Activity, policy. A call always asks, except a tool that declares `readOnlyHint`, comes from a server the user marked trusted, and is in `allowedMcpTools`. A tool with `destructiveHint` always asks, even if allowed (D-012, D-038). Broader allowlisting would amend D-012 and is not offered (AQ-31). | Decided (D-030, D-012); policy Accepted (AQ-33, D-067) |
| Server | `xterminal-bridge mcp` bridges stdio to the control pipe and exposes the five tools (and optionally per-command schemas) with invoker = MCP client, under the same policy and RPC permissions. Off by default. | Decided (D-030); default Accepted (AQ-33, D-067) |
| SDK | The MCP SDK must pass a licence check under D-011. | Decided (D-011) |

---

## 9. Extensibility

### 9.1 Layers (D-030, D-032)

| Layer | Contributes | Isolation | Load / unload | Status |
| --- | --- | --- | --- | --- |
| 1. Declarative packs (JSON + media) | Themes, vocabularies and spelling packs, library packs, keybinding sets, program profiles, completion data for external programs, pulse rules, layouts, settings defaults | None needed; never code | Hot reload | Decided (D-030): first version |
| 2. Out-of-process extensions over `xtp/1` = **the IDE control API** | v1: commands (descriptor JSON) returning core item kinds, progress, prompts, pulses, notifications. Later capabilities: completion, previews, undo tokens, custom items with declarative views (3.11). No live UI. | Separate process; clearest GPL boundary | Started on first use; restarted with backoff | Decided (D-030): first version; staging Accepted (AQ-58, D-067) |
| 3. In-process plugins | Everything modules can do: commands, value types, item types, views, panels, status items, settings, providers, undo actions | None; full trust (D-032 warning) | Loaded at startup; non-collectible; restart to update; safe mode disables (10.9) | Decided (D-032); timing Accepted (AQ-34, D-067) |
| 4. C# script commands | Commands and spellings only (no UI, no item, value or undo types of their own; 9.3) | None; full trust | Collectible load context, best-effort unload; hot reload on save | Decided (D-030, D-047); timing and mechanism Accepted (AQ-34, AQ-35, D-067) |
| MCP | AI tools in and out | Process | n/a | Decided (D-030) |

**Timing.** D-030 says layers 3 and 4 come "later". D-032 makes built-ins use the layer-3 API, and
D-047/D-050 make scripts central. This design therefore:
- builds and uses the **plugin API from day one** (built-ins compile against it; it carries a
  *preview* label);
- keeps third-party loading of layers 3 and 4 in the "later" slot D-030 gives them, with script
  commands as the **first** later item (D-050's AI-written commands depend on them);
- keeps that order: the adopted roadmap opens script commands in M3, with the assistant (AQ-34,
  AQ-70, D-067).

### 9.2 Modules and plugins

```csharp
public interface IModule
{
    ModuleInfo Info { get; }                                  // id, version, required API version
    void Register(IModuleBuilder b);
}
public interface IModuleBuilder
{
    IModuleBuilder AddCommands(Assembly assembly);            // attribute scan
    IModuleBuilder AddValueType<T>(IValueType<T> type);
    IModuleBuilder AddItemType<T>(string typeId, Action<ItemTypeBuilder<T>> configure);
    IModuleBuilder AddProvider<TProvider>(TProvider provider);     // e.g. IBuildProvider
    IModuleBuilder AddUndoAction<T>() where T : IUndoAction;       // type id for the journal
    IModuleBuilder AddSettingsSection<T>(string name, JsonTypeInfo<T> info);   // with metadata (D-056)
    IModuleBuilder AddAliases(string resourceName);              // spelling packs and vocabulary rows (4.5)
    IModuleBuilder AddProgramProfiles(string resourceName);
    IModuleBuilder AddDocs(string resourceFolder);                // Markdown pages, indexed at load (10.10)
    IModuleUiBuilder? Ui { get; }                             // null when headless: views, panels, status items
}
```

| Rule | Design | Status |
| --- | --- | --- |
| Folder | `data\plugins\<id>\plugin.json`: `{ id, version, apiVersion, targetFramework, entry, displayName, publisher }` plus the assembly and private dependencies | Decided (D-032: plugins folder) |
| Isolation | One `AssemblyLoadContext` per plugin with `AssemblyDependencyResolver`. Shared assemblies (`Extensibility`, `Extensibility.UI`, Avalonia, `Microsoft.Extensions.*.Abstractions`) always resolve from the default context so types unify. | Decided (D-032) |
| Compatibility | Same API major, minor ≤ host; `targetFramework` not newer than the host runtime; otherwise listed as incompatible with the reason. | Decided (D-032: versioned API) |
| Lifecycle | Not collectible (UI objects make unloading unreliable): update or removal takes effect after a restart. Loaded at startup with reflection; startup cost is measured, and lazy loading (with a descriptor cache keyed by assembly hash and host API version) is added only if measurements need it. | Accepted (AQ-35, D-067) |
| Failure | A command exception fails only its block. A plugin that throws during `Register` is disabled with a notification; the app still starts. Faults outside awaited calls are handled by crash recovery (10.9). In-process code must not use fire-and-forget tasks or `async void`; the plugin guide says so. | Decided (D-032: no crash isolation); rest Accepted (AQ-35, D-067) |
| Missing contributors | Anything that references an unavailable command, panel, item type or undo type (a disabled or incompatible plugin, a removed script) is **kept, never deleted**, and shown as a placeholder: a "Panel from plugin X (disabled: needs API 2.x)" tile in layouts, library, spelling and keybinding rows with an "unavailable" badge. Undo refuses with the reason. All of them are listed in `Show diagnostics`; after an update, `Show updates` lists disabled plugins and scripts that need recompiling. | Accepted (AQ-35, D-067) |
| Trust | First load shows the full-trust warning and records consent; provenance Plugin. | Decided (D-032) |
| Licence | In-process plugins are a combined work under GPL-3.0; the plugin guide says so. Out-of-process extensions are the route for other licences. | Decided (D-032, D-011) |
| Distribution | Drop a folder in, or `Install plugin <zip or folder>` (user-only; `Uninstall plugin` removes it); no gallery; manual updates like the app (D-031). | Accepted (AQ-35, D-067) |

### 9.3 Script commands (D-047)

| Aspect | Design | Status |
| --- | --- | --- |
| Format | Ordinary `.cs` files in `data\commands\` (AI-written in `data\commands\ai\`) with command classes using the same attributes and base types as plugins. No new dialect, no top-level script syntax: one model from a 20-line script to a plugin. | Decided (D-047) |
| Compile | `Microsoft.CodeAnalysis.CSharp` compilation into an assembly, **not** `CSharpScript` (each evaluation leaks an assembly, roslyn#41722). References: the reference assemblies of the pinned runtime plus an `Extensibility` reference assembly, shipped in `app\ref\` (copied from the SDK's ref pack at build time; a few MB, MIT), and installed plugins' public assemblies. The self-contained app has implementation assemblies only, so compiling against them is the fallback (spike S-06). Portable PDBs are embedded, with source paths mapped to `data\commands\*.cs`, so exceptions show file and line. | Accepted (AQ-35, D-067) |
| Banned APIs | For Script and AiScript provenance, xTerminal's compile step makes it an error to call `System.IO` write and delete APIs, `System.Diagnostics.Process`, `Microsoft.Win32.Registry`, `DllImport`/`LibraryImport`, `Assembly.Load*` or reflection `Invoke`. Writes go through `ctx.Effects`, processes through `ctx.Processes`, so previews stay honest (3.5). A symbol walk in our own compile step, no extra dependency. | Accepted (AQ-35, D-067) |
| Load | One **collectible** `AssemblyLoadContext` per compiled version. Scripts contribute only commands and spellings: `AddItemType`, `AddValueType` and `AddUndoAction` from a Script or AiScript context are rejected with a clear diagnostic, so completed blocks, the journal and the registry hold only core and module types. Unloading is best effort: each compiled script is a few KB, so a new version loads into a fresh context and an old one that can't unload is left; after N reloads a "restart to reclaim memory" hint appears. A script that needs its own types becomes a plugin. | Accepted (AQ-35, D-067) |
| Cache | `data\cache\scripts\<hash>.dll`, keyed by source hash, API version and compiler version. Startup never loads Roslyn when nothing changed. | Accepted (AQ-35, D-067) |
| Packages | No NuGet references in v1 (would need restore). Scripts needing packages become plugins. | Accepted (AQ-35, D-067) |
| Errors | Compile errors, banned-API errors and missing doc metadata produce a notification and a `Show scripts` block (all script commands, errors first) with clickable `Diagnostic`s. Doc metadata stays mandatory (D-061); `Create command` pre-fills the summary and one example, so it is never an obstacle. | Accepted (AQ-35, D-067) |
| Authoring | `Create command <Name>` creates the file (one word; on an existing word the scaffold asks for a required kind word) and opens it in the Editor, with compile diagnostics. For IntelliSense in an external IDE it also writes a `commands.csproj` referencing the `XTerminal.Extensibility` reference assembly by path (`app\ref\XTerminal.Extensibility.dll`) until the package is published, then the package at the running app's API version (rewritten after an update); either needs an installed .NET SDK. xTerminal compiles the sources itself; a script folder can become a plugin unchanged. | Accepted (AQ-35, D-067) |
| Calling commands | `ctx.Commands.RunAsync(bound)` by typed class or id; root invoker inherited (section 3.8). A text line in a script (`ctx.Run("Delete bin")`) is parsed with **default words only**, which are a stable contract (C4, C8). | Accepted (AQ-06, D-067); text lines Proposed (D-070 spec, C8) |
| C# REPL (D-009, lower priority) | Not a script command (stateful submissions). Later, as an out-of-process REPL host so Roslyn scripting's leak ends with that process. | Accepted (AQ-52, D-067) |

```csharp
// data\commands\CleanOutputs.cs: `Clean outputs src` (Clean is a built-in word, so a kind word is required)
[Command("Clean", Kind = "outputs", Id = "scripts.clean-outputs", Safety = Safety.Modifies,
         Summary = "Moves bin and obj folders under a folder to the Recycle Bin.")]
public sealed class CleanOutputs : Command<FileEntry>
{
    [Argument(0)] public FolderPath Folder { get; init; } = FolderPath.Here;

    protected override async IAsyncEnumerable<FileEntry> RunItemsAsync(
        CommandContext ctx, [EnumeratorCancellation] CancellationToken ct)
    {
        await foreach (var dir in ctx.Files.FindFoldersAsync(Folder, ["bin", "obj"], ct))
        {
            await ctx.Effects.DeleteAsync(dir, DeleteMode.RecycleBin, ct);   // preview + undo for free
            yield return dir;
        }
    }
}
```

### 9.4 Out-of-process extensions and the IDE control API (D-007, D-030)

**One protocol, two roles** (D-030). `xtp/1` is JSON-RPC 2.0; "extension" and "control client" are
capability sets declared in `initialize`, so the IDE door and the extension system can't drift
apart. Everything else in this section (framing, transports, method set, library, version
window, permissions) is Accepted (AQ-58, D-067).

- **Wire shape:** LSP-style framing, over stdio for extensions xTerminal starts and a named pipe for
  clients that connect (an IDE, the MCP bridge). Library: StreamJsonRpc (MIT) with the
  System.Text.Json formatter and source-generated contexts. Messages are **domain DTOs**
  (descriptors, BoundCommand data, items), never mirrors of internal objects.
- **Staged by capability flags.** Each method is a versioned contract kept forever (9.5), so v1 is
  small; later capabilities are added without breaking v1 peers.

| Method / notification | Direction | Purpose | In |
| --- | --- | --- | --- |
| `initialize` / `initialized` / `shutdown` | both | Protocol version, capabilities, identity, token | v1 |
| `registry/registerCommands` | peer → host | Contribute descriptors (parameters typed text, number, bool, choice) | v1 |
| `command/execute { invocationId, commandId, args, here }` | host → extension | Run a contributed command | v1 |
| `result/items`, `result/progress`, `result/message` | extension → host | Stream results (core item kinds), keyed by invocation id | v1 |
| `user/confirm`, `user/ask` | extension → host | Inline prompts in the block | v1 |
| `session/list`, `session/run { console, text or commandId+args }`, `session/cancel` | client → host | Control API: run commands in a named Console; `text` uses default words only, `commandId+args` is the id form (4.10) | v1 |
| `block/get`, `block/items` (paged), `block/subscribe` → `block/event` | client ↔ host | Structured results and the same block events the UI consumes | v1 |
| `events/subscribe` | client → host | The status stream (M7), attention events included | v1 |
| `registry/query` | peer → host | Discovery, including commands hidden on this platform and why | v1 |
| `pulse/raise`, `notify` | peer → host | Edge pulse and notifications (D-017) | v1 |
| `$/cancelRequest` | both | Cancellation | v1 |
| `command/preview`, `command/undo { token }`, `completion/provide`, `valueType/validate` | host → extension | Preview, undo, completion, validation | later |
| `registry/registerItemTypes`, `…/registerViews`, `…/registerAliases` | peer → host | Custom item types, declarative views, spelling packs and vocabulary rows for the peer's own ids (4.5) | later |
| `parse/explain`, `completion/get`, `session/create` | peer → host | Language services for an IDE; opening Consoles | later |

**Permissions** (D-030 requires a model from day one). Permissions govern what a peer can do
*through xTerminal*; an extension process already has the user's OS rights, and the docs say so.
v1 has three levels:

| Level | Grants | Extension default | Control client default |
| --- | --- | --- | --- |
| `read` | Read blocks, items, history and events (may include sensitive output) | Ask on first use | Ask on first connect |
| `run` | Request any command; everything except trusted ReadOnly goes through approval like the AI (3.8) | Ask | Ask |
| `contribute` | Register commands; prompts and notifications for its own commands | Granted at install (manifest) | Denied |

- Grants live in the policy store (`peerGrants`, 8.4) and are shown in `Show plugins` and
  `Show connections`. Destructive and elevated commands always ask, whatever the grants.
- **Transport:** the control pipe exists only while the control API is enabled (off by default,
  AQ-33); current-user ACL; pipe name and a random token in `data\run\control.json`, which
  `initialize` must present. Second-instance forwarding uses the separate, always-on instance
  channel (5.1), never the control pipe.
- **Extension manifest** (`data\extensions\<id>\extension.json`): id, version, `protocol: "xtp/1"`,
  launch command, declared commands (so palette and completion know them before the process
  starts), requested permissions. A crashed extension's running blocks fail with a clear error.

### 9.5 Versioning and compatibility

| Contract | Scheme | Promise | Enforcement | Status |
| --- | --- | --- | --- | --- |
| `XTerminal.Extensibility` (+ `.UI`) | SemVer on its own line ("API 1.4"); *preview* until third-party loading ships | Minors only add; a major may break after one major of `[Obsolete]`; `[Experimental("XT0xxx")]` for unstable APIs | From the slice that enables third-party loading: PublicApiAnalyzers, SDK package validation against the last shipped API, a compat test loading a plugin built against the oldest supported minor | Decided (D-032: versioned API); details Accepted (AQ-34, D-067) |
| `xtp` protocol | Integer major in `initialize` + capability flags | Additive within a major; unknown fields and notifications ignored; host supports current and previous major | JSON Schema; one contract suite against the in-process adapter and a real out-of-process sample extension | Decided (D-030: versioning and capability negotiation); support window Accepted (AQ-58, D-067) |
| Command ids, item type ids, value type names; shipped default words | Stable strings | Never reused; command ids never change after the first release (one tidy-up before it, C1); a changed default word stays accepted as a fallback (C4) | Registry tests | Accepted (AQ-03, D-067); amended, Proposed (D-070 spec, C1, C4) |
| Packs, settings, `programs.json`, vocabularies, layouts | `$schema` + version | Additive; breaking changes migrated on load | Schema and migration tests with old fixtures | Decided (D-019, D-030) |
| Saved data (history, restore state, journal, library, policy, conversations) | Format version per file | Migrated forward after a backup; never silently dropped; a build that finds a newer version opens that store read-only and says so (10.2) | Fixture tests, including torn and corrupt files | Accepted (AQ-43, D-067) |
| Helper IPC, MSBuild logger | Versioned with the app | Shipped together; logger tolerates older SDKs | Integration tests | Accepted (AQ-24, D-067) |
| .NET runtime | Pinned per release (D-029); move to .NET 12 LTS soon after it ships | Plugins built for net11.0 keep loading on a newer host | Manifest TFM check | Accepted (AQ-34, D-067) |

Rules for API authors: prefer abstract base classes and records with `init` over interfaces that
plugins implement; add interface members only as default members; never change an enum value's
meaning; expose no third-party types beyond section 2.3 rule 5.

### 9.6 Naming guidelines (D-045, D-049, D-070, D-072)

Commands are one word, normally a verb, followed by arguments (D-070); the words are default
labels in the Vocabulary (D-072, 4.5). Words stay plain English, with no abbreviations or jargon
(D-045). Status: Decided (D-070, D-072: principles); the word list below answers AQ-48's "approve
a short verb list" and is Proposed (D-070 spec); five word choices are open (AQ-96 to AQ-100).

**Approved command words.** There are 58. **Word spellings** are runnable one-word synonyms in the
built-in "synonyms" pack: each has exactly one target, none equals a command word, and none
equals a common program name. **Search-only** words find the command in the palette and index
but never run. Shell and tool habits (`ls`, `tree`, `cat`, `rm`, `cd`, `mkdir`, `grep`, `where`
...) are teaching-pack rows (4.5), not word spellings.

| Word | Meaning | Readings / kinds | Word spellings → this word | Search-only |
| --- | --- | --- | --- | --- |
| `List` | List a folder's contents (read-only) | Folder (Here by default); `Tree`, `IncludeHidden` | Dir | |
| `View` | Show a file's content, or a block in another form | File; BlockRef (`As Json`, `As Table`) | Read | Print |
| `Show` | Bring up a panel or a view of app, repository or machine state (read-only) | 29 kinds (below) | Display, Get | |
| `Status` | Repository state: branch and changed files | none | | |
| `Find` | Search by name (bare word, pattern) or content (quoted) | Path, Text; `program`, `package` | Search, Locate | Query |
| `Open` | Open in the default app; open a new window | Path; `window` | Launch, Start | |
| `Edit` | Open a file in the Editor; put a pending command's text in the input | File; BlockRef | | |
| `Approve` / `Deny` | Answer an approval card (user-only) | BlockRef | Allow, Accept / Reject | |
| `Navigate` | Change Here (D-053) | Folder; `Up`, `Back`, `Home` | | Go |
| `Create` | Make something that didn't exist | 7 kinds | New | Make, Init |
| `Copy` / `Move` / `Rename` | As in a file manager; `Copy #n` copies a block | Path(s) + destination; `Rename` kinds | Duplicate / none / Ren | Clone |
| `Delete` | Destroy a thing (Recycle Bin for files) | Path; `branch`, `alias`, `history` | Erase, Del | Remove (hint) |
| `Add` / `Remove` / `Update` | Put a package into a project, take it out, move it to a newer version (providers) | Package | none / none / Upgrade | Insert, Detach |
| `Install` / `Uninstall` | Add or remove something xTerminal uses (plugins, the assistant's model) | `plugin`, `assistant` | Setup / none | |
| `Stage` / `Unstage` | Mark changes for the next commit, or take them out | Path, Location | | |
| `Commit` | Record staged changes | Message | Checkin | |
| `Discard` | Throw away uncommitted changes to files | Path, `All` | | Reset, Revert |
| `Switch` | Make another variant current | Branch; `layout`, `mode`, `effects` | Checkout | Toggle |
| `Push` / `Pull` / `Fetch` | Exchange commits with a remote | none | | Upload, Download, Sync |
| `Stash` / `Unstash` | Put uncommitted changes aside, or bring them back | none / stash number | Shelve / none | |
| `Continue` / `Cancel` | Finish or cancel a merge, rebase or cherry-pick in progress (AQ-96) | none | none / Abort | |
| `Compare` | Show differences | none, Path(s), BlockRefs | | Diff, Fc |
| `Build` / `Clean` / `Publish` / `Restore` / `Test` | Project tasks (providers, D-049) | Project (Here by default); `Test`: `Matching`, `Failed`, `Changed` | Compile (→ `Build`) | Make |
| `Run` | Run a project, a program, or a block again (AQ-99) | none/Project, program word or executable path, BlockRef; `program`, `project` | Execute, Exec, Rerun, Restart, Retry, Repeat | |
| `Watch` | Run again on change; keep a block live (AQ-100) | none/Project, CommandLine, BlockRef | | |
| `Stop` | Stop running blocks; stop an outside process | BlockRef, `All`; `process` | Kill | |
| `Undo` | Reverse a journaled operation | none, BlockRef; `checkpoint` | Revert, Rollback | |
| `Clear` | Hide a Console's blocks (view only) | Console | Cls | |
| `Close` / `Focus` / `Gather` | Console and window control | Console name; `panels` | Exit, Quit / none / none | |
| `Set` / `Refresh` | Change a setting or environment variable / re-read the environment | Setting key, Assignment; `environment` | Configure, Config / Reload | Reset |
| `Import` / `Export` | Data in and out | kinds | Load / Dump | |
| `Save` | Keep blocks in My Library, or write them to a file (`To`) | BlockRef, range | Bookmark, Keep | |
| `Filter` | Filter and sort a block's items (OP-01) | `Last`, BlockRef | | Sort |
| `Share` | Share a block with the assistant (user-only) | BlockRef | | |
| `Collapse` / `Expand` | Fold a block to its header, or unfold it | BlockRef | Fold / Unfold | |
| `Help` | Help pages; with no argument, the welcome page and hints | CommandRef | Man | |
| `Explain` | Named, user-started AI action (D-062) | BlockRef, items, Path; `package` | | Why |
| `Trust` | Trust a plugin, script command or repository (user-only) | `plugin`, `command`, `repository` | | |

**Changes from the earlier verb list:**
- **Added:** `List`, `View`, `Status`, `Commit`, `Fetch`, `Unstash`, `Continue`, `Cancel`, `Test`,
  `Clear`, `Close`, `Focus`, `Gather`, `Refresh`, `Filter`, `Approve`, `Deny`, `Share`,
  `Collapse`, `Expand`.
- **Changed meaning:** `Save` now means keep a block, in My Library or a file, and no longer means
  commit; `Commit`, `View` and `List` move from "synonyms to avoid" to the list (C5); `Update`
  moves from machine-level software to packages, `Install` and `Uninstall` now cover what
  xTerminal itself uses, and updating xTerminal is `Show updates` (D-031); `Edit` no longer means
  "edit a value" (that's `Set`).
- **Removed:** `Use` and `Toggle`; `Reset` (no command uses it, and resetting a setting stays in
  the Settings UI, D-048); `Start`, now a spelling of `Open`; `Restart` and `Rerun`, now spellings
  of `Run`; `Check`, replaced by `Show updates`; `Abort`, now a spelling of `Cancel`.

**Command words with several readings.** Plain readings are told apart by shape (4.2).

| Word | Plain readings (by shape) | Kind words |
| --- | --- | --- |
| `Show` | none | `activity`, `aliases`, `assistant`, `branches`, `chat`, `cleared`, `commands`, `commits`, `connections`, `diagnostics`, `environment`, `files`, `history`, `library`, `notifications`, `packages`, `permissions`, `plugins`, `problems`, `project`, `repository`, `scripts`, `settings`, `shortcuts`, `stashes`, `system`, `tests`, `updates`, `usage` (29; 13 of them open a panel or a panel tab) |
| `Create` | none | `alias`, `branch`, `checkpoint`, `command`, `console`, `folder`, `project` |
| `Delete` | Path or Items → files and folders | `branch`, `alias`, `history` |
| `Rename` | Path + Word → file or folder | `branch`, `console`, `command` |
| `Open` | Path → default app | `window` |
| `Find` | Path (bare word, pattern) → names; quoted Text → contents | `program`, `package` |
| `Copy` | Path(s) + destination → files and folders; BlockRef → clipboard | none |
| `View` | Path → file content; BlockRef → the block in another form | none |
| `Edit` | Path → Editor; BlockRef → the pending command's text into the input | none |
| `Compare` | none → working changes; one Path → against the last commit; two Paths → files; two BlockRefs → runs | none |
| `Run` | none or project Path → project; Word or executable path → program (**the one recorded tie**); BlockRef → replay | optional `program`, `project` |
| `Watch` | none or project Path → watch; CommandLine (command-word head) → OP-08; BlockRef → live panel | none |
| `Set` | Word + value → setting; Assignment → environment | none |
| `Switch` | Word → branch | `layout`, `mode`, `effects` |
| `Import` / `Export` | none | `environment`, `settings`, `vocabulary` / `settings`, `diagnostics`, `vocabulary` |
| `Save` | BlockRef or range → My Library; `To <file>` → file | none |
| `Undo` | none / BlockRef | `checkpoint` |
| `Explain` | one subject: BlockRef, Items or Path | `package` |
| `Stop` | BlockRef, `All` | `process` |
| `Trust` / `Install` / `Uninstall` | none | `plugin`, `command`, `repository` / `plugin`, `assistant` / `plugin`, `assistant` |
| `Stage` / `Unstage` | Path or Location | none |
| `Add` / `Remove` / `Update` | Word → package (providers) | none |
| `Refresh`, `Gather` | none | `environment`; `panels` |

A scripted check over every reading (58 command words) found no duplicate (word, kind) pair and
exactly one overlap of plain readings, the recorded `Run` tie (Path vs Word); `Find` and `Watch`
are disjoint by the token rules of 4.2. Clash check against common folder names (`tests`,
`scripts`, `packages`, `docs`, `logs`, `data`, `src`, `tools`, `build`, `publish`, `history`,
`console`): `Show` has no plain reading, so its kinds never collide; the kinds on words with a
Path reading are rare folder names (`history` and `console` are the likeliest, and a collision
opens the chooser); `build`, `publish` and `test` are command words that resolve to the command,
with `Navigate <folder>` as the runner-up (C10).

**Multi-word exceptions: none.** `Check For Updates` and `Show What's New` became `Show updates`,
`Use Developer Environment` became `Import environment VisualStudio`, `Open Separate Window`
became `Open window`, `Set Up Assistant` became `Install assistant`, and `Run Tests For Changes`
became `Test Changed`. **Recorded non-verb command word: `Status`**, the target of D-070's own
example.

| Element | Rule | Analyzer |
| --- | --- | --- |
| Command word | One word, PascalCase, on the approved list above. Plugins and scripts can add words, with a warning. No multi-word names except recorded exceptions (none today). Error for built-ins, warning for plugins. | XT0101 |
| Kind word | One lowercase plain-English word: no abbreviation, no program or tool name. Declared only when needed (4.1). Defaults to the item noun. Unique within the command word. Not a role, special word, option or keyword of that word. | XT0102 |
| Dispatch | Distinct signatures. Ties only where recorded (`Run`), each side forcible. No duplicate (word, kind). Static `ConvertsFrom` checked per item type. No plugin plain readings on built-in words, and no plugin kinds on the unchecked-bare-word words (4.1). Out-of-process v1 commands on a shared word need a kind. Replaces `DefaultForVerb` (C6). | XT0103 |
| Options | Whole PascalCase words; positive booleans (`IncludeHidden`, not `NoHidden`); no single letters; not a role word, a kind word of the command word or a special word (`Last`) | XT0104 |
| Safety | Every command declares `Safety`; modifying commands need a preview path | XT0105 |
| Summary | Every command, parameter and item type has one (help, completion, AI, Docs) | XT0106 |
| Examples | Every command has at least one `[Example]` in default words, declaring its expected id; every example parses and binds against a fixture Here (D-061, 4.10) | XT0107 |
| Vocabulary | The validation of 4.5, at registry validation and when saving or importing the Vocabulary | XT0108 |
| User-only | Commands that approve, trust, install plugins or change the vocabulary declare `UserOnly` (3.4) | XT0109 |
| Item types | Serializable shape and a stable id | XT0201 |

The rules are checked by the registry validation test (10.7) for built-ins, and at load for
scripts and AI-written commands. They ship as Roslyn analyzers for plugin authors in the slice
that enables third-party loading (errors for built-ins, warnings for plugins).

---

## 10. Cross-cutting concerns

### 10.1 Settings (D-019, D-040, D-056)

| Aspect | Design | Status |
| --- | --- | --- |
| Files | Shipped defaults in `app\defaults\` (read-only, replaced on upgrade). The user's `data\settings.json` holds **overrides only**. Keybindings, the Vocabulary, program profiles, layouts and the policy store have their own files next to it so the main file stays readable; all are hot-reloaded and packable (except the policy store, which is never packable). | Decided (D-019, D-040); split Accepted (AQ-43, D-067) |
| Format | JSON with comments and trailing commas, System.Text.Json source-generated contexts | Decided (D-019) |
| One source of metadata (D-056) | Every setting is declared once in a typed section with attributes: type, default, range, description, category, live-preview flag. A **settings registry** (the same pattern as commands) feeds the settings panel, the published JSON schema, palette and settings search, generated docs and the AI's read-only view of settings. Plugin sections live under `plugins.<id>` with their own schema fragments. | Decided (D-056); mechanism Accepted (AQ-43, D-067) |
| Visual values | Every colour, size, radius, blur, density and motion value is a theme token, never hard-coded (D-056). | Decided (D-056) |
| Hot reload | Change feed (M11) → parse → validate → swap an immutable snapshot → `ISettingsSection<T>.Changed`. An invalid edit keeps the last good snapshot and shows a notification with the line number. A file that is invalid at startup follows the durability rules (10.2). | Decided (D-019); details Accepted (AQ-43, D-067) |
| Settings panel (R-017) | Generated from the registry: grouped, searchable, live preview of looks (D-056). Writes go through a small **comment-preserving JSON patcher** that edits only the changed value span (STJ doesn't round-trip comments) and refuses to write a file it couldn't parse. | Decided (D-019, D-056); patcher Accepted (AQ-43, D-067) |
| One way to change a setting | `Set <Key> <Value>` (`settings.set`) is the one way to change every setting except approval rules. Approval rules in `policy.json` are described in the settings registry (schema, docs, read-only AI view) but written only through `ISafetyPolicy.Grant` (8.4). `Set` is a normal command: a `SettingKey` value type (a word; dots allowed, 4.1) takes completion and validation from the settings registry; it is Modifies and reversible (the old value is journaled). The settings panel, palette rows ("Set …") and keybindings all bind it. Settings tagged `Security` (approval rules, policy, MCP, control API) are `AiVisible = false` for writes, so the AI can read but never change them. | Accepted (AQ-43, D-067); the name `Set` Proposed (D-070 spec) |
| Secrets | Never stored in settings. A platform secret-store seam (DPAPI) if credentials are ever needed. | Accepted (AQ-50, D-067) |

### 10.2 Persistence and the data folder (D-040)

```
xTerminal\                              (%LOCALAPPDATA%\Programs\xTerminal, per-user; location Provisional in D-040)
  app\                                  binaries, defaults, helpers, MSBuild logger, ref\ (script references), docs\ (10.10): replaced on upgrade
  data\                                 preserved on upgrade; uninstall asks before deleting
    settings.json  keybindings.json  vocabulary.json  programs.json  policy.json  settings.schema.json
    layouts\       named layouts (D-055)
    restore\       session restore: open layout, panels, sessions (name, Here, navigation, environment overlay), running blocks
    history\       history.jsonl
    library\       user entries, imported packs, AI-saved entries (JSON, D-018)
    undo\          journal.jsonl, blobs\
    ai\            conversations\ (D-058)
    commands\      script commands (*.cs), ai\
    plugins\<id>\  extensions\<id>\  packs\<id>\
    models\        GGUF files (relocatable)
    logs\          app-*.log, elevated.log, crash\
    cache\         scripts\, blocks\ (captured text beyond the cap), nuget\ (completion)
    backup\        copies taken before format migrations
    quarantine\    files that failed to parse at startup
    run\           instance.lock, startup phase sentinels, control.json (only while the control API is enabled)
```

| Store | Format | Status |
| --- | --- | --- |
| History, undo journal, library, conversations | JSONL / JSON with in-memory indexes; compacted at startup above a size limit. No SQLite (no native dependency). | Accepted (AQ-43, D-067) |
| Command library (D-018) | One search index over user snippets, the built-in curated library (written in descriptive syntax), community cheat sheets (licence-checked per source), history and AI-saved entries, each with a source label. Runnable entries are unbound id forms with typed placeholders keyed by parameter name (4.10), validated against the registry and shown in the user's words. A cheat-sheet line becomes a runnable template only if it resolves through the teaching spellings to such a template; the rest are reference-only results with the original text and "Translate with `?`" (AQ-95). A **Steps** entry is an ordered list of unbound id forms run as separate blocks, stopping at the first Failed or Cancelled one (AQ-79). `Save #n` on any block saves it (`Save #12-#15` saves a Steps entry). Shown in the Command Index's My Library tab; import/export as packs (with the user's Vocabulary spellings, D-072). | Decided (D-018: sources, one index, local storage, import/export; D-057: My Library tab); entry format Accepted (AQ-43, D-067); cheat sheets as reference-only Accepted (AQ-95, D-069); Steps entries Accepted (AQ-79, D-069); id forms Proposed (D-070 spec, C3) |
| Session restore (D-024) | Always: the active layout, its panels, and each Console's session with name, Here, navigation stack and environment overlay. Environment variables whose names match the redaction patterns (TOKEN, SECRET, KEY, PASSWORD, PAT) are restored as names only: the variable is **unset**, not empty, and the restored Console's first block lists such names with a "Set" action (AQ-42). Optional (setting, off by default): block results, capped, with the same redaction as history; when on, Problems and Test Results show the restored last results marked stale ("from yesterday 18:02") until the next build or test run (AQ-42). AI conversations are not part of it: they are persisted app-wide by the conversation store (AQ-54). Written on change, debounced. | Decided (D-024: session restore); content Accepted (AQ-42, D-067) |
| Caches | Rebuildable; safe to delete | Accepted (AQ-43, D-067) |
| Backup | `Export settings` and `Import settings`: a zip of `data\` (including `vocabulary.json`) without caches, models, logs and `run\`. | Accepted (AQ-43, D-067) |
| Finding the data | `Show diagnostics` shows the path of `data\`, with an "Open data folder" action. A Docs page, "What xTerminal keeps", is generated from this store list with retention and redaction notes (history, undo blobs, captured-text caches, conversations, the 30-day undo retention). Stores that hold user content get one clear command where they have none (history: `Delete history`, Destructive, with a preview and a confirm). | Accepted (AQ-43, AQ-48, D-067); names Proposed (D-070 spec) |

**Durability.** Status: Accepted (AQ-43, D-067).

| Risk | Rule |
| --- | --- |
| Torn JSON write (crash, power loss) | Every JSON write goes to a temporary file, then `File.Replace`, keeping a `.bak`. |
| Torn last line in a JSONL store | Readers drop a torn final line and log it. |
| A file that fails to parse at startup | Moved to `data\quarantine\<name>.<time>`; the app runs on `.bak` or the defaults, with a notification and an "Open file" action. The patcher never writes into a file it couldn't parse. |
| Format migration | Originals are copied to `data\backup\<fromVersion>\` first. |
| Downgrade (manual updates make rollbacks common, D-031) | Each file carries its format version; a build that finds a newer version opens that store read-only and says so, never downgrading it. |
| Two writers | Only the instance holding `data\run\instance.lock` writes shared stores (5.1). |

### 10.3 Logging and diagnostics

| Element | Design | Status |
| --- | --- | --- |
| Logging | `Microsoft.Extensions.Logging` abstractions with a small rolling file sink in `data\logs`; one logger scope per module and plugin | Accepted (AQ-43, D-067) |
| Metrics | `EventSource` counters: keystroke-to-paint, parse time, command start latency, items/s, queue lengths, frame times, process-host throughput, so standard .NET tools work on xTerminal itself | Accepted (AQ-44, D-067) |
| Commands | `Show diagnostics` (the app log, versions, startup phases, modules, plugins and extensions with load times, registry conflicts, helper and model state, missing tools such as git), `Export diagnostics` (redacted zip) | Accepted (AQ-48, D-067) |
| Network touch points | Model downloads, NuGet search, MCP servers, the manual check in `Show updates`. Each has a timeout and an offline state shown in the status bar; nothing on the input path waits for the network. All are listed in the docs and in `Show diagnostics`; per-item switches and an "Offline mode" master switch are part of AQ-63. | Accepted (AQ-63, D-067) |

### 10.4 Security

| Topic | Design | Status |
| --- | --- | --- |
| AI approval | Section 8.4 | Decided (D-012, D-038, D-052) |
| Other invokers | Section 3.8; RPC permissions section 9.4 | Accepted (AQ-06, AQ-33, D-067) |
| Secrets | `Secret` type and `[Sensitive]`; nothing typed into a program's stdin and no secret answer is ever stored; environment values set with `Set NAME=value` are `[Sensitive]` when the name matches the redaction patterns; user-editable redaction patterns (tokens, `password=`, connection strings, `--password` values in `Run` tails) applied before history, restore files, conversations, logs and AI context; history exclusion patterns | Decided (D-038: no-echo input never recorded); rules Accepted (AQ-50, D-067) |
| Build logs | Binlogs opt-in and deleted after reading (they hold environment variables) | Accepted (AQ-29, D-067) |
| Links | Ctrl+click opens; target shown first | Decided (D-038) |
| Images | Size and pixel caps before decoding | Accepted (AQ-45, D-067) |
| IPC | Four separate pipes with minimal surfaces: instance channel (one `open` message, always on, 5.1), child channel (askpass/edit, per-block tokens, job-membership check), control pipe (off by default; ACL + token + permissions), elevated pipe (first-instance flag, PID checks + nonce) | Accepted (AQ-24, D-067) |
| Elevation | Separate helper, fixed catalog, everything logged, idle exit, main app never elevated | Decided (D-052); lifetime and trust Accepted (AQ-56, D-067) |
| Plugins and scripts | Full-trust warning; provenance floor for AI auto-run; banned-API check for scripts; safe mode (10.9); library packs never execute embedded generators (navi-style `$ var:` lines are not run) | Decided (D-032); rest Accepted (AQ-32, D-067) |
| Unsigned elevated helper in a user-writable folder | D-040 (per-user, user-writable folder), D-042 (unsigned) and D-052 (elevated helper) together leave a residual risk: same-user malware can replace the helper, or patch `xTerminal.exe` and its DLLs in the same folder, and the UAC prompt shows "Unknown publisher" for the genuine and a replaced helper alike. A hash check before launch is only a corruption check, not a defence. The catalog limits accidents, not attacks (7.7). AQ-56 (accepted, D-067): at the first elevation the helper is installed into an admin-only folder and always launched from there; the residual risk is documented in SECURITY.md. | Accepted (AQ-56, D-067) |
| Privacy | No telemetry and no automatic crash upload are designed. Crash reports stay local (10.9). What may leave the machine, and when, is AQ-63. | Accepted (AQ-63, D-067) |
| VT-specific D-038 items | OSC 52, DECRQCRA and Kitty graphics no longer apply: nothing is interpreted (D-044) | Accepted (AQ-47, D-067) |

### 10.5 Accessibility (D-038)

Status: reduce motion and the high-contrast theme are Decided (D-038, D-054); real-control peers instead of D-038's custom terminal peer (AQ-47), the announcer and the key assignments are Accepted (AQ-17, D-067).

- Blocks, items, tables, trees and panels are real Avalonia controls with automation peers; no
  custom grid peer. Blocks are named "*command*, *status*, *summary*"; items expose their columns.
- The status stream feeds a **live-region announcer** ("Build failed, 3 errors"), with
  configurable verbosity; the interpretation strip is readable.
- Long captured text needs a text-range provider; whether Avalonia offers one is unconfirmed
  (spike S-09).
- Keyboard paths for everything: blocks (Ctrl+Up/Down), items (arrows), actions (Ctrl+., Shift+F10,
  Menu key), palette, panels (F6 cycles), HUD windows (``Ctrl+` `` hotkey, `Show <panel kind>`, `Focus`, the panel
  switcher, palette focus rules), pending prompts (6.1).
- Reduce motion turns pulses, GIFs and animations down to minimal (D-038, D-054). High-contrast
  theme built in. Text zoom applies everywhere. Strong glass keeps a minimum tint behind text so
  contrast never drops below accessibility levels (D-054).

### 10.6 Performance targets, redefined (D-022)

Same machine as D-022; AI excluded. Status: Accepted (AQ-44, D-067).

| Metric | Target |
| --- | --- |
| Warm start to input ready | < 500 ms (kept). Roslyn and the AI backend are never on the startup path; restore never waits on the network (7.3). |
| Keystroke to painted input with highlighting and strip (Performance mode) | < 16 ms median, < 33 ms p99 |
| Parse + classify per keystroke | < 2 ms |
| Completion popup from in-memory sources | < 50 ms; slow sources stream in |
| Enter to block visible with header | < 50 ms |
| In-process command start overhead (bind + policy + block) | < 5 ms; first item painted < 50 ms |
| Captured output | 50 MB/s ingest without UI freeze; Stop visibly takes effect < 300 ms; tree gone within the ladder timeout |
| Large result | A table at the 200k-item cap scrolls at 60 fps (virtualized); memory bounded by the caps (6.3) |
| `List` on 10k entries | First items < 100 ms; complete < 1 s |
| `Status` on a 10k-file repo | First items < 300 ms (spike S-12); status-bar refresh never blocks input |
| Cooperative cancellation of built-ins | < 200 ms |
| Idle memory (one Console, 500 blocks, AI and Roslyn not loaded) | < 150 MB (kept) |

### 10.7 Testing strategy

Replaces the VT-conformance, golden-screen and shell-integration lines in `process.md`.
Status: Accepted (AQ-46, D-067).

| Layer | Tests | Runs |
| --- | --- | --- |
| Language | Table-driven golden tests: input → tokens, classes, candidates, bindings, completion, diagnostics (every example in section 4.4). Round-trip: an id form rendered in default words and in renamed words parses back to the same form (4.10). Fuzzing: no throws, bounded time. | Windows and Linux, every PR |
| Registry validation | Every built-in descriptor: naming rules XT0101-XT0109 and XT0201 (summaries, examples that parse and bind to their declared id, safety, a preview path), platform declarations, flat AI schemas within the llama.cpp subset, spelling targets exist, `Format`/`Parse` round-trip in the invariant culture, the dispatch check of 9.6 (no duplicate word and kind, only recorded ties) | Every PR |
| Spelling packs | The Spike LANG corpus and the common-spellings list (AQ-80) kept as a regression test: each line resolves to its expected candidate or teaching entry; no pack row maps to a Destructive option | Every PR |
| Docs | Every example in descriptors **and** in shipped Markdown parses and binds to its declared id against a fixture Here; every F1 target and error id has a page (10.10) | Every PR |
| Commands | Through a test host: fake file system behind `IFileQueries` (including cloud placeholders, reparse points, volumes without a Recycle Bin), effect recorder behind `IEffects` (checks that Preview performs **no** writes and that undo restores snapshots), scripted fake process runner | Every PR |
| Engine | Runner pipeline with fake commands; block state machine; bind-time snapshot rules; preview digest check; undo preconditions; policy matrix per invoker and provenance as a decision table; live-view runs leave no trace | Every PR |
| Process host | Pipeline tests on recorded raw bytes (`\r` progress, prompts without newline, mixed encodings, escapes to strip, binary output). Windows integration with a purpose-built child program: prompts, ignores Ctrl+C, spawns grandchildren that keep the pipe open, opens `CONIN$`, writes OEM bytes; verifies job cleanup, block completion with lingering descendants, the ladder, separate-window mode, detached GUI launches, `.cmd` argument escaping, the base environment | Pipeline every PR; integration every PR on Windows runners |
| Wrappers | git: parser fixtures plus real temporary repos (hooks, conflicts, renames, non-ASCII paths, `safe.directory`, concurrent status and commit). dotnet: recorded logger streams, fixture projects for the logger route and its fallback, a localised (de-DE) MSBuild fixture (wrappers decide from codes and machine formats, never message text), MTP and VSTest runs, package list/search | Fixtures every PR; real tools nightly against the latest SDK |
| Protocol | One contract suite against the in-process adapter and an out-of-process sample extension; all messages validated against the JSON Schema | Every PR |
| API compatibility | PublicApiAnalyzers, package validation, oldest-minor plugin load test | Every PR, from the slice that enables third-party loading |
| Scripting | Compile/load cycles; banned-API errors; rejected type registrations; weak-reference unload check (reported, not gating); cache invalidation | Every PR |
| UI | Avalonia.Headless: view snapshots, virtualization, keyboard flows (including focus arbitration, Destructive confirmations and Ctrl+C in the input editor, AQ-77), automation names, Tiled/HUD layout round-trips, placeholders for missing contributors | Every PR |
| Data | Durability fixtures: torn JSONL lines, corrupt and newer-version files, migrations with backups; crash-recovery sentinels | Every PR |
| AI | Fake backend for orchestration, the JSON-action loop, shortlist, retries, approval and the request queue; offline eval set (request → expected id form, in default words) with the real model across every surface, reported, not gating | PR / nightly |
| Security | Secrets never reach history, logs, session files or AI context; elevated catalog rejects unknown operations and wrong clients; child-channel tokens can't reach other blocks | Every PR |
| Architecture | Dependency rules of section 2.3 | Every PR |
| Performance | BenchmarkDotNet for parser, completion, text pipeline, result buffer; startup and keystroke-latency harness (D-022 consequence) | Nightly, trends kept |
| Newcomer feedback | No arranged usability test (AQ-93, D-071). GitHub issue templates ("I couldn't find how to…", "this name confused me") and a **Report a problem** link in `Help` that opens a pre-filled issue in the browser; nothing is sent automatically. Reported misses feed the teaching packs and hints. | Continuous, from the first release |

### 10.8 Packaging (D-005, D-029, D-031, D-040, D-042)

| Aspect | Design | Status |
| --- | --- | --- |
| Build | Self-contained ReadyToRun, untrimmed (plugins); composite R2R evaluated by measurement. Helpers NativeAOT. Models never in the installer. AI natives: only the CPU and Vulkan llama.cpp backends ship in `app\` (not the CUDA ones), loaded only when AI is enabled; the release notes state their size. | Decided (D-005, D-029; models not bundled: D-010); composite R2R, backends and helpers Accepted (AQ-24, AQ-30, AQ-44, D-067) |
| Installer | Per-user, with `app\` and `data\`; Start menu entries for xTerminal and "xTerminal (safe mode)"; uninstaller that asks before deleting `data\`; optional "Open xTerminal here" (`--here <path>`, forwarded over the instance channel). Upgrades replace `app\` only. Before replacing it, the installer asks a running instance to exit (helpers included) over the instance channel, with Inno Setup's "close applications" as the backstop. Unsigned; README explains SmartScreen. | Decided (D-031, D-040: data next to the app, D-042); install location Provisional (D-040); tool and upgrade handling Accepted (AQ-49, D-067) |
| Supported platforms | Windows 11 only, x64 first; arm64 once the llama.cpp backend is verified there. Windows 10 is not supported, so Windows 11 APIs (Mica and Acrylic backdrops, modern notification APIs) are used without Windows 10 fallbacks. CPU baseline: R2R targets a recent x86-64 level, with extra startup on older CPUs. | Accepted (AQ-67, D-068) |
| Docs | The build generates the reference pages from descriptors, the settings registry, panel metadata and keybindings, and copies them with the hand-written `docs/user` and `docs/extending` Markdown into `app\docs\` (10.10). | Decided (D-061, D-066); step Accepted (AQ-43, D-067) |
| Helper self-test | At startup (off the input path) the helpers answer `--version` over the child channel. A helper blocked by Smart App Control or antivirus is reported in `Show diagnostics`, and git operations that need it go to the separate window with an explanation. | Accepted (AQ-24, D-067) |
| Updates | Manual (D-031). `Show updates` shows what's new in this version (from the docs, D-061) and offers a manual check, instead of any background check. After an update its what's-new part opens without a check and lists changes, disabled plugins and scripts to recompile, and newly auto-runnable commands (8.4). | Decided (D-031); commands Accepted (AQ-49, D-067); one `Show updates` Proposed (D-070 spec) |

### 10.9 Crash recovery

xTerminal is one process (AQ-19), and in-process plugins, scripts, SkiaSharp and llama.cpp can take
it down. Status: Accepted (AQ-19, D-067).

| Concern | Design |
| --- | --- |
| Crash loops | Phase sentinels in `data\run\` (startup, plugin load, layout restore, model load). If the previous run died inside a phase, the next start skips it: plugins disabled, default layout, or AI off or CPU-only. The first block says why and offers re-enable actions. `--safe-mode` and the "xTerminal (safe mode)" Start menu entry do the same on request. |
| Unsealed undo entries | Sealed as Interrupted at startup and undoable through the normal preconditions (5.4). |
| Commands killed by the crash | The restore store records running blocks (bound id form, Here, start time; 4.10). After an unclean exit the restored Console shows "Interrupted by a crash: Run again?" rows (state Interrupted). A row whose line contains `Last`, `Selection` or `#n` opens in the input instead of running (AQ-84). After a normal exit that stopped long-running blocks (5.5), the same rows are offered as "Stopped at exit: Run again?" (AQ-42). |
| Faults outside awaited code | `AppDomain.UnhandledException` and `TaskScheduler.UnobservedTaskException` write a local crash report to `data\logs\crash\` that attributes the fault to a module by its stack, so the next start can offer to disable that plugin. Native faults are attributed by the phase sentinel. Reports never leave the machine on their own (AQ-63). |

### 10.10 Built-in documentation (D-061, D-066)

The docs are one index fed by data the app already has, plus hand-written Markdown. D-066's
"generated at build time" applies to built-ins; everything added at run time is indexed when it
loads. Status: Decided (D-061, D-066: in-app docs, five audiences, generated reference); pipeline
Accepted (AQ-43, AQ-47, D-067).

| Source | Becomes | When |
| --- | --- | --- |
| Built-in command descriptors, the settings registry (D-056), `IPanel` metadata, keybindings, theme tokens, error ids | Reference pages (commands, settings, panels, keys, tokens, errors) | Build time, shipped in `app\docs\` |
| Hand-written `docs/user` and `docs/extending` Markdown (D-066 audiences 3 and 4) | Getting started, concepts, how-to, troubleshooting, extension guides | Build time, shipped in `app\docs\` |
| Plugin Markdown (`IModuleBuilder.AddDocs`), plugin, script, AI-written and extension descriptors, MCP tools, the user's Vocabulary (words and other spellings, D-072) | Pages and reference rows with a source label | Load time; removed when the source unloads |

- **One owner:** the Docs module owns the index, `Help` and F1 targets (2.2). `search_docs` (8.3)
  reads the same index; D-066's `SearchDocs` is the concept name.
- **F1 on anything:** a command in the input, a setting, a panel, a result item, an alias (opens
  its target's page), a chip, badge or state word, and an error id (every `ErrorItem` code has a
  page, 3.9).
- **Pages the reviews asked for**, hand-written: "Coming from bash or PowerShell" (a translation
  table: current directory → Here, last output → `Last`/`#n`, pipeline → actions, `Last` and
  filter, tab → Console, alias → the Vocabulary's other spellings, `sudo` → the shield, Ctrl+R → history search),
  "What the assistant can see" (AQ-90; inference is local, D-010), "What xTerminal keeps" (10.2),
  and one paragraph saying captured runs behave as the tool does in CI (AQ-87).
- **Examples are tests:** examples in descriptors and in Markdown are written in default words,
  declare their expected id, and parse and bind in CI (10.7).
- **The user's words:** reference pages are generated per id and rendered at view time in the
  user's words; examples are shown in the user's words, and "Try it" inserts them; `Help X`
  accepts any word and shows "default: Delete" beside a renamed word (D-072). Proposed (D-070
  spec).
- **Report a problem:** `Help` carries a link that opens a pre-filled GitHub issue in the browser;
  nothing is sent automatically (D-071).

---

## 11. Cohesion map

### 11.1 Original notes (docs/notes/original-notes.md) and requirements

Mechanism codes from section 1.4: M1 registry, M2 language, M3 runner and policy, M4 value and item
types, M5 effects, M6 sessions and blocks, M7 status stream, M8 prompt service, M9 process host and
profiles, M10 module API and packs, M11 change feed.

| Original note | Requirement | Realised by | Reuses |
| --- | --- | --- | --- |
| GPU Acceleration | R-001 | Avalonia 12's GPU-composited rendering (D-013); no grid renderer (D-044); virtualized blocks and views; frame-batched streaming | M6 |
| WindowsML powered AI assistant (Gemma4:E2B or lighter) | R-002 | LLamaSharp + Gemma 4 E2B GGUF behind `IChatClient` (D-010); other backends deferred (D-062); one harness; model manager; five-tool command-line mode; `?` fuzzy commands (D-063); one shared AI Chat (D-058) | M1, M2, M3, M6, M8 |
| Searchable command library | R-003 | One index over D-018's five sources; entries are command templates with typed placeholders; palette and the Command Index's My Library tab (D-057) | M1, M2, M4, M10 |
| Colored edge pulse notification and status effects | R-004 | Pulse service over the status stream with one attention model; status items; Notifications and Activity panels. No shell integration needed (R-004's old dependency is gone). | M7, M6 |
| Dark, modern, sleek, glassy transparency | R-005 | Dark-only theme tokens (D-054), Performance/Glass (D-014), strong in-app glass with legibility tint, HUD mode (D-055) | M10 |
| Cross platform, performant, modular | R-006, R-007, R-008 | Platform seams (2.5) and per-command platform declarations (D-060) with Linux CI for the core; targets (10.6); assembly rule and interfaces (2.1, D-048) | M9, M10 |
| R2R or NativeAOT | R-009 | R2R self-contained app with JIT for plugins and scripts (D-005, D-029); NativeAOT helpers | n/a |
| C#/.Net | R-010 | net11.0 throughout; commands and scripts are C# (D-047) | M10 |
| Tab completion | R-011 | Completion from descriptors and value types, by grammar position (4.6) | M1, M2, M4 |
| Tabs and panes | R-012 | Panels tiled with splits and tab stacks; Consoles are panels (D-055, D-057) | M6 |
| Inline and background images, gifs, and video | R-013, R-014, R-015 (dropped, D-021) | `ImageResult` + SkiaSharp view; background image/GIF theme layer; no video | M4, M10 |
| Configurable UI: centred with extras around, or floating | R-016 | Panel host: Tiled layouts and HUD mode (D-055), named layouts | M6, M10 |
| In app settings panel | R-017 | Generated from the settings registry, comment-preserving writes, live preview (D-019, D-056) | M1, M10 |
| File menu | R-018 | Compact menu button generated from registry categories (D-016) | M1 |
| Syntax highlighting | R-019 | Input: token classes from the parse; results: code and diff views; captured text: D-026 detectors only | M2, M4 |
| Git integration | R-020 | git wrapper (all seven D-020 items), status item, one Git panel per repository with four tabs, askpass bridge, git's editor in the Editor | M1, M4, M5, M8, M9, M11 |
| Support for custom commands/extensions | R-021 | Packs, `xtp/1` extensions, plugins, script commands, AI-written scripts, MCP | M1, M10 |
| .Net integration and future IDE integration | R-022, R-023 | .NET wrapper (D-009 priorities), Explain on diagnostics and tests; embeddable core and `xtp/1` control API (D-007) | M1, M4, M6, M9 |

### 11.2 Decisions and ideas

| Decision or idea | Realised by | Reuses |
| --- | --- | --- |
| Self-descriptive syntax (D-045, D-053); one word, then arguments (D-070) | Grammar, approved command words, kind words, shapes and dispatch, naming rules (4.1, 4.2, 9.6) | M1, M2 |
| Teaching spellings (D-049), packs and the arrow (D-064), the Vocabulary (D-072) | One Vocabulary table with the user's words and other spellings, packs with precedence, `typed → Canonical` header configurable per row, pack and globally, completion, runner-up; saved things store ids (4.5, 4.10) | M1, M2, M10 |
| No arranged newcomer test (D-071) | GitHub issue templates and a Report a problem link in `Help` (10.7, 10.10) | M1 |
| Result actions (D-050) | Subject value type `TryConvertFrom`; block actions over `BlockRef` | M1, M3, M4 |
| Undo and preview (D-050) | Effects service, fidelity levels, digest check, journal of inverse actions | M3, M5 |
| Parallel commands (D-050) | Block per task, bind-time snapshots, concurrency keys, focus arbitration | M3, M6, M8 |
| AI-written commands (D-050) | Scripting with banned-API check + Editor review card + untrusted provenance | M1, M3, M10 |
| Elevation (D-052) | Elevated helper catalog via `ctx.Effects.Elevated` | M3, M5, M9 |
| Navigate and Here (D-053) | Session-state command, Here chip, navigation stack | M2, M6 |
| Palette first (D-016) | Registry + search index; every action a command | M1, M2 |
| Panels, Tiled and HUD (D-015, D-055) | Layout model, two hosts, live views, instance keys | M3, M4, M6, M11 |
| Panel names and HUD defaults (D-057) | Console, Command Index with two tabs, HUD always on top, ``Ctrl+` ``, tray only | M6, M7 |
| One shared AI Chat (D-058) | Conversation store, target Console, Consoles referenced by name | M6 |
| Activity, Editor, System Monitor, System Info, Diff (D-059) | Activity feed; Editor module with `IEditorService`; System module over `IResourceSampler` and `ISystemInfoSource`; chart view; Diff panel | M6, M4, M9 |
| Android-ready core (D-060) | UI-free, OS-neutral Core; seams in 2.5; `Platforms` on descriptors | M1, M9 |
| Built-in documentation (D-061) | Doc metadata in descriptors (examples mandatory), Docs panel, F1, `Help`, `search_docs`; the pipeline of 10.10 | M1, M2, M10 |
| One AI harness, other backends deferred (D-062) | `XTerminal.Ai` with one queue and pipeline; `IChatClient` only | M3 |
| `?` fuzzy command (D-063) | `?` lines go to the harness and fill the input; unparsed lines get the index chooser and a hint | M1, M2 |
| New, not retro (D-065) | Familiarity by translation only: teaching packs and teaching-only entries (4.5, AQ-80), `?` (D-063), operator diagnostics that point to the new way (AQ-78), docs pages such as "Coming from bash or PowerShell" (10.10); no compatibility layers; a merit note on each kept convention (Ctrl+C, `%VAR%`, scheme import, Nerd Font glyphs) | M1, M2, M10 |
| Five doc audiences (D-066) | Generated reference plus shipped `docs/user` and `docs/extending` Markdown, extensions indexed at load (10.10); design docs not shipped | M1, M10 |
| Edge pulse (D-017) | Status stream rules, one attention model | M7 |
| Command library (D-018) | Search index, templates, placeholders in the input editor, My Library tab | M1, M2, M4 |
| Settings (D-019, D-056) | Settings registry, theme tokens, hot reload, `Set` | M1, M10 |
| Input editor (D-023) | Section 4.9 | M2, M4 |
| Session restore (D-024) | Restore store, layouts | M6, M10 |
| Themes and fonts (D-025, D-054) | Token packs, scheme import, Fluent icons; dark-only cyan look with strong glass (Glass order: AQ-94) | M10 |
| AI capabilities (D-008), safe commands (D-012, D-038) | Context from blocks; five tools; policy store with provenance floor | M1, M2, M3, M6 |
| No remote (D-051) | `ssh` routed to a separate window by its profile | M9 |
| Project awareness, smart CLI, rich output (ideas/dotnet-integration.md) | `Show project`, status item, `--cli-schema` completion, `Diagnostic`/`TestResult` items, clickable stack frames | M1, M4, M9 |
| `dotnet new` template completion | `Create project` with a template value type (data source to verify) | M4 |
| `dotnet watch` status effect | `Watch` (project reading) status item (text lines, flagged fragile) | M7, M9 |
| C# REPL; C# scripts as commands | REPL later out-of-process (AQ-52); scripts are layer 4 | M10 |
| C# as configuration language | Not adopted: settings are JSON (D-019) | n/a |
| dotnet-counters/trace panels, EF Core, user-secrets, binlog summary | Later wrapper modules | M1, M4 |

### 11.3 Stale wording: proposed revisions (AQ-47)

| Decision or doc | What is stale | Proposed revision |
| --- | --- | --- |
| D-007 | "terminal core (PTY + VT emulation + buffer)", "terminal view" | The embeddable core is the command engine + session model; the reusable control is the Console panel (D-057) |
| D-008 | "read the visible screen and the scrollback" | Read the session's structured blocks |
| D-013 | Grid renderer and its swappable interface; grid accessibility peer; terminal IME surface | Avalonia stays; no grid; blocks are controls; IME comes from the input editor control |
| D-017 | Bell event | The purple slot becomes "AI is working"; approval moves to violet (AQ-38, D-067) |
| D-018 | "filled in by the input editor (D-002)" | xTerminal's own input editor (D-023) |
| D-022 | Output-flood, scrollback and grid metrics | Section 10.6 (AQ-44) |
| D-024 | Profiles (shell presets) | Dropped; named layouts and session restore (AQ-41) |
| D-025 | "the terminal grid needs a monospaced font" | Font placement per section 6.7 (AQ-39) |
| D-026 | Detectors over all output | Detectors only on captured text; structured items need none |
| D-038 | OSC 52, DECRQCRA, Kitty graphics; "terminal text" accessibility | Remove; accessibility via real controls |
| D-030 | Layer timing | AQ-34 |
| D-033 / roadmap | M0-M2 assume a terminal | Slices in section 12.3 (AQ-46), re-cut into the roadmap's milestones M0 to M5 (AQ-70); D-067 supersedes D-033's milestone order |
| process.md | VT conformance, golden screens, shell-integration tests | Applied: `process.md` now points to section 10.7 (AQ-46, D-067) |
| requirements.md | R-001 (Q-010 grid), R-002 ("WindowsML powered", Q-004), R-003 (Q-002 input ownership), R-004 "needs shell integration", R-009 (Q-006), R-012 ("Tabs and panes"), R-016 ("terminal centered ... extras"), R-017/R-018 resolved Q-refs; every row still "Proposed" | Applied: rows reworded as in section 11.1 and marked Accepted with their decision IDs; R-024 to R-036 added for later decisions |
| D-008 | "chat history per tab" | Already superseded by D-058; mark the clause in place |
| D-015, D-055 | Panel lists; D-055's "one taskbar entry, a tray icon" | `panels.md` is the list; D-057 settled tray only |
| D-017 | "a long command finishing in a background tab" | "...while its Console isn't visible" |
| D-038, D-053 | "the current tab", "each tab" | "the current Console", "each Console" (AQ-14) |
| D-038 | "Input typed while echo is off" | "Input typed into a running program" (xTerminal can't see echo state; 7.3) |
| D-023 vs D-063 | Ghost text "from the AI" vs "the model is never called automatically" | Settled: no AI ghost text; ordinary completion ghost text stays (AQ-68, D-067) |
| `panels.md` | Files "drag into a Console" | Realised as drop-on-Console (6.1); no change needed |
| `panels.md`, `proposals/ai-harness.md` §8 | Problems "Ask AI to fix"; inline "Fix" and "Summarise" | Settled: "Fix" is Explain with the diagnostic and its span; Summarise moves to the backlog (AQ-91, D-069) |
| `panels.md` row 1 | Console "has its own current folder, history and tab" | "own Here, history and environment overlay" (AQ-14); applied in `panels.md` |
| D-063 | "the only trigger" could be read as forbidding `Explain` and `Create command ... With Assistant` | `?` is the only free-text trigger in the input line; named AI commands and result actions are explicit, user-initiated invocations under D-062 (8.5) |
| D-064, `proposals/aliases.md` | "Multi-step needs go to the Command Library or script commands", but library entries are single templates (10.2) | Settled: Steps entries (AQ-79, D-069) |
| D-066 | "generated from metadata at build time" | Build time for built-ins; plugin, script, AI-written, extension, MCP and alias docs are indexed at load (10.10) |
| D-014 | Glass fallback starts with Mica, which isn't see-through (D-054) | Settled: Acrylic → tint → opaque, Mica optional (AQ-94, D-069) |
| `proposals/ai-harness.md` §2, §3, §8, §9 | Every command as a tool; `SearchDocs`, `GetBlockResult`, `ReadFile`, `ListCommands`; "5–15 command schemas" vs ≤ 8 descriptors; cards with "Run / Edit / Preview" vs Approve / Edit / Deny; `New Command` vs `Create Command ... With Assistant`; fuzzy commands "become blocks" vs history entries; files added to context | Align with the five tools after AQ-30: one shortlist size, one card button set, one AI-authoring name (AQ-48), `?` exchanges as history entries, `ReadFile` either a read-only `View` through `run_command` or dropped. `SearchDocs` stays the concept name. A pointer note is in the proposal. |
| `proposals/native-command-environment.md` | Free text goes to the AI (vs D-063); every command is an AI tool (vs 8.3); LibGit2Sharp and `Git Status`/`Git Commit`/`Git Log` (vs AQ-28, D-049); dotnet through in-process MSBuild APIs (vs 7.8); `IAsyncEnumerable<Result> RunAsync` (vs the push writer); session "variables ... per tab" (vs AQ-14); D-024 "workspaces" (vs AQ-41); §5(b) colour question | Banner added: direction accepted (D-044), superseded in detail by this document, kept as rationale; §5(b) is answered by AQ-21 and §6's D-024 row by AQ-41. Body not rewritten. |
| `proposals/aliases.md` | Arguments always appended | Applied: the leftover-token rule of 4.5 is in the proposal (AQ-10). The proposal is now replaced by `proposals/vocabulary.md` (D-072). |
| D-045, D-053 | Verb + Noun names (`Copy Folder`, `Show Changes`); a noun dropped only when the verb alone is unambiguous; `DefaultForVerb` | Superseded by D-070: one word, then arguments; kind words and plain readings by shape (4.1, 4.2). `Navigate` stays. decisions.md keeps the old names as history. |
| D-064 | Aliases as a separate system with My Aliases | Superseded by D-072: other spellings in the Vocabulary (4.5); teaching packs and the arrow kept |
| `proposals/documentation.md` | "An analyzer fails the build" | Applied as a banner: registry validation for built-ins now, analyzers when third-party loading ships (9.6); body not rewritten |

---

## 12. Risks and mitigations

### 12.1 Risks

| Risk | Impact | Mitigation |
| --- | --- | --- |
| English-like syntax is easy to read but hard to write (AppleScript) | Users fight the command line | Strict small grammar; one word per task (D-070); interpretation strip on every keystroke; chooser instead of guessing; kind and cross-word hints; teaching spellings; index chooser on unparsed lines; `?` fills the input; golden tests from real transcripts early |
| Ambiguity grows as plugins add commands | Plain readings or kind words change meaning | Id forms in every store (4.10); no plugin plain readings on built-in words, and frozen kind sets where a bare word has no existence check (4.1); ambiguous lines never auto-run; built-in default words win on upgrade and other rows are flagged (4.5); conflict report in `Show diagnostics` |
| Teaching spellings mislead (`git status -sb` isn't `Status`) | Wrong results | Exact patterns; unmapped arguments run the real program with an explanation; a common-spellings list as a regression test; separate rows when a spelling needs another command (AQ-80) |
| Shell habits reach programs as typed (`a && b`, `\| findstr`, `> out.txt`, `rm -rf` with rm.exe on PATH) | Silent misbehaviour; a permanent delete without a confirm | Operator tokens flagged and translated (AQ-78); shipped `destructive` profile patterns for `rm` (7.4); `rm -r` translated to the undoable `Delete` (AQ-80) |
| Only the designer ever tests the language | First-week users hit collisions and dead ends nobody saw | GitHub issue templates and a Report a problem link in `Help` (D-071); one-word names and kind words remove AQ-81's collisions (D-070); the dispatch and folder-clash checks of 9.6 |
| `Show` has 29 kinds | Hard to discover | Completion lists kinds first with summaries; `Show` + Enter opens the chooser with every kind; `Help Show` lists them. 13 of the kinds are panels, so `Show` reads as one idea: "bring up a view". |
| Kind word or command word vs an existing folder or branch | Wrong target, or a line that runs the command instead of reaching a folder | The chooser on a collision, and unknown existence also opens it (4.2); kind words chosen to be rare folder names (9.6); quotes or `.\` always mean the value; a command word wins over a folder and the strip offers `Navigate <folder>` (C10) |
| Renames break shared text, or an imported vocabulary disguises a destructive command | Copied lines fail; a harmless-looking word deletes | Default words are always accepted and are a stable contract (C4); scripts, RPC and docs use default words; default words shown on every approval and confirmation; imports list risky spellings separately; spellings can't raise safety (4.5) |
| The AI approves, renames or invents words | Silent changes; invalid lines | Approval, trust, plugin and vocabulary commands are user-only (3.4, XT0109); the per-id grammar forbids invented kind words and two-word heads; binding errors go back as tool errors (8.3) |
| Captured programs hang on invisible `CONIN$` prompts | Stuck blocks | Profile env hooks, askpass and edit bridge, `GIT_TERMINAL_PROMPT=0`, "Waiting for input?", Stop always works (job), `Run #n InSeparateWindow` |
| Graceful Ctrl+C for children unverified | Rough cancellation | Spike S-02; fallbacks CTRL_BREAK, then job termination |
| Tools behave differently without a TTY (`npx` assumes `--yes`) | Unexpected changes, especially by the AI | Profile notes shown on approval cards; un-wrapped programs always need AI approval unless matching a read-only pattern |
| Loss of colour in captured output disappoints | Cosmetic | Wrappers give rich native views for daily tools; N-04 answered: strip (AQ-21, D-067) |
| Effects-based preview runs a command twice | Cost on large operations; logic that diverges between modes; commands that read their own effects preview wrongly | Queries are cheap and real; the digest check before an approved run catches state changes; the authoring rule sends self-dependent commands to the Described level; Invocation level for the rest |
| Plugins write files without `ctx.Effects` | An empty preview for a modifying command | Banned-API check for scripts; "not verified" label for plugin and extension previews (3.5) |
| Wrapper scope creep (D-046) | Schedule | Short first list (AQ-27); captured fallback always works; one module per wrapper; tier-2 formats keep each small |
| Tool formats change (MSBuild events, MTP, `--format json`) | A wrapper breaks on a new SDK | Version checks; canonical-line fallback; nightly tests against the latest SDK |
| git per-query process cost; status colliding with writes | Slow status bar; `index.lock` failures | Change-feed debounce; one query feeds status bar and panel; `--no-optional-locks`; git's built-in fsmonitor (spike S-12) |
| Roslyn footprint and unload leaks | Memory, startup | Lazy load, compile cache; scripts limited to commands and spellings; best-effort unload with a restart hint (S-06) |
| Small local model is weak at choosing commands | Poor AI help | Five tools, shortlist, a grammar per shortlisted id in default words, retries on bind errors, approval cards in the user's words with default words beside renamed ones, eval set across every surface |
| 4 GB VRAM is shared with the desktop and Avalonia | Model doesn't fit; slow tokens | Text-only model, partial offload chosen from measured headroom (S-10), one request queue |
| Avalonia 12 on net11.0, R2R, AvaloniaEdit unverified | Platform risk | Spike S-08 before feature work |
| HUD mode costs latency or misbehaves across monitors | Feature quality | Composition-mode questions answered by S-08 before HUD work (AQ-37); one focus tracker; monitor-relative placement; HUD after Tiled in the slices |
| Public API churn before it settles | Plugins break | Preview label until third-party loading; built-ins use it daily; `[Experimental]`; package validation |
| Out-of-process model drifts from in-process | "Same model" claim fails; IDE API decays | Serializable descriptors canonical; one contract suite on both transports; sample extension in CI |
| Self-declared safety of plugins, scripts, AI code | AI auto-runs something harmful | Provenance floor; classifiers only raise; destructive and elevated always ask |
| Unsigned elevated helper in a user-writable folder | Same-user malware could hijack a UAC prompt | Helper installed into an admin-only folder at first elevation (AQ-56, D-067); the remaining same-user risk stated plainly in SECURITY.md |
| In-process plugins and scripts are full trust | Crashes or misuse | Warnings, safe mode and phase sentinels (10.9), per-module crash attribution, out-of-process layer for risky code |
| Large results consume memory | Freezes | Caps; captured text beyond the cap to a file opened in the Editor; virtualization |
| One process: a crash takes every panel | Lost work | Debounced restore store, persisted journal, interrupted-block rows, crash-loop sentinels (10.9) |
| Data-folder corruption or a downgrade | Lost settings and history | Atomic writes, quarantine, backups before migration, read-only newer stores (10.2) |
| Stale environment in a long-lived process | `npm` "not found" after installing Node | Base environment rebuilt from the registry and refreshed on `WM_SETTINGCHANGE` (7.3) |
| .NET 11 is STS | Runtime support ends | Planned .NET 12 LTS move (AQ-34) |
| Libraries not yet licence-checked (table control, AvaloniaEdit, chart drawing, MCP SDK, installer, TextMateSharp) | GPL conflict | Check each under D-011 before adoption; THIRD-PARTY-NOTICES |
| Pressure to add a terminal "just for one program" | Vision erodes | The separate window covers it outside the app; editable profiles; the principle restated in the plugin guide |

### 12.2 Spikes (each has a fallback)

| # | Question | If it fails |
| --- | --- | --- |
| S-01 | Under `CreateNoWindow`, does git without askpass hang on `CONIN$`, and does `GIT_TERMINAL_PROMPT=0` turn that into a fast failure? Do console grandchildren stay windowless? With S-02, a short matrix of daily CLIs (git, dotnet, npm/npx, docker, gh, az, winget, pip): which refuse, change behaviour or wait without a console (AQ-87)? | Route affected programs to the separate window; extend profiles (the matrix becomes `programs.json` entries) |
| S-02 | Does `ctrl-signal` (started detached; CTRL_C to group 0 of the child's own console) stop `dotnet run`, `npm run dev` and `python`, reaching only that tree? Do `StartSuspended` + per-command job + resume work nested under `KillOnParentExit`? `dotnet build` twice in a row, `npm run dev`, and a `.cmd` that runs `start`: pipe EOF, block completion, job membership, build-server survival. `npm install "pkg@^1"` through cmd escaping. | `CreateNewProcessGroup` + CTRL_BREAK; else close stdin → job kill; own `CreateProcess` P/Invoke with `CREATE_SUSPENDED` |
| S-03 | Does Win32-OpenSSH honour `SSH_ASKPASS_REQUIRE=force` without a console? Do GCM dialogs parent to the app window? | Route the affected git operations to the separate window |
| S-04 | What bytes do `cmd /c dir`, a .NET console app and Python write for non-ASCII names under `CreateNoWindow`? | Per-program encoding entries |
| S-05 | Separate-window mode with Windows Terminal as default terminal: exit code and job membership preserved? | Use the `hold` wrapper's exit code relayed over the child channel |
| S-06 | Roslyn compile → collectible load context → does unload free memory? Compile latency (cold, with Roslyn R2R) and Roslyn size? Compiling against shipped reference assemblies vs the app's implementation assemblies? | Restart hint after N reloads (the default anyway); rely on the cache |
| S-07 | Which TFM can every supported SDK load for the MSBuild logger? What happens when the logger can't load? Central vs distributed logger behaviour with worker nodes? | Console-logger lines and SARIF; replay a binlog after the build |
| S-08 | Avalonia 12 on net11.0, self-contained R2R: startup, memory; AvaloniaEdit and TextMateSharp on Avalonia 12; a virtualizing table at the 200k cap. Rendering: is the composition mode per process or per window, and can it change at run time? Can the low-latency swap chain draw any per-pixel-transparent window? Keystroke-to-photon in the composition mode without blur vs the low-latency swap chain. Does in-app backdrop blur work over Mica or Acrylic windows? | Adjust targets; plain `TextBox` editor; another grid control; AQ-37 options |
| S-09 | Can a screen reader read captured text and result tables? | Custom automation peers |
| S-10 | Gemma 4 E2B on the RX 6500 XT (Vulkan, partial offload, CPU): time to first token, tokens/s; per-request grammar through LLamaSharp; whether its `IChatClient` emits tool calls for Gemma 4; VRAM headroom with xTerminal running in Glass and HUD modes; the text-only model without the vision projector; interactive latency while a chat turn runs; shortlist accuracy on an eval set | CPU fallback; smaller shortlist; plain-text command lines without grammar |
| S-11 | Can an item be restored from the Recycle Bin programmatically (needed for Undo of deletes)? Does `CanRecycle` predict the shell's behaviour on UNC, USB, oversized and long paths? | Undo opens the Recycle Bin with the item selected; delete undo marked "assisted"; treat unknown volumes as Destructive |
| S-12 | Cost of `git --no-optional-locks status --porcelain=v2 -z` on a large repo on Windows | git's built-in fsmonitor, and `--untracked-files=no` for the status-bar count. No libgit2 in v1 (AQ-28). |
| S-13 | MTP server-mode orchestration across a solution | Captured text summary plus exit code (tier 3) for MTP; TRX for VSTest only |
| S-14 | Elevated pipe authentication under over-the-shoulder UAC (a different account) | Pipe created by the app with a one-time nonce and explicit SID grant |
| S-15 | Can external programs use a working folder longer than `MAX_PATH`? | The 8.3 short path if one exists; otherwise refuse with a clear error |
| S-16 | Install to a path with spaces and non-ASCII characters: git commit (editor), git fetch (askpass), `dotnet build` (logger argument), `.cmd` shims. Are unsigned NativeAOT helpers blocked by Smart App Control or antivirus? | Quote and escape per route; helper self-test routes affected operations to the separate window (10.8) |
| S-17 | Command language (the roadmap's Spike LANG; added by AQ-72, D-067). Does a prototype tokenizer, candidate generation, binder, Vocabulary snapshot, spelling matcher and strip text resolve every example of section 4.4, a redacted corpus of the owner's real command lines (kept out of the public repository) and the common-spellings list (AQ-80)? Can the owner write 20 everyday tasks with only completion and the strip to help? | Change the grammar rules (AQ-07, AQ-08) before M1, not after |
| S-18 | Block list (the roadmap's Spike LIST; added by AQ-72, D-067). In Avalonia 12, do 500 mixed blocks, with collapsed and off-screen blocks holding data rather than controls, stay within the keystroke, scrolling and memory targets of 10.6 while one block ingests captured text at 50 MB/s? | Collapse finished blocks to summaries by default; per-block scroll regions; a custom virtualizing panel |

### 12.3 Suggested first slices (Accepted: AQ-46, D-067; re-cut into roadmap milestones, AQ-70)

Every slice ends releasable (D-033), so the installer and release pipeline come early. The owner
adopted the roadmap's milestones M0 to M5 (AQ-70, D-067), which keep this content but re-cut it;
the milestone order governs.

1. **Spikes S-01 to S-05, S-08 and S-16**, plus the `Extensibility` and `Core` skeleton running
   headless golden tests.
2. **Usable core and first release:** Tiled panel host with the Console, input editor with
   completion, highlighting and strip; Core and Files modules; effects, preview and undo; captured
   `Run`, separate-window route, program profiles, base environment; blocks with basic views;
   palette, settings registry and panel, themes, pulse, history, Activity, Docs and `Help`;
   durability and crash recovery; installer and release pipeline (D-031, D-041).
3. **Developer wrappers and panels:** git (all of D-020) with the askpass and editor bridge and the
   Editor module; dotnet build, test, run, project awareness; NuGet; System Monitor and System
   Info; Git, .NET Project, Problems, Test Results, Diff and Command Index panels.
4. **AI:** model manager, the harness and its five tools, `?`, approval cards, the AI Chat with
   conversations, Explain, `Create command ... With Assistant`.
5. **Extensibility and HUD:** `xtp/1` v1 extensions and control API, packs, MCP, HUD mode with tray
   and hotkey; then script commands and third-party plugins per AQ-34. D-030's "first version" for
   layer 2 means the first feature-complete release, so it lands here (AQ-46, D-067).

---

## 13. Open questions for the owner

Every AQ marker in this document points to one of these. Each has a recommendation and a
**Status**:

- **AQ-01 to AQ-76 are decided.** D-067 records the owner's answers. The ones it names are
  "Accepted (D-067)", with the owner's wording where it differs from the recommendation; all
  others are "Accepted as recommended (D-067)" and can be revisited. AQ-67 is "Accepted, modified
  (D-068)". AQ-70 to AQ-76 live in `roadmap.md`. The exception is AQ-48's word list, which
  D-070 reopens (below).
- **AQ-77 to AQ-95 (13.9) are decided.** D-069 accepts the recommendations, except AQ-81,
  which D-070 replaces, and AQ-93, which D-071 answers "no".
- **AQ-96 to AQ-100 (13.10) are Open.** They are the five word choices the D-070 spec leaves
  open; markers for them read "Proposed - needs owner decision". 13.10 also lists where the spec
  amends earlier Accepted answers (C1 to C13).
- **AQ-48 (the verb list) is back with the owner.** D-070 reopens it: the word list in 9.6 is
  approved together with the D-070 spec.
- **Command names in the questions and recommendations below are the names they were asked
  with.** D-070 renamed the commands (one word, then arguments; 4, 9.6). The rows are kept as
  recorded; only their Status notes an amendment.

The ones that shape the rest of the design are marked **(shaping)**.

### 13.1 Structure and command model

| ID | Question | Recommendation | Where | Status |
| --- | --- | --- | --- | --- |
| AQ-01 **(shaping)** | Adopt the assembly rule (an assembly only for P public contract, U UI-free, T target framework / OS / NativeAOT, L lazy heavy dependency, X separate process, D third-party dependency kept out of the core) and the layout of section 2: language and the OS-neutral process layer inside Core; built-in modules as namespaces in `XTerminal.Modules` and `XTerminal.Modules.UI`; `Ai` and `Rpc` separate under D; the platform seam list of 2.5 | Yes. About 15 projects instead of 24; every other part is a namespace behind a small interface (D-048). | 2 | Accepted as recommended (D-067) |
| AQ-02 | Package names and dependency limits of the public API (`XTerminal.Extensibility` UI-free; `.Extensibility.UI` for views; `XTerminal.Protocol` with no xTerminal dependencies); the AI exposed to modules only through a small `IAssistant` facade | Yes, as listed in section 2. Keep `Microsoft.Extensions.AI` out of the public API. Added: `Show Activity` and `Show Notifications` live in Core commands over read-only public views of the activity feed and notification log, so their panels move to `Modules.UI` and the rule-1 exceptions shrink. | 2, 8 | Accepted as recommended (D-067) |
| AQ-03 **(shaping)** | Commands as sealed C# classes with attributes, read into serializable descriptors by reflection in v1 (a cache or source generator only if startup measurements need it); runtime providers for scripts, extensions and MCP; stable command ids; descriptor fields including `Platforms` (D-060), `Remarks` and `[Example]` (D-061), `Typable` | Yes. The descriptor is the one shape every consumer reads (palette, completion, Docs, AI, RPC). | 3.1-3.4 | Accepted as recommended (D-067). Stable ids amended by C1 and C4 (13.10), Proposed (D-070 spec). |
| AQ-04 **(shaping)** | Output model: push `IResultWriter` with typed item records, `Command<TItem>` as the convenient adapter, failures as `ErrorItem`s, the `BlockState` machine of 5.2, prompts through the prompt service (M8), shared file-error explanations | Yes. Push keeps progress, partial results and several result kinds in one simple model. | 3.2, 3.9, 3.10, 5.2 | Accepted as recommended (D-067) |
| AQ-05 **(shaping)** | Effects service with Exact, Described and Invocation preview levels; Exact only for commands whose queries don't depend on their own effects; a digest check just before an approved run (no mid-run pause); inverse actions in the journal; a delete whose target has no Recycle Bin becomes Destructive; metadata-only preconditions for cloud placeholders | Yes. One code path for preview and run, and no silent permanent deletes. | 3.5, 3.6 | Accepted as recommended (D-067) |
| AQ-06 | Approval per invoker (user, palette, keybinding, action, undo, re-run, live view, AI, script, extension, RPC, MCP), with the preview shown on every approval; nested commands judged against the root invoker; `Clipboard` bound by a non-user invoker needs approval; prompts always reach a person | Yes, per the table in section 3.8. | 3.8 | Accepted as recommended (D-067) |

### 13.2 Command language

| ID | Question | Recommendation | Where | Status |
| --- | --- | --- | --- | --- |
| AQ-07 **(shaping)** | Grammar lexical rules: whole PascalCase words, role words (`To`, `Into`, `From`, `In`, `At`, `With`, `Using`, `As`), valued options written as word + value (`Depth 3`), quoting, special words; a `Run` tail split by Windows argv rules and shown as chips, with a warning for single quotes | Yes. Keep the role-word list closed; adding one is a language change. | 4.1-4.2 | Accepted as recommended (D-067) |
| AQ-08 **(shaping)** | Resolution: source precedence (commands > My Aliases > plugin packs > built-in packs > existing path > program on PATH > fuzzy, among valid candidates only), the Enter rule (Enter runs only a runnable, unique, non-fuzzy, collision-free top candidate), chooser instead of guessing, `Run` collisions, bare path uses the item's default action, bare program runs captured, missing required arguments never guessed | Yes. Ambiguous lines never auto-run; the runner-up is always visible in the strip. One exception to the precedence order: a My Aliases entry confirmed as shadowing a command ranks above that command (AQ-10). | 4.2-4.4, 4.8 | Accepted as recommended (D-067). Amended by C2, C10 and C11 (13.10): no shadowing, a command word never falls through to a path, "Remember this choice" only for heads that aren't command words; Proposed (D-070 spec). |
| AQ-09 | Are short forms (default nouns) a stable contract once released? | Yes for built-ins; history and library always store canonical text, so a changed short form never changes stored meaning. | 4.3 | Accepted as recommended (D-067). Short forms replaced by plain readings, guarantee carried over (C6, 13.10); Proposed (D-070 spec). |
| AQ-10 | Alias details under D-064: whole-token patterns with captures and flag maps; trailing tokens appended or placed with `{1}`, `{*}`; leftover tokens make the alias invalid so the program reading wins; a confirmed user alias may shadow a command; an optional `until learned` arrow mode; teaching never rewrites typed text | Yes. The arrow defaults to shown (`always`), as D-049 and D-064 say; `until learned` is a user option only. Making it the default would amend D-049. A destructive fall-through (`rm -rf x` reaching rm.exe) is caught by `programs.json` `destructive` patterns, not by changing the leftover rule (7.4). Pack coverage and translation rules are AQ-80. | 4.5 | Accepted as recommended (D-067). Shadowing dropped (C2, 13.10); Proposed (D-070 spec). |
| AQ-11 | Composition (N-07): no pipes; commands combine through `Last`, `Selection`, collections, actions and script commands | Yes. Revisit only if real use shows a gap that script commands don't fill (see OP-01 and OP-03 in section 14). | 4.1 | Accepted as recommended (D-067) |
| AQ-12 | Multi-line input and paste: Shift+Enter is a newline inside one command; pasted command lines are never run as a sequence; xTerminal offers "Create script command from these lines" (D-047) | Yes. The paste queue and Steps entries are AQ-79. | 4.9 | Accepted (D-067): pasted lines never run as a sequence |
| AQ-13 | A line that doesn't parse and has no `?`: Enter opens a chooser filled from the search index (commands, aliases, library, docs) with the 9.6 synonyms, with no model involved; the hint mentions `?` (D-063) | Yes. Nobody hits a dead end, and the model still runs only when asked. Added: a `?` line with no model ready opens the same chooser for the text after `?`, with "Set up the assistant" last. | 4.3, 4.9 | Accepted as recommended (D-067) |

### 13.3 Engine, sessions and Consoles

| ID | Question | Recommendation | Where | Status |
| --- | --- | --- | --- | --- |
| AQ-14 **(shaping)** | A session is the UI-free model behind a Console (D-057); read "per tab" in D-038 and D-053 as "per Console" | Yes. | 1.2, 5.1 | Accepted as recommended (D-067) |
| AQ-15 | Shared-state rules: state read at bind time is snapshotted; `SessionState` commands run on the session's serial queue; everything else runs in parallel with concurrency keys, including profile keys for captured `Run` lines | Yes. | 5.3 | Accepted as recommended (D-067) |
| AQ-16 | Undo: one app-wide journal; `Undo` targets the target Console's latest entry; entries addressed by block (`Undo Block #12`); `Show Undo History` lists all; persisted across restarts; entries interrupted by a crash sealed and undoable; retention 200 entries or 30 days plus a blob size cap | Yes. Preconditions are checked before every undo, and a failed precondition explains itself. Showing the target before Enter is AQ-83. | 3.6, 5.4 | Accepted as recommended (D-067) |
| AQ-17 | Actions on results create visible compact blocks; block actions are commands over `BlockRef`; UI-only commands use `Presentation = Silent`; keybindings map to canonical command text; palette on Ctrl+Shift+P; focus arbitration for prompts; one `IItemTransfer` for copy, drag and drop; the keyboard paths and announcer of 10.5 | Yes. Added: a Markdown copy format in `IItemTransfer`; Re-run replays the frozen binding (AQ-84); tab-stack keys (AQ-82). | 3.4, 3.10, 6.1, 6.4, 10.5 | Accepted as recommended (D-067) |
| AQ-18 | Ctrl+C: copies when any selection exists; otherwise stops only the focused running block; a second press escalates external programs to job termination; an in-process command that won't stop can be Abandoned after 5 s | Yes. The case where the caret is in the input editor (no block focused) is AQ-77. | 5.5, 7.6 | Accepted (D-067) |
| AQ-19 | One process per data folder; an always-on instance channel named from the data-folder path, an instance lock, and a "not responding" choice; crash recovery with phase sentinels, safe mode and local crash reports | Yes. | 5.1, 10.9 | Accepted as recommended (D-067) |
| AQ-54 | Console names and AI conversations (D-058 details): default Console name = the folder name of its first Here, made unique and renameable; conversations persisted in `data\ai\conversations\` with history redaction; retention; what reopens at start | Keep the last 50 conversations or 90 days, whichever is more, with delete and "clear all"; reopen the last active conversation. | 5.1, 8.1, 10.2 | Accepted as recommended (D-067) |
| AQ-55 **(shaping)** | A layout with no Console (D-055): where do commands from the palette, keybindings, panel actions and the AI run, which Here applies, and what does the AI Chat see? | Core always keeps one background session that no Console shows; it is the target when no Console exists, with Here = the last-used folder (home on first run); its blocks appear in Activity with "Open in Console"; the AI Chat falls back to it. Alternative: open a Console on demand. | 1.2, 5.1, 6.5 | Accepted (D-067): one hidden background session; its blocks show in Activity |
| AQ-57 | `Navigate` and `Set Environment` started by the AI, RPC, MCP or an extension change the Here the user's next line binds to | Require approval for them from non-user invokers and announce the change in the strip. Alternative: let them change only a scratch copy of the session for that AI turn. | 3.8, 5.3 | Accepted as recommended (D-067) |

### 13.4 External programs and wrappers

| ID | Question | Recommendation | Where | Status |
| --- | --- | --- | --- | --- |
| AQ-20 **(shaping)** | Captured launch recipe: `CreateNoWindow`, redirected streams, suspended start, a per-command job without kill-on-close nested under .NET's `KillOnParentExit`, completion at root exit plus a short drain, lifetimes (attached, detached, separate), one cmd escaping rule, a base environment rebuilt from the registry with a scrub list and refresh, the path rules of 7.3; stop ladder close stdin → CTRL_C → terminate the job | Yes, pending spikes S-01, S-02 and S-15. | 7.3, 7.6 | Accepted as recommended (D-067) |
| AQ-21 | Colour in captured output (N-04): strip all escape sequences and set `NO_COLOR=1`; no SGR interpretation | Yes. Wrappers give colour through native views; reconsider only as an explicit owner decision, never as a hidden terminal (D-044). | 7.3 | Accepted (D-067): escape sequences stripped, `NO_COLOR` set; rich output from wrappers |
| AQ-22 | Escape hatch (N-05) names, now that Console is the panel (D-057): `Run <program> InSeparateWindow`, profile `mode: separate`, "Re-run in separate window", `Open Separate Window`; or the familiar `InConsoleWindow` / `Open Console Window`; optional `hold` (off by default) | The "separate window" names: `Open Console` would read as "open a Console panel". The window itself is outside xTerminal and is the only route for full-screen programs. | 1.2, 7.1, 7.7 | Accepted as recommended (D-067) |
| AQ-23 | Program profiles (`programs.json`): mode, lifetime, concurrency key, encoding, newline, exit-code map, env and query env, argument-aware read-only patterns (`denyArgs`), notes; never user grants; stderr is not an error signal | Yes, one table, user-editable and packable. Added: shipped `destructive` patterns for `rm` (recursive and force flags), and the interactive-CLI entries of AQ-87. | 7.4, 7.5 | Accepted as recommended (D-067) |
| AQ-24 | Helpers and IPC: NativeAOT `xterminal-askpass.exe` and `xterminal-bridge.exe` (modes `edit`, `ctrl-signal`, `hold`, `mcp`) from one project sharing a source-linked message file; per-block tokens on the child channel; four separate pipes (instance, child, control, elevated); a helper self-test at startup | Yes. A separate askpass exe avoids the argument-passing ambiguity of `GIT_ASKPASS`. | 7.7, 10.4, 10.8 | Accepted as recommended (D-067) |
| AQ-25 | Elevated helper catalog (`FileCopy`, `FileMove`, `FileDelete`, `CreateDirectory`, `WriteFile`, registry set/delete, machine environment variables, service start/stop/configure, `RunProcess`), and how to narrow `RunProcess`: (a) only programs that commands declare, (b) a per-invocation confirmation showing the full command line, (c) leave it out | Typed and versioned with the app, not extensible by plugins. For `RunProcess`: (a), and separate-window only in v1. | 3.7, 7.7 | Accepted as recommended (D-067) |
| AQ-26 | Reading D-046's tier 2: a wrapper may parse a tool's documented machine format (porcelain, JSON, logger events) instead of re-implementing it | Yes. It keeps each wrapper small and honest. | 7.8 | Accepted as recommended (D-067) |
| AQ-27 | First wrappers and modules (N-06): Files (built-in), git, dotnet (build, test, run, project awareness), NuGet as its own module, System (`Show System Info`, `Show Resource Usage`) | Yes, in that order; everything else runs captured until a wrapper earns its place: it keeps showing up in the AQ-76 "had to leave xTerminal" issues and has a machine format. A JSON view on captured output (OP-15) comes before any declarative wrapper layer. | 7.8 | Accepted as recommended (D-067) |
| AQ-28 | git through the CLI (porcelain v2 `-z`, Q-026) rather than LibGit2Sharp, with `--no-optional-locks` for queries and git's fsmonitor if status is slow | CLI, and no libgit2 in v1: it matches the user's git exactly (hooks, config, credentials, sparse checkout). | 7.5, 7.8 | Accepted as recommended (D-067) |
| AQ-29 | dotnet build and test route: an out-of-process MSBuild logger plus the minimal console logger captured in parallel and SARIF; a re-run without the logger if it can't load; MTP server mode with a text fallback; TRX for VSTest; binlogs opt-in and deleted after reading | Yes (spikes S-07, S-13). Added: `Run Project` options `Profile` (launch profile) and `Environment NAME=value` for one run; `Watch Project` uses dotnet watch's restart-on-rude-edit variable instead of a key press; `Run Tests Filter` per AQ-89. | 7.8 | Accepted as recommended (D-067) |
| AQ-56 | The unsigned elevated helper in a user-writable folder (D-040 + D-042 + D-052): (a) accept same-user compromise as out of scope and say so in SECURITY.md; (b) at the first elevation, under the UAC prompt that happens anyway, install the helper into an admin-only folder (`%ProgramFiles%\xTerminal\Elevated\`) and always launch it from there (uninstall then needs elevation); (c) sign the helper only (revisits D-042). And lifetime: keep D-052's idle model, or one helper per approved elevated command (a UAC prompt each time, which changes D-052's behaviour) | (b), keeping D-052's idle model with a short idle timeout (60 s). | 3.7, 10.4 | Accepted as recommended (D-067) |
| AQ-59 | Standalone Editor (D-059, placement Provisional): `xTerminal.exe edit <file> [--wait]` forwarded over the instance channel (or starting the app with no Console), opening a standalone Editor window from the same process; `--wait` blocks until Save or Close, so it can serve as an editor for tools run outside xTerminal | Yes. The window is a one-panel window of the HUD host's type, not always on top by default. | 5.1, 7.7 | Accepted as recommended (D-067) |
| AQ-60 | Do detached GUI programs (`Run code .`) and separate-window programs survive xTerminal exiting or crashing? | Yes: they are the user's programs. Only attached console tools die with their Console or the app. | 5.5, 7.3 | Accepted as recommended (D-067) |
| AQ-61 | Environment commands: `Show Environment [Name]`; `Import Environment From <script>` (runs the script once, captured, as `cmd /d /c "call <script> >nul && set"`, and applies the difference as a session overlay after a preview; a one-shot child process, never a hosted shell, D-044); `Use Developer Environment` built on it with vswhere; expansion of `%VAR%` and a leading `~` in path values, shown expanded in the strip | Yes to all four. They restore what dropping D-024 profiles took away, and expansion is always visible. Added: treat `~`, `%NAME%`, `$env:NAME` and `$HOME` in typed path values as input spellings the binder translates, and store the translated form in canonical text, history and library (D-065); in `Run` tails show `%VAR%` expansion on the argv chips and warn when `$env:NAME` or a leading `~` passes through literally (a bare `$NAME` is a normal argument and is not flagged); also `Import Environment From <file>.env`, parsing plain `KEY=VALUE` lines without a shell, with the same preview. D-065 merit note: the cmd harvest is a one-shot captured child that serves real tools (vcvars, emsdk), not a compatibility layer. | 3.3, 4.1 | Accepted as recommended (D-067) |
| AQ-62 | Spellings an alias can't express: a greedy final path argument for `Navigate` only; an explicit, never auto-run `Run cmd /d /c <line>` chooser candidate for unmapped cmd built-ins (a one-shot captured child, D-044, D-046); joining pasted continuation lines | Yes to the greedy `Navigate` path and the continuation offer; yes to the cmd candidate, kept visible and last, and never for a line with shell operators (AQ-78). D-065 merit note: each keeps pasted or habitual text working once, visibly, without adding shell syntax to the language. | 4.5 | Accepted as recommended (D-067) |

### 13.5 AI

| ID | Question | Recommendation | Where | Status |
| --- | --- | --- | --- | --- |
| AQ-30 **(shaping)** | The one harness (D-062): five flat tools (`search_commands`, `get_help`, `search_docs`, `run_command(commandLine)`, `read_block`) where the AI writes command lines parsed like the user's; one grammar-constrained JSON action per step through `IAssistantBackend`, not MEAI function invocation; context from the target Console and named Consoles; the model manager of 8.1 (catalogue as a data pack, `Import Model`, resume, proxy); CPU and Vulkan backends only; inline actions as popovers. This replaces the per-command tool calls sketched in `proposals/ai-harness.md` §9. | Yes. One grammar for people and the model; works with a small local model; align `ai-harness.md` §2, §3, §8 and §9 to match (one shortlist size, one card button set, `?` exchanges as history entries, `ReadFile` dropped or served by a read-only `Show File` through `run_command`; 11.3). The request queue's background tier holds only user-started work. | 8.1-8.3, 8.5, 10.8 | Accepted as recommended (D-067) |
| AQ-31 | Pre-approval of Modifies commands for the AI, or of MCP tools beyond trusted read-only ones | Not offered. Both would amend D-012; the approval card stays quick. | 8.4, 8.7 | Accepted as recommended (D-067) |
| AQ-32 | Provenance floor: plugin, script and extension commands are not auto-run by the AI on their self-declared read-only safety until the user marks the source trusted; AI-written scripts start untrusted; the D-038 allowlist is the rule "trusted ReadOnly" plus user exceptions in one policy store. Should read-only built-ins added by an update be auto-allowed? | Yes; and yes to new built-ins by the rule, listed in `Show What's New`. | 3.8, 8.4, 8.6 | Accepted as recommended (D-067) |
| AQ-33 | MCP client (tools registered as non-typable descriptors; a call asks unless the tool is `readOnlyHint` from a trusted server and allowed; `destructiveHint` always asks); MCP server through `xterminal-bridge mcp`, off by default; the `xtp/1` control API off by default with a token | Yes. | 3.4, 8.7, 9.4 | Accepted as recommended (D-067) |
| AQ-68 | D-023 wants ghost text "from the AI"; D-063 says the model is never called automatically. Drop AI ghost text (history and library only), or keep it as an off-by-default setting that amends D-063? | Drop it for v1. History and library ghost text need no model, and the request queue stays simple. | 4.9, 8.5 | Accepted (D-067): no AI ghost text; ordinary completion ghost text stays |

### 13.6 Extensibility

| ID | Question | Recommendation | Where | Status |
| --- | --- | --- | --- | --- |
| AQ-34 **(shaping)** | Timing: built-ins use the public API from day one; third-party loading follows D-030's "later" with script commands first; the API carries a preview label until then; analyzers and API-compatibility tooling arrive with third-party loading; the embedding API is unstable; plan the move to .NET 12 LTS | Yes. Changing D-030's timing is the owner's call; this design works either way. | 9.1, 9.5 | Accepted as recommended (D-067) |
| AQ-35 | Script and plugin loading: scripts compiled against shipped reference assemblies with a banned-API check, contributing only commands and aliases, in collectible contexts with best-effort unload; plugins loaded at startup in their own contexts; missing contributors kept as placeholders; safe mode | Yes, pending spike S-06. Added: `commands.csproj` references `app\ref\XTerminal.Extensibility.dll` by path until the package is published; `Create Command` pre-fills the mandatory summary and example (D-061). | 9.2, 9.3 | Accepted as recommended (D-067) |
| AQ-58 | `xtp/1` wire shape: LSP-style framing over stdio and named pipes, StreamJsonRpc, the v1 method set of 9.4 with later capabilities, support for the current and previous protocol major, three permission levels (`read`, `run`, `contribute`) | Yes. A small v1 is a small forever-contract. | 3.11, 9.4, 9.5 | Accepted as recommended (D-067) |

### 13.7 Results, panels and look

| ID | Question | Recommendation | Where | Status |
| --- | --- | --- | --- | --- |
| AQ-36 | Panels as live views (a read-only command plus change-feed triggers); live-view runs leave no block, history or pulse; the `IPanel` members; instance keys for Git, .NET Project and Files | Yes. Most panels then need no code beyond a command. Added: panel options are a settings section declared by the panel's module (D-056); `Title`, `Description` and `Icon` feed the Add-panel picker. | 6.5 | Accepted as recommended (D-067) |
| AQ-37 | HUD and rendering: the focus tracker and target-Console rule; tray menu; status items in the Activity header; monitor-relative placement; Tiled Performance as an opaque tinted window; HUD always in the composition mode. If spike S-08 finds the composition mode is per process: (1) run the whole app in it whenever HUD or Glass is on, (2) restart on mode switch and restore the session (running commands lost, amends D-055), or (3) opaque HUD windows in Performance | Option 1 if S-08 shows the latency difference is under one frame; otherwise option 3. The focus tracker and target-Console rule are needed by M1 (several panels and the palette), so decide that part before M1 and the HUD parts before M4. Also: in HUD mode the palette opens on the cursor's monitor (D-055), and status items fall back to the tray when no Activity panel is open. | 6.5, 6.6, 6.7 | Accepted as recommended (D-067) |
| AQ-38 | Attention and pulse: one attention model and the state-to-surface table of 6.6; purple (the old bell slot) for "AI is working"; an approval hue that isn't the cyan accent (DL-09); needs-input uses the approval hue; the user's own Destructive confirm doesn't pulse; a warning rail colour distinct from the amber background-finished pulse; success pulses for runs of 3 s or more; "long" = 10 s | Yes to all, but keep approval and "AI is working" clearly apart: magenta for approval and needs-input, and "AI is working" as a motion cue on the AI status item rather than a second purple-family hue. Add a `status.running` token, defaulting to the accent, so a theme can separate "running" from "focused" (D-054 reserves cyan for focus, selection, links). If decided before M1, M1 ships these hues as token defaults instead of D-017's blue. | 5.2, 6.6, 7.3 | Accepted (D-067), owner's hues: violet for needs approval and needs input, purple for AI is working (not the recommended magenta and motion cue) |
| AQ-39 | Font placement: Inter for chrome and prose, JetBrains Mono for input, code, captured text and id columns; and the shape and density defaults (DL-04, DL-05) that M1's token packs need | Yes; corner radius 6-8 px and compact density by default, with a comfortable option. | 6.7 | Accepted as recommended (D-067) |
| AQ-40 | Menu button contents (R-018) | File, Edit, View, Console, Help, generated from registry categories. | 6.4 | Accepted (D-067): File, Edit, View, Console, Help |
| AQ-41 | D-024 profiles (shell presets) no longer fit (D-044): drop them, add no workspaces, use named layouts (D-055) and session restore | Yes. Reword D-024 to keep only session restore. | 1.2, 10.2 | Accepted (D-067): profiles dropped; session restore kept |
| AQ-42 | What session restore brings back | Always: layout, panels, each Console's name, Here, navigation and environment overlay (sensitive variable values as names only) and the rows of blocks interrupted by a crash; block results optional and off by default. Conversations are kept separately (AQ-54). Added: names-only variables are unset, not empty, and the first block lists them with a "Set" action; with block results on, Problems and Test Results show them marked stale; after a normal exit that stopped long-running blocks, offer the same "Re-run?" rows as after a crash. Tray residency stays HUD-only (D-057). | 10.2 | Accepted (D-067): layout, Consoles, each Here, environment overlay, interrupted commands; old block results not restored by default |
| AQ-53 | First run: a short welcome block in the first Console (try a few commands, pick Glass or Performance, optional model download), never a wizard | Yes. | 6.8 | Accepted (D-067): welcome block, no wizard |
| AQ-65 | The HUD hotkey (D-057: ``Ctrl+` ``): register it only while HUD mode is on, and on a conflict notify and offer "Change hotkey". ``Ctrl+` `` is also Visual Studio Code's terminal toggle, which the target audience uses. | Register only in HUD mode, handle conflicts as described, keep ``Ctrl+` `` as the default; the owner may reconsider the key itself. Showing the HUD puts the caret in the last-focused Console's input; hiding it returns focus to the window that was in front before. | 6.5 | Accepted as recommended (D-067) |
| AQ-66 | Attention when no xTerminal window is visible: taskbar flash in Tiled mode, tray-icon state and badge in HUD mode, optional Windows toasts for configured events (approval always in the app), with per-event "notify when hidden" settings beside the D-017 pulse settings | Taskbar flash and tray state on by default; toasts off by default. The roadmap moves the Tiled taskbar flash and an overlay badge (failed, needs input) into M1, since the IDE often sits in front from day one; tray state and toasts stay in M4. | 6.6 | Accepted as recommended (D-067) |

### 13.8 Cross-cutting

| ID | Question | Recommendation | Where | Status |
| --- | --- | --- | --- | --- |
| AQ-43 | Storage: JSONL/JSON stores, settings split across files, one `policy.json`, the comment-preserving patcher, `Set Setting` as the one way to change a setting, history keys, format versions, the durability rules of 10.2, `Export Settings` / `Import Settings`, the D-056 settings registry | Yes. No database until a measured need. Added: command defaults as module settings that a parameter default can name (3.3); approval rules described in the settings registry but written only through `Grant`; the docs pipeline step (10.8, 10.10); `Open Data Folder` and the "What xTerminal keeps" page (10.2). | 4.9, 10.1, 10.2 | Accepted as recommended (D-067) |
| AQ-44 | Performance targets replacing D-022's terminal metrics (section 10.6); background GIF fallback; zoom | Yes, measured from the first slice. | 6.7, 10.6 | Accepted as recommended (D-067) |
| AQ-45 | Large results: caps of 200k items or 64 MB of text, captured text beyond the cap to a file opened in the Editor, no spilling of items; find; binary detection; "Export to file" for large copies | Yes; caps editable in settings. Added: follow mode for streaming blocks (pinned to the newest line until the user scrolls up, then "Jump to latest"). | 6.3 | Accepted as recommended (D-067) |
| AQ-46 | Testing strategy (section 10.7) and slices (section 12.3) replacing roadmap M0-M2 and the VT lines in `process.md`, with the installer and release pipeline in slice 2. Does D-030's "first version" for layer 2 mean before the first public release? | Yes to the strategy and slices. Read "first version" as the first feature-complete release (slice 5); if it means the first public build, `xtp/1` v1 moves into slice 2 or 3. | 10.7, 12.3 | Accepted as recommended (D-067) |
| AQ-47 | Reword stale text per section 11.3 (D-007, D-008, D-013, D-014, D-015, D-017, D-018, D-022, D-023 vs D-063, D-024, D-025, D-026, D-038, D-053, D-055, D-063 wording, D-064 multi-step, D-066 build time, `process.md`, R-001, R-002, R-003, R-004, R-009, R-012, R-016, R-017, R-018, `panels.md`, and all four proposals including `native-command-environment.md`) | Yes, as new entries that supersede the old wording. D-014 and D-064 wait for AQ-94 and AQ-79. | 11.3 | Accepted as recommended (D-067) |
| AQ-48 | Names: the approved verb list; git command names; `Show Commit History` (git) vs `Show Command History` (xTerminal); `Open Panel <Name>`, `Focus Panel`, `New Console`, `Close Console`, `Clear Console`; the escape-hatch names (AQ-22); `Create Command <Name>` (scaffold) vs `Create Command <Name> With Assistant "..."`; `Show Commands`, `Show Library`, alias commands, `Set Setting`, `Refresh Environment`, `Trust Repository`, `Find Program`, `Gather Panels`, diagnostics commands; block references `#12` scoped to a Console (`Logs#12` from another one); rules XT0101-XT0107 and XT0201, plus a test that fails on duplicate display names; the collisions and the library-area name in AQ-81; `Find Text`, `Open Data Folder`, `Switch Mode`, `Show Hints`, `Show Keys` | Approve a short verb list and these names before the first module; rules as registry validation for built-ins now, analyzers (errors for built-ins, warnings for plugins) when third-party loading ships. Command names in this document are illustrative until then. | 4.5, 6.4, 9.6 | Accepted as recommended (D-067). Reopened by D-070: names replaced (one word, then arguments), and the word list in 9.6 comes back to the owner as part of the D-070 spec (Proposed). |
| AQ-49 | Installer tooling, upgrade with a running instance, an update notice and `Show What's New` | Inno Setup (per-user, preserves `data\`, close-applications backstop), subject to the D-011 licence check; a manual `Check For Updates` command, no background check. | 10.8 | Accepted as recommended (D-067) |
| AQ-50 | Secret handling: the `Secret` type, `[Sensitive]`, sensitive `Set Environment` names, redaction patterns, history exclusions; DPAPI only if credentials are ever stored | Yes. | 3.3, 10.4 | Accepted as recommended (D-067) |
| AQ-51 | Input editor control and Editor component: AvaloniaEdit shared by both, `IEditorService`, `ITextFileCodec` preserving encoding and line endings | AvaloniaEdit if spike S-08 passes; otherwise a plain `TextBox` for input and a simpler Editor. Added: `OpenAsync` takes an optional line and column (AQ-86). | 4.9, 7.7 | Accepted as recommended (D-067) |
| AQ-52 | C# REPL | Later, as an out-of-process REPL host. | 9.3 | Accepted as recommended (D-067) |
| AQ-63 | Privacy: no telemetry and no automatic crash upload; crash reports shared only through `Export Diagnostics` (redacted); every network touch point listed, with per-item switches and an "Offline mode" master switch; online NuGet search only on an explicit trigger (a second Tab or "search online") or for feeds in `nuget.config`, never for prefixes typed into other parameters | Yes to all. | 7.8, 10.3, 10.4, 10.9 | Accepted (D-067): no telemetry; online lookups only when triggered; Offline switch |
| AQ-64 | Localisation: canonical text, `Format` and `Parse` are culture-invariant (3.3); wrappers decide from codes and machine formats, never message text. Are UI strings and docs localisable, and do command words stay English? | English command language only (canonical text is a stored contract); UI strings in resources from day one; no translations in v1. | 3.3, 10.7 | Accepted (D-067): English command language; UI strings in resources; no translations in v1 |
| AQ-67 | Supported platforms: minimum Windows version, x64 and arm64, CPU baseline | Windows 11 only (D-068), x64 first, arm64 once the llama.cpp backend is verified there. | 10.8 | Accepted, modified (D-068): Windows 11 only, x64 first |
| AQ-69 | Which opportunities in section 14 to adopt | Per the recommendation column of section 14. | 14 | Accepted (D-067): OP-01 to OP-14 adopted, each in its roadmap milestone; OP-15 to OP-19 adopted by D-069 |

### 13.9 Added by the daily-use and first-week review

Questions raised by reviews of daily use, the first week of a new user, a D-065 "new, not retro"
audit and a decision-integration check. AQ-70 to AQ-76 live in `roadmap.md`; numbering continues
here. Bundled questions have lettered parts that can be decided separately. D-069 accepts the
recommendations, except AQ-81 (replaced by D-070) and AQ-93 (answered "no" by D-071).

| ID | Question | Recommendation | Where | Status |
| --- | --- | --- | --- | --- |
| AQ-77 **(shaping for the M1 gate)** | Ctrl+C while the caret is in the input editor and nothing is selected. AQ-18 stops only "the focused block", but after Enter the caret stays in the input, so no block is focused, and the M1 exit test "stop `npm run dev` with Ctrl+C" has no defined target. | (a) Empty or unchanged input: Ctrl+C stops the block most recently started from this input, if it is still running. Whenever such a target exists the strip names it ("Ctrl+C stops #14 npm run dev"). (b) Input holding typed text: the first Ctrl+C moves focus to that block (or opens the running tray with it preselected when several run) and shows "Ctrl+C again stops *name*"; typed text is never discarded. (c) Any other running block needs explicit focus, and Ctrl+C with a selection still copies. This keeps AQ-18's "no mis-aimed kill" rule, because the target is shown before acting. | 5.5, 6.1 | Accepted (D-069) |
| AQ-78 | Shell operators in a typed line or a `Run` tail (`&&`, `\|\|`, `\|`, `>`, `>>`, `<`, `2>&1`, `&`, a standalone `;`), and a leading `export NAME=value`, `set NAME=value` or `$env:NAME=`. Today they reach the program as literal arguments. | Flag only **unquoted tokens that stand alone**; never characters inside a larger token (`-clp:NoSummary;ForceNoAlign`, `/p:A=1;B=2`, `"Name~A\|B"`) and never a quoted operator. Such a line doesn't run on Enter: the strip says "`&&` isn't a sequence here; it would be passed to dotnet as an argument" and Enter opens the chooser with translations: run the first part (the rest kept as the next line, AQ-79), Ctrl+F filter mode or `Find Text` (AQ-85) for `\| findstr`/`\| grep`, Export for `>`, `Set Environment` for `export`/`set`/`$env:`, and the `?` hint. Never offer the AQ-62 `Run cmd /d /c` candidate for these lines (it would bring back shell sequencing, D-065). | 4.1, 4.3, 4.8 | Accepted (D-069) |
| AQ-79 | Multi-step chores and multi-line paste. D-064 sends multi-step needs to "the Command Library or script commands", but library entries are single command templates (10.2), and pasted lines only get "Create script command" (C# authoring, M3). (a) Add a library entry kind **Steps**: an ordered list of canonical lines run as separate blocks, stopping at the first Failed or Cancelled block; no variables, conditions or loops (D-047). Or (b) amend D-064 so multi-step means script commands only. (c) From M1, keep pasted lines as a visible **queue**: line 1 in the input, each Enter fills the next line, one command per line. | (a) and (c). Steps are created with "Save blocks #12-#15 as steps" and from a multi-line paste; "Create script command from these lines" stays as the second choice from M3. Steps are the edge of D-047, so this is the owner's call. | 4.9, 10.2 | Accepted (D-069) |
| AQ-80 | Teaching packs: coverage and translation rules. (a) A public **common-spellings list** (about 50 bash, cmd and PowerShell spellings, including `--help`, `-h`, `/?`, `man`, `Get-Help` → `Help X`), each row an alias or a **teaching-only entry** that shows a one-line explanation and suggested lines in the chooser and never runs (`sudo`, `source`, `history`, `exit`, `export`); every row checked by the registry test and added to the Spike LANG corpus. (b) `rm`: separate match rows `rm -r\|-R\|-rf\|-fr {Path}` → `Delete Folder {Path}` and `rm {Path}` → `Delete File {Path}`, both to the Recycle Bin, with the strip noting that `Permanently` skips it; a pack row never maps to a Destructive option. (c) Explicit rows for Windows name clashes (`find . -name {Pattern}` → `Find Files {Pattern}`, `sort`, `tree` as needed), so a Unix spelling never silently reaches the same-named Windows tool. (d) Viewer rows: `cat\|type\|more\|less {File}` → `Show File`, `nano {File}` → `Edit File`, `top\|htop` → `Show Resource Usage`, `which\|where {Program}` → `Find Program`; the separate-window profile stays for `less`/`more` without a file and for vim and diskpart. (e) The flag grammar expands bundled single-letter flags (`-la` = `-l -a`), and pack authors may mark flags as accepted with no meaning (`-l`, `--oneline`) with a visible note. (f) Scope rule: map the few flags people actually type, never full flag parity. (g) `touch`: a `Create File` command or a teaching entry. | Yes to (a)-(f); (g) a teaching entry pointing to `Edit File`, since an empty file is rarely the goal. The Enter rule (4.3) and the leftover-token rule (4.5) stay as they are; destructive `Run rm` is caught by its profile (7.4). | 4.5, 7.4, 10.7 | Accepted (D-069); (a) amended by C9 and (b) by one `rm` row family with no Destructive mapping in any layer (13.10), Proposed (D-070 spec) |
| AQ-81 | Name collisions a newcomer hits (with AQ-48). (a) `Show Files` (list a folder) and `Show File` (view content) collide once plurals are accepted (4.1). (b) 9.6 lists `New` as a verb to avoid, yet `New Alias` and `New Console` are the documented names. (c) `Save Changes` (git commit) sits next to saving a file in the palette. (d) The library area has three names: Command Library (D-018), My Library (D-057) and `Show Library`. | (a) Rename to distinct nouns, e.g. `Show Folder Contents` (list) and `Show File` (content); not bare `Show Folder`, which would sit next to `Show Folder Tree` (Files panel, 6.5). Add the duplicate-name test with plural folding and shared-prefix pairs. (b) `Create Alias`, `Create Console`. (c) Show a category tag ("git") in the palette and completion; test `Save Changes` against `Commit Changes` in the newcomer test (AQ-93), since "commit" may earn its place on merit (D-065). (d) "My Library" in every user-facing string. | 4.1, 6.4, 9.6 | Replaced by D-070 |
| AQ-82 | One key table for the input editor. Down is both history (4.9) and "select the runner-up" (4.3); Tab has four jobs; the Destructive confirm key is not named (6.1); the welcome block promises "five keys" without naming them (6.8); Tiled tab stacks have no next/previous-tab key. | Down stays history; the runner-up is reached with Alt+Down or through the chooser. The Destructive confirm button shows its key on the button. The five welcome keys: Ctrl+Shift+P palette, F1 help, Tab complete, Ctrl+. actions, `?` ask. Ctrl+PageDown / Ctrl+PageUp move between tabs of a Tiled stack. Tab keeps its four jobs because only one applies at a time, in a fixed order: copy the chooser's candidate (chooser open), next template placeholder (placeholder active), accept the completion (menu open), accept ghost text. Focus leaves the input with Ctrl+Tab and F6, never Tab. `Show Keys` is generated from the keybinding registry. | 4.3, 4.9, 6.1, 6.8 | Accepted (D-069) |
| AQ-83 | `Undo` target. `Undo` reaches the newest **journaled** entry, which may be older than the block the user means (after `Run npm install`, which isn't journaled), and as a user-invoked reversible command it runs at once (3.8), so 1.3's "says what will be reversed before doing it" doesn't hold. | Resolve the target at bind time and show it in the strip: "Undo → #7 Copy Folder templates (delete 12 copies to the Recycle Bin)", naming newer blocks that can't be undone ("#8 Run npm install can't be undone"). If the target isn't the Console's newest block, Enter asks for an inline confirm. List what can't be undone on the `Undo` help page. No Redo and no Ctrl+Z on blocks for now (D-048). | 1.3, 5.4 | Accepted (D-069) |
| AQ-84 | Block lifetime semantics. (a) Re-run: does `Rerun Block #n` (and the footer Re-run) replay the frozen BoundCommand, or re-parse its text so `Last` may now mean another block? (b) `Clear Console` (`cls`, `clear`): what happens to `#n`, `Last`, undo entries and AI context? | (a) Re-run replays the frozen BoundCommand: same Here, environment snapshot and resolved `Last`/`Selection`/`#n` items; an item that no longer exists becomes a per-item error, never a substitution. Recalling text (Up, Ctrl+R, palette) is re-typing and binds afresh, and the strip shows the new values. Crash-restore "Re-run?" (10.9) opens the line in the input instead of running it when it contains `Last`, `Selection` or `#n`. (b) `Clear Console` is a view operation: blocks are hidden but stay addressable, numbering continues, `Last` and the journal are unchanged, "Show cleared blocks" brings them back, and the clear marks the start of the assistant's default context for that Console (explicitly shared or named blocks still count). | 5.3, 8.2, 10.9 | Accepted (D-069) |
| AQ-85 | Searching text inside files. No command does it in M1 or M2; `grep -r`, `findstr /s`, `rg` and `Select-String` fall to captured text or the chooser. Add `Find Text "pattern" [In <folder>] [Matching <PathPattern>] [Regex] [CaseSensitive]` to Files, or a `Containing "x"` option on `Find Files`? | A separate `Find Text` in the M1 Files module. ReadOnly, declares `ReadsContent` (so its preview states any cloud placeholders it would download, and offline placeholders are skipped by default), skips binary files, `bin` and `obj`, streams `TextMatch` items (path, line, column, preview) grouped by file, cancellable. Its location converts to `FilePath`, so open-at-line (AQ-86) and Explain come free. `.gitignore` awareness (or delegating to `git grep -n -z` inside a repository) only once the git module lands in M2. Teaching rows for `grep -r`, `findstr /s`, `rg`, `Select-String`/`sls` (AQ-80). `Replace Text` is not proposed. | 7.8 | Accepted (D-069) |
| AQ-86 | Opening a code location. `IEditorService.OpenAsync` takes no line, and the default action on a `Diagnostic`, a test failure or a stack frame is unspecified, so the dev re-finds the line by hand in the IDE. | Add an optional line and column to `IEditorService.OpenAsync` (7.7) and use it from the default action of every item with a location, so the built-in Editor opens at the line. Add one setting, "Open code locations with": built-in Editor (default) or an external command template such as `code -g {path}:{line}:{col}`, with two or three preset templates as pack data and no IDE auto-detection. "Open in Editor panel" stays the second action. OP-12 stays the richer M5 route. | 3.10, 6.2, 7.7 | Accepted (D-069) |
| AQ-87 | Interactive CLIs on the captured route. `docker login`, `gh auth login`, `npm init`, `npm create` refuse, drop their menus or wait on the invisible console; "Waiting for input?" can't reach `CONIN$` readers; "Re-run in separate window" re-runs from scratch. | (a) Extend spikes S-01/S-02 with a short matrix of daily CLIs (git, dotnet, npm/npx, docker, gh, az, winget, pip) and ship the results as `programs.json` entries using the existing `args` field. (b) A few profile-level detectors for well-known non-TTY refusal messages; when one fires the block offers "Run in separate window" and "Always for this", which writes a user override to `data\programs.json`. (c) "Re-run in separate window" on a Modifies run warns that the command runs again from the start. (d) One Docs paragraph: captured runs behave as the tool does in CI. | 7.3, 7.4, 7.7, 12.2 | Accepted (D-069) |
| AQ-88 | git conflicts and in-progress operations, beyond D-020's list. No item kind, status or banner represents an unmerged file or a merge or rebase in progress, though M2's exit criteria test conflicts. Also: does `Create Branch` switch to the new branch? | (a) `GitChange` gets an Unmerged kind (porcelain v2 `u` lines) with "Open" and "Mark Resolved" (= `Stage File`). (b) `RepoStatus` reports a merge, rebase (n/m) or cherry-pick in progress from git's state files, shown in the status item and as a Git-panel banner with Continue and Abort (captured `git rebase/merge --continue/--abort` at first). (c) `Create Branch` doesn't switch; a `Switch` option does both. Clone with progress and a structured pull result stay later (M2 scope risk). | 7.8 | Accepted (D-069) |
| AQ-89 | Re-running tests. The Test Results panel's "re-run failed" is Agreed (`panels.md`), but its only mechanism, the `TestResult → TestFilter` conversion, sits in OP-09, which nothing may depend on. | Move into M2 core: a `Filter <TestFilter>` option on `Run Tests`, the `TestResult → TestFilter` conversion, and the actions "Run this test" and "Run failed tests". The .NET CLI pack maps `--filter {f}`, `-c`, `-f`, `--no-build` and `--no-restore`. The rest of OP-09 stays optional. | 6.5, 7.8, 14 | Accepted (D-069) |
| AQ-90 | What a `?` proposal shows. (a) An accepted proposal is a user-run line, so a Modifies proposal runs on Enter with no preview; today the `Preview` in 1.3's example depends on the model. (b) Nothing tells the user what the assistant used before or after it answers (only the chat shows "AI saw"). | (a) A harness rule, not a model habit: a proposal whose effective safety is Modifies and whose command has an Exact or Described preview gets `Preview` appended, and the one-line explanation names the safety ("changes files, undoable" / "can't be undone"); not for `Run` proposals, where the Invocation preview repeats the line; a setting turns it off; covered by the eval set. (b) Each proposal carries a "used: Here, #12-#14" line, clickable to show the redacted context, and one Docs page "What the assistant can see" states that inference is local (D-010). | 8.2, 8.5 | Accepted (D-069) |
| AQ-91 | The Problems panel's "Ask AI to fix" (`panels.md`, Agreed) and `ai-harness.md`'s "Fix" and "Summarise" inline actions are realised only as `Explain`. (a) Rename the Problems action "Explain" and drop Fix and Summarise from `ai-harness.md`; or (b) "Fix" = Explain with the `Diagnostic` and its source span as context, whose answer may propose a command line through the normal approval card or the input line, with "Continue in chat". | (b), with no new edit machinery beyond existing commands and approval; Summarise moves to the backlog. | 6.5, 8.5 | Accepted (D-069) |
| AQ-92 | First run and the first week. (a) The welcome block says `git status` "works and teaches", but until M2 it resolves to `Run git status`. (b) The default side panel is not named. (c) No command enters HUD mode, and the first switch makes the window vanish into the tray. (d) One-time hints cover only the first alias, failure and long command. | (a) Welcome text follows the installed milestone. (b) The default side panel is Files, plus one welcome line about the palette and `Open Panel`. (c) `Switch Mode HUD` / `Switch Mode Tiled`; the first switch to HUD says where the window went (tray, ``Ctrl+` ``). (d) Add one-time hints for the first chooser, the first Destructive confirm, the first needs-input chip and the first Ctrl+C in the input (AQ-77), all replayable through `Show Hints`. Keep the list short. | 6.5, 6.8 | Accepted (D-069) |
| AQ-93 | Newcomer usability. Every gate measures the owner (Spike LANG's writing test, the AQ-76 checklists), who wrote the grammar and aliases. | Before the first announced preview (AQ-75), and ideally once after Spike LANG: 3-5 developers who know bash or PowerShell and haven't seen the docs get a scripted first hour (find and open a file, search text, copy a folder and undo it, stop a dev server, commit, find where settings live, open the Git panel, ask the assistant). Measure tasks completed, chooser openings, docs lookups and abandoned attempts; feed misses into AQ-80 and AQ-92. Observational and local, no telemetry (AQ-63). | 10.7 | Accepted: no test; feedback via GitHub issues (D-071) |
| AQ-94 | Glass-mode fallback order. D-014's chain starts with Mica, which isn't see-through; D-054 asks for "strong, see-through glass ... for the window in Glass mode". On Windows 11 Mica succeeds, so Acrylic is never reached. | Glass mode uses Acrylic → tint → opaque, with Mica offered as a "subtle" glass style setting. This amends D-014's fallback order. Spike S-08 tests in-app blur over both. | 2.5, 6.7 | Accepted (D-069) |
| AQ-95 | Community cheat sheets (D-018). Their lines (`find . -name '*.txt' -exec rm {} \;`, `ps aux \| grep x`) are mostly neither canonical templates nor working Windows lines, yet 10.2 promises both "they resolve through aliases or `Run`" and "entries are canonical templates validated against the registry". | At import, keep an entry as a runnable template only if it resolves through the alias packs to a canonical command whose placeholders map to parameters. Store the rest as reference-only search results (source label, original text, a "Translate with `?`" action, D-063). Measure the Windows-relevant share of a source before importing it. | 10.2 | Accepted (D-069) |

### 13.10 Added by the one-word language spec (D-070, D-072)

D-070 (one word, then arguments) and D-072 (the Vocabulary) are Accepted as principles. Their
details are in sections 3.1, 3.2, 3.4, 4, 8.3 and 9.6, marked **Proposed (D-070 spec)**: the
owner approves them as one spec. This section lists where the spec amends earlier Accepted text
(C1 to C13, cited in the body), and the five word choices that are still open (AQ-96 to AQ-100).

**Conflicts with Accepted text, stated rather than silently resolved.** Status of every row:
Proposed (D-070 spec).

| # | Conflict | Resolution |
| --- | --- | --- |
| C1 | **Id shape.** 3.1 gave `files.copy-folder`; D-072's example is `files.delete`. | A one-time tidy-up to `<module>.<word>[-<kind>]` before the first release (nothing has shipped); ids never change after that (AQ-03). Old ids: `git.show-changes` → `git.status`, `git.save-changes` → `git.commit`, `git.switch-branch` → `git.switch`, `core.navigate-up` → `core.navigate`, `files.show-files` → `files.list`, `core.clear-console` → `console.clear`, `files.delete-folder` and `files.delete-file` → `files.delete`, `files.copy-folder` → `files.copy`, `dotnet.build-project` → `project.build` (provider-neutral, D-049), `core.set-setting` → `settings.set`. |
| C2 | **Shadowing.** AQ-10 lets a confirmed user alias shadow a command; D-072 says default names are always accepted. | D-072 is newer, so shadowing goes: a user spelling can never equal a command word (4.5). AQ-10 is amended. |
| C3 | **Stored text vs stored ids.** D-072 contradicts the text-based stores of 4.3 ("canonical full form"), 5.7, 6.4, 10.2 and the user's `line` aliases. | Every store holds an id form: **unbound** for things you recall or reuse, **bound** for replay (4.10). |
| C4 | **Stable contract.** AQ-03 makes only ids stable. | The stable contract is ids, parameter names (C# property names), kind, option and role ids, each value type's canonical `Format`, **and shipped default words**. A changed default keeps its old word as a permanent accepted fallback, which preserves 3.1's "old name becomes a synonym". Words the user chooses are not part of it. |
| C5 | **9.6 listed `Commit` and `New` as synonyms to avoid.** | `Commit` becomes the command word, and `Save` loses its git meaning. `New` stays a synonym (of `Create`). |
| C6 | **D-053 short forms** (`DefaultForVerb`, AQ-09) | Replaced by plain readings (4.2). AQ-09's guarantee carries over: built-in plain readings are a stable contract, plugins can't add one to a built-in word, and plugins can't add kinds to built-in words whose plain readings take unchecked bare words (4.1). |
| C7 | **4.1's special translation** of `export`/`set`/`$env:` | `set NAME=value` parses natively as `Set`. `export ...` and `$env:...` become ordinary pack rows (4.5). |
| C8 | **"Scripts store IDs" (D-072)** vs scripts that call commands by text | C# scripts call commands by typed class or by id. A text line in a script (`ctx.Run("Delete bin")`) is parsed with **default words only**, which C4 makes stable. A recorded deviation: the text stays in the script, and it is safe because default words are a contract. |
| C9 | **AQ-80a** marks `exit` and `history` as teaching-only | They become runnable rows (`Close`, `Show history`). AQ-80b's two `rm` rows become one row family to `Delete`, and no row in any layer maps to an option that raises safety to Destructive. |
| C10 | **4.3 made an existing path the 4th source**, so a bare folder name navigates | A token that is a command word is always the command. The folder is reached with `.\build` or `Navigate build`, and the strip shows that as the runner-up. |
| C11 | **AQ-08's "Remember this choice"** writes an alias | Kept for heads that aren't command words (typos, unknown words), where it writes a spelling. Not offered for ties between readings of one command word: the chooser teaches the explicit form instead. |
| C12 | **`Run Tests Last`** clashes with the special word `Last` | It becomes `Test Failed` (a keyword). |
| C13 | **D-072: "AI suggestions use the user's words"** vs the model prompting in default words (8.3) | The rule is about what the user sees, and that is met: every proposal is re-rendered in the user's words before it fills the input or reaches an approval card. The model works in default words, with a glossary of the user's renames. A recorded reading of D-072, not a departure from it. |

**Tensions found while integrating, not resolved here:**
- OP-15 (Accepted, D-069) rejects a fixed-width "View As Table" on captured text, while 9.6 lists
  `View #n As Table` as a `View` reading for blocks.
- OP-18 (Restart, Accepted, D-069) is folded into `Run #n`, which stops a running block first
  (AQ-99); `Restart` is a spelling of `Run`.
- 10.9 now stores the bound form of interrupted blocks (4.10), but AQ-84 still opens lines with
  `Last`, `Selection` or `#n` in the input instead of replaying them.
- The API names `IModuleBuilder.AddAliases` (9.2) and `registry/registerAliases` (9.4) keep the
  word "aliases"; the spec gives them no new name.
- AQ-64 says the command language is English only; with D-072 the default words stay English, but
  the user's own words can be anything that passes validation (4.5).

**Open word choices.**

| ID | Question | Recommendation | Where | Status |
| --- | --- | --- | --- | --- |
| AQ-96 | The word for cancelling a merge, rebase or cherry-pick in progress: `Cancel` (with `Abort` as a spelling), or git's `Abort` | **`Cancel`.** It's plain English and less alarming, and `Cancel` with nothing in progress hints at `Stop #n`. | 4.5, 7.8, 9.6 | Open |
| AQ-97 | Glass and Performance: one `Switch mode` covering Tiled, HUD, Glass and Performance, or a separate `Switch effects Glass` / `Switch effects Performance`? And should the `HUD` value stay, given that it's an abbreviation? | **`Switch effects`.** `Switch mode Glass` while in HUD mixes two unrelated settings. Keep `HUD` as the mode's established name, with help text spelling out "heads-up display". | 6.4, 6.7, 9.6 | Open |
| AQ-98 | Live CPU, memory and disk graphs (System Monitor, panel 14): `Show usage`, or fold them into `Show system` with the System Info panel? | **`Show usage`.** The two panels are separate Agreed designs, and "resources" would read as .resx files to .NET developers. | 6.5, 7.8, 9.6 | Open |
| AQ-99 | `Run #n` replaces `Rerun`, `Restart` and "Retry": it replays the frozen binding, and stops the block first if it's still running | **Yes.** Two fewer words and the same AQ-84a semantics. `Rerun`, `Restart` and `Retry` stay as spellings of `Run`, and the strip says when a block will be stopped. | 4.2, 4.8, 5.3, 9.6 | Open |
| AQ-100 | Making a ReadOnly block a live panel: `Watch #n` or `Open #n` | **`Watch #n`.** "Run again when things change" is what `Watch` already means (OP-08). `Open #n` reads as "open the output in an app". | 3.8, 6.5, 9.6 | Open |

---

## 14. Opportunities (proposed)

Ideas that fit the vision and D-048 but that no decision requires. **OP-01 to OP-14 are adopted
(AQ-69, D-067)**, each in the milestone the roadmap places it, and **OP-15 to OP-19 are adopted
too (D-069)**. Command names follow D-070 (9.6). Nothing in sections 1-12 depends on any of
them.

| ID | Opportunity | Fits slice | Recommendation | Status |
| --- | --- | --- | --- | --- |
| OP-01 | **Typed filter and sort as data.** One UI-free `ItemQuery` record (column filters with fixed operators per column type, sort keys, group, columns, take) evaluated over `ResultBuffer`. The Table view's sort and filter write the block's query, and `Selection`, Copy, Export, `block/items` and `read_block` honour what the user sees. "Keep as block" turns the view into `Filter Last Where Size Above "10 MB" SortBy Modified`, which teaches the command and becomes `Last`. Composition without pipes or an expression language (D-047, AQ-11). | 2 (query and view), 2-3 (commands) | Yes, with column-type operator words only | Accepted (AQ-69, D-067) |
| OP-02 | **The AI queries results instead of reading them.** Optional flat fields on `read_block` (`where`, `orderBy`, `groupBy`, `take` ≤ 50) built on OP-01, plus cheap per-column aggregates in each block's context. Answers cite the block and query and open the same filtered view. | 4 | Yes, if OP-01 is adopted | Accepted (AQ-69, D-067) |
| OP-03 | **Block references as values.** Today `#12` is only a `BlockRef` for block actions (3.10, AQ-17). The proposal: let `#n` also bind any collection parameter, resolved at bind time like `Last` (honouring the block's view), frozen into the BoundCommand; completion after a collection parameter lists recent blocks. `Last` becomes shorthand for the newest block with items. | 2 | Yes (a grammar change, so with AQ-07) | Accepted (AQ-69, D-067) |
| OP-04 | **Compare runs.** A generic `ResultDiff` over item keys and columns producing `ItemChange` items: "Run again and compare", `Compare #12 #18`, live views highlighting what changed, "3 newly failing, 2 fixed" on test and build blocks, a `ResultChanged` status event for pulse rules. | 2 (engine), 3 (test and diagnostic deltas) | Yes | Accepted (AQ-69, D-067) |
| OP-05 | **Script object model.** `ICommandInvoker.QueryAsync<T>(line)` for ReadOnly commands, `Items<T>` so a script parameter binds `Last`, `#12` or `Selection` to full records, and a read-only `IBlockReader`, shaped like `block/get` and `block/items`. Best decided while the API skeleton is built, since built-ins compile against it (AQ-03, AQ-11). | 1-2 | Yes | Accepted (AQ-69, D-067) |
| OP-06 | **One `BlockRecord` format.** A versioned record (texts, Here, invoker, state, duration, view, items as `{typeId, json}`) through the redaction rules, used by restore, RPC `block/get` and `Save #12 To bug.xtblocks`; opening such a file shows read-only blocks; CSV, JSON, Markdown and HTML exporters over the same record. | 2 (format), 5 (export and open) | Yes for the format; notebooks not proposed | Accepted (AQ-69, D-067) |
| OP-07 | **Undo groups and checkpoints.** `groupId` and kind on journal entries (assistant conversation, script run, user checkpoint), `Create checkpoint "before cleanup"`, `Undo checkpoint "before cleanup"` and "undo everything the assistant did in this conversation" as one combined, precondition-checked plan. | 2 (checkpoints, scripts), 4 (assistant) | Yes (extends AQ-16) | Accepted (AQ-69, D-067) |
| OP-08 | **`Watch <command line>`.** Run a user-started ReadOnly command, `Build` or `Test` (`Watch Test`) again in the same block on change-feed events, showing the OP-04 delta; never for Destructive commands; an AI- or RPC-started watch needs approval as a whole. A structured build-and-test loop without scraping. | 3 | Yes | Accepted (AQ-69, D-067) |
| OP-09 | **Workspace model for .NET.** One observable model (solution → projects → TFMs, references, packages from `project.assets.json`, test projects) invalidated by the change feed; the conversion `FilePath → ProjectPath`, so `Build` and `Test` become actions on files, changes and diagnostics, and `Test Failed` re-runs exactly the failed tests through the `TestResult → TestFilter` conversion (core if AQ-89 is accepted); `Test Changed`; `Show tests` from MTP discovery; `Explain package X`. | 3 | Model and conversions yes; `Explain package` optional (extends AQ-27, AQ-29) | Accepted (AQ-69, D-067) |
| OP-10 | **"Chart this column".** The chart view (6.2, required for System Monitor) offered on any Table header: build time per project, test durations, folder size by extension. Bar and line only; no dashboard builder (D-048). | 3 | Yes | Accepted (AQ-69, D-067) |
| OP-11 | **Repository packs.** An optional `.xterminal\` folder at a repository root with a declarative pack (Vocabulary spellings, D-072; library templates, profiles, keybindings, layouts), loaded after a one-time "Trust this repository's pack?" prompt recorded per path and content hash; scripts in `.xterminal\commands` stay disabled until explicitly trusted and never run by the AI without approval. Team sharing rides on git, with no server (D-018, D-031). | 5 | Declarative pack yes; repository scripts only behind explicit trust | Accepted (AQ-69, D-067) |
| OP-12 | **More for the IDE door.** `xtp/1` capabilities `ui.approve` (approval requests to a connected client or a D-060 companion app; Modifies only, Destructive and Elevated stay with the local user), `editor.openLocation` (a connected IDE claims file:line opens through `IShellOpen`), `actions/list` and `actions/run` for item actions. | 5 | `openLocation` and `actions/*` yes; `ui.approve` with the restriction (extends AQ-33, AQ-58) | Accepted (AQ-69, D-067) |
| OP-13 | **Local examples for the model.** Store request → final canonical command pairs (`data\ai\examples.jsonl`, redacted) when an AI proposal is accepted or edited and run; retrieval adds the 2-3 best matches to the prompt; `Show assistant` (model state and learned examples) to review and delete; the same file seeds the eval set; a setting turns it off. | 4 | Yes, on by default, local only | Accepted (AQ-69, D-067) |
| OP-14 | **Developer loop.** `--data <path>` (dev builds default to `artifacts\devdata`, which doesn't change D-040's installed layout and gives a separate instance, 5.1); `--plugin <build output>` loads one plugin flagged as dev; a public `XTerminal.Extensibility.Testing` package with the command test host (fake `IFileQueries`, `IEffects` recorder, scripted process runner). | 2 (`--data`), 5 (the rest) | Yes; the testing package is a new public contract | Accepted (AQ-69, D-067) |
| OP-15 | **Structure from captured text, on request.** A `View #n As Json` block action on a `TextOutput` whose stdout is one JSON document or JSON lines: it parses into `TreeNode`/`PropertiesItem` items in a new block (an explicit conversion, 7.3), so `Last`, actions and the AI see items, with OP-01 filtering. `successExitCodes` grows into an `exitCodes` map with state and label (robocopy 1 = "Files copied", 8 = "Some copies failed"). An optional detector lets a CR-rewritten line ending in `NN%` drive the block's progress handle. No fixed-width "View As Table" (it misparses). Wrappers with machine formats stay the better route for npm and pip (7.8). | 2-3 | Yes | Accepted (D-069) |
| OP-16 | **Pre-fill from outside.** An optional `input` field on the instance channel's `open` message (`xTerminal.exe --here <path> --input "<line>"`) puts a line into the target Console's input and never runs it, so an IDE external tool or task can hand a command to xTerminal without the control API. | 2 | Yes | Accepted (D-069) |
| OP-17 | **Copy as tool command** (`Copy #n As ToolCommand`). A per-wrapper action that copies the equivalent CLI line for people who don't use xTerminal (`git commit -m "fix"`, `dotnet test --filter ...`), starting with commit, test filter and build. Each wrapper must produce a line that differs from what it actually runs (`commit -F tmp`). | 3 | Optional; low priority | Accepted (D-069) |
| OP-18 | **Restart.** A block action on a running block: the stop ladder (7.6), then the same BoundCommand in a new block, keeping the old block's scroll position. Under D-070 this is `Run #n` on a running block (AQ-99), and `Restart` is a spelling of `Run` (13.10). | 2 | Only if wanted beside Re-run | Accepted (D-069) |
| OP-19 | **Bring forward in Tiled mode.** An opt-in global hotkey that brings the Tiled window forward and focuses the last-focused Console's input. Off by default; registered only when set (the AQ-65 conflict handling applies). | 2 | Optional | Accepted (D-069) |
