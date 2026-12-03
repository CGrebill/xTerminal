# Vision

> **Draft.** Mostly unconfirmed. Items marked _(assumed)_ need the owner's confirmation.

## One-line pitch

A fast, good-looking command environment written in C#/.NET, where commands are C# code,, with a built-in local AI
assistant, a searchable command library and first-class .NET/developer tooling integration.

## What it is

**Its own command environment, not a terminal emulator** (D-044). You type a command, C# code
runs inside xTerminal, and you get a structured result drawn with real UI controls. There's no
PTY, no escape-code emulation and no character grid. External programs are reached through
native wrappers, captured child processes, or a hand-off to a separate console window
(`proposals/native-command-environment.md`). It's **.NET-developer-centric** (D-007) and Windows
comes first (D-003).

## Design pillars (from the notes)

1. **Performance:** GPU-accelerated rendering, ahead-of-time compiled (R2R or NativeAOT).
2. **Aesthetics:** dark, modern, sleek, glassy transparency, with colored edge-pulse notifications and status effects.
3. **Modularity:** custom commands and extensions, and a configurable UI layout.
4. **Cross-platform:** runs on more than Windows. Which platforms, and in what order, is Q-003.
5. **Developer-centric:** git integration, .NET integration and, later, IDE integration.
6. **Assisted:** a local AI assistant and a searchable command library.
7. **New, not retro (D-065):** xTerminal is a new kind of tool, not another terminal or shell. Its
   architecture is modern and sensible on its own terms, free of backward-compatibility debt.
   Conventions are kept only when they earn their place.

## Audience

Public, open-source project (D-006). The primary user is a .NET developer on Windows, and the
owner is the first user. Broader audience to be defined.

## Non-goals

TBD.
