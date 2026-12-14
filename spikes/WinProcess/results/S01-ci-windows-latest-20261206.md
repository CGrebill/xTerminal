# WinProcess spike report (S-01, S-02, S-04, S-05, S-11, S-16)

> Copied from the `spikes-tools` artifact of run 47694762206 (GitHub `windows-latest`, D-081). One change: the `gh auth login` one-time device code is replaced by `XXXX-XXXX`.

Numbers from this machine. Evidence only: the go/no-go call against the roadmap's go bars is the owner's, written in `docs/design/research/spikes/`.

- Generated: 2026-12-06 20:00
- OS: Microsoft Windows 10.0.26100 (Windows Server 2025 Datacenter 24H2, build 26100.33828), X64
- CPU: AMD EPYC 7763 64-Core Processor, 4 logical processors
- .NET: .NET 11.0.0; harness 1.0.0.0; build Release
- Harness: console window after FreeConsole = none (like the GUI app); harness itself in a job = yes
- Child: `D:\a\xTerminal\xTerminal\spikes\WinProcess\private\publish\Child.exe`; ctrl-signal helper: `D:\a\xTerminal\xTerminal\spikes\WinProcess\private\publish\Child.exe`
- Tools: git found, dotnet found, npm found, npx found, node found, docker found, gh found, az found, winget found, pip found, python found, pwsh found, powershell found


## S-01 Captured programs without a console


### The invisible console

| Case | Exit | Root exit | First output | New visible windows | Output (last lines) |
| --- | --- | --- | --- | --- | --- |
| Child console-info | 0 | 83 ms | 77 ms | none | `console-info pid=1120 consoleWindow=0x0 visible=False inputCP=437 outputCP=437 stdin=pipe stdout=pipe stderr=pipe` |
| Child grandchild-info (console grandchild, no flags) | 0 | 171 ms | 73 ms | none | `console-info pid=9120 consoleWindow=0x0 visible=False inputCP=437 outputCP=437 stdin=pipe stdout=pipe stderr=pipe` / `console-info pid=3836 consoleWindow=0x0 visible=False inputCP=437 outputCP=437 stdin=pipe stdout=pipe stderr=pipe` |
| Child conin (reads CONIN$ directly; 5 s cap) | timed out | 5010 ms | 69 ms | none | `CONIN$ opened; reading one byte (this blocks on an invisible console)` |
| Child conout (writes CONOUT$) | 0 | 92 ms | 86 ms | none | `wrote one line to CONOUT$ (not to stdout)` |
| Child readkey (Console.ReadKey) | 3 | 79 ms | 73 ms | none | `readkey threw InvalidOperationException: Cannot read keys when either application does not have a console or when console input has been red…` |
| Child prompt (partial line, then `Ada`) | 0 | 89 ms | 71 ms | none | `Name: Hello, Ada` |


### git prompts and editors

git runs with no user or system config (`GIT_CONFIG_GLOBAL` = an empty file, `GIT_CONFIG_NOSYSTEM=1`), so the owner's editor, signing and credential helper are not used. The remote is a local endpoint that answers 401 + Basic to every request; nothing goes to the network.

| Case | Exit | Root exit | First output | New visible windows | Output (last lines) |
| --- | --- | --- | --- | --- | --- |
| git ls-remote (401), no askpass, prompts allowed; 10 s cap | 128 | 449 ms | 437 ms | none | `error: failed to execute prompt script (exit code 1)` / `fatal: could not read Username for 'http://127.0.0.1:51415': No such file or directory`; 401s served: 1, with credentials: 0 |
| git ls-remote (401), GIT_TERMINAL_PROMPT=0 | 128 | 107 ms | 99 ms | none | `fatal: could not read Username for 'http://127.0.0.1:51415': terminal prompts disabled`; 401s served: 1, with credentials: 0 |
| git ls-remote (401), GIT_ASKPASS = Child | 128 | 265 ms | 256 ms | none | `fatal: Authentication failed for 'http://127.0.0.1:51415/spike/repo.git/'`; 401s served: 2, with credentials: 1 |
| git commit, GIT_EDITOR=vi (git's own vim); 8 s cap | timed out | 8007 ms | 427 ms | none | `Vim: Warning: Output is not to a terminal` / `Vim: Warning: Input is not from a terminal`; 401s served: 0, with credentials: 0 |
| git commit, GIT_EDITOR = Child edit | 0 | 186 ms | 181 ms | none | `[main (root-commit) f6b4a17] S-16 spike commit`; 401s served: 0, with credentials: 0 |
| git alias running Child console-info through sh (console grandchild) | 0 | 147 ms | 136 ms | none | `console-info pid=5460 consoleWindow=0x0 visible=False inputCP=437 outputCP=437 stdin=pipe stdout=pipe stderr=pipe`; 401s served: 0, with credentials: 0 |

Askpass prompts received: askpass Username for 'http://127.0.0.1:51415': / askpass Password for 'http://xt-spike@127.0.0.1:51415':.


### CLI matrix

Each row runs captured with stdin left open (as in a block with its input line), `NO_COLOR=1`, and the row's cap. `.cmd` shims run through cmd.exe with the escaping rule. Observed is a heuristic for review: waits = killed at the cap; refuses = non-zero exit with tty/terminal/interactive wording. The suggested route is for review, not a decision. `az login` is never run.

| Command | Observed | Exit | Root exit | New visible windows | Left in the job at root exit | Output (last lines) | Suggested route (review) |
| --- | --- | --- | --- | --- | --- | --- | --- |
| git --version | runs | 0 | 50 ms | none | exited(6256) | `git version 2.56.1.windows.1` | captured (default) |
| dotnet --version | runs | 0 | 60 ms | none | none | `11.0.100` | captured (default) |
| dotnet new console -o <workspace>\new-console --force | runs | 0 | 4383 ms | none | none | `Restored <workspace>\new-console\new-console.csproj (in 2 ms).` / `Restore succeeded.` | captured (default) |
| npm --version | runs | 0 | 336 ms | none | exited(4256) | `10.9.9` | captured (default) |
| npm init (interactive questionnaire) | waits (killed at 15 s) | timed out | 15008 ms | none | none | `Press ^C at any time to quit.` / `package name: (npm-init)` | `{ "program": "npm", "args": ["init"], "mode": "separate" }` |
| npm init -y | runs | 0 | 2013 ms | none | exited(968) | `"license": "ISC"` / `}` | captured (default) |
| npx --version | runs | 0 | 302 ms | none | exited(9288) | `10.9.9` | captured (default) |
| npx --no-install xt-spike-nonexistent-zzz | fails | 1 | 1158 ms | none | exited(2248) | `npm error 404 tarball, folder, http url, or git url.` / `npm error A complete log of this run can be found in: C:\npm\cache\_logs\2026-12-06T20_01_02_725Z-debug-0.log` | `{ "program": "npx", "args": ["--no-install", "xt-spike-nonexistent-zzz"], "mode": "separate" }` |
| npx xt-spike-nonexistent-zzz (does it ask before installing?) | fails | 1 | 800 ms | none | exited(1476) | `npm error 404 tarball, folder, http url, or git url.` / `npm error A complete log of this run can be found in: C:\npm\cache\_logs\2026-12-06T20_01_04_030Z-debug-0.log` | `{ "program": "npx", "args": ["xt-spike-nonexistent-zzz"], "mode": "separate" }` |
| docker version | runs | 0 | 203 ms | none | none | `OS/Arch:          windows/amd64` / `Experimental:     false` | captured (default) |
| docker login (no credentials are given) | runs | 0 | 452 ms | none | none | `Authenticating with existing credentials... [Username: githubactions]` / `Info -> To login with a different account, run 'docker logout' followed by 'docker login'` | captured (default) |
| docker run -it --rm --pull never hello-world | refuses without a console | 1 | 59 ms | none | none | `cannot attach stdin to a TTY-enabled container because stdin is not a terminal` | `{ "program": "docker", "args": ["run", "-it"], "mode": "separate" }` |
| gh --version | runs | 0 | 102 ms | none | none | `gh version 2.106.0 (2026-11-25)` / `https://github.com/cli/cli/releases/tag/v2.106.0` | captured (default) |
| gh auth status | fails | 1 | 109 ms | none | none | `You are not logged into any GitHub hosts. To log in, run: gh auth login` | `{ "program": "gh", "args": ["auth", "status"], "mode": "separate" }` |
| gh auth login (never answered) | waits (killed at 15 s) | timed out | 15015 ms | none | none | `! One-time code (XXXX-XXXX) copied to clipboard` / `Open this URL to continue in your web browser: https://github.com/login/device` | `{ "program": "gh", "args": ["auth", "login"], "mode": "separate" }` |
| az --version | runs | 0 | 1307 ms | none | exited(7344), python(5984), conhost(2752) | `Legal docs and information: aka.ms/AzureCliLegal` / `WARNING: You have 2 update(s) available. Consider updating your CLI installation with 'az upgrade'` | captured (default) |
| az account show | fails | 1 | 1678 ms | none | exited(7124), python(9416), conhost(7456) | `ERROR: Please run 'az login' to setup account.` | `{ "program": "az", "args": ["account", "show"], "mode": "separate" }` |
| az configure (interactive; never answered) | refuses without a console | 1 | 632 ms | none | exited(3552), python(9728), conhost(9592) | `AZURE_EXTENSION_DIR = C:\Program Files\Common Files\AzureCliExtensionDirectory` / `ERROR: This command is interactive and no tty available.` | `{ "program": "az", "args": ["configure"], "mode": "separate" }` |
| winget --version | runs | 0 | 148 ms | none | none | `v1.11.510` | captured (default) |
| winget list --count 1 | waits (killed at 60 s) | timed out | 60057 ms | none | none | `Do you agree to all the source agreements terms?` / `[Y] Yes  [N] No:` | `{ "program": "winget", "args": ["list", "--count"], "mode": "separate" }` |
| winget list --count 1 --disable-interactivity | fails | -1978335162 | 525 ms | none | none | `The source requires the current machine's 2-letter geographic region to be sent to the backend service to function properly (ex. "US").` / `One or more of the source agreements were not agreed to. Operation cancelled. Please accept the source agreements or remove the correspondin…` | `{ "program": "winget", "args": ["list", "--count"], "mode": "separate" }` |
| pip --version | runs | 0 | 202 ms | none | exited(2116) | `pip 26.3 from C:\hostedtoolcache\windows\Python\3.12.10\x64\Lib\site-packages\pip (python 3.12)` | captured (default) |
| pip list --disable-pip-version-check | runs | 0 | 753 ms | none | exited(2880) | `platformdirs 4.14.9` / `userpath     1.9.2` | captured (default) |
| pip uninstall xt-spike-nonexistent-zzz | runs | 0 | 1822 ms | none | exited(7952) | `WARNING: Skipping xt-spike-nonexistent-zzz as it is not installed.` | captured (default) |
| python -c "import sys; print(sys.stdin.isatty(), sys.stdout.isatty(), sys.stdout.encoding)" | runs | 0 | 37 ms | none | exited(1536) | `False False cp1252` | captured (default) |
| python (no arguments: the REPL on a pipe) | waits (killed at 5 s) | timed out | 5006 ms | none | none | (no output) | `{ "program": "python", "args": [], "mode": "separate" }` |

