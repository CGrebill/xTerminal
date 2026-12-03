# Requirements

> Derived from [notes/original-notes.md](notes/original-notes.md). Every item is **Proposed**
> until confirmed. Priority (v1 / later) is TBD (Q-005).

| ID | Requirement | Source note | Status | Depends on / tensions |
| --- | --- | --- | --- | --- |
| R-001 | GPU-accelerated rendering of the UI (no terminal grid since D-044) | GPU Acceleration | Proposed | UI stack choice (Q-010) |
| R-002 | Local AI assistant, model "Gemma4:E2B or lighter" | WindowsML powered AI assistant | Proposed | **Tension:** Windows ML is Windows-tied vs. cross-platform (Q-004). Model availability and format to be verified (research). |
| R-003 | Searchable command library | Searchable command library | Proposed | Contents and source TBD (Q-020). Input ownership (Q-002). |
| R-004 | Colored edge-pulse notifications and status effects | Colored edge pulse ... | Proposed | Needs command start/end and exit-code signals, i.e. shell integration (Q-002). |
| R-005 | Dark, modern, sleek look with glassy (blurred) transparency | Dark, modern, sleek, glassy transparency | Proposed | Window blur support differs by OS and compositor (research). |
| R-006 | Cross-platform | Cross platform | Proposed | Platform list and order (Q-003) |
| R-007 | Performant | performant | Proposed | Needs measurable targets (Q-030) |
| R-008 | Modular architecture | modular | Proposed | |
| R-009 | Ahead-of-time compiled: ReadyToRun or NativeAOT | R2R or NativeAOT | Proposed | **Tension:** NativeAOT restricts runtime plugin loading (Q-006) |
| R-010 | Implemented in C#/.NET (repo currently targets `net11.0`) | C#/.Net | Proposed | |
| R-011 | Tab completion | Tab completion | Proposed | Now from command parameter metadata (D-044) |
| R-012 | Tabs and panes (splits) | Tabs and panes | Proposed | |
| R-013 | Inline images and GIFs in output | Inline ... images, gifs | Proposed | Now an image result type (D-044); terminal image protocols no longer apply |
| R-014 | Background images and GIFs (~~video~~) | ... background images, gifs, and video | Accepted, video dropped (D-021) | |
| R-015 | ~~Inline video~~ | ... and video | **Dropped (D-021)** | |
| R-016 | Configurable layout: terminal centered with "extras" docked around it, **or** extras as floating windows over the terminal | Configurable UI ... | Proposed | What the "extras" are (Q-022) |
| R-017 | In-app settings panel | In app settings panel | Proposed | Config file format (Q-023) |
| R-018 | File menu | File menu | Proposed | Contents TBD (Q-024) |
| R-019 | Syntax highlighting | Syntax highlighting | Proposed | Of xTerminal's own command syntax, plus code and diffs in results (D-044) |
| R-020 | Git integration | Git integration | Proposed | Scope TBD (Q-026) |
| R-021 | Custom commands and extensions | Support for custom commands/extensions | Proposed | Extension model (Q-006) |
| R-022 | .NET integration | .Net integration | Proposed | Meaning TBD (Q-007) |
| R-023 | Future IDE integration | future IDE integration | Proposed (later) | Meaning TBD (Q-007); favors an embeddable core |
