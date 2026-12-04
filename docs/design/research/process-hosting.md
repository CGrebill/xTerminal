# Running console programs from a GUI app without a terminal

Checked: 2026-12-03

> Research input for how the app runs external programs (dotnet, git, npm, winget, pip,
> ssh and others) when it has no PTY/ConPTY, no VT emulator and no screen grid. Commands
> written in C# run in-process. This file covers only the *external program* path.
> Findings are evidence, not decisions.
>
> **How things were checked.** Sources were Microsoft Learn (Win32 console, process
> creation, .NET API docs), the .NET 11 "what's new" page and the .NET blog, and source
> files read directly from `raw.githubusercontent.com`. These included the `release/11.0`
> branch of `dotnet/runtime`, `git/git` `master`, `microsoft/vscode` `main`, the
> `microsoft/terminal` design specs and the Git Credential Manager docs. Other sources were
> git-scm.com, man.openbsd.org, docs.npmjs.com, pip.pypa.io, docs.python.org,
> no-color.org and force-color.org.
>
> **Gaps.** This session runs on Linux. **Nothing here was run on Windows.** Behaviour
> marked "inference" or "unverified" needs a prototype test (listed under Uncertainties).
> The GitHub API was not reachable for some repositories, including winget release notes.
> Several precedent claims (ISE, Package Manager Console) rest only on old blog posts or
> community answers. Those are flagged where they are used.

## Summary

- **A pipe is not a console, and some programs insist on a console.** `ReadConsole` "fails
  if used with a standard handle that has been redirected to be something other than a
  console handle"
  ([ReadConsole](https://learn.microsoft.com/en-us/windows/console/readconsole)). Programs
  that want a password or a keypress usually skip stdin and open the console device
  directly. Git does this on Windows by opening `CONIN$`/`CONOUT$` in
  [`compat/terminal.c`](https://github.com/git/git/blob/master/compat/terminal.c). The Git for
  Windows build first tries a `bash` prompt on `/dev/tty`, which also needs a console
  ([fork source](https://github.com/git-for-windows/git/blob/83482f6816194cd897e71ccb8e4885f7e8b2ea2c/compat/terminal.c)).
  Full-screen programs (vim, less, diskpart, netsh interactive) cannot work over pipes at
  all.
- **`CreateNoWindow` does not mean "no console".** Microsoft's console team spec says
  `CREATE_NO_WINDOW` spawns a new console host, the same as `CREATE_NEW_CONSOLE` except the
  window is invisible
  ([Console Allocation Policy spec](https://github.com/microsoft/terminal/blob/main/doc/specs/%237335%20-%20Console%20Allocation%20Policy.md)).
  So a child that opens `CONIN$` gets an *invisible* console and **waits for input nobody
  can type**. That is a silent hang. `DETACHED_PROCESS` (the .NET 11 `StartDetached`
  option) gives no console at all, so the same open fails fast instead. This difference is
  inferred from the docs, not tested.
- **Most hazards can be routed around with documented hooks, not emulation.**
  - **Git:** `GIT_PAGER=cat`, `GIT_EDITOR`/`GIT_SEQUENCE_EDITOR` pointing at a helper,
    `GIT_ASKPASS`, `GIT_TERMINAL_PROMPT=0`, and `GCM_MODAL_PARENTHWND` for Git Credential
    Manager dialogs.
  - **ssh:** `SSH_ASKPASS` plus `SSH_ASKPASS_REQUIRE=force`.
  - **Precedent:** VS Code's git extension already runs git over plain pipes with exactly
    these settings: `GIT_PAGER: 'cat'`, a `GIT_EDITOR` script that calls back into VS Code,
    `GIT_ASKPASS`, `SSH_ASKPASS` and `SSH_ASKPASS_REQUIRE: 'force'`
    ([git.ts](https://github.com/microsoft/vscode/blob/main/extensions/git/src/git.ts),
    [askpass.ts](https://github.com/microsoft/vscode/blob/main/extensions/git/src/askpass.ts),
    [gitEditor.ts](https://github.com/microsoft/vscode/blob/main/extensions/git/src/gitEditor.ts)).
- **Programs detect the pipe and degrade cleanly.** By default they drop colour and
  progress bars:
  - `dotnet build --tl:auto` uses the plain logger when stdout is redirected.
  - npm shows progress only when both stdout and stderr are TTYs, and colour only on TTYs.
  - git reports progress only when stderr is a terminal.
  - Each has a documented switch to force colour back on (`FORCE_COLOR`,
    `--color=always`, `-c color.ui=always`, `--progress`, `--tl:on`). Forcing puts
    VT/SGR bytes, and sometimes cursor movement, into the pipe.
- **.NET children on Windows do not emit ANSI colour over a pipe, even with
  `FORCE_COLOR`.** In the .NET 11 release source, the `FORCE_COLOR`/`NO_COLOR` check
  (`EmitAnsiColorCodes`) is used in `ConsolePal.Unix.cs` and is not referenced in
  `ConsolePal.Windows.cs`. There, `Console.ForegroundColor` calls
  `SetConsoleTextAttribute` and silently does nothing when no console screen buffer is
  found ([ConsolePal.Windows.cs, release/11.0](https://github.com/dotnet/runtime/blob/release/11.0/src/libraries/System.Console/src/System/ConsolePal.Windows.cs),
  [ConsoleUtils.cs](https://github.com/dotnet/runtime/blob/release/11.0/src/libraries/Common/src/System/Console/ConsoleUtils.cs)).
- **`Process.OutputDataReceived` is line-based and treats CR as a line end.** Prompts
  without a trailing newline (`Proceed? [y/N] `) never surface, and `\r` progress
  redraws become a flood of separate lines
  ([OutputDataReceived](https://learn.microsoft.com/en-us/dotnet/api/system.diagnostics.process.outputdatareceived)).
  The host must read the raw stream in chunks.
- **There is no clean Ctrl+C for a console-less child.** `GenerateConsoleCtrlEvent` only
  reaches processes that share the *caller's* console. CTRL+C cannot be targeted at one
  process group, and `CREATE_NEW_PROCESS_GROUP` disables CTRL+C in the new group
  ([GenerateConsoleCtrlEvent](https://learn.microsoft.com/en-us/windows/console/generateconsolectrlevent),
  [process creation flags](https://learn.microsoft.com/en-us/windows/win32/procthread/process-creation-flags)).
  Practical cancellation is:
  1. close stdin;
  2. optionally send a console control event through a small helper that attaches to the
     child's console. Inference: each `CreateNoWindow` child has its *own* console, so the
     helper could send CTRL_C to group 0 and reach only that command's tree, with no
     `CreateNewProcessGroup`;
  3. kill the tree with a **per-command job object**.
- **.NET 11 adds much of what is needed.** It added `KillOnParentExit` (a job object on
  Windows), `StartDetached`, `StartSuspended`, explicit `InheritedHandles` and
  `Standard*Handle`, and `Process.RunAndCaptureText`/`ReadAllLines`
  ([.NET blog](https://devblogs.microsoft.com/dotnet/process-api-improvements-in-dotnet-11/),
  [what's new](https://learn.microsoft.com/en-us/dotnet/core/whats-new/dotnet-11/libraries)).
  `ProcessStartInfo.CreateNewProcessGroup` already existed in .NET 10
  ([API page](https://learn.microsoft.com/en-us/dotnet/api/system.diagnostics.processstartinfo.createnewprocessgroup)).
  `KillOnParentExit` uses **one shared** job with `BREAKAWAY_OK` (replaced by a fresh shared
  job only when a start fails with access denied). It is orphan cleanup,
  not a per-command "kill this tree" handle.
- **Handing off to a real console window is cheap and keeps the exit code.** Start the
  program with no redirection and `CreateNoWindow=false`. A GUI parent has no console, so
  the child gets a new one
  ([Creation of a Console](https://learn.microsoft.com/en-us/windows/console/creation-of-a-console)).
  On Windows 11 that console is shown in the user's default terminal (Windows Terminal
  by default). The default-terminal spec implies the client process stays the app's
  direct child, so `WaitForExit` and `ExitCode` should still work (inference, untested).
  - Avoid launching through `wt.exe`. It is documented as opening a new Windows Terminal
    instance, so its exit code is probably not the program's (unverified).
  - This is the same escape hatch PowerShell ISE recommended (`start ftp.exe`) for
    console apps it could not host
    ([PowerShell team, 2009](https://devblogs.microsoft.com/powershell/console-application-non-support-in-the-ise/)).

## Findings

### 1. What happens to a console program launched from a GUI process

#### 1.1 Console allocation: three distinct situations

- **No flags, no redirection, GUI parent.** A GUI parent has no console. "GUI processes are
  not attached to a console when they are created"
  ([Creation of a Console](https://learn.microsoft.com/en-us/windows/console/creation-of-a-console)).
  A console-subsystem child therefore gets a **new, visible console window**. This is the
  "console window flashes up" behaviour.
- **`CREATE_NO_WINDOW`** (`ProcessStartInfo.CreateNoWindow = true`):
  - The Win32 flag table says "the console handle for the application is not set"
    ([process creation flags](https://learn.microsoft.com/en-us/windows/win32/procthread/process-creation-flags)).
  - The Windows console team's design spec is more precise. It says "`CREATE_NO_WINDOW`:
    No console inheritance, new console host **is** spawned for the new process … the same
    as `CREATE_NEW_CONSOLE`, except that the first connection packet specifies that the
    window should be invisible"
    ([spec #7335](https://github.com/microsoft/terminal/blob/main/doc/specs/%237335%20-%20Console%20Allocation%20Policy.md)).
  - A Python bug report says `GetConsoleWindow()` returns NULL in this mode
    ([bugs.python.org msg405166](https://bugs.python.org/msg405166)).
  - So the child has a working console *session* with no window.
- **`DETACHED_PROCESS`** (.NET 11 `ProcessStartInfo.StartDetached = true`):
  - "No console inheritance, no console host spawned" (same spec).
  - The child "can call the AllocConsole function at a later time to create a console"
    ([process creation flags](https://learn.microsoft.com/en-us/windows/win32/procthread/process-creation-flags)).
  - In .NET 11, `StartDetached` maps directly to `DETACHED_PROCESS`. Standard handles go
    to NUL unless redirected
    ([ProcessStartInfo.cs, release/11.0](https://github.com/dotnet/runtime/blob/release/11.0/src/libraries/System.Diagnostics.Process/src/System/Diagnostics/ProcessStartInfo.cs),
    [SafeProcessHandle.Windows.cs, release/11.0](https://github.com/dotnet/runtime/blob/release/11.0/src/libraries/System.Diagnostics.Process/src/Microsoft/Win32/SafeHandles/SafeProcessHandle.Windows.cs)).
  - Inference: a detached child that spawns its own console grandchildren (cmd, a build
    tool calling another exe) can cause those grandchildren to get **new visible console
    windows**, because they inherit no console. Not tested.

.NET sets these flags in `SafeProcessHandle.Windows.cs`:
`CreateNoWindow → CREATE_NO_WINDOW`, `CreateNewProcessGroup → CREATE_NEW_PROCESS_GROUP`,
`StartDetached → DETACHED_PROCESS`, and always `STARTF_USESTDHANDLES`
([source, release/11.0](https://github.com/dotnet/runtime/blob/release/11.0/src/libraries/System.Diagnostics.Process/src/Microsoft/Win32/SafeHandles/SafeProcessHandle.Windows.cs)).

Newer OS options (Windows 11 24H2, build 26100+):
- An app manifest `consoleAllocationPolicy` of `detached` lets a console-subsystem exe skip
  console allocation
  ([Console Allocation Policy](https://learn.microsoft.com/en-us/windows/console/console-allocation-policy)).
- `AllocConsoleWithOptions` with `ALLOC_CONSOLE_MODE_NO_WINDOW` creates a windowless
  console on demand
  ([ALLOC_CONSOLE_OPTIONS](https://learn.microsoft.com/en-us/windows/console/alloc-console-options)).

These only matter for programs we write ourselves, such as helper exes. They do not change
third-party tools.

#### 1.2 APIs that bypass or reject pipes

| API / behaviour | Over a pipe | Source |
| --- | --- | --- |
| `ReadConsole` / `WriteConsole` on std handles | Fail. "ReadConsole fails if used with a standard handle that has been redirected to be something other than a console handle." "WriteConsole fails if it is used with a standard handle that is redirected to a file". The docs tell programs to detect this and fall back to `ReadFile`/`WriteFile`, which work on pipes. | [ReadConsole](https://learn.microsoft.com/en-us/windows/console/readconsole), [WriteConsole](https://learn.microsoft.com/en-us/windows/console/writeconsole) |
| `GetConsoleMode` / `SetConsoleMode` | Take "a handle to the console input buffer or the console screen buffer". WriteConsole's docs suggest calling `GetConsoleMode` "and check whether it succeeds" to detect redirection, which is how many runtimes implement `isatty`. (GetConsoleMode's own page now recommends `NtQueryVolumeInformationFile` instead.) Echo-off password input relies on clearing `ENABLE_ECHO_INPUT`, a console input mode with no pipe equivalent. | [GetConsoleMode](https://learn.microsoft.com/en-us/windows/console/getconsolemode), [WriteConsole](https://learn.microsoft.com/en-us/windows/console/writeconsole) |
| Opening `CONIN$`/`CONOUT$` directly | Succeeds if the process has *any* console, including the invisible one from `CREATE_NO_WINDOW`. Fails with no console (`DETACHED_PROCESS`). (Git for Windows tries a `bash` `/dev/tty` prompt before this; see below.) | git [`compat/terminal.c`](https://github.com/git/git/blob/master/compat/terminal.c), [Git for Windows fork](https://github.com/git-for-windows/git/blob/83482f6816194cd897e71ccb8e4885f7e8b2ea2c/compat/terminal.c); allocation behaviour from [spec #7335](https://github.com/microsoft/terminal/blob/main/doc/specs/%237335%20-%20Console%20Allocation%20Policy.md) |
| `GetConsoleScreenBufferInfo` (colours, width) | Fails. .NET's Windows `Console` tries stdout, then stderr, then stdin, and gives up silently for colour setters. | [ConsolePal.Windows.cs](https://github.com/dotnet/runtime/blob/release/11.0/src/libraries/System.Console/src/System/ConsolePal.Windows.cs) |

**Concrete examples.**

- **git credential / passphrase prompt** (no helper or askpass configured):
  - On Windows git's terminal prompt uses `#define INPUT_PATH "CONIN$"` /
    `OUTPUT_PATH "CONOUT$"` and `CreateFileA("CONIN$", …)`
    ([compat/terminal.c](https://github.com/git/git/blob/master/compat/terminal.c)).
  - **Git for Windows differs (fact-check 2026-12-03).** The Git for Windows fork's
    `git_terminal_prompt` first runs `bash -c "cat >/dev/tty && read -r line </dev/tty ..."`
    ("try shell_prompt first, fall back to CONIN/OUT if bash is missing"), and only then
    opens `CONIN$`/`CONOUT$`. A missing bash is silent (`silent_exec_failure`); a bash that
    starts but exits non-zero prints "failed to execute prompt script (exit code N)" before
    the fallback
    ([git-for-windows compat/terminal.c@83482f6](https://github.com/git-for-windows/git/blob/83482f6816194cd897e71ccb8e4885f7e8b2ea2c/compat/terminal.c)).
  - **How git spawns that bash.** Git for Windows' `mingw_spawnve_fd` opens `CONOUT$` to
    check for a console. With no console it adds `DETACHED_PROCESS` ("It is necessary to use
    DETACHED_PROCESS instead of CREATE_NO_WINDOW to make ssh recognize that it has no
    console"). With a console the child inherits it
    ([compat/mingw.c@83482f6](https://github.com/git-for-windows/git/blob/83482f6816194cd897e71ccb8e4885f7e8b2ea2c/compat/mingw.c)).
    So a git that has the invisible `CREATE_NO_WINDOW` console passes it on to bash and
    ssh, and a git with no console runs them consoleless. This supports the inference
    below, but it was read from source, not tested.
  - Before it gets there, `prompt.c` (when the caller passes `PROMPT_ASKPASS`) tries
    `GIT_ASKPASS`, then `core.askPass` (the config key that fills `askpass_program`, per
    [environment.c](https://github.com/git/git/blob/master/environment.c)), then
    `SSH_ASKPASS`. If `GIT_TERMINAL_PROMPT` is false it dies with
    `could not read <prompt>terminal prompts disabled`, e.g. "could not read Password:
    terminal prompts disabled" ([prompt.c](https://github.com/git/git/blob/master/prompt.c)).
  - Inference: under `CreateNoWindow` the CONIN$ (or bash `/dev/tty`) prompt would wait
    forever on an invisible console. Under `StartDetached` it would fail. Not tested on
    Windows.
- **ssh (OpenSSH)**:
  - "If ssh needs a passphrase, it will read the passphrase from the current terminal if
    it was run from a terminal."
  - `SSH_ASKPASS_REQUIRE=force` makes it use the askpass program "regardless of whether
    DISPLAY is set" ([ssh(1)](https://man.openbsd.org/ssh.1)).
  - A TortoiseGit issue reports that with Win32-OpenSSH 8.9p1, `SSH_ASKPASS` alone fell
    back to reading stdin and hung, and `SSH_ASKPASS_REQUIRE=prefer|force` fixed it
    ([TortoiseGit #3996](https://gitlab.com/tortoisegit/tortoisegit/-/issues/3996)).
    That is a single community report and is unverified on current Win32-OpenSSH.
- **Sudo for Windows** (24H2+) has three modes:
  - `forceNewWindow` (the default) runs the command "in a new window".
  - `disableInput` runs it "in the current window, but with the input handle closed".
  - `normal` (inline) connects the elevated process to "the current console session"
    ([Sudo for Windows](https://learn.microsoft.com/en-us/windows/advanced-settings/sudo/)).
  - The docs describe inline/disableInput only in terms of a console window. How
    `sudo.exe` behaves when its parent has pipes and only a hidden console is **not
    documented**. Treat sudo as "external window only" until tested.
- **Interactive console tools** (netsh and diskpart interactive, ftp, `cmd /k`, editors,
  pagers): PowerShell ISE could not host them. See section 4.

#### 1.3 Detecting "not a terminal"

- **.NET.** `Console.IsOutputRedirected` is the standard check. On Windows, .NET's
  console colour API does not emit ANSI at all; it calls `SetConsoleTextAttribute`
  ([ConsolePal.Windows.cs](https://github.com/dotnet/runtime/blob/release/11.0/src/libraries/System.Console/src/System/ConsolePal.Windows.cs)).
- **Git for Windows.** It wraps `isatty()` (`winansi_isatty`). A pipe counts as a TTY
  only if its name looks like an MSYS2/Cygwin pty pipe (`msys-…-pty…`, `cygwin-…-pty…`)
  ([compat/winansi.c](https://github.com/git/git/blob/master/compat/winansi.c)).
  Anonymous pipes from `System.Diagnostics.Process` will not match, so git treats our
  stdout/stderr as non-terminals. That is inferred from the code.
- **Git's dumb-terminal logic.** `is_terminal_dumb()` is true when `TERM` is unset or
  `dumb`. When the terminal is dumb, git skips `$VISUAL`. If no `GIT_EDITOR`,
  `core.editor` or `$EDITOR` is set, it returns no editor ("Terminal is dumb, but EDITOR
  unset") ([editor.c](https://github.com/git/git/blob/master/editor.c)).

### 2. Colour and progress when output is a pipe

#### 2.1 The conventions

- **`NO_COLOR`.** When "present and not an empty string (regardless of its value)",
  it "prevents the addition of ANSI color". Command-line flags and config files should
  override it ([no-color.org](https://no-color.org/)).
- **`FORCE_COLOR`.** When "present and not an empty string … it should force the
  addition of ANSI color". This is an informal 2023 proposal. Node, npm, Python, .NET,
  pytest, uv and others list support ([force-color.org](https://force-color.org/)).
- **.NET 11 `System.Console`.** "When `FORCE_COLOR` is set,
  `Console.IsOutputRedirected` no longer suppresses ANSI escape codes"
  ([what's new in .NET 11](https://learn.microsoft.com/en-us/dotnet/core/whats-new/dotnet-11/libraries)).
  - In the release source, `GetColorOverrideFromEnvironment()` treats `FORCE_COLOR` and
    `DOTNET_SYSTEM_CONSOLE_ALLOW_ANSI_COLOR_REDIRECTION` (a legacy alias) as force-on and
    `NO_COLOR` as force-off.
  - `EmitAnsiColorCodes` is used in `ConsolePal.Unix.cs` and is not referenced in
    `ConsolePal.Windows.cs`
    ([ConsoleUtils.cs](https://github.com/dotnet/runtime/blob/release/11.0/src/libraries/Common/src/System/Console/ConsoleUtils.cs),
    [ConsolePal.Unix.cs](https://github.com/dotnet/runtime/blob/release/11.0/src/libraries/System.Console/src/System/ConsolePal.Unix.cs)).
  - **On Windows a .NET child using `Console.ForegroundColor` gives plain text over a
    pipe, whatever the environment.** Tools that write their own escape sequences, such
    as MSBuild's terminal logger, are separate.
- **`CLICOLOR` / `CLICOLOR_FORCE`.**
  - `CLICOLOR` set (with the others unset) means colour "should be used when the program
    is writing to a terminal".
  - `CLICOLOR_FORCE` set (and `NO_COLOR` unset) means "ANSI colors should be enabled no
    matter what".
  - `NO_COLOR` overrides both ([bixense.com/clicolors](https://bixense.com/clicolors/)).
  - Which of the tools in 2.2 honour `CLICOLOR_FORCE` was not checked.
- **`TERM`.** Most Windows-native tools do not read it. Git reads `TERM` only for the
  dumb-terminal checks above.

#### 2.2 Per-tool behaviour

| Tool | Default when stdout/stderr are pipes | How to force colour/progress | What forcing emits | Source |
| --- | --- | --- | --- | --- |
| `dotnet build` / MSBuild | `--tl:auto` (default) checks that "the terminal is capable … and isn't using a redirected standard output before enabling the new logger". Otherwise it uses the classic console logger. | `--tl:on` | Terminal-logger output: live-updating project lines, so cursor movement and not just SGR. MSBuild warns: "Don't parse the output". | [dotnet build](https://learn.microsoft.com/en-us/dotnet/core/tools/dotnet-build), [MSBuild CLI reference](https://learn.microsoft.com/en-us/visualstudio/msbuild/msbuild-command-line-reference) |
| git | Colour only "when written to the terminal" (`color.ui=auto`, the default since 1.8.4). Progress only "when [stderr] is attached to a terminal". No pager unless stdout is a TTY (`git_pager(r, isatty(1))`). | `-c color.ui=always`, `--progress` | SGR colour; progress lines redrawn with `\r` | [color.ui](https://git-scm.com/docs/git-config#Documentation/git-config.txt-colorui), [fetch --progress](https://git-scm.com/docs/git-fetch), [pager.c](https://github.com/git/git/blob/master/pager.c) |
| npm | `color: true` means "only prints color codes for tty file descriptors". `progress` defaults to true only "when not in CI and both stderr and stdout are TTYs". `NO_COLOR` disables colour. | `--color=always` | SGR | [npm config](https://docs.npmjs.com/cli/v11/using-npm/config) |
| npx / `npm exec` | "When standard input is not a TTY or a CI environment is detected, `--yes` is assumed". Missing packages are installed **without asking**. | n/a | n/a | [npm exec](https://docs.npmjs.com/cli/v11/commands/npm-exec) |
| pip | `--progress-bar [auto, on, off, raw] (default: auto)`, env `PIP_PROGRESS_BAR`. `--no-color`, `--no-input`. The docs do not say what `auto` does on a pipe (**unverified**). | `--progress-bar on` | progress bar redraws | [pip install](https://pip.pypa.io/en/stable/cli/pip_install/), [pip general options](https://pip.pypa.io/en/stable/cli/pip/) |
| winget | Progress spinner/bar, styled by `visual.progressBar`. Every style except `disabled` also sends VT progress (OSC 9;4). `--no-progress` turns it off for one command. For the experimental `interactivePackageSelection` feature, the docs say "`--disable-interactivity` and redirected input or output still prevent prompting". An older issue reports the progress bar corrupting redirected output. | (default) | VT progress (ConEmu-style OSC) and spinner characters | [winget Settings.md](https://github.com/microsoft/winget-cli/blob/master/doc/Settings.md), [winget-cli #2582](https://github.com/microsoft/winget-cli/issues/2582) |
| Python programs | stdout is "block-buffered" when not interactive. stderr is line-buffered. `-u`/`PYTHONUNBUFFERED` makes both unbuffered. Before 3.15, pipes on Windows use "the system locale encoding (i.e. the ANSI codepage)". UTF-8 mode is the default "from Python 3.15" (3.15.0 released 2026-10-09). | `PYTHONUNBUFFERED=1`, `PYTHONUTF8=1` | n/a | [sys](https://docs.python.org/3/library/sys.html), [PEP 686](https://peps.python.org/pep-0686/), [python.org downloads](https://www.python.org/downloads/) |
| .NET console apps | No colour over a pipe on Windows (see 2.1) | none via env on Windows | n/a | [ConsolePal.Windows.cs](https://github.com/dotnet/runtime/blob/release/11.0/src/libraries/System.Console/src/System/ConsolePal.Windows.cs) |

#### 2.3 Progress bars and spinner spam

- `Process.OutputDataReceived` fires on "a line that's terminated with a newline
  (carriage return (CR), line feed (LF), or CR+LF)"
  ([docs](https://learn.microsoft.com/en-us/dotnet/api/system.diagnostics.process.outputdatareceived)).
  Every `\r` redraw of a forced progress bar therefore arrives as a separate "line". A
  trailing prompt with no newline arrives only when the stream ends.
- Most tools above turn progress off on pipes, so the default problem is *missing*
  progress, not spam.
- The spam appears only when progress is forced (`--progress`, `--tl:on`,
  `--progress-bar on`) or when a tool does not check (older winget, per #2582).

### 3. Git hooks that avoid terminal-bound programs

All from the [git(1) environment variables](https://git-scm.com/docs/git) (docs at
2.56.0) unless noted.

| Hook | Documented behaviour | Use |
| --- | --- | --- |
| `GIT_PAGER` / `core.pager` / `-P` | "If it is set to an empty string or to the value "cat", Git will not launch a pager." Git also skips the pager when stdout is not a TTY ([pager.c](https://github.com/git/git/blob/master/pager.c)). | Set `GIT_PAGER=cat` anyway, as VS Code does ([git.ts](https://github.com/microsoft/vscode/blob/main/extensions/git/src/git.ts)). |
| `GIT_EDITOR` / `core.editor` | "overrides `$EDITOR` and `$VISUAL`". Used "when, on interactive mode, an editor is to be launched". Git runs the command with the file path and waits for it to exit. | Point it at a small helper exe that asks the app (over IPC) to open the file in an in-app editor and blocks until the user closes it. This is the `code --wait` pattern; VS Code's own git extension sets `GIT_EDITOR` to a `git-editor.sh` that calls back into VS Code ([gitEditor.ts](https://github.com/microsoft/vscode/blob/main/extensions/git/src/gitEditor.ts)). |
| `GIT_SEQUENCE_EDITOR` / `sequence.editor` | "overrides the configured Git editor when editing the todo list of an interactive rebase" | Same helper, possibly with a rebase-todo UI. |
| `GIT_TERMINAL_PROMPT` | "If … set to false, git will not prompt on the terminal (e.g., when asking for HTTP authentication)." Git dies with `could not read <prompt>terminal prompts disabled` ([prompt.c](https://github.com/git/git/blob/master/prompt.c)). | Always set `0`. This turns a hidden-console hang into a fast error. |
| `GIT_ASKPASS` / `core.askPass` / `SSH_ASKPASS` | Called "with a suitable prompt as command-line argument", reading the answer "from its STDOUT". Precedence: GIT_ASKPASS, then core.askPass, then SSH_ASKPASS, then terminal ([gitcredentials](https://git-scm.com/docs/gitcredentials)). | A helper exe that shows an in-app prompt over IPC and prints the answer. VS Code does exactly this ([askpass.ts](https://github.com/microsoft/vscode/blob/main/extensions/git/src/askpass.ts)). |
| `SSH_ASKPASS_REQUIRE=force` | Askpass "used for all passphrase input regardless of whether DISPLAY is set" ([ssh(1)](https://man.openbsd.org/ssh.1)) | Needed for ssh-based remotes. VS Code sets it to `force`. |
| `credential.helper` (GCM) | Helpers are tried first. A helper can return `quit` to stop prompting ([gitcredentials](https://git-scm.com/docs/gitcredentials)). | GCM shows GUI dialogs (see below). |
| `GIT_FLUSH` | When unset, git picks buffered or record flushing "based on whether stdout appears to be redirected" | Set `1` if live streaming of `git log` and similar matters. |
| `GIT_PROGRESS_DELAY` | Seconds before optional progress appears (default 1) | Optional |

**Git Credential Manager**
([environment.md](https://github.com/git-ecosystem/git-credential-manager/blob/main/docs/environment.md)):

- **`GCM_MODAL_PARENTHWND`** gives the "parent window handle (`HWND`) for modal dialogs on
  Windows".
  - When it is unset, "GCM tries to parent authentication dialogs to the console's
    visible root-owner window. Hidden or invalid windows are ignored." With our hidden
    console there is no such window.
  - The docs say it is "intended for use by application developers who are calling Git
    and/or GCM from their application", and give a C# example.
  - So the app should pass its own top-level `HWND`.
- **`GCM_INTERACTIVE=0`** makes GCM fail instead of "hang indefinitely waiting for a
  non-existent user".
- **`GCM_GUI_PROMPT=0`** switches to "an equivalent terminal/ text-based prompt" if one
  exists. We do **not** want that, because the text prompt would need a console.

Whether Git for Windows installs GCM as the default `credential.helper`, and what it puts
in `core.editor`, depends on installer choices. This was not verified this session.

### 4. Precedent: GUI hosts that ran console programs without a terminal

#### 4.1 Windows PowerShell ISE

- **What it did.** ISE ran native commands with redirected output. Non-interactive tools
  worked ("`ping`", "`cmd /c dir /s`"), and piping input worked (`"show mode" | netsh`).
  A command "that requires user intervention might not work the way it works from the
  Windows PowerShell console" ([ISE object model](https://learn.microsoft.com/en-us/powershell/scripting/windows-powershell/ise/object-model/other-useful-scripting-objects?view=powershell-7.4)).
  With `cmd /k`, "the ISE will be stuck" until the user clicks Stop / Ctrl-Break
  ([PowerShell team blog, 2009-02-04](https://devblogs.microsoft.com/powershell/console-application-non-support-in-the-ise/)).
- **The block list.** `$psUnsupportedConsoleApplications` held commands the ISE refused to
  run ("Interactive console applications are not supported"). Users could `.Add()`
  entries ([blog](https://devblogs.microsoft.com/powershell/console-application-non-support-in-the-ise/);
  [ISE object model](https://learn.microsoft.com/en-us/powershell/scripting/windows-powershell/ise/object-model/other-useful-scripting-objects?view=powershell-7.4)).
  - Microsoft's limitations page says: "You cannot run interactive sessions in the ISE,
    so for example, you cannot run netsh or diskpart interactively". It calls the
    variable "a partial list"
    ([PowerShell ISE Limitations](https://learn.microsoft.com/en-us/previous-versions/windows/desktop/legacy/mt708811(v=vs.85))).
  - The blog names `cmd` and `netsh` as blocked and `ftp` as *not* on the list.
  - **The full default contents could not be verified from any primary source.**
- **Workaround it recommended.** `start ftp.exe` (Start-Process) "will launch it into a new
  window, and not block the ISE". It also suggested wrapping such tools in profile
  functions that call `start-process`, or opening a real PowerShell console (Ctrl+Shift+P).
- **stderr handling.** ISE routed native stderr into PowerShell's error stream. Git's
  normal progress and info lines (which git writes to stderr) showed up as red
  `NativeCommandError` text. This is widely reported but only in community sources
  ([Stack Overflow mirror](https://kiwix.lema.org/stackoverflow.com_en_all_2023-11/a/20950421)).
  Lesson: **stderr is not "errors"**. Many tools write progress and info there.
- **Status.** "No longer in active feature development … no support for the ISE in
  PowerShell v6 and beyond"
  ([Introducing the ISE](https://learn.microsoft.com/en-us/powershell/scripting/windows-powershell/ise/introducing-the-windows-powershell-ise)).
  ISE was never fixed for console apps. It was replaced by a terminal-based host (VS Code
  plus the PowerShell extension).

#### 4.2 VS Code debug console, Output panel and tasks

- **C# debugger `console` setting:**
  - `internalConsole` (the default) routes "the target process's console input (stdin)
    and output (stdout/stderr) … through the VS Code Debug Console". Text typed in the
    Debug Console input box comes back from `Console.ReadLine`.
  - The docs say it "should NOT be used" when the program needs full console control,
    such as `Console.ReadKey`.
  - The alternatives are `integratedTerminal` or `externalTerminal` ("its own external
    terminal") ([C# debugger settings](https://code.visualstudio.com/docs/csharp/debugger-settings)).
  - This is a precise precedent: **line input over a pipe works; key-level console
    input does not; the fallback is an external console.**
- **Tasks.** Legacy tasks (`"version": "0.1.0"`) showed task output in the Output
  window (`showOutput`). Tasks 2.0.0 run in the integrated terminal (`presentation`
  settings) ([legacy appendix mirror](https://vscode-docs-arc.readthedocs.io/en/latest/editor/tasks-v1-appendix/),
  [current tasks appendix](https://code.visualstudio.com/docs/reference/tasks-appendix)).
  The *reason* for the change could not be confirmed from release notes this session.
- **Output panel.** VS Code's Output panel is a write-only log view for extensions. No
  source was found describing it as a host for interactive programs. **Could not verify**
  anything further.

#### 4.3 Visual Studio Package Manager Console

- The PMC is a PowerShell host inside Visual Studio. dotnet CLI and NuGet CLI commands can
  be run in it ([NuGet docs](https://learn.microsoft.com/nuget/consume-packages/install-use-packages-powershell)).
- Its handling of interactive native programs is **not documented by Microsoft**.
  Community answers say it "isn't a real command line" and gives programs no way to read
  input. The suggested fix is non-interactive flags (for example `libman init -y`)
  ([Stack Overflow mirror](https://kiwix.lema.org/stackoverflow.com_en_all_2023-11/questions/71317438/the-libman-package-manager-freezes-in-initialization)).
- Older reports describe `git push` hanging in the PMC
  ([Stack Overflow mirror](https://kiwix.lema.org/stackoverflow.com_en_all_2023-11/questions/12862891/using-git-from-package-manager-console-in-visual-studio)).
  This is consistent with the git CONIN$ prompt analysis above, but unverified.

### 5. Stdin, prompts and cancellation

#### 5.1 Line prompts over a pipe

- Programs that read stdin with ordinary reads (`ReadFile`, C `fgets`, .NET
  `Console.ReadLine`, Node `readline`, Python `input()`) work over a pipe. The host writes
  a line plus newline to the child's stdin. VS Code's `internalConsole` relies on exactly
  this for `Console.ReadLine`.
- **What breaks:**
  - **No echo control.** Password prompts that disable echo need `SetConsoleMode` and a
    console. Over a pipe they either fail or read in the clear. The host should offer a
    masked input box when it suspects a password prompt.
  - **Prompts without newline.** `OutputDataReceived` holds the text until a newline
    ([docs](https://learn.microsoft.com/en-us/dotnet/api/system.diagnostics.process.outputdatareceived)).
    Raw chunked reads are required.
  - **Buffered child stdout.** C runtime and Python stdout are block-buffered when not
    interactive ([Python sys](https://docs.python.org/3/library/sys.html)). The prompt
    may sit in the child's buffer while it waits for input. `PYTHONUNBUFFERED=1` fixes
    Python. Native programs have no general switch.
  - **Tools that switch to non-interactive defaults when stdin is not a TTY.**
    `npx`/`npm exec` assumes `--yes`
    ([npm exec](https://docs.npmjs.com/cli/v11/commands/npm-exec)). The check is on
    **stdin only**: libnpmexec's `noTTY()` is `!process.stdin.isTTY`
    ([no-tty.js](https://github.com/npm/cli/blob/latest/workspaces/libnpmexec/lib/no-tty.js)).
    So the "assumes `--yes`" result holds when the app gives the child a pipe (or no
    handle) for stdin. Whether a child that inherits a console stdin handle would prompt
    invisibly instead was not tested. winget documents that redirected input or output prevents prompting for its
    experimental `interactivePackageSelection` prompts
    ([winget Settings.md](https://github.com/microsoft/winget-cli/blob/master/doc/Settings.md)).
    Behaviour may be *safer* or *less safe* than in a terminal.
  - **Not verified this session:** `npm init` (uses a readline-based prompt module) and
    `dotnet new` interactive behaviour over a pipe.
- **Encoding.**
  - .NET's default `StandardOutputEncoding` is derived from `GetConsoleOutputCP()` of
    the **parent**
    ([Process.Windows.cs](https://github.com/dotnet/runtime/blob/release/11.0/src/libraries/System.Diagnostics.Process/src/System/Diagnostics/Process.Windows.cs)).
    A GUI parent has no console, so this default is not meaningful. Set encodings
    explicitly.
  - Children differ: git writes UTF-8. Python before 3.15 writes the ANSI code page to
    pipes. Inference: a .NET or cmd child under `CREATE_NO_WINDOW` uses its hidden
    console's code page (OEM by default). Not tested.

#### 5.2 Ctrl+C and cancellation without a shared console

- `GenerateConsoleCtrlEvent`:
  - It "sends a specified signal to a console process group that shares the console
    associated with the calling process".
  - CTRL_C "cannot be limited to a specific process group". With a nonzero group id it
    succeeds but "the CTRL+C signal will not be received".
  - "CTRL+BREAK signals always cause the handler functions to be called"
    ([GenerateConsoleCtrlEvent](https://learn.microsoft.com/en-us/windows/console/generateconsolectrlevent)).
- `CREATE_NEW_PROCESS_GROUP`: "CTRL+C signals will be disabled for all processes within the
  new process group"
  ([flags](https://learn.microsoft.com/en-us/windows/win32/procthread/process-creation-flags)).
  `ProcessStartInfo.CreateNewProcessGroup` (in .NET 10 and 11) says the same ("An implicit
  call to `SetConsoleCtrlHandler(NULL,TRUE)` … the new process has Ctrl+C disabled")
  ([API page](https://learn.microsoft.com/en-us/dotnet/api/system.diagnostics.processstartinfo.createnewprocessgroup),
  [ProcessStartInfo.Windows.cs](https://github.com/dotnet/runtime/blob/release/11.0/src/libraries/System.Diagnostics.Process/src/System/Diagnostics/ProcessStartInfo.Windows.cs)).
- **A GUI app cannot signal a child directly.** It has no console to share.
  - `AttachConsole(pid)` lets a process attach to the child's console, but "a process can
    be attached to at most one console"
    ([AttachConsole](https://learn.microsoft.com/en-us/windows/console/attachconsole)).
  - The common recipe is a **separate tiny helper process** that does
    `AttachConsole(childPid)`, `SetConsoleCtrlHandler(NULL, TRUE)`,
    `GenerateConsoleCtrlEvent(...)`, then exits. This avoids disturbing the host's own
    console state
    ([ctrlc-wrapper rationale](https://npmjs.com/package/ctrlc-wrapper);
    [Python issue 23948](https://bugs.python.org/issue23948)).
  - These are community sources; **unverified** here.
  - The recipe only works if the child *has* a console (`CreateNoWindow`, not
    `StartDetached`).
  - **Two variants (inference, untested):**
    - **Group 0, no `CreateNewProcessGroup`.** Spec #7335 says each `CREATE_NO_WINDOW`
      child gets its own console host. If so, that console holds only this command's
      tree (plus the helper while attached). `GenerateConsoleCtrlEvent(CTRL_C_EVENT, 0)`
      then signals "all processes that share the console of the calling process", which
      is exactly that tree. Programs keep their normal Ctrl+C handling.
    - **`CreateNewProcessGroup` + CTRL_BREAK.** This targets a group but loses CTRL_C,
      which the new group has disabled. Programs that only handle Ctrl+C (SIGINT) may
      treat Ctrl+Break differently.
- **.NET 11 offers no Windows Ctrl+C API.** `SafeProcessHandle.Signal` supports only
  `SIGKILL` on Windows, mapped to `TerminateProcess`. Other signals throw
  `PlatformNotSupportedException`
  ([SafeProcessHandle.Windows.cs](https://github.com/dotnet/runtime/blob/release/11.0/src/libraries/System.Diagnostics.Process/src/Microsoft/Win32/SafeHandles/SafeProcessHandle.Windows.cs)).
- **Cheaper soft stop.** Closing the child's stdin makes line-reading programs see EOF and
  usually exit. This is standard pipe semantics, not a Windows-specific source.

#### 5.3 Process-tree cleanup

- **`Process.Kill(entireProcessTree: true)`** enumerates descendants. "Processes where
  the call lacks permissions to view details are silently skipped".
  `WaitForExit`/`HasExited` "do not reflect the status of descendant processes"
  ([Process.Kill](https://learn.microsoft.com/en-us/dotnet/api/system.diagnostics.process.kill)).
  It is best effort and racy against processes that are spawning children.
- **Job objects** are the OS-level answer.
  - Since Windows 8, jobs nest. A child process is "associated with every job in the job
    chain of its parent". Terminating a job terminates its processes and all child jobs
    ([Nested Jobs](https://learn.microsoft.com/en-us/windows/win32/procthread/nested-jobs)).
  - With `JOB_OBJECT_LIMIT_BREAKAWAY_OK`, a child created with
    `CREATE_BREAKAWAY_FROM_JOB` can leave the job
    ([flags](https://learn.microsoft.com/en-us/windows/win32/procthread/process-creation-flags)).
- **.NET 11 `KillOnParentExit`:**
  - It creates a job with `JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE | JOB_OBJECT_LIMIT_BREAKAWAY_OK`.
  - It keeps it in a **single static** `s_killOnParentExitJob` shared by every process
    started that way. Correction (fact-check 2026-12-03): the same file also keeps a
    `s_killOnParentExitJobs` list. If a start fails with `ERROR_ACCESS_DENIED` (the app
    process "may have joined another job"), it retries up to 3 times with a fresh shared job
    and keeps old jobs open while they still hold processes. It is still one shared job at a
    time, not one per process
    ([SafeProcessHandle.Windows.cs](https://github.com/dotnet/runtime/blob/release/11.0/src/libraries/System.Diagnostics.Process/src/Microsoft/Win32/SafeHandles/SafeProcessHandle.Windows.cs)).
  - It cannot be combined with `UseShellExecute`.
  - Platform status: the GA "what's new" page lists it as "Windows only". The release
    source carries `[SupportedOSPlatform]` for Windows, Linux and Android. The blog says
    Linux arrived in Preview 5
    ([blog](https://devblogs.microsoft.com/dotnet/process-api-improvements-in-dotnet-11/)).
  - It is good for "nothing outlives the app". It is **not** a per-command cancel handle.
    Per-command cancel needs our own job per command (P/Invoke
    `CreateJobObject`/`AssignProcessToJobObject`/`TerminateJobObject`), nested under it.
  - Race: a process must be in the job before it spawns children. .NET 11 adds
    `StartSuspended` plus `SafeProcessHandle.Resume()` on Windows, which allows "create
    suspended, assign to job, resume"
    ([what's new](https://learn.microsoft.com/en-us/dotnet/core/whats-new/dotnet-11/libraries)).

### 6. Fallback: run the program in a real console window

- **How.**
  1. Start the process with `UseShellExecute=false`, no redirection and
     `CreateNoWindow=false`.
  2. The GUI parent has no console, so the child gets a new console window
     ([Creation of a Console](https://learn.microsoft.com/en-us/windows/console/creation-of-a-console)).
  3. `Process.WaitForExit()`/`ExitCode` (or .NET 11 `Process.Run`/`ProcessExitStatus`)
     return the child's exit code.
  4. `KillOnParentExit` and a per-command job still apply.
  - `CREATE_NEW_CONSOLE` gives the same result explicitly.
  - `STARTUPINFO` can set the new console's title, size and position
    ([Creation of a Console](https://learn.microsoft.com/en-us/windows/console/creation-of-a-console)).
- **Which window appears.** Since Windows 11 22H2 with Windows Terminal 1.15+, the default
  terminal setting ("Let Windows decide") opens command-line apps in Windows Terminal
  ([Windows Command Line blog, Oct 2022](https://devblogs.microsoft.com/commandline/windows-terminal-is-now-the-default-in-windows-11/)).
  - The default-terminal design spec says the inbox `conhost.exe` hands the console
    *session* to the delegated terminal. Conhost then "sits in a state waiting for the
    child/delegated process handle to exit" and keeps relaying signals
    ([spec #492](https://github.com/microsoft/terminal/blob/main/doc/specs/%23492%20-%20Default%20Terminal/spec.md)).
  - The client application is still the process our `CreateProcess` created. Inference:
    exit codes and job membership are unaffected by which terminal draws the window.
- **Avoid `wt.exe` as the launcher.** Microsoft documents `wt` as a way to "open a new
  instance" of Windows Terminal
  ([command-line arguments](https://learn.microsoft.com/windows/terminal/command-line-arguments)).
  It is therefore unlikely to return the launched program's exit code. **Unverified.**
  - To pick a specific terminal anyway, the robust pattern is still "start the program
    directly; let the OS choose the host".
- **Wrappers that pause.** To keep the window open after exit, start a wrapper like
  `cmd /c "prog args & pause"` and read cmd's exit code. Or use a small helper exe that
  runs the program, prints the exit code, waits for a key and returns the same code. The
  helper avoids cmd quoting rules.
- **Precedent.** ISE (`start ftp.exe`), VS Code (`externalTerminal`), and Sudo for Windows
  (whose *default* mode is "In a new window") all fall back to a separate console window.

## Options compared

### A. How to launch a captured (in-app) external command

| Option | Console the child sees | Child opens `CONIN$` (git prompt, some password readers) | Console grandchildren | Ctrl+BREAK possible | Notes |
| --- | --- | --- | --- | --- | --- |
| Pipes + `CreateNoWindow=true` | Invisible console session (own conhost) | Succeeds; **waits invisibly → hang** (inference) | Inherit the invisible console; no window pops | Yes, via the attach helper (CTRL_C to group 0, or CTRL_BREAK with `CreateNewProcessGroup`) | Standard choice. Must neutralise CONIN$ users with env hooks (GIT_TERMINAL_PROMPT=0, askpass). One conhost per command. |
| Pipes + `StartDetached=true` (`DETACHED_PROCESS`) | None | **Fails fast** (inference) | May each get a **visible** new console window (inference) | No (no console to attach to) | Cleaner failure, worse side-effects. .NET 11 maps it directly. |
| Pipes + neither flag | New **visible** console window | Prompt appears in that stray window | Share that window | Yes | Confusing UX; output split between pipe and window. |
| No pipes, new console window (fallback) | Real visible console (default terminal) | Works normally | Share it | User presses Ctrl+C in that window | Full compatibility; output not captured in-app; exit code still available. |

### B. Colour handling for captured output

| Option | What reaches the app | Cost | Risk |
| --- | --- | --- | --- |
| Don't force (set `NO_COLOR=1` or nothing) | Plain text (most tools auto-disable colour on pipes) | None | Loses colour; some tools still emit VT (winget progress). |
| Force colour (`FORCE_COLOR=1`, `--color=always`, `-c color.ui=always`) and parse **SGR only** | Text plus `ESC[…m` sequences | A small SGR-to-style-runs parser; drop all other escapes | Tools may also emit cursor/erase sequences when forced (MSBuild `--tl:on`, progress bars); these must be stripped, not interpreted. |
| Strip all escapes | Plain text | A regex/stripper | Loses colour, robust. |

### C. Cancellation

| Option | Graceful? | Coverage | Requirements |
| --- | --- | --- | --- |
| Close child stdin | Often (EOF) | Only programs blocked on stdin | none |
| CTRL_C to group 0 via attach-helper | Yes (normal Ctrl+C semantics) | Every process on the child's own console, i.e. that command's tree (inference from spec #7335) | Child has a console (`CreateNoWindow`), **no** `CreateNewProcessGroup`, helper exe; unverified |
| CTRL_BREAK to a group via attach-helper | Yes for programs with handlers (default handler exits) | That process group on the child's console | Child has a console (`CreateNoWindow`), `CreateNewProcessGroup` (which disables CTRL_C), helper exe; unverified |
| `Process.Kill(true)` | No | Best-effort tree walk; skips unreadable processes | none |
| Per-command job + `TerminateJobObject` | No | Whole tree incl. late children (unless they break away) | P/Invoke; assign before resume (`StartSuspended`) |
| `KillOnParentExit` | No | All children when app exits | .NET 11; shared job; not per-command |

## Implications for the design

These describe what the evidence supports for "commands are C#, external programs still
work, no terminal emulation". They are not decisions.

1. **Use two explicit launch modes: "captured" and "console window".**
   - **Captured** (default): pipes + `CreateNoWindow`, an app-owned environment block
     (below), `KillOnParentExit`, and a per-command job.
   - **Console window**: no pipes; the child gets a real console shown by the user's
     default terminal. The app still waits on the process handle and records the exit code
     in the command's result.
   - This is the ISE/VS Code pattern, done on purpose rather than as an afterthought.
2. **Keep a routing list like `$psUnsupportedConsoleApplications`, but route instead of
   refusing.**
   - Known console-bound programs go straight to the console-window mode: editors, pagers,
     `ssh` without a command, `diskpart`, `netsh` with no args, REPLs that need line
     editing, and `sudo` until tested.
   - Make it user-editable, and offer "re-run in console window" on any captured command.
   - ISE's lesson is that a fixed list is always "partial".
3. **Inject environment variables for every captured child.** This replaces terminal
   emulation for the common tools:
   - **git:** `GIT_PAGER=cat`, `GIT_TERMINAL_PROMPT=0`, `GIT_ASKPASS=<askpass helper>`,
     `GIT_EDITOR` and `GIT_SEQUENCE_EDITOR=<wait-editor helper>`.
   - **ssh:** `SSH_ASKPASS=<askpass helper>` and `SSH_ASKPASS_REQUIRE=force`.
   - **Git Credential Manager:** `GCM_MODAL_PARENTHWND=<app HWND>`.
   - **Python:** `PYTHONUNBUFFERED=1`, plus `PYTHONUTF8=1` for Python < 3.15.
   - **Colour:** a colour policy per option table B.
   - VS Code ships the same set for git today. Each variable is documented. None needs a
     console.
4. **Ship two or three tiny helper executables** (C#, NativeAOT is fine):
   - **askpass:** prints the user's answer to stdout.
   - **wait-editor:** blocks until the in-app editor tab closes, then exits 0, or non-zero
     to abort.
   - optionally **ctrl-signal:** attaches to the child's console and sends CTRL_C (group
     0) or CTRL_BREAK.
   - They talk to the running app over a named pipe whose name is passed in an
     environment variable. This is the only "integration" external tools need.
   - These helpers are console-subsystem programs started by git or ssh, so they inherit
     the child's (invisible) console. They must not need it.
5. **Read raw output, not lines.**
   - Use async chunked reads on stdout and stderr with explicit encodings.
   - Render partial lines immediately, so prompts without a newline are visible.
   - Handle `\r` with minimal text semantics: overwrite the current line in the output
     block. Optionally handle `\b`. This is a text-normalisation rule, not a VT
     emulator. Without it, forced progress bars become hundreds of lines.
   - Keep stdout and stderr as tagged streams. Do **not** style stderr as an error (ISE's
     git-in-red lesson). Exit code is the error signal.
6. **Treat stdin as an optional input line attached to the running command block.**
   - Writing a line plus newline to the child covers y/n prompts and line prompts (VS
     Code `internalConsole` precedent).
   - Provide a masked-input variant and an "EOF / close input" action.
   - Optional heuristic: if the child has been silent for N seconds and the last chunk did
     not end in a newline, show "waiting for input?". This is a guess, not a signal.
7. **Cancellation ladder.**
   1. Close stdin.
   2. Optionally send a control event via the helper, which requires `CreateNoWindow`.
      Prefer CTRL_C to group 0 if the prototype confirms one console per child. Otherwise
      use `CreateNewProcessGroup` + CTRL_BREAK.
   3. After a short timeout, `TerminateJobObject` on the per-command job.
   - Start children suspended, assign them to the job, then resume (`StartSuspended`),
     so nothing escapes before assignment.
   - Keep `KillOnParentExit` on as a backstop for app crashes.
8. **Set the encoding explicitly per program.**
   - Do not rely on .NET's default encoding (from the parent's console code page, and a
     GUI app has none).
   - Start from UTF-8 and allow per-program overrides (OEM/ANSI for legacy tools).
9. **Turn off fancy output by default.**
   - Use `--tl:auto` (the default already picks the plain logger on pipes),
     `--no-progress` for winget, and npm progress (already off on pipes).
   - Forced modes emit cursor-control sequences that need a VT emulator, which the design
     excludes.
   - Structured alternatives (`dotnet build -bl`, `git --porcelain`, `winget … --output
     json` where available) fit "commands return structured results" better than scraped
     text. Not researched here.

## Uncertainties

- **Nothing was run on Windows.** These need a prototype on Windows 11 24H2+:
  1. Under `CreateNoWindow`, does `git clone https://…` with no helper and no askpass
     hang on CONIN$ (expected), and does `GIT_TERMINAL_PROMPT=0` turn that into a fast
     failure?
  2. Under `StartDetached`, does the same fail fast? Do console grandchildren (for example
     `cmd /c` launching another exe) pop visible windows?
  3. Does Win32-OpenSSH (the version shipped with current Windows) honour
     `SSH_ASKPASS_REQUIRE=force` without a console?
  4. Sudo for Windows from a captured child: which mode works, and does `normal` or
     `disableInput` fail or hang without a visible console?
  5. Does the attach-helper recipe stop `dotnet run`, `npm run dev` and `python`
     children? Test both variants: CTRL_C to group 0 with `CreateNoWindow` only (does
     each child really get its own console, so only that tree is hit?), and CTRL_BREAK
     with `CreateNewProcessGroup`.
  6. Console-window fallback with default terminal set to Windows Terminal: are the
     exit code and job membership preserved, as the spec implies?
  7. Encodings: what bytes do `cmd /c dir`, a .NET console app and Python 3.15 write for
     non-ASCII file names under `CreateNoWindow`?
  8. winget's current output when redirected: are VT progress (OSC 9;4) and spinner
     characters still emitted without `--no-progress`?
  9. `npm init`, `dotnet new` (any interactive templates) and pip `--progress-bar auto`
     over pipes.
- **The `$psUnsupportedConsoleApplications` default contents** could not be found in any
  primary source. Only `cmd` and `netsh` are confirmed blocked (2009 blog).
- **Package Manager Console and the VS Code Output panel.** Their behaviour with
  interactive native programs is not documented by Microsoft. The claims here rest on
  community answers.
- **`KillOnParentExit` platform list** differs between the GA "what's new" page ("Windows
  only") and the release source attributes (Windows, Linux, Android). Windows support is
  consistent across all sources.
- **Which tools honour `CLICOLOR_FORCE` or `TERM`** was not checked tool by tool.
- **Git for Windows installer defaults** (whether GCM is the default helper, the
  `core.editor` value, whether the `git.exe` wrapper sets `TERM`) were not verified.
- **`wt.exe` not returning the program's exit code** is inferred from the documented
  "open a new instance" behaviour. It was not tested.
- **The Windows Terminal default-terminal announcement** (22H2, WT 1.15) was checked only
  through search-result summaries, not a full read of the post.

## Fact-check notes

Checked 2026-12-03 by a second pass that tried to refute the key claims against primary
sources. Windows runtime behaviour was **not** tested; this pass ran in a Linux sandbox and
read documentation and source only.

| Claim | Verdict | Primary source |
| --- | --- | --- |
| `CREATE_NO_WINDOW` spawns a console host like `CREATE_NEW_CONSOLE`, but with an invisible window. `DETACHED_PROCESS` spawns none. | Confirmed (verbatim: "new console host **is** spawned", "the first connection packet specifies that the window should" be invisible) | [spec #7335](https://github.com/microsoft/terminal/blob/main/doc/specs/%237335%20-%20Console%20Allocation%20Policy.md) |
| git's prompt opens `CONIN$`/`CONOUT$`; askpass order `GIT_ASKPASS` → `core.askPass` → `SSH_ASKPASS`; `GIT_TERMINAL_PROMPT=0` dies | Confirmed for upstream git, with corrections: (1) the **Git for Windows fork tries a `bash` `/dev/tty` prompt first** and falls back to `CONIN$` only if that fails; (2) Git for Windows spawns children with `DETACHED_PROCESS` when it has no console and lets them inherit a console when it has one (`compat/mingw.c`); (3) the exact message is `could not read <prompt>terminal prompts disabled`; (4) askpass is consulted only when the caller passes `PROMPT_ASKPASS`. Hang/fail-fast remains an untested inference. | [git prompt.c](https://github.com/git/git/blob/master/prompt.c), [git environment.c](https://github.com/git/git/blob/master/environment.c), [git-for-windows terminal.c and mingw.c @83482f6](https://github.com/git-for-windows/git/blob/83482f6816194cd897e71ccb8e4885f7e8b2ea2c/compat/terminal.c) |
| `ReadConsole` fails on redirected handles; `WriteConsole` fails when redirected to a file; use `ReadFile`/`WriteFile` | Confirmed verbatim | [ReadConsole](https://learn.microsoft.com/en-us/windows/console/readconsole), [WriteConsole](https://learn.microsoft.com/en-us/windows/console/writeconsole) |
| VS Code's git extension sets `GIT_PAGER=cat`, `GIT_EDITOR` script, `GIT_ASKPASS`, `SSH_ASKPASS`, `SSH_ASKPASS_REQUIRE=force` | Confirmed (`git.ts`, `gitEditor.ts`, `askpass.ts`). Note: `askpassManager.ts` names the scripts `askpass.sh`, `ssh-askpass.sh` and `git-editor.sh`; how git runs a `.sh` on Windows (presumably through its own shell) was not verified. | [askpass.ts](https://github.com/microsoft/vscode/blob/main/extensions/git/src/askpass.ts), [git.ts](https://github.com/microsoft/vscode/blob/main/extensions/git/src/git.ts), [gitEditor.ts](https://github.com/microsoft/vscode/blob/main/extensions/git/src/gitEditor.ts) |
| `GCM_MODAL_PARENTHWND` parents GCM dialogs; when unset GCM uses "the console's visible root-owner window. Hidden or invalid windows are ignored." | Confirmed verbatim; the docs say it is "intended for use by application developers who are calling Git and/or GCM" | [GCM environment.md](https://github.com/git-ecosystem/git-credential-manager/blob/main/docs/environment.md) |
| `GenerateConsoleCtrlEvent` only reaches processes sharing the caller's console; `CTRL_C_EVENT` "cannot be limited to a specific process group"; `CREATE_NEW_PROCESS_GROUP` disables CTRL+C | Confirmed verbatim. Extra detail: `CREATE_NEW_PROCESS_GROUP` "is ignored if specified with `CREATE_NEW_CONSOLE`". | [GenerateConsoleCtrlEvent](https://learn.microsoft.com/en-us/windows/console/generateconsolectrlevent), [process creation flags](https://learn.microsoft.com/en-us/windows/win32/procthread/process-creation-flags) |
| .NET 11 `KillOnParentExit`: `KILL_ON_JOB_CLOSE \| BREAKAWAY_OK`, one static shared job | **Corrected (minor).** Flags confirmed. The job is shared, but a list of jobs is kept and a fresh shared job replaces the current one after an access-denied start (up to 3 attempts). Conclusion "not a per-command cancel handle" stands. | [SafeProcessHandle.Windows.cs (release/11.0)](https://github.com/dotnet/runtime/blob/release/11.0/src/libraries/System.Diagnostics.Process/src/Microsoft/Win32/SafeHandles/SafeProcessHandle.Windows.cs) |
| .NET Windows console colour setters do nothing without a console buffer; `FORCE_COLOR`/`NO_COLOR` only drive `EmitAnsiColorCodes` | Confirmed: `ConsolePal.Windows.cs` has no `EmitAnsiColorCodes` reference; colour setters return early when `GetConsoleScreenBufferInfo` fails on stdout, stderr and stdin. (A .NET program can still write its own ANSI codes.) | [ConsolePal.Windows.cs](https://github.com/dotnet/runtime/blob/release/11.0/src/libraries/System.Console/src/System/ConsolePal.Windows.cs), [ConsoleUtils.cs](https://github.com/dotnet/runtime/blob/release/11.0/src/libraries/Common/src/System/Console/ConsoleUtils.cs) |
| `dotnet build --tl:auto` uses the terminal logger only if stdout is not redirected; npm progress needs both stdout and stderr TTYs; colour only on TTYs; npx assumes `--yes` without a stdin TTY | Confirmed. npx's check is `!process.stdin.isTTY` (stdin only), now stated in 5.1. | [dotnet build](https://learn.microsoft.com/en-us/dotnet/core/tools/dotnet-build), [npm config](https://docs.npmjs.com/cli/v11/using-npm/config), [npm exec](https://docs.npmjs.com/cli/v11/commands/npm-exec), [libnpmexec](https://github.com/npm/cli/blob/latest/workspaces/libnpmexec/lib/index.js) |
| PowerShell ISE: netsh/diskpart named, list called "partial", blog recommends `start ftp.exe` | Confirmed, but the two facts come from different pages: "partial list" and netsh/diskpart are on the Limitations page; the 2009 blog names `cmd` and `netsh` as blocked and gives `start ftp.exe`. **Corrected:** the quote "can hang the ISE" appears in neither source and was replaced with the ISE object-model wording. | [ISE Limitations](https://learn.microsoft.com/en-us/previous-versions/windows/desktop/legacy/mt708811(v=vs.85)), [PowerShell blog 2009-02-04](https://devblogs.microsoft.com/powershell/console-application-non-support-in-the-ise/), [ISE object model](https://learn.microsoft.com/en-us/powershell/scripting/windows-powershell/ise/object-model/other-useful-scripting-objects?view=powershell-7.4) |

Not re-checked in this pass: OpenSSH `SSH_ASKPASS_REQUIRE` (ssh(1)), `OutputDataReceived` line
splitting, Sudo for Windows modes, winget prompting, and the TortoiseGit report.
