# Vision

> **Draft.** The direction is settled in `decisions.md` (D-044, D-065 and later). The audience
> beyond the owner is still to be defined.

## One-line pitch

A fast, good-looking command environment written in C#/.NET, where commands are C# code, with a
built-in local AI assistant, a searchable command library and first-class .NET/developer tooling
integration.

## What it is

**Its own command environment, not a terminal emulator** (D-044). You type a command, C# code
runs inside xTerminal, and you get a structured result drawn with real UI controls. There's no
PTY, no escape-code emulation and no character grid. External programs are reached through
native wrappers, captured child processes, or a hand-off to a separate console window
(D-046, `proposals/native-command-environment.md`). It's **.NET-developer-centric** (D-007) and
runs on **Windows 11** (D-068).

- **Everything is a panel** (D-055): the Console, AI Chat, files, git and the rest. Panels tile
  inside one window (**Tiled**) or float inside it (D-086). A **HUD** mode, where each panel is its
  own floating, glassy window over the desktop, comes later (D-055, D-086).
- **Short commands** (D-070): one plain English word, normally a verb, then the arguments:
  `Delete bin`, `Find "TODO"`, `Commit "Fix login"`, `Switch main`. The typed arguments say what
  kind of thing is meant. People can rename any command word in the **Vocabulary** (D-072), and
  the default words keep working everywhere.
- **Documentation is built in** (D-061): it ships with the app, matches the installed version,
  works offline, and is read by both the user and the AI.

## Design pillars (from the notes)

1. **Performance:** compiled ReadyToRun and shipped self-contained, so no .NET install is needed
   (D-005, D-029). Avalonia renders with the GPU (D-013).
2. **Aesthetics:** dark, modern, sleek, glassy transparency, with colored edge-pulse notifications
   and status effects (D-054).
3. **Modularity:** custom commands and extensions, and a configurable UI layout.
4. **Cross-platform core:** Windows 11 comes first and is the only platform for now (D-003,
   D-068). The core stays free of Windows-only APIs, and OS-specific services sit behind
   interfaces, so other platforms (including Android, someday) are not ruled out (D-060).
5. **Developer-centric:** git integration, .NET integration and, later, IDE integration: a
   separate C# editor app, planned after v1, drives xTerminal through its control API (D-007,
   D-085).
6. **Assisted:** a local AI assistant and a searchable command library.
7. **New, not retro (D-065):** xTerminal is a new kind of tool, not another terminal or shell. Its
   architecture is modern and sensible on its own terms, free of backward-compatibility debt.
   Conventions are kept only when they earn their place.

## Audience

Public, open-source project (D-006). The primary user is a .NET developer on Windows, and the
owner is the first user. Broader audience to be defined.

## Non-goals

| Not a goal | Why | Decision |
| --- | --- | --- |
| Terminal emulation | No PTY/ConPTY, no VT/ANSI emulation, no character grid, no hosted shells. | D-044 |
| Compatibility modes | Familiarity comes through translation (aliases as other spellings in the Vocabulary, `?`, help), never through layers that recreate old behaviour. | D-065, D-072 |
| Remote machines and SSH, for now | `ssh` can still run in the separate console window. May be revisited later. | D-051 |
| A light theme | Dark only. The high-contrast theme stays for accessibility. | D-054 |
| Video | No inline or background video. Images and GIFs stay. | D-021 |
| Other AI backends, for now | Local LLamaSharp is the only backend. Ollama, OpenAI-compatible and cloud endpoints are deferred. | D-062 |
| A docs website | Documentation is in the app only. The Markdown is still readable on GitHub. | D-062, D-066 |
| Windows 10 | Out of support, so xTerminal doesn't carry its compatibility. | D-068 |
| Android, now | A "someday" goal. No work is scheduled, but the architecture must not rule it out. | D-060 |
