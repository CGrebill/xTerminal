# Spikes S-01, S-02, S-04, S-05, S-11, S-16: Windows process hosting

Roadmap M0. One harness for the six spikes about running programs and deleting files on Windows
([architecture §7.3, §7.6, §7.7](../../docs/architecture/external-programs.md) and
[§3.6](../../docs/architecture/command-model.md)). The reports are
`docs/design/research/spikes/S-01.md`, `S-02.md`, `S-04.md`, `S-05.md`, `S-11.md` and `S-16.md`.

Throwaway code: never referenced by `src/`, never shipped, not in `xTerminal.slnx`. No PTY,
ConPTY, VT emulation or hosted shell anywhere (D-044): every program runs captured through pipes
or in a separate window, and captured text has its escape sequences removed, never interpreted.

## What it answers

The questions, go bars and fallbacks are the roadmap's (Accepted: AQ-72, AQ-73, D-067).

| Spike | Question | Go bar | If it fails | Subcommand |
| --- | --- | --- | --- | --- |
| S-01 | Does git hang on the invisible `CONIN$`; does `GIT_TERMINAL_PROMPT=0` make it fail fast; do console grandchildren stay windowless? A matrix of daily CLIs (git, dotnet, npm/npx, docker, gh, az, winget, pip): which refuse, change behaviour or wait without a console | Fast, explained failure; no visible windows; every matrix row has a routing entry | Route affected programs to the separate window; extend profiles | `s01` |
| S-02 | `ctrl-signal` reaches only the command's tree for `dotnet run`, `npm run dev`, `python`; suspended start + per-command job nested under `KillOnParentExit`; `dotnet build` twice (build-server survival); `.cmd` escaping (`npm install "pkg@^1"`) | Stop visible < 300 ms (§10.6); no orphaned processes; build servers survive | `CreateNewProcessGroup` + CTRL_BREAK; else close stdin, then job kill | `s02` |
| S-04 | Bytes written by `cmd /c dir`, a .NET console app and Python for non-ASCII names under `CreateNoWindow` | Correct text with per-program profile entries | Per-program encoding entries | `s04` |
| S-05 | With Windows Terminal as the default terminal application: exit code and job membership kept | Exit code recorded in the block; Stop works | `hold` wrapper relays the exit code over the child channel | `s05` |
| S-11 | Programmatic restore from the Recycle Bin; does `CanRecycle` predict the shell on UNC, USB, oversized and long paths | Restore works; prediction matches on every tested case | Undo opens the Recycle Bin with the item selected ("assisted"); unknown volumes treated as Destructive | `s11` |
| S-16 | Install to a path with spaces and non-ASCII characters: git commit (editor), git fetch (askpass), `dotnet build` (logger argument), `.cmd` shims; are unsigned NativeAOT helpers blocked by Smart App Control or antivirus | All four work; helpers run | Quote and escape per route; helper self-test routes affected operations to the separate window | `s16` |

The harness records numbers and observations. It never writes a go/no-go verdict; the owner
compares the numbers with the go bars and writes the verdict in the spike pages.

## What is in the folder

| Path | What |
| --- | --- |
| `WinProcess.csproj` | The harness, a console app (`net11.0-windows`). Subcommands per spike, `all`, `selftest` |
| `CapturedRun.cs` | One launch: pipes read concurrently as raw bytes, timestamps, the per-command job. Two launchers: **DotNet** (.NET 11 `StartSuspended` + `KillOnParentExit`, own job, `SafeProcessHandle.Resume()`) and **Native** (own `CreateProcessW` + `CREATE_SUSPENDED`, own kill-on-close backstop job) |
| `JobObject.cs`, `Native.cs` | Job objects and every Win32 call, through `LibraryImport` |
| `Stopper.cs` | The ladder steps: close stdin, ctrl-signal helper, the same calls in-process, CTRL_BREAK to a new process group, `TerminateJobObject`, and the whole ladder |
| `CmdLine.cs` | The cmd.exe escaping rule for `.cmd`/`.bat` (Rust's post-"BatBadBut" rule), the MSVCRT rule, PATH + PATHEXT lookup |
| `RecycleBin.cs` | `SHFileOperationW` delete, `$I`/`$R` records, restore by move and by the shell's "undelete" verb, the `CanRecycle` candidate |
| `WindowWatch.cs` | Records visible top-level windows that appear during a run |
| `S01Console.cs` … `S16InstallPaths.cs`, `SelfTest.cs` | The cases |
| `Child/` | The purpose-built child: `wait` (obeys Ctrl+C), `ignore` (ignores it), `read`, `prompt` (partial line), `tree N` and `holders N MS` (grandchildren that keep the pipe open), `conin` (opens `CONIN$`), `conout`, `readkey`, `console-info`, `grandchild-info`, `oem` (OEM, ANSI and UTF-8 bytes), `list DIR`, `echo-args`, `exit CODE MS`. It is also the `ctrl-signal` helper, git's editor (`edit`) and askpass (`XT_SPIKE_ROLE=askpass`) |
| `Logger/` | A minimal MSBuild logger for S-16, compiled against the SDK's own `Microsoft.Build.Framework.dll` |
| `private/` | Reports, logs and publish output. Git-ignored (`spikes/**/private/`) |

**Packages: none.** The logger references `Microsoft.Build.Framework.dll` from the installed SDK
(MIT, not copied, not shipped). Nothing is added to `Directory.Packages.props` or
`THIRD-PARTY-NOTICES.md`.

## Run it on the owner's Windows 11 PC

Prerequisites: the .NET 11 SDK. The spikes use whatever of git (Git for Windows), node/npm,
Python, docker, gh, az, winget and PowerShell 7 are installed, and skip the rest. For the
NativeAOT helper (optional, step 2) the Visual Studio C++ build tools.

From the repository root, in PowerShell:

```powershell
$env:DOTNET_CLI_TELEMETRY_OPTOUT = 1
# 1. Self-contained ReadyToRun build, like a release (roadmap M0: spikes don't run under the debugger).
dotnet publish spikes/WinProcess/WinProcess.csproj -c Release -r win-x64 --self-contained -p:PublishReadyToRun=true -o spikes/WinProcess/private/publish

# 2. Optional: the child as a NativeAOT exe, for the real helper start time (S-02) and the
#    Smart App Control question (S-16).
dotnet publish spikes/WinProcess/Child/Child.csproj -c Release -r win-x64 -p:PublishAot=true -o spikes/WinProcess/private/aot

# 3. Everything, one report. Add --helper if you did step 2.
spikes\WinProcess\private\publish\WinProcess.exe all --helper spikes\WinProcess\private\aot\Child.exe
```

It takes about 10 to 15 minutes, mostly the stop ladder and the CLI matrix. Progress is printed;
the report is written after each spike to
`spikes/WinProcess/private/WinProcess-report-<time>.md`, with a `.log` beside it.

Quick run without publishing: `dotnet run -c Release --project spikes/WinProcess -- all`.

### Options

| Option | Meaning |
| --- | --- |
| `all`, `selftest`, `s01`, `s02`, `s04`, `s05`, `s11`, `s16` | What to run; a comma list works (`s02,s05`). Default `all` |
| `--out <file.md>` | Report path |
| `--helper <exe>` | The ctrl-signal helper and the helper copied into the S-16 install folder. Default: the JIT-built `Child.exe` |
| `--child <exe>` | The child program for every other case |
| `--offline` | Skip the rows that may use the network (`npx` of a missing package, `docker login`, `gh auth status`, `winget list`, the real `npm install`) |
| `--path <dir>` | S-11: also test this folder. Pass a UNC share (`\\server\share\folder`) and a USB drive folder (`E:\test`). Repeatable |
| `--all-volumes` | S-11: also test the root of every ready fixed and removable volume (creates and removes `X:\xTerminal-S11-…`) |
| `--keep` | Keep the temporary workspace (`%TEMP%\xt-winprocess-…`) |

### What it does to the machine

- Everything happens in `%TEMP%\xt-winprocess-<random>\`, removed at the end.
- **Windows appear.** Some cases are meant to show a window: the S-05 separate-window launches,
  the `.cmd` that runs `start`, and any program that pops one (that is what S-01 checks). They
  close by themselves or are killed. Don't type into them.
- git runs with an empty global config and no system config, so your editor, signing and
  credential helper are never used. The "remote" is a local endpoint on 127.0.0.1 that answers
  401; nothing goes to the network for git.
- `az login`, `gh auth login` and `docker login` never receive input. `gh auth login` and
  `docker login` run with no answer and are killed at their cap.
- `dotnet build` leaves build servers running until the harness exits (they're in its backstop
  job). It never runs `dotnet build-server shutdown`.
- S-11 only deletes files it created. Items it moves to the Recycle Bin are restored or purged
  from the bin. With `--path` or `--all-volumes` it writes a small folder there and removes it.
- S-16 adds a Mark of the Web (`Zone.Identifier`, ZoneId=3) to its own copy of the helper. With
  Smart App Control on, Windows may show a "blocked" notification; that is the result.
- No process is ever killed by name; only the harness's own jobs and processes.

### Before you commit numbers

The report redacts the profile path, temp folder, user name and machine name, but output
excerpts come from real tools (for example `gh auth status` prints your GitHub account). Read
it before copying numbers into `docs/design/research/spikes/`. Keep the raw report in `private/`.
When a spike page cites the run, also commit a redacted copy in `results/` (for example
`results/S01-windows-<date>.md`): remove account names, tokens and one-time codes, and say at the
top what was changed, as the CI copies do.

## CI run (D-081)

The owner doesn't use npm, npx, docker, az, pip or python, so the rows for them run on GitHub's
`windows-latest` runner, which has them (D-081). The job `tools` in
[`.github/workflows/spikes.yml`](../../.github/workflows/spikes.yml) runs on demand
(`workflow_dispatch`) and on pushes and pull requests that change this folder,
`spikes/S07-MSBuildLogger/` or the workflow. Its `s07` job runs S-07 with SDK 10 and SDK 11.

| Where | What runs | What it is for |
| --- | --- | --- |
| CI, `windows-latest` | `selftest`, `s01`, `s04`, `s02`: one step each, the whole spike (the git, dotnet and child rows too) | Behaviour checks for the tools the owner lacks: hangs, windows, encodings, routing. Hosted-runner times are not go-bar numbers |
| Owner's PC | `all`, which adds `s05`, `s11` and `s16`, with `--helper` for the NativeAOT helper | Speed and latency bars (D-022). S-05 (Windows Terminal as the default terminal), S-11 (Recycle Bin on UNC and USB) and S-16 (install paths, Smart App Control) need the owner's desktop, drives and settings |

What the job does:

- Prints the version of node, npm, npx, docker, az, python, pip, gh, git and winget (stdin
  closed, 60 s cap each). A missing tool is recorded as "not found", never a failure.
- Publishes the harness as in step 1 above, then runs each spike with its own `--out` under
  `artifacts/spikes/` and its own step timeout (above the sum of its rows' caps), so a hang loses
  only that spike's report.
- Removes `CI` and `GITHUB_ACTIONS` from the harness's environment: tools that detect CI may
  behave differently from a developer's PC. No `--offline`: the network rows run.
- Passes no token: `gh` and `az` run logged out, and `az login` is never run. docker runs only
  `version`, `login` with no input and `run --pull never`; no image is pulled. The runner's docker
  engine is the Windows one.
- Ctrl+C: every captured program gets its own hidden console (`CreateNoWindow`), and the helper
  attaches to the target's console, so an event reaches only the target's tree and the helper.
  The in-process step that killed the harness on the owner's PC ([S-02](../../docs/design/research/spikes/S-02.md))
  is not in the matrix.
- Writes the reports to the job summary and uploads `artifacts/spikes/` (reports and `.log`
  files) as the artifact `spikes-tools-<run number>`, kept 30 days.

The CI reports are evidence from a machine that is not the owner's. The owner decides what goes
into the spike pages and writes any verdict there. Reports from a CI run that the spike pages cite are copied to
`results/` (for example `results/S01-ci-windows-latest-20261206.md`).

## Why it builds on Linux but runs only on Windows

The project targets `net11.0-windows` with `EnableWindowsTargeting`, so it builds on Linux (CI,
this container). The spikes call job objects, consoles, the Recycle Bin and the shell, which
exist only on Windows. On Linux, `all` runs only `selftest` and marks each spike "Not run: needs
Windows". The self-test checks what doesn't need Windows: both escaping rules, the `$I` parser,
the report writer, the x64 sizes of the interop structs, and launch, drain, prompt and
close-stdin against the child's portable modes. To run it in the container:

```bash
export DOTNET_ROOT=/root/.dotnet PATH=/root/.dotnet:$PATH DOTNET_CLI_TELEMETRY_OPTOUT=1
CI=true dotnet build spikes/WinProcess/WinProcess.csproj -c Release
spikes/WinProcess/bin/Release/net11.0-windows/WinProcess selftest
```

None of the Win32 code has run anywhere yet. Every case is isolated: a failing call becomes an
`error: …` row and the run goes on, so a first run on Windows may need small fixes.

## How the harness behaves like the app

- **No console.** xTerminal is a GUI process. `WinProcess.exe` relaunches itself as a worker with
  redirected output, and the worker calls `FreeConsole` before any launch; the first process only
  relays progress. The report header says whether the worker had a console and whether it was in
  a job.
- **Captured launch** (§7.3): `UseShellExecute = false`, `CreateNoWindow = true`, all three
  streams redirected and read concurrently as raw bytes, `ArgumentList` only, `.cmd`/`.bat` via
  `cmd.exe /e:ON /v:OFF /d /c ""script" args"`, suspended start, per-command job (no limits, not
  kill-on-close) nested under the `KillOnParentExit` backstop, then resume.
- **Completion** is the root's exit plus a 250 ms drain, not pipe EOF.
- **Separate window** (§7.7): no redirection, `CreateNoWindow = false`, no `UseShellExecute`, not
  in the backstop, own non-killing job.
