# Requirements

> R-001 to R-023 come from [notes/original-notes.md](notes/original-notes.md). R-024 onward come
> from later owner decisions. xTerminal is a native command environment, not a terminal emulator
> (D-044): there is no PTY, no VT/ANSI emulation, no character grid and no hosted shell. Rows are
> worded for that model.
>
> **Status:** **Accepted** = an accepted decision covers the row (IDs given). **Proposed** = still
> needs an owner decision (the governing AQ is given). **Dropped** = removed by a decision.
> "Open detail" in the last column names an open question (AQ-77 to AQ-95, architecture §13.9)
> that refines an accepted row without changing it.
>
> Milestone placement follows `roadmap.md` (D-067, AQ-70). Many AQs below were accepted as
> recommended by default under D-067.

| ID | Requirement | Source note | Status | Depends on / tensions |
| --- | --- | --- | --- | --- |
| R-001 | GPU-composited UI rendering through Avalonia 12. Blocks and result views are real controls, virtualized for large results. No character grid and no grid renderer. | GPU Acceleration | Accepted (D-013, D-044) | Performance targets per architecture §10.6 (D-067, AQ-44) |
| R-002 | Local AI assistant on Gemma 4 E2B (or lighter): GGUF model through LLamaSharp behind `IChatClient`, downloaded on demand. One AI harness serves every AI surface. The original note asked for Windows ML; it is not the first backend. | WindowsML powered AI assistant | Accepted (D-010, D-062) | AI as a core feature is D-004 (Provisional). Other backends deferred (D-062). Model speed on the owner's GPU is checked by spike S-10 (go bar: D-067, AQ-73). |
| R-003 | Searchable command library: user snippets with typed placeholders, a curated library, community cheat sheets, history and saved AI entries, in one local index. Shown as the Command Index's My Library tab and in the palette. | Searchable command library | Accepted (D-018, D-057) | Open detail: how cheat-sheet lines are imported (AQ-95) |
| R-004 | Coloured edge-pulse notifications and status effects, driven by native command status and one attention model. Violet for "needs approval" and "needs input", purple for "AI is working". Honours reduce motion. | Colored edge pulse ... | Accepted (D-017, D-038, D-054, D-067 via AQ-38) | No shell integration needed. The old bell event is gone (D-044). |
| R-005 | Dark, modern, sleek look with strong see-through glass on floating surfaces and an optional Glass window mode (desktop blur). Performance mode is the default. | Dark, modern, sleek, glassy transparency | Accepted (D-014, D-054) | Open detail: Glass-mode fallback order on Windows 11 (AQ-94) |
| R-006 | Portable core: the core stays UI-free and free of Windows-only APIs, and OS services sit behind interfaces, so other platforms can follow later. Only Windows 11 is supported now (R-035). | Cross platform | Accepted (D-060, D-068) | Original note asked for cross-platform; D-068 limits support to Windows 11. D-003 (Windows first) is Provisional. |
| R-007 | Performant, against measured targets (warm start, keystroke latency, command start, captured output, large results, idle memory) | performant | Accepted (D-022, D-067 via AQ-44) | Targets per architecture §10.6, measured from the first slice |
| R-008 | Modular architecture: every part is a separate module behind a small interface | modular | Accepted (D-048) | |
| R-009 | Ahead-of-time compiled: the app ships self-contained and ReadyToRun, with JIT kept for plugins and C# scripts. Small helper executables may use NativeAOT. | R2R or NativeAOT | Accepted (D-029) | R2R over NativeAOT is D-005 (Provisional). Trimming is off because of plugin loading. |
| R-010 | Implemented in C#/.NET (repo currently targets `net11.0`). Commands and scripts are C#. | C#/.Net | Accepted (D-044, D-047) | |
| R-011 | Tab completion from command parameter metadata and value types | Tab completion | Accepted (D-044) | Grammar position rules per architecture §4.6 |
| R-012 | Several panels at once: panels tile with splits and stack as tabs, and a layout can hold several Consoles | Tabs and panes | Accepted (D-055, D-057) | See R-016 and R-024 |
| R-013 | Inline images and GIFs in results, as an image result type | Inline ... images, gifs | Accepted (D-021, D-044) | Terminal image protocols no longer apply |
| R-014 | Background images and GIFs (~~video~~) | ... background images, gifs, and video | Accepted, video dropped (D-021) | Background GIF fallback per D-067 (AQ-44) |
| R-015 | ~~Inline video~~ | ... and video | **Dropped (D-021)** | |
| R-016 | Two layout modes: **Tiled** (panels as tiles in one window) and **HUD** (each panel its own floating glass window over the desktop). Named, saved layouts. Switching keeps every panel's state. | Configurable UI ... | Accepted (D-055, D-057) | HUD defaults: always on top, ``Ctrl+` `` hotkey, tray icon (D-057). Open detail: first switch into HUD mode (AQ-92). |
| R-017 | In-app Settings panel: searchable, live preview of looks, reads and writes the same JSON settings files with comments kept, hot reload of external edits | In app settings panel | Accepted (D-019, D-056) | Storage per D-067 (AQ-43). See R-025. |
| R-018 | Compact menu button (File, Edit, View, Console, Help), generated from the command registry. The command palette is the primary command surface. | File menu | Accepted (D-016, D-067 via AQ-40) | |
| R-019 | Syntax highlighting of typed commands, plus code and diff views in results. Captured program text is plain, with only meaning-carrying decorations (errors, paths, URLs). | Syntax highlighting | Accepted (D-026, D-044, D-067 via AQ-21) | |
| R-020 | Git integration: status item, changed files, stage/unstage and commit, highlighted diffs, history graph, branch switching, stash, through a native git wrapper over the git CLI | Git integration | Accepted (D-020, D-046, D-067 via AQ-28) | Open details: conflicts and in-progress operations (AQ-88) |
| R-021 | Custom commands and extensions: JSON packs, out-of-process extensions, in-process plugins, C# script commands, AI-written commands, MCP | Support for custom commands/extensions | Accepted (D-030, D-032, D-047, D-050) | Timing per D-067 (AQ-34) |
| R-022 | .NET integration: project awareness, native `dotnet` wrappers (build, test, run), rich results, AI with .NET context | .Net integration | Accepted (D-046, D-067 via AQ-27) | Priorities are D-009 (Provisional). Open detail: re-running failed tests (AQ-89). |
| R-023 | Future IDE integration: no IDE work now; keep the core embeddable and offer the JSON-RPC control API | future IDE integration | Accepted, later (D-030) | The IDE door is D-007 (Provisional) |
| R-024 | Every surface is a panel (Console, AI Chat, Command Index, Files, Git, .NET Project, Problems, Test Results, Notifications, Settings, Editor, Diff, Activity, System Monitor, System Info, Docs). A layout may have no Console or several. The list lives in `panels.md`. | Later decision | Accepted (D-055, D-057, D-059, D-061) | With no Console, commands run in a hidden background session shown in Activity (D-067, AQ-55) |
| R-025 | Extensive settings for behaviour and looks. Every visual value is a theme token. Each setting carries metadata (type, default, range, description, category) that feeds the panel, the JSON schema, search, docs and the AI. | Later decision | Accepted (D-056) | |
| R-026 | Command Index panel with two tabs: **All Commands** (every command, with help and examples) and **My Library** (R-003) | Later decision | Accepted (D-057) | |
| R-027 | One shared AI Chat panel. Its context is the focused (or last-focused) Console; other Consoles can be referenced by name. It holds several conversations with history. | Later decision | Accepted (D-058) | Conversation retention per D-067 (AQ-54) |
| R-028 | Activity panel: every running and recently finished command across all Consoles, with progress, Stop and "go to block" | Later decision | Accepted (D-059) | |
| R-029 | Editor: a nano-like built-in text editor (keyboard-first, standard shortcuts, syntax highlighting, large files), its own module, usable as a panel and as a standalone window (e.g. as git's editor) | Later decision | Accepted (D-059); scope and placement Provisional | Standalone launch per D-067 (AQ-59). Open detail: opening at a line and column (AQ-86). |
| R-030 | System Monitor panel: live graphs of CPU, GPU, RAM, disk and network, with top processes; also the `Show Resource Usage` command | Later decision | Accepted (D-059) | |
| R-031 | System Info panel: hostname, OS edition and build, CPU, GPU and driver, memory, disks, displays, uptime, .NET runtimes and SDKs; also the `Show System Info` command | Later decision | Accepted (D-059) | |
| R-032 | Built-in documentation that matches the installed version and works offline: Docs panel, F1 and `Help`; the AI searches and cites it. Reference pages are generated from metadata. No website. | Later decision | Accepted (D-061, D-062, D-066) | |
| R-033 | A Console line starting with `?` is a request to the AI, which puts a real command in the input line for the user to run. The model is never called automatically; there is no AI ghost text. | Later decision | Accepted (D-063, D-067 via AQ-68) | Open detail: what a proposal shows before it runs (AQ-90) |
| R-034 | Aliases in packs (built-in teaching packs, plugin packs, the user's own **My Aliases**), each switchable. User aliases win. The `alias → Command` arrow is configurable. An alias never bypasses safety or approval. | Later decision | Accepted (D-049, D-064) | Open details: multi-step needs (AQ-79), teaching-pack coverage (AQ-80) |
| R-035 | Windows 11 only (x64 first). No Windows 10 support or fallbacks. | Later decision | Accepted (D-068) | See R-006 |
| R-036 | Session restore without profiles: the layout, Consoles, each Console's Here, the environment overlay and interrupted commands come back. Old block results are not restored by default. | Later decision | Accepted (D-024, D-067 via AQ-41, AQ-42) | D-067 drops D-024's profiles |
