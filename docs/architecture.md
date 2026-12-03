> **Draft for owner review.** Based on the active decisions in decisions.md (D-001..D-064;
> superseded entries and superseded clauses excluded). The panel list follows `panels.md`
> (Agreed rows).

# xTerminal architecture

**Status: Proposed.** Design only. This document merges three independent architecture proposals
(a lean engine-first proposal, a user-experience-first proposal and an extensibility-first
proposal) into one design. Where they disagreed, one option was chosen; the choices are listed in
the Design rationale.

**How to read it**

- Every design table has a **Status** column. It holds either **Decided (D-xxx)** or
  **Proposed - needs owner decision (AQ-nn)**. Each AQ is listed in section 13 with a
  recommendation.
- D-003, D-004, D-005, D-007, D-008, D-009 and D-033 are **Provisional** in `decisions.md`, and so
  are parts of others: D-010 (to be validated by a benchmark spike), D-015 (placement and v1 cut),
  D-040 (install location) and D-059 (Editor scope and placement). D-044, D-045, D-061, D-062 and
  D-064 are Accepted as principles with their details Proposed in `proposals/`. All are honoured
  here but could still move.
- Superseded decisions (D-001, D-002, D-027, D-034, D-035, D-036, D-037, D-043) are not relied on,
  nor is the "chat history per tab" clause of D-008 (superseded by D-058: one shared AI Chat).
  Partly stale decisions (D-013 grid renderer, D-017 bell, D-022 targets, D-024 profiles, D-026,
  the VT items of D-038) are used only for the parts D-044 leaves standing. Proposed rewordings are
  in section 11.3.
- **Accepted decisions that conflict with each other** are never settled here; they are raised as
  open questions (for example D-023 AI ghost text vs. D-063, AQ-71).
- Section 14 lists **opportunities**: ideas that fit the vision but no decision requires. None of
  the design depends on them (AQ-74).
- **No PTY, ConPTY, VT/ANSI emulation, character grid or hosted shell appears anywhere in this
  design, not even as a hidden fallback (D-044).** Captured programs get text normalisation only:
  every escape sequence is dropped, never interpreted.
- Research findings that were never run on Windows are treated as **spikes** (S-xx, section 12.2),
  not as facts. Each spike has a fallback.
- Code is signature sketches only. Names of commands (`Show Changes`, `Stage File`, ...) are
  illustrative until the verb list is approved (AQ-48).

---

## Design rationale

The base structure is the **engine-first proposal**: its module and assembly rules, its
`BoundCommand` as the single invocation object, its bind-time snapshot rules and its status-tagged
tables. Grafted onto it:

- from the **experience-first proposal**: the shared-mechanism spine (status stream, prompt service),
  the interpretation strip, panels as live views of commands, a visible runner-up instead of a
  chooser on every line, teaching-alias display modes, default-noun ownership, first run, and a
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
| Captured colour | **Strip all escapes**; no SGR stage designed | Optional SGR stage | D-044's firm rejection of VT interpretation; N-04 stays an owner question (AQ-21) |
| AI pre-approval of modifying commands | **Not offered** | User allowlist of Modifies commands | D-012 and D-038 allow only read-only commands without asking (AQ-31) |
| Extension layer timing | API used by built-ins from day one; third-party loading follows D-030's "later", scripts first among the later items | Moving layers 3 and 4 into the first version | D-030 is Accepted; changing its timing is the owner's call (AQ-34) |

---

## 1. Product summary

### 1.1 The vision in one paragraph

xTerminal is a fast, good-looking, dark Windows-first command environment for .NET developers
(D-003, D-044, D-054). In a **Console** (D-057) you type a short, self-descriptive command
(`Show Changes`, `Navigate Projects`, `Copy Folder src ToHere`), or the spelling your fingers
already know (`git status`), and xTerminal shows what it understood before it runs:
`git status → Show Changes` (D-045, D-049, D-053, D-064). C# code inside xTerminal runs the command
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
| **Command** | A named, typed operation implemented in C# (or by an out-of-process extension). It is described by an immutable, serializable **command descriptor**: stable id (`files.copy-folder`), verb, noun, parameters, safety, traits, reversibility, supported platforms, produced item types, summary, remarks and examples. |
| **Verb / noun** | The two words of a display name (`Copy` + `Folder`). The verb comes from an approved list (section 9.6); the noun names what is acted on. The noun is dropped when the verb alone is unambiguous: `Navigate Up` (D-053). |
| **Argument** | A value bound to a typed parameter: **positional** (`Copy Folder src`), **role-marked** (`To C:\out`, `From Clipboard`) or an **option word** (`Overwrite`, `Depth 3`). |
| **Value type** | The type of a parameter (`FolderPath`, `Branch`, `PackageId`, `Text`, ...). One object parses, completes, validates, formats, converts result items into values, and describes itself as a flat JSON schema. It is what makes completion, actions, `Last`/`Selection` and AI schemas work. |
| **Special word** | A value resolved from context at bind time: `Here`, `Last`, `Selection`, `Clipboard`, `Home`, `Desktop`, `Downloads`. |
| **BoundCommand** | The single invocation object: descriptor, typed argument values, resolved special words, canonical text, Here snapshot, invoker and origin. Typed text, palette entries, keybindings, actions, AI tool calls, RPC requests, undo, history re-run and library templates all produce one. |
| **Result** | Everything one run produces: a stream of result items, messages, progress and inline prompts, plus the block's final state (`BlockState`, section 5.2). |
| **Result item** | One typed, JSON-serializable record with a stable type id (`xt.files.entry`). Core kinds (text, message, error, progress, planned change, code, diff, image, link, properties, tree node, series point) live in the public API; modules add domain kinds (`FileEntry`, `GitChange`, `Commit`, `Diagnostic`, `TestResult`, `PackageInfo`). Its type selects its view and the actions it offers. |
| **`ErrorItem` vs `Diagnostic`** | `ErrorItem` = a command failed (or one item of it). `Diagnostic` = a located code issue from a build or compiler, shown in the **Problems** panel. |
| **Block** | The UI and storage unit of one run: input as typed, canonical form (with the alias arrow), Here, invoker, live progress, items, inline prompts, state, duration and actions. Blocks are numbered per Console (`#12`). |
| **Session** | The UI-free state behind one **Console**: a user-visible, renameable **name** (`app`, `Logs`), its own Here, navigation stack, environment overlay, block list, `Last` and history cursor. What D-038 and D-053 call a "tab" (AQ-14). |
| **Console** | The panel that shows one session: blocks, input editor, interpretation strip and running tray (D-057). A layout may hold none, one or several. |
| **Target Console** | The Console an invocation applies to when it does not come from typing in a Console: the last-focused Console (focus tracker, section 6.5), or the one a panel is pinned to (AQ-55 covers layouts with none). |
| **Here** | The session's current folder (D-053). Changed only by `Navigate` and its variants. A command sees the Here frozen into its BoundCommand. |
| **Alias** | A data row in a pack mapping a familiar spelling (`git status`, `cd ..`, `ls`), a shortcut (`gs`) or a synonym (`Remove File`) to **one** command line. Packs: built-in teaching packs, plugin packs and the user's **My Aliases**, each switchable; shown as `typed → Canonical` (D-049, D-064). |
| **Action** | A command offered on a result item or a block: because its subject parameter's value type can be bound from that item's type, because it is registered for it, or because its subject is a `BlockRef` (Re-run, Copy, Save to Library). Every action is a registry command (D-016, D-050). |
| **Effect** | A side effect performed through the effects service (copy, delete to Recycle Bin, write, move, run a changing process, elevated operation). Effects are what preview records, what undo journals and what tests fake. |
| **Attention** | Any moment the app needs the user: an approval, a confirmation, a choice, a text or secret prompt, captured stdin, an editor handoff. Every one raises `AttentionNeeded` and later `AttentionResolved` on the status stream (section 6.6). A **notification** is any status event marked user-visible; it is logged to the Notifications panel. A **pulse** is an optional visual of a notification, never a separate source. |
| **Conversation** | One thread in the shared **AI Chat** (D-058), kept by the app-level conversation store, with the Consoles it referenced. |
| **AppState** | The app-wide state (one per process): layout, panels, sessions, conversations. *Session restore* (D-024) restores the layout, its panels and each Console's session. |
| **Workspace** | Not introduced. Named layouts (D-055) and session restore cover what D-024 profiles did (AQ-41). |
| **Module** | A unit of features (commands, value types, item types, aliases, settings sections, program profiles and optionally panels, views and status items) registered through `IModule`. Built-ins are modules on the public API (D-032). A module is an interface boundary; it is an assembly only when section 2.1 says so. |
| **Plugin** | A third-party in-process module loaded from `data\plugins\<id>` into its own `AssemblyLoadContext` (D-032). |
| **Script command** | A `.cs` file in `data\commands` holding command classes written against the same API, compiled by xTerminal into a collectible load context (D-047). AI-written commands are script commands (D-050). |
| **Wrapper** | A module whose commands drive an external tool through a library, an API or a documented machine format, and return domain items (D-046). Each wrapper is its own module. |
| **Panel** | Any surface (D-055), per `panels.md`: Console, AI Chat, Command Index, Files, Git, .NET Project, Problems, Test Results, Notifications, Settings, Editor, Diff, Activity, System Monitor, System Info, Docs. Most panels are **live views**: a read-only command re-run on triggers. Panels tile in one window or float as HUD windows. |
| **Invoker and provenance** | Invoker: who started a BoundCommand (User, Palette, Keybinding, Action, Undo, Rerun, LiveView, AI, RPC client, MCP client, Extension, Script). Provenance: where the command came from (Core, BuiltIn, Plugin, Script, AiScript, Extension). The approval policy uses both. |

### 1.3 What it feels like

| You do | xTerminal does | Mechanism |
| --- | --- | --- |
| Type `git st` | Completion offers `git status → Show Changes`. The interpretation strip reads *Show Changes in C:\src\app (read-only)*. | Registry, alias table, parser |
| Press Enter | A block `git status → Show Changes` streams a file list with git badges. | Runner, item views |
| Right-click `Program.cs` (or Ctrl+.) | Open, Compare with Last Commit, Stage File, Discard Changes (red, destructive), Copy Path, Explain Changes. | Applicability |
| Choose **Discard Changes** | A new block `Discard Changes src\Program.cs` shows the preview diff and asks inline. | Effects, prompt service |
| Type `? delete the bin folders` | The `?` prefix asks the assistant (D-063). It puts `Delete Folders "**\bin" Preview` into the input for you to edit or run. Without the `?`, the strip says no command matches, lists the nearest commands and mentions `?`. | Parser, AI harness, parser |
| Start `Build Project`, keep typing | The build streams progress in its block; new commands open new blocks. | Parallel runner |
| Build fails while another panel has focus | Red pulse on the Console's edge (and window edge if unfocused); `Diagnostic` items are clickable. | Status stream, pulse |
| Open the Problems panel | It shows diagnostics from all builds, grouped by build, and refreshes after each build. | Live view |
| Check what's running in HUD mode | The Activity panel lists every running and recent command across Consoles, with Stop and "go to block". | Activity feed |
| Type `Undo` | The block says what will be reversed ("Restore 3 files from the Recycle Bin") before doing it. | Undo journal |

### 1.4 The spine: shared mechanisms

Status: Proposed - needs owner decision (AQ-01); the split into small mechanisms follows D-048.

Every feature in this document combines these. Each sits behind one small interface (D-048).

| Code | Mechanism | Interface | Used by |
| --- | --- | --- | --- |
| **M1** | Registry: command, value-type, item-type and settings descriptors, plus aliases | `ICommandRegistry` | Parser, completion, palette, menus, keybindings, actions, help, AI, MCP, RPC, library, settings panel |
| **M2** | Language: text to ranked candidates to `BoundCommand` | `ICommandLanguage` | Input editor, palette, keybindings, library, AI, RPC |
| **M3** | Runner and safety policy: approve, preview, run, stream, journal | `ICommandRunner`, `ISafetyPolicy` | Every invocation, whatever its source |
| **M4** | Value types and item types (applicability) | `IValueType<T>`, `IItemTypeCatalog`, `IActionResolver` | Binding, completion, actions, `Last`/`Selection`, views, AI context, RPC serialization |
| **M5** | Effects service: preview, undo, elevation, test fakes | `IEffects` | File and tool commands, undo, AI approval |
| **M6** | Sessions and blocks (UI-free, observable), plus the activity feed projected from them | `ISession`, `IBlock`, `IActivityFeed` | Consoles, live views, Activity panel, restore, AI context, RPC |
| **M7** | Status stream, including attention events | `IObservable<StatusEvent>` | Edge pulse, Notifications panel, status bar, tray and taskbar signals, accessibility announcer, RPC events |
| **M8** | Prompt service (inline questions in a block) and focus arbitration | `IUserInteraction` | Confirmations, captured stdin, askpass/editor bridge, AI approval |
| **M9** | Process host, program profiles and the base environment | `IProcessRunner`, `IEnvironmentSource` | Wrappers, `Run`, separate-window hand-off, elevated runs |
| **M10** | Module API and data packs | `IModule`, pack loader | Built-ins, plugins, scripts, themes, aliases, profiles, library |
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
Status: Proposed - needs owner decision (AQ-01).

### 2.2 Assemblies

Status of every row: Proposed - needs owner decision (AQ-01), except where the Status column names a
decision for part of it.

| Assembly | Kind | Boundary | Contents | Status |
| --- | --- | --- | --- | --- |
| `XTerminal.Extensibility` | **Public plugin API**, UI-free | P, U | Attributes, `ICommand`, `Command<TItem>`, `CommandContext`, `IResultWriter`, core item records, `IValueType<T>`, completion contracts, `IEffects`, `IUndoAction`, `IProcessRunner`, `IUserInteraction`, `IModule`, settings-section contracts, the `IAssistant` facade, the public platform seams modules consume (2.5). Depends only on the BCL and `Microsoft.Extensions.*.Abstractions`. | Decided (D-032: separate API package); name Proposed (AQ-02) |
| `XTerminal.Extensibility.UI` | **Public plugin API**, Avalonia | P | `IPanel`, `IResultView`, `IStatusItem`, `IItemTransfer`, theme-token access. Only plugins that draw UI reference it. | Proposed (AQ-02) |
| `XTerminal.Protocol` | **Public wire contract** | P, U | JSON-RPC DTOs and JSON Schema for `xtp/1`. No dependency on the rest of xTerminal, so an IDE or any .NET client can use it alone. | Decided (D-030: versioned protocol); name Proposed (AQ-02) |
| `XTerminal.Core` | Internal, **embeddable core**, OS-neutral | U | Language (tokenizer, candidates, binder, alias matcher, completion orchestration, token classes), registry, runner, safety policy, effects service, undo journal, sessions, blocks and activity feed, status stream, prompt service, history, settings and settings registry, change feed, pack loader, module and plugin host, panel layout **model** (no controls), the OS-neutral process layer (contracts, output text pipeline, program profiles, environment composition), `CommandHost` builder. | Decided (D-007, D-060: UI-free, OS-neutral core); split Proposed (AQ-01) |
| `XTerminal.Platform.Windows` | Internal, `net11.0-windows` | U, T | The Windows implementations of the seams in 2.5: process launcher (`CreateNoWindow`, job objects, ctrl-signal), environment source, Recycle Bin, `CopyFile2`, known folders, shell open, clipboard, file-error explainer, elevation launcher, PDH, DXGI and WMI sources, tray icon, global hotkey, window placement. The only place with Win32 P/Invoke. | Decided (D-003, D-060: OS services behind interfaces) |
| `XTerminal.Scripting` | Internal, lazy | L | Roslyn compilation, banned-API check, compile cache, collectible load contexts | Proposed (AQ-35) |
| `XTerminal.Ai` | Internal, UI-free | U, D | The one AI harness (D-062): orchestrator, context builder, command shortlist, the five tools, approval bridge, request queue, conversation store, model manager, MCP client | Decided (D-010, D-062: one harness); assembly Proposed (AQ-01) |
| `XTerminal.Ai.LlamaSharp` | Internal backend, lazy | L | LLamaSharp `IChatClient` backend and llama.cpp native payloads. Never loaded when AI is off (D-004). | Decided (D-010) |
| `XTerminal.Rpc` | Internal, UI-free | U, D | `xtp/1` server and client: out-of-process extensions, IDE control API, MCP server adapter, permission manager | Decided (D-007, D-030: one protocol for both); library and wire shape Proposed (AQ-58) |
| `XTerminal.Modules` | Built-in modules, UI-free | U | Namespaces, one `IModule` each: Core commands (`Navigate`, `Set Environment`, `Undo`, `Help`, `Run`, history, library and alias commands, `Set Setting`, diagnostics), Files, Git, DotNet, NuGet, Editor (document model and `IEditorService`), System (`Show System Info`, `Show Resource Usage`), Assistant commands, Docs (index and `Help`). References only `Extensibility`. | Decided (D-032, D-046: built-ins are modules on the plugin API, each wrapper its own module) |
| `XTerminal.Modules.UI` | Built-in module UI | n/a | Panels and views of the modules above: Files, Git, .NET Project, Problems, Test Results, Editor, Diff, System Monitor, System Info, AI Chat, Docs, Command Index; status items. References only `Extensibility.UI` and `Extensibility`. | Decided (D-032: AI chat and other built-in panels on the plugin API) |
| `XTerminal.UI` | Host infrastructure, Avalonia 12 | n/a | Panel hosts (Tiled, HUD), Console (block list, input editor, strip, running tray), palette, Settings panel host, Notifications and Activity panels, status bar, pulse overlay, themes, built-in core item views. These are the explicit exceptions to rule 1 in 2.3. | Decided (D-013, D-055) |
| `XTerminal.App` (`xTerminal.exe`) | Executable | composition root | Startup, single instance (5.1), DI wiring, plugin, script and extension discovery, crash recovery (10.9) | Proposed (AQ-19) |
| `XTerminal.MSBuild.Logger.dll` | Loaded by the user's MSBuild | T | Custom `-logger:` forwarding build events as JSON lines over a pipe. References nothing of ours. | Proposed (AQ-29); spike S-07 |
| `xterminal-askpass.exe`, `xterminal-bridge.exe` | Helper exes, NativeAOT, one project published twice | X, T | Askpass prints the user's answer to a prompt (git, ssh). Bridge modes: `edit` (git editor), `ctrl-signal`, `hold`, `mcp`. They share a source-linked message file with the app, not an assembly. | Proposed (AQ-24) |
| `xterminal-elevated.exe` | Elevated helper, NativeAOT | X, T | Fixed catalog of privileged operations (D-052) | Decided (D-052); catalog Proposed (AQ-25) |

NativeAOT for sub-components is allowed by D-005.

### 2.3 Dependency direction

Status: Proposed - needs owner decision (AQ-01).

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
   host, Activity, Notifications).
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
| Headless in-process (IDE, tests) | `Extensibility`, `Core`, `Platform.Windows`, `Modules`; optionally `Ai`, `Scripting`. A combined work under GPL-3.0 (D-011, D-028). The embedding API is marked unstable. | Proposed - needs owner decision (AQ-34) |
| In-process with UI | The above plus the Console control from `XTerminal.UI` | Proposed - needs owner decision (AQ-34) |

```csharp
var host = CommandHost.CreateBuilder()
    .UseDataFolder(dataPath)
    .UsePlatform(WindowsPlatform.Create())            // or fakes in tests
    .AddModule<CoreModule>().AddModule<FilesModule>().AddModule<GitModule>()
    .Build();

ISession session = host.Sessions.Create(name: "app", here: @"C:\src\app");
IBlock block = session.Submit("Show Changes", Invoker.User);   // same path the UI and RPC use
await foreach (BlockEvent e in block.Events) { /* ItemsAppended, Progress, StateChanged ... */ }
```

### 2.5 Platform seams (D-003, D-060)

Interfaces live in `Extensibility` (when modules consume them) or `Core`; implementations live in
`Platform.Windows`. Each has a Windows implementation first. A platform that lacks a seam reports
it through `IPlatformCapabilities`, and the registry hides commands that need it (3.4).
Status: Decided (D-003, D-060: OS services behind interfaces); the seam list is Proposed - needs
owner decision (AQ-01).

| Seam | Windows (first) | Later platforms |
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
| `IWindowEffects` | Mica → Acrylic → tint → opaque (D-014) | Per-OS fallback |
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
    C["Packs: aliases, library templates,<br/>keybindings"] -->|"map to existing descriptors"| D
    D --> R["Registry (M1, D-016)"]
    R --> P["Parser, completion, highlighting"]
    R --> H["Palette, menus, keybindings, Help, Docs (D-061)"]
    R --> X["Runner, safety, preview, undo"]
    R --> AIx["AI shortlist and tool schemas"]
    R --> RPC["RPC registry/query, MCP"]
```

| Choice | Design | Status |
| --- | --- | --- |
| Definition | A sealed class per command. Typed properties are parameters; attributes carry the metadata. | Proposed - needs owner decision (AQ-03) |
| Descriptor production | Reflection at load in v1, measured from the first slice. A descriptor cache or a source generator is added only if startup measurements need it; either emits the same descriptors, so nothing downstream changes. | Proposed - needs owner decision (AQ-03) |
| Everything downstream | Sees only descriptors, never reflection | Proposed - needs owner decision (AQ-03) |
| Stable ids | `files.copy-folder`. Display names may change; an old name becomes a synonym alias, so history, keybindings and library entries keep working. | Proposed - needs owner decision (AQ-03) |
| Task-centric dispatch (D-049) | A task command (`Build Project`, `Run Tests`, `Add Package`) is defined once and delegates to **providers** chosen by what is in Here (`IBuildProvider.CanHandle`). The .NET module provides the dotnet provider; others can follow without a new name. If more than one provider applies, the user picks; never a silent choice. | Decided (D-049); mechanism Proposed - needs owner decision (AQ-03) |

### 3.2 Defining a command

Status: Proposed - needs owner decision (AQ-03); names follow D-045 and D-049.

```csharp
[Command("Copy", "Folder", Summary = "Copies a folder and everything in it.",
         Safety = Safety.Modifies, Reversible = Reversible.WhenJournaled, Category = "Files")]
[Produces(typeof(FileEntry))]
public sealed class CopyFolder : ICommand
{
    [Argument(0, Summary = "Folder to copy")]                 public required FolderPath Source { get; init; }
    [Role(Role.Goal, Summary = "Where to put the copy")]      public FolderPath Destination { get; init; } = FolderPath.Here;
    [Option(Summary = "Replace files that already exist")]    public bool Overwrite { get; init; }

    public async ValueTask RunAsync(CommandContext ctx, CancellationToken ct)
    {
        await foreach (var file in ctx.Files.EnumerateAsync(Source, ct))
        {
            FileEntry copy = await ctx.Effects.CopyFileAsync(file, Destination, Overwrite, ct); // previewed + journaled
            ctx.Progress.Advance(file.Length);
            ctx.Out.Write(copy);
        }
    }
}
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
| Kinds | `[Argument(position)]` positional; `[Role(Role.Goal)]` role-marked (role words in section 4.1); `[Option]` option word (bool = flag, other types = word followed by value). Names are whole PascalCase words (D-045). | Proposed - needs owner decision (AQ-07) |
| Subject | The parameter that actions, `Last` and `Selection` bind to: argument 0 unless `[Subject]` marks another. | Proposed - needs owner decision (AQ-03) |
| Required and defaults | C# `required`. Defaults may be special values (`FolderPath.Here`). A missing required argument is never guessed silently (section 4.4). | Proposed - needs owner decision (AQ-08) |
| Collections | `IReadOnlyList<FilePath>` accepts several values, `Last` or `Selection`. | Proposed - needs owner decision (AQ-11) |
| Built-in value types | `Text`, `Secret`, `Number`, `Size` (`10 MB`), `Duration` (`2 days`), `Date`, `Bool`, `Choice<TEnum>`, `FilePath`, `FolderPath`, `FileOrFolder`, `PathPattern`, `Url`, `CommandRef`. Modules add `Branch`, `Commit`, `Remote`, `Stash`, `ProjectPath`, `PackageId`, `PackageVersion`, `TargetFramework`, `TestFilter`. | Proposed - needs owner decision (AQ-03) |
| Validation | Synchronous `Parse` while typing; async checks (path exists, branch exists) run during the strip update and again before running. `[MustExist]`, `[MustNotExist]`, range attributes, and `IValidatableCommand` for cross-parameter rules. | Proposed - needs owner decision (AQ-03) |
| Sensitive values | The `Secret` value type, or `[Sensitive]` on any parameter: redacted in history, logs, session restore and AI context (section 10.4). | Proposed - needs owner decision (AQ-50) |
| Culture | Canonical text, `Format` and `Parse` are **culture-invariant** (`1.5 MB`, ISO dates), because canonical text is stored in history, the library, the journal and AI output and must parse on any machine. The strip and views show the user's culture (`1,5 MB` on de-DE); JSON, RPC and AI context use invariant forms. | Proposed - needs owner decision (AQ-67) |
| Expansion in path values | `FilePath`, `FolderPath` and `PathPattern` could expand `%VAR%` and a leading `~` while binding, always showing the expanded value in the strip. Not designed in until AQ-63 decides it; today expansion happens only inside `Run` arguments (4.1). | Proposed - needs owner decision (AQ-63) |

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

`Format` matters because actions, the AI, the library and history all **write command lines**.
Every value round-trips to text, so every invocation can be shown, stored and edited as text.

### 3.4 Command metadata: safety, platforms, docs

| Field | Values | Effect | Status |
| --- | --- | --- | --- |
| `Safety` | `ReadOnly`, `Modifies`, `Destructive` | Drives AI approval (D-012, D-038) and user confirmation (section 3.8). `Destructive` = irreversible loss or external effect (permanent delete, force push, discard uncommitted changes). | Decided (D-012, D-044); values Proposed - needs owner decision (AQ-03) |
| `Traits` | `ExternalProcess`, `Network`, `Elevated`, `LongRunning`, `SessionState` | `Elevated` always needs approval for the AI (D-052). `SessionState` commands run on the session's serial queue (section 5.3). | Decided (D-052) for Elevated; rest Proposed - needs owner decision (AQ-15) |
| Safety classifier | `ISafetyClassifier.Classify(bound) → Safety` | Refines safety from arguments (`Push Changes Force` is Destructive; a delete whose target has no Recycle Bin is Destructive, 3.6). It may only **raise** the static level. For `Run <program>`, the program profile's patterns act as the classifier (section 7.4). | Proposed - needs owner decision (AQ-06) |
| Provenance | Core, BuiltIn, Plugin, Script, AiScript, Extension | Set by the loader, never by the command. A floor in the AI policy (section 8.4). | Proposed - needs owner decision (AQ-32) |
| `Reversible` | `Always`, `WhenJournaled`, `Never` | Whether the block offers Undo (section 3.6) | Decided (D-050) |
| `[Produces(typeof(T))]` | item types | Action discovery, view pre-selection before the first item, AI descriptions, help | Decided (D-050) |
| `Platforms` | `[SupportedOn(...)]`; default = the module's platforms (default: all) | The registry filters at registration against `IPlatformCapabilities`, so palette, completion, Command Index, Docs, the AI shortlist and RPC `registry/query` all agree. Commands with `Traits.ExternalProcess` or `Traits.Elevated` are automatically limited to platforms that have `IProcessLauncher` or `IElevation`. RPC `registry/query` lists hidden commands with the reason. | Decided (D-060: commands declare platforms); field Proposed - needs owner decision (AQ-03) |
| `Summary`, parameter summaries, `Remarks`, `[Example(text, description)]` | strings | Help, Docs panel, F1, Command Index, completion, `get_help` and `search_docs`. Every example must parse and bind (registry validation, 10.7). Mandatory for every command, AI-written ones included. | Decided (D-061: doc metadata mandatory); fields Proposed - needs owner decision (AQ-03) |
| `EnabledWhen`, `Category`, `Keybinding` | predicate, strings | Palette, menu and keybinding enablement and grouping | Decided (D-016) |
| `AiVisible` | default true | Hides UI toggles from the AI | Proposed - needs owner decision (AQ-30) |
| `Typable` | default true | `false` hides a command from the parser, completion and palette while keeping it in the registry for policy, history and Activity (used for MCP tools, 8.7) | Proposed - needs owner decision (AQ-33) |
| `Presentation` | `Block` (default), `Silent` | UI-only commands (`New Console`, `Open Panel Git`, `Switch Layout`) don't create blocks | Proposed - needs owner decision (AQ-17) |

### 3.5 Preview: the effects service (D-050)

`Preview` is a reserved option word on every command whose effective safety is not `ReadOnly`
(`Delete Files Last Preview`). Every such command has a preview at one of three fidelity levels;
there is no "no preview" case. Status: Decided (D-050: preview exists); mechanism Proposed - needs
owner decision (AQ-05).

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
| Delete (Recycle Bin, the default) | Restore from the Recycle Bin (spike S-11). Only when `IRecycleBin.CanRecycle` holds at bind and preview time (below). | Decided (D-050); precondition Proposed - needs owner decision (AQ-05) |
| Delete permanently | None; the command is `Destructive` | Proposed - needs owner decision (AQ-05) |
| Copy | Delete the created copies to the Recycle Bin, if unchanged (hash; metadata for cloud placeholders) | Proposed - needs owner decision (AQ-05) |
| Move, Rename | Move back, if the target is unchanged | Proposed - needs owner decision (AQ-05) |
| Overwrite file | Restore the saved old content from `data\undo\blobs` (size-capped; above the cap, or for a cloud placeholder, the effect is marked irreversible and the preview says so) | Proposed - needs owner decision (AQ-05) |
| Tool edits a known file (`Add Package` edits the `.csproj`) | Restore the snapshot, only if the file still has the post-command hash | Proposed - needs owner decision (AQ-05) |
| `Save Changes` (git commit) | Custom: `git reset --soft <parent>`, only if HEAD is still the new commit | Proposed - needs owner decision (AQ-28) |
| `Stage File`, `Switch Branch`, `Add Package` | `Unstage File`; switch back (tree clean); `Remove Package` | Proposed - needs owner decision (AQ-28) |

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
already runs as the same user (UAC isn't one either). How to treat the unsigned helper in a
user-writable folder, and whether a helper should live for one command or for an idle period, are
open (AQ-56). Status: Decided (D-052); catalog Proposed - needs owner decision (AQ-25).

### 3.8 Approval and confirmation per invoker

The AI column is Decided (D-012, D-038, D-050, D-052); the rest is Proposed - needs owner decision
(AQ-06). Every "approve" and "confirm" shows the preview first, at the best fidelity available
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
  `Show as Panel` is disabled for anything else (6.5).
- **`Clipboard` for non-user invokers:** a command bound with the `Clipboard` special word by any
  invoker other than the user needs approval, and the value is redacted in AI context (D-038's
  prompt-gated clipboard reads, applied to xTerminal's own word).
- **Session-state commands** (`Navigate`, `Set Environment`) from a non-user invoker change the
  Here the user's next line binds to. Until AQ-57 decides, they need approval and the strip
  announces the change.
- A setting can make the user confirm every `Modifies` command too.
- Every "always allow" or "trust" choice is written to one policy store (8.4).

### 3.9 Cancellation, progress, errors inside a command

| Concern | Design | Status |
| --- | --- | --- |
| Cancellation | `ct` fires on Stop, Ctrl+C (section 5.5), closing the Console, app exit, or RPC `$/cancelRequest`. Commands pass it to I/O and process calls. Partial items are kept. | Proposed - needs owner decision (AQ-04) |
| Progress | `ctx.Progress.Begin(label, total?)` returns a handle; several handles make several lanes (one per project in a solution build). Updates are coalesced to the frame rate. Also drives taskbar progress. | Proposed - needs owner decision (AQ-04) |
| Expected failures | `throw new CommandException(message, code, hint, suggestions)` → `ErrorItem`, state Failed. Suggestions are commands, shown as actions. Every error code links to its Docs page (D-061). | Proposed - needs owner decision (AQ-04) |
| Common file failures | The effects service and the Files module pass I/O exceptions through `IFileErrorExplainer` (2.5), so every file command explains them the same way: a sharing violation names the locking processes (Restart Manager) with "Stop Process *name*" (Modifies, confirm) and "Retry" actions; read-only attribute → "Clear ReadOnly and retry"; access denied → "Run elevated" only if the command has an Elevated path; reserved names (`CON`, `aux`), trailing dots and too-long paths get a plain explanation. | Proposed - needs owner decision (AQ-04) |
| Per-item failures | Write `ErrorItem`s and continue; final status CompletedWithWarnings or Failed with a count ("3 of 120 files failed"). | Proposed - needs owner decision (AQ-04) |
| Inline prompts | `ctx.User.ConfirmAsync`, `AskAsync(prompt, secret: true)`, `ChooseAsync`, `EditTextAsync` (short text inline; long text opens the Editor through `IEditorService`, 7.7). Secret answers are never stored anywhere. Focus rules in 6.1. | Proposed - needs owner decision (AQ-04) |

### 3.10 Result items, views and actions

**Core item kinds** (in `Extensibility`). Every item serializes to JSON and gives `ToText()` for
copy, AI and RPC.

| Item | Purpose | Default view | Status |
| --- | --- | --- | --- |
| `TextOutput(Lines, Stream, LinkSpans)` | Captured program text and plain text | Text (monospace, line-virtualized) | Proposed - needs owner decision (AQ-04) |
| `MessageItem(Severity, Text)` | Info, success, warning lines | Message line | Proposed - needs owner decision (AQ-04) |
| `ErrorItem(Message, Code?, Location?, Hint?, Suggestions, Details?)` | Structured errors | Error card | Proposed - needs owner decision (AQ-04) |
| Progress (handles) | Determinate or indeterminate | Bar in the header | Decided (D-044) |
| `PlannedChange(Kind, Target, Detail?)` | Preview, approval, undo descriptions | Plan list with inline diffs | Decided (D-050) |
| `CodeItem(Text, Language)`, `DiffDocument` | Highlighted code and diffs | Code, diff (side-by-side or unified) | Decided (D-020) |
| `ImageResult(Bytes, MediaType)` | Images and GIFs (R-013) | Image | Decided (D-021, D-044) |
| `LinkItem(Target, Text)` | URLs, files, locations | Link (Ctrl+click, D-038) | Decided (D-038, D-044) |
| `PropertiesItem(pairs)`, `TreeNode(Key, ParentKey?, Value)` | Key/value; streaming trees | Property card; tree | Proposed - needs owner decision (AQ-04) |
| `SeriesPoint(Series, Time, Value)` | Streaming numeric samples (CPU, memory, network) | Chart (line) | Decided (D-059: System Monitor graphs); shape Proposed - needs owner decision (AQ-04) |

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
   `GitChange` and the location of a `Diagnostic`);
2. plus commands with `[ActionFor(typeof(T))]`, which can also set the default action and a key.

Ranking: explicit default first, then use frequency, then safety (read-only first; destructive last
and red). Running an action builds a BoundCommand with the subject bound:

- complete → it runs as a new compact block, under the policy in section 3.8;
- incomplete → the input editor is filled with its canonical text, caret on the first missing
  argument;
- Alt+Enter on any action puts it in the input editor instead of running it.

Multi-selection offers only commands whose subject is a collection.

**Block actions are commands too.** Footer actions take a `BlockRef` value (`#12` in the
Console it belongs to) as their subject: `Rerun Block #12`, `Copy Block #12 As Json`,
`Save Block #12 To Library`, `Explain Block #12`, `Undo Block #12`. Hunk staging is `Stage Hunk`
over a `DiffHunk` item; the Plan view's "Run it" is `Rerun Block #12` without `Preview`; the
approval card's Approve, Edit and Deny are commands over the pending block. UI-only ones are
`Presentation = Silent`. So "action" has one definition, and every action is reachable from the
palette, keybindings, the AI and RPC (D-016, `panels.md` contract).

Status: Decided (D-050, D-016); visible blocks and `BlockRef` Proposed - needs owner decision
(AQ-17).

### 3.11 One model for every source

| Source | Produces descriptors by | Runs | Provenance | Status |
| --- | --- | --- | --- | --- |
| Core and UI commands (`Navigate`, `Undo`, `Help`, `New Console`, `Open Panel`) | Attributes | In-process (UI commands only when a UI exists) | Core | Decided (D-016) |
| Built-in modules (Files, Git, DotNet, library) | Attributes | In-process, default load context | BuiltIn | Decided (D-032) |
| Native wrappers | Attributes (they are modules or plugins) | In-process code driving a tool through `IProcessRunner` | BuiltIn / Plugin | Decided (D-046) |
| Plugins | Attributes | In-process, one load context each | Plugin | Decided (D-032) |
| Script commands | Attributes, after xTerminal compiles the file | In-process, collectible load context | Script / AiScript | Decided (D-047); mechanism Proposed - needs owner decision (AQ-35) |
| Out-of-process extensions | JSON in `registry/registerCommands` | Extension process; items come back as JSON | Extension | Decided (D-030) |
| Aliases, library templates, keybindings | Data mapping to existing descriptors | n/a | Same as the target | Decided (D-018, D-049) |
| MCP tools | Discovered from configured servers; registered as descriptors `mcp.<server>.<tool>` with `Typable = false` | Through the normal runner, policy, history and Activity; offered to the AI only (their names don't follow D-045) | Extension | Proposed - needs owner decision (AQ-33) |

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
candidate ranking, aliases and the AI absorb the fuzziness. Nothing runs on a guess.

### 4.1 Grammar (EBNF sketch)

```ebnf
line          = ai_request | invocation | unparsed ;       (* one command per line, D-047 *)
ai_request    = "?" , { any } ;                            (* the only AI trigger, D-063 *)
invocation    = head , { argument } ;
head          = verb , [ noun ] ;                          (* noun omitted for the verb's default noun, D-053 *)
argument      = role_word , value                          (* To C:\Backups   From Clipboard *)
              | fused_role                                 (* ToHere  FromClipboard  IntoDesktop *)
              | option_word , [ value ]                    (* Overwrite   Depth 3   Version 4.0.1 *)
              | value ;                                    (* positional *)
value         = special_word | quoted | path_like | number , [ unit ] | pattern | word ;
role_word     = "To" | "Into" | "From" | "In" | "At" | "With" | "Using" | "As" ;
special_word  = "Here" | "Last" | "Selection" | "Clipboard" | "Home" | "Desktop" | "Downloads" ;
fused_role    = role_word , special_word ;                 (* written without a space *)
quoted        = '"' , { any - '"' | '""' } , '"' ;         (* may span lines; "" is a literal quote *)
path_like     = token containing \ / : or starting with . or ~ ;
pattern       = token containing * or ? ;                  (* only for PathPattern parameters *)
program_form  = "Run" , [ "Program" ] , program , raw_tail , [ "InSeparateWindow" ] ;
raw_tail      = the rest of the line as raw text, split by CommandLineToArgvW rules ;
unparsed      = anything with no runnable candidate → chooser from the search index ;
```

| Rule | Detail | Status |
| --- | --- | --- |
| Case | Words match case-insensitively. Canonical casing is shown in the strip, block and history. | Proposed - needs owner decision (AQ-07) |
| Nouns | Declared singular; the plural is accepted (`File`/`Files`). | Proposed - needs owner decision (AQ-07) |
| Role words | A closed, language-level set following Ubiquity's semantic roles: goal (`To`, `Into`), source (`From`), position (`In`, `At`), instrument (`With`, `Using`), alias/format (`As`). Command authors pick roles; they never invent marker words (AppleScript's terminology lesson). Role words can't be option names. | Proposed - needs owner decision (AQ-07) |
| Fused roles | A token that is exactly role word + special word is split: `ToHere` = `To Here`. Only the fixed special-word list fuses, so `Tomato` never splits. Displayed fused, as in the owner's `Copy Folder ToHere`. | Proposed - needs owner decision (AQ-07) |
| Option words | Bare whole words (`Overwrite`, `IncludeHidden`, `Permanently`). Valued options take the next value: `Depth 3`. No dashes, no single letters (D-045). | Decided (D-045); valued form Proposed - needs owner decision (AQ-07) |
| Quoting | Double quotes only; `""` inside is a literal quote. No backslash escapes, so Windows paths stay literal. **A quoted token is always a literal value**, never a keyword. | Proposed - needs owner decision (AQ-07) |
| Keyword beats value | A bare word matching a keyword of the candidate's frame (option, role, command word such as `Up`) is that keyword. To pass it as a value, quote it or give a path form: `Navigate "Up"`, `Navigate .\Up`. | Proposed - needs owner decision (AQ-07) |
| Globbing, variables | No implicit globbing: `*.cs` is a `PathPattern` only for parameters that accept patterns. No environment-variable expansion except inside `Run` arguments; expansion in path values is open (AQ-63). Special words cover the common cases. | Proposed - needs owner decision (AQ-07) |
| `Run` arguments | Everything after the program token is raw text, split with the Windows argv rules (`CommandLineToArgvW`) into `ArgumentList`, because that is how the target program reads it, so pasted `git commit -m "fix \"x\""` and `dotnet test --filter "Name~A\|B"` behave as they do elsewhere. The strip shows the resulting argv as one chip per argument before anything runs. Single quotes are not quotes on Windows; when the tail contains them, the strip warns. | Proposed - needs owner decision (AQ-07) |
| Sequencing, pipes | None. No `;`, `&&` or `\|`; `\|` stays reserved (D-047, N-07). | Decided (D-047); pipes Proposed - needs owner decision (AQ-11) |
| Abbreviations | Prefixes and fuzzy matches feed completion only. Running needs whole words or an alias. | Proposed - needs owner decision (AQ-08) |

**Special words** (resolved at bind time, section 5.3):

| Word | Meaning |
| --- | --- |
| `Here` | The session's current folder |
| `Last` | The items of the most recent block in this session whose state counts as **completed** (5.2) and that produced items. Live-view refreshes never count. Bound to that block's id, so later blocks can't change it. The strip names it: "Last = #12, 34 files". |
| `Selection` | The selected items in the last-focused result view: a block in this Console or a live panel (Files, Git) bound to it |
| `Clipboard` | Typed items if the clipboard holds xTerminal's private format (6.1), else its file list, else its text. Approval needed for non-user invokers (3.8). |
| `Home`, `Desktop`, `Downloads` | Known folders via `IKnownFolders` |

### 4.2 Binding order within one candidate

Status: Proposed - needs owner decision (AQ-07).

1. Role-marked values fill the parameter with that role.
2. Option words fill options.
3. Remaining values fill positional arguments in order, by type.
4. Defaults apply (`Destination = Here`).
5. Special words are resolved by the target parameter's value type.
6. Validation runs; diagnostics attach to token spans.

**Missing required argument:** nothing is guessed.
- The strip shows a placeholder chip: `Copy Folder ‹Source› To Here`.
- If the last-focused result view has a compatible selection, the strip shows `Source = Selection (D:\x)` as a
  **visible** proposed binding, which Enter accepts.
- Otherwise Enter opens completion for that argument.

### 4.3 Resolution: sources, precedence and the Enter rule

```mermaid
flowchart LR
    T["Text + caret + ParseContext<br/>(session, registry snapshot)"] --> Q{"Starts with ?"}
    Q -->|yes| AIQ["AI harness: fuzzy command (D-063)<br/>fills the input, never runs"]
    Q -->|no| L["Tokenizer<br/>(quotes, fused words, paths)"]
    L --> S1["1. Commands (verb + noun,<br/>or default noun)"]
    L --> S2["2. My Aliases"]
    L --> S3["3. Plugin, then built-in alias packs"]
    L --> S4["4. Existing path<br/>(item default action)"]
    L --> S5["5. Program on PATH<br/>(Run program)"]
    L --> S6["6. Fuzzy matches and<br/>index search"]
    S1 & S2 & S3 & S4 & S5 & S6 --> B["Bind each candidate"]
    B --> R["Rank: source precedence,<br/>then score within a source"]
    R --> STRIP["Interpretation strip:<br/>top candidate + runner-up"]
    R --> D{"Top candidate runnable,<br/>unique in its source,<br/>not fuzzy, no collision?"}
    D -->|yes| RUN["Enter runs it"]
    D -->|no| CH["Enter opens the chooser"]
```

```csharp
public interface ICommandLanguage
{
    ParseResult Parse(string text, ParseContext ctx);                        // synchronous, < 2 ms
    BindResult Bind(ParseCandidate candidate, ParseContext ctx);            // → BoundCommand or diagnostics
    ValueTask<CompletionList> CompleteAsync(string text, int caret, ParseContext ctx, CancellationToken ct);
    string ToCanonicalText(BoundCommand cmd);                               // round-trips through Parse
}
```

| Rule | Detail | Status |
| --- | --- | --- |
| Source precedence | Commands (core and built-in before plugins and scripts) > My Aliases > plugin alias packs > built-in alias packs (D-064) > existing path > program on PATH > fuzzy matches. Precedence applies among **valid** candidates: if the command reading fails to bind (`find /i "x" a.txt`), the valid program reading becomes the top candidate and the strip says why. | Decided (D-064) for alias order; rest Proposed - needs owner decision (AQ-08) |
| Enter runs | Only when the top candidate is **runnable** (all required arguments bound, sync validation passed), **unique** within its source, **not a fuzzy correction**, and there is **no special-word/literal collision** (`Navigate Up` while a folder `Up` exists). | Proposed - needs owner decision (AQ-08) |
| Otherwise | Enter opens the **chooser**: ranked candidates, each with canonical form, bound values, safety badge and preview button. Up/Down, Enter to run, Tab to copy into the input. A "Remember this choice" toggle writes an alias to My Aliases. | Proposed - needs owner decision (AQ-08) |
| Nothing runnable | Enter opens the chooser filled from the **search index** by keyword (commands, aliases, library, docs; D-061), with the "synonyms to avoid" of 9.6 used as search synonyms, so `erase` finds `Delete`. No model is involved. An empty result names `Show Commands` and F1. The hint always says "start the line with `?` to ask the assistant": documentation, not a trigger (D-063). | Decided (D-063) for the `?` hint; chooser Proposed - needs owner decision (AQ-13) |
| `?` lines | Never parsed as commands. The rest of the line goes to the AI harness, which puts a proposed command into the input line with a one-line explanation; the user presses Enter (D-063). | Decided (D-063) |
| Runner-up | The strip always shows the runner-up from another source (`Run git status` under `git status → Show Changes`); Down then Enter selects it. | Proposed - needs owner decision (AQ-08) |
| `Run` collision | If the word after `Run` is a declared noun (`Tests`, `Project`), it is that command. Otherwise it is `Run Program <word> ...` (noun dropped in display per D-053). Canonical stored form for externals: `Run Program npm install`. | Proposed - needs owner decision (AQ-08) |
| Bare program | `npm install` (not a verb, no alias) resolves through source 5 and shows `npm install → Run npm install`. | Proposed - needs owner decision (AQ-08) |
| Bare path | `..` or `C:\src` navigates; `notes.md` opens. This reuses the item type's default action rather than adding a rule. | Proposed - needs owner decision (AQ-08) |
| Short forms (D-053) | Each verb may have one **default noun** (`DefaultForVerb`), owned by the module that defines the verb; built-ins win and a plugin can't take one over. History, library, journal, session restore and AI output always store the **canonical full form**, so stored commands never change meaning when plugins arrive. A short form that becomes ambiguous opens the chooser and offers to remember the choice. | Decided (D-053); policy Proposed - needs owner decision (AQ-09) |

### 4.4 Worked examples

Status: illustrates AQ-07 and AQ-08 (Proposed - needs owner decision); command names are illustrative until AQ-48 is settled.

| Input | Resolution | Outcome |
| --- | --- | --- |
| `Copy Folder ToHere` | `Copy Folder ‹Source› To Here`; Source missing | Not runnable. With a folder selected, the strip proposes `Source = Selection` and Enter accepts. The action path (right-click a folder → Copy Folder ToHere) binds Source directly. |
| `Copy Folder src ToHere` | `src` positional 0 | Runs. Here frozen at bind. |
| `Navigate Up` | `Up` is a Navigate keyword | Runs `Navigate Up`. If `.\Up` exists, the chooser opens (collision); `Navigate "Up"` reaches the folder. |
| `Navigate Projects` | Value relative to Here | Runs if it exists; otherwise an inline diagnostic with fuzzy folder suggestions. |
| `Run Tests` | `Tests` is a declared noun | `Run Tests`. `Run Program tests` reaches a `tests.exe`. |
| `npm install` | Program on PATH | `npm install → Run npm install`, captured (section 7). |
| `git status` | Alias | `git status → Show Changes`; runner-up `Run git status`. |
| `git status -sb` | Alias pattern doesn't consume `-sb` | Falls back to `Run git status -sb`; block notes "No descriptive form for `-sb`; ran git directly." |
| `git rebase -i main` | No alias | `Run git rebase -i main`, captured; `GIT_SEQUENCE_EDITOR` opens the todo file in the Editor (D-059). |
| `cd ..` | Specific alias | `cd .. → Navigate Up`. |
| `Remove File a.txt` | Synonym alias | `Remove File → Delete File a.txt`. |
| `Delete File a.txt Permanently` | Destructive option | Inline confirm with preview. |
| `Copy Folder src ToHere Preview` | Universal option | Preview only; nothing changes. |
| `Help Copy Folder` | `CommandRef` value | Generated help block. |
| `how do I undo my last commit` | No runnable candidate | Enter opens the chooser from the search index (`Undo`, docs on commits); the hint mentions `?`. |
| `? how do I undo my last commit` | AI request (D-063) | The assistant puts a proposed command in the input (section 8.5); nothing runs until Enter. |

### 4.5 Aliases (D-049, D-064)

Aliases are data in **packs** (D-064): built-in teaching packs (git spellings, .NET CLI spellings,
cmd, PowerShell and Unix shell spellings), plugin packs, and the user's **My Aliases**
(`data\aliases.json`). Each pack can be switched on or off. Details follow
`proposals/aliases.md` (Proposed).

```jsonc
[
  { "match": "git status",                  "command": "git.show-changes" },
  { "match": "git commit -m {Message}",     "command": "git.save-changes", "args": { "Message": "{Message}" } },
  { "match": "git checkout {Branch}",       "command": "git.switch-branch", "args": { "Branch": "{Branch}" } },
  { "match": "cd",                          "command": "core.navigate" },           // cd src → Navigate src
  { "match": "cd ..",                       "command": "core.navigate-up" },
  { "match": "ls|dir|gci",                  "command": "files.show-files",
    "flags": { "-a|-Force": "IncludeHidden" } },
  { "match": "cls|clear",                   "command": "core.clear-console" },
  { "match": "dotnet build {Project?}",     "command": "dotnet.build-project",
    "flags": { "-c|--configuration {c}": "Configuration {c}" } },
  { "match": "Remove File",                 "command": "files.delete-file", "kind": "synonym" },
  { "match": "gs",                          "line": "Show Changes", "arrow": false }  // My Aliases
]
```

| Rule | Status |
| --- | --- |
| An alias expands to **one** command line; it never expands to another alias (no chains) and never bypasses parsing, binding, preview or approval. | Decided (D-064) |
| Precedence among aliases: My Aliases > plugin packs > built-in packs. A user alias that shadows a real command name needs explicit confirmation when created and shows a warning marker; once confirmed it wins over that command. | Decided (D-064) for the order; shadowing Proposed - needs owner decision (AQ-10) |
| Patterns match whole tokens; `{Name}` captures one value; `flags` maps known flags to option words. Tokens after the matched part are appended to the expansion (`cd src` → `Navigate src`), or placed with `{1}`, `{*}`. | Proposed - needs owner decision (AQ-10) |
| **Leftover tokens are never guessed or dropped.** If the expansion plus the appended tokens doesn't bind (`git status -sb`), the alias candidate is invalid and the program reading (`Run git status -sb`) becomes the top candidate by the normal precedence rule (4.3); the block names the nearest descriptive command. | Proposed - needs owner decision (AQ-10) |
| The block header shows `typed → Canonical` (the arrow). It is configurable per alias, per pack and globally; built-in packs and My Aliases default to showing it. | Decided (D-049, D-064) |
| An optional `until learned` mode (stop showing the arrow once the descriptive form has been typed 5 times) | Proposed - needs owner decision (AQ-10) |
| Teaching never rewrites text under the user's fingers; ghost text may suggest the descriptive form. | Proposed - needs owner decision (AQ-10) |
| Aliases reference command ids, so renames don't break them. | Proposed - needs owner decision (AQ-03) |
| Managed with `New Alias gs "Show Changes"`, `Remove Alias gs`, `Show Aliases`, the "Make alias" action on any block, and Settings → Aliases. | Proposed - needs owner decision (AQ-48) |

### 4.6 Completion

Status: serves R-011 (Proposed in requirements.md); sources by position and template placeholders Proposed - needs owner decision (AQ-07).

| Position | Sources |
| --- | --- |
| Verb slot | Verbs with summaries, `Verb Noun` pairs, alias heads (shown with their target), library entries, history; programs on PATH last. Commands not supported on this platform never appear (3.4). |
| Noun slot | Nouns valid for the verb |
| Argument slot | The parameter's `IValueType.CompleteAsync` (paths relative to Here, branches, package ids, enum values), accepted special words, unused role and option words |
| After `Run <program>` | Program completion from data in packs; for `dotnet`, `--cli-schema` plus `dotnet complete` (structured-tools.md §2.6); otherwise paths. Fig-style specs (MIT) could be imported into packs later. |

- Every item has a description (fish's discoverability rule).
- Local sources answer synchronously within the keystroke budget; slow ones (git, NuGet) stream in
  and are cancelled by the next keystroke. Completion never waits on the network: NuGet answers
  from the local cache and global packages folder first (10.3).
- Completion inserts quotes when a value needs them.
- **Template ghost text:** once a command is chosen, unfilled required parameters appear as
  placeholders (`Copy Folder ‹Source› To ‹Destination›`); Tab moves between them. Library templates
  (D-018) use the same mechanism.

### 4.7 Syntax highlighting (R-019)

Status: serves R-019 (Proposed in requirements.md); token classes Proposed - needs owner decision (AQ-07); every look is a theme token (D-056).

The classifier runs on every keystroke from `ParseResult.Tokens`; there is no regex grammar.

| Token class | Example | Look (theme token) |
| --- | --- | --- |
| Verb, noun | `Copy Folder` | Accent |
| Role, option, command keyword | `To`, `Overwrite`, `Up` | Keyword |
| Special word | `Here`, `Last` | Italic; tooltip shows the resolved value |
| Value: valid / invalid / pending | `src`, `srcx` | Default / wavy underline with message / dimmed |
| Alias text | `git status` | Dimmed, inline `→ Show Changes` hint |
| Program | `npm` | Program colour |
| Error | Unknown word | Red underline with suggestions |

### 4.8 The interpretation strip

Status: Proposed - needs owner decision (AQ-08).

A one-to-three-line area under the input, updated on every keystroke. It never runs anything.

```
 C:\src › app ›  copy folder C:\templates\web tohere
 ▸ Copy Folder   Source: C:\templates\web   Destination: Here (C:\src\app)   Modifies · Undoable · Preview
   Run Program copy …   (runner-up)
```

It shows the canonical command with each bound value resolved (`Here (C:\src\app)`,
`Last (#12, 14 files)`), safety, undo and preview availability, the elevation shield, binding
diagnostics at the token, the teaching line for aliases, the argv chips of a `Run` tail, and the
hint "start the line with `?` to ask the assistant" when nothing matches (D-063).
This is the main defence against "easy to read, hard to write".

### 4.9 The input editor (D-023)

| Feature | Design | Status |
| --- | --- | --- |
| Control | A real Avalonia text control, so IME and UI Automation come with it. AvaloniaEdit (MIT) is the candidate, shared with the Editor module (D-059); its Avalonia 12 / net11.0 support is unverified (spike S-08), with a plain `TextBox` plus inline highlighting runs as the fallback. | Proposed - needs owner decision (AQ-51) |
| Keys | Arrows, Ctrl+arrows, Home/End, Shift selection, Ctrl+Z. No vi/emacs modes; keybindings come from the registry so keymaps stay possible. | Decided (D-023) |
| Enter / Shift+Enter | Enter runs or opens the chooser. Shift+Enter inserts a newline **within one command** (multi-line quoted values such as commit messages). | Decided (D-023); semantics Proposed - needs owner decision (AQ-12) |
| Paste of several command lines | Not run as a sequence. Offers "Create script command from these lines" (D-047). | Proposed - needs owner decision (AQ-12) |
| Ghost text | History first (prefix match, weighted by the same Here), then library. Accept with → (or Tab when no menu is open). AI ghost text is not designed in: D-023 asks for it, D-063 says the model is never called automatically (AQ-71). | Decided (D-023) for history; AI part open (AQ-71) |
| History keys | Up/Down when single-line with no menu: this Console first, then global. Ctrl+R opens history search in the palette component. | Proposed - needs owner decision (AQ-43) |
| Here chip | Breadcrumb left of the input; clicking a segment runs `Navigate <segment>` as a block. | Proposed - needs owner decision (AQ-08) |
| `?` and unparsed text | A leading `?` sends the line to the AI, which fills the input; it never runs anything from here (D-063). Unparsed text without `?` opens the index chooser (4.3). | Decided (D-063); chooser Proposed - needs owner decision (AQ-13) |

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
| Process model | One app process per data folder. A second launch, "Open xTerminal here" (`--here <path>`) or a standalone Editor launch (AQ-60) forwards over the **instance channel** to the running instance and exits. One writer for history, journal and session stores. | Proposed - needs owner decision (AQ-19) |
| Instance channel | Always on and separate from the control API (which is off by default, 9.4). Its pipe and mutex names derive from a hash of the absolute data-folder path, so a dev build with another data folder is another instance. Current-user ACL, `FILE_FLAG_FIRST_PIPE_INSTANCE`, exactly one message: `open { here, args }`. The running instance also holds an exclusive lock on `data\run\instance.lock`; a process that can't take the lock never writes shared stores. If forwarding gets no answer within about 2 s, the new process says "Another xTerminal is not responding" and offers Wait, Start read-only or End it. | Proposed - needs owner decision (AQ-19) |
| Session vs panel | A session is the state behind a Console (D-057). A layout may hold none, one or several Consoles (D-055). Each session has its own name, Here (D-053) and AI visibility scope (D-038). "Per tab" in D-038 and D-053 is read as "per Console" (AQ-14). | Proposed - needs owner decision (AQ-14) |
| Console names | Every session has a user-visible, renameable name (default: the folder name of its first Here, made unique). The AI Chat uses it to bring other Consoles into context ("in the Logs console...", D-058); RPC and history show it. | Decided (D-058: Consoles referenced by name); naming rule Proposed - needs owner decision (AQ-54) |
| Layouts without a Console | Commands started from the palette, a keybinding, a panel action or the AI still need a session. Until AQ-55 decides, Core keeps one background session that no Console shows; it is the target when no Console exists, and its blocks appear in Activity with "Open in Console". | Proposed - needs owner decision (AQ-55) |
| Panel state across hosts | Sessions and blocks live in Core, not in controls, so a session survives being moved between Tiled and HUD hosts, or between layouts, with running commands intact (D-055). | Decided (D-055) |

### 5.2 The run pipeline

Status: Proposed - needs owner decision (AQ-04, AQ-05, AQ-06); preview before AI approval is Decided (D-050, D-012).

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
`Last`, history and RPC `block/event`. Status: Proposed - needs owner decision (AQ-04).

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

| Final state | Counts as completed (`Last`, Re-run) | Pulse | History entry |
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
Status: Decided (D-050: parallel commands); rules Proposed - needs owner decision (AQ-15).

| State | Rule |
| --- | --- |
| **Here** | Resolved at **bind time** and frozen into the BoundCommand, shown in the strip and approval card. A `Navigate` issued while a command runs or awaits approval affects only commands bound later. Each block header shows its folder; re-run uses it ("Re-run in C:\src\app"). |
| Environment overlay | Same snapshot rule. |
| `Last`, `Selection` | Resolved at bind time to concrete items of a concrete block. History stores the canonical text (with the word) plus the resolved values for display. |
| Session-state commands (`Navigate`, `Set Environment`, `Close Console`) | Declare `Traits.SessionState`; run on the session's **serial queue** in submission order; apply atomically; never wait for regular commands. From non-user invokers, see 3.8 and AQ-57. |
| Tool resources | Commands with the same concurrency key queue: `[Concurrency("git:{RepoRoot}")]` for git writes (index.lock), one key per project for build and test. `Run <program>` lines that match no `readOnly` pattern take the key named by the profile's `concurrency` field (7.4), so captured `Run git commit` queues with `Save Changes`. The waiting block shows "Waiting for Save Changes…" (state Queued). Reads take no key; git reads run with `--no-optional-locks` so they never take `index.lock` (7.8). |
| Files in general | No locking (D-048). The preview digest check (section 3.5) catches state that changed between approval and run. |
| Undo journal, history | Append-only under an internal lock. |
| Captured processes | No cap by default; a setting can limit simultaneous ones. |
| Off-screen running blocks | The **Activity feed** (`IActivityFeed`, M6) projects every block across sessions: running, awaiting approval, needs input, recently finished. The Activity panel shows all of it (D-059); a Console's running tray is the same feed filtered to that Console, shown as chips with progress. |

### 5.4 Undo journal (D-050)

| Rule | Status |
| --- | --- |
| One app-wide journal (the file system is global). Entry: `{ id, sessionId, blockId, canonicalText, time, actions: IUndoAction[], sealed }`. | Proposed - needs owner decision (AQ-16) |
| `Undo` targets the **target Console's most recent sealed entry** that hasn't been undone. Entries are addressed by their block, so there is one numbering: `Undo Block #12`. `Show Undo History` lists all sessions' entries with per-entry Undo actions. | Proposed - needs owner decision (AQ-16) |
| `Undo` is a command: it runs `CanUndoAsync` on every action, previews what will be reversed, and lists failed preconditions as skipped with the reason instead of pretending. It goes through the normal runner, so safety, logging, AI approval and elevation are reused. | Proposed - needs owner decision (AQ-16) |
| Only sealed entries (completed or cancelled commands) can be undone. Entries left unsealed by a crash are sealed as Interrupted at the next start, so their completed effects can be undone through the normal preconditions (10.9). | Proposed - needs owner decision (AQ-16) |
| Persisted to `data\undo\journal.jsonl` plus `data\undo\blobs\`. Retention: 200 entries or 30 days, and a blob size cap. Survives restarts. | Proposed - needs owner decision (AQ-16) |
| Out-of-process entries store the extension id and token; undo is refused with a clear message if the extension isn't available. | Proposed - needs owner decision (AQ-16) |

### 5.5 Cancellation

| Trigger | Effect | Status |
| --- | --- | --- |
| Ctrl+C with any selection (text or items) in the focused element | Copies (6.1, `IItemTransfer`) | Proposed - needs owner decision (AQ-18) |
| Ctrl+C with no selection, or a block's Stop button | Stops the **focused** block if it is running: cancels `ct` and starts the process ladder (section 7.6). Never "the newest running block": a mis-aimed copy must not kill a long build. | Proposed - needs owner decision (AQ-18) |
| Second Ctrl+C or Stop | External: escalates at once to job termination. In-process: after 5 s the block offers **Abandon**: detached, marked Cancelled, warning logged (threads can't be killed safely). | Proposed - needs owner decision (AQ-18) |
| `Stop All` | Stops everything in the Console | Proposed - needs owner decision (AQ-18) |
| Close a Console or exit with running blocks | Confirm, then cancel all; per-command jobs end attached children (7.3); detached and separate-window programs follow AQ-62 | Proposed - needs owner decision (AQ-18) |

### 5.6 Error model

| Situation | Representation | User sees | Status |
| --- | --- | --- | --- |
| Parse or bind error | Diagnostics on token spans | Squiggle and message in the strip; no block is created | Proposed - needs owner decision (AQ-08) |
| `CommandException` | `ErrorItem`, Failed | Red header, error card with hint and suggested commands as actions ("Create Folder X") | Proposed - needs owner decision (AQ-04) |
| Per-item failures | `ErrorItem`s, CompletedWithWarnings or Failed with a count | Amber or red header, grouped errors | Proposed - needs owner decision (AQ-04) |
| Unexpected exception | Caught by the runner when it flows through the awaited `RunAsync`; faults outside it (timers, `async void`, native code) are handled by crash recovery (10.9) | "Internal error in *command* (*module* *version*)", collapsed details, Copy details, Show log; logged | Proposed - needs owner decision (AQ-04) |
| External non-zero exit | Failed, unless the program profile maps the code (robocopy 0-7). **stderr is not an error signal** (process-hosting.md §4.1). | Exit code in the header | Proposed - needs owner decision (AQ-23) |
| Cancelled | Cancelled, partial items and journaled effects kept | Grey header | Proposed - needs owner decision (AQ-18) |
| Plugin or script fails to load | Disabled for the run; notification | Other commands unaffected | Proposed - needs owner decision (AQ-35) |
| Any failed block | **Explain** (AI, when available) and **Help** for the command | Actions | Decided (D-008) |

### 5.7 History

- Entries in `data\history\history.jsonl`: typed text, canonical text, alias used, command id,
  Console name, Here, invoker, start time, duration, final state, summary. Resolved `Last` and
  `Selection` values are capped (count plus the first 50). Live-view refreshes write nothing.
- `Secret`/`[Sensitive]` values are replaced with `‹secret›`; nothing typed into a running
  program's stdin is recorded (7.3, D-038); user exclusion patterns drop entries; redaction rules run before
  writing (section 10.4).
- An in-memory index serves Up/Down (this Console first), Ctrl+R, ghost text, the palette and the
  library's history source (D-018).

Status: Proposed - needs owner decision (AQ-43, AQ-50).

---

## 6. Results and UI

### 6.1 The Console and blocks

```
┌ Console: app ────────────────────────────────────────────── ⋯ ┐
│ ▎✓ git status → Show Changes          C:\src\app       0.2s   │
│ ▎    M  src\Program.cs                   +12 −3                │
│ ▎    A  README.md                                              │
│ ▎⟳ Build Project                      ▓▓▓▓▓▓░░░ 62%            │
│ ▎✗ Run Tests   2 failed · 118 passed                    4.1s   │
│ ▎    ✗ ParserTests.Handles_quotes        [Open] [Explain]      │
│ ├──────────────────────────────────────────────────────────────┤
│  C:\src › app ›  Switch Branch ma                              │
│  ▸ Switch Branch main   (local · 3 ahead)   Modifies           │
└────────────────────────────────────────────────────────────────┘
```

| Part | Content | Status |
| --- | --- | --- |
| Console | Name (renameable), virtualized list of blocks, the input editor (bottom by default, top as a setting), the interpretation strip, the running tray | Decided (D-044, D-055, D-057) |
| Block header | Status rail and glyph (design-language.md), input as typed, `→` canonical, Here, duration or live elapsed time, invoker badge ("by assistant", "action", "RPC") | Decided (D-044, D-049) |
| Block body | One or more **item groups**: consecutive items of one type form a group, and each group gets a view chosen by type. Messages are interleaved. | Proposed - needs owner decision (AQ-04) |
| Inline prompt | Confirm, choose, text, secret, approve, captured-program stdin. Raises `AttentionNeeded` (6.6). Focus rules below. | Proposed - needs owner decision (AQ-04) |
| Footer actions | Re-run, Copy (text / JSON / CSV / command), Undo (if journaled), Preview → Run, Share with assistant, Explain (if failed), Save to Library, Make alias, Re-run in separate window (external programs), Collapse, Export. Each is a command over `BlockRef` (3.10). | Decided (D-050, D-018); list Proposed - needs owner decision (AQ-17) |
| Keyboard | Ctrl+Up/Down between blocks; arrows between items; Space selects; Enter runs the default action; Ctrl+. (or Shift+F10 / Menu key) opens actions; Ctrl+F finds in the block or the Console (6.3) | Proposed - needs owner decision (AQ-17) |
| Copy, paste, drag and drop | One `IItemTransfer` (in `Extensibility.UI`) produces every format from items: plain text (`ToText`), canonical value text (`IValueType.Format`, quoted), CSV and an HTML table, a file-drop list (`CF_HDROP` + Preferred DropEffect) for items with a path, and a private JSON format that lets `Clipboard` bind typed items again. Copy, drag and Export all use it. Dropping files on the input inserts quoted paths at the caret; dropping on the block list creates a "Dropped items" block of `FileEntry` items so actions apply (the Files panel's "drag into a Console", `panels.md`); result items drag out to Explorer as files. Dropping a block on the AI Chat is the explicit share D-038 asks for. | Proposed - needs owner decision (AQ-17) |

**Focus arbitration** (commands run in parallel, so prompts appear while the user types):

- A prompt raised by any block other than the one the user just started never takes focus while
  the input editor has focus or a key was pressed in the last second. It shows a "needs input"
  chip in the running tray and in Activity instead. One registry key (default Ctrl+Shift+Enter)
  jumps to the oldest pending prompt.
- Confirm, Approve and Deny buttons ignore keystrokes for about 500 ms after they appear.
- Destructive and Elevated confirmations never accept a bare Enter; they need their explicit
  button key.
- These flows are part of the Avalonia.Headless keyboard tests (10.7).

Status: Proposed - needs owner decision (AQ-17).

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
| Diff | `DiffDocument` | Unified or side-by-side, syntax-highlighted (D-020), hunk actions (Stage Hunk) |
| Code | `CodeItem` | Syntax highlighting (TextMate grammars via TextMateSharp, MIT, a candidate; spike S-08) |
| Image | `ImageResult` | SkiaSharp (the version Avalonia pins); size and pixel caps before decode; GIF frames via `SKCodec`, animated only while visible, paused under reduce motion (media.md) |
| Progress | handles | Lanes in the header; taskbar progress |
| Plan | `PlannedChange` | Create/modify/delete/move rows with expandable diffs, "Run it" button |
| Diagnostics | `Diagnostic` | Grouped by project and file, counts by severity, click opens the location |
| Tests | `TestResult` | Failures first, live counts, durations |
| Commit graph | `Commit` with parent ids | Lane graph for `Show Commit History`, virtualized |
| Chart | `SeriesPoint`; any group with a time or category column and a numeric column | Line chart (time × number) and bar chart (category × number), drawn with Avalonia primitives or a licence-checked library (D-011). Needed by System Monitor (D-059). |
| Link, properties | `LinkItem`, `PropertiesItem` | Ctrl+click with target shown (D-038); two-column card |

Out-of-process extensions register **declarative view descriptors** (columns, title, icon, grouping).
The virtualizing table and tree controls must pass a licence check under D-011 before adoption.

### 6.3 Large results and virtualization

| Rule | Status |
| --- | --- |
| The block list is virtualized; collapsed and off-screen blocks hold data, not controls. | Proposed - needs owner decision (AQ-45) |
| Each block's items live in an append-only, segmented `ResultBuffer` raising `ItemsAppended(range)` events, which the UI, the AI context builder and RPC subscribers all consume. | Proposed - needs owner decision (AQ-45) |
| The engine queues items; the UI drains the queue once per frame. A flood never starves input. | Proposed - needs owner decision (AQ-45) |
| A collection view shows the first 200 rows plus "Show all 12,345", which opens the full virtualized view inline or in its own panel. | Proposed - needs owner decision (AQ-45) |
| **Caps, no spilling.** Per-block caps (default 200k items or 64 MB of text). Captured text beyond the cap continues into a temporary file (`data\cache\blocks\<id>.txt`); "Open full output" opens it in the Editor (D-059, large-file friendly). Structured items beyond the cap are counted, not kept, and the block says so. | Proposed - needs owner decision (AQ-45) |
| **Find.** Ctrl+F searches the focused block or the whole Console, over the in-memory buffers, with next/previous and a filter mode for text views. Text beyond the cap is searched in the Editor. | Proposed - needs owner decision (AQ-45) |
| **Binary output.** When NUL bytes or invalid sequences pass a threshold, the decoder stops producing text and the block shows "binary output, N bytes" with "Save to file". The same applies to `Show File` on a binary file. | Proposed - needs owner decision (AQ-45) |
| **Large copies.** Copy above a size threshold offers "Export to file" instead of the clipboard. | Proposed - needs owner decision (AQ-45) |

### 6.4 One registry feeds every surface (D-016)

```mermaid
flowchart LR
    REG["Registry (M1)<br/>descriptors, EnabledWhen, category, keybinding"]
    ALIAS["Alias table (data)"]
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
| Palette | Searches commands, aliases (`git status` finds Show Changes), library entries, recent history, settings (rows that bind `Set Setting`, 10.1), docs pages, and "Actions on selection". Each row shows kind, safety and keybinding. A command with missing required parameters opens prefilled in the input editor; others run in the target Console. Default key Ctrl+Shift+P. | Decided (D-016); key and behaviour Proposed - needs owner decision (AQ-17) |
| UI actions | `New Console`, `Close Console`, `Open Panel Git`, `Focus Panel Activity`, `Switch Layout Coding`, `Toggle Glass`, `Open Settings` are commands with `Presentation = Silent` (no block). They can still be typed. | Decided (D-016); silent Proposed - needs owner decision (AQ-17) |
| Keybindings | Bind keys to canonical command text, e.g. `"F5": "Build Project"`, parsed once at load by the same parser (no second action language); `when` clauses use `EnabledWhen`. | Decided (D-016, D-023); form Proposed - needs owner decision (AQ-17) |
| Menus | A compact menu button (≡) generated from registry categories (File, Edit, View, Console, Help). It serves R-018 ("File menu"). No classic menu bar unless it earns its keep. | Decided (D-016); content Proposed - needs owner decision (AQ-40) |
| Command Index | One panel with two tabs (D-057). **All Commands** is the live view of `Show Commands`: every command on this platform with summary, help and examples, filterable by verb, noun, source or item type (`Show Commands For FileEntry` = applicability); rows offer Help, Insert and Try it. **My Library** is the D-018 library with import/export. `Show Commands` and `Show Library` open or focus the matching tab. | Decided (D-057, D-018); commands Proposed - needs owner decision (AQ-48) |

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
| Contract | `IPanel { Id; Title; Icon; Description; Instances (One \| Many \| PerKey); DefaultPlacement; CreateView(IPanelContext); SaveState(); RestoreState(state) }`. Its actions are registry commands. Plugins use the same contract (D-032). | Decided (D-015: one contract, open to extensions); members Proposed - needs owner decision (AQ-36) |
| Live views | Most panels are **a read-only command plus refresh triggers** (Manual, Here changed, change-feed event under a root, command X finished, interval), shown with the normal views and actions. Clicking a file in the Git panel behaves exactly like clicking it in a block. Any block whose command is effective-ReadOnly can be opened as a live panel (`Show as Panel`); the action is disabled otherwise. Custom `IPanel`s only where a command can't express it: Console, AI Chat, Settings, Editor, Docs. | Proposed - needs owner decision (AQ-36) |
| Live-view runs | Run with `Invoker.LiveView` into a transient result buffer: no block, no history entry, no pulse or announcement, never `Last`, not in Activity. | Proposed - needs owner decision (AQ-36) |
| Change triggers | All from the change feed (M11): one debounced, ref-counted watcher per root that ignores `.git\index.lock`, `.git\objects`, `bin` and `obj`. On a watcher overflow it does one full refresh; on network drives it polls; on very large trees it falls back to manual refresh with a notice. | Proposed - needs owner decision (AQ-36) |
| Instance identity | `PerKey` panels have a key: `git:{RepoRoot}`, `dotnet:{SolutionPath}`, `files:{Folder}`. A panel follows the target Console only while its key still matches; otherwise the matching instance is opened or focused. A panel can be pinned to a Console or a key. | Proposed - needs owner decision (AQ-36) |
| Focus tracker and target Console | One focus tracker in Core records the last-focused panel, Console and result view, so commands, `Selection` and `Here` resolve the same way in both hosts. Every invocation that isn't typed in a Console runs in the **target Console**: the last-focused Console, or the one a panel is pinned to. An AI turn fixes its target Console when the turn starts. With no Console in the layout, see 5.1 (AQ-55). | Decided (D-055: palette acts on the last-focused panel); tracker Proposed - needs owner decision (AQ-37) |
| Layouts | Saved and named; switching mode or layout keeps every panel's state, including running commands (state lives in Core). | Decided (D-055) |
| Classic look | The default Tiled layout: one Console with a side panel (the mock-up). | Decided (D-055) |
| HUD windows | One borderless top-level window per panel: **always on top by default** (D-057), opacity, snap to screen edges and to each other, per-monitor placement. | Decided (D-055, D-057) |
| HUD hotkey | **Ctrl+`** shows or hides the whole HUD (D-057). Registered through `IGlobalHotkey` only while HUD mode is on. If another app already holds it, a notification says so and offers "Change hotkey" (a normal setting). | Decided (D-057) for the key; registration and conflicts Proposed - needs owner decision (AQ-68) |
| HUD tray | HUD mode lives in a **tray icon, no taskbar button** (D-057). Tray menu: Show/Hide HUD, Switch Layout, Switch to Tiled, Exit. The tray icon also carries an attention state (6.6). | Decided (D-057); menu Proposed - needs owner decision (AQ-37) |
| HUD rendering | HUD windows always use the composition rendering mode: tint-only see-through in Performance, desktop blur in Glass. Whether that mode is per process or per window, and its latency cost, are measured by spike S-08 before this is settled. | Proposed - needs owner decision (AQ-37) |
| Status items in HUD | Shown in the Activity panel header; there is no separate status panel. | Proposed - needs owner decision (AQ-37) |
| Monitors and DPI | Each floating and HUD rectangle is stored relative to its monitor (device id plus work-area-relative DIPs), keyed by a fingerprint of the monitor configuration; on restore it is clamped to the visible work area. `Gather Panels` brings every window to the current monitor. `Focus Panel <name>` and a panel switcher (Ctrl+Tab style) reach HUD panels without a mouse, since tool windows don't appear in Alt+Tab. Remote and software-rendered sessions default to Performance with tint and CPU inference, with a message. | Proposed - needs owner decision (AQ-37) |

Panels (`panels.md`), realised:

| Panel | Realised as | Trigger | Instances |
| --- | --- | --- | --- |
| Console | Custom panel over a session (6.1) | n/a | Many |
| AI Chat | Custom panel over the conversation store (8.5) | n/a | One (D-058) |
| Command Index | Tabs: All Commands = `Show Commands`; My Library = `Show Library` with a search box and import/export (6.4) | Registry or library changed | One (D-057) |
| Files | `Show Folder Tree` for the target Console's Here or a pinned folder | Here changed / change feed | PerKey (`files:`) |
| Git | Tabs over `Show Changes` (Stage/Unstage/Discard actions, commit message, Save Changes), `Show Commit History` (graph view), `Show Branches`, `Show Stashes` | Change feed under the repo (debounced) / git command finished | PerKey (`git:`), one per repository |
| .NET Project | `Show Project` (TFMs, SDK, projects and references, quick actions Build, Run, Test, Publish, Clean as commands) | Here changed / project file changed | PerKey (`dotnet:`), one per solution |
| Problems | `Show Problems`: diagnostics from **all** builds, grouped by build, newest first; "Ask AI to fix" is `Explain` on a `Diagnostic` | `Build Project` finished | One |
| Test Results | `Show Test Results` (tree or table, re-run failed) | `Run Tests` progress and finish | One |
| Notifications | `Show Notifications`: the log of user-visible status events (6.6) | Status event | One |
| Settings | Custom panel generated from the settings registry; includes the model manager, plugins, themes, layouts, keybindings and aliases | n/a | One |
| Editor | Custom panel of the Editor module (`IEditorService`, 7.7) | n/a | Many |
| Diff | Hosts a `DiffDocument` from Git, actions or the AI ("Show the change") | n/a | Many |
| Activity | `Show Activity` over the activity feed (M6): running, awaiting approval, needs input and recently finished commands across all Consoles, with progress, Stop and "go to block" | Activity feed | One (D-059) |
| System Monitor | `Show Resource Usage` (`SeriesPoint` items, chart view, top processes) over `IResourceSampler`; "pop out this graph" opens a single-metric instance | Interval | Many |
| System Info | `Show System Info` (`PropertiesItem`s) over `ISystemInfoSource` | Manual | One |
| Docs | Custom panel over the docs index (D-061): search, rendered pages, "Try it" puts an example into the target Console's input; opened by F1 and `Help` | n/a | One |

Panels and commands share one data source (D-059): the panel is the live view of the command, so
the AI and scripts get the same data from `Show Activity`, `Show Resource Usage` and
`Show System Info`.

### 6.6 Status bar, attention and edge pulse (D-017)

| Item | Design | Status |
| --- | --- | --- |
| Status items | Contributed by modules (`IStatusItem`). Git branch with ahead/behind and dirty count (from the same porcelain query as `Show Changes`) and .NET project/TFM/SDK are Decided; Here, the running-command count (opens Activity) and AI state (not set up / loading / ready / working) are Proposed. In HUD mode they show in the Activity panel header. | Decided (D-020, D-009) for git and .NET items; rest Proposed - needs owner decision (AQ-37) |
| One attention model | Every M8 prompt (approve, confirm, choose, text, secret, stdin, askpass, editor) raises `StatusEvent.AttentionNeeded(kind, blockId, invoker)` and later `AttentionResolved`. A **notification** is any status event marked user-visible, logged to the Notifications panel. A **pulse** is the optional visual of a notification. | Proposed - needs owner decision (AQ-38) |
| Pulse source | The pulse service subscribes to the status stream (M7) and applies settings rules. Extensions raise their own events (`IPulseSource`, `pulse/raise`). | Decided (D-017) |
| Pulse configuration | Per event: enable, colour, scope (window edge, panel edge, both; in HUD mode the panel's own window edge), once or until acknowledged ("breathing", D-054). Reduce motion honoured (D-038). Drawn as a composition overlay, never on the typing path. | Decided (D-017, D-054) |
| Events | Success (green), failure (red), long command finished while its Console isn't visible (amber), AI needs approval (blue per D-017; DL-09 may move it away from cyan), and the former bell slot (purple) | Decided (D-017); thresholds, bell slot and hues Proposed - needs owner decision (AQ-38) |
| Default conditions | Success pulses only for runs ≥ 3 s or when the Console isn't focused (otherwise `Navigate` would flash green constantly); failures always except bind errors; "long" = 10 s. | Proposed - needs owner decision (AQ-38) |
| When no window is visible | HUD hidden by the hotkey, or the Tiled window minimised or behind another app: pulses reach nobody. Candidate sinks on the same status stream: taskbar flash (`FlashWindowEx`) in Tiled mode, tray-icon state and badge in HUD mode, optional Windows toasts for configured events (approval always happens in the app). | Proposed - needs owner decision (AQ-69) |

**One mapping from state to every surface** (design-language.md: the rail and the pulse share
meanings). Status: Proposed - needs owner decision (AQ-38).

| Block state or event | Rail colour | Pulse event | Announcer | RPC `block/event` |
| --- | --- | --- | --- | --- |
| Running | Accent (animated) | none | "*command* started" (verbose only) | `stateChanged: running` |
| AwaitingApproval (AI, RPC, MCP, extension) | Approval hue | AI needs approval | "*command* needs approval" | `attentionNeeded: approval` |
| AwaitingApproval (the user's own Destructive confirm) | Approval hue | none: the user is looking at it | "Confirm *command*" | `attentionNeeded: confirm` |
| NeedsInput (stdin, askpass, editor, prompt) | Approval hue | Needs input (colour per AQ-38) | "*command* needs input" | `attentionNeeded: input` |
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
| Scheme import | Windows Terminal and iTerm2 schemes map their 16 colours onto syntax, diff and status tokens. | Decided (D-025) |
| Fonts | Inter (chrome, headers, messages, prose, most table text); JetBrains Mono (input editor, code, diffs, captured text, path and numeric/id columns). Nerd Font glyphs via fallback. OFL texts ship. | Decided (D-025); placement Proposed - needs owner decision (AQ-39) |
| Icons | Fluent UI System Icons (MIT) | Decided (D-054) |
| Performance vs Glass | Performance (default): lowest latency, no desktop blur. Glass: composition mode with Mica → Acrylic → tint → opaque fallback. Floating surfaces (palette, popups, floating tiles) use Avalonia 12.2's in-app backdrop blur in both modes, with a minimum tint behind text (D-054 legibility safeguard). | Decided (D-014, D-054) |
| How Performance is rendered | Avalonia's low-latency swap chain is documented as not offering the transparency of the composition mode (ui-rendering.md), and the composition mode may be fixed per process at startup. Until spike S-08 answers both, Tiled Performance is an **opaque, tinted** window on the low-latency swap chain, and anything see-through (HUD, Glass) uses the composition mode. If the mode is per process, the options are in AQ-37. In-app backdrop blur over Mica windows is also unverified (S-08). | Proposed - needs owner decision (AQ-37) |
| Motion | Expressive block state changes and breathing pulse; never on the typing path; reduce motion → minimal | Decided (D-054) |
| Background images and GIFs (R-014) | A theme layer (image, opacity, fit). SkiaSharp decode, frames streamed and downscaled, plays only while focused with an FPS cap; first frame only in Performance mode if measurements show an input-latency cost. | Decided (D-021); fallback Proposed - needs owner decision (AQ-44) |
| Zoom | Ctrl+= / Ctrl+- scale all text | Proposed - needs owner decision (AQ-44) |

### 6.8 First run

No wizard. The first Console opens in the home folder (or the folder from "Open xTerminal here")
and shows a `Show Welcome` block: three or four commands suited to Here (each fills the input;
nothing runs without Enter), "type what you already know" (`ls`, `cd`, `git status` work and teach),
a "Set up the assistant" card (size about 3.1-3.35 GB, RAM estimate, "runs locally") that runs
`Set Up Assistant` as a normal block, the Performance/Glass toggle, and five keys to know. One-time
inline hints follow (first alias, first failure, first long command). Status: Proposed - needs owner
decision (AQ-53).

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
    C -->|"block action: Re-run in separate window"| K
```

| Route | Used by | stdout / stderr | stdin | Status |
| --- | --- | --- | --- | --- |
| Machine | Wrappers | Raw bytes to parsers | Closed | Decided (D-046) |
| Captured | `Run <program>`, `Run Project`, unknown programs | Decoded, normalised `TextOutput`, tagged Out/Err | Line box in the block | Decided (D-046) |
| Separate window | Profile `mode: separate`, `InSeparateWindow`, block action, `Open Separate Window` (plain console in Here) | Not captured | The real console | Decided (D-046); names and details Proposed - needs owner decision (AQ-22) |

### 7.2 Process runner contract

The contract is in `Extensibility`; the OS-neutral layer (output text pipeline, profiles,
environment composition) is in Core; the Windows launcher (`CreateNoWindow`, job objects,
ctrl-signal) is in `Platform.Windows` behind `IProcessLauncher` (2.5, D-060).
Status: Decided (D-046: captured fallback and separate window); contract Proposed - needs owner
decision (AQ-20).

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

**Launch.** Status: Proposed - needs owner decision (AQ-20), pending spikes S-01 to S-04.

| Step | Choice | Why |
| --- | --- | --- |
| Resolve | PATH + PATHEXT from the **session's environment snapshot** (base environment + overlay, below), or an explicit path | Per-session environment overlay |
| Arguments | `ProcessStartInfo.ArgumentList` only. `.cmd`/`.bat` run via `cmd.exe /d /s /c`, with arguments escaped by one documented, tested rule for cmd.exe (the post-"BatBadBut" escaping language runtimes use); only what that rule can't express (newlines) is refused, with an explanation. So `npm install "react@^18"` works. A profile may map a known shim to its real program (`npm` → `node <npm-cli.js>`). `.ps1` runs via `pwsh -NoProfile -File` when present. | PowerShell's argument-passing lesson (prior-art.md §1.6); npm, npx, pnpm, yarn and code are `.cmd` shims |
| Console | Pipes + `CreateNoWindow`: Windows gives each child its own **invisible** console. xTerminal **never reads, renders or parses** it; it exists only because Windows creates one. `StartDetached` is rejected for console tools because console grandchildren may pop windows. | process-hosting.md option A |
| Job | `StartSuspended` → assign to a **per-command job object** → resume. The per-command job does **not** have `KILL_ON_JOB_CLOSE`; it is terminated only by Stop, Stop All, closing the Console or exiting the app. .NET 11's `KillOnParentExit` (itself a shared kill-on-close job, process-hosting.md §5.3) is the single app-level crash backstop, and per-command jobs nest under it. | Nothing escapes Stop; build servers survive the block that started them; one backstop, not two |
| Completion | A captured command completes when its **root process exits**, followed by a bounded drain of the pipes (default 250 ms, a setting), never on pipe EOF alone. Descendants still running (build servers, `npm run dev` children) are reported ("2 background processes still running: VBCSCompiler") and left alive unless the user presses Stop or the profile says `killLingering`; their later output is dropped. | Grandchildren that inherit the pipe would otherwise keep a block running forever |
| Lifetime | Profile `lifetime`: `attached` (default for console tools), `detached` (GUI-subsystem programs, detected from the PE header, plus entries such as `code`), `separate` (separate window). Detached and separate-window programs are created outside the backstop job (breakaway, with a separate non-killing job so Stop still works). Their block completes at launch ("Started Visual Studio Code, pid 1234") with a Stop action. Whether they outlive xTerminal is AQ-62. | `Run code .` must not wait for the editor or die with xTerminal by accident |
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
changed outside xTerminal: Refresh"; `Refresh Environment` is a session-state command, so the
snapshot rules of 5.3 apply, and it invalidates the PATH program cache used by completion.
Status: Proposed - needs owner decision (AQ-20).

**Paths.** Status: Proposed - needs owner decision (AQ-20).

| Case | Rule |
| --- | --- |
| UNC Here with a cmd-routed program (`.cmd`, `.bat` shims) | cmd.exe refuses a UNC current folder and silently falls back to the Windows folder. xTerminal refuses with an explanation and offers `InSeparateWindow`; it never runs the program in the wrong folder. |
| Here longer than `MAX_PATH` | .NET handles it; a child that isn't long-path aware may not. Spike S-15; fallback: the 8.3 short path if one exists, otherwise refuse with a clear error. |
| Offline share, VPN down, unplugged drive | Nothing touches the file system synchronously on the input path. Session restore validates Here asynchronously with a timeout and falls back to the nearest existing parent or Home, saying so in the first block. The git and .NET status items do the same. |
| Junctions and symbolic links | `IFileQueries` and `IEffects` never traverse reparse points by default; the preview lists them as "link, not followed". |
| git "dubious ownership" (`safe.directory`) | The git wrapper maps the failure to an `ErrorItem` whose suggestion is `Trust Repository` (Modifies; it edits the global git config). |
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
| "Waiting for input?" | After 3 s of silence with an open partial line, a labelled hint appears and the block enters NeedsInput (6.6, AQ-38). A guess, not a signal. |
| End of input | "Close input (EOF)" action; also ladder step 1. |
| Single-key, full-screen or paging programs | Routed to a separate window by their profile, or "Re-run in separate window" on the block |
| Tools that assume non-interactive defaults on a pipe | Profile `note` (e.g. `npx` assumes `--yes`); the approval card repeats it for AI runs |

### 7.4 Program profiles: one table (D-048)

Routing, lifetime, environment, encoding, exit-code maps, extra arguments, concurrency keys and the
shipped classification patterns live in **one** data file, `programs.json`. Defaults ship in
`app\defaults`; user overrides live in `data\programs.json`; packs and modules add entries. User
grants ("always allow") never go here; they go to the policy store (8.4). Status: Proposed - needs
owner decision (AQ-23).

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
  { "program": "vim|nvim|nano|less|more|diskpart|top", "mode": "separate" },
  { "program": "ssh", "mode": "separate" },                                  // D-051
  { "program": "netsh|python|node|pwsh|cmd", "whenNoArguments": true, "mode": "separate" },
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
| `readOnly`, `denyArgs`, `destructive` | Shipped classification for `Run <program>` (8.4). `readOnly` patterns are **argument-aware**: any argument in `denyArgs` (writes a file, runs another program) drops the match to Modifies, so `git diff --output=x` is not read-only. |
| `concurrency` | The concurrency key for `Run` lines that match no `readOnly` pattern (5.3) |
| `successExitCodes` | Block state |
| `{askpass}`, `{bridge}`, `{hwnd}` | Replaced at launch with helper paths and the main window handle |

### 7.5 Environment injection

| Variable | Value | Why | Status |
| --- | --- | --- | --- |
| `GIT_PAGER` | `cat` | No pager, ever | Proposed - needs owner decision (AQ-23) |
| `GIT_TERMINAL_PROMPT` | `0` | Turns an invisible-console prompt hang into a fast error | Proposed - needs owner decision (AQ-23) |
| `GIT_ASKPASS`, `SSH_ASKPASS` | Full path of `xterminal-askpass.exe`, **no arguments** (git and ssh run it with the prompt as its only argument) | In-block prompt | Proposed - needs owner decision (AQ-24) |
| `SSH_ASKPASS_REQUIRE` | `force` | Askpass even without DISPLAY (spike S-03) | Proposed - needs owner decision (AQ-23) |
| `GIT_EDITOR`, `GIT_SEQUENCE_EDITOR` | `"…\xterminal-bridge.exe" edit` (git runs the editor through its shell, so an argument is fine) | Opens the file in the Editor (D-059), waits | Proposed - needs owner decision (AQ-24) |
| `GIT_OPTIONAL_LOCKS` | `0`, for wrapper queries only | `git status` never takes `index.lock`, so status refreshes can't collide with writes or trigger a refresh loop | Proposed - needs owner decision (AQ-28) |
| `GCM_MODAL_PARENTHWND` | Main window HWND | Credential Manager dialogs parent to xTerminal; `GCM_INTERACTIVE` left unset so its GUI works | Proposed - needs owner decision (AQ-23) |
| `PYTHONUNBUFFERED`, `PYTHONUTF8` | `1` | Prompts flush; UTF-8 before Python 3.15 | Proposed - needs owner decision (AQ-23) |
| `GIT_FLUSH` | `1` | Live streaming | Proposed - needs owner decision (AQ-23) |
| `NO_COLOR` | `1` | Plain text | Proposed - needs owner decision (AQ-21) |
| `TERM`, `FORCE_COLOR` | Not set | Keeps tools on their pipe defaults; forcing brings cursor sequences | Proposed - needs owner decision (AQ-21) |
| `XTERMINAL_BRIDGE_PIPE`, `XTERMINAL_BRIDGE_TOKEN` | Pipe name and a **per-block** token | Helper callbacks correlated to the block | Proposed - needs owner decision (AQ-24) |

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
- Status: Proposed - needs owner decision (AQ-20).

### 7.7 Separate-window escape hatch, Editor handoff and helper executables

**Separate window (D-046, D-051).**

| Aspect | Design | Status |
| --- | --- | --- |
| Entry points | Profile `mode: separate`; `Run diskpart InSeparateWindow`; the "Re-run in separate window" action on every captured block; `Open Separate Window` (a plain console in Here). The word Console is reserved for the panel (D-057). | Proposed - needs owner decision (AQ-22) |
| Launch | No redirection, `CreateNoWindow = false`, no `UseShellExecute`. The GUI parent has no console, so the child gets a new one, shown by the user's default terminal application (Windows Terminal on Windows 11). **Never** launched through `wt.exe`. Created outside the backstop job with its own non-killing job, so Stop works (7.3). | Decided (D-046); details Proposed - needs owner decision (AQ-22) |
| Block | Running, "in a separate window", "Bring window to front", exit code when it closes (spike S-05) | Decided (D-046) |
| Hold | Profile option `hold: true` launches via `xterminal-bridge hold -- prog args`, which prints `[exit code N] Press any key` and returns the same code, so short-lived windows don't vanish. Off by default. | Proposed - needs owner decision (AQ-22) |

**Editor handoff.** Everything that needs a file edited calls one service of the Editor module
(D-059): the bridge's `edit` mode (git's editor), `Edit File`, `EditTextAsync` for long text and
the review card of AI-written commands (8.6).

```csharp
public interface IEditorService            // in Extensibility; implemented by the Editor module
{
    ValueTask<EditorOutcome> OpenAsync(FilePath path, EditorLink? block, CancellationToken ct); // Saved | Aborted
}
```

The Editor keeps a file's encoding and line endings: one shared `ITextFileCodec` detects them
(BOM, UTF-16 heuristics, UTF-8 validity, then the profile's or the system ANSI code page; original
end-of-line kept) and is used by `Show File`, the Compare and Diff views and the Editor. The Editor
saves with the detected encoding and line endings unless the user changes them, and shows both in
its status bar. For the git bridge it writes back byte-compatible UTF-8 and never adds a BOM.
Standalone launch outside a Console (Explorer, other tools) is AQ-60. Status: Decided (D-059: own
module, also standalone); service and codec Proposed - needs owner decision (AQ-51).

**Helpers and IPC.** Status: Proposed - needs owner decision (AQ-24), except the elevated helper's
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

**Elevated catalog (D-052; Proposed - needs owner decision, AQ-25):** `FileCopy`, `FileMove`,
`FileDelete` (Recycle Bin or permanent), `CreateDirectory`, `WriteFile`, `RegistrySet`,
`RegistryDelete`, `SetMachineEnvironmentVariable`, `ServiceStart`, `ServiceStop`,
`ServiceConfigure`, and `RunProcess`. Typed, versioned with the app; plugins can't extend it.
Together, `RunProcess`, `WriteFile`, `RegistrySet` and `ServiceConfigure` amount to arbitrary admin
code execution, so the catalog limits accidents, not what an attacker can do. In v1, elevated
`RunProcess` uses only the separate-window route (no capture), which avoids a second process host
at high integrity (jobs, stop ladder, stdin and askpass across integrity levels). How to narrow
`RunProcess` further is part of AQ-25.

All helper messages are length-prefixed JSON with source-generated serializers. The helpers inherit
the child's invisible console but never need it.

### 7.8 Native wrappers (D-046)

**Data tiers** (structured-tools.md): (1) in-process library or API, (2) a child process writing a
**documented machine format**, (3) text meant for humans. No wrapper command is designed around
tier 3; tier 3 appears only in the captured fallback. This design reads tier 2 as an "API" in
D-046's sense, because git and builds work better that way (hooks, credential managers, sparse
repositories, the SDK/runtime coupling of in-process MSBuild). Status: Proposed - needs owner
decision (AQ-26).

Every wrapper module has the same shape; each part is behind its own interface (D-048):

```mermaid
flowchart LR
    LOC["Tool locator<br/>(git.exe, dotnet, hostfxr)"] --> RUN["Runner<br/>(IProcessRunner, machine formats)"]
    RUN --> PAR["Parsers<br/>(pure, fixture-tested)"]
    PAR --> DOM["Domain records + item types + value types"]
    DOM --> CMD["Task-named commands (D-049)<br/>with safety, preview level, undo"]
    CMD --> ALI["Alias pack + program profile"]
    DOM --> UIP["Status items, live panels (*.UI)"]
```

**First wrappers, in order** (N-06; Proposed - needs owner decision, AQ-27): Files and Navigate,
git (D-020 scope), .NET project/build/test/run, NuGet. winget (COM API, Windows TFM, own module),
npm and pip (`--json` / `--format json`) later, each its own module.

**Files** (the core of D-044): `Navigate` (`Up`, `Back`, `Home`; D-053), `Show Files`, `Find Files`,
`Copy File`, `Copy Folder` (own recursive copy with `CopyFile2` progress; links not followed by
default), `Move`, `Rename`, `Delete File`/`Delete Folder` (Recycle Bin; `Permanently` option makes it
Destructive), `Create Folder`, `Open`, `Show File`, `Edit File`, `Compare Files`. All writes go
through `ctx.Effects`, giving exact preview and undo.

**Git** (D-020): git CLI only, porcelain v2 `-z` and NUL-separated formats; LibGit2Sharp not used
in v1 (licence review of libgit2's GPLv2 linking exception, lag behind libgit2). Installed Git for
Windows is required and not bundled; `Show Diagnostics` explains how to install it. Status:
Proposed - needs owner decision (AQ-28).

| D-020 item | Command (illustrative) | git invocation | Items |
| --- | --- | --- | --- |
| Branch and status in the status bar | Status item fed by `Show Changes` | `status --porcelain=v2 -z --branch --show-stash` (debounced; spike S-12) | `RepoStatus`, `GitChange` |
| Changed-files panel | `Show Changes` (live view) | same | `GitChange` |
| Stage, unstage | `Stage File`, `Unstage File` | `add -- <paths>`, `restore --staged -- <paths>` | Plan + `GitChange` |
| Commit | `Save Changes "msg"`; without a message the edit panel opens | `commit -F <tempfile>` (hooks and GCM work) | `Commit` |
| Diffs | `Show Diff [File]` | `diff --no-color` (patch parse) | `DiffDocument` |
| Log graph | `Show History` | `log -z --format=%H%x00%P%x00%an%x00%aI%x00%s` (graph computed in-app) | `Commit` + graph view |
| Branch switching | `Switch Branch main`, `Create Branch`, `Show Branches` | `switch`, `for-each-ref --format` | `GitBranch` |
| Stash | names per AQ-48 (e.g. `Stash Changes`, `Restore Stash`, `Show Stashes`) | `stash push/pop/list` | `GitStash` |

**.NET project and build** (D-009 priorities: project awareness, smart CLI, rich output, AI with
.NET context). Out-of-process only; never in-process MSBuild (it ties the app to "SDK ≤ app
runtime"). Status: Proposed - needs owner decision (AQ-29).

| Capability | Mechanism | Items |
| --- | --- | --- |
| Project awareness | Upward search for `.sln`, `.slnx`, `.csproj`, `global.json`; `dotnet msbuild -getProperty:… -getItem:PackageReference` JSON, cached by file timestamps; SDKs via hostfxr environment info | `ProjectInfo`, `SdkInfo`, status item |
| `Build Project` | `dotnet build -tl:off -noConsoleLogger -logger:XTerminal.MSBuild.Logger.dll;pipe=<name>`; the logger forwards JSON lines. If it never connects, fall back to canonical `file(l,c): error CODE` lines. Binlog only with `KeepLog` (it contains environment variables). | Per-project progress lanes, `Diagnostic` |
| `Run Tests` | MTP projects (detected from `global.json` / `DOTNET_TEST_RUNNER`): build, then the server-mode JSON-RPC client per test app, live. VSTest: `--logger trx` into a temp folder, parsed at the end. | `TestResult` |
| `Run Project`, `Watch Project` | Captured (it's the user's program, so it gets a stdin line); Watch gets a status item from text lines (tier 3, flagged fragile) | `TextOutput` |
| `Clean`, `Publish`, `Restore Packages`, `Create Project`, `Show SDKs` | CLI with JSON where available | Diagnostics, `SdkInfo` |
| Raw `dotnet …` completion | `--cli-schema` plus `dotnet complete` | Completion items |

**NuGet:** `Find Package`, `Add Package`, `Remove Package`, `Show Packages` (`Outdated`,
`Vulnerable` options), `Update Package`, via `dotnet package search/list --format json` (respects
`nuget.config`). Package-id completion via the nuget.org V3 search API over HTTP with a cache; CLI
search for private feeds. `Add Package` snapshots the project file for undo. NuGet.Protocol not
used in v1 (no API stability promise). Status: Proposed - needs owner decision (AQ-27).

---

## 8. AI subsystem

### 8.1 Structure (D-004, D-008, D-010)

```mermaid
flowchart LR
    subgraph AIM["XTerminal.Ai"]
        FAC["IAssistant facade<br/>(chat, Explain, Ask, ghost text)"]
        CTX["Context builder<br/>(session blocks → compact text)"]
        SL["Command shortlist<br/>(search index)"]
        TL["Tools: search_commands, get_help,<br/>run_command, read_block (+ MCP tools)"]
        MM["Model manager"]
        MCPC["MCP client"]
    end
    CHAT["IChatClient pipeline<br/>(logging, redaction middleware)"]
    LS["XTerminal.Ai.LlamaSharp<br/>Gemma 4 E2B-it GGUF (D-010)"]
    OPT["Optional: Ollama / OpenAI-compatible"]
    LANG["Language (M2)"]
    RUN["Runner (M3): policy, preview, approval"]
    FAC --> CTX --> CHAT
    FAC --> SL
    CHAT --> TL
    TL -->|"command line"| LANG --> RUN
    MCPC --> TL
    CHAT --> LS
    CHAT -.-> OPT
    MM --> LS
```

| Element | Design | Status |
| --- | --- | --- |
| Backend seam | `Microsoft.Extensions.AI.IChatClient`; LLamaSharp + Gemma 4 E2B-it GGUF by default; Ollama and OpenAI-compatible endpoints optional through the same interface. Windows ML can be added later as another backend. | Decided (D-010) |
| Placement | In-process for v1, backend assembly loaded lazily; the `IChatClient` seam keeps a sidecar process possible if crashes or memory pressure appear. | Proposed - needs owner decision (AQ-30) |
| Model manager | An app-level `IAssistantBackend` covers what MEAI lacks: catalogue (id, URL, SHA-256, size, RAM estimate, licence), resumable download into `data\models` (relocatable, D-040) as a normal progress block, hash check, load on first use, unload after idle (D-022), Vulkan/CPU/partial offload chosen from detected VRAM with an override (spike S-10). Never bundled. "Disable AI" switch. | Decided (D-010, D-040) |
| Graceful degradation | No model or weak hardware: every AI surface shows "Set up the assistant"; nothing else changes (D-004). | Decided (D-004) |
| Chat | One conversation per session (D-008), in the chat panel and through `Ask "..."`; optionally restored with the session. | Decided (D-008) |

### 8.2 Context from structured blocks

D-008's "read the visible screen and the scrollback" becomes "read this session's blocks" (AQ-47).

| Rule | Detail | Status |
| --- | --- | --- |
| Scope | Current session only, unless the user shares other blocks or sessions (D-038). | Decided (D-038) |
| Session facts | Here, git branch, detected project and SDK | Proposed - needs owner decision (AQ-30) |
| Per block | Canonical command, Here, status, duration, summary, item counts by type, first N items as compact JSON from the item schema, **all** `ErrorItem`, `Diagnostic` and `PlannedChange` items, captured text tail-truncated | Proposed - needs owner decision (AQ-30) |
| Budget | Newest blocks first; older blocks reduced to one line. Small prompts for a small model. | Proposed - needs owner decision (AQ-30) |
| Redaction | `Secret`/`[Sensitive]` values, masked stdin and secret prompt answers never enter context; a redaction middleware strips token-like strings before inference. | Decided (D-038); patterns Proposed - needs owner decision (AQ-50) |

### 8.3 Commands as tools, sized for a ~2B model

A 2B model can't hold hundreds of tool schemas, and llama.cpp converts only a flat subset of JSON
Schema to grammars (no nested `$ref`, no `anyOf` with `properties`, no number bounds; prior-art.md
§4). So the assistant gets **four flat tools** and acts by **writing command lines in xTerminal's
own syntax**. Status: Proposed - needs owner decision (AQ-30).

| Tool | Input | Output |
| --- | --- | --- |
| `search_commands` | `query: string` | Top ≤ 8 descriptors from the search index (commands, aliases, library): canonical template, summary, safety |
| `get_help` | `command: string` | Generated help for one command |
| `run_command` | `commandLine: string` | The block summary (section 8.2), after the approval policy |
| `read_block` | `blockId: string` | A block summary |

- `run_command`'s argument goes through the **same language and runner** as typed input: candidates,
  binding diagnostics, safety, preview, approval, history, teaching, undo. There is no second
  execution path to secure. MEAI's automatic function invocation is not used for `run_command`; the
  orchestrator hands the line to the runner with invoker = AI.
- When the backend supports it, `run_command`'s argument is grammar-constrained (GBNF) to the
  verbs, nouns, role and option words of the shortlisted commands; values stay free strings.
- A binding error is returned to the model as a tool error with the diagnostics, so it can fix the
  line (up to 2 retries) before anything reaches the user.

**Per-command schemas still exist.** One exporter turns any descriptor into a flat schema (one
property per parameter: string with description, `enum`, `number`/`integer`, `boolean` for option
flags; domain values as strings parsed by their value type). It is used by the MCP server, by
`registry/query` over RPC, by generated docs, and by an optional per-command tool mode for larger
backends. Every per-command tool call is converted back into canonical text and runs through the
same path.

### 8.4 Safety, approval and preview-before-approve (D-012, D-038, D-050, D-052)

```mermaid
flowchart TB
    S["BoundCommand from the AI"] --> E{"Effective safety = max(static,<br/>classifier, profile patterns for Run)"}
    E -->|"Destructive or Elevated"| ASK["Always ask"]
    E -->|Modifies| ASKP["Ask, preview shown first"]
    E -->|ReadOnly| PROV{"Provenance trusted?<br/>(Core, BuiltIn, or a plugin / script /<br/>extension the user marked trusted)"}
    PROV -->|no| ASK2["Ask"]
    PROV -->|yes| AL{"On the D-038 allowlist?"}
    AL -->|yes| AUTO["Run without asking"]
    AL -->|no| ASK3["Ask"]
```

| Rule | Status |
| --- | --- |
| The D-038 allowlist is seeded with every trusted `ReadOnly` command and stays user-editable. For `Run <program>`, profile `readOnly` patterns are the allowlist and `destructive` patterns force "always ask"; an unmatched external counts as Modifies. | Decided (D-038); seeding Proposed - needs owner decision (AQ-32) |
| **Provenance floor:** self-declared safety of plugins, scripts, extensions and especially AI-written scripts is not trusted for auto-run until the user marks that source trusted (`Trust Plugin X`, `Trust Command Y`). | Proposed - needs owner decision (AQ-32) |
| **Preview before approval (D-050):** the approval card, in the block and the chat, shows the canonical command text exactly as the user would type it, each resolved argument (as in the strip), effective safety with the reason, and the preview at whatever fidelity exists. The pulse fires. Approve / Edit (opens the text in the input editor) / Deny. | Decided (D-050, D-012) |
| The approved preview is a contract (section 3.5): divergence pauses and re-asks. | Proposed - needs owner decision (AQ-05) |
| The card can add a **read-only** `Run` pattern to the allowlist ("Always allow `git log *`"). Pre-approving `Modifies` commands for the AI would amend D-012 and is **not** offered. | Decided (D-012); Proposed - needs owner decision (AQ-31) |
| Destructive and elevated commands can never be allowlisted. | Decided (D-012, D-038, D-052) |
| Prompts raised during an AI run go to the user, never to the model. | Proposed - needs owner decision (AQ-06) |

### 8.5 Assistant surfaces

| Surface | Behaviour | Status |
| --- | --- | --- |
| Free text on the command line | *Ask the assistant* (or `?` prefix). The AI **fills the input** with a proposed command and a one-line rationale; the strip interprets it; you press Enter or edit. You see and learn the real command. | Proposed - needs owner decision (AQ-13) |
| Chat panel (per session) | Conversation with tool use. Proposed commands appear as approval cards; executed ones become real blocks badged "by assistant". | Decided (D-008) |
| Explain | Action on failed blocks, `ErrorItem`, `Diagnostic`, `TestResult`; opens chat with that block as context (D-008, D-009). | Decided (D-008) |
| Ghost text | Only with a loaded model, when idle, short completions; setting. | Decided (D-023) |
| `Create Command` | AI-written script commands (section 8.6) | Decided (D-050) |

### 8.6 AI-written script commands (D-050)

```mermaid
sequenceDiagram
    participant U as User
    participant A as Assistant
    participant S as Scripting (Roslyn)
    participant E as Edit panel
    U->>A: Create Command "clean bin and obj under a folder"
    A->>A: shortlist APIs; draft C# against XTerminal.Extensibility (template + API summary)
    A->>S: compile (diagnostics only, nothing loaded)
    S-->>A: diagnostics (up to 3 fix rounds)
    A->>E: source + descriptor card (name, parameters, declared safety, analyzer warnings)
    U->>E: review, edit, Approve
    E->>S: save to data\commands\ai\CleanBuildOutput.cs, compile, load (provenance AiScript)
    S-->>U: block "New command: Clean Build Output" + Help + Try with Preview
```

Declared safety in a script **can't be verified** (in-process C# can do anything). AI-written
commands start untrusted: whenever the AI wants to run one, it asks, whatever the declared safety,
until the user marks it trusted. Status: Proposed - needs owner decision (AQ-32).

### 8.7 MCP (D-030)

| Direction | Design | Status |
| --- | --- | --- |
| Client | Configured servers (`settings.json` → `mcp.servers`). Their tools are offered to the assistant only, beside the four tools; they aren't typed commands (their names don't follow D-045). Each call is shown as a block ("assistant used *tool* from *server*") and needs approval unless the user allowlisted that tool; `readOnlyHint` counts only for servers the user marked trusted. | Decided (D-030); policy Proposed - needs owner decision (AQ-33) |
| Server | `xterminal-bridge mcp` bridges stdio to the control pipe and exposes the four tools (and optionally per-command schemas) with invoker = MCP client, under the same policy and RPC permissions. Off by default. | Decided (D-030); default Proposed - needs owner decision (AQ-33) |
| SDK | The MCP SDK must pass a licence check under D-011. | Decided (D-011) |

---

## 9. Extensibility

### 9.1 Layers (D-030, D-032)

| Layer | Contributes | Isolation | Load / unload | Status |
| --- | --- | --- | --- | --- |
| 1. Declarative packs (JSON + media) | Themes, aliases, library packs, keybinding sets, program profiles, completion data for external programs, pulse rules, layouts, settings defaults | None needed; never code | Hot reload | Decided (D-030): first version |
| 2. Out-of-process extensions over `xtp/1` = **the IDE control API** | Commands (descriptor JSON), completion, previews, undo tokens, items with declarative views, pulses, notifications. No live UI. | Separate process; clearest GPL boundary | Started on first use; restarted with backoff | Decided (D-030): first version |
| 3. In-process plugins | Everything modules can do: commands, value types, item types, views, panels, status items, settings, providers, undo actions | None; full trust (D-032 warning) | Startup manifest scan; lazy assembly load; non-collectible; restart to update; `--safe-mode` disables | Decided (D-032); timing Proposed - needs owner decision (AQ-34) |
| 4. C# script commands | Commands, value types, item types, aliases (no UI) | None; full trust | Collectible load context; hot reload on save | Decided (D-030, D-047); timing and mechanism Proposed - needs owner decision (AQ-34, AQ-35) |
| MCP | AI tools in and out | Process | n/a | Decided (D-030) |

**Timing.** D-030 says layers 3 and 4 come "later". D-032 makes built-ins use the layer-3 API, and
D-047/D-050 make scripts central. This design therefore:
- builds and uses the **plugin API from day one** (built-ins compile against it; it carries a
  *preview* label);
- keeps third-party loading of layers 3 and 4 in the "later" slot D-030 gives them, with script
  commands as the **first** later item (D-050's AI-written commands depend on them);
- asks the owner whether to bring scripts forward (AQ-34).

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
    IModuleBuilder AddAliases(string resourceName);
    IModuleBuilder AddProgramProfiles(string resourceName);
    IModuleUiBuilder? Ui { get; }                             // null when headless: views, panels, status items
}
```

| Rule | Design | Status |
| --- | --- | --- |
| Folder | `data\plugins\<id>\plugin.json`: `{ id, version, apiVersion, targetFramework, entry, displayName, publisher }` plus the assembly and private dependencies | Decided (D-032: plugins folder) |
| Isolation | One `AssemblyLoadContext` per plugin with `AssemblyDependencyResolver`. Shared assemblies (`Extensibility`, `Extensibility.UI`, Avalonia, `Microsoft.Extensions.*.Abstractions`) always resolve from the default context so types unify. | Decided (D-032) |
| Compatibility | Same API major, minor ≤ host; `targetFramework` not newer than the host runtime; otherwise listed as incompatible with the reason. | Decided (D-032: versioned API) |
| Lifecycle | Not collectible (UI objects make unloading unreliable): update or removal takes effect after a restart. Manifests read at startup; assemblies load on first use of a command, view or panel, using the descriptor cache. | Proposed - needs owner decision (AQ-35) |
| Failure | A command exception fails only its block. A plugin that throws during `Register` is disabled with a notification; the app still starts. | Decided (D-032: no crash isolation) |
| Trust | First load shows the full-trust warning and records consent; provenance Plugin. | Decided (D-032) |
| Licence | In-process plugins are a combined work under GPL-3.0; the plugin guide says so. Out-of-process extensions are the route for other licences. | Decided (D-032, D-011) |
| Distribution | Drop a folder in, or `Install Plugin <zip or folder>`; no gallery; manual updates like the app (D-031). | Proposed - needs owner decision (AQ-35) |

### 9.3 Script commands (D-047)

| Aspect | Design | Status |
| --- | --- | --- |
| Format | Ordinary `.cs` files in `data\commands\` (AI-written in `data\commands\ai\`) with command classes using the same attributes and base types as plugins. No new dialect, no top-level script syntax: one model from a 20-line script to a plugin. | Decided (D-047) |
| Compile | `Microsoft.CodeAnalysis.CSharp` compilation into an assembly, **not** `CSharpScript` (each evaluation leaks an assembly, roslyn#41722). References: runtime reference assemblies, `Extensibility`, installed plugins' public assemblies. | Proposed - needs owner decision (AQ-35) |
| Load | One **collectible** `AssemblyLoadContext` per file. On change: recompile, swap the registration; the old context unloads when no running block references it; a weak-reference check logs contexts that fail to unload (spike S-06). | Proposed - needs owner decision (AQ-35) |
| Cache | `data\cache\scripts\<hash>.dll`, keyed by source hash, API version and compiler version. Startup never loads Roslyn when nothing changed. | Proposed - needs owner decision (AQ-35) |
| Packages | No NuGet references in v1 (would need restore). Scripts needing packages become plugins. | Proposed - needs owner decision (AQ-35) |
| Errors | Compile errors produce a notification and a `Show Script Errors` block of clickable `Diagnostic`s. | Proposed - needs owner decision (AQ-35) |
| Authoring | `Create Command <Name>` creates the file plus a `commands.csproj` referencing the `XTerminal.Extensibility` package, for IntelliSense in any editor. xTerminal compiles the sources itself; a script folder can become a plugin unchanged. | Proposed - needs owner decision (AQ-35) |
| Calling commands | `ctx.Commands.RunAsync(bound)`; root invoker inherited (section 3.8) | Proposed - needs owner decision (AQ-06) |
| C# REPL (D-009, lower priority) | Not a script command (stateful submissions). Later, as an out-of-process REPL host so Roslyn scripting's leak ends with that process. | Proposed - needs owner decision (AQ-52) |

```csharp
// data\commands\CleanBuildOutput.cs
[Command("Clean", "BuildOutput", Safety = Safety.Modifies,
         Summary = "Moves bin and obj folders under a folder to the Recycle Bin.")]
public sealed class CleanBuildOutput : Command<FileEntry>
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

**One protocol, two roles.** `xtp/1` is JSON-RPC 2.0 with LSP-style framing, over stdio for
extensions xTerminal starts and a named pipe for clients that connect (an IDE, the MCP bridge).
"Extension" and "control client" are capability sets declared in `initialize`, so the IDE door and
the extension system can't drift apart. Library: StreamJsonRpc (MIT) with the System.Text.Json
formatter and source-generated contexts. Messages are **domain DTOs** (descriptors, BoundCommand
data, items), never mirrors of internal objects.

| Method / notification | Direction | Purpose |
| --- | --- | --- |
| `initialize` / `initialized` / `shutdown` | both | Protocol version, capabilities, identity, token |
| `registry/registerCommands`, `…/registerItemTypes`, `…/registerViews`, `…/registerAliases` | peer → host | Contribute descriptors |
| `command/execute { invocationId, commandId, args, here, mode }` | host → extension | Run a contributed command (mode Run or Preview) |
| `command/preview`, `command/undo { token }`, `completion/provide`, `valueType/validate` | host → extension | Preview, undo, completion, validation |
| `result/items`, `result/progress`, `result/message` | extension → host | Stream results, keyed by invocation id |
| `user/ask`, `user/confirm` | extension → host | Inline prompts in the block |
| `registry/query`, `parse/explain`, `completion/get` | peer → host | Discovery and language services (an IDE can highlight xTerminal commands) |
| `session/list`, `session/create`, `session/run { text or commandId+args }`, `session/cancel` | client → host | Control API: open sessions, run commands |
| `block/get`, `block/items` (paged), `block/subscribe` → `block/event` | client ↔ host | Structured results and the same block events the UI consumes |
| `events/subscribe` | client → host | The status stream (M7) |
| `pulse/raise`, `notify` | peer → host | Edge pulse, notifications (D-017) |
| `$/cancelRequest` | both | Cancellation |

**Permission model** (D-030 requires one from day one). Permissions govern what a peer can do
*through xTerminal*; an extension process already has the user's OS rights, and the docs say so.
Status: Proposed - needs owner decision (AQ-33).

| Permission | Grants | Extension default | Control client default |
| --- | --- | --- | --- |
| `commands.contribute` | Register commands, views, aliases | Granted at install (manifest) | Denied |
| `session.read` | Read blocks, items, history (may include sensitive output) | Ask on first use | Ask on first connect |
| `session.run.readonly` | Run trusted ReadOnly commands without per-call approval | Ask | Ask |
| `session.run` | Request any command; non-ReadOnly goes through approval like the AI | Ask | Ask |
| `session.create` | Open sessions | Denied | Ask |
| `ui.prompt`, `ui.notify` | Inline prompts (own commands only); pulses and notifications | Granted | Denied / Ask |
| `settings.read` | Read settings (never secrets) | Denied | Ask |

- Grants are stored per peer id and shown in `Show Extensions` and `Show Connections`. Destructive
  and elevated commands always ask, whatever the grants.
- **Transport:** the control pipe exists only while the control API is enabled (off by default,
  AQ-33); current-user ACL; pipe name and a random token in `data\run\control.json`, which
  `initialize` must present. The same pipe serves second-instance forwarding (section 5.1) with a
  minimal built-in grant.
- **Extension manifest** (`data\extensions\<id>\extension.json`): id, version, `protocol: "xtp/1"`,
  launch command, declared commands (so palette and completion know them before the process
  starts), requested permissions. A crashed extension's running blocks fail with a clear error.

### 9.5 Versioning and compatibility

| Contract | Scheme | Promise | Enforcement | Status |
| --- | --- | --- | --- | --- |
| `XTerminal.Extensibility` (+ `.UI`) | SemVer on its own line ("API 1.4"); *preview* until third-party loading ships | Minors only add; a major may break after one major of `[Obsolete]`; `[Experimental("XT0xxx")]` for unstable APIs | PublicApiAnalyzers, SDK package validation against the last shipped API, a compat test loading a plugin built against the oldest supported minor | Decided (D-032); details Proposed - needs owner decision (AQ-34) |
| `xtp` protocol | Integer major in `initialize` + capability flags | Additive within a major; unknown fields and notifications ignored; host supports current and previous major | JSON Schema; one contract suite against the in-process adapter and a real out-of-process sample extension | Decided (D-030) |
| Command ids, item type ids, value type names | Stable strings | Never reused; renames keep the old id as an alias | Registry tests | Proposed - needs owner decision (AQ-03) |
| Packs, settings, `programs.json`, aliases, layouts | `$schema` + version | Additive; breaking changes migrated on load | Schema and migration tests with old fixtures | Decided (D-019, D-030) |
| Saved data (history, sessions, journal, library) | Format version per file | Migrated forward; never silently dropped | Fixture tests | Proposed - needs owner decision (AQ-43) |
| Helper IPC, MSBuild logger | Versioned with the app | Shipped together; logger tolerates older SDKs | Integration tests | Proposed - needs owner decision (AQ-24) |
| .NET runtime | Pinned per release (D-029); move to .NET 12 LTS soon after it ships | Plugins built for net11.0 keep loading on a newer host | Manifest TFM check | Proposed - needs owner decision (AQ-34) |

Rules for API authors: prefer abstract base classes and records with `init` over interfaces that
plugins implement; add interface members only as default members; never change an enum value's
meaning; expose no third-party types beyond section 2.3 rule 5.

### 9.6 Naming guidelines (D-045, D-049, D-053)

**Approved verbs (initial draft; Proposed - needs owner decision, AQ-48):**

| Verb | Meaning | Synonyms to avoid |
| --- | --- | --- |
| `Show` | Display state, contents or a collection (read-only) | Get, List, View, Print, Display |
| `Find` | Search by criteria | Search, Locate, Grep, Query |
| `Open` | Open in the default app, editor or a panel | Launch |
| `Navigate` | Change Here (D-053) | Go, Cd |
| `Create` | Make something that didn't exist | New, Make, Mkdir, Init |
| `Copy` / `Move` / `Rename` | As in a file manager | Duplicate, Clone (for files) |
| `Delete` | Destroy a thing (Recycle Bin by default for files) | Erase, Rm, Del, Remove (for files) |
| `Add` / `Remove` | Put into / take out of a container without destroying it (`Add Package`) | Insert, Attach, Detach |
| `Save` / `Discard` | Keep / throw away pending changes (`Save Changes` = commit) | Commit, Revert, Reset |
| `Switch` | Make another variant current (`Switch Branch`) | Checkout |
| `Stage` / `Unstage`, `Pull` / `Push`, `Stash` | git tasks where the tool word is the common English word (D-049 allows a tool word when a task word would be ambiguous); the owner picks the final git names | n/a |
| `Build` / `Clean` / `Publish` / `Restore` | Build-system tasks | Compile, Make |
| `Run` / `Watch` / `Start` / `Stop` / `Restart` | Execution and long-running things | Execute, Exec, Launch, Kill |
| `Install` / `Update` / `Uninstall` | Machine-level software | Upgrade, Setup |
| `Compare` | Show differences | Diff |
| `Set` / `Reset` / `Edit` | Change, restore or edit a value | Configure, Config |
| `Import` / `Export` | Data in and out | Load, Dump |
| `Undo`, `Help`, `Ask`, `Explain`, `Trust` | xTerminal itself | n/a |

| Element | Rule | Analyzer |
| --- | --- | --- |
| Verb | From the approved list; packs and plugins can add verbs, with a warning | XT0101 |
| Noun | PascalCase, declared singular (plural accepted), no abbreviations, tool words only when the task word is ambiguous (D-049) | XT0102 |
| Short form | `DefaultForVerb` only when the verb alone stays clear (D-053); one per verb | XT0103 |
| Options | Whole PascalCase words; positive booleans (`IncludeHidden`, not `NoHidden`); no single letters; not a role word | XT0104 |
| Safety | Every command declares `Safety`; modifying commands need a preview path | XT0105 |
| Summary | Every command, parameter and item type has one (help, completion, AI) | XT0106 |
| Item types | Serializable shape and a stable id | XT0201 |

---

## 10. Cross-cutting concerns

### 10.1 Settings (D-019, D-040, D-056)

| Aspect | Design | Status |
| --- | --- | --- |
| Files | Shipped defaults in `app\defaults\` (read-only, replaced on upgrade). The user's `data\settings.json` holds **overrides only**. Keybindings, aliases, program profiles, layouts and the allowlist have their own files next to it so the main file stays readable; all are hot-reloaded and packable. | Decided (D-019, D-040); split Proposed - needs owner decision (AQ-43) |
| Format | JSON with comments and trailing commas, System.Text.Json source-generated contexts | Decided (D-019) |
| One source of metadata (D-056) | Every setting is declared once in a typed section with attributes: type, default, range, description, category, live-preview flag. A **settings registry** (the same pattern as commands) feeds the settings panel, the published JSON schema, palette and settings search, generated docs and the AI's read-only view of settings. Plugin sections live under `plugins.<id>` with their own schema fragments. | Decided (D-056); mechanism Proposed - needs owner decision (AQ-43) |
| Visual values | Every colour, size, radius, blur, density and motion value is a theme token, never hard-coded (D-056). | Decided (D-056) |
| Hot reload | File watcher (debounced) → parse → validate → swap an immutable snapshot → `ISettingsSection<T>.Changed`. An invalid edit keeps the last good snapshot and shows a notification with the line number. | Decided (D-019) |
| Settings panel (R-017) | Generated from the registry: grouped, searchable, live preview of looks (D-056). Writes go through a small **comment-preserving JSON patcher** that edits only the changed value span (STJ doesn't round-trip comments). Every setting is also reachable from the palette (`Set …`). | Decided (D-019, D-056); patcher Proposed - needs owner decision (AQ-43) |
| Secrets | Never stored in settings. A platform secret-store seam (DPAPI) if credentials are ever needed. | Proposed - needs owner decision (AQ-50) |

### 10.2 Persistence and the data folder (D-040)

```
xTerminal\                              (%LOCALAPPDATA%\Programs\xTerminal, per-user)
  app\                                  binaries, defaults, helpers, MSBuild logger: replaced on upgrade
  data\                                 preserved on upgrade; uninstall asks before deleting
    settings.json  keybindings.json  aliases.json  programs.json  allowlist.json  settings.schema.json
    layouts\       named layouts (D-055)
    sessions\      restore state: open layout, sessions, Here, navigation stacks, environment overlays
    history\       history.jsonl
    library\       user entries, imported packs, AI-saved entries (JSON, D-018)
    undo\          journal.jsonl, blobs\
    commands\      script commands (*.cs), ai\
    plugins\<id>\  extensions\<id>\  packs\<id>\
    models\        GGUF files (relocatable)
    logs\          app-*.log, elevated.log
    cache\         descriptors\, scripts\, blocks\ (spill), nuget\ (completion)
    run\           control.json (only while the control API is enabled)
```

| Store | Format | Status |
| --- | --- | --- |
| History, undo journal, library | JSONL / JSON with in-memory indexes; compacted at startup above a size limit. No SQLite (no native dependency). | Proposed - needs owner decision (AQ-43) |
| Command library (D-018) | One search index over user snippets, the built-in curated library (written in descriptive syntax), community cheat sheets (licence-checked per source; their shell-style lines resolve through aliases or `Run`), history and AI-saved entries, each with a source label. Entries are canonical command templates with typed placeholders, validated against the registry. "Save to Library" on any block. Import/export as packs from the settings panel. | Decided (D-018: sources, one index, local storage, import/export); entry format Proposed - needs owner decision (AQ-43) |
| Session restore (D-024) | Always: the active layout, its panels, sessions with Here, navigation stacks and environment overlays. Optional (setting, off by default): block results and chat, capped, with the same redaction as history. Written on change, debounced. | Decided (D-024: session restore); content Proposed - needs owner decision (AQ-42) |
| Caches | Rebuildable; safe to delete | Proposed - needs owner decision (AQ-43) |

### 10.3 Logging and diagnostics

| Element | Design | Status |
| --- | --- | --- |
| Logging | `Microsoft.Extensions.Logging` abstractions with a small rolling file sink in `data\logs`; one logger scope per module and plugin | Proposed - needs owner decision (AQ-43) |
| Metrics | `EventSource` counters: keystroke-to-paint, parse time, command start latency, items/s, queue lengths, frame times, process-host throughput, so standard .NET tools work on xTerminal itself | Proposed - needs owner decision (AQ-44) |
| Commands | `Show Log`, `Show Diagnostics` (versions, startup phases, modules, plugins and extensions with load times, registry conflicts, helper and model state, missing tools such as git), `Export Diagnostics` (redacted zip) | Proposed - needs owner decision (AQ-48) |
| Network touch points | Model downloads, NuGet search, MCP servers, optional update check: listed in the docs and in `Show Diagnostics` | Proposed - needs owner decision (AQ-49) |

### 10.4 Security

| Topic | Design | Status |
| --- | --- | --- |
| AI approval | Section 8.4 | Decided (D-012, D-038, D-052) |
| Other invokers | Section 3.8; RPC permissions section 9.4 | Proposed - needs owner decision (AQ-06, AQ-33) |
| Secrets | `Secret` type and `[Sensitive]`; masked stdin and secret answers never stored; user-editable redaction patterns (tokens, `password=`, connection strings, `--password` values in `Run` tails) applied before history, session files, logs and AI context; history exclusion patterns | Decided (D-038: no-echo input never recorded); rules Proposed - needs owner decision (AQ-50) |
| Build logs | Binlogs opt-in and deleted after reading (they hold environment variables) | Proposed - needs owner decision (AQ-29) |
| Links | Ctrl+click opens; target shown first | Decided (D-038) |
| Images | Size and pixel caps before decoding | Proposed - needs owner decision (AQ-45) |
| IPC | Three separate pipes with minimal surfaces: child channel (askpass/edit, per-block tokens, job-membership check), control pipe (ACL + token + permissions), elevated pipe (PID checks + nonce) | Proposed - needs owner decision (AQ-24) |
| Elevation | Separate helper, fixed catalog, everything logged, idle exit, main app never elevated | Decided (D-052) |
| Plugins and scripts | Full-trust warning; provenance floor for AI auto-run; `--safe-mode`; library packs never execute embedded generators (navi-style `$ var:` lines are not run) | Decided (D-032); rest Proposed - needs owner decision (AQ-32) |
| Unsigned elevated helper in a user-writable folder | Same-user malware could replace it before a UAC prompt. The app checks the helper's hash (embedded at build) before launch; the fixed catalog limits what even the genuine helper can do; documented in SECURITY.md; revisit with signing (D-042). | Proposed - needs owner decision (AQ-25) |
| VT-specific D-038 items | OSC 52, DECRQCRA and Kitty graphics no longer apply: nothing is interpreted (D-044) | Proposed - needs owner decision (AQ-47) |

### 10.5 Accessibility (D-038)

Status: reduce motion and the high-contrast theme are Decided (D-038, D-054); real-control peers instead of D-038's custom terminal peer (AQ-47), the announcer and the key assignments are Proposed - needs owner decision (AQ-17).

- Blocks, items, tables, trees and panels are real Avalonia controls with automation peers; no
  custom grid peer. Blocks are named "*command*, *status*, *summary*"; items expose their columns.
- The status stream feeds a **live-region announcer** ("Build Project failed, 3 errors"), with
  configurable verbosity; the interpretation strip is readable.
- Long captured text needs a text-range provider; whether Avalonia offers one is unconfirmed
  (spike S-09).
- Keyboard paths for everything: blocks (Ctrl+Up/Down), items (arrows), actions (Ctrl+., Shift+F10,
  Menu key), palette, panels (F6 cycles), HUD windows (global hotkey, palette focus rules).
- Reduce motion turns pulses, GIFs and animations down to minimal (D-038, D-054). High-contrast
  theme built in. Text zoom applies everywhere. Strong glass keeps a minimum tint behind text so
  contrast never drops below accessibility levels (D-054).

### 10.6 Performance targets, redefined (D-022)

Same machine as D-022; AI excluded. Status: Proposed - needs owner decision (AQ-44).

| Metric | Target |
| --- | --- |
| Warm start to input ready | < 500 ms (kept). Roslyn, the AI backend and plugin assemblies are never on the startup path. |
| Keystroke to painted input with highlighting and strip (Performance mode) | < 16 ms median, < 33 ms p99 |
| Parse + classify per keystroke | < 2 ms |
| Completion popup from in-memory sources | < 50 ms; slow sources stream in |
| Enter to block visible with header | < 50 ms |
| In-process command start overhead (bind + policy + block) | < 5 ms; first item painted < 50 ms |
| Captured output | 50 MB/s ingest without UI freeze; Stop visibly takes effect < 300 ms; tree gone within the ladder timeout |
| Large result | 1M-row table scrolls at 60 fps (virtualized); memory bounded by spilling |
| `Show Files` on 10k entries | First items < 100 ms; complete < 1 s |
| `Show Changes` on a 10k-file repo | First items < 300 ms (spike S-12); status-bar refresh never blocks input |
| Cooperative cancellation of built-ins | < 200 ms |
| Idle memory (one session, 500 blocks, AI and Roslyn not loaded) | < 150 MB (kept) |

### 10.7 Testing strategy

Replaces the VT-conformance, golden-screen and shell-integration lines in `process.md`.
Status: Proposed - needs owner decision (AQ-46).

| Layer | Tests | Runs |
| --- | --- | --- |
| Language | Table-driven golden tests: input → tokens, classes, candidates, bindings, completion, diagnostics (every example in section 4.4). Round-trip `Parse(ToCanonicalText(b)) == b`. Fuzzing: no throws, bounded time. | Windows and Linux, every PR |
| Registry validation | Every built-in descriptor: naming rules, summaries, safety, a preview path, flat AI schemas within the llama.cpp subset, alias targets exist, `Format`/`Parse` round-trip | Every PR |
| Commands | Through a test host: fake file system behind `IFileQueries`, effect recorder behind `IEffects` (checks that Preview performs **no** writes and that undo restores snapshots), scripted fake process runner | Every PR |
| Engine | Runner pipeline with fake commands; bind-time snapshot rules; approved-plan guard; undo preconditions; policy matrix per invoker and provenance as a decision table | Every PR |
| Process host | Pipeline tests on recorded raw bytes (`\r` progress, prompts without newline, mixed encodings, escapes to strip). Windows integration with a purpose-built child program: prompts, ignores Ctrl+C, spawns grandchildren, opens `CONIN$`, writes OEM bytes; verifies job cleanup, the ladder, console-window mode, `.cmd` refusals | Pipeline every PR; integration every PR on Windows runners |
| Wrappers | git: parser fixtures plus real temporary repos (hooks, conflicts, renames, non-ASCII paths). dotnet: recorded logger streams, fixture projects for the logger route and its fallback, MTP and VSTest runs, package list/search | Fixtures every PR; real tools nightly against the latest SDK |
| Protocol | One contract suite against the in-process adapter and an out-of-process sample extension; all messages validated against the JSON Schema | Every PR |
| API compatibility | PublicApiAnalyzers, package validation, oldest-minor plugin load test | Every PR |
| Scripting | Compile/load/unload cycles with weak-reference leak checks; cache invalidation | Every PR |
| UI | Avalonia.Headless: view snapshots, virtualization, keyboard flows, automation names, Tiled/HUD layout round-trips | Every PR |
| AI | Fake `IChatClient` for orchestration, shortlist, retries and approval; offline eval set (request → expected canonical command) with the real model, reported, not gating | PR / nightly |
| Security | Secrets never reach history, logs, session files or AI context; elevated catalog rejects unknown operations and wrong clients; child-channel tokens can't reach other blocks | Every PR |
| Architecture | Dependency rules of section 2.3 | Every PR |
| Performance | BenchmarkDotNet for parser, completion, text pipeline, result buffer; startup and keystroke-latency harness (D-022 consequence) | Nightly, trends kept |

### 10.8 Packaging (D-005, D-029, D-031, D-040, D-042)

| Aspect | Design | Status |
| --- | --- | --- |
| Build | Self-contained ReadyToRun, untrimmed (plugins); composite R2R evaluated by measurement. Helpers NativeAOT. AI natives ship in `app\` but load only when AI is enabled; models never in the installer. | Decided (D-005, D-029; models not bundled: D-010); composite R2R, native loading and helpers Proposed - needs owner decision (AQ-24, AQ-44) |
| Installer | Per-user into `%LOCALAPPDATA%\Programs\xTerminal` with `app\` and `data\`; Start menu entry; uninstaller that asks before deleting `data\`; optional "Open xTerminal here" (`--here <path>`, forwarded to the running instance). Upgrades replace `app\` only. Unsigned; README explains SmartScreen. | Decided (D-031, D-040, D-042); tool Proposed - needs owner decision (AQ-49); `--here` forwarding (AQ-19) |
| Updates | Manual (D-031). A `Check For Updates` command instead of any background check. | Decided (D-031); command Proposed - needs owner decision (AQ-49) |

---

## 11. Cohesion map

### 11.1 Original notes (docs/notes/original-notes.md) and requirements

Mechanism codes from section 1.4: M1 registry, M2 language, M3 runner and policy, M4 value and item
types, M5 effects, M6 sessions and blocks, M7 status stream, M8 prompt service, M9 process host and
profiles, M10 module API and packs.

| Original note | Requirement | Realised by | Reuses |
| --- | --- | --- | --- |
| GPU Acceleration | R-001 | Avalonia 12's GPU-composited rendering (D-013); no grid renderer (D-044); virtualized blocks and views; frame-batched streaming | M6 |
| WindowsML powered AI assistant (Gemma4:E2B or lighter) | R-002 | LLamaSharp + Gemma 4 E2B GGUF behind `IChatClient` (D-010); Windows ML as a later backend; model manager; four-tool command-line mode | M1, M2, M3, M6, M8 |
| Searchable command library | R-003 | One index over D-018's five sources; entries are command templates with typed placeholders; palette and library panel | M1, M2, M4, M10 |
| Colored edge pulse notification and status effects | R-004 | Pulse service over the status stream; status items; notification history panel. No shell integration needed (R-004's old dependency is gone). | M7, M6 |
| Dark, modern, sleek, glassy transparency | R-005 | Dark-only theme tokens (D-054), Performance/Glass (D-014), strong in-app glass with legibility tint, HUD mode (D-055) | M10 |
| Cross platform, performant, modular | R-006, R-007, R-008 | Platform seams (2.5) with Linux CI for the core; targets (10.6); assembly rule and interfaces (2.1, D-048) | M9, M10 |
| R2R or NativeAOT | R-009 | R2R self-contained app with JIT for plugins and scripts (D-005, D-029); AOT-clean `Extensibility` and `Processes`; NativeAOT helpers | n/a |
| C#/.Net | R-010 | net11.0 throughout; commands and scripts are C# (D-047) | M10 |
| Tab completion | R-011 | Completion from descriptors and value types, by grammar position (4.6) | M1, M2, M4 |
| Tabs and panes | R-012 | Panels tiled with splits and tab stacks; command sessions are panels (D-055) | M6 |
| Inline and background images, gifs, and video | R-013, R-014, R-015 (dropped, D-021) | `ImageResult` + SkiaSharp view; background image/GIF theme layer; no video | M4, M10 |
| Configurable UI: centred with extras around, or floating | R-016 | Panel host: Tiled layouts and HUD mode (D-055), named layouts | M6, M10 |
| In app settings panel | R-017 | Generated from the settings registry, comment-preserving writes, live preview (D-019, D-056) | M1, M10 |
| File menu | R-018 | Compact menu button generated from registry categories (D-016) | M1 |
| Syntax highlighting | R-019 | Input: token classes from the parse; results: code and diff views; captured text: D-026 detectors only | M2, M4 |
| Git integration | R-020 | git wrapper (all seven D-020 items), status item, live panels, askpass/edit bridge | M1, M4, M5, M8, M9 |
| Support for custom commands/extensions | R-021 | Packs, `xtp/1` extensions, plugins, script commands, AI-written scripts, MCP | M1, M10 |
| .Net integration and future IDE integration | R-022, R-023 | .NET wrapper (D-009 priorities), Explain on diagnostics and tests; embeddable core and `xtp/1` control API (D-007) | M1, M4, M6, M9 |

### 11.2 Decisions and ideas

| Decision or idea | Realised by | Reuses |
| --- | --- | --- |
| Self-descriptive syntax, shortest form (D-045, D-053) | Grammar, approved verbs, analyzers, default nouns | M1, M2 |
| Teaching aliases (D-049) | Alias table, `typed → Canonical` header, completion, runner-up | M1, M2, M10 |
| Result actions (D-050) | Subject value type `TryConvertFrom` | M1, M3, M4 |
| Undo and preview (D-050) | Effects service, fidelity levels, journal of inverse actions | M3, M5 |
| Parallel commands (D-050) | Block per task, bind-time snapshots, concurrency keys | M3, M6 |
| AI-written commands (D-050) | Scripting + review card + untrusted provenance | M1, M3, M10 |
| Elevation (D-052) | Elevated helper catalog via `ctx.Effects.Elevated` | M3, M5, M9 |
| Navigate and Here (D-053) | Session-state command, Here chip, navigation stack | M2, M6 |
| Palette first (D-016) | Registry + search index | M1, M2 |
| Panels, Tiled and HUD (D-015, D-055) | Layout model, two hosts, live views | M3, M4, M6 |
| Edge pulse (D-017) | Status stream rules | M7 |
| Command library (D-018) | Search index, templates, placeholders in the input editor | M1, M2, M4 |
| Settings (D-019, D-056) | Settings registry, theme tokens, hot reload | M1, M10 |
| Input editor (D-023) | Section 4.9 | M2, M4 |
| Session restore (D-024) | Session store, layouts | M6, M10 |
| Themes and fonts (D-025, D-054) | Token packs, scheme import, Fluent icons | M10 |
| AI capabilities (D-008), safe commands (D-012, D-038) | Context from blocks; four tools; policy with provenance floor | M1, M2, M3, M6 |
| No remote (D-051) | `ssh` routed to a console window by its profile | M9 |
| Project awareness, smart CLI, rich output (ideas/dotnet-integration.md) | `Show Project`, status item, `--cli-schema` completion, `Diagnostic`/`TestResult` items, clickable stack frames | M1, M4, M9 |
| `dotnet new` template completion | `Create Project` with a template value type (data source to verify) | M4 |
| `dotnet watch` status effect | `Watch Project` status item (text lines, flagged fragile) | M7, M9 |
| C# REPL; C# scripts as commands | REPL later out-of-process (AQ-52); scripts are layer 4 | M10 |
| C# as configuration language | Not adopted: settings are JSON (D-019) | n/a |
| dotnet-counters/trace panels, EF Core, user-secrets, binlog summary | Later wrapper modules | M1, M4 |

### 11.3 Stale wording: proposed revisions (AQ-47)

| Decision or doc | What is stale | Proposed revision |
| --- | --- | --- |
| D-007 | "terminal core (PTY + VT emulation + buffer)", "terminal view" | The embeddable core is the command engine + session model; the reusable control is the session panel |
| D-008 | "read the visible screen and the scrollback" | Read the session's structured blocks |
| D-013 | Grid renderer and its swappable interface; grid accessibility peer; terminal IME surface | Avalonia stays; no grid; blocks are controls; IME comes from the input editor control |
| D-017 | Bell event | Reassign the purple slot (AQ-38) |
| D-018 | "filled in by the input editor (D-002)" | xTerminal's own input editor (D-023) |
| D-022 | Output-flood, scrollback and grid metrics | Section 10.6 (AQ-44) |
| D-024 | Profiles (shell presets) | Dropped; named layouts and session restore (AQ-41) |
| D-025 | "the terminal grid needs a monospaced font" | Font placement per section 6.7 (AQ-39) |
| D-026 | Detectors over all output | Detectors only on captured text; structured items need none |
| D-038 | OSC 52, DECRQCRA, Kitty graphics; "terminal text" accessibility | Remove; accessibility via real controls |
| D-030 | Layer timing | AQ-34 |
| D-033 / roadmap | M0-M2 assume a terminal | Slices in section 12.3 (AQ-46) |
| process.md | VT conformance, golden screens, shell-integration tests | Section 10.7 (AQ-46) |
| requirements.md | R-004 "needs shell integration"; R-011, R-013, R-019 notes | Reword as in section 11.1 |

---

## 12. Risks and mitigations

### 12.1 Risks

| Risk | Impact | Mitigation |
| --- | --- | --- |
| English-like syntax is easy to read but hard to write (AppleScript) | Users fight the command line | Strict small grammar; interpretation strip on every keystroke; chooser instead of guessing; aliases; AI fills the input; golden tests from real transcripts early |
| Ambiguity grows as plugins add commands | Short forms change meaning | Canonical storage everywhere; default-noun ownership; ambiguous lines never auto-run; conflict report in `Show Diagnostics` |
| Teaching aliases mislead (`git status -sb` isn't `Show Changes`) | Wrong results | Exact patterns; unmapped arguments run the real program with an explanation |
| Captured programs hang on invisible `CONIN$` prompts | Stuck blocks | Profile env hooks, askpass and edit bridge, `GIT_TERMINAL_PROMPT=0`, "Waiting for input?", Stop always works (job), "Re-run in console window" |
| Graceful Ctrl+C for children unverified | Rough cancellation | Spike S-02; fallbacks CTRL_BREAK, then job termination |
| Tools behave differently without a TTY (`npx` assumes `--yes`) | Unexpected changes, especially by the AI | Profile notes shown on approval cards; un-wrapped programs always need AI approval unless matching a read-only pattern |
| Loss of colour in captured output disappoints | Cosmetic | Wrappers give rich native views for daily tools; N-04 stays an owner question |
| Effects-based preview runs a command twice | Cost on large operations; logic that diverges between modes | Queries are cheap and real; the approved-plan guard catches divergence; Described/Invocation levels for commands that can't preview exactly |
| Wrapper scope creep (D-046) | Schedule | Short first list (AQ-27); captured fallback always works; one module per wrapper; tier-2 formats keep each small |
| Tool formats change (MSBuild events, MTP, `--format json`) | A wrapper breaks on a new SDK | Version checks; canonical-line fallback; nightly tests against the latest SDK |
| git per-query process cost | Slow status bar | Debounce; one query feeds status bar and panel; spike S-12; a read-only library path later behind the same parser interface |
| Roslyn footprint and unload leaks | Memory, startup | Lazy load, compile cache, reference-counted unload with leak logging (S-06) |
| Small local model is weak at choosing commands | Poor AI help | Four tools, shortlist, grammar constraints, retries on bind errors, canonical-text approval, eval set, optional larger backends |
| Avalonia 12 on net11.0, R2R, AvaloniaEdit unverified | Platform risk | Spike S-08 before feature work |
| HUD mode costs latency or misbehaves across monitors | Feature quality | Glass-or-tint choice (AQ-37); one focus tracker; HUD after Tiled in the slices |
| Public API churn before it settles | Plugins break | Preview label until third-party loading; built-ins use it daily; `[Experimental]`; package validation |
| Out-of-process model drifts from in-process | "Same model" claim fails; IDE API decays | Serializable descriptors canonical; one contract suite on both transports; sample extension in CI |
| Self-declared safety of plugins, scripts, AI code | AI auto-runs something harmful | Provenance floor; classifiers only raise; destructive and elevated always ask |
| Unsigned elevated helper in a user-writable folder | Same-user malware could hijack a UAC prompt | Hash check before launch; fixed catalog; SECURITY.md; revisit with signing |
| In-process plugins and scripts are full trust | Crashes or misuse | Warnings, `--safe-mode`, per-module error attribution, out-of-process layer for risky code |
| Large results consume memory | Freezes | Caps with spill to disk; virtualization |
| One process: a crash takes every panel | Lost work | Debounced session store, persisted journal, job objects kill children |
| .NET 11 is STS | Runtime support ends | Planned .NET 12 LTS move (AQ-34) |
| Libraries not yet licence-checked (table control, editor, MCP SDK, installer, TextMateSharp) | GPL conflict | Check each under D-011 before adoption; THIRD-PARTY-NOTICES |
| Pressure to add a terminal "just for one program" | Vision erodes | Console hand-off covers it outside the app; editable profiles; the principle restated in the plugin guide |

### 12.2 Spikes (each has a fallback)

| # | Question | If it fails |
| --- | --- | --- |
| S-01 | Under `CreateNoWindow`, does git without askpass hang on `CONIN$`, and does `GIT_TERMINAL_PROMPT=0` turn that into a fast failure? Do console grandchildren stay windowless? | Route affected programs to the console window; extend profiles |
| S-02 | Does `ctrl-signal` (CTRL_C to group 0 of the child's own console) stop `dotnet run`, `npm run dev` and `python`, reaching only that tree? Do `StartSuspended` + per-command job + resume work nested under `KillOnParentExit`? | `CreateNewProcessGroup` + CTRL_BREAK; else close stdin → job kill; own `CreateProcess` P/Invoke with `CREATE_SUSPENDED` |
| S-03 | Does Win32-OpenSSH honour `SSH_ASKPASS_REQUIRE=force` without a console? Do GCM dialogs parent to the app window? | Route the affected git operations to the console window |
| S-04 | What bytes do `cmd /c dir`, a .NET console app and Python write for non-ASCII names under `CreateNoWindow`? | Per-program encoding entries |
| S-05 | Console-window mode with Windows Terminal as default terminal: exit code and job membership preserved? | Use the `hold` wrapper's exit code relayed over the child channel |
| S-06 | Roslyn compile → collectible load context → unload actually frees memory? Compile latency and Roslyn size? | Restart prompt after N reloads; rely on the cache |
| S-07 | Which TFM can every supported SDK load for the MSBuild logger? Central vs distributed logger behaviour with worker nodes? | Canonical diagnostic lines; replay a binlog after the build |
| S-08 | Avalonia 12 on net11.0, self-contained R2R: startup, memory; AvaloniaEdit and TextMateSharp on Avalonia 12; a virtualizing table control at 1M rows; HUD windows with blur | Adjust targets; plain `TextBox` editor; another grid control; tint-only HUD |
| S-09 | Can a screen reader read captured text and result tables? | Custom automation peers |
| S-10 | Gemma 4 E2B on the RX 6500 XT (Vulkan, partial offload, CPU): time to first token, tokens/s; GBNF from generated grammars; shortlist accuracy on an eval set | CPU fallback; smaller shortlist; plain-text command lines without grammar |
| S-11 | Can an item be restored from the Recycle Bin programmatically (needed for Undo of deletes)? | Undo opens the Recycle Bin with the item selected; delete undo marked "assisted" |
| S-12 | Cost of `git status --porcelain=v2 -z` on a large repo on Windows | fsmonitor hint; a read-only library path for the status bar only (AQ-28) |
| S-13 | MTP server-mode orchestration across a solution | TRX path for all projects |
| S-14 | Elevated pipe authentication under over-the-shoulder UAC (a different account) | Pipe created by the app with a one-time nonce and explicit SID grant |

### 12.3 Suggested first slices (replaces roadmap M0-M2; Proposed - needs owner decision, AQ-46)

1. **Spikes S-01 to S-05 and S-08**, plus the `Extensibility`, `Language` and `Core` skeleton
   running headless golden tests.
2. **Usable core:** Tiled panel host with the session panel, input editor with completion,
   highlighting and strip; Core and Files modules; effects, preview and undo; captured `Run`,
   console-window route, program profiles; blocks with basic views; palette, settings registry and
   panel, themes, pulse, history.
3. **Developer wrappers:** git (all of D-020) with the askpass/edit bridge; dotnet build, test, run,
   project awareness; NuGet; live panels.
4. **AI:** model manager, the four tools, approval cards, chat, Explain, `Create Command`.
5. **Extensibility and release:** `xtp/1` extensions and control API, packs, MCP, session restore,
   HUD mode, installer; then script commands and third-party plugins per AQ-34.

---

## 13. Open questions for the owner

Every item marked "Proposed - needs owner decision" in this document points to one of these. Each has
a recommendation; accepting a recommendation turns it into a decision in `decisions.md`. The ones
that shape the rest of the design are marked **(shaping)** and are worth deciding first.

### 13.1 Structure and command model

| ID | Question | Recommendation | Where |
| --- | --- | --- | --- |
| AQ-01 **(shaping)** | Adopt the assembly rule (one assembly only where packaging, UI-freedom, trust, lazy loading or a separate executable demands it) and the layout in section 2? | Yes. Every other part is a folder behind a small interface inside these assemblies (D-048). | 2 |
| AQ-02 | Package names and dependency limits of the public API (`XTerminal.Extensibility` UI-free and AOT-clean; `.Extensibility.UI` for views; `XTerminal.Protocol` with no xTerminal dependencies); the AI exposed to modules only through a small `IAssistant` facade | Yes, as listed in section 2. Keep `Microsoft.Extensions.AI` out of the public API. | 2, 8 |
| AQ-03 **(shaping)** | Commands as sealed C# classes with attributes, compiled into serializable descriptors by a source generator; runtime providers for scripts, extensions and MCP; stable command ids | Yes. The descriptor is the one shape every consumer reads (palette, completion, AI, RPC, docs). | 3.1-3.3 |
| AQ-04 **(shaping)** | Output model: push `IResultWriter` with typed item records, `Command<TItem>` as the convenient adapter, errors as `Problem` items plus exit status, prompts through the prompt service (M8) | Yes. Push keeps progress, partial results and several result kinds in one simple model. | 3.2, 3.9, 3.10 |
| AQ-05 **(shaping)** | Effects service with Exact, Described and Invocation preview levels; the approved preview is a contract (the run stops if it would do something the plan didn't show); inverse actions in the journal | Yes. One code path for preview and run, so preview can't drift from what runs. | 3.5, 3.6 |
| AQ-06 | Approval per invoker (user typed, palette, action, AI, script, extension, RPC); nested commands are judged against the root invoker; prompts always reach a person | Yes, per the table in section 3.8. | 3.8 |

### 13.2 Command language

| ID | Question | Recommendation | Where |
| --- | --- | --- | --- |
| AQ-07 **(shaping)** | Grammar lexical rules: whole PascalCase words, role words (`To`, `Into`, `From`, `In`, `At`, `With`, `Using`, `As`), valued options written as word + value (`Depth 3`), quoting, special words | Yes. Keep the role-word list closed; adding one is a language change. | 4.1-4.2 |
| AQ-08 **(shaping)** | Resolution: source precedence (commands > user aliases > module and pack aliases > existing path > program on PATH > fuzzy / assistant, among valid candidates only), the Enter rule (Enter runs only a runnable, unique, non-fuzzy, collision-free top candidate), chooser instead of guessing, `Run` collisions, bare path uses the item's default action, bare program runs captured, missing required arguments never guessed | Yes. Ambiguous lines never auto-run; the runner-up is always visible in the strip. | 4.2-4.4, 4.8 |
| AQ-09 | Are short forms (default nouns) a stable contract once released? | Yes for built-ins; history and library always store canonical text, so a changed short form never changes stored meaning. | 4.3 |
| AQ-10 | Teaching aliases: whole-token patterns with captures and flag maps; unmapped arguments fall through to `Run <program>`; the `typed → Canonical` header shown `always`, `until learned` or `never`; teaching never rewrites typed text | `until learned` by default (stops after the descriptive form has been typed 5 times); D-049's header otherwise always shown. | 4.5 |
| AQ-11 | Composition (N-07): no pipes; commands combine through `Last`, `Selection`, collections, actions and script commands | Yes. Revisit only if real use shows a gap that script commands don't fill. | 4.1 |
| AQ-12 | Multi-line input and paste: Shift+Enter is a newline inside one command; pasted command lines are never run as a sequence; xTerminal offers "Create script command from these lines" (D-047) | Yes. | 4.9 |
| AQ-13 | Free text and `?`: the AI fills the input with a canonical command and never runs it from there | Yes. The user's Enter is the approval. | 4.9, 8.5 |

### 13.3 Engine and sessions

| ID | Question | Recommendation | Where |
| --- | --- | --- | --- |
| AQ-14 **(shaping)** | A session is a command-session panel (D-055); read the "per tab" wording in D-008, D-038 and D-053 as "per session" | Yes. | 1.2, 5.1 |
| AQ-15 | Shared-state rules: state read at bind time is snapshotted; `SessionState` commands run on the session's serial queue; everything else runs in parallel with concurrency keys | Yes. | 5.3 |
| AQ-16 | Undo: one app-wide journal; `Undo` targets the current session's latest entry; `Show Undo History` lists all; persisted across restarts; retention 200 entries or 30 days plus a blob size cap | Yes. Preconditions are checked before every undo, and a failed precondition explains itself. | 3.6, 5.4 |
| AQ-17 | Actions on results create visible compact blocks; UI-only commands (`New Session`, `Show Panel Git`, `Switch Layout`) use `Presentation = Silent`; keybindings map to canonical command text; the keyboard paths and announcer of section 10.5 | Yes. | 3.4, 3.10, 6.1, 6.4, 10.5 |
| AQ-18 | Ctrl+C: copies when text is selected, otherwise cancels the running command in the focused session; a second press escalates external programs to job termination; an in-process command that won't stop can be Abandoned after 5 s | Yes. | 5.5, 7.6 |
| AQ-19 | One process for all windows and panels (single instance; a second launch forwards `--here` and exits) | Yes. Crash risk is covered by the debounced session store and job objects. | 2, 5.1 |

### 13.4 External programs and wrappers

| ID | Question | Recommendation | Where |
| --- | --- | --- | --- |
| AQ-20 **(shaping)** | Captured launch recipe: `CreateNoWindow`, redirected streams, start suspended, per-command job object, then resume; stop ladder close stdin → CTRL_C to the child's console → terminate the job | Yes, pending spikes S-01 and S-02. | 7.3, 7.6 |
| AQ-21 | Colour in captured output (N-04): strip all escape sequences and set `NO_COLOR=1`; no SGR interpretation | Yes. Wrappers give colour through native views; reconsider only as an explicit owner decision, never as a hidden terminal (D-044). | 7.3 |
| AQ-22 | Console escape hatch (N-05): `Run <program> InConsoleWindow`, profile `mode: console`, "Re-run in console window"; an optional `hold` keeps short-lived windows open after exit (off by default) | Yes. The console window is outside xTerminal and is the only route for full-screen programs. | 7.7 |
| AQ-23 | Program profiles (`programs.json`): mode, encoding, exit-code map, env injection, prompt patterns, read-only patterns for the AI, notes; stderr is not an error signal | Yes, one table, user-editable and packable. | 7.4, 7.5 |
| AQ-24 | Helpers and IPC: NativeAOT `xterminal-askpass.exe` and `xterminal-bridge.exe` (modes `edit`, `ctrl-signal`, `hold`, `mcp`), published from one small project; per-block tokens on the child channel; three separate pipes (child, control, elevated) | Yes. A separate askpass exe avoids the argument-passing ambiguity of `GIT_ASKPASS`. | 7.7 |
| AQ-25 | Elevated helper catalog (`RunProcess`, file copy/move/delete/write, `CreateDirectory`, registry set/delete, machine environment variables, service start/stop/configure) and the hash check before launch | Yes, typed and versioned with the app, not extensible by plugins; every addition reviewed like a decision. | 3.7, 7.7, 10.4 |
| AQ-26 | Reading D-046's tier 2: a wrapper may parse a tool's documented machine format (porcelain, JSON, logger events) instead of re-implementing it | Yes. It keeps each wrapper small and honest. | 7.8 |
| AQ-27 | First wrappers and modules (N-06): Files (built-in), git, dotnet (build, test, run, project awareness), NuGet search and list with cached completion | Yes, in that order; everything else runs captured until a wrapper earns its place. | 7.8 |
| AQ-28 | git through the CLI (porcelain v2 `-z`, Q-026) rather than LibGit2Sharp | CLI. It matches the user's git exactly (hooks, config, credentials); a read-only library path only if spike S-12 shows status is too slow. | 7.8 |
| AQ-29 | dotnet build and test route: an out-of-process MSBuild logger streaming events to the app; MTP server mode or TRX for tests; binlogs opt-in and deleted after reading | Yes, with canonical diagnostic lines as the fallback (spikes S-07, S-13). | 7.8 |

### 13.5 AI

| ID | Question | Recommendation | Where |
| --- | --- | --- | --- |
| AQ-30 **(shaping)** | AI tool mode: four flat tools (`search_commands`, `get_help`, `run_command(commandLine)`, `read_block`) where the AI writes command lines parsed like the user's; AI in its own assembly; context from the session's blocks | Yes. One grammar for people and the model; works with a small local model and grammar-constrained output. | 8.1-8.3 |
| AQ-31 | Pre-approval of Modifies commands for the AI | Not offered. D-012 and D-038 allow only read-only commands without asking; the approval card stays quick. | 8.4 |
| AQ-32 | Provenance floor: plugin, script and extension commands are not auto-run by the AI on their self-declared read-only safety until the user marks the source trusted; AI-written scripts start untrusted; the D-038 allowlist is seeded with every trusted `ReadOnly` command | Yes. | 3.8, 8.4, 8.6 |
| AQ-33 | MCP client (server tools offered to the assistant only, approval unless the user allowlisted a tool, `readOnlyHint` trusted only for trusted servers); MCP server through `xterminal-bridge mcp`, off by default; the `xtp/1` control API off by default with a token and per-client permissions | Yes. | 8.7, 9.4 |

### 13.6 Extensibility

| ID | Question | Recommendation | Where |
| --- | --- | --- | --- |
| AQ-34 **(shaping)** | Timing: built-ins use the public API from day one; third-party loading follows D-030's "later" with script commands first; the API carries a preview label until then; the embedding API is unstable; plan the move to .NET 12 LTS | Yes. Changing D-030's timing is the owner's call; this design works either way. | 9.1, 9.5 |
| AQ-35 | Script and plugin loading: scripts compiled by Roslyn into collectible load contexts with a compile cache; plugins in their own load contexts with shared contract assemblies; `--safe-mode` loads none | Yes, pending spike S-06. | 9.2, 9.3 |

### 13.7 Results, panels and look

| ID | Question | Recommendation | Where |
| --- | --- | --- | --- |
| AQ-36 | Panels as live views (a read-only command plus refresh triggers); a panel follows the focused session's Here unless pinned | Yes. Most panels then need no code beyond a command. | 6.5 |
| AQ-37 | HUD rendering, focus and taskbar: glass in Glass mode, tint-only in Performance mode; one focus tracker; one taskbar entry plus a tray icon | Yes, after measuring typing latency in HUD (spike S-08). | 6.5 |
| AQ-38 | Edge pulse: reuse the former bell slot (purple) for "AI is working"; the approval hue (DL-09); success only for runs of 3 s or more or in an unfocused session; a "waiting for input?" pulse | Purple for "AI is working" (as DL-09 proposes); approval keeps a distinct hue that isn't the cyan accent (D-054); success threshold 3 s. | 6.6 |
| AQ-39 | Font placement: Inter for chrome and prose, JetBrains Mono for input, code, captured text and id columns | Yes. | 6.7 |
| AQ-40 | Menu button contents (R-018) | File, Edit, View, Session, Help, generated from registry categories. | 6.4 |
| AQ-41 | D-024 profiles (shell presets) no longer fit (D-044): drop them, add no workspaces, use named layouts (D-055) and session restore | Yes. Reword D-024 to keep only session restore. | 1.2, 10.2 |
| AQ-42 | What session restore brings back | Always layout, panels, sessions, Here, navigation and environment overlays; block results and chat optional and off by default. | 10.2 |
| AQ-53 | First run: a short welcome block in the session (try a few commands, pick Glass or Performance, optional model download), never a wizard | Yes. | 6.8 |

### 13.8 Cross-cutting

| ID | Question | Recommendation | Where |
| --- | --- | --- | --- |
| AQ-43 | Storage: JSONL/JSON stores, settings split across files, comment-preserving writer, history keys, saved-data version fields, the D-056 settings registry | Yes. No database until a measured need. | 4.9, 10.1, 10.2 |
| AQ-44 | Performance targets replacing D-022's terminal metrics (section 10.6); background GIF fallback; zoom | Yes, measured from the first slice. | 6.7, 10.6 |
| AQ-45 | Large result caps and spilling to disk | Per-block caps of 200k items or 64 MB of text, spilling older segments to the cache; caps editable in settings. | 6.3 |
| AQ-46 | Testing strategy (section 10.7) and slices (section 12.3) replacing roadmap M0-M2 and the VT lines in `process.md` | Yes. Update `roadmap.md` and `process.md` once accepted. | 10.7, 12.3 |
| AQ-47 | Reword stale text in D-007, D-008, D-013, D-017, D-018, D-022, D-024, D-025, D-026, D-038, `process.md` and R-004, R-011, R-013, R-019 | Yes, per section 11.3, as new entries that supersede the old wording. | 11.3 |
| AQ-48 | The approved verb list, git command names, the naming analyzers (XT0101-XT0107, XT0201) and diagnostics commands (`Show Commands`, `Show Log`, `Show Diagnostics`); command names in this document are illustrative until then | Approve a short verb list before the first module; analyzers as errors for built-ins, warnings for plugins. | 9.6 |
| AQ-49 | Installer tooling and an update notice | Inno Setup (per-user, preserves `data\`), subject to the D-011 licence check; a manual `Check For Updates` command, no background check. | 10.8 |
| AQ-50 | Secret handling: the `Secret` type, `[Sensitive]`, redaction patterns, history exclusions; DPAPI only if credentials are ever stored | Yes. | 3.3, 10.4 |
| AQ-51 | Input editor control | AvaloniaEdit if spike S-08 passes; otherwise a plain `TextBox` with inline highlighting. | 4.9 |
| AQ-52 | C# REPL | Later, as an out-of-process REPL host. | 9.3 |
