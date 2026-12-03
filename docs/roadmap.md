# Roadmap

> **Needs rework after D-044** (native command environment). M0–M2 below assume a terminal
> emulator and are obsolete; M3–M5 mostly carry over. A new roadmap will follow the
> architecture.
>
> **Previously provisionally accepted (2026-12-03).** Milestones are ordered so each one leaves a usable
> terminal and de-risks the next. There's no fixed "1.0" milestone: the owner declares 1.0 when they
> judge it good enough (D-033).

## M0: Spikes (prove the risky parts before building on them)
- Avalonia 12 on `net11.0`: self-contained ReadyToRun publish; measure startup and memory
  (D-013, D-029, D-022).
- Our own engine (D-043): prototype the parser and screen model behind `ITerminalEngine`. Measure
  throughput and memory. Set up esctest2/vttest and differential testing against a reference
  engine.
- Porta.Pty with the bundled ConPTY: check that Sixel, iTerm2 and Kitty image sequences pass
  through (`research/media.md`).
- Skia glyph-atlas renderer prototype: typing latency and scrolling at 60 fps.
- LLamaSharp + Vulkan on the RX 6500 XT (4 GB): Gemma 4 E2B Q4, time to first token, tokens/s,
  RAM/VRAM (D-010).

## M1: A terminal you can use every day
- PTY + our engine (Tier 1 core, D-043) + renderer; tabs and panes; profiles with auto-detected
  shells.
- JSON settings with hot reload; themes and scheme import; JetBrains Mono / Inter.
- Command registry, command palette and keybindings.
- Performance mode, plus Glass mode.
- Benchmark harness and VT conformance tests in CI.

## M2: Shell integration and the input editor
- Automatic shell-integration injection: PowerShell 7 first (D-037), then bash, zsh, fish, cmd.
- Input editor (D-035): full app-owned editor at known prompts, overlay mode elsewhere, and
  passthrough for running programs. Standard keys, multi-line, syntax highlighting, completion
  engine (PowerShell `TabExpansion2` first; Carapace for bash/zsh/fish), ghost text.
- Engine Tier 2: shell-integration marks, hyperlinks, mouse, synchronized output, progress.
- Edge pulse and status effects; output decorations (errors, paths, URLs, stack traces).

## M3: Developer features
- Panel host (dock or float) and the in-process module API. Built-in panels use it.
- .NET project awareness, smart `dotnet` CLI completion, rich build/test output, error list,
  test results.
- Git: status bar, changed files, stage/commit, diffs, log graph, branches, stash.
- Command library (all sources, local, import/export); file tree; notification history.

## M4: AI assistant
- `IChatClient` backend on LLamaSharp; model manager (download on demand, unload when idle).
- Chat panel per tab; context from screen and scrollback; explain errors; natural language
  to command.
- Command execution with the approval policy (D-012); MCP tools; .NET-aware context.

## M5: Extensibility and release
- Declarative packs; out-of-process JSON-RPC extensions plus the IDE control API; public C#
  plugin API.
- Engine Tier 3: inline images and GIFs (Sixel, iTerm2, Kitty), Kitty keyboard protocol.
- Background images and GIFs.
- Session restore; installer; documentation.

## Later
- C# REPL session type and C# script commands (D-009).
- macOS and Linux (D-003).
- Dedicated GPU renderer, if measurements call for it (D-013).
- Windows ML backend (D-010).
