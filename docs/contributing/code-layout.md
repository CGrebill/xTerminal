# Code layout

> **In progress (M0).** `XTerminal.Extensibility`, `XTerminal.Core`, `XTerminal.UI` and
> `XTerminal.App` exist; the other assemblies are created when a milestone needs them (D-076).
> This page summarises the assemblies and dependency rules of
> [architecture §2](../architecture/modules.md), which is the source. Where they differ, §2 wins.
> The assembly split is Accepted (AQ-01, D-067).

## When something gets its own assembly

Every part is a module behind a small interface (D-048). A module gets its own assembly only when
the compiler or loader must enforce a boundary:

| Code | Boundary |
| --- | --- |
| P | Public contract with its own version |
| U | Must stay UI-free (the embeddable core, D-007) |
| T | Different target framework, OS-specific target or NativeAOT |
| L | Heavy or native dependency that loads lazily (LLamaSharp; Roslyn is no longer shipped, D-084) |
| X | Separate process |
| D | Third-party dependency kept out of the core (StreamJsonRpc, the MCP SDK) |

Anything else is a namespace inside an existing assembly. The built-in modules (Core commands,
Files, Git, DotNet, NuGet, Editor, System, Assistant, Docs) are namespaces, each with its own
`IModule`, in two assemblies.

## The assemblies

| Assembly | Role | Boundary |
| --- | --- | --- |
| `XTerminal.Extensibility` | Public plugin API, UI-free | P, U |
| `XTerminal.Extensibility.UI` | Public plugin API for panels and views (Avalonia) | P |
| `XTerminal.Protocol` | Public `xtp/1` wire contract (DTOs, JSON Schema) | P, U |
| `XTerminal.Core` | The embeddable, OS-neutral core: language, registry, runner, sessions, settings, process layer | U |
| `XTerminal.Platform.Windows` | Windows implementations of the platform seams; the only Win32 P/Invoke | U, T |
| `XTerminal.Scripting` | Compiles script commands with the installed .NET SDK; banned-API analyzer; compile cache (D-084). Whether it stays an assembly is open | none (was L) |
| `XTerminal.Ai` | The one AI harness and the MCP client (after v1, D-087) | U, D |
| `XTerminal.Ai.LlamaSharp` | The local model backend; never loaded when AI is off | L |
| `XTerminal.Rpc` | `xtp/1` server and client, control API, permissions; extensions and the MCP server adapter after v1 (D-087) | U, D |
| `XTerminal.Modules` | Built-in modules (commands) | U |
| `XTerminal.Modules.UI` | Panels and views of the built-in modules | n/a |
| `XTerminal.UI` | Host infrastructure: panel hosts (Tiled with floating panels inside the window; HUD later, D-086), Console, palette, Settings host, themes | n/a |
| `XTerminal.App` (`xTerminal.exe`) | Composition root | n/a |
| `XTerminal.MSBuild.Logger.dll` | Loaded by the user's MSBuild; forwards build events | T |
| `xterminal-askpass.exe`, `xterminal-bridge.exe`, `xterminal-elevated.exe` | NativeAOT helper exes | X, T |

## Dependency rules

Checked by architecture tests (architecture §10.7).

1. Built-in modules, plugins and scripts reference only `Extensibility` and `Extensibility.UI`.
   If a built-in needs an internal hook, the hook becomes public API or the feature moves into
   Core. The only exceptions are the host parts of `XTerminal.UI`.
2. `Core` never references Avalonia, LLamaSharp, Roslyn, StreamJsonRpc, the MCP SDK or any
   OS-specific API. UI and modules reach the AI only through the `IAssistant` facade.
3. `App` is the only composition root.
4. Only the helpers are NativeAOT. Everything else ships ReadyToRun, untrimmed.
5. The public API exposes no third-party types except Avalonia (in `Extensibility.UI` only) and
   `Microsoft.Extensions.*.Abstractions`.

## Folders

Decided in D-076:

| Path | Holds |
| --- | --- |
| `xTerminal.slnx` | The one solution |
| `src/<AssemblyName>/` | One project per assembly above, created only when a milestone needs it (D-048) |
| `tests/<AssemblyName>.Tests/` | One test project per assembly (xUnit v3) |
| `tests/XTerminal.Architecture.Tests/` | The dependency rules above, checked on compiled assemblies |
| `spikes/<Spike>/` | Throwaway M0 spike code; never referenced by `src/`, never shipped; reports go to `design/research/spikes/` |
| `bench/` | Benchmark harness (BenchmarkDotNet, startup and keystroke latency) |
| `build/` | Installer script and release tooling |
| `Directory.Build.props`, `Directory.Packages.props`, `global.json`, `.editorconfig` | Shared build settings, pinned package versions, pinned SDK, code style |

Today `src/` holds `XTerminal.Extensibility`, `XTerminal.Core`, `XTerminal.UI` (the walking-skeleton
Console, the theme and a read-only demo registry) and `XTerminal.App` (`xTerminal.exe`), and
`tests/` holds `XTerminal.Core.Tests`, `XTerminal.UI.Tests` (Avalonia headless) and
`XTerminal.Architecture.Tests`. `bench/` holds `XTerminal.Benchmarks` (BenchmarkDotNet) and
`XTerminal.Latency` (startup and headless keystroke latency); see [bench/README.md](../../bench/README.md).
`build/` holds the publish scripts (`publish.ps1`, `publish.sh`) and `build/installer/` the Inno Setup
script and its build and smoke-test scripts; see [building.md](building.md).
Like the test projects, the bench projects may reference `XTerminal.UI` and Core internals; the
"only App references UI" rule covers `src/`. They aren't test projects, so `dotnet test` doesn't run
them.
