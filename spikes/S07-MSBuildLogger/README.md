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
| `S07.Logger` | Stand-in for `XTerminal.MSBuild.Logger.dll`. `JsonLogger` (central, `INodeLogger`) writes one JSON line per build, project, warning and error event to a named pipe (`pipe=<name>`). `JsonForwardingLogger` is the node half for `-distributedlogger`. `ThrowingLogger` fails on purpose. No dependency but `Microsoft.Build.Framework`, which is compile-time only; JSON is written by hand. Built for netstandard2.0, net10.0 and net11.0 (net8.0 was dropped with D-081). |
| `fixture/` | `Fixture.sln` with three projects: `Lib` (clean), `Warns` (CS0219 warning, references `Lib`) and `Broken` (CS0029 error). Its own `Directory.Build.props` stops the repository's settings from applying, and it targets the SDK's own TFM, so every SDK builds it without downloads (the runner writes `net<SDK major>.0` into its copy). |
| `S07.Runner` | Builds the logger, copies it and the fixture to the temp folder, pins each supported installed SDK with a `global.json`, runs `dotnet build` with the §7.8 console arguments plus the logger in a clean MSBuild environment, listens on the pipe and writes the report. |

The report covers:

1. Every installed SDK 10 or later (`dotnet --list-sdks`) × every logger TFM: does it load, which
   runtime MSBuild runs on, what the build reports. Older SDKs are out of support (D-081 item 2)
   and get a row "out of support, not tested"; nothing is built with them.
2. Per-project progress lanes and diagnostics from the events, compared with the console's
   canonical `file(line,col): error CODE` lines.
3. `-logger` with `-m:1` and `-m`, and `-dl` (central*forwarding) with `-m`: events seen by the
   central logger, node ids, which worker processes loaded the forwarding logger.
4. A second, incremental build of the same copy.
5. Failure cases: missing dll, a file that isn't an assembly, a wrong class name, `Initialize`
   throwing, a missing pipe parameter. Exit code, message and whether any project built.

Builds use `-nr:false` and `MSBUILDDISABLENODEREUSE=1`, so no MSBuild node outlives the spike. The
spike never runs `dotnet build-server shutdown`.

## Clean MSBuild environment (D-081 item 3)

A program started by `dotnet run` (or by an MSBuild `Exec` task) inherits variables that pin MSBuild
to the SDK that started it. The owner's first Windows run leaked SDK 11's into the pinned SDK 10
builds, which then printed `MSB4216` naming `sdk\11.0.100`. Every child `dotnet` the runner starts
(the logger build, `--list-sdks` and each fixture build) now gets a clean environment:

| Removed | Why |
| --- | --- |
| Every variable whose name starts with `MSBuild`, `_MSBUILD` or `DOTNET_MSBUILD_` (any case) | `dotnet run` sets `MSBuildExtensionsPath`, `MSBuildSDKsPath` and `MSBUILDFAILONDRIVEENUMERATINGWILDCARD` for its child; an `Exec` task's child also gets `MSBuildLoadMicrosoftTargetsReadOnly`, `MSBUILDUSESERVER` and `_MSBUILDTLENABLED`. `MSBUILD_EXE_PATH`, `MSBuildStartupDirectory` and `DOTNET_MSBUILD_SDK_RESOLVER_*` (SDK resolver overrides) are named in the SDK's binaries but weren't seen in either probe; they go too. |
| `DOTNET_HOST_PATH`, `DOTNET_EXPERIMENTAL_HOST_PATH` | Set by the SDK for its children (the first) or read by MSBuild as an override (the second); they point at one host. |
| `DOTNET_NUGET_SIGNATURE_VERIFICATION` | Set by the SDK on Linux for an `Exec` child; each SDK sets its own. |

Kept: `PATH`, `DOTNET_ROOT`, `DOTNET_ROOT_<arch>` (a root, not an SDK) and everything else. The
runner then sets `MSBUILDDISABLENODEREUSE=1`, `DOTNET_CLI_TELEMETRY_OPTOUT=1` and `DOTNET_NOLOGO=1`,
and removes `CI` for the fixture builds. The report's "Environment of the builds" section lists what
was removed, with the values. The report shows the dotnet root, temp and profile folders as
`<dotnet root>`, `<temp>` and `<profile>`, so it can be committed or shown in a CI summary. The
list came from printing the environment of a small program run under `dotnet run` and of an
`Exec` task's child on SDK 11.0.100 (Linux), and from the variable names in the SDK's
`dotnet.dll`, `Microsoft.DotNet.Cli.Utils.dll` and `Microsoft.Build.dll`.

`--inherit-env` turns the cleaning off, to reproduce the fault. In the container, with SDK 10.0.404
and 11.0.100 side by side, it gives the owner's numbers again (41 JSON lines, 3 / 6 from the logger,
`MSB4216` naming `sdk/11.0.100`); without it SDK 10 reports the fixture's own 1 / 1.

## Run it on the owner's machine (Windows 11)

Needs the .NET 11 SDK; install SDK 10 too, side by side: the "which TFM loads" matrix covers every
installed supported SDK, and a logger too new for an older SDK's MSBuild can only fail there. From
the repository root, in PowerShell:

```powershell
powershell -ExecutionPolicy Bypass -File spikes\S07-MSBuildLogger\run.ps1
```

Options: `-Out <file.md> -Note "<text>"`. The report goes to
`spikes\S07-MSBuildLogger\results\S07-windows-<date>.md`. It takes about a minute per installed
SDK.

In the container: `spikes/S07-MSBuildLogger/run.sh --note "..."`.

## Runner options, output and exit codes (for CI)

| Option | What |
| --- | --- |
| `--out <file.md>` | Where to write the report. Default `results/S07-<os>-<UTC date>.md`. |
| `--note <text>` | A line quoted at the top of the report. |
| `--spike-dir <path>` | The spike folder, when the runner can't find it from its own location. |
| `--inherit-env` | Diagnostic: don't clean the children's environment (reproduces the leak). |

The report goes to the file and to stdout; progress lines (`[S-07] ...`) go to stderr, so stdout can
be appended to a CI job summary as it is. Exit codes: **0** the report was written, whatever the
builds did (the fixture's `Broken` project fails on purpose, and a net11.0 logger crashing SDK 10's
MSBuild is a result, not a harness failure); **1** the harness failed (the logger didn't build, no SDK
10 or later is installed, any other exception; the message is on stderr); **2** bad arguments.

D-081 item 3 runs the matrix in CI with SDK 10 and 11 side by side: the `s07` job of
`.github/workflows/spikes.yml` installs both on `windows-latest` and calls `run.ps1 -Out <file>`.

## Packages

Checked against each package's nuspec (D-011). Not in `Directory.Packages.props`: spike only,
pinned with `VersionOverride`. None of them is copied next to the logger.

| Package | Version | Licence | GPL-3.0 compatible | Notes |
| --- | --- | --- | --- | --- |
| Microsoft.Build.Framework | 18.12.2 | MIT | Yes | `ExcludeAssets="runtime"`: MSBuild supplies its own copy |
| Microsoft.NET.StringTools (dependency) | 18.12.2 | MIT | Yes | |
| System.Memory, System.Buffers, System.Numerics.Vectors, System.Runtime.CompilerServices.Unsafe (netstandard2.0 dependencies) | 4.6.3, 4.6.1, 4.6.1, 6.1.2 | MIT | Yes | |
| NETStandard.Library (implicit for netstandard2.0) | 2.0.3 | MIT (licence URL: dotnet/standard `LICENSE.TXT`) | Yes | Build only |
| Microsoft.NETCore.App.Ref, Microsoft.AspNetCore.App.Ref (targeting packs for the net10.0 build) | 10.0.15 | MIT | Yes | Build only |
| Microsoft.NETCore.Platforms (dependency of NETStandard.Library) | 1.1.0 | No SPDX expression; the licence URL is Microsoft's old .NET Library licence (`go.microsoft.com/fwlink/?LinkId=329770`) | **To check** | Build-time metadata only, nothing shipped. Any netstandard2.0 project pulls it in, so the real logger needs this checked if it targets netstandard2.0. |
