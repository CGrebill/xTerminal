# Decision log

Each decision records its context, the options considered, the choice made, and why.
Entries are append-only. To change a decision, add a new entry that supersedes the old one.

## Template

```
## D-xxx: <title>
- Date:
- Status: Accepted | Superseded by D-yyy
- Context:
- Options considered:
- Decision:
- Rationale:
- Consequences:
```

---

Status values: **Provisional** (owner is leaning this way, open to revisit) and **Accepted** (settled).

## D-001: xTerminal is a terminal emulator, not a new shell
- Date: 2026-12-03
- Status: Provisional
- Context: The original notes mixed terminal and shell features. A new shell would mean a new
  command language that users must learn and that scripts don't target.
- Options considered: (a) terminal emulator hosting existing shells, (b) a new shell, (c) both.
- Decision: (a). xTerminal hosts existing shells (pwsh, cmd, bash, zsh, ...) through the OS
  pseudo-terminal. Shell-like conveniences (completion, highlighting, AI help) come from
  xTerminal's own input editor (D-002) instead of a new shell language.
- Rationale: The app-owned input editor delivers most of what a custom shell would offer
  without asking users to switch shells. A C# REPL/scripting session type remains possible
  later as an additional *session type*, not a replacement shell.
- Consequences: Needs PTY hosting (ConPTY on Windows) and a full VT emulator.

## D-002: xTerminal owns the input line (app-owned input editor)
- Date: 2026-12-03
- Status: Provisional
- Context: Tab completion, syntax highlighting, the command library, AI suggestions and
  edge-pulse status all depend on who owns the line being typed (Q-002).
- Options considered: shell-owned input, app-owned input editor (Warp-style), hybrid.
- Decision: App-owned input editor.
- Rationale: Enables consistent completion, highlighting, AI and library insertion across
  every shell.
- Consequences:
  - Requires reliable shell integration (prompt/command/exit-code marks, cwd reporting) for each
    supported shell, injected automatically.
  - Requires a **passthrough mode**: whenever a program is running (vim, htop, ssh, a REPL, a
    password prompt), keystrokes go straight to the PTY. We must detect when we're "at a prompt".
  - Needs a completion engine with multiple sources (shell queries, completion specs, file
    system, history, AI).
  - Remote shells (ssh) without integration fall back to classic passthrough behaviour.
  - Exact design is still open (see Q-040).

## D-003: Windows is the first platform; architecture stays cross-platform
- Date: 2026-12-03
- Status: Provisional
- Decision: Windows ships first. Platform-specific pieces (PTY, window effects, AI runtime,
  media decoding) sit behind interfaces so macOS/Linux can follow.
- Consequences: Platform-specific dependencies are allowed only behind an abstraction.

## D-004: The AI assistant is a core feature
- Date: 2026-12-03
- Status: Provisional
- Context: The owner wants deep integration: the AI sees terminal context and acts inside the app.
- Decision: The AI is a first-class subsystem with access to terminal context (with user control).
  The inference runtime is a separate decision (Q-004) and sits behind a backend interface.
- Consequences: The app must still work when no model is installed or hardware is too weak
  (graceful degradation), because model downloads are large.

## D-005: ReadyToRun (with JIT available), not NativeAOT
- Date: 2026-12-03
- Status: Provisional
- Options considered: NativeAOT (fastest startup, smallest memory, no runtime code loading),
  ReadyToRun (precompiled for fast startup, JIT still available).
- Decision: ReadyToRun.
- Rationale: Keeps runtime loading of .NET extension assemblies and Roslyn-based C# scripting
  possible, which fits the .NET-centric goals (D-007).
- Consequences: Startup and memory are somewhat worse than NativeAOT (to quantify via research
  and benchmarks). Libraries should stay trim/AOT-friendly where cheap, to keep NativeAOT open for
  sub-components.

## D-006: Public repository, open source
- Date: 2026-12-03
- Status: Accepted
- Decision: The repo and code are public, with the goal of other people using xTerminal.
- Licence: GPL-3.0 (D-011). Still open: governance and contribution model.
- Consequences: Every dependency's licence must be compatible with the chosen licence and with
  redistribution (e.g. FFmpeg LGPL/GPL builds, model licence terms if a model is bundled).

## D-007: Deep .NET integration now; leave the door open for IDE embedding later
- Date: 2026-12-03
- Status: Provisional
- Context: The owner codes in .NET and plans to build an IDE later that may host xTerminal.
- Decision: Make xTerminal as .NET-aware as possible (see `ideas/dotnet-integration.md`).
  Don't integrate with any IDE now, but structure the code so it can be embedded later:
  - the terminal core (PTY + VT emulation + buffer) is a UI-independent library,
  - the terminal view is a reusable control,
  - the app exposes a control API (e.g. JSON-RPC over named pipe) so an external program can
    open tabs, run commands and read output.


## D-008: AI assistant capabilities
- Date: 2026-12-03
- Status: Provisional
- Decision: The assistant can:
  - read the visible screen and the scrollback,
  - explain errors,
  - turn natural language into commands,
  - run commands itself (the approval model is still open, Q-042),
  - keep a chat history per tab.
- Consequences: The AI needs a structured view of terminal context: command blocks with the
  command, output and exit code, which shell integration and D-002 provide. Privacy controls
  (what context is sent, secret redaction) are required even though inference is local (Q-034).

## D-009: .NET integration priorities
- Date: 2026-12-03
- Status: Provisional
- Decision (from `ideas/dotnet-integration.md`):
  - **Priority:** project awareness, smart `dotnet` CLI, rich output, AI with .NET context.
  - **Wanted, lower priority:** C# inside the terminal (REPL session type, C# scripts as custom
    commands).
  - Diagnostics/tools and the IDE door: unranked; the IDE door is covered structurally by D-007.

## D-010: AI runtime: llama.cpp (via LLamaSharp) with GGUF models first
- Date: 2026-12-03
- Status: Accepted (to be validated by a benchmark spike)
- Context: Q-043, `research/ai-runtime.md`. Google ships an official Gemma 4 E2B GGUF; there is
  no official ONNX build in the layout Windows ML / ONNX Runtime GenAI needs.
- Options considered: (A) Windows ML / ONNX first, (B) llama.cpp / GGUF first, (C) Ollama only.
- Decision: (B). The default backend is LLamaSharp (MIT) with Gemma 4 E2B-it GGUF (Apache 2.0),
  behind `Microsoft.Extensions.AI.IChatClient`.
- Rationale:
  - Gemma 4 works today with no conversion.
  - It's cross-platform (CUDA, Vulkan and Metal backends).
  - llama.cpp has grammar/JSON-constrained output, prompt caching and speculative decoding.
  - Its MIT licence fits GPL-3.0.
- Consequences:
  - No NPU acceleration for now.
  - Windows ML can be added later as another backend, via its experimental GGUF API, reusing the
    same model file. Its licence must first be checked for compatibility with GPL distribution.
  - Ollama and OpenAI-compatible endpoints can be optional backends through the same interface.
  - Models are downloaded on demand, not bundled.
  - LLamaSharp lags upstream llama.cpp by weeks to months.

## D-011: Licence: GPL-3.0
- Date: 2026-12-03
- Status: Accepted
- Options considered: PolyForm Noncommercial (not open source; would bar use at work),
  GPL-3.0, MPL-2.0, MIT/Apache-2.0.
- Decision: GPL-3.0. `LICENSE` holds the canonical text.
- Consequences:
  - Every dependency must be GPL-3.0-compatible. MIT, BSD and Apache-2.0 are fine.
  - Proprietary redistributables (e.g. Windows ML's self-contained runtime) need review before
    bundling.
  - Outside contributions are locked to GPL-3.0 unless a CLA is used. Decide before accepting
    contributions if the owner wants to embed the core in a differently-licensed IDE later
    (Q-035).

## D-012: AI-run commands need approval unless known safe
- Date: 2026-12-03
- Status: Accepted
- Decision: The AI may run commands classified as safe (read-only) without asking. Anything else
  needs explicit user approval. Destructive commands always need approval, whatever the settings.
- Open: how commands are classified as safe (allowlist, per-shell rules, a parser, user-editable
  rules) is Q-042.
