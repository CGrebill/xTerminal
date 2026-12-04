# Building xTerminal

> **Planned.** There is no solution yet: the repository holds design docs and a placeholder
> project. This page says what building will need, from the accepted design. It becomes real
> instructions in M0, when the walking skeleton is built (`design/roadmap.md`).

## Prerequisites

| You want to | You need |
| --- | --- |
| Build and run the full app | Windows 11, x64 (D-068) and the .NET 11 SDK |
| Build and test the UI-free core | The .NET 11 SDK on Windows or Linux. CI builds and tests the core on both (architecture §2.5) |
| Run the headless UI tests | The .NET 11 SDK. They use Avalonia.Headless, so they are expected to run off Windows too; this isn't recorded yet |
| Run the process-host and wrapper integration tests | Windows 11; git and the .NET SDK for the wrapper tests (architecture §10.7) |

The app targets `net11.0` (`net11.0-windows` for `XTerminal.Platform.Windows`). The .NET runtime
is pinned per release, with a move to .NET 12 LTS soon after it ships (architecture §9.5).

## Commands (Planned)

| Task | Command |
| --- | --- |
| Build | `dotnet build` |
| Test | `dotnet test` |
| Format check | `dotnet format --verify-no-changes` |

- Every project gets `Nullable`, the latest analyzers and `EnforceCodeStyleInBuild` from
  `Directory.Build.props`. Warnings are errors in CI (`process.md`).
- Package versions are pinned centrally in `Directory.Packages.props`.

## Publish (Planned)

What a release build produces is decided; the exact commands come with the release pipeline in M0.

| Part | How it is built | Source |
| --- | --- | --- |
| The app | Self-contained, ReadyToRun, untrimmed (plugins need the full framework) | D-005, D-029; architecture §10.8 |
| Helper exes (`xterminal-askpass`, `xterminal-bridge`, `xterminal-elevated`) | NativeAOT | architecture §2.2 |
| Built-in docs | Reference pages generated from metadata, copied with the `user/` and `extending/` Markdown into `app\docs\` | architecture §10.8, §10.10 |
| Installer | Per-user installer, unsigned (SmartScreen warning explained in the README) | D-031, D-042; tool Accepted (AQ-49, D-067) |

AI models are never bundled. The CPU and Vulkan llama.cpp backends ship in `app\` and load only
when the assistant is on (architecture §10.8).
