# Panels

> **Running list** of every panel (tile) in xTerminal. Update it whenever a decision adds,
> removes or changes a panel. Every panel works tiled inside the window and floating inside the
> window (M4, D-086); the desktop-wide HUD mode (D-055) comes later (D-086).
> Plugins can add their own panels (D-032), which follow the same contract.

Status: **Agreed** = decided by the owner. **Implied** = required by an agreed decision, not
discussed on its own. **Proposed** = suggestion awaiting the owner. **Merged** = folded into another
panel by a decision; the row keeps its number.

## Panel list

| # | Panel | What it's for | Typed form | Instances | Status | Source |
| --- | --- | --- | --- | --- | --- | --- |
| 1 | **Console** | Type commands and see results as blocks: the input line with completion and ghost text, live output, results, actions on results, approvals inline | `Create console Logs`; `Focus Logs`, `Close Logs` | Many (each has its own Here, history and environment overlay; AQ-14) | Agreed | D-044, D-053, D-055, D-057 |
| 2 | **AI Chat** | Talk to the assistant: explain errors, turn requests into commands, approve AI actions, have it write script commands. Context = the focused Console; others can be referenced by name; several conversations | `Show chat` | One (shared) | Agreed | D-004, D-008, D-012, D-050, D-058 |
| 3 | **Command Index** | Tab **All Commands**: browse and search every command with help and examples. Tab **My Library**: saved commands and snippets, import/export | `Show commands`; `Show library` (My Library tab) | One | Agreed | D-018, D-057; All Commands kept (D-087) |
| 4 | **Files** | Folder tree of the current folder (or a pinned one); actions on files and folders; drag into a Console | `Show files`, `Show files src` | Many (one per folder) | Agreed | D-015 |
| 5 | **Git** | Tabs: **Changes** (stage/unstage, commit message, Commit), **History** (log graph), **Branches**, **Stash** | `Show repository` | One per repository | Agreed | D-020 |
| 6 | **.NET Project** | The detected solution or project: target frameworks, SDK, projects and references; Build / Run / Test / Publish quick actions | `Show project` | One per solution | Agreed | D-009 |
| 7 | **Problems** | Build errors and warnings from all builds, clickable to the file and line (AQ-86, D-069); "Ask AI to fix", an action label over `Explain` (AQ-91, D-069) | `Show problems` | One | Agreed | D-015 (error list), D-009 |
| 8 | **Test Results** | Test runs as a tree or table: passed/failed/skipped, durations, failure details, re-run failed (`Test Failed`; AQ-89, D-069) | `Show tests` | One | Agreed | D-015, D-009 |
| 9 | ~~**Notifications**~~ | Merged into **Activity** (row 13) as a filter | n/a | n/a | **Merged (D-087)** | D-015, D-017, D-087 |
| 10 | **Settings** | Searchable settings for behaviour and looks with live preview; includes the AI model manager, plugins, themes, layouts, keybindings, the Vocabulary (command words and aliases, D-072). The assistant can change settings when asked, with an old → new preview and approval; safety and trust settings are user-only (D-074) | `Show settings` (Ctrl+,) | One | Agreed | D-019, D-056, D-074 |
| 11 | **Editor** | A nano-like built-in text editor: keyboard-first, standard shortcuts, syntax highlighting, large files. Used for commit messages (git's editor opens here), quick edits, reviewing AI-written commands. Its own module, also launchable standalone. It stays small, with a text engine that can grow into the separate C# editor app planned after v1 (D-085) | `Edit notes.txt` | Many | Agreed | D-046, D-047, D-050, D-059, D-085 |
| 12 | **Diff** | Side-by-side or inline diff of a file or commit, opened from Git, result actions or the AI ("Show the change") | `Compare`, `Compare src\a.cs`, `Compare a.txt b.txt` | Many | Agreed | D-020, D-050, D-059 |
| 13 | **Activity** | Every running and recently finished command across all Consoles, with progress, Stop and "go to block"; useful when Consoles are hidden. A filter shows the history of pulses, finished background commands and AI requests, with a jump to the source (the former Notifications panel) | `Show activity` | One | Agreed | D-050, D-055, D-059, D-087 |
| 14 | **System Monitor** | Live graphs of CPU (per core), GPU, RAM, disk and network usage, with top processes | `Show usage` (AQ-98, D-073) | Many (e.g. one per metric as floating panels) | Agreed | D-059; kept (D-086) |
| 15 | **System Info** | Hostname, OS edition and build, kernel version, compositor (DWM), CPU, GPU and driver, memory, disks, displays, uptime, .NET runtimes and SDKs | `Show system` | One | Agreed | D-059 |
| 16 | **Docs** | Built-in documentation: search, guides, command/settings/panel reference, examples with "Try it", plugin docs. Opens from F1 | `Help`, `Help Delete branch` | One | Agreed | D-061 |

**Typed forms** follow the one-word command style (D-070) and are default words that users can
rename in the Vocabulary (D-072). The words are Accepted (AQ-48, AQ-96 to AQ-100, D-073); the rest
of the language spec in `architecture/language.md` §4 is Accepted (D-075). A `Show` kind that only opens a panel focuses it if it's already open.
A `Show` kind that lists items makes a block, and `Watch #n` turns a read-only block into a live
panel (AQ-100, D-073). `Open settings`, `Open chat`, `Open git` and the like are accepted as other
spellings.

The **command palette** isn't a panel. It's a transient overlay that opens over whatever has focus,
in any layout (D-016).

## Open points

- **P-01:** **Resolved (D-058):** one shared AI Chat.
- **P-02:** **Resolved (D-059):** the Activity panel is added.
- **P-03:** **Resolved:** System Monitor is one panel with all graphs, plus a "pop out this
  graph" action that opens a single-metric panel (handy as a floating panel; HUD later, D-086).

## Panel contract (summary, details in `architecture/`)

Every panel, built in or from a plugin:
- has an id, title, Fluent icon and a description shown in the "Add panel" picker,
- declares how many instances it allows: one, many, or one per key (e.g. one per repository),
- saves and restores its own state (for layouts and session restore, D-024),
- declares its options as a settings section, so they appear in Settings (D-056),
- exposes its actions as commands, so they appear in the palette and keybindings (D-016),
- uses only theme tokens for its looks (D-056),
- works in a tile, as a floating panel inside the window (D-086) and, later, in a standalone HUD
  window (D-055, D-086).
