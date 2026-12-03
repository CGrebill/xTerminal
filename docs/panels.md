# Panels

> **Running list** of every panel (tile) in xTerminal. Update it whenever a decision adds,
> removes or changes a panel. Every panel works in both layout modes, Tiled and HUD (D-055).
> Plugins can add their own panels (D-032), which follow the same contract.

Status: **Agreed** = decided by the owner. **Implied** = required by an agreed decision, not
discussed on its own. **Proposed** = suggestion awaiting the owner.

## Panel list

| # | Panel | What it's for | Instances | Status | Source |
| --- | --- | --- | --- | --- | --- |
| 1 | **Console** | Type commands and see results as blocks: the input line with completion and ghost text, live output, results, actions on results, approvals inline | Many (each has its own Here, history and environment overlay; AQ-14) | Agreed | D-044, D-053, D-055, D-057 |
| 2 | **AI Chat** | Talk to the assistant: explain errors, turn requests into commands, approve AI actions, have it write script commands. Context = the focused Console; others can be referenced by name; several conversations | One (shared) | Agreed | D-004, D-008, D-012, D-050, D-058 |
| 3 | **Command Index** | Tab **All Commands**: browse and search every command with help and examples. Tab **My Library**: saved commands and snippets, import/export | One | Agreed | D-018, D-057 |
| 4 | **Files** | Folder tree of the current folder (or a pinned one); actions on files and folders; drag into a Console | Many (one per folder) | Agreed | D-015 |
| 5 | **Git** | Tabs: **Changes** (stage/unstage, commit message, Save Changes), **History** (log graph), **Branches**, **Stash** | One per repository | Agreed | D-020 |
| 6 | **.NET Project** | The detected solution or project: target frameworks, SDK, projects and references; Build / Run / Test / Publish quick actions | One per solution | Agreed | D-009 |
| 7 | **Problems** | Build errors and warnings from all builds, clickable to the file and line (AQ-86); "Ask AI to fix" (how far it goes: AQ-91) | One | Agreed | D-015 (error list), D-009 |
| 8 | **Test Results** | Test runs as a tree or table: passed/failed/skipped, durations, failure details, re-run failed (mechanism: AQ-89) | One | Agreed | D-015, D-009 |
| 9 | **Notifications** | History of pulses, finished background commands and AI requests; jump to the source | One | Agreed | D-015, D-017 |
| 10 | **Settings** | Searchable settings for behaviour and looks with live preview; includes the AI model manager, plugins, themes, layouts, keybindings, aliases | One | Agreed | D-019, D-056 |
| 11 | **Editor** | A nano-like built-in text editor: keyboard-first, standard shortcuts, syntax highlighting, large files. Used for commit messages (git's editor opens here), quick edits, reviewing AI-written commands. Its own module, also launchable standalone (`Edit File notes.txt`) | Many | Agreed | D-046, D-047, D-050, D-059 |
| 12 | **Diff** | Side-by-side or inline diff of a file or commit, opened from Git, result actions or the AI ("Show the change") | Many | Agreed | D-020, D-050, D-059 |
| 13 | **Activity** | Every running and recently finished command across all Consoles, with progress, Stop and "go to block"; useful in HUD mode, where Consoles may be hidden | One | Agreed | D-050, D-055, D-059 |
| 14 | **System Monitor** | Live graphs of CPU (per core), GPU, RAM, disk and network usage, with top processes. Also available as the `Show Resource Usage` command | Many (e.g. one per metric in HUD mode) | Agreed | D-059 |
| 15 | **System Info** | Hostname, OS edition and build, kernel version, compositor (DWM), CPU, GPU and driver, memory, disks, displays, uptime, .NET runtimes and SDKs. Also available as `Show System Info` | One | Agreed | D-059 |
| 16 | **Docs** | Built-in documentation: search, guides, command/settings/panel reference, examples with "Try it", plugin docs. Opens from F1 and `Help` | One | Agreed | D-061 |

The **command palette** isn't a panel. It's a transient overlay that opens over whatever has focus,
in either mode (D-016).

## Open points

- **P-01:** **Resolved (D-058):** one shared AI Chat.
- **P-02:** **Resolved (D-059):** the Activity panel is added.
- **P-03:** **Resolved:** System Monitor is one panel with all graphs, plus a "pop out this
  graph" action that opens a single-metric panel (handy as a HUD widget).

## Panel contract (summary, details in `architecture.md`)

Every panel, built in or from a plugin:
- has an id, title, Fluent icon and a description shown in the "Add panel" picker,
- declares how many instances it allows: one, many, or one per key (e.g. one per repository),
- saves and restores its own state (for layouts and session restore, D-024),
- declares its options as a settings section, so they appear in Settings (D-056),
- exposes its actions as commands, so they appear in the palette and keybindings (D-016),
- uses only theme tokens for its looks (D-056),
- works in a tile and in a standalone HUD window (D-055).
