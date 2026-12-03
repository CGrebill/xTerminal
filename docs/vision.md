# Vision

> **Draft.** Mostly unconfirmed. Items marked _(assumed)_ need the owner's confirmation.

## One-line pitch

A fast, GPU-accelerated, good-looking terminal written in C#/.NET, with a built-in local AI
assistant, a searchable command library and first-class .NET/developer tooling integration.

## What it is

A **terminal emulator** that hosts existing shells (PowerShell, bash, zsh, cmd, ...) through
the OS pseudo-terminal (D-001). It has **its own input editor** (D-002), so completion,
highlighting, the command library and AI work the same in every shell. It's
**.NET-developer-centric** (D-007). Windows comes first (D-003).

## Design pillars (from the notes)

1. **Performance:** GPU-accelerated rendering, ahead-of-time compiled (R2R or NativeAOT).
2. **Aesthetics:** dark, modern, sleek, glassy transparency, with colored edge-pulse notifications and status effects.
3. **Modularity:** custom commands and extensions, and a configurable UI layout.
4. **Cross-platform:** runs on more than Windows. Which platforms, and in what order, is Q-003.
5. **Developer-centric:** git integration, .NET integration and, later, IDE integration.
6. **Assisted:** a local AI assistant and a searchable command library.

## Audience

Public, open-source project (D-006). The primary user is a .NET developer on Windows, and the
owner is the first user. Broader audience to be defined.

## Non-goals

TBD.
