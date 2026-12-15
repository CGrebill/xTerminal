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
- Status: **Superseded by D-044** (no longer a terminal emulator hosting shells)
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
- Status: **Superseded by D-044** (there is no external shell whose input line we own)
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
  - Refined by D-035 (full editor at known prompts, overlay elsewhere).

## D-003: Windows is the first platform; architecture stays cross-platform
- Date: 2026-12-03
- Status: Provisional. Refined by D-068: Windows 11 only.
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

## D-013: UI framework: Avalonia 12, with a swappable terminal-grid renderer
- Date: 2026-12-03
- Status: Accepted (owner confirmed 2026-12-03)
- Context: Q-010, `research/ui-rendering.md`.
- Options considered: Avalonia 12, Uno Platform 7, .NET MAUI (no Linux), a fully custom stack
  (Silk.NET / Vortice / Metal).
- Decision: Avalonia 12.x (MIT) provides windowing, IME, accessibility, menus, panels, settings UI
  and window transparency. The terminal grid is drawn by xTerminal's own renderer behind an
  interface:
  1. **v1:** Skia inside Avalonia (custom draw operation, glyph atlas or cached text blobs).
  2. **Later, if measurements demand it:** a dedicated D3D11/Vulkan/Metal glyph-atlas renderer
     composed into Avalonia via its GPU interop.
- Consequences:
  - Verify Avalonia 12 on net11.0 early (no official statement found).
  - The terminal surface must implement Avalonia's text-input-method client for IME.
  - The grid needs a custom accessibility peer.
  - Avoid depending on SkiaSharp 4 until Avalonia ships on it.

## D-014: Default rendering mode is "Performance"; "Glass" is optional
- Date: 2026-12-03
- Status: Accepted
- Context: On Windows, desktop blur behind the window (acrylic) needs a composition mode with
  higher input latency than Avalonia's lowest-latency swap-chain mode.
- Decision: The setting is **Performance** (default: lowest latency; transparency or tint without
  desktop blur) vs. **Glass** (desktop blur behind the window). Floating panels over the terminal
  use in-app blur effects in both modes.
- Consequences: Window glass falls back per OS (Mica → Acrylic → tinted transparency → opaque).

## D-015: Extras panels
- Date: 2026-12-03
- Status: Accepted (list); placement and v1 cut TBD
- Decision: The extras are AI chat, command library, git panel, file tree, .NET project panel
  (build/test quick actions), build-error list, test results and notification history. Each one
  can be docked around the terminal or floated over it (R-016).
- Consequences: Panels are modules sharing one panel-host contract (dock or float, persisted
  layout). The same contract should be open to extensions.

## D-016: Command palette first; menu bar only if it earns its keep
- Date: 2026-12-03
- Status: Accepted
- Decision: A searchable command palette is the primary command surface. Every action is a named,
  searchable command with an optional keybinding. A classic menu bar is included only if it adds
  something the palette doesn't (decide during UI design). It may be hidden by default or
  replaced by a compact menu button.
- Consequences: A central command registry (id, title, category, keybinding, enablement) feeds the
  palette, keybindings, menus, context menus, the AI's tool list and extensions.

## D-017: Edge pulse events and configurability
- Date: 2026-12-03
- Status: Accepted. Amended by D-067 (AQ-38): needs approval is violet, AI working is purple; there is no bell.
- Decision: Built-in pulse events:
  - command success (green),
  - command failure (red),
  - a long command finishing in a background tab (amber),
  - the AI needing approval (blue),
  - the bell (purple).

  The following are all configurable in settings: per-event enable and colour, scope (window
  edge, pane edge, or both), and behaviour (pulse once, or repeat until acknowledged).
- Consequences: Pulses are drawn as a composition overlay. Extensions should be able to raise
  their own pulse events. Respect OS "reduce motion" settings (Q-033).

## D-018: Command library contents and storage
- Date: 2026-12-03
- Status: Accepted
- Decision: The library combines:
  - user snippets with placeholders (e.g. `git checkout {branch}`),
  - a built-in curated library,
  - community cheat sheets (e.g. tldr-pages; check each source's licence for GPL-3.0
    compatibility),
  - command history,
  - AI-generated entries the user saves.

  Storage is **local only**, with import/export from the settings panel.
- Consequences:
  - One search index across all sources, with a source label on each entry.
  - Placeholders are filled in by the input editor (D-002).
  - History may contain secrets, so it needs redaction and exclusion rules (Q-034).

## D-019: Configuration format: JSON (comments allowed)
- Date: 2026-12-03
- Status: Accepted
- Decision: Settings live in a JSON file (comments and trailing commas allowed), parsed with
  System.Text.Json source-generated serializers. The settings panel reads and writes the same
  file. External edits are hot-reloaded.
- Consequences:
  - A published JSON schema gives editor completion.
  - The file location and the split between user and default settings are still TBD.
  - The panel must preserve the user's comments when it writes.

## D-020: Git integration scope
- Date: 2026-12-03
- Status: Accepted (scope); implementation approach TBD (Q-026)
- Decision:
  - branch and status in the status bar,
  - a changed-files panel,
  - stage/unstage and commit,
  - syntax-highlighted diffs,
  - a history/log graph,
  - branch switching,
  - stash.

## D-021: Video dropped
- Date: 2026-12-03
- Status: Accepted
- Decision: Remove inline video (R-015) and background video (part of R-014). Inline images and
  GIFs, and background images and GIFs, remain.
- Rationale: There's no standard terminal protocol for video, and a decoder (FFmpeg etc.) adds a
  heavy dependency with licence complications.
- Consequences: The media pipeline only needs image decoding and GIF animation.

## D-022: Performance targets ("reasonably fast")
- Date: 2026-12-03
- Status: Accepted (initial targets; revisit after the first benchmarks)
- Decision: Initial targets on the owner's machine (Ryzen-class CPU, RX 6500 XT, 16 GB). All
  numbers exclude the shell's own startup and the AI model:

  | Metric | Target |
  | --- | --- |
  | Startup (launch to window ready for input) | < 500 ms (warm start) |
  | Typing latency (Performance mode) | About one frame at 60 Hz (< 16 ms median) |
  | Output flood (`cat` a 100 MB file) | The UI never freezes, and Ctrl+C responds promptly |
  | Idle memory (one tab, 10k-line scrollback, AI not loaded) | < 150 MB |
  | Scrolling | Smooth at 60 fps |

- Consequences:
  - A benchmark harness belongs in the repo from the start.
  - The AI model loads on demand and unloads after an idle timeout, so its memory isn't
    counted against the terminal.

## D-023: Input editor behaviour
- Date: 2026-12-03
- Status: Accepted. Amended by D-067 (AQ-68): no AI ghost text; ordinary completion ghost text stays.
- Decision:
  - Standard editing keys: arrows, Ctrl+arrows, Home/End, Ctrl+Z undo, selection with Shift.
    No vi/emacs modes for now.
  - Multi-line editing: Shift+Enter inserts a newline.
  - Inline ghost-text suggestions from history and the AI, accepted with → (or Tab when there's no
    completion menu).
- Consequences: Keybindings come from the command registry (D-016), so vi/emacs modes could be
  added later as keymaps.

## D-024: Profiles and session restore
- Date: 2026-12-03
- Status: Accepted. Amended by D-067 (AQ-41, AQ-42): no profiles; session restore stays.
- Decision:
  - **Profiles:** each profile bundles a shell command line, a starting directory, environment,
    a colour scheme, font and icon. Detected shells (PowerShell, cmd, Git Bash, WSL distros,
    Developer PowerShell for VS) get auto-generated profiles.
  - **Session restore:** reopen tabs, panes, profiles and working directories. Restoring
    scrollback is an option. Both are controlled in settings.
- Consequences: Restored scrollback is written to disk, so it needs the same secret-handling care
  as history (Q-034).

## D-025: Themes and fonts
- Date: 2026-12-03
- Status: Accepted
- Decision:
  - Ship built-in colour schemes, and import schemes from Windows Terminal and iTerm2 formats.
  - Support Nerd Font glyphs (icons in prompts and listings).
  - **Inter** (OFL) is the proposed UI font for chrome, panels and the palette.
  - The **terminal grid needs a monospaced font**, and Inter is proportional. Default terminal
    font: **JetBrains Mono** (OFL), chosen by the owner.
- Consequences: Bundled fonts' OFL licence texts ship with the app. OFL fonts can be bundled with
  GPL software.

## D-026: Output highlighting only where it adds meaning
- Date: 2026-12-03
- Status: Accepted
- Decision: Don't recolour program output in general. Add meaning-carrying decorations:
  - errors and warnings (e.g. compiler diagnostics),
  - file paths and `file(line,col)` locations (clickable),
  - URLs,
  - stack traces,
  - exit-code marks.

  Typed input is fully syntax-highlighted.
- Consequences: Decorations are an overlay layer of detectors (regex plus context), not a
  rewrite of the output stream. Extensions can add detectors.

## D-027: Distribution: self-installing installer with automatic updates
- Date: 2026-12-03
- Status: **Superseded by D-029** (misunderstanding: the owner meant self-contained deployment)
- Decision: A single setup executable that installs per-user without admin rights, creates
  shortcuts, and updates itself in the background with delta updates. Candidate tooling:
  Velopack, to be verified (licence, NativeAOT/R2R support). Optional extras later: a winget
  manifest and a portable zip.

## D-028: No CLA
- Date: 2026-12-03
- Status: Accepted
- Decision: Contributions are accepted under GPL-3.0 with no contributor licence agreement.
- Consequences: Once outside contributions land, the owner can't relicense the whole codebase.
  The future IDE either embeds xTerminal under GPL-3.0-compatible terms, or uses only
  owner-authored parts. A DCO sign-off (`Signed-off-by`) is an optional, low-friction way to
  record contribution provenance.

## D-029: Self-contained deployment
- Date: 2026-12-03
- Status: Accepted
- Supersedes: D-027.
- Decision: xTerminal ships **self-contained**: the .NET runtime is bundled, so users don't need
  .NET installed. It's compiled ReadyToRun (D-005). Composite R2R is an option to evaluate for
  startup.
- Consequences:
  - Larger download (the runtime adds tens of MB). Trimming is off the table because of plugin
    loading (`research/extensions-aot.md`).
  - Each release pins its .NET runtime version, so we ship runtime security patches by
    re-releasing.
  - Packaging (installer, zip, winget) and updates are still open (Q-032).

## D-030: Extension model: layered
- Date: 2026-12-03
- Status: Accepted (all layers; layer 3 detailed in D-032)
- Context: Q-006, `research/extensions-aot.md`.
- Decision:
  1. **Declarative packs (JSON):** themes, profiles, command-library packs, completion specs and
     keybinding sets. No code execution. *First version.*
  2. **Out-of-process extensions over JSON-RPC** (stdio or named pipes). Any language,
     crash-isolated, with the clearest GPL boundary. **The same protocol is the control API for
     IDE integration (D-007).** *First version.*
  3. **In-process .NET plugins** (loaded with `AssemblyLoadContext`), mainly for custom UI panels.
     *Later; under discussion.*
  4. **C# script custom commands.** *Later (D-009 lower priority).*

  The AI talks to **MCP servers** as tools and exposes xTerminal's own tools over MCP, so
  extensions can give the AI new abilities.
- Consequences: The protocol needs versioning, capability negotiation, a permission model
  (Q-034) and a stable, documented contract from day one, because both extensions and the future
  IDE depend on it.

## D-031: Installer, manual updates
- Date: 2026-12-03
- Status: Accepted
- Decision: Windows distribution is a conventional installer: Start menu entry, uninstaller and an
  optional "Open xTerminal here" context-menu entry. It bundles the self-contained app (D-029).
  **Updates are manual:** no background updater.
- Open: installer tooling (e.g. Inno Setup, WiX, MSIX), to be researched for licence and fit.
  Whether a passive "new version available" notice is wanted.

## D-032: In-process C# plugins (extension layer 3)
- Date: 2026-12-03
- Status: Accepted
- Decision: Third-party in-process .NET plugins are supported, loaded through `AssemblyLoadContext`
  from a plugins folder. The owner accepts the drawbacks:
  - no crash isolation,
  - no sandbox,
  - tied to xTerminal's .NET version,
  - in-process plugins form a combined work with xTerminal under GPL-3.0.
- Consequences:
  - Built-in panels and features (git, .NET project, AI chat, test results, ...) are built as
    in-process modules **on the same plugin API**, which keeps the core small and proves the API.
  - A separate `xTerminal.Extensibility` (name TBD) API package defines the stable contracts.
    Plugins compile against it, not against app internals.
  - The plugin API is versioned. Breaking changes follow a documented policy.
  - Users are warned that plugins run with full trust.

## D-033: Roadmap order and release definition
- Date: 2026-12-03
- Status: Provisional. Amended by D-067 (AQ-70): the milestone order is roadmap.md M0-M5; the release rule stays.
- Decision: Follow the milestone order in `roadmap.md` (M0 spikes → M1 terminal → M2 input
  editor → M3 developer features → M4 AI → M5 extensibility and release). There's no
  predefined 1.0 scope: the owner declares 1.0 when they judge the product good enough.
- Consequences: Every milestone should end in a releasable, usable state, so that a release can
  be cut at any milestone boundary.

## D-034: zsh is a first-class shell
- Date: 2026-12-03
- Status: **Superseded by D-037** (owner withdrew the zsh request)
- Context: The owner asked for zsh. On Windows, zsh runs inside **WSL** (a Linux distro) or under
  **MSYS2/Cygwin**. xTerminal hosts it like any other shell.
- Decision:
  - **First-class** (full input editor, completion, highlighting, edge pulse): **zsh** and
    **PowerShell 7**.
  - **Supported** (integration marks, edge pulse, overlay completions; full editor where
    feasible): bash (WSL, Git Bash), Windows PowerShell 5.1, fish.
  - **Basic** (passthrough plus whatever marks we can get): cmd (no exit codes without Clink).
- Consequences:
  - zsh integration is injected automatically through a `ZDOTDIR` shim: a temporary
    `.zshenv` loads our hooks, then the user's own config. Dotfiles are never edited
    (kitty/Ghostty/VS Code approach).
  - zsh has no clean non-interactive completion API. Completions come from **Carapace** (MIT,
    out-of-process), plus history, the file system, the command library and AI. Matching the
    user's own zsh completions exactly is a known gap.
  - WSL paths must be translated (`wslpath`) for cwd reporting and clickable paths.
  - Roadmap M2 does zsh (WSL) and PowerShell 7 first.

## D-035: Input editor layering: full editor at known prompts, overlay elsewhere
- Date: 2026-12-03
- Status: **Superseded by D-044**
- Decision: Build the shared machinery once:
  - integration scripts,
  - the prompt state machine,
  - the completion engine,
  - the popup and ghost-text UI,
  - PTY insertion.

  Then run in one of three modes:
  1. **Full app-owned editor** when our integration has confirmed an idle prompt in a known shell.
  2. **Overlay mode** (completion popup and ghost text drawn over the shell's own line) when marks
     exist but we can't own the line (e.g. ssh, nested shells).
  3. **Plain passthrough** when there are no marks, or while a program is running or the
     alternate screen is active.
- Rationale: Warp-style "own the line everywhere" needs every nested and remote shell to be
  re-bootstrapped. The layered approach keeps D-002's benefits locally and degrades
  gracefully.

## D-036: Terminal compatibility target and engine approach
- Date: 2026-12-03
- Status: **Superseded by D-044** (D-043 had already replaced its engine approach)
- Context: The owner doesn't specifically care about vim/htop/tmux/ssh. Everyday tools (dotnet,
  git's pager and editor, winget, Spectre.Console tools, AI CLIs) still rely on the common
  xterm feature set.
- Decision: Target **general xterm compatibility** (the common core plus modern extensions)
  rather than a hand-picked program list, by adopting an existing engine instead of writing
  one. Run the M0 spike (XTerm.NET vs. libghostty-vt behind `ITerminalEngine`). If XTerm.NET wins,
  **fork it into the repo** (MIT) and own it, so its internals can serve command blocks, AI
  context and the input editor.
- Consequences:
  - Rare-feature bugs (tmux edge cases, exotic modes) are low priority.
  - The fork keeps XTerm.NET's MIT and upstream notices.
  - Our own engine can replace it later, piece by piece, behind the interface.

## D-037: Shell support tiers (PowerShell 7 first)
- Date: 2026-12-03
- Status: **Superseded by D-044** (no shells are hosted)
- Supersedes: D-034.
- Decision:
  - **First-class** (full input editor, completion, highlighting, edge pulse): **PowerShell 7**.
  - **Supported** (integration marks, edge pulse, overlay completions): bash (Git Bash, WSL),
    zsh, fish.
  - **Basic** (passthrough plus whatever marks we can get): cmd.
  - **Not targeted:** Windows PowerShell 5.1. It runs like any program, but gets no integration
    work (owner decision).
- Rationale: PowerShell is the default modern shell on Windows (D-003). It has the best
  completion API (`TabExpansion2`, PSReadLine), and its parser can be used for syntax
  highlighting.
- Consequences: Roadmap M2 does PowerShell first. Other shells keep the automatic integration
  injection described in `research/shell-integration.md`.

## D-038: Security, privacy, accessibility and safe-command defaults
- Date: 2026-12-03
- Status: Accepted (owner accepted the proposed defaults)
- Decision:
  - **Safe commands (Q-042):** a built-in, user-editable allowlist of read-only commands
    (e.g. `ls`/`Get-ChildItem`, `git status`, `git log`, `dotnet --info`). The AI runs these
    without asking. Everything else asks. Destructive patterns (delete, force push, format,
    registry edits, ...) always ask, even if allowlisted.
  - **Security (Q-034):**
    - Clipboard reads by programs (OSC 52 read) are prompt-gated.
    - Hyperlinks open with Ctrl+click and show the target URI.
    - The AI sees only the current tab unless the user shares more.
    - Input typed while echo is off (passwords) is never recorded in history or AI context.
    - Screen-content report sequences (DECRQCRA) are off by default.
    - Kitty graphics file/shared-memory transmission is refused.
  - **Accessibility (Q-033):**
    - Screen readers can read the terminal text (custom automation peer).
    - Pulses and animations honour Windows "reduce motion".
    - A high-contrast theme ships built in.

## D-039: The name is final: xTerminal
- Date: 2026-12-03
- Status: Accepted
- Decision: The product name is **xTerminal**. Assemblies and namespaces use `XTerminal.*`.

## D-040: Settings are stored alongside the program files
- Date: 2026-12-03
- Status: Accepted (install-location detail Provisional)
- Decision: Settings, the command library, session state and plugins live in a data folder next to
  the executable (portable-style), not in `%APPDATA%`.
- Consequences:
  - The install location must be user-writable, so the installer installs **per-user** (e.g.
    `%LOCALAPPDATA%\Programs\xTerminal`) with no admin rights. A per-machine install under
    `Program Files` would make settings read-only.
  - The installer must **preserve** the data folder on upgrade and ask before deleting it on
    uninstall.
  - Keep app binaries and user data in separate subfolders (e.g. `app\` and `data\`), so an
    upgrade can replace binaries wholesale.
  - Downloaded AI models (GBs) default to the data folder too, with an option to relocate them.

## D-041: Run it as a real application
- Date: 2026-12-03
- Status: Accepted; the practices in `contributing/process.md` were accepted by the owner
- Decision: xTerminal is developed as a real, publicly released application, not a hobby
  project. Engineering process, quality gates and release practices are set up from the start.

## D-042: Ship unsigned
- Date: 2026-12-03
- Status: Accepted
- Decision: Installers and binaries are not code-signed for now.
- Consequences: Windows SmartScreen shows an "unknown publisher" warning on first run. The README
  and release notes explain how to proceed. Revisit when the user base grows.

## D-043: Write our own terminal engine from day one
- Date: 2026-12-03
- Status: **Superseded by D-044** (no terminal engine at all)
- Supersedes: the engine approach in D-036 (spike XTerm.NET vs. libghostty-vt, fork the winner).
  D-036's compatibility target (general xterm compatibility, rare features low priority) still
  stands as the long-term goal.
- Options considered: adopt XTerm.NET, adopt libghostty-vt, fork XTerm.NET, write our own
  (and a pipes-only "command runner" with no terminal, rejected because programs lose colours,
  pagers, editors and prompts).
- Decision: xTerminal has its own VT engine written in C#, designed from the start around
  command blocks, the input editor (D-035), AI context (D-008) and the renderer. It grows **by
  control sequence, not by program**, in tiers:
  1. **Core (M1):**
     - parser (Paul Williams' DEC state machine),
     - printing and wrapping,
     - Unicode width and grapheme clusters,
     - cursor movement,
     - erase and insert/delete,
     - scroll regions,
     - SGR colours and styles (16/256/truecolor),
     - tabs,
     - alternate screen,
     - title,
     - basic device reports,
     - key and paste encoding,
     - bracketed paste,
     - scrollback with soft-wrap flags and reflow on resize.

     This covers dotnet, git (with pager and editor), winget, Spectre.Console tools and most CLIs.
  2. **Modern (M2):**
     - OSC 133/633 shell-integration marks,
     - OSC 7/9;9 cwd,
     - OSC 8 hyperlinks,
     - OSC 52 (gated, D-038),
     - focus events,
     - mouse tracking (SGR),
     - synchronized output (mode 2026),
     - OSC 9;4 progress,
     - notifications.
  3. **Extended (M5 and later):**
     - inline images (Sixel, iTerm2, Kitty graphics),
     - Kitty keyboard protocol,
     - DECSLRM margins,
     - rarer modes on demand.
- Rationale: The owner prefers owning the whole stack. The engine can be shaped around
  xTerminal's block/AI model without adapting someone else's design.
- Consequences:
  - The engine is the largest single component and the main schedule risk. Expect a long tail of
    compatibility fixes.
  - **Mitigations:**
    - Use esctest2/vttest (external tools) from M1 for conformance tracking.
    - Use **differential testing**: feed the same byte streams to our engine and to a reference
      engine (e.g. XTerm.NET, MIT, as a test-only dependency) and compare screens.
    - Record real program output (dotnet build, git log, winget, Spectre.Console demos) as replay
      fixtures.
    - Consult MIT-licensed engines' source (XTerm.NET, libghostty-vt) as reference. Any code
      copied must keep its notices.
  - `ITerminalEngine` stays as the boundary, so a third-party engine could still be swapped
    in if needed.
  - The M0 engine spike becomes "build the Tier 1 core parser and screen model, and measure
    throughput"; there's no bake-off.
  - Inline images (R-013) need our own implementations of three protocols, which is the largest
    Tier 3 item.

## D-044: xTerminal is its own command environment: native C# commands, no terminal emulation
- Date: 2026-12-03
- Status: Accepted (direction); design details in `proposals/native-command-environment.md`
  (Proposed)
- Supersedes: D-001, D-002, D-035, D-036, D-037, D-043.
- Context: The owner rejects the PTY/VT model: emulating a 1970s video terminal inside a window,
  with decades of backwards-compatibility cruft.
- Decision:
  - xTerminal doesn't host shells and doesn't emulate a terminal. There is **no PTY/ConPTY, no
    VT/ANSI emulator and no character-cell screen grid**.
  - Typing a command (e.g. `Copy Folder ToHere`) runs **C# code inside xTerminal**.
  - Commands return **structured results** (text, tables, file lists, images, progress,
    errors, ...) that xTerminal renders natively with Avalonia.
- Consequences:
  - **Partly stale; to be revised with the new design:**
    - D-013 (the grid renderer goes away; Avalonia stays),
    - D-017 (the bell event),
    - D-022 (output-flood and latency targets are redefined),
    - D-024 (profiles were shell presets),
    - D-026 (output decorations now mostly come from structured results),
    - D-038 (VT-specific items: OSC 52, DECRQCRA, Kitty graphics),
    - roadmap M0–M2,
    - requirements R-011, R-013, R-019.
  - **Gets simpler or stronger:**
    - The command registry (D-016) becomes the command set.
    - Plugins (D-032) and C# script commands (D-030 layer 4) are simply new commands.
    - Completion comes from typed parameter metadata.
    - AI safety classification (D-012, D-038) becomes per-command metadata.
    - Images (R-013) are a result type.
    - Edge pulse (D-017) comes from native command status.
  - **The hard problem is external programs** (dotnet, git, npm, anything on PATH), which
    D-009 and D-020 rely on. Options are in the proposal and research is in progress.
  - Research on terminal internals (`terminal-core.md`, `shell-integration.md`, `media.md`) is
    now background only.

## D-045: Command syntax is self-descriptive
- Date: 2026-12-03
- Status: Accepted (principle); exact grammar in the proposal
- Decision: Commands read as plain words whose meaning is obvious without documentation:
  `Copy Folder`, `Delete File`, `Show Changes`. No cryptic program names, abbreviations or
  single-letter flags (the anti-example: `dracut --regenerate --force`). Options are words too
  (`Overwrite`, `Force`, `IncludeHidden`). The example `Copy Folder ToHere` shows the style, not a
  restriction on what commands can do.
- Consequences:
  - Every built-in command, plugin command and wrapper must follow naming guidelines (an
    approved verb list, nouns, option naming). The plugin API documents them, and an analyzer
    could check them.
  - Familiar tool syntax (e.g. `git status`) may be accepted as an **alias** that maps to the
    descriptive command and shows its real name (open, N-08).

## D-046: External tools go through native wrappers
- Date: 2026-12-03
- Status: Accepted
- Decision: Tools a developer uses daily (git, dotnet, NuGet, ...) are exposed as **native wrapper
  commands** that use libraries or APIs and return structured results. Programs without a
  wrapper fall back to running as a captured child process; programs that need a real console
  open in a separate console window (`proposals/native-command-environment.md` §5).
- Consequences: Native wrappers are a large but incremental body of work. The first wrappers
  follow D-009 and D-020 priorities. Each wrapper is its own module.

## D-047: C# is the scripting language
- Date: 2026-12-03
- Status: Accepted
- Decision: The command line runs single commands. Multi-step logic (loops, conditions,
  variables) is written as C# scripts, which become commands themselves (D-030 layer 4). The AI
  translates free-form requests into commands or scripts.
- Consequences: There's no new scripting language to design. Roslyn/C# scripting (or file-based
  apps) needs JIT, which D-005 keeps.

## D-048: Architecture principle: no unneeded complexity, modular parts
- Date: 2026-12-03
- Status: Accepted
- Decision: Don't build machinery that the product doesn't need; terminal emulation is the
  example. Every part (command engine, parser, renderer controls, AI, wrappers, panels,
  settings) is a separate module behind a small interface, so each can be improved or
  replaced on its own.

## D-049: Task-centric command names; familiar spellings are teaching aliases
- Date: 2026-12-03
- Status: Accepted
- Decision:
  - Commands are named for the task, not the tool: `Show Changes`, `Save Changes "msg"`,
    `Switch Branch main`, `Build Project`, `Run Tests`, `Add Package Serilog`. A tool word is used
    only where a task name would be ambiguous.
  - Familiar spellings (`git status`, `dotnet build`, `cd`, `ls`) are accepted as aliases. The
    block shows `git status → Show Changes` so users learn the descriptive name.
- Consequences:
  - The command catalogue is organized by task (verbs and nouns), with tool-specific
    implementations behind it. For example, `Build Project` dispatches by project type.
  - The alias table is data, so it can be extended by plugins and by users.
  - All previously agreed features remain: command palette (D-016), AI assistant (D-004, D-008),
    panels (D-015), edge pulse (D-017), command library (D-018), git (D-020), .NET integration
    (D-009), themes (D-025) and the rest. D-044 changes the engine underneath, not the feature list.

## D-050: Result actions, undo/preview, parallel commands, AI-written commands
- Date: 2026-12-03
- Status: Accepted
- Decision:
  1. **Actions on results:** every result item (file, folder, build error, commit, package, ...)
     offers the commands that apply to it, via right-click, a keyboard shortcut or the palette.
  2. **Undo and preview:** file deletes go to the Recycle Bin. `Undo` reverses the last
     reversible operation. Modifying and destructive commands support a `Preview` option that
     shows what would happen. The AI previews before asking for approval.
  3. **Parallel commands:** commands run asynchronously in their own blocks, and the user can keep
     typing and start more while others run.
  4. **AI-written commands:** the AI can generate a C# script command from a description. The
     user reviews and approves it, then it's saved as a normal command.
- Consequences:
  - Commands declare their result item types and whether they're reversible. An undo journal
    records reversible operations.
  - Concurrent commands in one tab need clear rules about shared state (e.g. changing "Here"
    while another command runs).

## D-051: No remote/SSH support for now
- Date: 2026-12-03
- Status: Accepted
- Decision: No remote-machine features. If needed, `ssh` runs through the separate console
  window escape hatch. Remote commands may be revisited later.

## D-052: Elevation through a small elevated helper
- Date: 2026-12-03
- Status: Accepted
- Decision: Commands that need admin rights declare it. When one runs, xTerminal starts a small
  elevated helper process (one UAC prompt) and runs the command's privileged work there, talking
  over a local, authenticated channel. The main app never runs elevated.
- Consequences:
  - The helper exposes only the operations commands need. Every elevated operation is logged.
  - The helper exits when idle.
  - Elevated commands always count as needing approval for the AI (D-012).

## D-053: Shortest self-descriptive form; navigation is `Navigate`
- Date: 2026-12-03
- Status: Accepted
- Decision:
  - Refines D-045: use the shortest form that is still self-descriptive. The noun is dropped
    when the verb alone is unambiguous.
  - Navigation is `Navigate <folder>`, with `Navigate Up`, `Navigate Back` and `Navigate Home`.
    `cd` is a teaching alias (D-049).
  - Each tab keeps its own current folder ("Here").

## D-054: Design language foundations
- Date: 2026-12-03
- Status: Accepted
- Decision:
  - **Accent:** cyan is the signature colour, used for focus, selection, links and the brand.
  - **Dark only:** no light theme. The high-contrast theme (D-038) remains for accessibility.
  - **Glass:** strong, see-through glass for floating surfaces (palette, popups, floating panels),
    and for the window in Glass mode (D-014).
  - **Motion:** expressive, e.g. a breathing edge pulse while attention is needed, and animated
    block state changes. Reduce-motion (D-038) turns it down to minimal.
  - **Icons:** Fluent UI System Icons (MIT).
- Consequences:
  - Strong glass needs a legibility safeguard: a minimum tint behind text, adaptive to the
    content beneath, so text contrast never drops below accessibility levels.
  - Cyan has to stay distinct from the status colours (blue for "needs approval" in D-017 is
    close to cyan), so the status palette needs a check (see `design-language.md`).
  - Expressive motion must stay off the typing path, so it never adds input latency.

## D-055: Everything is a panel; two layout modes: Tiled and HUD
- Date: 2026-12-03
- Status: Accepted (concept); details in `architecture/` once integrated
- Extends: D-015 (panels dock or float) and R-016.
- Decision:
  - **Every surface is a panel:** the command session (blocks and input line), AI chat, command
    index, command library, file tree, git changes, .NET project, error list, test results,
    notifications and settings. The command session is not privileged: a layout can leave it
    out (e.g. file tree + AI + command index) or contain several.
  - **Tiled mode:** inside one xTerminal window, every panel is its own tile in a
    user-arranged tiling layout (split, resize, drag to rearrange, stack as tabs).
  - **HUD mode:** no main window. Each panel is its own borderless, glassy top-level window
    floating over the desktop or other apps. Options per panel: always on top, opacity,
    snap to screen edges and to each other, per-monitor placement. A global hotkey shows or
    hides the whole HUD.
  - The classic look (command session with a side panel, as in the mock-up) is just the default
    Tiled layout, not a separate mode (D-048).
  - Layouts are saved and named (e.g. "Coding", "Files + AI"). Switching mode or layout keeps
    every panel's state, including running commands.
- Consequences:
  - The panel host is a core module: a layout model (tree of splits and tab stacks, plus
    floating rectangles) and two hosts (tiles in one window, separate HUD windows) that render the same
    model. Panels must survive being moved between host windows.
  - HUD mode over the desktop needs per-window transparency/blur. On Windows, desktop blur
    needs the composition rendering mode, which is slightly higher latency than Performance
    mode (D-014). HUD mode therefore either uses Glass rendering or tint-only transparency.
    To be settled in the architecture.
  - Keyboard focus and the command palette must work across separate HUD windows. The palette
    opens at the cursor's monitor and acts on the last-focused panel.
  - Taskbar and tray behaviour in HUD mode (one taskbar entry, a tray icon) is to be designed.

## D-056: Settings are extensive, for both behaviour and looks
- Date: 2026-12-03
- Status: Accepted
- Decision: Nearly everything is configurable, behaviour as well as appearance: colours and
  every theme token, glass strength and tint, blur, corner radius, density, fonts and sizes,
  motion intensity, pulse events and colours, layouts and modes, keybindings, aliases, command
  defaults, AI behaviour and approval rules, panel options. Settings are searchable, and
  the panel shows a live preview of looks.
- Consequences:
  - Every visual value is a theme token (no hard-coded colours or sizes), and themes are packs
    (D-030 layer 1).
  - Each settings entry has metadata (type, default, range, description, category), so the
    settings panel, JSON schema, search, docs and the AI's view of settings all come from one
    source (the same pattern as commands).

## D-057: Panel names and HUD defaults
- Date: 2026-12-03
- Status: Accepted
- Decision:
  - The command area panel (blocks + input line) is called the **Console**.
  - The **Command Index** panel has two tabs: **All Commands** (browsable catalogue of every
    available command, with help and examples) and **My Library** (the command library, D-018).
  - HUD mode defaults: panels are **always on top**, the global show/hide hotkey is
    **Ctrl+`**, and HUD mode lives in a **tray icon** (no taskbar button).
- Consequences: The running list of panels is kept in `panels.md`.

## D-058: One shared AI Chat
- Date: 2026-12-03
- Status: Accepted
- Decision: There is one AI Chat panel. By default its context is the **focused (or last-focused)
  Console**, and the user can bring others in by name ("in the Logs console..."). The panel
  holds several conversations (new conversation, history), not one endless thread.
- Rationale: One place to talk to the assistant suits HUD mode. Defaulting to the focused
  Console keeps the context small, which matters for a small local model (D-010).
- Supersedes: the "chat history per tab" part of D-008.

## D-059: New and expanded panels: Activity, Editor, System Monitor, System Info
- Date: 2026-12-03
- Status: Accepted (Editor scope and placement Provisional)
- Decision:
  - **Activity** panel (was proposed P-02): all running and recent commands across Consoles.
  - **Editor**: a capable built-in text editor in the spirit of nano: simple, keyboard-first,
    standard shortcuts (Ctrl+S, Ctrl+F, Ctrl+G), syntax highlighting, large-file friendly. It
    is not an IDE. It's built as its **own module**, used as a panel, and also launchable on its own
    (e.g. `Edit File notes.txt`, or as git's editor) in a standalone window. So it behaves like a
    separate program without duplicating themes and settings.
  - **System Monitor**: live graphs of CPU, GPU, RAM, disk and network usage (per core, per
    disk and per adapter where useful), with top processes.
  - **System Info**: hostname, OS edition and build, kernel version, compositor (DWM), CPU,
    GPU and driver, memory, disks, displays, uptime, .NET runtime and SDKs.
  - **Diff** is confirmed (was Implied).
- Consequences:
  - Each panel's data is also available as commands (`Show System Info`, `Show Resource Usage`,
    `Show Activity`) that return structured results, so the AI and scripts can use them. Panels
    and commands share one data source.
  - Windows data sources: performance counters/PDH (CPU, disk, network, GPU engine
    utilisation), DXGI (VRAM), and WMI/registry (system info), behind interfaces so other OSes
    can be added (D-003).
  - Candidate editor component: AvaloniaEdit (MIT); licence and maintenance to verify.

## D-060: Android is a "someday" goal; keep the architecture ready for it
- Date: 2026-12-03
- Status: Accepted (as a non-goal for now, with architecture constraints)
- Context: The owner would like an Android version eventually ("would be cool", not needed).
- Decision: No Android work is scheduled. The architecture must not rule it out:
  - The core (command model, parser, execution engine, results, settings, AI abstraction)
    stays UI-free and free of Windows-only APIs.
  - OS-specific services (process hosting, file system specials, elevation, system info,
    resource monitoring, tray/HUD windows) stay behind interfaces (D-003, D-048).
  - Commands declare which platforms they support, so a platform without, say, external
    processes simply doesn't offer those commands.
- Possible shapes, to decide later:
  1. **Android edition:** Avalonia runs on Android. Native C# commands, AI and results work.
     Running external programs (git CLI, dotnet) doesn't, because of the Android sandbox.
     File access is limited to what Android grants. Tiled mode adapts to phone and tablet.
  2. **Companion app:** the phone connects to desktop xTerminal through the JSON-RPC control API
     (D-007, D-030). It can watch Activity, get finished-build notifications, approve AI
     requests and run commands remotely. Cheaper and arguably more useful.

## D-061: First-class built-in documentation, for the user and the AI
- Date: 2026-12-03
- Status: Accepted (principle); design in `proposals/documentation.md` (Proposed)
- Decision: Documentation ships inside xTerminal, matches the installed version and works offline.
  It's generated from the same metadata as commands, settings and panels, plus hand-written
  guides. The user reads it in a Docs panel, through F1 and `Help`. The AI retrieves it as a tool
  and cites it.
- Consequences: Adds a **Docs** panel. Doc metadata is mandatory for every command, built-in,
  plugin or AI-written.

## D-062: AI backends deferred; docs in-app only; one AI harness
- Date: 2026-12-03
- Status: Accepted (harness design Proposed in `proposals/ai-harness.md`)
- Decision:
  - **Other AI backends** (Ollama, OpenAI-compatible, cloud endpoints with API keys) are
    **deferred**. Local LLamaSharp is the only backend for now. `IChatClient` keeps the option
    open.
  - **Documentation is in-app only.** No website.
  - There is **one AI harness** in the core. AI Chat, fuzzy commands in the Console, inline
    actions and AI-written commands are surfaces on top of it, sharing the pipeline, safety,
    the model and the request queue.
- Rationale: Keeps scope down (D-048) and keeps every AI path under the same rules.

## D-063: `?` starts a fuzzy command
- Date: 2026-12-03
- Status: Accepted
- Decision: In a Console, a line starting with `?` is a request to the AI
  (`? delete all the bin folders`). The AI puts the real command in the input line for the user
  to run. This is the only trigger: no separate hotkey, and the model is never called
  automatically. When typed input doesn't parse, the error's hint mentions `?`, which is
  documentation, not a trigger.
- Rationale: One obvious, discoverable way in (D-048). The model only runs when asked.

## D-064: Aliases are modular, user-definable, and show the arrow the same way
- Date: 2026-12-03
- Status: Accepted (details Proposed in `proposals/vocabulary.md`)
- Decision: Aliases are data organized in packs: built-in teaching packs (git, .NET CLI, shell
  spellings), plugin packs, and the user's own **My Aliases**. Each pack can be switched on or
  off. User aliases take precedence. Any alias can show the `alias → Command` arrow when it runs,
  configurable per alias, per pack and globally. An alias expands to one command line and never
  bypasses safety or approval.
- Rationale: Keeps D-049's teaching behaviour, lets users shape their own vocabulary, and keeps
  aliases simple (D-048). Multi-step needs go to the Command Library or script commands.
- Extends: D-049.

## D-065: Guiding principle: new, not retro
- Date: 2026-12-03
- Status: Accepted (guiding principle, not a hard rule)
- Decision: xTerminal is something new, not a terminal, shell or command line in the
  traditional sense. Prefer a modern, sensible architecture over convention for its own sake,
  and avoid the technical debt of backward compatibility. A convention is kept only when it
  earns its place on its merits (e.g. Ctrl+C to cancel, familiar keyboard shortcuts), never
  because older tools did it.
- How it's applied:
  - Familiarity is offered through **translation**, not emulation: teaching aliases
    (D-049, D-064), the AI (`?`, D-063), and help that points to the new way. There are no
    compatibility layers that recreate old behaviour.
  - Reviews and proposals ask "is this here because it's good, or because terminals always did
    it?"
  - External programs are integrated on xTerminal's terms (native wrappers, captured output,
    D-046), not by imitating a terminal (D-044).
- Rationale: The owner's stated intent. It generalizes D-044 and complements D-048.

## D-066: The docs serve five audiences
- Date: 2026-12-03
- Status: Accepted (purpose); target structure Proposed in [`README.md`](../README.md)
- Decision: The documentation is all of the following, in one repository:
  1. **Design outline and specification:** vision, requirements, decisions, proposals, the
     panel list, the design language, open questions. Every spec page carries a status
     (Proposed, Accepted, Implemented).
  2. **Architecture overview:** how the system is built and why, by module.
  3. **User wiki and reference:** getting started, concepts, how-to guides, troubleshooting,
     and reference (commands, settings, panels, keys, aliases, errors).
  4. **Extension developer docs:** the plugin SDK, script commands, JSON packs (aliases,
     themes, commands), the JSON-RPC control API and MCP.
  5. **Contributor and AI-agent docs:** building, testing, code layout, conventions, process,
     plus `AGENTS.md` at the repository root with the rules an AI coding agent must follow.
- How it fits D-061 and D-062:
  - The user docs (3) and extension docs (4) are the **source** of the in-app Docs panel. The
    reference parts are generated from metadata at build time, not hand-written. The in-app
    AI reads the same docs through `SearchDocs`.
  - D-062 still holds: there is no docs **website**. The Markdown is readable on GitHub, and
    the app is the main way to read it.
  - Design docs (1) aren't shipped in the app, but the decision log stays as permanent history.
- Rationale: One source for every reader, so nothing is written twice or drifts.

## D-067: Owner answers on the architecture's user-facing questions
- Date: 2026-12-03
- Status: Accepted
- Decision (architecture §13 and roadmap AQ ids):
  - **AQ-70:** adopt the roadmap's milestones M0 to M5. Polish (glass, themes beyond the
    defaults, HUD, named layouts) comes in M4, after git, .NET and the assistant. This
    rewords D-033's milestone order; D-033's release rule (every milestone releasable, the owner
    declares 1.0) stays.
  - **AQ-68:** no AI ghost text. The model is only called through `?` and explicit AI actions
    (D-063). Ordinary completion ghost text stays. Amends D-023.
  - **AQ-41, AQ-42:** drop profiles; keep session restore. Restore brings back the layout,
    Consoles, each Console's Here, the environment overlay and interrupted commands. Old block
    results aren't restored by default. Amends D-024.
  - **AQ-21:** captured programs show plain text: escape sequences are stripped and `NO_COLOR` is
    set. Rich output comes from native wrappers.
  - **AQ-18:** Ctrl+C copies when there's a selection. Otherwise it stops the focused block, and a
    second press escalates.
  - **AQ-12:** Shift+Enter inserts a newline within one command. Pasted lines are never run as a
    sequence.
  - **AQ-53:** first run shows a welcome block, no wizard. **AQ-40:** the menus are File, Edit,
    View, Console and Help.
  - **AQ-55:** when the layout has no Console, commands run in one hidden background session
    whose blocks show in Activity.
  - **AQ-38:** violet for "needs approval" and "needs input", purple for "AI is working"
    (resolves DL-09).
  - **AQ-63:** no telemetry; online lookups only when explicitly triggered; an Offline switch.
  - **AQ-64:** English command language; UI strings in resources from day one; no translations in
    v1.
  - **AQ-69:** adopt the opportunities OP-01 to OP-14, each in the milestone the roadmap places it.
  - **Other architecture and roadmap AQs:** the owner accepted the recommendations by default.
    They're Accepted as recommended and can be revisited.
- Supersedes: the milestone order in D-033, the "profiles" part of D-024, and AI ghost text in
  D-023.

## D-068: Windows 11 only
- Date: 2026-12-03
- Status: Accepted
- Decision: xTerminal supports **Windows 11** (x64 first). Windows 10 isn't supported: it's out of
  support, so xTerminal doesn't carry its compatibility either (D-065). This answers AQ-67.
- Consequences: Windows 11 APIs and visuals can be relied on (e.g. Mica/acrylic backdrops and
  modern notification APIs) without Windows 10 fallbacks. D-003's "Windows first" stays, and the
  core stays OS-agnostic (D-060).

## D-069: Owner answers on the daily-use questions (AQ-77..AQ-95)
- Date: 2026-12-03
- Status: Accepted
- Decision: The recommendations in architecture §13.9 are accepted for AQ-77, AQ-78, AQ-79
  (Steps library entries and a visible paste queue; amends D-064's "multi-step goes to the
  library or scripts"), AQ-80, AQ-82, AQ-83, AQ-84, AQ-85, AQ-86, AQ-87, AQ-88, AQ-89, AQ-90,
  AQ-91, AQ-92, AQ-94 (Glass: Acrylic first, then tint, then opaque; Mica optional; amends
  D-014) and AQ-95. The opportunities OP-15 to OP-19 are adopted.
  - **AQ-81** (name collisions) is replaced by D-070, which changes the naming scheme itself.
  - **AQ-93** (newcomer usability test) stays open: the owner asked what it means.

## D-070: Commands are one word, followed by arguments
- Date: 2026-12-03
- Status: Accepted (principle); verb list and grammar changes Proposed in architecture §4 and §9.6
- Decision: A command is **one word**, normally a verb, followed by its arguments:
  `Copy src ToHere`, `Delete bin`, `Navigate src`, `Find "TODO"`, `Build`, `Test`,
  `Commit "Fix login"`, `Switch main`, `Undo #12`.
  - **The kind of thing comes from the arguments, not from a noun in the name.** `Delete bin`
    deletes a folder because `bin` is a folder. `Delete notes.txt` deletes a file.
  - **When the arguments can't tell kinds apart, the kind is the first argument:**
    `Delete branch feature`, `Show history`, `Create alias gs Status`. It's an argument
    (completion offers it), not part of the command's name.
  - **Multi-word command names are a last resort,** each one recorded as an exception with
    its reason.
  - Teaching aliases (D-049, D-064), the `→` arrow, `?` (D-063) and self-descriptive words
    (D-045) are unchanged. Words must still be plain English, not abbreviations or jargon.
- Supersedes: the Verb + Noun naming of D-045 (`Copy Folder`, `Show Changes`) and the
  "noun dropped only when unambiguous" rule of D-053. One word is now the default, not the
  exception. D-053's `Navigate` stays.
- Rationale: The owner's preference: short, obvious commands. Typing less is a feature, and the
  structured argument types already know what kind of thing each argument is.
- Consequences: Architecture §4 (grammar, resolution) and §9.6 (verb list, analyzers), every
  example in the docs, the alias packs and AQ-81 are reworked. The verb list comes back to the
  owner for approval (AQ-48).

## D-071: No arranged newcomer test; feedback comes through GitHub issues
- Date: 2026-12-03
- Status: Accepted
- Decision: AQ-93 is answered "no". There's no organised usability test. Newcomer feedback comes
  through GitHub issues: issue templates for "I couldn't find how to…" and "this name confused
  me", and a **Report a problem** link in Help that opens a pre-filled issue in the browser.
  Nothing is sent automatically.

## D-072: Command words live in a customizable Vocabulary table
- Date: 2026-12-03
- Status: Accepted (principle); design Proposed in architecture §4 and `proposals/vocabulary.md`
- Decision: Every command has a fixed internal ID (e.g. `files.delete`). The words people type
  are labels for those IDs, kept in one **Vocabulary** table that users can edit in Settings.
  - Each row: fixed ID, default name, the user's own name (optional), other spellings, and the
    `→` arrow setting.
  - Users can rename commands, kind words, option names and role words.
  - Completion, help, Docs and AI suggestions all use the user's words.
  - Saved things (library entries, Steps, scripts, history) store IDs, not words, so they survive
    renaming and show in the user's vocabulary.
  - Default names are always accepted as a fallback, so commands copied from docs or GitHub still
    work.
  - Renaming never changes behaviour or safety. Name collisions are refused or flagged when
    saving.
  - Vocabularies can be exported and imported, and plugins can ship their own.
  - The shipped default is the one-word style (D-070).
- Supersedes: aliases as a separate system (D-064). Aliases become the "other spellings" column,
  with teaching packs and the arrow kept.

## D-073: Owner answers on the one-word word choices (AQ-96..AQ-100) and the word list
- Date: 2026-12-04
- Status: Accepted
- Decision:
  - **AQ-96:** `Cancel` ends a merge, rebase or cherry-pick in progress (`Abort` is a spelling).
  - **AQ-97:** `Switch effects Glass|Performance` is separate from `Switch mode Tiled|HUD`.
    `HUD` stays as the word.
  - **AQ-98:** `Show usage` for the live CPU/memory/disk/network graphs, separate from
    `Show system`.
  - **AQ-99:** `Run #n` replaces Rerun, Restart and Retry. It stops the block first if it's still
    running. The old words stay as spellings.
  - **AQ-100:** `Watch #n` keeps a block live.
  - **AQ-48:** the 58-word default list in architecture §9.6 is approved. Any word can be renamed
    in the Vocabulary (D-072).

## D-074: The AI can change settings when asked
- Date: 2026-12-04
- Status: Accepted (principle); details Proposed
- Decision: The assistant can change settings on request ("make the glass less transparent",
  "use a bigger font") by proposing `Set` commands, through the normal harness (D-062).
  - Settings metadata (D-056) is one of its tools: it searches settings by meaning and reads
    their type, range and description, so it picks a real setting with a valid value.
  - Every change shows a preview (old value → new value) and needs approval, like any Modifies
    command (D-012). It's undoable (`Undo`), and look-and-feel changes preview live.
  - **Settings that touch safety or trust are user-only** (3.4): permissions and approval policy,
    trusted plugins, repositories and MCP servers, the Vocabulary, the AI's own access, the data
    folder and plugin paths. The AI can explain them and point to them, but not change them.

## D-075: The one-word language spec, the Vocabulary design and D-074's details are accepted
- Date: 2026-12-04
- Status: Accepted
- Decision: The details marked "Accepted (D-075)" are accepted as written: grammar,
  readings and kind words, resolution and the chooser, stored forms (IDs, not words), the
  Vocabulary table design (`design/proposals/vocabulary.md`), analyzers XT0101-XT0109,
  conflicts C1-C13 and their resolutions. D-074's details are accepted too: settings rows in
  `search_commands`, the `Set` grammar, and the user-only settings list. With this, every
  design question is closed and the design phase is complete. Implementation starts with
  roadmap M0.

## D-076: Repository and solution layout; test framework
- Date: 2026-12-04
- Status: Accepted (M0)
- Decision:
  - One solution file, `xTerminal.slnx`, at the repository root.
  - `src/<AssemblyName>/` holds one project per assembly of architecture §2.2. A project is
    created only when a milestone needs it, never empty in advance (D-048).
  - `tests/<AssemblyName>.Tests/` holds one test project per assembly, plus
    `tests/XTerminal.Architecture.Tests/` for the dependency rules (§2.3, §10.7).
  - `spikes/<Spike>/` holds throwaway spike code (roadmap M0). It's never referenced by `src/`
    and never shipped. Each spike writes its report into `docs/design/research/spikes/`.
  - `bench/` holds the benchmark harness. `build/` holds the installer script and release
    tooling.
  - Shared settings live in `Directory.Build.props`, versions in `Directory.Packages.props`
    (central package management), and the SDK is pinned in `global.json` (.NET 11).
  - Tests use **xUnit v3** (Apache-2.0), because `Avalonia.Headless.XUnit` (the UI test layer of
    §10.7) is built on it.
- Consequences: The placeholder `xTerminal.csproj` and `Program.cs` from the initial commit are
  removed. `contributing/code-layout.md` and `AGENTS.md` record the layout and the build commands.

## D-077: Users bring their own GGUF models
- Date: 2026-12-04
- Status: Accepted
- Decision: xTerminal ships no model and has no in-app model downloader. Users add their own
  `.gguf` files on first run (or skip), in Settings → Assistant → Models, or with
  `Install assistant <file.gguf>`. They can add several, switch the active one, and remove them.
  - Files are used in place by default; copying into `data\models` is an option.
  - One model is active at a time; switching unloads the old one.
  - Each model has its own offload and context-size settings, and a fit estimate for the
    machine's RAM and VRAM.
  - Models xTerminal hasn't been tested with are marked so. `Test assistant` runs the quick eval
    set on the active model.
  - The docs and the welcome block link to the recommended model's page (Gemma 4 E2B-it, D-010),
    which opens in the browser.
  - Model settings are user-only (D-074).
- Rationale: The owner's idea. It's simpler (no catalogue, downloader, resume or hash checks,
  D-048), keeps the app off the network (AQ-63), and lets users pick a model that fits their
  hardware.
- Supersedes: the model catalogue and in-app download in architecture §8.1 (AQ-30's model
  manager details). D-010's recommended model stays.

## D-078: Language implementation details settled in M0
- Date: 2026-12-04
- Status: Accepted (technical defaults chosen by the lead implementer; the owner may revisit)
- Decision: The open points from the M0 language work (`design/research/spikes/LANG.md`):
  1. Two plugin packs that define the same spelling open the **chooser**. Nothing depends on
     load order (never guess, AQ-08).
  2. An operator inside an escaped quote in a `Run` tail still opens the chooser with no parts.
     Safe beats clever.
  3. `1>` and `2>` join the operator list of AQ-78.
  4. `BlockRef` values must exist: `Undo #999` is a diagnostic ("there is no block #999"), not a
     run.
  5. A pack-level `"arrow": "never"` is valid (it was a bug that it failed the Vocabulary).
  6. When an app update adds a default word equal to a user's word, the Vocabulary flags that
     row. The notice channel comes with the Settings panel in M1; until then the conflict is
     reported by `Show diagnostics`.
  7. A spelling pattern must start with a literal word. A capture-only head is a validation
     error.
  8. `~` and `~\path` bind to `Home` and `Home\path`. `%VAR%` expands from the session's
     environment, which `ParseContext` carries. The strip shows the expanded value (AQ-61).
  9. Rendering an id form to text returns a result that can fail. A form with no parsable text
     is reported, not silently stored as JSON. `~` and `Home` store the same form.
  10. The strip shows reversibility ("Undoable", "Can't be undone"). §4.8's example is amended to
      match.
  11. API names from M0 stand: `Severity` lives in Extensibility (used by `IResultWriter`),
      `OptionAttribute.Safety` (an option that raises safety), `KeywordAttribute`,
      `RawTailAttribute`, `Role.Format`, `ProgramRef`. `IValueType` gets a `BindContext` in M1,
      and Core's type-based existence checks move behind value types then.
  12. Flags in spelling rows match case-sensitively by default (`git branch -d` vs `-D`). A row
      can mark itself case-insensitive (Windows tools such as `dir /S`). A partly quoted token
      is literal, never a keyword. `Watch` can't watch another `Watch`.
  13. Command ids follow `<module>.<word>[-<kind>]` (C1). The ids proposed in M0, including
      `project.run-project`, `core.run-program`, the `console.*` block commands and `docs.help`, are
      accepted. Ids aren't user-facing (D-072).
  14. §4.1's `Last = #12, 34 files` is aligned with §4.8's `Last (#12, 14 files)` form.

## D-079: Quotes and special characters; quoted paths under Home
- Date: 2026-12-04
- Status: Item 2 Accepted (owner answer). Item 1 Accepted as a technical default (the owner asked
  to keep `*` and `#` working without quotes; the owner may revisit the quoted cases).
- Supersedes: the parts of D-078 items 8 and 12 named below. Answers the two LANG.md open items on
  partly quoted value tokens and on paths under Home with a space.
- Decision:
  1. **Special characters need no quotes; quotes turn them off.** Unquoted `#14`, `*.cs`, `?` and
     `NAME=value` keep their meaning, so `Run #14` and `Find *.cs` never need quotes. A token's
     special shape (block reference `#n`, pattern `*` or `?`, assignment `=`) comes only from its
     unquoted characters. A character inside quotes is plain text:
     - `Undo "#"12` and `Run "#"14` are the text `#12` and `#14`, not block references.
     - `Find "*".cs` is the same as `Find "*.cs"`: text, which means contents (§4.2).
     - `Set A="b c"` and `Set "A"=b` are assignments, because the `=` is unquoted. Assignments
       keep rendering as `NAME="a b"`.
     - The rest of D-078 item 12 stands: a partly quoted token is never a command word, kind,
       role, option, keyword or operator.
  2. **A path with spaces goes in quotes as a whole, and `~` still means Home inside them.** In a
     path value, a token whose first character is `~`, followed by `\`, `/` or nothing, is under
     Home whether the `~` is quoted or not: `Open "~/My Docs/Document.docx"`, `"~\My Docs"`,
     `"~"`, `~"\My Docs"` and `~\"My Docs"` all mean the same as the unquoted form would. This
     supersedes the part of D-078 item 8 (as LANG.md applied it) that made a quoted `~` literal.
     - A folder really named `~` is written `.\~`.
     - Separators after `~` are kept as typed; Windows reads `/` and `\` alike. The strip shows
       the full resolved path.
     - Rendering a stored Home path uses `Home\…` when that reads back to the same form.
       Otherwise (it needs quotes for a space, or `.\Home\…` also exists) it uses `~\…`, quoted
       when needed: `Navigate "~\My Docs"`.
     - Unchanged: `%NAME%` inside quotes stays literal, and a quoted special word (`"Home\src"`)
       is a folder of that name (`.\Home\src`). The owner may revisit both.
- Clarification (2026-12-04, M0 implementation): the separator right after `~` is stored as `\`, so
  `~/src` and `Home\src` keep storing the same form (D-078 item 9). Later separators are kept as
  typed (`Home\My Docs/Document.docx`).

## D-080: No history-corpus or writing test for Spike LANG
- Date: 2026-12-06
- Status: Accepted (owner answer)
- Context: Spike LANG's go bar asked for two owner tasks: run a redacted corpus of the owner's own
  command history (90% of lines resolve to the intended command or the chooser's top three) and
  write 20 everyday tasks unaided (18 of 20). The owner judged the work not worth the result:
  default spellings can be changed in Settings (D-072), and real gaps reach the project through
  the issue templates (D-071).
- Decision:
  1. The history corpus is dropped. The spike harness keeps its `--here` and `private/` support
     for anyone who wants to run it.
  2. The 20-task writing test is dropped. It is replaced by the owner using xTerminal daily from
     M1 on, and by the "couldn't find" and "confusing name" issue templates.
  3. Spike LANG's remaining bars stand: every §4.4 example resolves as documented, no ambiguous
     line auto-runs, parse and classify under 2 ms.
- Consequence: Spike LANG passes M0 on the golden sample (D-078, D-079). Misses found in daily use
  are fixed in the Vocabulary defaults or the spelling packs, not by reopening the grammar.

## D-081: Tool matrices run in CI; build integration supports supported SDKs only
- Date: 2026-12-06
- Status: Accepted (owner answer)
- Context: The M0 run on the owner's PC skipped the S-01, S-02 and S-04 rows for npm, npx, docker,
  az, pip and python, because they aren't installed there, and S-07 had no SDK 8. The owner
  doesn't use those tools and doesn't want to install them. .NET 8 and .NET 9 reached end of
  support on 10 November 2026.
- Decision:
  1. Behaviour checks for programs the owner doesn't use run on GitHub's `windows-latest`
     runner, which has them installed. They are behaviour checks (hangs, windows, encodings,
     routing), not speed bars. Speed and latency bars still come from the owner's machine (D-022).
  2. xTerminal's build integration (the MSBuild logger, architecture §7.8) supports the .NET SDKs
     that Microsoft supports: today SDK 10 and SDK 11. An SDK leaves the test matrix when its
     support ends, as Windows 10 did (D-068). Older SDKs are not tested and may not load the
     logger.
  3. The S-07 matrix runs in CI with SDK 10 and SDK 11 side by side. Each SDK's build starts with
     a clean MSBuild environment, so one SDK's variables never leak into another's build.

## D-082: Owner answers on the M0 results
- Date: 2026-12-06
- Status: Accepted (owner answers to the five questions in `design/research/m0-triage.md`)
- Context: The M0 runs on the owner's PC and in CI (D-081) met most bars. They missed Stop
  (about 0.6 s against < 300 ms), warm start (613 ms against < 500 ms) and idle memory (162-194 MB
  working set, 137-158 MB private, against < 150 MB, with no counter named), and S-03 (git
  sign-in prompts) never ran.
- Decision:
  1. **Git sign-in (S-03).** Until the in-block prompt is tested in M1, git operations that need
     a sign-in (HTTPS credentials, an SSH passphrase, the Git Credential Manager dialog) use the
     separate window (§7.3). S-03 runs during M1. The in-block prompt (askpass bridge, §7.5)
     replaces the separate window only once it passes.
  2. **Stop.** Stop closes the program's input and sends Ctrl+C at the same time; there is no
     500 ms wait between them. The job is terminated after 3 s, or at once on a second Stop.
     This supersedes the §7.6 timing of AQ-20 (D-067). Reason: Ctrl+C alone stops most programs
     in 67-99 ms, and `npm run dev` only stops when both happen (cmd.exe asks "Terminate batch
     job (Y/N)?").
  3. **Startup.** Warm start < 500 ms stays the goal. It is not a release gate: M1 works on it
     (phase timestamps in `--startup-probe`, composite ReadyToRun, deferred work), and the owner
     decides at the end of M1 whether a small miss ships. An empty Avalonia window already takes
     about 530 ms on the owner's PC.
  4. **Memory.** Idle memory is a rough aim, not a precise bar: about 150 MB with one Console
     and 500 blocks, read as the number Task Manager shows for xTerminal and reported in round
     numbers. Only a clear regression (tens of MB) is a finding. This supersedes the precision
     of D-022's memory row and §10.6.
  5. **M1 daily use.** The owner's daily programs are git, dotnet, `cd` and `ls` (in xTerminal,
     `Navigate` and `List`). The M1 daily-use checklist uses those. npm, Python, vim and ssh are
     covered by the CI matrix (D-081), not by the owner's week. A long-running `dotnet run` or
     `dotnet watch` replaces `npm run dev` as the program the owner stops from the input line, and
     a git sign-in (item 1) exercises the separate window.

## D-083: Technical defaults from the M0 results
- Date: 2026-12-06
- Status: Accepted (technical defaults chosen by the lead implementer from the M0 evidence; the
  owner may revisit)
- Supersedes: these parts of the D-067 answers: AQ-20's `cmd.exe /d /s /c` form and "UTF-8 by
  default" (§7.3), AQ-29's expectation that a logger load failure simply stops the build (§7.8),
  and AQ-45's binary-output trigger on invalid sequences for captured output (§6.3). The rest of
  those answers stands.
- Context: The M0 triage (`design/research/m0-triage.md`, section 1 and miss 3) lists architecture
  rows that the M0 runs show are wrong or silent as written. D-082 answers the owner questions
  (git sign-in, Stop, startup, memory). This entry covers the engineering rows that are not owner
  choices. "CI" means GitHub run 47694762206 on `windows-latest` (Windows Server 2025, build
  26100, D-081). Its raw files are `spikes/WinProcess/results/S0{1,2,4}-ci-windows-latest-20261206.md`
  and `spikes/S07-MSBuildLogger/results/S07-ci-windows-latest-20261206.md`, cited below as
  S01-ci, S02-ci, S04-ci and S07-ci. "LIST raw" is
  `spikes/LIST-UI/results/LIST-windows-20261206-1354.md` (owner's PC). S-11 and S-16 have no
  committed raw file; their reports are cited. S-08's GPU and latency numbers are in the LIST raw
  file; its AvaloniaEdit gap is cited from S-08.md.
- Decision:
  1. **`.cmd` and `.bat` arguments (§7.3).** They run as
     `cmd.exe /e:ON /v:OFF /d /c ""script" args"`, each argument escaped by the tested rule. This
     replaces `cmd.exe /d /s /c`. Evidence: 18 of 18 test arguments round-trip, including `^`,
     `%PATH%`, `&`, `|`, `<x>` and non-ASCII text, where the naive launch breaks 7; real
     `npm install "is-number@^7" --dry-run` works (S02-ci :121-146).
  2. **Output encoding (§7.3).** A profile `encoding` wins. Without one, output is decoded as
     UTF-8 when the bytes are valid UTF-8, else with the OEM code page of the child's console.
     Python gets `PYTHONUTF8=1` from its profile (§7.4, §7.5).
     - Evidence: git and Python with `PYTHONUTF8=1` write UTF-8 (7 of 7 names). `cmd /c dir`, a
       .NET console app, Windows PowerShell and pwsh 7 write OEM bytes (S04-ci :20-29). Python
       without the variable fails with `UnicodeEncodeError` (S04-ci :24).
     - Limit: the OEM fallback only shows what the OEM code page can hold. Those programs got 3
       of 7 names right; the other names are lost before the bytes reach xTerminal. A program
       that writes the ANSI code page is decoded wrongly by the fallback and needs a profile
       `encoding` entry. S-04 saw this with Python before its profile variable: ANSI 1252 bytes,
       0 of 7 names as OEM (S04-ci :24).
     - For captured output, the binary-output rule (§6.3) counts NUL and the control bytes other
       than CR, LF, TAB, BS and ESC, not invalid UTF-8, because invalid UTF-8 now means OEM text.
       `View` keeps AQ-45's rule: NUL or invalid sequences in the file's detected codec (§7.7).
     - Open for M1: whether the UTF-8/OEM choice is made per line or per stream; the stdin
       encoding (not measured in M0; it stays UTF-8 unless the profile says otherwise); and a CI
       check whether setting the child console's code page to 65001 makes .NET apps and
       PowerShell write UTF-8. `cmd /c chcp 65001 & dir /b` still wrote OEM bytes (S04-ci :22).
  3. **Programs started with `start` stay in the job; a new window's host does not (§7.3).**
     Programs that a captured program starts with `start`, with or without `/b`, are in the
     per-command job, so Stop ends them with the tree. The console host of a new window (Windows
     Terminal and OpenConsole, under the default terminal application) is outside the job
     (S02-ci :106: `Child(3804)` and `Child(4248)` in the job; WindowsTerminal and OpenConsole
     "not in job"). Whether that window closes when its program is killed was not tested
     (S-02.md:144-146). It is an M1 check.
  4. **Quiet hint for silent blocks (§7.3).** A captured block with no output for about 10 s
     (a setting) and no open partial line shows a quiet hint: "No output for a while: Run in
     separate window · Stop". It is a hint only: the block does not enter NeedsInput, and there is
     no pulse or notification. It goes away when output arrives. The 3 s "Waiting for input?" rule
     for an open partial line is unchanged. Evidence: a program that reads `CONIN$` sits silent
     until killed (S01-ci :25), and `python` with no arguments writes nothing (S01-ci :78).
  5. **Shipped routing entries (§7.4)**, from the S-01 matrix (S01-ci :47-78). The harness's
     "suggested route" column is a heuristic and is not used.

     | Program | Observed | Shipped entry |
     | --- | --- | --- |
     | `npm init` | Waits at its questionnaire (:57); `npm init -y` runs captured (:58) | Separate window |
     | `docker run -it` | Refuses: "stdin is not a terminal" (:64) | Separate window |
     | `gh auth login` | Waits for the browser sign-in (:67) | Separate window |
     | `az configure` | Refuses: "no tty available" (:70) | Separate window |
     | `python` with no arguments | Waits with no output (:78) | Separate window (the `whenNoArguments` row already has it) |
     | `winget list` | Without `--disable-interactivity` it waits on the source-agreement prompt (:72). With it, it fails at once, asking to accept the agreements (:73). | `appendArgs` stays. How the agreement gets accepted is open (below). |

     - `gh auth status`, `az account show` and `npx` of a missing package fail because nobody is
       signed in or the package doesn't exist. They stay captured.
     - The refusal messages "stdin is not a terminal" and "no tty available" become profile
       detectors (§7.3), so other spellings of these commands still get the "Run in separate
       window" offer.
     - Open: how `args` match is not decided by §7.4 or the evidence. The rule must route
       `npm init` but not `npm init -y`, and must catch `docker run -it` when other options come
       first or the flags are split (`-i -t`, `--interactive --tty`). Also open: how winget's
       source-agreement prompt is reached when `--disable-interactivity` is appended (for example a
       detector for "source agreements were not agreed to" that offers the separate window without
       the appended flag).
  6. **MSBuild logger (§7.8, §2.2).**
     - **TFM.** The logger targets a TFM that every supported SDK's MSBuild loads (D-081 item 2):
       today `net10.0`, the runtime of SDK 10. A net10.0 and a netstandard2.0 build both load on
       SDK 10 and SDK 11; a net11.0 build crashes SDK 10 with `MSB1025`, exit -532462766
       (S07-ci :39-44). net10.0 is chosen over netstandard2.0 because netstandard2.0 adds only
       .NET Framework MSBuild, which §7.8 never uses (`dotnet build` only), and pulls in
       `Microsoft.NETCore.Platforms`, whose licence is not yet checked (D-011;
       `spikes/S07-MSBuildLogger/README.md`:115). The TFM moves only when a supported SDK can no
       longer load it.
     - **Failure rule.** The logger writes an init line on the pipe when MSBuild starts it
       (S07-ci :59). When `dotnet build` exits and no init line arrived, the logger failed,
       whatever the exit code. The block says so and the build runs again without the logger
       (console lines and SARIF). Evidence: every load or start failure sent nothing on the pipe,
       with exit 1 and `MSB1020`, `MSB1021` or `MSB1029` (S07-ci :119-123), or with `MSB1025` and
       exit -532462766 (S07-ci :41).
     - **Last-known warnings.** An incremental build does not report again the warnings of a
       project it skips (S07-ci :111: 0 of 1). The .NET module keeps each project's last-known
       warnings and shows them, marked as from an earlier build, until that project builds again.
  7. **Performance terms (§10.6).**
     - **No UI freeze**: no UI frame gap over 100 ms, and the queue between the process host and
       the UI stays bounded. Measured at 50 MB/s: longest gap 48.1-90.8 ms; queue high-water
       2.1-3.5 MB (LIST raw :27, :95-317).
     - **Stop visible**: the time from Stop to the exit of the root process, for a program that
       obeys Ctrl+C or end of input; target < 300 ms. A program that ignores both is covered by
       "tree gone within the ladder timeout" (3 s, D-082 item 2). Ctrl+C alone stopped the tested
       programs in 69-99 ms to root exit (S02-ci :43-88, the `CtrlCHelper` rows).
     - **Keystroke latency**: for M1 it is measured as input to render complete (the input event
       to the composition batch that draws it), the proxy the M0 harness used (S-08.md).
       Keystroke-to-photon is measured before M4.
  8. **Long captured text (§6.3).** Captured text is shown in segments (list items of about 500
     lines), never as one list item as tall as all its lines. A scroll region inside the block is
     the documented fallback. Evidence, from the headless run on the owner's PC: one item at
     50 MB/s drew 0 frames/s, 1609 ms median per frame, and grew to 1703.7 MB working set (LIST raw
     :343); segments and the region both kept 60 frames/s (LIST raw :339, :341).
  9. **Input control (§4.9).** The input line starts as a plain `TextBox` with inline highlighting,
     AQ-51's fallback. AvaloniaEdit and TextMateSharp are checked on Avalonia 12 in CI, with their
     licence check (D-011), before the Editor work. They were not run in M0 (S-08.md:8, :77).
  10. **Smart App Control (§10.8).** Before the first public release, the unsigned helpers
      (D-042) are tested once on a clean Windows 11 VM with Smart App Control enforcement on. The
      M0 run was in evaluation mode, which says nothing about enforcement (S-16.md:44).
  11. **Delete to the Recycle Bin (§3.6).** The shell delete is called only when `CanRecycle`
      says yes. Afterwards the effects service checks that the bin holds the item's `$I` record.
      If it doesn't, the item is reported as deleted permanently, "Can't be undone", and no undo
      entry is journaled for it. Evidence: the shell silently deleted a 275-character path and an
      over-size file permanently; `CanRecycle` predicted both (S-11.md:49-50).
- Rationale: Each item follows the cited M0 evidence. None changes the architecture's structure
  (triage section 1). Where the evidence doesn't settle a point, it is named as open instead of
  decided. Two numbers are chosen defaults, not measured values, so the owner can revisit them:
  the 10 s quiet-hint delay of item 4 (a setting; the S-01 `CONIN$` case used a 5 s cap) and the
  100 ms frame gap of item 7 (the worst gap measured was 90.8 ms).
- Consequences: Architecture §2.2, §3.6, §4.9, §6.3, §7.3, §7.4, §7.8, §10.6 and §10.8 are
  updated, together with the D-082 changes (§7.5, §7.6, §10.6). The open points of items 2 and 5,
  and the window check of item 3, are M1 work. The logger items are M2 work. Two failed go bars
  get no fallback here: the S-12 touched-files case (whether a status may write the index is an
  owner question, S-12.md open point 1) and the keystroke median during the flood (M1 work,
  triage miss 6).

## D-084: Script commands compile with the installed .NET SDK; Roslyn is not shipped
- Date: 2026-12-06
- Status: Accepted (owner answer)
- Context: Roslyn served only script commands and AI-written commands (D-047, D-050). It adds
  about 39 MB to a 122 MB app (S-06: Roslyn 26.4 MB, satellites 6.5 MB, `ref\` 6.2 MB) and a
  module to own. xTerminal's users are .NET developers, who have the SDK installed.
- Decision:
  1. Script commands and AI-written commands stay ordinary `.cs` files (§9.3). xTerminal compiles
     each one with the user's installed .NET SDK (`dotnet build` of a small generated project,
     SDK 10 or later per D-081) and caches the result. Startup never compiles.
  2. Roslyn is not shipped. `XTerminal.Scripting` no longer references it.
  3. The banned-API check becomes an analyzer that runs inside the SDK's compiler.
  4. Without an SDK, script commands are unavailable and xTerminal says why.
  5. The C# REPL (D-009, lower priority) loses its built-in Roslyn route. Its approach is decided
     when it is planned.
- Evidence: a container measurement (Linux, 4 vCPU, not the owner's PC) of a changed one-file
  script: about 1.0 s for the first restore, 1.8 s for a cold build, 0.35 s for a warm build with
  the SDK's build servers running, 0.7 s with node reuse off. Built-in Roslyn was 0.5 s cold and
  12 ms warm on the owner's PC (S-06). M3 measures the SDK route on the owner's PC.
- Supersedes: the Roslyn compile route of §9.3 (AQ-35, D-067) and the Roslyn row of §2.2.
  §9.3 and §2.2 are updated when M3 starts.

## D-085: The C# editor is a separate app after v1
- Date: 2026-12-06
- Status: Accepted (owner answer); the editor itself is Proposed
- Context: The owner wants a C# editor "just short of a full IDE" and can't find a good one.
  D-007 already planned an IDE that hosts or drives xTerminal.
- Decision:
  1. The editor is a separate app in the same family, planned after xTerminal v1 (after M5). It
     reuses xTerminal's shared parts (Core, UI, the AI harness, the MSBuild logger) and drives
     xTerminal through the control API (D-007, D-030).
  2. Expected building blocks, checked when it is planned: an existing C# language server for
     completion, navigation and refactoring, and netcoredbg (MIT) for debugging. Microsoft's
     debugger is licensed for Microsoft products only.
  3. M0-M5 don't change, except that the Editor panel picks a text engine that can grow into the
     editor app, and opening a diagnostic or stack frame goes to its file and line (AQ-86).

## D-086: Owner answers on the bloat review (first part)
- Date: 2026-12-10
- Status: Accepted (owner answers)
- Context: A review of planned features and dependencies looked for weight like Roslyn's (D-084).
  The owner answered its questions on 2026-12-10. Questions on outside connections (D-030) and
  the remaining extras are still open.
- Decision:
  1. **GPU engine optional.** The AI's Vulkan engine (about 55 MB) is an optional installer
     component. Without it the assistant runs on the CPU engine. Its size is stated in the
     installer and the release notes.
  2. **One drawing path: Glass.** xTerminal ships only the better-looking Glass path (desktop
     blur behind the window). The separate Performance mode is dropped. M0 measured no typing or
     memory gap between the paths on the owner's PC (LIST-UI results). Where Windows turns
     transparency off, the window falls back as D-014 describes (Mica, Acrylic, tint, opaque).
     Supersedes D-014's choice of setting.
  3. **Floating panels inside the window first.** M4 builds panels that float over xTerminal's
     own window, alongside the Tiled layout inside it (D-055 stays: panels tile inside the
     window). The desktop-wide HUD (separate top-level windows, tray, global show/hide hotkey)
     moves to Later. Supersedes D-055's timing of HUD mode, not its concept.
  4. **No colour-scheme import.** Importing Windows Terminal and iTerm2 schemes is cut: program
     colours are stripped (D-044), so a 16-colour palette has nothing to colour. Themes are JSON
     packs. Supersedes that part of D-025.
  5. **System Monitor stays.** The live CPU, GPU, RAM, disk and network graphs stay as D-059
     decided (the owner's own choice; the review wrongly listed them as design-added).
- Consequences: The roadmap, `architecture/results-and-ui.md` (rendering modes) and the settings
  list drop Performance mode when next edited; M4's HUD row becomes floating panels in the window.

## D-087: Owner answers on the bloat review (second part)
- Date: 2026-12-10
- Status: Accepted (owner answers)
- Context: Follows D-086. The owner answered the questions on outside connections and extras on
  2026-12-10. "Compare runs" (OP-04) and "Copy as tool command" (OP-17) are still open.
- Decision:
  1. **Outside connections in v1:** declarative packs, C# script commands (D-084), in-process
     plugins, and the `xtp/1` control API for driving xTerminal from another app (the editor app,
     D-085), plus `--input`. **After v1:** third-party out-of-process extensions over `xtp/1`, MCP
     in (the assistant using MCP servers' tools) and MCP out (other AIs using xTerminal's
     commands). The `xtp/1` contract is still versioned and kept stable from v1, so extensions
     can be added later without a new protocol. Supersedes D-030's "first version" for layer 2
     extensions and MCP.
  2. **Cut:** community cheat sheets and curated library packs (part of D-018); `.xtblocks` files
     and the CSV, JSON, Markdown and HTML exporters (OP-06 slice 5). The `BlockRecord` format
     stays for session restore. Copy and drag keep their text, JSON and CSV formats.
  3. **Kept:** the Command Index "All Commands" tab (D-057), and the opt-in global hotkey that
     brings the window forward (OP-19).
  4. **Merged:** Activity and Notifications become one Activity panel with a filter: running and
     recent commands plus the history of pulses, finished background commands and AI requests
     (D-059, D-015).
- Consequences: The roadmap's M5 exit list loses the sample out-of-process extension and both
  MCP items; the panels list loses Notifications as a separate panel; OP-06 keeps only the
  restore format. These docs follow when next edited.

## D-088: Compare runs and Copy as tool command
- Date: 2026-12-10
- Status: Accepted (owner answers)
- Context: The two questions D-087 left open.
- Decision:
  1. **Compare runs (OP-04) stays, in two steps.** First the test and build deltas on a rerun
     ("2 fixed, 1 newly failing", "1 new error, 4 warnings gone"), as the roadmap plans. The
     general engine (compare any two practical results: "Run again and compare", `Compare #12
     #18`, live views marking what changed) comes later, not in M1. It is wanted eventually, so
     result types keep stable item keys and columns that it can compare.
  2. **Copy as tool command (OP-17) is cut.**
- Consequences: The roadmap's OP-04 slice 2 row (generic engine) moves to Later; slice 3 (test and
  diagnostic deltas) stays. OP-17 is removed from the roadmap when it is next edited.

## D-089: Technical defaults for M1 slice 1
- Date: 2026-12-15
- Status: Accepted (technical defaults; the owner may revisit any of them)
- Context: The M1 build plan (`research/m1-build-plan.md` §4) lists questions the architecture
  leaves open. Slice 1 (engine foundation, `Navigate`, `List`) needs a working answer to six of
  them. These follow the docs' direction and are cheap to change.
- Decision:
  1. **Core item records in Extensibility (Q1).** `FileEntry`, `MessageItem`, `ErrorItem` and
     `PlannedChange` live in `XTerminal.Extensibility`, because `IFileQueries` and `IEffects` use
     them. Every item has a stable `Key` (D-088).
  2. **Commands receive resolved values (Q3).** A path parameter holds the absolute path,
     resolved against the Here frozen at bind. The unbound form keeps the text as written (§4.10).
  3. **Bare `Navigate` (Q12)** fails with a message naming the four forms: `Navigate <folder>`,
     `Navigate Up`, `Navigate Back`, `Navigate Home`.
  4. **File queries in Core (Q14).** The `System.IO` adapter for listing and stat lives in Core
     (BCL only, no P/Invoke, §2.3 rule 2). Platform.Windows keeps the Win32-only parts.
  5. **Shared test fakes are source-linked (Q17),** as `LanguageTestHost.cs` is today, until the
     testing package of OP-14 (M5).
  6. **Explicit command types per module (Q18).** `IModuleBuilder` has `AddCommands(params Type[])`
     beside `AddCommands(Assembly)`, so several modules can share `XTerminal.Modules`.
- Consequences: Slice 1 builds on these. The other questions in the plan's §4 stay open until
  their slices.

## D-090: Technical defaults for M1 slice 2
- Date: 2026-12-15
- Status: Accepted (technical defaults; the owner may revisit any of them)
- Context: Slice 2 (file changes, `Preview`, `Undo`, the persistent undo journal, the Recycle
  Bin) needs working answers to points the architecture leaves open. The build plan lists them in
  `research/m1-build-plan.md` §5.11, with five owner questions in §5.10.
- Decision: Slice 2 follows the 38 defaults of build plan §5.11 as written there. The ones most
  likely to matter to the owner:
  1. **Recycle Bin check after Enter (§5.10 q1).** The keystroke path never waits for the disk,
     so whether an item can go to the Recycle Bin is checked when the block runs. The confirm card
     says "permanent: …". The strip notes only the cases it can tell from the text (UNC, long
     paths).
  2. **Undo of an older block (AQ-83, §5.10 q2)** lists the steps and then asks, inside the new
     `Undo` block. Saying no ends that block Cancelled.
  3. **Ids (§5.10 q3):** `core.undo`, `core.show-history`, `core.create-checkpoint` and
     `core.undo-checkpoint`. The owner confirms them before the first release that ships them;
     ids never change after that (§3.1).
  4. **An overwrite that can't be saved (§5.10 q4)** stays Modifies, as §3.6 and §3.8 say. The
     preview says it can't be undone.
  5. **The journal hook (§5.10 q5):** `Undo`, `Show history Undoable` and the checkpoint commands
     reach the journal through a public `IUndoService` that only Core-provenance commands receive.
  6. **Data folder (OP-14):** `--data <path>`, else `data\` next to `app\` when installed, else
     `artifacts\devdata` in the repository, else `%LOCALAPPDATA%\xTerminal\devdata`. Created on the
     first change.
  7. **One writer.** Only the xTerminal that holds the journal file writes to it and to its saved
     content. A second one keeps its undo history in memory and says so.
  8. **An undo step that fails part way** leaves its entry open so it can be tried again.
- Consequences: Slice 2 builds on these. `net11.0-windows` projects build on Linux and their tests
  skip there (verified); App and the architecture tests now target `net11.0-windows`.

## D-091: Technical defaults for M1 slice 3
- Date: 2026-12-15
- Status: Accepted (technical defaults; the owner may revisit any of them)
- Context: Slice 3 (`Find`, `View`, `Open`, `Compare`, `List Tree`, sortable result tables and
  links) needs working answers to points the architecture leaves open. The build plan lists 27 in
  `research/m1-build-plan.md` §6.11, with seven owner questions in §6.10. The owner accepted the
  slice 2 defaults of D-090 and asked to go on with these ("defaults are fine").
- Decision: Slice 3 follows build plan §6.11 as written there. The ones most likely to matter to
  the owner:
  1. **Reading files.** Commands read content only through `ctx` (`ctx.Text`, `ctx.Shell`, and
     `IFileQueries.OpenReadAsync`), and only commands with the new `Traits.ReadsContent` may open a
     cloud placeholder (§6.10 q7). Listing never opens file content.
  2. **Text and binary.** The text codec reads a 64 KB sample: BOM, image header, UTF-16 without a
     BOM, the binary rule (a NUL in the first 8,000 bytes, or more than 1% control characters),
     UTF-8, then the ANSI code page.
  3. **`View`** shows text up to 64 MB and PNG, JPEG, GIF, BMP and WebP images within fixed size
     caps. A binary file or an oversized image shows a properties card with an "Open" link instead
     of "Save to file" (§6.10 q3).
  4. **`Find`.** A bare word matches names that contain it; a glob matches the whole name. Text
     search skips `bin`, `obj`, hidden, cloud, binary and over-64 MB files, counts what it skipped,
     and gives a regular expression one second. The walk never follows links.
  5. **`Open`** is `ReadOnly`, refuses file types that run code, and never waits for the app
     (§6.10 q2). `Regex` keeps its Accepted name (§6.10 q1).
  6. **`Compare`** gives 3 lines of context, says when only line endings or the encoding differ,
     compares binary files by bytes, and stops at 64 MB or 2,000,000 lines a file.
  7. **`List Tree`** has no depth limit and stops at 10,000 entries, marking folders it didn't
     list.
  8. **Result tables** sort and filter in the view; the `Filter` command waits for slice 8
     (§6.10 q4). Links open with Ctrl+click or Ctrl+Enter and always show their target.
- Consequences: Slice 3 builds on these. The views use Avalonia's own controls, with no new
  package. The owner questions left after review (§6.10, and links that are only cloud folders)
  stay open until the owner answers them.

## D-092: Technical defaults for M1 slice 4, and links versus cloud folders
- Date: 2026-12-15
- Status: Accepted (technical defaults; the owner may revisit any of them. Item 1 is an owner
  answer.)
- Context: Slice 4 (captured `Run`, `Find program`, `Stop`, the input line) needs working answers
  to points the architecture leaves open. The build plan lists them in
  `research/m1-build-plan.md` §7.11, with owner questions in §7.10. Slice 3's review also asked
  whether OneDrive folders count as links (§6.10).
- Decision:
  1. **Only real links are links (owner answer).** A symbolic link or junction, which has a target,
     counts as a link: walks don't enter it, and `Copy`, `Delete` and `Undo` treat it as one entry.
     OneDrive and other cloud folders count as normal folders. This changes slice 2's behaviour for
     them; it still needs checking on a Windows PC with OneDrive.
  2. Slice 4 follows build plan §7.11 as written there. The ones most likely to matter to the
     owner:
     - **Stop (D-082 item 2):** the first press closes input and sends Ctrl+C together; the
       second press, the 3 s deadline, or a missing bridge ends the program's job. A stopped run
       ends Cancelled.
     - **The bridge:** `xterminal-bridge ctrl-signal <pid>`, a NativeAOT helper in
       `src/XTerminal.Helpers`, published on Windows only.
     - **Output:** decoded per line (UTF-8, else the console's OEM code page), escape sequences
       stripped, never interpreted (D-044); a lone CR replaces the line; 500-line segments; 64 MB
       of text per block, then a cache file.
     - **Programs:** PATH × PATHEXT, never Here for a bare word. `.cmd` and `.bat` go through
       ComSpec with D-083's escaping. Windowed programs and batch files on a UNC Here are refused
       until slice 5.
     - **Bare `Run` and `Run project`** have no reading in M1; the .NET module adds them in M2.
     - **Ids:** `core.run-program`, `core.find-program` and `console.stop`, confirmed before the
       first release that ships them (as D-090 item 3).
     - **Hints:** "Waiting for input?" after 3 s and the quiet hint after 10 s (D-083 item 4).
- Consequences: Slice 4 builds on these. The Windows process tests need the bridge and run only in
  CI on Windows. The open owner questions in §7.10 stay open until answered.
