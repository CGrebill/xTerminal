# Engineering process

> **Accepted** (D-041, D-042). Practices may be refined during implementation; record changes in
> `design/decisions.md`.

## Repository and branching
- `master` is always releasable. Work happens on short-lived branches merged through pull
  requests. CI must pass before merging.
- Conventional, descriptive commit messages. Squash-merge feature branches.

## Code quality gates
- `Directory.Build.props` applies to every project:
  - `Nullable` enabled,
  - `TreatWarningsAsErrors` in CI,
  - latest analyzers (`AnalysisLevel`),
  - `EnforceCodeStyleInBuild`.
- `.editorconfig` holds code style. `dotnet format` is checked in CI.
- Central package management (`Directory.Packages.props`) pins every dependency version.
- Every dependency's licence is checked for GPL-3.0 compatibility before it's added (D-011).
  `THIRD-PARTY-NOTICES.md` lists them.

## Continuous integration (GitHub Actions, Windows runners)
- On every push and PR: restore, build, the test layers of `architecture/cross-cutting.md` §10.7, and a
  format check.
- Nightly or on demand: the benchmark harness (D-022), with results kept for trend comparison
  (`.github/workflows/bench.yml`). For now the results are kept only as workflow artifacts (90
  days); nothing compares them automatically yet.
- On every push, and on a release tag: self-contained R2R publish (D-029), build the installer
  (D-031) and smoke-test it (`installer` job in `ci.yml`). On a `v*` tag, `release.yml` does the
  same and attaches the installer to a draft GitHub Release for the owner to publish. Commands:
  `building.md`.

## Testing
- Unit tests (xUnit or similar) per project.
- The test layers of `architecture/cross-cutting.md` §10.7 (Accepted, AQ-46, D-067): language golden tests,
  registry validation, commands through a test host, process host, wrappers, protocol, UI
  (Avalonia.Headless), AI and the rest. Registry validation includes the command-word and
  Vocabulary checks (analyzers XT0101-XT0109, `design/proposals/vocabulary.md` §8). They replace the old VT-conformance, golden-screen and
  shell-integration lines: there is no terminal engine and no hosted shell (D-044).
- Benchmarks (BenchmarkDotNet) for parser, completion and result rendering, plus the startup and
  keystroke-latency harness (D-022).

## Versioning and releases
- Semantic Versioning (`MAJOR.MINOR.PATCH`). Pre-1.0 releases are `0.x`. The owner declares 1.0
  (D-033).
- `CHANGELOG.md` in "Keep a Changelog" format, updated in each PR.
- The plugin API (D-032) and the JSON-RPC protocol (D-030) are versioned separately, with a
  documented compatibility policy.
- **Code signing:** releases ship **unsigned** for now (D-042). Users will see a SmartScreen
  "unknown publisher" warning; the README explains it. Revisit later (e.g. SignPath Foundation
  for OSS, or a paid certificate).

## Community files
- `README.md` (what it is, screenshots, install, build from source).
- `CONTRIBUTING.md`: build steps, code style, PR process, DCO sign-off optional (D-028).
- `CODE_OF_CONDUCT.md` (Contributor Covenant).
- `SECURITY.md`: how to report vulnerabilities privately.
- Issue and PR templates. Besides bug and feature templates, two newcomer templates: "I couldn't
  find how to…" and "this name confused me". Help's **Report a problem** link opens a pre-filled
  issue in the browser; nothing is sent automatically. This is the newcomer feedback channel;
  there is no arranged usability test (D-071, AQ-93).

## Documentation
- `docs/design/` stays the design record. Decisions keep being logged in `design/decisions.md` during
  implementation.
- User documentation (settings reference, keybindings, plugin API guide) is generated or written
  alongside the features.
