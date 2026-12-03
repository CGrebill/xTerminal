# Open questions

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
**Partly resolved:** public, open source, meant for others to use (D-006). Licence and v1 cut are still open.
Is this a personal tool, an open-source project or a product? What's the minimum v1 cut, and
which notes are "later"?

### Q-006: Extension model (decides R2R vs. NativeAOT)
**Partly resolved:** ReadyToRun (D-005, provisional). The extension mechanism itself is still open.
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
- How do we detect "at a prompt" vs. "a program is running" reliably for each shell?
- Completion sources and their priority: shell-native queries (e.g. PowerShell `TabExpansion2`,
  bash `compgen`), completion specs, file system, history, AI.
- Multi-line editing, vi/emacs keybindings, and how it hands the line to the shell (paste vs. keys).
- What happens inside ssh sessions and nested shells?

### Q-041: Which .NET integration features matter most?
Rank the ideas in `ideas/dotnet-integration.md`.

## Round 2: technology choices (after Round 1 and research)

- Q-010: UI framework and renderer (e.g. Avalonia, Uno, custom on Silk.NET/Vulkan/D3D/Metal).
- Q-011: VT parser and emulation core: build, port or adopt?
- Q-012: Media pipeline for images, GIFs and video.

## Round 3: feature details

- Q-020: Command library: what goes in it (user snippets, curated library, tldr-style docs,
  history, AI-generated)? Local or synced?
- Q-021: Inline video: what triggers it (built-in command, custom escape sequence, file preview)?
- Q-022: What are the "extras" in the layout (AI chat, command library, git panel, file tree,
  ...)?
- Q-023: Config format (JSON / TOML / YAML), file location, hot reload, and the relationship
  to the settings panel.
- Q-024: Menus: a traditional menu bar (File/Edit/View...), a command palette, or both?
- Q-025: Syntax highlighting of output (logs, JSON, diffs) as well as of input?
- Q-026: Git integration scope: status bar, prompt info, a panel, diff viewer, staging UI?
- Q-027: Edge-pulse semantics: which events (command success/failure, long command finished,
  bell, AI attention), colors, and per-pane or whole-window?

## Round 4: quality and process

- Q-030: Performance targets (startup time, input latency, throughput, memory).
- Q-031: Testing strategy (VT conformance, e.g. vttest/esctest; rendering snapshots).
- Q-032: Licence, distribution and updates (installer, winget, Homebrew, packages).
- Q-033: Accessibility (screen readers, high contrast, font scaling).
- Q-034: Security (escape-sequence injection, extension permissions, AI data stays local).
