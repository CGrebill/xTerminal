# Vision

> **Draft.** Mostly unconfirmed. Items marked _(assumed)_ need the owner's confirmation.

## One-line pitch

A fast, GPU-accelerated, good-looking terminal written in C#/.NET, with a built-in local AI
assistant, a searchable command library and first-class .NET/developer tooling integration.

## What it is _(assumed)_

A **terminal emulator** that hosts existing shells (PowerShell, bash, zsh, cmd, ...) through
the OS pseudo-terminal, adding a modern UI and developer features on top. It is
_not_ (assumed) a new shell language. See Q-001.

## Design pillars (from the notes)

1. **Performance:** GPU-accelerated rendering, ahead-of-time compiled (R2R or NativeAOT).
2. **Aesthetics:** dark, modern, sleek, glassy transparency, with colored edge-pulse notifications and status effects.
3. **Modularity:** custom commands and extensions, and a configurable UI layout.
4. **Cross-platform:** runs on more than Windows. Which platforms, and in what order, is Q-003.
5. **Developer-centric:** git integration, .NET integration and, later, IDE integration.
6. **Assisted:** a local AI assistant and a searchable command library.

## Audience

TBD (Q-005). Personal tool, open-source project, or product?

## Non-goals

TBD.
