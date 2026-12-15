# Building xTerminal

> **M0.** The solution skeleton exists (D-076). The app publish and the installer are Implemented
> (the installer is not yet verified on Windows); the helper exes and the built-in docs step are
> still Planned.

## Prerequisites

| You want to | You need |
| --- | --- |
| Build and run the full app | Windows 11, x64 (D-068) and the .NET 11 SDK |
| Build and test the UI-free core | The .NET 11 SDK on Windows or Linux. CI builds and tests the core on both (architecture §2.5) |
| Run the headless UI tests | The .NET 11 SDK on Windows or Linux. Avalonia 12 headless with Skia rendering runs on net11.0 on Linux (spike S-08, part 1) |
| Run the process-host and wrapper integration tests | Windows 11; git and the .NET SDK for the wrapper tests (architecture §10.7) |

The libraries target `net11.0`. `XTerminal.Platform.Windows`, its tests, `xTerminal.exe` (App) and
the architecture tests target `net11.0-windows` with `EnableWindowsTargeting`, so they build on Linux
too; the Platform.Windows tests skip there and must pass on Windows. The .NET runtime is pinned per
release, with a move to .NET 12 LTS soon after it ships (architecture §9.5).

## Commands

| Task | Command |
| --- | --- |
| Build | `dotnet build xTerminal.slnx` |
| Test | `dotnet test xTerminal.slnx` |
| Format check | `dotnet format xTerminal.slnx --verify-no-changes` |

Telemetry: set `DOTNET_CLI_TELEMETRY_OPTOUT=1`, `TESTINGPLATFORM_TELEMETRY_OPTOUT=1` and
`AVALONIA_TELEMETRY_OPTOUT=1` (Avalonia's build-time package collects anonymous build data
otherwise). CI sets all three.

- Every project gets `Nullable`, the latest analyzers and `EnforceCodeStyleInBuild` from
  `Directory.Build.props`. Warnings are errors in CI (`process.md`).
- Package versions are pinned centrally in `Directory.Packages.props`.

## Run the walking skeleton (M0)

`xTerminal.exe` (`src/XTerminal.App`) opens one Console that interprets what you type against a small
read-only demo registry. Nothing runs yet; commands run from M1.

| Task | Command |
| --- | --- |
| Start the app | `dotnet run --project src/XTerminal.App` |
| Print the version | `dotnet run --project src/XTerminal.App -- --version` |
| Measure startup | `dotnet run --project src/XTerminal.App -- --startup-probe` |

`--safe-mode` (used by the "xTerminal (safe mode)" Start menu entry) is accepted and changes nothing
yet: there are no plugins, saved layout or assistant to skip (architecture §10.9).

`--data <folder>` keeps the app's data (the undo journal, `undo\journal.jsonl`, and its blobs) in
`<folder>`; a relative path is taken from the current folder, and a file exits with 2 (OP-14).
Without it, an installed xTerminal uses `data\` next to `app\` (D-040) and a development build uses
`artifacts\devdata` in the repository (git-ignored), or `%LOCALAPPDATA%\xTerminal\devdata` outside
one. Starting writes nothing; the folders are created on the first change. Status: Implemented
(S2b); not yet run on Windows.

`--startup-probe` starts the app, waits for the first rendered frame, prints one line such as
`startup-ms=412 working-set-mb=95.3` (time from process start; working set at that moment) and
exits. It exits with 1 if no frame is rendered in 30 s and 3 if it hasn't finished in 60 s. On
Windows `xTerminal.exe` is a GUI program, so its output is seen only when stdout is redirected (as a
benchmark harness does; in a console, pipe it: `xTerminal.exe --version | more`). On Linux it needs
a display (`xvfb-run` works). The Windows behaviour described here is not yet tested on Windows.

## Benchmarks (M0)

The benchmark harness lives in `bench/` (roadmap M0 exit criterion 5; architecture §10.7
Performance row). Details, flags and how to read the results: [bench/README.md](../../bench/README.md).

| Task | Command |
| --- | --- |
| Language benchmarks (BenchmarkDotNet) | `dotnet run -c Release --project bench/XTerminal.Benchmarks -- --label <label>` |
| Startup and keystroke latency | `dotnet run -c Release --project bench/XTerminal.Latency -- --label <label>` (build `src/XTerminal.App` in Release first, or pass `--app`) |

Both write `bench/results/<name>.<label>.md` and `.json`. On Linux the startup part needs a display
(`xvfb-run -a dotnet run ...`). `.github/workflows/bench.yml` runs both nightly and on demand on
`windows-latest` and uploads `bench/results/` as a workflow artifact; that is the only trend record
for now. Numbers from a container or a hosted runner are not go-bar measurements (§10.6 targets are
for the owner's machine).

## Publish and the installer (M0)

The release pipeline lives in `build/` (D-076; roadmap M0 exit criterion 4; architecture §10.8).

| Task | Command | Runs on |
| --- | --- | --- |
| Publish the app | `./build/publish.ps1 -Version 0.1.0` (PowerShell) or `build/publish.sh --version 0.1.0` | Windows, or Linux (cross-compiles the `win-x64` ReadyToRun code) |
| Build the installer | `./build/installer/build-installer.ps1 -Version 0.1.0` | Windows with Inno Setup 6 (`ISCC.exe` on `PATH` or in its default folder, or `-Iscc <path>`) |
| Smoke-test the installer | `./build/installer/smoke-test.ps1 -Installer artifacts/installer/xTerminal-0.1.0-win-x64-setup.exe -Version 0.1.0` | Windows; CI only (it installs for the current user and refuses if xTerminal is already installed) |

- **Publish** writes `artifacts/publish/app/`, deleting it first. The version is SemVer without a
  leading `v`; it defaults to `0.0.0-dev`.
- **The installer** (`build/installer/xTerminal.iss`) writes
  `artifacts/installer/xTerminal-<version>-win-x64-setup.exe` and a `.sha256` file. Defines:
  `AppVersion`, `FileVersion`, `PublishDir`, `OutputDir`.
- **Silent use:** `setup.exe /VERYSILENT /DIR="<folder>"` installs. `unins000.exe /VERYSILENT`
  uninstalls and keeps `data\`; add `/DELETEDATA` to delete it too.
- **CI:** the `installer` job in `ci.yml` runs all three on `windows-latest` on every push, with
  version `0.0.0-ci.<run>`. It installs to a folder whose name has spaces and non-ASCII characters,
  then starts, upgrades and uninstalls (keeping, then deleting `data\`). The installer and, on
  failure, the install logs are uploaded as workflow artifacts.
- **Release:** pushing a tag `v<SemVer>` (`v0.1.0`, `v0.2.0-preview.1`) runs `release.yml`. It builds,
  tests, publishes, builds and smoke-tests the installer, then creates a **draft** GitHub Release with
  the installer and its `.sha256` file. A version with a `-` suffix is marked as a pre-release. The
  owner edits and publishes the draft. Run by hand from a branch, `release.yml` is a dry run: version
  `0.0.0-dev.<run>`, an artifact and no release.

| Part | How it is built | Source | Status |
| --- | --- | --- | --- |
| The app | Self-contained, ReadyToRun, untrimmed (plugins need the full framework), `win-x64`. XML doc files are left out; PDBs are kept | D-005, D-029; architecture §10.8 | Implemented (M0) |
| Helper exes (`xterminal-askpass`, `xterminal-bridge`, `xterminal-elevated`) | NativeAOT | architecture §2.2 | Planned |
| Built-in docs | Reference pages generated from metadata, copied with the `user/` and `extending/` Markdown into `app\docs\` | architecture §10.8, §10.10 | Planned |
| Installer | Inno Setup 6, per-user (`PrivilegesRequired=lowest`) into `%LOCALAPPDATA%\Programs\xTerminal` with `app\` and `data\`. Start menu entries for xTerminal and "xTerminal (safe mode)" (`--safe-mode`). Upgrades replace `app\` and keep `data\`; Inno's close-applications is the backstop for a running instance. The uninstaller asks before deleting `data\` (default: keep). Windows 11 x64 only. Unsigned (SmartScreen warning explained in the README and the release notes) | D-031, D-040, D-042; tool Accepted (AQ-49, D-067) | Implemented (M0); not yet run on Windows |
| "Open xTerminal here" entry, asking a running instance to exit | Needs `--here` and the instance channel | architecture §10.8 | Planned (M1) |

AI models are never bundled. The CPU and Vulkan llama.cpp backends ship in `app\` and load only
when the assistant is on (architecture §10.8).
