# Roadmap

> **Provisionally accepted (2026-12-03).** Milestones are ordered so each one leaves a usable
> terminal and de-risks the next. There's no fixed "1.0" milestone: the owner declares 1.0 when they
> judge it good enough (D-033).

## M0: Spikes (prove the risky parts before building on them)
- Avalonia 12 on `net11.0`: self-contained ReadyToRun publish; measure startup and memory
  (D-013, D-029, D-022).
- Terminal engine bake-off: XTerm.NET vs. libghostty-vt behind `ITerminalEngine`. Measure
  throughput, memory, esctest2/vttest results and OSC 133 support (Q-011).
- Porta.Pty with the bundled ConPTY: check that Sixel, iTerm2 and Kitty image sequences pass
  through (`research/media.md`).
- Skia glyph-atlas renderer prototype: typing latency and scrolling at 60 fps.
- LLamaSharp + Vulkan on the RX 6500 XT (4 GB): Gemma 4 E2B Q4, time to first token, tokens/s,
  RAM/VRAM (D-010).

## M1: A terminal you can use every day
- PTY + engine + renderer; tabs and panes; profiles with auto-detected shells.
- JSON settings with hot reload; themes and scheme import; JetBrains Mono / Inter.
- Command registry, command palette and keybindings.
- Performance mode, plus Glass mode.
- Benchmark harness and VT conformance tests in CI.

## M2: Shell integration and the input editor
- Automatic shell-integration injection: PowerShell 7 / Windows PowerShell first (D-037), then bash, zsh, fish, cmd.
- Input editor (D-035): full app-owned editor at known prompts, overlay mode elsewhere, and
  passthrough for running programs. Standard keys, multi-line, syntax highlighting, completion
  engine (PowerShell `TabExpansion2` first; Carapace for bash/zsh/fish), ghost text.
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
- Inline images and GIFs (Sixel, iTerm2, Kitty); background images and GIFs.
- Session restore; installer; documentation.

## Later
- C# REPL session type and C# script commands (D-009).
- macOS and Linux (D-003).
- Dedicated GPU renderer, if measurements call for it (D-013).
- Windows ML backend (D-010).
