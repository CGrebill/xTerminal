# Panels

> **Running list** of every panel (tile) in xTerminal. Update it whenever a decision adds,
> removes or changes a panel. Every panel works in both layout modes, Tiled and HUD (D-055).
> Plugins can add their own panels (D-032), which follow the same contract.

Status: **Agreed** = decided by the owner. **Implied** = required by an agreed decision, not
discussed on its own. **Proposed** = suggestion awaiting the owner.

## Panel list

| # | Panel | What it's for | Instances | Status | Source |
| --- | --- | --- | --- | --- | --- |
| 1 | **Console** | Type commands and see results as blocks: the input line with completion and ghost text, live output, results, actions on results, approvals inline | Many (each has its own current folder, history and tab) | Agreed | D-044, D-053, D-055, D-057 |
| 2 | **AI Chat** | Talk to the assistant: explain errors, turn requests into commands, approve AI actions, have it write script commands | One per Console, or one shared (open, P-01) | Agreed | D-004, D-008, D-012, D-050 |
| 3 | **Command Index** | Tab **All Commands**: browse and search every command with help and examples. Tab **My Library**: saved commands and snippets, import/export | One | Agreed | D-018, D-057 |
| 4 | **Files** | Folder tree of the current folder (or a pinned one); actions on files and folders; drag into a Console | Many | Agreed | D-015 |
| 5 | **Git** | Tabs: **Changes** (stage/unstage, commit message, Save Changes), **History** (log graph), **Branches**, **Stash** | One per repository | Agreed | D-020 |
| 6 | **.NET Project** | The detected solution or project: target frameworks, SDK, projects and references; Build / Run / Test / Publish quick actions | One per solution | Agreed | D-009 |
| 7 | **Problems** | Build errors and warnings from all builds, clickable to the file and line; "Ask AI to fix" | One | Agreed | D-015 (error list), D-009 |
| 8 | **Test Results** | Test runs as a tree or table: passed/failed/skipped, durations, failure details, re-run failed | One | Agreed | D-015, D-009 |
| 9 | **Notifications** | History of pulses, finished background commands and AI requests; jump to the source | One | Agreed | D-015, D-017 |
| 10 | **Settings** | Searchable settings for behaviour and looks with live preview; includes the AI model manager, plugins, themes, layouts, keybindings, aliases | One | Agreed | D-019, D-056 |
| 11 | **Editor** | A built-in text editor for commit messages (git's editor is redirected here), quick file edits, reviewing AI-written script commands, and viewing files | Many | Implied | D-046 (process hosting), D-047, D-050 |
| 12 | **Diff** | Side-by-side or inline diff of a file or commit, opened from Git, result actions or the AI ("Show the change") | Many | Implied | D-020 (syntax-highlighted diffs), D-050 |
| 13 | **Activity** | Every running and recently finished command across all Consoles, with progress, Stop and "go to block"; useful in HUD mode, where Consoles may be hidden | One | Proposed (P-02) | D-050 (parallel commands), D-055 |

The **command palette** isn't a panel. It's a transient overlay that opens over whatever has focus,
in either mode (D-016).

## Open points

- **P-01:** AI Chat: one per Console (each conversation follows its Console's context), or one
  shared chat that can see every Console?
- **P-02:** Add the Activity panel?

## Panel contract (summary, details in `architecture.md`)

Every panel, built in or from a plugin:
- has an id, title, Fluent icon and a description shown in the "Add panel" picker,
- declares whether it allows one or many instances,
- saves and restores its own state (for layouts and session restore, D-024),
- exposes its actions as commands, so they appear in the palette and keybindings (D-016),
- uses only theme tokens for its looks (D-056),
- works in a tile and in a standalone HUD window (D-055).
