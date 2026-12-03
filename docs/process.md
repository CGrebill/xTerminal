# Engineering process

> **Proposed** (D-041: "a real application"). The owner reviews these practices; each becomes
> accepted when confirmed.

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
- On every push and PR: restore, build, unit tests, VT conformance tests (headless), and a
  format check.
- Nightly or on demand: the benchmark harness (D-022), with results kept for trend comparison.
- On a release tag: self-contained R2R publish (D-029), build the installer (D-031), and attach
  the artifacts to a GitHub Release.

## Testing
- Unit tests (xUnit or similar) per project.
- Terminal engine conformance: esctest2/vttest driven headlessly (`research/terminal-core.md`).
- Golden-screen snapshot tests for the renderer and engine.
- Integration tests for shell integration with PowerShell 7.
- Benchmarks (BenchmarkDotNet) for parser throughput and render time.

## Versioning and releases
- Semantic Versioning (`MAJOR.MINOR.PATCH`). Pre-1.0 releases are `0.x`. The owner declares 1.0
  (D-033).
- `CHANGELOG.md` in "Keep a Changelog" format, updated in each PR.
- The plugin API (D-032) and the JSON-RPC protocol (D-030) are versioned separately, with a
  documented compatibility policy.
- **Code signing:** unsigned installers trigger Windows SmartScreen warnings. Options include
  a free open-source signing service (e.g. SignPath Foundation; eligibility to verify) or a paid
  certificate. Owner decision needed.

## Community files
- `README.md` (what it is, screenshots, install, build from source).
- `CONTRIBUTING.md`: build steps, code style, PR process, DCO sign-off optional (D-028).
- `CODE_OF_CONDUCT.md` (Contributor Covenant).
- `SECURITY.md`: how to report vulnerabilities privately.
- Issue and PR templates.

## Documentation
- `docs/` stays the design record. Decisions keep being logged in `decisions.md` during
  implementation.
- User documentation (settings reference, keybindings, plugin API guide) is generated or written
  alongside the features.
