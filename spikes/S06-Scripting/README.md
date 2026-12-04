# Spike S-06: script commands (Roslyn)

Roadmap M0, spike S-06. The report is
[docs/design/research/spikes/S-06.md](../../docs/design/research/spikes/S-06.md).

Throwaway code: never referenced by `src/`, never shipped, not in `xTerminal.slnx`.

## The question (roadmap M0 table)

Roslyn compile → collectible load context → unload; cold and warm compile latency (Roslyn
ReadyToRun); Roslyn size; shipped reference assemblies vs implementation assemblies
(architecture §9.3).

| | |
| --- | --- |
| Go bar | Compiles and loads; latency and size recorded; startup never loads Roslyn |
| If it fails | Restart hint after N reloads (the default anyway); rely on the cache |
| Gates | M3 |

## What it does

Three small assemblies stand in for the real ones (architecture §2.2):

| Project | Stands in for | Notes |
| --- | --- | --- |
| `S06.Contracts` | `XTerminal.Extensibility` | `IScriptCommand` and `ScriptContext`. Its reference assembly is copied to `ref\`. |
| `S06.Compiler` | `XTerminal.Scripting` (boundary L) | The only project that references Roslyn. `CSharpCompilation` into an assembly with an embedded portable PDB, not `CSharpScript`. |
| `S06.Host` | The app | Never names a Roslyn type. It calls the compiler only through `LazyCompiler` (`NoInlining` methods). |

The host build copies the runtime's reference assemblies (from the targeting pack the build
already uses) and the contracts' reference assembly into `ref\`, as §9.3 plans for `app\ref\`.

`run.ps1` publishes the host twice, both self-contained (D-005, D-029): once with ReadyToRun (as
the app ships) and once without. It then runs `S06.Host report`, which starts a fresh child
process for every cold measurement and writes the report. It measures:

| Section | What |
| --- | --- |
| Size on disk | Roslyn dlls (and whether they are ReadyToRun), satellite resources, `ref\`, the whole folder |
| Cold compile | First compile in a new process (5 processes), with `ref\` and with the implementation assemblies (the TPA list) |
| Warm compile | 20 new versions of the same file in one process |
| Startup with the cache | The §9.3 cache (`<hash>.dll`, keyed by source hash, API MVID and Roslyn's file version). The second process hits the cache; the report lists which assemblies it loaded, to show that Roslyn and `S06.Compiler` stay unloaded. |
| Unload | Weak-reference check after `Unload()`; a script that leaves a callback with the host (stays alive until the host drops it); 100 reloads; memory with 100 versions kept loaded |
| Diagnostics | A type error, a script that needs a source generator, and a stack trace with file and line |

Sample scripts are in `scripts/`. They are copied next to the host as data, not compiled into it.

## Run it on the owner's machine (Windows 11)

Needs the .NET 11 SDK. From the repository root, in PowerShell:

```powershell
powershell -ExecutionPolicy Bypass -File spikes\S06-Scripting\run.ps1
```

Options: `-Cold 5 -Warm 20 -Reloads 100 -Out <file.md> -Note "<text>"`. The report goes to
`spikes\S06-Scripting\results\S06-windows-<date>.md`. It takes about a minute. Run it on AC power
with the machine idle; run it twice and keep both reports if the numbers differ much.

In the container: `spikes/S06-Scripting/run.sh --note "..."`.

## Packages

Checked against each package's nuspec `<license>` (D-011). Not in `Directory.Packages.props`:
spike only, pinned with `VersionOverride`.

| Package | Version | Licence | GPL-3.0 compatible |
| --- | --- | --- | --- |
| Microsoft.CodeAnalysis.CSharp | 5.12.0 | MIT | Yes |
| Microsoft.CodeAnalysis.Common (dependency) | 5.12.0 | MIT | Yes |
| Microsoft.CodeAnalysis.Analyzers (dependency, build only) | 5.9.0 | MIT | Yes |

The self-contained publishes also download these packs (from `project.assets.json`, nuspecs
checked):

| Pack | Version | Licence | GPL-3.0 compatible |
| --- | --- | --- | --- |
| Microsoft.NETCore.App.Runtime.<rid> | 11.0.0 | MIT | Yes |
| Microsoft.AspNetCore.App.Runtime.<rid> (downloaded, not used) | 11.0.0 | MIT | Yes |
| Microsoft.NETCore.App.Crossgen2.<rid> (ReadyToRun compiler, build only) | 11.0.0 | MIT | Yes |
