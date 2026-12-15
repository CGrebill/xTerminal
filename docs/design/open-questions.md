# Open questions

> **Where open questions live now.** This file holds the early Q-items. Every Q-item below is
> resolved, superseded or dropped. Newer questions live elsewhere:
>
> | Where | IDs | State |
> | --- | --- | --- |
> | `architecture/open-questions.md` §13.1-13.8 | AQ-01 to AQ-69 | Resolved: D-067 (explicit answers and "accepted as recommended" for the rest) and D-068 (AQ-67: Windows 11 only, not the recommendation). AQ-48 (the verb list) was reopened by D-070 and is resolved again by D-073 (the 58-word list in §9.6); the Proposed D-070/D-072 language spec (architecture §4) would amend AQ-08 and AQ-10 |
> | `architecture/open-questions.md` §13.9 | AQ-77 to AQ-95 | Resolved: D-069 accepts the recommendations; AQ-81 is replaced by D-070 (one-word commands); AQ-93 is answered no by D-071 (feedback via GitHub issues) |
> | `architecture/open-questions.md` §13.10 | AQ-96 to AQ-100 (word choices in the D-070/D-072 language spec) | Resolved: D-073 accepts the recommendations (`Cancel`, `Switch effects`, `Show usage`, `Run #n`, `Watch #n`) |
> | `roadmap.md` | AQ-70 to AQ-76 | Resolved by D-067 (AQ-70 explicitly, the rest as recommended) |
> | `architecture/opportunities.md` §14 | OP-01 to OP-14; OP-15 to OP-19 | OP-01 to OP-14 adopted (D-067, AQ-69). OP-15 to OP-19 adopted (D-069). |
> | `design-language.md` | DL-04 (shape), DL-05 (density) | Resolved by D-067 via AQ-39 (accepted as recommended: 6-8 px radius, compact density); can be revisited |
> | `design-language.md` | DL-09 (status colours vs. cyan) | Resolved by D-067 via AQ-38 |
> | `design-language.md` "Still open" | AQ-94 (Glass fallback order) | Resolved (D-069): Acrylic first, then tint, then opaque; Mica optional |
> | `design-language.md` "Settled since (D-073)" | AQ-97 (`Switch effects`) | Resolved (D-073): `Switch effects Glass` / `Switch effects Performance`, separate from `Switch mode`; `HUD` kept; D-086 later dropped Performance mode |
> | `panels.md` | P-01 to P-03 | Resolved (D-058, D-059, P-03 in place) |
> | `proposals/native-command-environment.md` §7 | N-01 to N-03, N-08 | Resolved (D-045, D-046, D-047, D-049) |
> | `proposals/native-command-environment.md` §7 | N-04 colour → AQ-21; N-05 escape hatch → AQ-22 (and D-046); N-06 first wrappers → AQ-27; N-07 composition → AQ-11 | Resolved by D-067 (AQ-21 explicitly, the others as recommended). Related items AQ-78, AQ-79 and AQ-87 are accepted (D-069). |
>
> **No question is open.** Every Q-item, AQ, OP, DL, P and N question above is resolved,
> superseded or dropped (the last ones by D-073). What remains Proposed is design detail, not an
> open question: the D-070 language spec and the details of D-074 (the AI changing settings).
>
> **D-044 changed the model:** xTerminal is a native command environment, not a terminal
> emulator. Questions about shells, PTYs and VT emulation below are Superseded (D-044).

When a question is answered, record the outcome in `decisions.md` and mark the question
**Resolved (D-xxx)** here. Questions are grouped by the round in which we planned to discuss them.

## Round 1: questions that shape the architecture

### Q-001: Terminal emulator or shell?
**Superseded (D-044).** Was resolved as "terminal emulator" (D-001, provisional). D-044 replaced
that: xTerminal hosts no shells and emulates no terminal; commands are native C#.
Does xTerminal host existing shells (pwsh, bash, zsh, cmd) through a pseudo-terminal, like
Windows Terminal, WezTerm or Ghostty? Or is it its own shell, or both?

### Q-002: Who owns the input line?
**Superseded (D-044).** Was resolved as "xTerminal owns it" (D-002). With no external shell, the
input line is always xTerminal's own editor (D-023, architecture §4.9).
Tab completion, syntax highlighting, the command library and edge-pulse status all depend
on this.
- **(a) Shell owns input.** A classic terminal. Completion and highlighting come from the shell
  (PSReadLine, zsh plugins, ...). xTerminal learns about prompts, commands and exit codes from
  shell-integration escape sequences (OSC 133 style).
- **(b) xTerminal owns an input editor.** The app has its own command-line editor with its own
  completion, highlighting, AI suggestions and library insertion, then sends the finished line
  to the shell. This is richer, but full-screen and interactive programs need fallbacks.
- **(c) Hybrid.** Shell owns input by default; an app-owned editor or overlay is optional.

### Q-003: Which platforms, and in what order?
**Resolved (D-003, D-068):** Windows 11 only (x64 first). The core stays OS-agnostic (D-060).
Windows, macOS, Linux (X11 and/or Wayland)? Which is primary for v1?

### Q-004: AI assistant runtime vs. cross-platform
**Resolved (D-010, D-062):** llama.cpp through LLamaSharp with Gemma 4 E2B GGUF, behind
`IChatClient`. Models are downloaded on demand. Other backends (Windows ML, Ollama, remote APIs)
are deferred. The AI is core (D-004).
As far as we know, Windows ML is Windows-only (to be verified by research). Options:
- The AI is Windows-only at first.
- The AI sits behind a backend abstraction: Windows ML on Windows, another runtime
  (e.g. ONNX Runtime) elsewhere, and possibly Ollama or a remote API as further backends.
- Is the model bundled or downloaded on demand? Is the AI optional or core?

### Q-005: Audience and v1 scope
**Resolved:** public, open source, meant for others to use (D-006). GPL-3.0 (D-011). "1.0 when the
owner says so" (D-033). The milestone order is now the roadmap's M0 to M5 (D-067, AQ-70).
Is this a personal tool, an open-source project or a product? What's the minimum v1 cut, and
which notes are "later"?

### Q-006: Extension model (decides R2R vs. NativeAOT)
**Resolved (D-005, D-030, D-032):** ReadyToRun, with layered extensions. "Custom commands" are
native commands, C# script commands (D-044, D-047) and aliases (D-064), which are now the
"other spellings" column of the Vocabulary table (D-072).
NativeAOT generally can't load .NET plugin assemblies at runtime (to be verified). Options:
- In-process .NET plugins → points to R2R/JIT.
- Out-of-process extensions (separate executables over JSON-RPC/stdio) → NativeAOT-compatible,
  any language, crash-isolated.
- Embedded scripting or WASM plugins → NativeAOT-compatible, sandboxed.
- What are "custom commands"? Aliases and snippets, scripts, or full plugins?

### Q-007: What do ".NET integration" and "IDE integration" mean concretely?
**Resolved (D-007, D-009, provisional):** deep .NET integration now through native wrappers
(D-046); no IDE integration yet, but keep the core embeddable. D-007's "terminal core" now reads
as the command engine and session model (D-067, AQ-47).
For example: awareness of the `dotnet` CLI (clickable build errors, test results), a C# REPL
or scripting, embedding xTerminal as a control inside VS, Rider or VS Code, or exposing a
library that other .NET apps can host?

### Q-040: Input editor design
**Superseded (D-044).** The questions below are about shell prompts, shell completion and ssh.
The input editor is now xTerminal's own (D-023, amended by D-067 for AQ-68 and AQ-12): completion
comes from command metadata, and remote shells are out of scope (D-051).
- How do we detect "at a prompt" vs. "a program is running" reliably for each shell?
- Completion sources and their priority: shell-native queries (e.g. PowerShell `TabExpansion2`,
  bash `compgen`), completion specs, file system, history, AI.
- Multi-line editing, vi/emacs keybindings, and how it hands the line to the shell (paste vs. keys).
- What happens inside ssh sessions and nested shells?

### Q-041: Which .NET integration features matter most?
**Resolved (D-009, provisional).** First wrappers in order: Files, git, dotnet, NuGet, System
(D-067, AQ-27).

### Q-042: When may the AI run commands?
**Resolved (D-012, D-038):** an editable built-in allowlist of read-only commands. Destructive
patterns always ask. Under D-044, safety is per-command metadata.
Options considered: always ask; ask unless the command is on an allowlist or classified
read-only; a per-session "auto" mode; never for destructive commands (rm, git push --force,
format, ...).

### Q-043: AI model format and first backend
**Resolved (D-010):** llama.cpp / GGUF first. The benchmark is spike S-10, with its go bar set by
D-067 (AQ-73).
Owner's dev hardware: AMD Radeon RX 6500 XT (4 GB VRAM) and 16 GB DDR4-3200.
- llama.cpp's Vulkan backend supports this card. ROCm/HIP is not a dependable path for it.
- E2B at Q4 text-only is about 3.1 GB of weights plus KV cache. That probably fits a 4 GB card,
  barely, so plan for partial offload or CPU.
- E4B (about 5 GB at Q4) won't fit in 4 GB of VRAM, and partial offload is hurt by the card's
  PCIe x4 link.
- Benchmark spike: measure time to first token and tokens/s for E2B Q4 with Vulkan, Vulkan
  partial offload and CPU only, using text-only (no mmproj). Default model tier is chosen from
  the results.
From `research/ai-runtime.md`:
- **(A) Windows ML first.** ONNX model via ONNX Runtime GenAI on Windows ML. Gets NPU access and
  vendor GPU providers. The catch: no official Gemma 4 E2B ONNX build in the right layout exists,
  so we'd convert and validate it ourselves.
- **(B) GGUF first.** llama.cpp via LLamaSharp everywhere, using Google's official Gemma 4 GGUF.
  Windows ML is added later through its experimental GGUF API, reusing the same file.

Both keep `IChatClient` as the seam, plus optional Ollama/OpenAI-compatible backends. Needs a
benchmark spike on real hardware (time to first token, tokens/s, RAM).

## Round 2: technology choices (after Round 1 and research)

- Q-010: UI framework and renderer. **Superseded (D-044).** Was resolved as Avalonia 12 + a
  swappable grid renderer (D-013). Avalonia 12 stays; there is no grid renderer.
- Q-011: VT parser and emulation core: build, port or adopt? **Superseded (D-044).** There is no
  VT engine (D-043 is superseded too).
- Q-012: Media pipeline for images and GIFs (video dropped, D-021). **Resolved (D-021, D-044):**
  images are a result type decoded with SkiaSharp; background images and GIFs are a theme layer
  (architecture §6.2, §6.7; background GIF fallback per D-067, AQ-44).

## Round 3: feature details

- Q-020: **Resolved (D-018).** Command library: what goes in it (user snippets, curated library, tldr-style docs,
  history, AI-generated)? Local or synced? Shown as the My Library tab (D-057). Cheat-sheet
  lines that don't resolve to a command are reference-only (AQ-95, accepted, D-069).
- Q-021: **Dropped (D-021).** Inline video: what triggers it (built-in command, custom escape sequence, file preview)?
- Q-022: **Resolved (D-015, D-055, D-057, D-059).** What are the "extras" in the layout (AI chat, command library, git panel, file tree,
  ...)? Every surface is now a panel; the list is in `panels.md`.
- Q-023: **Resolved (D-019, D-040, D-056; D-067 via AQ-43).** Config format (JSON / TOML / YAML), file location, hot reload, and the relationship
  to the settings panel. JSON with comments, in the data folder next to the program, hot-reloaded,
  and the Settings panel writes the same files.
- Q-024: **Resolved (D-016; D-067 via AQ-40).** Menus: a traditional menu bar (File/Edit/View...), a command palette, or both?
  Palette first, plus a compact menu button with File, Edit, View, Console and Help.
- Q-025: **Resolved (D-026; D-067 via AQ-21).** Syntax highlighting of output (logs, JSON, diffs) as well as of input?
  Captured program text is plain; structured results bring their own views.
- Q-026: **Resolved (D-020; D-067 via AQ-28).** Git integration scope: status bar, prompt info, a panel, diff viewer, staging UI?
  libgit2 (LibGit2Sharp) vs. the git CLI: the git CLI, no libgit2 in v1. Conflicts and
  in-progress operations: accepted (AQ-88, D-069).
- Q-027: **Resolved (D-017; D-067 via AQ-38).** Edge-pulse semantics: which events (command success/failure, long command finished,
  bell, AI attention), colors, and per-pane or whole-window? The bell is gone (D-044); purple now
  means "AI is working" and violet means "needs approval".

## Round 4: quality and process

- Q-030: **Resolved (D-022; redefined by D-067 via AQ-44).** Performance targets (startup time, input latency, throughput, memory).
  The terminal metrics are replaced by architecture §10.6.
- Q-031: Testing strategy (VT conformance, e.g. vttest/esctest; rendering snapshots).
  **Superseded (D-044).** There is no VT to test. The new strategy is architecture §10.7
  (D-067, AQ-46).
- Q-032: Licence, distribution and updates (installer, winget, Homebrew, packages).
  **Resolved:** GPL-3.0 (D-011), self-contained (D-029), installer with manual updates (D-031),
  installer tooling Inno Setup subject to the licence check (D-067, AQ-49). Homebrew and other
  non-Windows packages are moot (D-068). The Windows ML note below is moot while other AI
  backends are deferred (D-062). Background for the licence choice:
  Owner is considering **PolyForm Noncommercial** or **GPL-3.0**. Known interactions:
  - PolyForm NC isn't an OSI open-source licence. Using xTerminal for work at a company would be
    commercial use and not permitted, which matters for a developer tool. It would also change D-006
    from "open source" to "source-available".
  - GPL-3.0: the Windows ML redistributable's licence forbids distributing it in a way that
    subjects it to a copyleft licence (`research/ai-runtime.md`). Bundling it with a GPL app
    needs review, or a design that avoids bundling it.
  - Either way: the owner can relicense their own code later, but outside contributions are
    locked to the chosen licence unless contributors sign a CLA. This matters for embedding the core
    into the owner's future IDE under different terms.
- Q-033: Accessibility (screen readers, high contrast, font scaling).
  **Superseded (D-044)** where it assumed a terminal: screen-reader access to "terminal text"
  becomes access through real controls (architecture §10.5). Still **Resolved (D-038):** honour
  Windows "reduce motion" for pulses and animations, and a built-in high-contrast theme. Font
  scaling: font sizes are settings (D-056) and text zoom applies everywhere (D-067, AQ-44).
- Q-034: Security (escape-sequence injection, extension permissions, AI data stays local).
  **Superseded (D-044)** where it assumed a terminal: escape-sequence injection, OSC 52,
  DECRQCRA and Kitty graphics no longer apply. Still **Resolved (D-038):**
  - Links open with Ctrl+click and show the target.
  - The AI sees only the current Console unless the user shares more (D-058).
  - Input typed into a running program is never recorded in history or AI context.
  - Extension permissions: D-030 and D-067 (AQ-58); privacy: D-067 (AQ-63).
- Q-035: **Resolved (D-028): no CLA.** Contributions: CLA or not? This affects whether the owner can later relicense the core
  for their IDE.
- Q-042: see Round 1 (resolved by D-012 and D-038).
