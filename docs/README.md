# xTerminal documentation

Status: **Design phase.** No implementation work starts until the design is agreed.

## Folders (D-066)

The docs serve five audiences. Each audience has its own folder.

| Folder | Audience | Contents | Shipped in the app | State |
| --- | --- | --- | --- | --- |
| [design/](design/README.md) | Owner, contributors | Vision, requirements, decisions, proposals, panels, design language, open questions, roadmap, research, ideas, notes | No | In use |
| [architecture/](architecture/README.md) | Contributors, AI agents | An index page plus one page per architecture section (§1-§14) | No | In use |
| [contributing/](contributing/README.md) | Contributors, AI agents | Build, test, code layout, conventions, process, release | No | In use; build and layout Planned |
| [user/](user/README.md) | Users (and the in-app AI) | Getting started, concepts, how-to guides, troubleshooting. Reference is **generated** from metadata | Yes (Docs panel) | Outline; pages Planned |
| [extending/](extending/README.md) | Extension authors | Plugin SDK, script commands, JSON packs, control API, MCP | Yes | Outline; pages Planned |
| [/AGENTS.md](../AGENTS.md) (repo root) | AI coding agents | Short rules and pointers: build and test commands, where things live, the principles that must not be broken (D-044, D-048) and the guiding principle D-065. [/CLAUDE.md](../CLAUDE.md) points to it | No | In use |

## Design (`design/`)

| Doc | Purpose | Status |
| --- | --- | --- |
| [design/notes/original-notes.md](design/notes/original-notes.md) | The owner's original idea list, verbatim. Never edited. | Source |
| [design/vision.md](design/vision.md) | What xTerminal is, who it's for, design pillars and non-goals. | Draft |
| [design/requirements.md](design/requirements.md) | Features derived from the notes and later decisions, with IDs, status and dependencies. | Status per row; nearly all Accepted |
| [design/decisions.md](design/decisions.md) | Decision log: what was decided, when, why, and what was rejected (D-001..D-074). | Living log |
| [design/roadmap.md](design/roadmap.md) | Milestones M0..M5 with scope, exit criteria and risks. Holds the owner questions **AQ-70..AQ-76**. The owner accepted the milestone order (D-067, AQ-70). | Accepted (AQ-70, D-067) |
| [design/design-language.md](design/design-language.md) | Visual and verbal identity: colours, glass, shape, density, motion, icons, voice (DL-01..DL-09). | Draft; foundations decided (D-054, D-067) |
| [design/panels.md](design/panels.md) | Running list of every panel (tile), with status and source decisions. | Living list |
| [design/open-questions.md](design/open-questions.md) | Early questions (Q-xxx), grouped by topic, plus an index of where every question family lives. Every Q-item is resolved, superseded or dropped. AQ-77..AQ-95 are resolved (D-069, D-070, D-071), and AQ-96..AQ-100 and AQ-48's word list are resolved by D-073. **No owner question is open.** | Historical, with index |
| [design/proposals/native-command-environment.md](design/proposals/native-command-environment.md) | The native command model behind D-044 (N-01..N-08). Superseded in detail by the architecture; kept as rationale. | Direction accepted (D-044) |
| [design/proposals/documentation.md](design/proposals/documentation.md) | Built-in documentation for the user and the AI. | Principle accepted (D-061); design Proposed |
| [design/proposals/ai-harness.md](design/proposals/ai-harness.md) | How one AI harness gets reliable behaviour from a small local model. | Proposed (D-062) |
| [design/proposals/vocabulary.md](design/proposals/vocabulary.md) | The Vocabulary table: fixed command ids, default words, the user's own words, other spellings (aliases) and the `→` arrow. | Principle accepted (D-072); design Proposed |
| [design/proposals/aliases.md](design/proposals/aliases.md) | Aliases as modular, user-definable packs. | **Superseded (D-072)** by `design/proposals/vocabulary.md`: aliases are now the Vocabulary's "other spellings" column. Kept as a short pointer to where each part moved. |
| [design/research/](design/research/README.md) | Background findings on technologies (with sources and dates). The terminal-internals pages are background only since D-044. | Evidence, not decisions |
| [design/ideas/dotnet-integration.md](design/ideas/dotnet-integration.md) | .NET integration brainstorm, not yet committed scope (D-007, D-009). | Brainstorm |

## Architecture (`architecture/`)

| Doc | Purpose | Status |
| --- | --- | --- |
| [architecture/README.md](architecture/README.md) | Index: how to read the architecture, the design rationale, §1 product summary, and a table of every page with its section numbers. | Proposed (draft for owner review) |
| [architecture/language.md](architecture/language.md) and [§9.6 in extensibility.md](architecture/extensibility.md) | The one-word command language (D-070). The 58-word list in §9.6 is approved (D-073). | Proposed (D-070 spec); words Accepted |
| [architecture/ai.md](architecture/ai.md) (§8) and [§10.1 in cross-cutting.md](architecture/cross-cutting.md) | The AI subsystem, including the AI changing settings (D-074). | Principle accepted; details Proposed |
| [architecture/open-questions.md](architecture/open-questions.md) | §13: the owner questions **AQ-01..AQ-69**, **AQ-77..AQ-95** (§13.9) and **AQ-96..AQ-100** (§13.10). All are answered; none is open. | Answered |

The other pages cover modules (§2), the command model (§3), the engine (§5), results and UI (§6),
external programs (§7), extensibility (§9), cross-cutting concerns (§10), the cohesion map (§11),
risks (§12) and opportunities (§14). The index lists them all.

## Contributing (`contributing/`)

| Doc | Purpose | Status |
| --- | --- | --- |
| [contributing/README.md](contributing/README.md) | Index of the contributor docs. | Index |
| [contributing/building.md](contributing/building.md) | Prerequisites, build, test and publish. | Planned |
| [contributing/code-layout.md](contributing/code-layout.md) | The planned assemblies and dependency rules, summarised from architecture §2. | Planned; assemblies Accepted (AQ-01, D-067) |
| [contributing/conventions.md](contributing/conventions.md) | Naming rules, analyzers XT01xx, docs requirements, the decision log. | Rules Accepted; analyzer details Proposed (D-070 spec) |
| [contributing/process.md](contributing/process.md) | Engineering process: CI, testing, releases, community files. | Accepted (D-041, D-042) |

## User (`user/`)

| Doc | Purpose | Status |
| --- | --- | --- |
| [user/README.md](user/README.md) | Outline of the user wiki and a short "Concepts at a glance". Source of the in-app Docs panel (D-061, D-066). | Outline; pages Planned |

## Extending (`extending/`)

| Doc | Purpose | Status |
| --- | --- | --- |
| [extending/README.md](extending/README.md) | Overview of the extension layers and the outline of the extension author docs. | Outline; pages Planned |

## Conventions

- Nothing counts as a decision until it's recorded in `design/decisions.md`.
- Every item has a stable ID that is never renumbered: requirements `R-xxx`, decisions `D-xxx`,
  early questions `Q-xxx`, architecture and roadmap questions `AQ-xx`, proposal questions `N-xx`,
  design-language questions `DL-xx`, panel questions `P-xx`, spikes `S-xx` and opportunities `OP-xx`.
- Architecture section numbers are stable too. "Architecture §4.3" means subsection 4.3, on the
  architecture page for §4. The [architecture index](architecture/README.md) maps sections to pages.
- Paths in backticks are relative to the doc's top-level folder under `docs/` (`design/`,
  `architecture/`, `contributing/`, `user/` or `extending/`), even from a subfolder such as `design/proposals/`. A path
  into another top-level folder starts at `docs/`, without the `docs/` prefix: for
  example `architecture/language.md` §4.5 from a design doc, or `design/panels.md` from an
  architecture page. Research pages are cited by file name alone (`prior-art.md` §4); they live in
  `design/research/`.
- An AQ is open until `design/decisions.md` records an answer. D-067 records the owner's answers for
  AQ-01..AQ-76: the ones not named there are accepted as recommended and can be revisited,
  except AQ-67, which D-068 answers differently (Windows 11 only). D-069 accepts the recommendations
  for AQ-77..AQ-95, except AQ-81 (replaced by D-070, one-word commands) and AQ-93 (answered no by
  D-071: feedback comes through GitHub issues). D-073 accepts the recommendations for AQ-96..AQ-100
  (architecture §13.10) and approves AQ-48's word list, which D-070 had reopened. **No AQ is
  open.** What remains Proposed is design detail (the D-070 language spec, D-074's details), not
  open questions.
- Research findings are evidence, not decisions. Each finding cites its source and the date it was checked.
