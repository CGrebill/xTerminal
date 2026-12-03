# xTerminal design documentation

Status: **Design phase.** No implementation work starts until the design is agreed.

## How these docs are organized

| Doc | Purpose |
| --- | --- |
| [notes/original-notes.md](notes/original-notes.md) | The owner's original idea list, verbatim. Never edited. |
| [vision.md](vision.md) | What xTerminal is, who it's for, goals and non-goals. |
| [requirements.md](requirements.md) | Features derived from the notes, with IDs, status and dependencies. |
| [decisions.md](decisions.md) | Decision log: what was decided, when, why, and what was rejected. |
| [open-questions.md](open-questions.md) | Everything not yet decided, grouped by topic. |
| [research/](research/) | Background findings on technologies (with sources and dates). |
| [ideas/](ideas/) | Brainstorm lists, not yet committed scope. |
| [roadmap.md](roadmap.md) | Milestone plan (needs rework after D-044). |
| [proposals/](proposals/) | Design proposals under discussion: native command environment, documentation, AI harness, aliases. |
| [architecture.md](architecture.md) | Synthesized architecture (draft for owner review): modules, command model and language, execution engine, results and panels, external programs, AI, extensibility, cross-cutting concerns, risks and open questions AQ-01..AQ-53. |
| [panels.md](panels.md) | Running list of every panel (tile), with status and source decisions. |
| [process.md](process.md) | Engineering process: CI, testing, releases, community files (accepted). |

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
- Requirements have stable IDs (`R-xxx`). Decisions have stable IDs (`D-xxx`). Questions have stable IDs (`Q-xxx`).
- Research findings are evidence, not decisions. Each finding cites its source and the date it was checked.
