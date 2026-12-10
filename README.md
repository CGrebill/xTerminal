# xTerminal

A command environment for .NET developers on Windows 11, written in C# with Avalonia.

You type a one-word command, such as `Status`, `Navigate src` or `Delete bin`. C# code inside
xTerminal runs it and returns typed results, which are drawn as real controls: tables, file
lists, diffs and test results. xTerminal is **not** a terminal emulator and doesn't host a shell.
Familiar spellings still work and teach the new words (`git status → Status`), and `?` asks the
local AI assistant (`? delete all the bin folders`).

> **Status: early development (milestone M0).** The design is complete and the first code is
> being written. There's nothing to install yet.

## Highlights (planned)

- **One-word commands** with typed arguments, previews and undo. Every word can be renamed in
  your own Vocabulary.
- **Everything is a panel:** Console, Files, Git, .NET Project, Problems, Test Results, AI Chat,
  Docs and more, in a tiled window or as a floating HUD over your desktop.
- **Native git and .NET integration** with structured results, not scraped text.
- **A local AI assistant** running a GGUF model you choose. Nothing leaves your machine.
- **Extensible:** C# script commands, plugins, JSON packs and a control API for IDEs.
- **Dark, glassy and fast.** Self-contained, ReadyToRun build.

## Documentation

All docs are in [docs/](docs/README.md): the design and decisions, the architecture, and guides
for contributors. User docs ship inside the app.

## Building from source

You need the .NET 11 SDK. The full app targets Windows 11; the core builds and tests on Linux too.

```bash
dotnet build xTerminal.slnx
```

```bash
dotnet test xTerminal.slnx
```

Details: [docs/contributing/building.md](docs/contributing/building.md).

## Unsigned releases

Releases are not code-signed yet, so Windows SmartScreen shows an "unknown publisher" warning.
Choose **More info → Run anyway** if you trust the download from this repository's Releases page.

## Contributing

See [CONTRIBUTING.md](CONTRIBUTING.md). AI coding agents follow [AGENTS.md](AGENTS.md).
Found something confusing? Open an issue with the "I couldn't find how to…" or "This name confused
me" template.

## Licence

GPL-3.0. See [LICENSE](LICENSE) and [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
