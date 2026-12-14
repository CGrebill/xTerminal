# Contributing to xTerminal

Thanks for helping. xTerminal is in early development, so the best contributions right now are
issues: bugs, confusing names, missing tasks and ideas.

## Before you start

- Read [AGENTS.md](AGENTS.md). Its hard rules apply to everyone, not just AI agents. The most
  important: no terminal emulation of any kind (D-044), one-word commands (D-070), and no
  unneeded complexity (D-048).
- Design decisions live in [docs/design/decisions.md](docs/design/decisions.md). If a change
  would contradict one, open an issue first.

## Building and testing

See [docs/contributing/building.md](docs/contributing/building.md). In short:

```bash
dotnet build xTerminal.slnx
```

```bash
dotnet test xTerminal.slnx
```

```bash
dotnet format xTerminal.slnx --verify-no-changes
```

## Pull requests

- Work on a branch and open a pull request against `master`. CI must pass. Feature branches are
  squash-merged.
- Keep each PR focused. Add or update tests, and update `CHANGELOG.md` under "Unreleased".
- Every command needs a summary, parameter summaries and an example (D-061).
- New dependencies must be GPL-3.0 compatible. Pin the version in `Directory.Packages.props` and
  list it in `THIRD-PARTY-NOTICES.md` (D-011).
- There's no CLA (D-028). A DCO sign-off (`git commit -s`) is welcome but optional.

## Code style

`.editorconfig` defines it, and `dotnet format` applies it. Docs use plain, short sentences.
More in [docs/contributing/conventions.md](docs/contributing/conventions.md).

## Conduct

Be kind and constructive. See [CODE_OF_CONDUCT.md](CODE_OF_CONDUCT.md).
