# xTerminal design documentation

Status: **Design phase.** No implementation work starts until the design is agreed.

## How these docs are organized

| Doc | Purpose | Status |
| --- | --- | --- |
| [notes/original-notes.md](notes/original-notes.md) | The owner's original idea list, verbatim. Never edited. | Source |
| [vision.md](vision.md) | What xTerminal is, who it's for, design pillars and non-goals. | Draft |
| [requirements.md](requirements.md) | Features derived from the notes and later decisions, with IDs, status and dependencies. | Status per row; nearly all Accepted |
| [decisions.md](decisions.md) | Decision log: what was decided, when, why, and what was rejected (D-001..D-072). | Living log |
| [architecture.md](architecture.md) | Synthesized architecture: modules, command model and language, execution engine, results and panels, external programs, AI, extensibility, cross-cutting concerns, risks. §13 holds the owner questions **AQ-01..AQ-69**, **AQ-77..AQ-95** (§13.9) and **AQ-96..AQ-100** (§13.10, open). §4 and §9.6 hold the one-word command language (D-070). | Proposed (draft for owner review) |
| [roadmap.md](roadmap.md) | Milestones M0..M5 with scope, exit criteria and risks. Holds the owner questions **AQ-70..AQ-76**. The owner accepted the milestone order (D-067, AQ-70). | Accepted (AQ-70, D-067) |
| [design-language.md](design-language.md) | Visual and verbal identity: colours, glass, shape, density, motion, icons, voice (DL-01..DL-09). | Draft; foundations decided (D-054, D-067) |
| [panels.md](panels.md) | Running list of every panel (tile), with status and source decisions. | Living list |
| [open-questions.md](open-questions.md) | Early questions (Q-xxx), grouped by topic, plus an index of where every question family lives. Every Q-item is resolved, superseded or dropped. AQ-77..AQ-95 are resolved (D-069, D-070, D-071); the open owner questions are AQ-96..AQ-100 (architecture §13.10), plus AQ-48 (the verb list), which D-070 sends back to the owner. | Historical, with index |
| [process.md](process.md) | Engineering process: CI, testing, releases, community files. | Accepted (D-041, D-042) |
| [proposals/native-command-environment.md](proposals/native-command-environment.md) | The native command model behind D-044 (N-01..N-08). Superseded in detail by architecture.md; kept as rationale. | Direction accepted (D-044) |
| [proposals/documentation.md](proposals/documentation.md) | Built-in documentation for the user and the AI. | Principle accepted (D-061); design Proposed |
| [proposals/ai-harness.md](proposals/ai-harness.md) | How one AI harness gets reliable behaviour from a small local model. | Proposed (D-062) |
| [proposals/vocabulary.md](proposals/vocabulary.md) | The Vocabulary table: fixed command ids, default words, the user's own words, other spellings (aliases) and the `→` arrow. | Principle accepted (D-072); design Proposed |
| [proposals/aliases.md](proposals/aliases.md) | Aliases as modular, user-definable packs. | **Superseded (D-072)** by `proposals/vocabulary.md`: aliases are now the Vocabulary's "other spellings" column. Kept as a short pointer to where each part moved. |
| [research/](research/README.md) | Background findings on technologies (with sources and dates). The terminal-internals pages are background only since D-044. | Evidence, not decisions |
| [ideas/dotnet-integration.md](ideas/dotnet-integration.md) | .NET integration brainstorm, not yet committed scope (D-007, D-009). | Brainstorm |

## Target structure (D-066)

The docs serve five audiences. Once the current architecture revision is finished, the folders
will be reorganized like this:

| Folder | Audience | Contents | Shipped in the app |
| --- | --- | --- | --- |
| `docs/design/` | Owner, contributors | Vision, requirements, decisions, proposals, panels, design language, open questions, research, notes | No |
| `docs/architecture/` | Contributors, AI agents | Overview plus one page per module | No |
| `docs/user/` | Users (and the in-app AI) | Getting started, concepts, how-to guides, troubleshooting. Reference is **generated** from metadata | Yes (Docs panel) |
| `docs/extending/` | Extension authors | Plugin SDK, script commands, JSON packs, control API, MCP | Yes |
| `docs/contributing/` | Contributors, AI agents | Build, test, code layout, conventions, process, release | No |
| `/AGENTS.md` (repo root) | AI coding agents | Short rules and pointers: build and test commands, where things live, the principles that must not be broken (D-044, D-048, D-065) | No |

## Conventions

- Nothing counts as a decision until it's recorded in `decisions.md`.
- Every item has a stable ID that is never renumbered: requirements `R-xxx`, decisions `D-xxx`,
  early questions `Q-xxx`, architecture and roadmap questions `AQ-xx`, proposal questions `N-xx`,
  design-language questions `DL-xx`, panel questions `P-xx`, spikes `S-xx` and opportunities `OP-xx`.
- An AQ is open until `decisions.md` records an answer. D-067 records the owner's answers for
  AQ-01..AQ-76: the ones not named there are accepted as recommended and can be revisited,
  except AQ-67, which D-068 answers differently (Windows 11 only). D-069 accepts the recommendations
  for AQ-77..AQ-95, except AQ-81 (replaced by D-070, one-word commands) and AQ-93 (answered no by
  D-071: feedback comes through GitHub issues). The open questions are AQ-96..AQ-100
  (architecture §13.10), plus AQ-48 (the verb list), which D-070 sends back to the owner.
- Research findings are evidence, not decisions. Each finding cites its source and the date it was checked.
