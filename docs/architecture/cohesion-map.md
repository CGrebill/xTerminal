# xTerminal architecture §11: Cohesion map

Part of the [xTerminal architecture](README.md) (index).

## 11. Cohesion map

### 11.1 Original notes (docs/design/notes/original-notes.md) and requirements

Mechanism codes from section 1.4: M1 registry, M2 language, M3 runner and policy, M4 value and item
types, M5 effects, M6 sessions and blocks, M7 status stream, M8 prompt service, M9 process host and
profiles, M10 module API and packs, M11 change feed.

| Original note | Requirement | Realised by | Reuses |
| --- | --- | --- | --- |
| GPU Acceleration | R-001 | Avalonia 12's GPU-composited rendering (D-013); no grid renderer (D-044); virtualized blocks and views; frame-batched streaming | M6 |
| WindowsML powered AI assistant (Gemma4:E2B or lighter) | R-002 | LLamaSharp + Gemma 4 E2B GGUF behind `IChatClient` (D-010); other backends deferred (D-062); one harness; model manager; five-tool command-line mode; `?` fuzzy commands (D-063); one shared AI Chat (D-058) | M1, M2, M3, M6, M8 |
| Searchable command library | R-003 | One index over D-018's sources, without community cheat sheets or the curated library (cut, D-087; curated library: owner to confirm); entries are command templates with typed placeholders; palette and the Command Index's My Library tab (D-057) | M1, M2, M4, M10 |
| Colored edge pulse notification and status effects | R-004 | Pulse service over the status stream with one attention model; status items; the Activity panel, with notifications as a filter (D-087). No shell integration needed (R-004's old dependency is gone). | M7, M6 |
| Dark, modern, sleek, glassy transparency | R-005 | Dark-only theme tokens (D-054), Glass as the one drawing path (D-014, D-086), strong in-app glass with legibility tint, floating panels in the window; HUD mode later (D-055, D-086) | M10 |
| Cross platform, performant, modular | R-006, R-007, R-008 | Platform seams (2.5) and per-command platform declarations (D-060) with Linux CI for the core; targets (10.6); assembly rule and interfaces (2.1, D-048) | M9, M10 |
| R2R or NativeAOT | R-009 | R2R self-contained app with JIT for plugins and scripts (D-005, D-029); NativeAOT helpers | n/a |
| C#/.Net | R-010 | net11.0 throughout, except the MSBuild logger (net10.0, D-083); commands and scripts are C# (D-047) | M10 |
| Tab completion | R-011 | Completion from descriptors and value types, by grammar position (4.6) | M1, M2, M4 |
| Tabs and panes | R-012 | Panels tiled with splits and tab stacks; Consoles are panels (D-055, D-057) | M6 |
| Inline and background images, gifs, and video | R-013, R-014, R-015 (dropped, D-021) | `ImageResult` + SkiaSharp view; background image/GIF theme layer; no video | M4, M10 |
| Configurable UI: centred with extras around, or floating | R-016 | Panel host: Tiled layouts with floating panels inside the window (D-086), named layouts; HUD mode later (D-055, D-086) | M6, M10 |
| In app settings panel | R-017 | Generated from the settings registry, comment-preserving writes, live preview (D-019, D-056) | M1, M10 |
| File menu | R-018 | Compact menu button generated from registry categories (D-016) | M1 |
| Syntax highlighting | R-019 | Input: token classes from the parse; results: code and diff views; captured text: D-026 detectors only | M2, M4 |
| Git integration | R-020 | git wrapper (all seven D-020 items), status item, one Git panel per repository with four tabs, askpass bridge, git's editor in the Editor | M1, M4, M5, M8, M9, M11 |
| Support for custom commands/extensions | R-021 | v1: packs, plugins, script commands (installed SDK, D-084), AI-written scripts, the `xtp/1` control API and `--input`. After v1: `xtp/1` extensions and MCP (D-087) | M1, M10 |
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
| AI-written commands (D-050) | Scripting with the installed SDK (D-084) and the banned-API analyzer + Editor review card + untrusted provenance | M1, M3, M10 |
| Elevation (D-052) | Elevated helper catalog via `ctx.Effects.Elevated` | M3, M5, M9 |
| Navigate and Here (D-053) | Session-state command, Here chip, navigation stack | M2, M6 |
| Palette first (D-016) | Registry + search index; every action a command | M1, M2 |
| Panels, Tiled and HUD (D-015, D-055) | Layout model, two hosts (the HUD host Later, D-086; floating panels inside the window first), live views, instance keys | M3, M4, M6, M11 |
| Panel names and HUD defaults (D-057) | Console, Command Index with two tabs (All Commands kept, D-087), HUD always on top, ``Ctrl+` ``, tray only (HUD Later, D-086) | M6, M7 |
| One shared AI Chat (D-058) | Conversation store, target Console, Consoles referenced by name | M6 |
| Activity, Editor, System Monitor, System Info, Diff (D-059) | Activity feed (the Activity panel also holds notifications, D-087); Editor module with `IEditorService` and a text engine that can grow into the editor app (D-085); System module over `IResourceSampler` and `ISystemInfoSource`; chart view; Diff panel | M6, M4, M9 |
| Android-ready core (D-060) | UI-free, OS-neutral Core; seams in 2.5; `Platforms` on descriptors | M1, M9 |
| Built-in documentation (D-061) | Doc metadata in descriptors (examples mandatory), Docs panel, F1, `Help`, `search_docs`; the pipeline of 10.10 | M1, M2, M10 |
| One AI harness, other backends deferred (D-062) | `XTerminal.Ai` with one queue and pipeline; `IChatClient` only | M3 |
| `?` fuzzy command (D-063) | `?` lines go to the harness and fill the input; unparsed lines get the index chooser and a hint | M1, M2 |
| New, not retro (D-065) | Familiarity by translation only: teaching packs and teaching-only entries (4.5, AQ-80), `?` (D-063), operator diagnostics that point to the new way (AQ-78), docs pages such as "Coming from bash or PowerShell" (10.10); no compatibility layers; a merit note on each kept convention (Ctrl+C, `%VAR%`, Nerd Font glyphs; scheme import is cut, D-086) | M1, M2, M10 |
| Five doc audiences (D-066) | Generated reference plus shipped `docs/user` and `docs/extending` Markdown, extensions indexed at load (10.10); design docs not shipped | M1, M10 |
| Edge pulse (D-017) | Status stream rules, one attention model | M7 |
| Command library (D-018) | Search index, templates, placeholders in the input editor, My Library tab | M1, M2, M4 |
| Settings (D-019, D-056), the AI changes settings (D-074) | Settings registry, theme tokens, hot reload, `Set`; setting rows in `search_commands`, previewed and undoable `Set` from the AI, user-only keys | M1, M3, M10 |
| Input editor (D-023) | Section 4.9 | M2, M4 |
| Session restore (D-024) | Restore store, layouts | M6, M10 |
| Themes and fonts (D-025, D-054) | Token packs (no scheme import, D-086), Fluent icons; dark-only cyan look with strong glass, the one drawing path (Glass order: AQ-94; Glass only: D-086) | M10 |
| AI capabilities (D-008), safe commands (D-012, D-038) | Context from blocks; five tools; policy store with provenance floor | M1, M2, M3, M6 |
| No remote (D-051) | `ssh` routed to a separate window by its profile | M9 |
| Project awareness, smart CLI, rich output (design/ideas/dotnet-integration.md) | `Show project`, status item, `--cli-schema` completion, `Diagnostic`/`TestResult` items, clickable stack frames | M1, M4, M9 |
| `dotnet new` template completion | `Create project` with a template value type (data source to verify) | M4 |
| `dotnet watch` status effect | `Watch` (project reading) status item (text lines, flagged fragile) | M7, M9 |
| C# REPL; C# scripts as commands | REPL route open: Roslyn is not shipped (D-084, replacing AQ-52's out-of-process Roslyn host); scripts are layer 4, compiled with the installed SDK (D-084) | M10 |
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
| contributing/process.md | VT conformance, golden screens, shell-integration tests | Applied: `contributing/process.md` now points to section 10.7 (AQ-46, D-067) |
| design/requirements.md | R-001 (Q-010 grid), R-002 ("WindowsML powered", Q-004), R-003 (Q-002 input ownership), R-004 "needs shell integration", R-009 (Q-006), R-012 ("Tabs and panes"), R-016 ("terminal centered ... extras"), R-017/R-018 resolved Q-refs; every row still "Proposed" | Applied: rows reworded as in section 11.1 and marked Accepted with their decision IDs; R-024 to R-036 added for later decisions |
| D-008 | "chat history per tab" | Already superseded by D-058; mark the clause in place |
| D-015, D-055 | Panel lists; D-055's "one taskbar entry, a tray icon" | `design/panels.md` is the list; D-057 settled tray only |
| D-017 | "a long command finishing in a background tab" | "...while its Console isn't visible" |
| D-038, D-053 | "the current tab", "each tab" | "the current Console", "each Console" (AQ-14) |
| D-038 | "Input typed while echo is off" | "Input typed into a running program" (xTerminal can't see echo state; 7.3) |
| D-023 vs D-063 | Ghost text "from the AI" vs "the model is never called automatically" | Settled: no AI ghost text; ordinary completion ghost text stays (AQ-68, D-067) |
| `design/panels.md` | Files "drag into a Console" | Realised as drop-on-Console (6.1); no change needed |
| `design/panels.md`, `design/proposals/ai-harness.md` §8 | Problems "Ask AI to fix"; inline "Fix" and "Summarise" | Settled: "Fix" is Explain with the diagnostic and its span; Summarise moves to the backlog (AQ-91, D-069) |
| `design/panels.md` row 1 | Console "has its own current folder, history and tab" | "own Here, history and environment overlay" (AQ-14); applied in `design/panels.md` |
| D-063 | "the only trigger" could be read as forbidding `Explain` and `Create command ... With Assistant` | `?` is the only free-text trigger in the input line; named AI commands and result actions are explicit, user-initiated invocations under D-062 (8.5) |
| D-064, `design/proposals/aliases.md` | "Multi-step needs go to the Command Library or script commands", but library entries are single templates (10.2) | Settled: Steps entries (AQ-79, D-069) |
| D-066 | "generated from metadata at build time" | Build time for built-ins; plugin, script, AI-written, extension, MCP and alias docs are indexed at load (10.10) |
| D-014 | Glass fallback starts with Mica, which isn't see-through (D-054) | Settled: Acrylic → tint → opaque, Mica optional (AQ-94, D-069) |
| D-014 | Performance mode as the default, Glass as a setting | Superseded: only Glass ships; Performance mode is dropped (D-086) |
| D-018 | Community cheat sheets and curated library packs as sources | Cut (D-087; curated library: owner to confirm, D-087) |
| D-025 | Windows Terminal and iTerm2 scheme import | Cut (D-086): program colours are stripped, so a 16-colour palette has nothing to colour |
| D-030 | Layer 2 extensions and MCP in the "first version" | Superseded: the control API is in v1; third-party out-of-process extensions, MCP in and MCP out come after v1 (D-087) |
| D-055 | HUD mode timing | Superseded: floating panels inside the window in M4, the desktop-wide HUD Later (D-086); the concept stays |
| D-047, D-067 (AQ-35) | Scripts compiled with Roslyn against `app\ref\` | Superseded: compiled with the installed .NET SDK; Roslyn and `app\ref\` not shipped (D-084) |
| D-015, D-059 | Notifications as a separate panel | Merged: one Activity panel with a filter (D-087) |
| `design/proposals/ai-harness.md` §2, §3, §8, §9 | Every command as a tool; `SearchDocs`, `GetBlockResult`, `ReadFile`, `ListCommands`; "5–15 command schemas" vs ≤ 8 descriptors; cards with "Run / Edit / Preview" vs Approve / Edit / Deny; `New Command` vs `Create Command ... With Assistant`; fuzzy commands "become blocks" vs history entries; files added to context | Align with the five tools after AQ-30: one shortlist size, one card button set, one AI-authoring name (AQ-48), `?` exchanges as history entries, `ReadFile` either a read-only `View` through `run_command` or dropped. `SearchDocs` stays the concept name. A pointer note is in the proposal. |
| `design/proposals/native-command-environment.md` | Free text goes to the AI (vs D-063); every command is an AI tool (vs 8.3); LibGit2Sharp and `Git Status`/`Git Commit`/`Git Log` (vs AQ-28, D-049); dotnet through in-process MSBuild APIs (vs 7.8); `IAsyncEnumerable<Result> RunAsync` (vs the push writer); session "variables ... per tab" (vs AQ-14); D-024 "workspaces" (vs AQ-41); §5(b) colour question | Banner added: direction accepted (D-044), superseded in detail by this document, kept as rationale; §5(b) is answered by AQ-21 and §6's D-024 row by AQ-41. Body not rewritten. |
| `design/proposals/aliases.md` | Arguments always appended | Applied: the leftover-token rule of 4.5 is in the proposal (AQ-10). The proposal is now replaced by `design/proposals/vocabulary.md` (D-072). |
| D-045, D-053 | Verb + Noun names (`Copy Folder`, `Show Changes`); a noun dropped only when the verb alone is unambiguous; `DefaultForVerb` | Superseded by D-070: one word, then arguments; kind words and plain readings by shape (4.1, 4.2). `Navigate` stays. design/decisions.md keeps the old names as history. |
| D-064 | Aliases as a separate system with My Aliases | Superseded by D-072: other spellings in the Vocabulary (4.5); teaching packs and the arrow kept |
| `design/proposals/documentation.md` | "An analyzer fails the build" | Applied as a banner: registry validation for built-ins now, analyzers when third-party loading ships (9.6); body not rewritten |
