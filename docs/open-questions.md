# Open questions

> **D-044 changed the model:** xTerminal is now a native command environment, not a terminal
> emulator. Questions about shells, PTYs and VT emulation below are obsolete. The live questions
> for the new model are N-01..N-07 in `proposals/native-command-environment.md`.

When a question is answered, record the outcome in `decisions.md` and mark the question
**Resolved (D-xxx)** here. Questions are grouped by the round in which we plan to discuss them.

## Round 1: questions that shape the architecture

### Q-001: Terminal emulator or shell?
**Resolved (D-001, provisional):** terminal emulator.
Does xTerminal host existing shells (pwsh, bash, zsh, cmd) through a pseudo-terminal, like
Windows Terminal, WezTerm or Ghostty? Or is it its own shell, or both?

### Q-002: Who owns the input line?
**Resolved (D-002, provisional):** xTerminal owns it. Design details are in Q-040.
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
**Resolved (D-003, provisional):** Windows first. Order of macOS/Linux is TBD.
Windows, macOS, Linux (X11 and/or Wayland)? Which is primary for v1?

### Q-004: AI assistant runtime vs. cross-platform
**Partly resolved:** the AI is core (D-004). The runtime is still open; it's being compared in `research/ai-runtime.md`.
As far as we know, Windows ML is Windows-only (to be verified by research). Options:
- The AI is Windows-only at first.
- The AI sits behind a backend abstraction: Windows ML on Windows, another runtime
  (e.g. ONNX Runtime) elsewhere, and possibly Ollama or a remote API as further backends.
- Is the model bundled or downloaded on demand? Is the AI optional or core?

### Q-005: Audience and v1 scope
**Resolved:** public, open source, meant for others to use (D-006). GPL-3.0 (D-011). Milestone order and "1.0 when the owner says so" (D-033).
Is this a personal tool, an open-source project or a product? What's the minimum v1 cut, and
which notes are "later"?

### Q-006: Extension model (decides R2R vs. NativeAOT)
**Resolved (D-005, D-030):** ReadyToRun, with layered extensions. Layer 3 accepted (D-032).
NativeAOT generally can't load .NET plugin assemblies at runtime (to be verified). Options:
- In-process .NET plugins → points to R2R/JIT.
- Out-of-process extensions (separate executables over JSON-RPC/stdio) → NativeAOT-compatible,
  any language, crash-isolated.
- Embedded scripting or WASM plugins → NativeAOT-compatible, sandboxed.
- What are "custom commands"? Aliases and snippets, scripts, or full plugins?

### Q-007: What do ".NET integration" and "IDE integration" mean concretely?
**Resolved (D-007, provisional):** deep .NET integration now; no IDE integration yet, but keep the code embeddable. Feature ranking is Q-041.
For example: awareness of the `dotnet` CLI (clickable build errors, test results), a C# REPL
or scripting, embedding xTerminal as a control inside VS, Rider or VS Code, or exposing a
library that other .NET apps can host?

### Q-040: Input editor design
**Largely resolved (D-035, D-037).** Remaining details are covered in `research/shell-integration.md`.
- How do we detect "at a prompt" vs. "a program is running" reliably for each shell?
- Completion sources and their priority: shell-native queries (e.g. PowerShell `TabExpansion2`,
  bash `compgen`), completion specs, file system, history, AI.
- Multi-line editing, vi/emacs keybindings, and how it hands the line to the shell (paste vs. keys).
- What happens inside ssh sessions and nested shells?

### Q-041: Which .NET integration features matter most?
**Resolved (D-009, provisional).**

### Q-042: When may the AI run commands?
**Policy resolved (D-012):** approval needed unless known safe. Still open: how "safe" is
decided. Options considered: always ask; ask unless the command is on an allowlist or classified read-only; a
per-session "auto" mode; never for destructive commands (rm, git push --force, format, ...).

### Q-043: AI model format and first backend
**Resolved (D-010):** llama.cpp / GGUF first.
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

- Q-010: UI framework and renderer. **Resolved (D-013): Avalonia 12 + swappable grid renderer.**
- Q-011: VT parser and emulation core: build, port or adopt?
  **Resolved (D-043):** write our own engine, in tiers, with differential testing against a
  reference engine.
- Q-012: Media pipeline for images and GIFs (video dropped, D-021).

## Round 3: feature details

- Q-020: **Resolved (D-018).** Command library: what goes in it (user snippets, curated library, tldr-style docs,
  history, AI-generated)? Local or synced?
- Q-021: **Dropped (D-021).** Inline video: what triggers it (built-in command, custom escape sequence, file preview)?
- Q-022: **Resolved (D-015).** What are the "extras" in the layout (AI chat, command library, git panel, file tree,
  ...)?
- Q-023: **Format resolved (D-019): JSON.** Config format (JSON / TOML / YAML), file location, hot reload, and the relationship
  to the settings panel.
- Q-024: **Resolved (D-016).** Menus: a traditional menu bar (File/Edit/View...), a command palette, or both?
- Q-025: **Resolved (D-026).** Syntax highlighting of output (logs, JSON, diffs) as well as of input?
- Q-026: **Scope resolved (D-020).** Still open: libgit2 (LibGit2Sharp) vs. the git CLI. Git integration scope: status bar, prompt info, a panel, diff viewer, staging UI?
- Q-027: **Resolved (D-017).** Edge-pulse semantics: which events (command success/failure, long command finished,
  bell, AI attention), colors, and per-pane or whole-window?

## Round 4: quality and process

- Q-030: **Resolved (D-022).** Performance targets (startup time, input latency, throughput, memory).
- Q-031: Testing strategy (VT conformance, e.g. vttest/esctest; rendering snapshots).
- Q-032: Licence, distribution and updates (installer, winget, Homebrew, packages).
  **Resolved:** GPL-3.0 (D-011), self-contained (D-029), installer with manual updates (D-031).
  Installer tooling is still open. Background
  for the licence choice:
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
- Q-035: **Resolved (D-028): no CLA.** Contributions: CLA or not? This affects whether the owner can later relicense the core
  for their IDE.
- Q-033: Accessibility. **Resolved (D-038):** screen-reader access to terminal text,
  honour Windows "reduce motion" for pulses, a high-contrast theme.
- Q-034: **Resolved (D-038):**
  - Clipboard reads by programs (OSC 52) are prompt-gated.
  - Links open with Ctrl+click.
  - The AI sees only the current tab unless shared.
  - Input typed while echo is off (passwords) is never recorded.
- Q-042: **Resolved (D-038):** an editable built-in allowlist of read-only commands.
  Destructive patterns always ask.
- Q-033 (original): (screen readers, high contrast, font scaling).
- Q-034: Security (escape-sequence injection, extension permissions, AI data stays local).
