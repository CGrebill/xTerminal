# xTerminal architecture §6: Results and UI

Part of the [xTerminal architecture](README.md) (index).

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
| Block header | Status rail and glyph (design/design-language.md), input as typed, `→` canonical, Here, duration or live elapsed time, invoker badge ("by assistant", "action", or the connected client's name instead of "RPC") | Decided (D-044, D-049); client-name badge text Proposed |
| Block body | One or more **item groups**: consecutive items of one type form a group, and each group gets a view chosen by type. Messages are interleaved. | Accepted (AQ-04, D-067) |
| Inline prompt | Confirm, choose, text, secret, approve, captured-program stdin. Raises `AttentionNeeded` (6.6). Focus rules below. | Accepted (AQ-04, D-067) |
| Footer actions | Run again (`Run #n`: replays the frozen binding, AQ-84), Copy (`Copy #n As …`: text, JSON, CSV, Markdown, command), Undo (if journaled), Preview → Run, Share with assistant (`Share #n`), Explain (if failed), Save (`Save #n`, to My Library), Make alias, Run in separate window (`Run #n InSeparateWindow`, external programs), Collapse (`Collapse #n`), Save to file (`Save #n To ‹file›`). Each is a command over `BlockRef` (3.10). | Decided (D-050, D-018); list Accepted (AQ-17, D-067); names Accepted (D-075) |
| Keyboard | Ctrl+Up/Down between blocks; arrows between items; Space selects; Enter runs the default action; Ctrl+. (or Shift+F10 / Menu key) opens actions; Ctrl+F finds in the block or the Console (6.3); Ctrl+PageDown/PageUp move between the tabs of a Tiled stack | Accepted (AQ-17, D-067); tab keys Accepted (AQ-82, D-069) |
| Copy, paste, drag and drop | One `IItemTransfer` (in `Extensibility.UI`) produces every format from items: plain text (`ToText`), canonical value text (`IValueType.Format`, quoted), CSV, an HTML table, Markdown (fenced text, pipe tables; for issues and chat), a file-drop list (`CF_HDROP` + Preferred DropEffect) for items with a path, and a private JSON format that lets `Clipboard` bind typed items again. Copy and drag use it; the block exporters (CSV, JSON, Markdown, HTML files) are cut (D-087). Dropping files on the input inserts quoted paths at the caret; dropping on the block list creates a "Dropped items" block of `FileEntry` items so actions apply (the Files panel's "drag into a Console", `design/panels.md`); result items drag out to Explorer as files. Dropping a block on the AI Chat is the explicit share D-038 asks for. | Accepted (AQ-17, D-067) |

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
| **Long captured text is split into segments** (list items of about 500 lines), never one list item as tall as all its lines. A scroll region inside the block (pinned to the newest line) is the documented fallback. In Spike LIST (headless, owner's PC) one item at 50 MB/s drew 0 frames/s and grew to 1.7 GB; segments and the region kept 60 frames/s. | Accepted (D-083) |
| A collection view shows the first 200 rows plus "Show all 12,345", which opens the full virtualized view inline or in its own panel. | Accepted (AQ-45, D-067) |
| **Caps, no spilling.** Per-block caps (default 200k items or 64 MB of text). Captured text beyond the cap continues into a temporary file (`data\cache\blocks\<id>.txt`); "Open full output" opens it in the Editor (D-059, large-file friendly). Structured items beyond the cap are counted, not kept, and the block says so. | Accepted (AQ-45, D-067) |
| **Follow mode.** A streaming block stays pinned to its newest line unless the user scrolls up; then new lines no longer move the view and a "Jump to latest" chip appears. A general Console rule, not specific to any command. | Accepted (AQ-45, D-067) |
| **Find.** Ctrl+F searches the focused block or the whole Console, over the in-memory buffers, with next/previous and a filter mode for text views. Text beyond the cap is searched in the Editor. | Accepted (AQ-45, D-067) |
| **Binary output, captured.** When NUL bytes and control bytes other than CR, LF, TAB, BS and ESC pass a threshold, the decoder stops producing text and the block shows "binary output, N bytes" with "Save to file". Invalid UTF-8 doesn't count: it means OEM text (7.3). | Accepted (AQ-45, D-067); trigger amended (D-083) |
| **Binary output, `View`.** When NUL bytes or invalid sequences in the file's detected codec pass a threshold, `View` shows "binary output, N bytes" with "Save to file" (7.7). | Accepted (AQ-45, D-067) |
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
| UI actions | `Create console`, `Close`, `Show repository`, `Show activity`, `Focus Logs`, `Switch layout Coding`, `Show settings` are commands with `Presentation = Silent` (no block). They can still be typed. | Decided (D-016); silent Accepted (AQ-17, D-067); names Accepted (D-075) |
| Keybindings | Bind keys to an unbound id form, e.g. `{ "key": "F5", "command": { "id": "project.build" } }` (4.10), so a rename never breaks a binding. A hand-written `"line"` (`"Build"`) is accepted and parsed once at load by the same parser, with default and user words (no second action language); `when` clauses use `EnabledWhen`. | Decided (D-016, D-023); form Accepted (AQ-17, D-067); id form Accepted (D-075, C3) |
| Menus | A compact menu button (≡) generated from registry categories (File, Edit, View, Console, Help). It serves R-018 ("File menu"). No classic menu bar unless it earns its keep. | Decided (D-016); content Accepted (AQ-40, D-067) |
| Command Index | One panel with two tabs (D-057). **All Commands** is the live view of `Show commands`: every command on this platform with summary, help and examples, in the user's words, filterable by command word, kind word, source or item type (`Show commands For file` = applicability); rows offer Help, Insert and Try it. **My Library** is the D-018 library with import/export, plus the user's aliases with their targets (`design/proposals/vocabulary.md`). `Show commands` and `Show library` open or focus the matching tab. User-facing text uses one name for the area, "My Library". | Decided (D-057, D-018); commands Accepted (AQ-48, D-067); names and the one area name Accepted (D-075; AQ-81 was replaced by D-070) |

### 6.5 Panels and layouts (D-015, D-055)

**The panel host is a core module** with one layout model and two hosts that render it (D-055).
M4 builds **floating panels inside xTerminal's own window**, alongside the Tiled layout inside it,
from the layout model's floating rectangles (D-086). The desktop-wide HUD (separate top-level
windows, tray, global show/hide hotkey) keeps the design below but moves to Later (D-086,
superseding D-055's timing of HUD mode, not its concept).

```mermaid
flowchart TB
    M["Layout model (Core, UI-free):<br/>tree of splits and tab stacks + floating rectangles,<br/>panel ids + per-panel state"] --> TH["Tiled host (XTerminal.UI):<br/>one window, split / resize / drag / stack as tabs"]
    M --> HH["HUD host (XTerminal.UI, Later: D-086):<br/>one borderless top-level window per panel"]
    L["Named layouts: Coding, Files + AI, ...<br/>(stored in the layouts folder)"] --> M
```

| Element | Design | Status |
| --- | --- | --- |
| Everything is a panel | The 15 panels of `design/panels.md` (table below; Notifications merged into Activity, D-087). The Console is not privileged: a layout may omit it or hold several (D-055). The command palette is an overlay, not a panel. | Decided (D-055, D-057, D-059, D-061) |
| Contract | `IPanel { Id; Title; Icon; Description; Instances (One \| Many \| PerKey); DefaultPlacement; CreateView(IPanelContext); SaveState(); RestoreState(state) }`. `Title`, `Description` and `Icon` feed the "Add panel" picker. Its actions are registry commands; its options are a settings section declared by its module (D-056). Plugins use the same contract (D-032). | Decided (D-015: one contract, open to extensions); members Accepted (AQ-36, D-067) |
| Live views | Most panels are **a read-only command plus refresh triggers** (Manual, Here changed, change-feed event under a root, command X finished, interval), shown with the normal views and actions. Clicking a file in the Git panel behaves exactly like clicking it in a block. Any block whose command is effective-ReadOnly can be opened as a live panel (`Watch #n`, AQ-100); the action is disabled otherwise. Custom `IPanel`s only where a command can't express it: Console, AI Chat, Settings, Editor, Docs. | Accepted (AQ-36, D-067) |
| Live-view runs | Run with `Invoker.LiveView` into a transient result buffer: no block, no history entry, no pulse or announcement, never `Last`, not in Activity. | Accepted (AQ-36, D-067) |
| Change triggers | All from the change feed (M11): one debounced, ref-counted watcher per root that ignores `.git\index.lock`, `.git\objects`, `bin` and `obj`. On a watcher overflow it does one full refresh; on network drives it polls; on very large trees it falls back to manual refresh with a notice. | Accepted (AQ-36, D-067) |
| Instance identity | `PerKey` panels have a key: `git:{RepoRoot}`, `dotnet:{SolutionPath}`, `files:{Folder}`. A panel follows the target Console only while its key still matches; otherwise the matching instance is opened or focused. A panel can be pinned to a Console or a key. | Accepted (AQ-36, D-067) |
| Focus tracker and target Console | One focus tracker in Core records the last-focused panel, Console and result view, so commands, `Selection` and `Here` resolve the same way in both hosts. Every invocation that isn't typed in a Console runs in the **target Console**: the last-focused Console, or the one a panel is pinned to. An AI turn fixes its target Console when the turn starts. With no Console in the layout, see 5.1 (AQ-55). M1 already needs this rule (several panels, palette, target Console), so this part of AQ-37 had to be decided before M1 (done: D-067). | Decided (D-055: palette acts on the last-focused panel); tracker Accepted (AQ-37, D-067) |
| Layouts | Saved and named; switching mode or layout keeps every panel's state, including running commands (state lives in Core). | Decided (D-055) |
| Floating panels | Panels float over xTerminal's own window, alongside the Tiled layout inside it (D-055 stays: panels tile inside the window). They are the floating rectangles of the layout model. | Accepted (D-086): M4 |
| Classic look | The default Tiled layout: one Console with a side panel (the mock-up). The side panel is Files. | Decided (D-055); side panel Accepted (AQ-92, D-069) |
| HUD windows | One borderless top-level window per panel: **always on top by default** (D-057), opacity, snap to screen edges and to each other, per-monitor placement. | Decided (D-055, D-057); Later (D-086) |
| HUD hotkey | **``Ctrl+` ``** shows or hides the whole HUD (D-057). Registered through `IGlobalHotkey` only while HUD mode is on. If another app already holds it, a notification says so and offers "Change hotkey" (a normal setting). Showing the HUD puts the caret in the last-focused Console's input; hiding it returns focus to the window that was in front before. | Decided (D-057) for the key; registration, conflicts and focus Accepted (AQ-65, D-067); Later (D-086) |
| HUD tray | HUD mode lives in a **tray icon, no taskbar button** (D-057). Tray menu: Show/Hide HUD, Switch layout, Switch to Tiled, Exit. The tray icon also carries an attention state (6.6). `Switch mode HUD` and `Switch mode Tiled` are the commands behind the mode switch; the first switch to HUD says where the window went. | Decided (D-057); menu Accepted (AQ-37, D-067); commands Accepted (AQ-92, D-069); Later (D-086) |
| HUD rendering | HUD windows use the composition rendering mode with desktop blur, like the main window: Glass is the only drawing path (D-086). Whether that mode is per process or per window, and its latency cost, are measured by spike S-08 before this is settled. | Accepted (AQ-37, D-067); Later (D-086) |
| Status items in HUD | Shown in the Activity panel header; there is no separate status panel. With no Activity panel in the layout, they show in the tray tooltip and tray menu. | Accepted (AQ-37, D-067); Later (D-086) |
| Palette in HUD | Opens on the monitor under the mouse cursor and acts on the last-focused panel (D-055). The ≡ menu button has no HUD counterpart: every menu item is a command reachable from the palette and the tray menu. | Decided (D-055) for the palette; menu button Accepted (AQ-37, D-067); Later (D-086) |
| Standalone Editor window | `xTerminal.exe edit <file>` (AQ-59) opens a one-panel top-level window (the window type the HUD host will reuse, Later: D-086), not always on top by default. | Accepted (AQ-59, D-067) |
| Monitors and DPI | Each floating and HUD rectangle is stored relative to its monitor (device id plus work-area-relative DIPs), keyed by a fingerprint of the monitor configuration; on restore it is clamped to the visible work area. `Gather panels` brings every window to the current monitor. `Show <panel kind>` (which opens or focuses a panel), `Focus <Console>` and a panel switcher (Ctrl+Tab style) reach HUD panels without a mouse, since tool windows don't appear in Alt+Tab. Remote and software-rendered sessions fall back along the Glass chain (tint, then opaque; D-014, D-086) and use CPU inference, with a message. | Accepted (AQ-37, D-067) |

Panels (`design/panels.md`), realised:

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
| Settings | Custom panel generated from the settings registry; includes the model manager, plugins, themes, layouts, keybindings and the Vocabulary (Settings → Vocabulary, 4.5); `Show settings` | n/a | One |
| Editor | Custom panel of the Editor module (`IEditorService`, 7.7) | n/a | Many |
| Diff | Hosts a `DiffDocument` from Git, actions or the AI ("Show the change") | n/a | Many |
| Activity | `Show activity` over the activity feed (M6): running, awaiting approval, needs input and recently finished commands across all Consoles, with progress, Stop and "go to block". A filter shows the log of user-visible status events (6.6): pulses, finished background commands and AI requests, which was the separate Notifications panel (D-087) | Activity feed / status event | One (D-059, D-087) |
| System Monitor | `Show usage` (AQ-98; `SeriesPoint` items, chart view, top processes) over `IResourceSampler`; "pop out this graph" opens a single-metric instance | Interval | Many |
| System Info | `Show system` (`PropertiesItem`s) over `ISystemInfoSource` | Manual | One |
| Docs | Custom panel over the docs index (D-061): search, rendered pages, "Try it" puts an example into the target Console's input; opened by F1 and `Help` | n/a | One |

Panels and commands share one data source (D-059): the panel is the live view of the command, so
the AI and scripts get the same data from `Show activity`, `Show usage` and `Show system`.

### 6.6 Status bar, attention and edge pulse (D-017)

| Item | Design | Status |
| --- | --- | --- |
| Status items | Contributed by modules (`IStatusItem`). Git branch with ahead/behind and dirty count (from the same porcelain query as `Status`) and .NET project/TFM/SDK are Decided; Here, the running-command count (opens Activity) and AI state (not set up / loading / ready / working) are Accepted (AQ-37). In HUD mode they show in the Activity panel header (HUD Later, D-086). | Decided (D-020, D-009) for git and .NET items; rest Accepted (AQ-37, D-067) |
| One attention model | Every M8 prompt (approve, confirm, choose, text, secret, stdin, askpass, editor) raises `StatusEvent.AttentionNeeded(kind, blockId, invoker)` and later `AttentionResolved`. A **notification** is any status event marked user-visible, logged to the Activity panel's notification history (D-087). A **pulse** is the optional visual of a notification. | Accepted (AQ-38, D-067); log in Activity (D-087) |
| Pulse source | The pulse service subscribes to the status stream (M7) and applies settings rules. Extensions raise their own events (`IPulseSource`, `pulse/raise`). | Decided (D-017) |
| Pulse configuration | Per event: enable, colour, scope (window edge, panel edge, both; in HUD mode the panel's own window edge (HUD Later, D-086)), once or until acknowledged ("breathing", D-054). Reduce motion honoured (D-038). Drawn as a composition overlay, never on the typing path. | Decided (D-017, D-054) |
| Events | Success (green), failure (red), long command finished while its Console isn't visible (amber), AI needs approval and needs input (violet, replacing D-017's blue so it stays clear of the cyan accent; DL-09), and AI is working (purple, the former bell slot) | Decided (D-017); thresholds, bell slot and hues Accepted (AQ-38, D-067) |
| Default conditions | Success pulses only for runs ≥ 3 s or when the Console isn't focused (otherwise `Navigate` would flash green constantly); failures always except bind errors; "long" = 10 s. | Accepted (AQ-38, D-067) |
| When no window is visible | HUD hidden by the hotkey, or the Tiled window minimised or behind another app: pulses reach nobody. Candidate sinks on the same status stream: taskbar flash (`FlashWindowEx`) and a taskbar overlay badge for failed or needs-input in Tiled mode, tray-icon state and badge in HUD mode, optional Windows toasts for configured events (approval always happens in the app). The taskbar flash and badge are cheap and needed as soon as the IDE sits in front of xTerminal, so the roadmap places them in M1. | Accepted (AQ-66, D-067); HUD and tray parts Later (D-086) |

**One mapping from state to every surface** (design/design-language.md: the rail and the pulse share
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

### 6.7 Themes, fonts and Glass

| Item | Design | Status |
| --- | --- | --- |
| Theme tokens | Every visual value is a token (D-056): surfaces (3-4 elevation steps), text, accent (cyan, D-054), status colours, syntax classes (section 4.7), diff colours, git badges, glass strength, tint, blur, corner radius, density, motion intensity. Themes are packs (D-030 layer 1). | Decided (D-054, D-056) |
| Dark only | No light theme; the built-in high-contrast theme stays (D-038, D-054). | Decided (D-054) |
| Scheme import | Cut (D-086): Windows Terminal and iTerm2 schemes are not imported. Program colours are stripped (D-044), so a 16-colour palette has nothing to colour. Themes are JSON packs. | Cut (D-086, superseding that part of D-025) |
| Fonts | Inter (chrome, headers, messages, prose, most table text); JetBrains Mono (input editor, code, diffs, captured text, path and numeric/id columns). Nerd Font glyphs via fallback (D-065 merit note: some CLI tools print these glyphs in captured output, and a fallback costs nothing). OFL texts ship. | Decided (D-025); placement Accepted (AQ-39, D-067) |
| Icons | Fluent UI System Icons (MIT) | Decided (D-054) |
| Glass, the one drawing path | xTerminal ships only Glass: desktop blur behind the window, in the composition mode. The separate Performance mode is dropped: M0 measured no typing or memory gap between the paths on the owner's PC (LIST-UI results; D-086). Where Windows turns transparency off, the window falls back Acrylic → tint → opaque, with Mica offered as a "subtle" glass style (AQ-94, D-069, amending D-014's Mica-first order). Floating surfaces (palette, popups, floating panels) use Avalonia 12.2's in-app backdrop blur, with a minimum tint behind text (D-054 legibility safeguard). | Decided (D-014, D-054); Glass order Accepted (AQ-94, D-069); Glass only Accepted (D-086, superseding D-014's choice of setting) |
| How Glass is rendered | Avalonia's low-latency swap chain is documented as not offering the transparency of the composition mode (ui-rendering.md). With Performance mode dropped (D-086), the window and every see-through surface use the composition mode, so AQ-37's per-process question no longer chooses between paths. In-app backdrop blur over Mica windows is unverified (S-08). | Accepted (AQ-37, D-067); one path (D-086) |
| Motion | Expressive block state changes and breathing pulse; never on the typing path; reduce motion → minimal | Decided (D-054) |
| Background images and GIFs (R-014) | A theme layer (image, opacity, fit). SkiaSharp decode, frames streamed and downscaled, plays only while focused with an FPS cap; first frame only if measurements show an input-latency cost (Performance mode is dropped, D-086). | Decided (D-021); fallback Accepted (AQ-44, D-067) |
| Zoom | Ctrl+= / Ctrl+- scale all text | Accepted (AQ-44, D-067) |

### 6.8 First run

No wizard. The first Console opens in the home folder (or the folder from "Open xTerminal here")
and shows the welcome block of `Help` (with no argument): three or four commands suited to Here (each fills the input;
nothing runs without Enter), "type what you already know" (`ls`, `cd`, `git status` work and teach),
a "Set up the assistant" card (size about 3.1-3.35 GB, RAM estimate, "runs locally") that runs
`Install assistant` as a normal block, and five keys to know. There is no Performance/Glass
toggle: only Glass ships (D-086). One-time
inline hints follow (first alias, first failure, first long command). Status: Accepted (AQ-53, D-067).

Additions (Accepted, AQ-92 and AQ-82, D-069): the welcome text follows what the installed
milestone can do (no "`git status` teaches" before the git pack); one line names the palette and
`Show`, which opens panels; the five keys are Ctrl+Shift+P, F1, Tab, Ctrl+. and `?`. More one-time
hints: the first chooser, the first Destructive confirm, the first needs-input chip and the first
Ctrl+C in the input (AQ-77), all replayable with `Help`.
