# Spike S-07: MSBuild logger

Roadmap M0, spike S-07. The report is
[docs/design/research/spikes/S-07.md](../../docs/design/research/spikes/S-07.md).

Throwaway code: never referenced by `src/`, never shipped, not in `xTerminal.slnx`.

## The question (roadmap M0 table)

Which TFM every supported SDK loads; behaviour when it can't load; central vs distributed logger
with worker nodes (architecture §7.8).

| | |
| --- | --- |
| Go bar | Per-project progress and `Diagnostic`s from logger events on the installed SDKs |
| If it fails | Console-logger canonical lines and SARIF; binlog replay |
| Gates | M2 |

## What it does

| Part | What |
| --- | --- |
| `S07.Logger` | Stand-in for `XTerminal.MSBuild.Logger.dll`. `JsonLogger` (central, `INodeLogger`) writes one JSON line per build, project, warning and error event to a named pipe (`pipe=<name>`). `JsonForwardingLogger` is the node half for `-distributedlogger`. `ThrowingLogger` fails on purpose. No dependency but `Microsoft.Build.Framework`, which is compile-time only; JSON is written by hand. Built for netstandard2.0, net8.0, net10.0 and net11.0. |
| `fixture/` | `Fixture.sln` with three projects: `Lib` (clean), `Warns` (CS0219 warning, references `Lib`) and `Broken` (CS0029 error). Its own `Directory.Build.props` stops the repository's settings from applying, and it targets the SDK's own TFM, so every SDK builds it without downloads (the runner writes `net<SDK major>.0` into its copy). |
| `S07.Runner` | Builds the logger, copies it and the fixture to the temp folder, pins each installed SDK with a `global.json`, runs `dotnet build` with the §7.8 console arguments plus the logger, listens on the pipe and writes the report. |

The report covers:

1. Every installed SDK (`dotnet --list-sdks`) × every logger TFM: does it load, which runtime
   MSBuild runs on, what the build reports.
2. Per-project progress lanes and diagnostics from the events, compared with the console's
   canonical `file(line,col): error CODE` lines.
3. `-logger` with `-m:1` and `-m`, and `-dl` (central*forwarding) with `-m`: events seen by the
   central logger, node ids, which worker processes loaded the forwarding logger.
4. A second, incremental build of the same copy.
5. Failure cases: missing dll, a file that isn't an assembly, a wrong class name, `Initialize`
   throwing, a missing pipe parameter. Exit code, message and whether any project built.

Builds use `-nr:false` and `MSBUILDDISABLENODEREUSE=1`, so no MSBuild node outlives the spike. The
spike never runs `dotnet build-server shutdown`.

## Run it on the owner's machine (Windows 11)

Needs the .NET 11 SDK. Install the other SDKs you use (for example 8.0 and 10.0) first: the
"which TFM loads" matrix covers every installed SDK, and a logger too new for an older SDK's
MSBuild can only fail there. From the repository root, in PowerShell:

```powershell
powershell -ExecutionPolicy Bypass -File spikes\S07-MSBuildLogger\run.ps1
```

Options: `-Out <file.md> -Note "<text>"`. The report goes to
`spikes\S07-MSBuildLogger\results\S07-windows-<date>.md`. It takes about a minute per installed
SDK.

In the container: `spikes/S07-MSBuildLogger/run.sh --note "..."`.

## Packages

Checked against each package's nuspec (D-011). Not in `Directory.Packages.props`: spike only,
pinned with `VersionOverride`. None of them is copied next to the logger.

| Package | Version | Licence | GPL-3.0 compatible | Notes |
| --- | --- | --- | --- | --- |
| Microsoft.Build.Framework | 18.12.2 | MIT | Yes | `ExcludeAssets="runtime"`: MSBuild supplies its own copy |
| Microsoft.NET.StringTools (dependency) | 18.12.2 | MIT | Yes | |
| System.Memory, System.Buffers, System.Numerics.Vectors, System.Runtime.CompilerServices.Unsafe (netstandard2.0 dependencies) | 4.6.3, 4.6.1, 4.6.1, 6.1.2 | MIT | Yes | |
| NETStandard.Library (implicit for netstandard2.0) | 2.0.3 | MIT (licence URL: dotnet/standard `LICENSE.TXT`) | Yes | Build only |
| Microsoft.NETCore.App.Ref, Microsoft.AspNetCore.App.Ref (targeting packs for the net8.0 and net10.0 builds) | 8.0.34, 10.0.15 | MIT | Yes | Build only |
| Microsoft.NETCore.Platforms (dependency of NETStandard.Library) | 1.1.0 | No SPDX expression; the licence URL is Microsoft's old .NET Library licence (`go.microsoft.com/fwlink/?LinkId=329770`) | **To check** | Build-time metadata only, nothing shipped. Any netstandard2.0 project pulls it in, so the real logger needs this checked if it targets netstandard2.0. |
