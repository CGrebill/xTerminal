# Spike S-12: git status cost

Roadmap M0, spike S-12. The report is
[docs/design/research/spikes/S-12.md](../../docs/design/research/spikes/S-12.md).

Throwaway code: never referenced by `src/`, never shipped, not in `xTerminal.slnx`.

## The question (roadmap M0 table)

The cost of `git --no-optional-locks status --porcelain=v2 -z` on a large repository
(architecture §7.8; the status-bar command adds `--branch --show-stash`).

| | |
| --- | --- |
| Go bar | First items < 300 ms on a 10k-file repo (§10.6) |
| If it fails | git's built-in fsmonitor; `--untracked-files=no` for the status-bar count |
| Gates | M2 |

## What it does

One console app, `S12.GitStatus`, with no packages:

1. Generates a repository in the temp folder (never in the working tree): 10,000 small C# files
   in 100 folders, plus 5,000 ignored files in `bin` and `obj` folders, and commits them with a
   throwaway identity passed by `-c` (your git config is not changed).
2. Times each git command 10 times as the app would start it (redirected output, no console, no
   shell), reading stdout as it streams: first byte, first complete entry record (not a `#`
   header) and exit.
3. Scenarios: process start cost (`git --version`); the clean repository; 20 modified, 5 staged
   and 10 untracked files, with plain git, with `--untracked-files=no`, with the untracked cache,
   and with git's built-in fsmonitor daemon where the git build has it (Git for Windows does);
   every tracked file touched with the same content, before and after one `git status` that may
   write the index.
4. "Plain" rows pass `-c core.fsmonitor=false -c core.untrackedCache=false`, so they measure git
   itself whatever your config says. The report records your config values.
5. Deletes the repository at the end (`--keep` keeps it) and stops the fsmonitor daemon it
   started.

## Run it on the owner's machine (Windows 11)

Needs the .NET 11 SDK and Git for Windows on PATH. From the repository root, in PowerShell:

```powershell
powershell -ExecutionPolicy Bypass -File spikes\S12-GitStatus\run.ps1
```

Options, after the script name: `--runs 10`, `--files 10000`, `--ignored 5000`, `--dir <folder>`
(where to create the repository; run once more with your usual source drive, for example a Dev
Drive, if it isn't `C:`), `--out <file.md>`, `--note "<text>"`, `--keep`. The report goes to
`spikes\S12-GitStatus\results\S12-windows-<date>.md`. It takes under a minute.

Antivirus real-time scanning changes these numbers a lot on Windows. Note in the report whether
the folder is excluded or on a Dev Drive.

In the container: `spikes/S12-GitStatus/run.sh --note "..."`.

## Packages

None.
