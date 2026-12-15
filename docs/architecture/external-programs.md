# xTerminal architecture §7: External programs

Part of the [xTerminal architecture](README.md) (index).

## 7. External programs

D-046's order: native wrappers first; programs without a wrapper run captured; programs that need a
real console open in a **separate window**. **None of these is a terminal.** The captured route
reads bytes from pipes and turns them into text lines; the separate-window route hands the program
to Windows' own console host, outside xTerminal (D-044).

### 7.1 Three routes, one decision function

```mermaid
flowchart TB
    A["BoundCommand needs an external tool"] --> W{"Native wrapper command?"}
    W -->|yes| M["Query / changing runs in machine formats<br/>(porcelain v2 -z, MSBuild logger, MTP JSON-RPC, --format json)"]
    W -->|"no: Run program"| P{"Program profile: mode"}
    P -->|"captured (default)"| C["Captured: pipes, hidden per-child console,<br/>text pipeline, stdin line in the block"]
    P -->|separate| K["Separate window: real console shown by the<br/>default terminal application; exit code recorded"]
    C -->|"block action: Run #n InSeparateWindow"| K
```

| Route | Used by | stdout / stderr | stdin | Status |
| --- | --- | --- | --- | --- |
| Machine | Wrappers | Raw bytes to parsers | Closed | Decided (D-046) |
| Captured | `Run <program>`, `Run` (project), unknown programs | Decoded, normalised `TextOutput`, tagged Out/Err | Line box in the block | Decided (D-046) |
| Separate window | Profile `mode: separate`, `InSeparateWindow`, block action, `Open window` (plain console in Here) | Not captured | The real console | Decided (D-046); names and details Accepted (AQ-22, D-067); `Open window` Accepted (D-075) |

### 7.2 Process runner contract

The contract is in `Extensibility`; the OS-neutral layer (output text pipeline, profiles,
environment composition) is in Core; the Windows launcher (`CreateNoWindow`, job objects,
ctrl-signal) is in `Platform.Windows` behind `IProcessLauncher` (2.5, D-060).
Status: Decided (D-046: captured fallback and separate window); contract Accepted (AQ-20, D-067).

```csharp
public sealed record ProcessSpec(
    string Program, IReadOnlyList<string> Arguments,          // ArgumentList, never a joined string
    FolderPath WorkingFolder,
    IReadOnlyDictionary<string, string?>? Environment = null, // on top of base + session overlay + profile
    Encoding? Encoding = null,                                // stdout, stderr and stdin
    bool AllowInput = false, string? Purpose = null);

public interface IProcessRunner
{
    ValueTask<MachineRun> QueryAsync(ProcessSpec spec, CancellationToken ct);       // read-only; runs in Preview too
    IRunningProcess StartCaptured(ProcessSpec spec, CancellationToken ct);         // text pipeline; via Effects when changing
    ValueTask<ProcessExit> RunInSeparateWindowAsync(ProcessSpec spec, CancellationToken ct);
}

public interface IRunningProcess : IAsyncDisposable
{
    IAsyncEnumerable<OutputChunk> Output { get; }      // normalised text events, tagged Stdout/Stderr
    PipeReader RawStandardOutput { get; }              // for wrappers that parse bytes
    ValueTask WriteLineAsync(string line, bool secret = false);   // newline from the profile
    ValueTask CloseInputAsync();
    ValueTask StopAsync(StopLevel level);              // Graceful | Interrupt | Kill; Stop sends Graceful and Interrupt together (7.6, D-082)
    Task<ProcessExit> Exited { get; }                  // exit code, mapped status, duration, lingering processes
}
```

### 7.3 The captured host (Windows)

**Launch.** Status: Accepted (AQ-20, D-067). Spikes S-01, S-02 and S-04 ran in M0; the Arguments,
Job and Encoding rows follow their results (D-083).

| Step | Choice | Why |
| --- | --- | --- |
| Resolve | PATH + PATHEXT from the **session's environment snapshot** (base environment + overlay, below), or an explicit path | Per-session environment overlay |
| Arguments | `ProcessStartInfo.ArgumentList` only. `.cmd`/`.bat` run via `cmd.exe /e:ON /v:OFF /d /c ""script" args"`, with each argument escaped by one documented, tested rule for cmd.exe (the post-"BatBadBut" escaping language runtimes use); only what that rule can't express (newlines) is refused, with an explanation. So `npm install "react@^18"` works. A profile may map a known shim to its real program (`npm` → `node <npm-cli.js>`). `.ps1` runs via `pwsh -NoProfile -File` when present. Accepted (D-083). | PowerShell's argument-passing lesson (prior-art.md §1.6); npm, npx, pnpm, yarn and code are `.cmd` shims. S-02: 18 of 18 test arguments (`^`, `%PATH%`, `&`, `\|`, non-ASCII) round-trip, and real `npm install "is-number@^7"` works |
| Console | Pipes + `CreateNoWindow`: Windows gives each child its own **invisible** console. xTerminal **never reads, renders or parses** it; it exists only because Windows creates one. `StartDetached` is rejected for console tools because console grandchildren may pop windows. | process-hosting.md option A |
| Job | `StartSuspended` → assign to a **per-command job object** → resume. The per-command job does **not** have `KILL_ON_JOB_CLOSE`; it is terminated only by Stop, Stop All, closing the Console or exiting the app. .NET 11's `KillOnParentExit` (itself a shared kill-on-close job, process-hosting.md §5.3) is the single app-level crash backstop, and per-command jobs nest under it. Programs that the program starts with `start`, with or without `/b`, stay in the job, so Stop ends them. **Limit:** the console host of a new window (Windows Terminal and OpenConsole, under the default terminal application) is outside the job. Whether that window closes when its program is killed was not tested; it is an M1 check (S-02; Accepted, D-083). | Stop reaches the whole tree, including programs started with `start`; only a new window's console host is outside it; build servers survive the block that started them; one backstop, not two |
| Completion | A captured command completes when its **root process exits**, followed by a bounded drain of the pipes (default 250 ms, a setting), never on pipe EOF alone. Descendants still running (build servers, `npm run dev` children) are reported ("2 background processes still running: VBCSCompiler") and left alive unless the user presses Stop or the profile says `killLingering`; their later output is dropped. | Grandchildren that inherit the pipe would otherwise keep a block running forever |
| Lifetime | Profile `lifetime`: `attached` (default for console tools), `detached` (GUI-subsystem programs, detected from the PE header, plus entries such as `code`), `separate` (separate window). Detached and separate-window programs are created outside the backstop job (breakaway, with a separate non-killing job so Stop still works). Their block completes at launch ("Started Visual Studio Code, pid 1234") with a Stop action. They outlive xTerminal (AQ-60, D-067). | `Run code .` must not wait for the editor or die with xTerminal by accident |
| Reading | stdout and stderr read **concurrently** (Jupyter's deadlock) as raw chunks, never `OutputDataReceived` (line-based, swallows prompts and `\r`) | process-hosting.md §5.1 |
| Encoding | Explicit, never .NET's default (which comes from the parent's console code page, and a GUI app has none). A profile `encoding` (UTF-8, OEM or ANSI) wins. Without one, stdout and stderr are decoded as UTF-8 when the bytes are valid UTF-8, else with the OEM code page of the child's console; text the OEM code page can't hold is lost before xTerminal sees it. A program that writes the ANSI code page needs a profile `encoding` entry, or the fallback decodes it wrongly (S-04: Python before its profile variable). stdin uses the profile's encoding, else UTF-8 (not measured in M0). The profile's `newline` (default `\r\n`) ends stdin lines. Open for M1: whether the UTF-8/OEM choice is per line or per stream, the stdin default, and a CI check whether setting the child console to code page 65001 makes .NET apps and PowerShell write UTF-8. Accepted (D-083). | process-hosting.md §5.1. S-04: git and Python with `PYTHONUTF8=1` write UTF-8; cmd, .NET console apps, Windows PowerShell and pwsh 7 write OEM bytes (3 of 7 test names survive); Python without `PYTHONUTF8=1` writes ANSI 1252 bytes |
| Environment | Base environment + session overlay + profile `env` + the injected set for this route (7.5) | Below |

**Base environment.** xTerminal is long-lived (single instance, often open all day; tray-resident once the HUD comes,
D-086), so it never
reuses the environment it was launched with. `IEnvironmentSource` (2.5) rebuilds a new session's
base from the registry: machine and user variables, expanded, with PATH joined the way Explorer
joins it. Variables of the launching process are kept only through an explicit allowlist, and a
scrub list in the shipped `programs.json` defaults removes known IDE and host variables (MSBuild
and `DOTNET_` host and SDK-resolver variables set by Visual Studio, Rider or `dotnet run`). On
`WM_SETTINGCHANGE` "Environment" (an installer changed PATH), open Consoles show "Environment
changed outside xTerminal: Refresh"; `Refresh environment` is a session-state command, so the
snapshot rules of 5.3 apply, and it invalidates the PATH program cache used by completion.
Status: Accepted (AQ-20, D-067).

**Paths.** Status: Accepted (AQ-20, D-067).

| Case | Rule |
| --- | --- |
| UNC Here with a cmd-routed program (`.cmd`, `.bat` shims) | cmd.exe refuses a UNC current folder and silently falls back to the Windows folder. xTerminal refuses with an explanation and offers `InSeparateWindow`; it never runs the program in the wrong folder. |
| Here longer than `MAX_PATH` | .NET handles it; a child that isn't long-path aware may not. Spike S-15; fallback: the 8.3 short path if one exists, otherwise refuse with a clear error. |
| Offline share, VPN down, unplugged drive | Nothing touches the file system synchronously on the input path. Session restore validates Here asynchronously with a timeout and falls back to the nearest existing parent or Home, saying so in the first block. The git and .NET status items do the same. |
| Junctions and symbolic links | `IFileQueries` and `IEffects` never traverse reparse points by default; the preview lists them as "link, not followed". |
| git "dubious ownership" (`safe.directory`) | The git wrapper maps the failure to an `ErrorItem` whose suggestion is `Trust repository` (Modifies; it edits the global git config). |
| Watching large or remote trees | Change-feed rules in 6.5. |

**Output text pipeline** (pure functions, unit-tested on recorded bytes):

```mermaid
flowchart LR
    R["Raw chunk reads<br/>(stdout, stderr concurrently)"] --> D["Stateful decoder<br/>(per stream, per encoding)"]
    D --> E["Escape stripper: CSI, OSC, DCS,<br/>APC, PM, SOS, two-byte ESC<br/>removed whole, never interpreted"]
    E --> N["Line normaliser: CRLF/LF end a line;<br/>lone CR = next text replaces the line;<br/>BS deletes one char; TAB kept;<br/>other C0 dropped"]
    N --> S["Line store; partial last line<br/>published immediately"]
    S --> DET["Detectors on completed lines<br/>(D-026: file(l,c), URLs, stack frames)"]
    DET --> V["TextOutput with link spans<br/>(+ Diagnostic items where canonical)"]
```

- The `\r` and `\b` rules are text normalisation: no cursor, no screen, no escape semantics. Forced
  progress bars collapse to one updating line.
- **Colour (N-04):** every escape sequence is stripped, and `NO_COLOR=1` is set. Colour in xTerminal
  comes from structured results and detectors. No SGR rendering is designed (AQ-21).
- stdout and stderr stay tagged but **stderr is not styled as an error** (ISE's git-in-red lesson);
  the exit code is the error signal.
- Conversion between structured items and bytes is always explicit (Nushell's lesson); there is no
  implicit "render a table into stdin".

**stdin and prompts.**

| Case | Behaviour |
| --- | --- |
| Line prompts (`y/N`, "Package name:") | The running block shows an input line; Enter writes the line plus newline. The partial last line is visible, so prompts without a newline show. |
| What is recorded | Nothing typed into a running program's stdin is persisted: the block shows each answer as `‹input›`, and it is never written to history, session restore, logs or AI context. This carries D-038's echo-off rule over to a world where xTerminal can't see echo state. |
| Masking | If the open line matches `password\|passphrase\|token\|PIN\|key` (editable in the profile), the box is masked. Every stdin line also has a "mask this input" toggle, because a pattern misses prompts such as localised ones. |
| "Waiting for input?" | After 3 s of silence with an open partial line, a labelled hint appears and the block enters NeedsInput (6.6, AQ-38). A guess, not a signal: a program that reads `CONIN$` directly never sees the line box, so the hint also offers `Run #n InSeparateWindow`. |
| No output for a while | After about 10 s (a setting) with no output and no open partial line, a quiet hint shows "No output for a while: Run in separate window · Stop". A hint only: the block stays Running (no NeedsInput, no pulse, no notification), and the hint goes away when output arrives. It covers programs that read `CONIN$` and REPLs that print nothing on a pipe. Accepted (D-083). |
| End of input | "Close input (EOF)" action; Stop also closes input, together with Ctrl+C (7.6, D-082). |
| Single-key, full-screen or paging programs | Routed to a separate window by their profile, or `Run #n InSeparateWindow` on the block |
| Interactive CLIs that refuse or change behaviour without a console (`npm init`, `docker run -it`, `gh auth login`, `az configure`) | Routed before the run by `programs.json` entries with `args`, from the S-01/S-02 matrix of daily CLIs (the shipped entries are in 7.4). Not tested, so no entry ships: `npm create`, and `docker login` without stored credentials (in CI it reused the runner's credentials and ran captured). A few profile detectors recognise well-known non-TTY refusal messages ("stdin is not a terminal", "no tty available"); the block then offers "Run in separate window" and "Always for this", which writes a user override to `data\programs.json`. The Docs say plainly that captured runs behave as the tool does in CI. Accepted (AQ-87, D-069); shipped entries and detectors Accepted (D-083). |
| Tools that assume non-interactive defaults on a pipe | Profile `note` (e.g. `npx` assumes `--yes`); the approval card repeats it for AI runs |

### 7.4 Program profiles: one table (D-048)

Routing, lifetime, environment, encoding, exit-code maps, extra arguments, concurrency keys and the
shipped classification patterns live in **one** data file, `programs.json`. Defaults ship in
`app\defaults`; user overrides live in `data\programs.json`; packs and modules add entries. User
grants ("always allow") never go here; they go to the policy store (8.4). Status: Accepted (AQ-23, D-067).

```jsonc
[
  { "program": "git", "encoding": "utf-8", "concurrency": "git:{RepoRoot}",
    "env": { "GIT_PAGER": "cat", "GIT_TERMINAL_PROMPT": "0", "GIT_FLUSH": "1",
             "GIT_ASKPASS": "{askpass}", "SSH_ASKPASS": "{askpass}", "SSH_ASKPASS_REQUIRE": "force",
             "GIT_EDITOR": "\"{bridge}\" edit", "GIT_SEQUENCE_EDITOR": "\"{bridge}\" edit",
             "GCM_MODAL_PARENTHWND": "{hwnd}" },   // askpass and GCM: in force once S-03 passes (7.5, D-082)
    "queryEnv": { "GIT_OPTIONAL_LOCKS": "0" },
    "readOnly":    [["status"], ["log"], ["diff"], ["show"], ["branch", "--list"]],
    "denyArgs":    ["--output", "-o", "--ext-diff", "--exec", "--textconv"],
    "destructive": [["push", "--force"], ["push", "-f"], ["reset", "--hard"], ["clean", "-f"]] },
  { "program": "robocopy", "successExitCodes": [0, 1, 2, 3, 4, 5, 6, 7] },
  { "program": "vim|nvim|nano|less|more|diskpart|top", "mode": "separate" },   // with a file, less/more/nano/top translate (AQ-80)
  { "program": "rm",                                                          // when on PATH (Git for Windows usr\bin, expected, verify; MSYS; coreutils): always permanent
    "destructive": [["-r"], ["-R"], ["-rf"], ["-fr"], ["-f"], ["--recursive"]],
    "note": "permanent: bypasses the Recycle Bin; Delete is undoable" },
  { "program": "ssh", "mode": "separate" },                                  // D-051
  { "program": "netsh|python|node|pwsh|cmd", "whenNoArguments": true, "mode": "separate" },  // REPLs; other interactive CLIs: AQ-87
  { "program": "dotnet", "args": ["fsi"], "mode": "separate" },
  { "program": "npm", "args": ["init"], "mode": "separate" },              // not `npm init -y`, which runs captured; S-01 matrix (D-083)
  { "program": "docker", "args": ["run", "-it"], "mode": "separate" },
  { "program": "gh", "args": ["auth", "login"], "mode": "separate" },
  { "program": "az", "args": ["configure"], "mode": "separate" },
  { "program": "code|devenv|notepad", "lifetime": "detached" },
  { "program": "sudo", "mode": "separate", "note": "until tested" },
  { "program": "python", "env": { "PYTHONUNBUFFERED": "1", "PYTHONUTF8": "1" } },
  { "program": "winget", "appendArgs": ["--disable-interactivity"] },       // never waits; source-agreement prompt: open (below)
  { "program": "npx", "note": "assumes --yes when stdin is a pipe" }
]
```

**Shipped routing entries.** Status: Accepted (D-083), from the S-01 matrix run in CI (D-081).

| Program | Without a console | Route |
| --- | --- | --- |
| `npm init` | Waits at its questionnaire; `npm init -y` runs | Separate window |
| `docker run -it` | Refuses: "stdin is not a terminal" | Separate window |
| `gh auth login` | Waits for the browser sign-in | Separate window |
| `az configure` | Refuses: "no tty available" | Separate window |
| `python` with no arguments | Waits, prints nothing | Separate window (`whenNoArguments`) |
| `winget list` | Waits on the source-agreement prompt; with the appended `--disable-interactivity` it fails at once, asking to accept the agreements | Captured with `appendArgs`. **Open:** how the user reaches the agreement prompt (for example a detector that offers the separate window without the appended flag). |

`gh auth status`, `az account show` and `npx` of a missing package fail only because nobody is
signed in or the package doesn't exist, so they stay captured.

| Field | Used by |
| --- | --- |
| `mode` (`captured` default, or `separate`), `whenNoArguments`, `args` | Routing (ISE/Eshell lesson: route instead of refusing; any fixed list is partial, so it's user-editable). How `args` match is **open** (D-083): the rule must route `npm init` but not `npm init -y`, and catch `docker run -it` when other options come first or the flags are split (`-i -t`, `--interactive --tty`). Until it is decided, the refusal detectors (7.3) catch what the entries miss. |
| `lifetime` (`attached`, `detached`, `separate`), `killLingering` | Process lifetime and block completion (7.3) |
| `env`, `queryEnv`, `encoding`, `newline`, `appendArgs` | Every captured or machine launch of that program; `queryEnv` only for read-only wrapper queries |
| `readOnly`, `denyArgs`, `destructive` | Shipped classification for `Run <program>` (8.4). Shipped `destructive` patterns cover the common deleting tools that can be on PATH (`rm` with recursive or force flags), so `Run rm -rf build` gets the inline Destructive confirm with its Invocation preview (3.8; Accepted: AQ-23, D-067). `readOnly` patterns are **argument-aware**: any argument in `denyArgs` (writes a file, runs another program) drops the match to Modifies, so `git diff --output=x` is not read-only. |
| `concurrency` | The concurrency key for `Run` lines that match no `readOnly` pattern (5.3) |
| `successExitCodes` | Block state |
| `{askpass}`, `{bridge}`, `{hwnd}` | Replaced at launch with helper paths and the main window handle |

### 7.5 Environment injection

| Variable | Value | Why | Status |
| --- | --- | --- | --- |
| `GIT_PAGER` | `cat` | No pager, ever | Accepted (AQ-23, D-067) |
| `GIT_TERMINAL_PROMPT` | `0` | Turns an invisible-console prompt hang into a fast error | Accepted (AQ-23, D-067) |
| `GIT_ASKPASS`, `SSH_ASKPASS` | Full path of `xterminal-askpass.exe`, **no arguments** (git and ssh run it with the prompt as its only argument) | In-block prompt | Accepted (AQ-24, D-067); in force once S-03 passes (D-082) |
| `SSH_ASKPASS_REQUIRE` | `force` | Askpass even without DISPLAY (spike S-03) | Accepted (AQ-23, D-067); in force once S-03 passes (D-082) |
| `GIT_EDITOR`, `GIT_SEQUENCE_EDITOR` | `"…\xterminal-bridge.exe" edit` (git runs the editor through its shell, so an argument is fine) | Opens the file in the Editor (D-059), waits | Accepted (AQ-24, D-067) |
| `GIT_OPTIONAL_LOCKS` | `0`, for wrapper queries only | `git status` never takes `index.lock`, so status refreshes can't collide with writes or trigger a refresh loop | Accepted (AQ-28, D-067) |
| `GCM_MODAL_PARENTHWND` | Main window HWND | Credential Manager dialogs parent to xTerminal; `GCM_INTERACTIVE` left unset so its GUI works | Accepted (AQ-23, D-067); in force once S-03 passes (D-082) |
| `PYTHONUNBUFFERED`, `PYTHONUTF8` | `1` | Prompts flush; UTF-8 before Python 3.15 | Accepted (AQ-23, D-067) |
| `GIT_FLUSH` | `1` | Live streaming | Accepted (AQ-23, D-067) |
| `NO_COLOR` | `1` | Plain text | Accepted (AQ-21, D-067) |
| `TERM`, `FORCE_COLOR` | Not set | Keeps tools on their pipe defaults; forcing brings cursor sequences | Accepted (AQ-21, D-067) |
| `XTERMINAL_BRIDGE_PIPE`, `XTERMINAL_BRIDGE_TOKEN` | Pipe name and a **per-block** token | Helper callbacks correlated to the block | Accepted (AQ-24, D-067) |

**Git sign-in until S-03 passes.** Status: Accepted (D-082). S-03 did not run in M0. Until it
passes in M1, git operations that need a sign-in (HTTPS credentials, an SSH passphrase, the Git
Credential Manager dialog) use the separate window (7.7). The askpass bridge replaces the separate
window only once S-03 passes. How xTerminal knows that an operation needs a sign-in is an M1
point. So far the evidence covers only `GIT_TERMINAL_PROMPT=0`, which turns a missing HTTPS
credential into a fast failure ("terminal prompts disabled", S-01) that a profile detector can
match to offer the separate window.

**Routes.** The injected set applies to the captured and machine routes only. Separate-window
programs get the base environment, the session overlay and the profile `env` without the askpass,
editor, bridge and GCM variables, because those point at an in-block channel that doesn't exist
there.

### 7.6 Cancellation ladder

```mermaid
stateDiagram-v2
    [*] --> Running
    Running --> Signalled: Stop / Ctrl+C: close stdin and,<br/>at the same time, bridge ctrl-signal<br/>(CTRL_C to group 0 of the child's own console)
    Signalled --> Killed: after 3 s, or a second Stop:<br/>TerminateJobObject (whole tree)
    Signalled --> Exited: process exits
    Killed --> Exited
    Exited --> [*]
```

- Stop closes stdin and sends Ctrl+C at the same time; there is no wait between them. The job is
  terminated after 3 s, or at once on a second Stop (D-082 item 2, which supersedes the 500 ms
  wait of AQ-20). Timings are settings. In S-02, Ctrl+C alone stopped the tested programs in about
  70-100 ms; the old 500 ms wait made Stop take about 0.6 s.
- The signal step relies on each `CreateNoWindow` child having its **own** console, so group 0
  reaches only that command's tree. S-02 confirmed it: a sibling tree stayed alive. Fallback:
  `CreateNewProcessGroup` + CTRL_BREAK; second fallback: skip straight to the job.
- Wrappers use the same ladder; git gets the graceful steps so it can clean up `index.lock`.
- `.cmd` shims (`npm run dev`) put cmd.exe in the tree. On Ctrl+C alone, cmd.exe asks
  "Terminate batch job (Y/N)?" on the invisible console and waits. With input closed as well, it
  stops (S-02 in CI, measured with the old sequential ladder). This is why Stop does both. The
  simultaneous form is measured in M1. A profile shim mapping (7.3) avoids cmd.exe altogether.
- The block shows "Stopping… [Force stop]" so the user can skip ahead.
- "Stop visible" (10.6) is measured from Stop to the root process's exit (D-083).
- Status: Accepted (AQ-20, D-067); timing superseded by D-082 item 2.

### 7.7 Separate-window escape hatch, Editor handoff and helper executables

**Separate window (D-046, D-051).**

| Aspect | Design | Status |
| --- | --- | --- |
| Entry points | Profile `mode: separate`; `Run diskpart InSeparateWindow`; the `Run #n InSeparateWindow` action on every captured block; `Open window` (a plain console in Here). The word Console is reserved for the panel (D-057). `Run #n InSeparateWindow` starts the program again from the beginning; on a run whose effective safety is Modifies it says so first (AQ-87). | Accepted (AQ-22, D-067); the Modifies warning Accepted (AQ-87, D-069); names Accepted (D-075) |
| Launch | No redirection, `CreateNoWindow = false`, no `UseShellExecute`. The GUI parent has no console, so the child gets a new one, shown by the user's default terminal application (Windows Terminal on Windows 11). **Never** launched through `wt.exe`. Created outside the backstop job with its own non-killing job, so Stop works (7.3). | Decided (D-046); details Accepted (AQ-22, D-067) |
| Block | Running, "in a separate window", "Bring window to front", exit code when it closes (spike S-05) | Decided (D-046) |
| Hold | Profile option `hold: true` launches via `xterminal-bridge hold -- prog args`, which prints `[exit code N] Press any key` and returns the same code, so short-lived windows don't vanish. Off by default. | Accepted (AQ-22, D-067) |

**Editor handoff.** Everything that needs a file edited calls one service of the Editor module
(D-059): the bridge's `edit` mode (git's editor), `Edit`, `EditTextAsync` for long text and
the review card of AI-written commands (8.6).

```csharp
public interface IEditorService            // in Extensibility; implemented by the Editor module
{
    ValueTask<EditorOutcome> OpenAsync(FilePath path, EditorLink? block, CancellationToken ct,
                                       TextLocation? at = null);  // Saved | Aborted; at = line and column
}
```

`TextLocation` (line, optional column) lets every item with a location open the built-in Editor at
the line, which already has "go to line". Whether code locations open in the built-in Editor or in
an external editor through a command template (`code -g {path}:{line}:{col}`) is one setting
(Accepted, AQ-86, D-069).

The Editor keeps a file's encoding and line endings: one shared `ITextFileCodec` detects them
(BOM, UTF-16 heuristics, UTF-8 validity, then the profile's or the system ANSI code page; original
end-of-line kept) and is used by `View`, the Compare and Diff views and the Editor. The Editor
saves with the detected encoding and line endings unless the user changes them, and shows both in
its status bar. For the git bridge it writes back byte-compatible UTF-8 and never adds a BOM.
Standalone launch outside a Console (Explorer, other tools) is AQ-59. The Editor stays small, but
it picks a text engine that can grow into the separate C# editor app planned after v1 (D-085).
Status: Decided (D-059: own module, also standalone); service and codec Accepted (AQ-51, D-067);
text engine choice Accepted (D-085).

**Helpers and IPC.** Status: Accepted (AQ-24, D-067), except the elevated helper's
existence, Decided (D-052).

| Helper | Role | Channel | Surface and security |
| --- | --- | --- | --- |
| `xterminal-askpass.exe <prompt>` | Shows an in-block prompt (masked when the prompt asks for a secret) in the block that launched the program, prints the answer | **Child channel**: one named pipe per app run (current-user ACL) + a **per-block token** from the environment | Exactly two requests exist on this channel: `askpass` and `edit`. A child holding a token can only ask a question **shown in its own block**. The server checks that the client process belongs to that block's job. Tokens are revoked when the block ends. The answer is never logged. |
| `xterminal-bridge.exe edit <file>` | Opens the file in the Editor linked to the block (commit message, rebase todo) and blocks until Save (exit 0) or Abort (exit 1) | Child channel | Same as above |
| `xterminal-bridge.exe ctrl-signal <pid>` | Started with `DETACHED_PROCESS` (or calls `FreeConsole` first, since a process can be attached to only one console), then `AttachConsole(pid)`, `SetConsoleCtrlHandler(NULL, TRUE)`, `GenerateConsoleCtrlEvent(CTRL_C, 0)`, exit | None (exit code) | Started only by the process host, only for processes in the caller's job tree |
| `xterminal-bridge.exe hold -- cmd` | Separate-window hold wrapper | None | n/a |
| `xterminal-bridge.exe mcp` | stdio MCP server bridged to the running app's **control pipe** | Control pipe + token from `data\run\control.json` | Only while the MCP server is enabled (AQ-33); invoker = MCP client. After v1 (D-087) |
| `xterminal-elevated.exe` (D-052) | Runs privileged operations from a **fixed catalog** (below); exits when idle | **Elevated pipe**, created by the app with `FILE_FLAG_FIRST_PIPE_INSTANCE`, ACL'd to the launching user's SID; the pipe name and a one-time nonce go on the helper's command line, and both ends verify the peer PID (`GetNamedPipeClientProcessId` / `ServerProcessId`); spike S-14 for over-the-shoulder UAC | No plugin code ever loads elevated; commands never send code; every operation and result logged to `data\logs\elevated.log` and the main log |

```mermaid
sequenceDiagram
    participant G as git (captured child)
    participant B as xterminal-bridge edit
    participant X as xTerminal (child-channel server)
    participant E as Editor module (IEditorService)
    G->>B: run with path to COMMIT_EDITMSG
    B->>X: connect pipe (name + block token from env): edit {path}
    X->>E: OpenAsync(path, linked to the block)
    E-->>X: Saved or Aborted
    X-->>B: ok / abort
    B-->>G: exit 0 / 1
```

**Elevated catalog (D-052; Accepted: AQ-25, D-067):** `FileCopy`, `FileMove`,
`FileDelete` (Recycle Bin or permanent), `CreateDirectory`, `WriteFile`, `RegistrySet`,
`RegistryDelete`, `SetMachineEnvironmentVariable`, `ServiceStart`, `ServiceStop`,
`ServiceConfigure`, and `RunProcess`. Typed, versioned with the app; plugins can't extend it.
Together, `RunProcess`, `WriteFile`, `RegistrySet` and `ServiceConfigure` amount to arbitrary admin
code execution, so the catalog limits accidents, not what an attacker can do. In v1, elevated
`RunProcess` uses only the separate-window route (no capture), which avoids a second process host
at high integrity (jobs, stop ladder, stdin and askpass across integrity levels). `RunProcess` is
further narrowed to programs that commands declare (AQ-25 option (a), D-067).

All helper messages are length-prefixed JSON with source-generated serializers. The helpers inherit
the child's invisible console but never need it.

### 7.8 Native wrappers (D-046)

**Data tiers** (structured-tools.md): (1) in-process library or API, (2) a child process writing a
**documented machine format**, (3) text meant for humans. No wrapper command is designed around
tier 3; tier 3 appears only in the captured fallback. This design reads tier 2 as an "API" in
D-046's sense, because git and builds work better that way (hooks, credential managers, sparse
repositories, the SDK/runtime coupling of in-process MSBuild). Status: Accepted (AQ-26, D-067).

Every wrapper module has the same shape; each part is behind its own interface (D-048):

```mermaid
flowchart LR
    LOC["Tool locator<br/>(git.exe, dotnet, hostfxr)"] --> RUN["Runner<br/>(IProcessRunner, machine formats)"]
    RUN --> PAR["Parsers<br/>(pure, fixture-tested)"]
    PAR --> DOM["Domain records + item types + value types"]
    DOM --> CMD["Task-named commands (D-049)<br/>with safety, preview level, undo"]
    CMD --> ALI["Spelling pack + program profile"]
    DOM --> UIP["Status items, live panels (*.UI)"]
```

**First wrappers and modules, in order** (N-06; Accepted: AQ-27, D-067): Files and
Navigate, git (D-020 scope), .NET project/build/test/run, NuGet (its own `IModule`, sharing the
.NET namespace's helpers), System (D-059). winget (COM API, Windows TFM), npm and pip (`--json` /
`--format json`) later, each its own module. A program earns a wrapper when it keeps showing up in
the AQ-76 "had to leave xTerminal" issues or in captured runs the owner works around, and it has a
machine format (AQ-27).

**Files** (the core of D-044): `Navigate` (`core.navigate`; keywords `Up`, `Back`, `Home`;
D-053), `List` (`files.list`; `Tree`, `IncludeHidden`), `View` (`files.view`), `Find`
(`files.find`: a bare word or pattern searches names), `Copy` and `Move` (`files.copy`,
`files.move`: files and folders, destination required; own recursive copy with `CopyFile2`
progress; links not followed by default), `Rename` (`files.rename`), `Delete` (`files.delete`:
files and folders to the Recycle Bin; the `Permanently` option, or a target without a Recycle Bin,
makes it Destructive, 3.6), `Create folder` (`files.create-folder`), `Open` (`files.open`), `Edit`
(`editor.edit`, opens the Editor), `Compare` with two paths (`files.compare`), `Find program`
(`core.find-program`: where a program on PATH comes from), and `Clear` (`console.clear`, a view
operation, AQ-84; `Show cleared` brings the blocks back). All writes go through `ctx.Effects`,
giving exact preview and undo. Names and ids: Accepted (D-075).

- **Content search** (Accepted, AQ-85, D-069): `Find "pattern" [In <folder>]
  [Matching <PathPattern>] [Regex] [CaseSensitive]` (`files.find-text`): a quoted token searches
  contents (4.2). ReadOnly, declares `ReadsContent`, skips binary files, `bin`, `obj` and offline
  placeholders by default, and streams `TextMatch` items (path, line, column, preview) grouped by
  file. Their location converts to `FilePath`, so open-at-line (AQ-86) and Explain apply. An empty
  name search offers the content search in its footer. `.gitignore` awareness arrives with the
  git module (M2).
- **Finding `data\`:** `Show diagnostics` shows its path, with an "Open data folder" action that
  runs `Open <path>` (10.2); there is no separate command.

- **Cloud placeholders** (OneDrive, Dropbox): `FileEntry` carries `IsCloudPlaceholder` and
  `IsOffline` (from the recall-on-access, recall-on-open and offline attributes) and the view shows
  a cloud badge. File queries never open placeholder content unless the command declares
  `ReadsContent`; its preview then states "would download N MB". Icons, sizes and AI context never
  hydrate a file.
- Reparse points are not followed by default (7.3); errors go through `IFileErrorExplainer` (3.9).

**Git** (D-020): git CLI only, porcelain v2 `-z` and NUL-separated formats; LibGit2Sharp not used
in v1 (licence review of libgit2's GPLv2 linking exception, lag behind libgit2). Installed Git for
Windows is required and not bundled; `Show diagnostics` explains how to install it. Status:
Accepted (AQ-28, D-067).

| D-020 item | Command (id) | git invocation | Items |
| --- | --- | --- | --- |
| Branch and status in the status bar | Status item fed by `Status` (`git.status`) | `--no-optional-locks status --porcelain=v2 -z --branch --show-stash` (debounced by the change feed; spike S-12) | `RepoStatus`, `GitChange` |
| Changed-files panel | `Status` (Changes tab of `Show repository`) | same, with `--no-optional-locks` | `GitChange` |
| Stage, unstage | `Stage`, `Unstage` (`git.stage`, `git.unstage`), with paths or a location such as `src\a.cs:3` for one hunk | `add -- <paths>`, `restore --staged -- <paths>` | Plan + `GitChange` |
| Commit | `Commit "msg"` (`git.commit`) commits **staged** changes only; with nothing staged it says "nothing staged" and offers `Stage`, never an empty commit. Without a message the Editor opens | `commit -F <tempfile>` (hooks and GCM work) | `Commit` |
| Diffs | `Compare` (`git.compare`: no path for the working changes, one path against the last commit) | `diff --no-color` (patch parse) | `DiffDocument` |
| Log graph | `Show commits` (`git.show-commits`) | `log -z --format=%H%x00%P%x00%an%x00%aI%x00%s` (graph computed in-app) | `Commit` + graph view |
| Branches | `Switch main` (`git.switch`), `Create branch` (switches only with a `Switch` option, AQ-88), `Delete branch`, `Rename branch`, `Show branches` | `switch`, `branch -d` / `-m`, `for-each-ref --format` | `GitBranch` |
| Stash | `Stash`, `Unstash`, `Show stashes` | `stash push/pop/list` | `GitStash` |
| Conflicts (beyond D-020; AQ-88) | `GitChange` kind Unmerged with "Open" and "Mark Resolved" (= `Stage`); merge, rebase (n/m) or cherry-pick in progress shown in the status item and a Git-panel banner with `Continue` and `Cancel` (AQ-96) | porcelain v2 `u` lines; git's state files; `rebase/merge --continue/--abort` | `GitChange`, `RepoStatus` |

**.NET project and build** (D-009 priorities: project awareness, smart CLI, rich output, AI with
.NET context). Out-of-process only; never in-process MSBuild (it ties the app to "SDK ≤ app
runtime"). Status: Accepted (AQ-29, D-067); the logger's TFM, failure rule and last-known warnings
Accepted (D-083).

| Capability | Mechanism | Items |
| --- | --- | --- |
| Project awareness | Upward search for `.sln`, `.slnx`, `.csproj`, `global.json`; `dotnet msbuild -getProperty:… -getItem:PackageReference` JSON, cached by file timestamps; SDKs via hostfxr environment info | `ProjectInfo`, `SdkInfo`, status item |
| `Build` | `dotnet build -tl:off -v:m -clp:NoSummary;ForceNoAlign;DisableConsoleColor -logger:XTerminal.MSBuild.Logger.dll;pipe=<name>`; the logger forwards JSON lines. The minimal console logger stays on and is captured in parallel; its canonical `file(l,c): error CODE` lines are parsed only when no logger events arrive, and deduplicated otherwise. `-p:ErrorLog=<tmp>.sarif,version=2.1` is a second structured source for compiler diagnostics that needs no custom DLL. The logger targets a TFM that every supported SDK's MSBuild loads (D-081): today `net10.0` (a net11.0 logger crashes SDK 10 with `MSB1025`, S-07). If the logger can't load or start, MSBuild exits without building (S-07). **Failure rule:** when `dotnet build` exits and no init line arrived on the pipe, the logger failed, whatever the exit code; the block says so and the build runs again without the logger. An incremental build doesn't repeat the warnings of projects it skips, so the module keeps each project's last-known warnings, marked as from an earlier build, until that project builds again (D-083). Binlog only with `KeepLog` (it contains environment variables). Build-server reuse is kept or turned off by measurement, and the dotnet profile documents the choice. | Per-project progress lanes, `Diagnostic` |
| `Test` | Optional `Matching <TestFilter>`, the keyword `Failed` (re-run the failed tests) and `Changed` (OP-09); a `TestResult` converts to a `TestFilter`, so `Test Matching ‹name›` and `Test Failed` are ordinary actions (AQ-89). MTP projects (detected from `global.json` / `DOTNET_TEST_RUNNER`): build, then the server-mode JSON-RPC client per test app, live; fallback: the captured text summary plus exit code, flagged tier 3 (`--report-trx` needs a package most MTP projects don't have). VSTest: `--logger trx` into a temp folder, parsed at the end. | `TestResult` |
| `Run`, `Watch` (project readings) | Captured (it's the user's program, so it gets a stdin line); Watch gets a status item from text lines (tier 3, flagged fragile). A GUI project is `detached` (7.3). `Run` takes `Profile <name>` (a `launchSettings.json` profile, `--launch-profile`) and `Environment NAME=value` for that run only, both shown in the strip. `Watch` sets dotnet watch's restart-on-rude-edit environment variable (name to verify) instead of needing a key press. Follow mode (6.3) keeps live logs readable. Accepted (AQ-29, D-067). | `TextOutput` |
| `Clean`, `Publish`, `Restore`, `Create project`; SDKs in `Show system` | CLI with JSON where available | Diagnostics, `SdkInfo` |
| Raw `dotnet …` completion | `--cli-schema` plus `dotnet complete` | Completion items |

**NuGet** (its own module, a provider of the package commands, 3.1): `Find package`, `Add`,
`Remove`, `Show packages` (`Outdated`, `Vulnerable` options), `Update` (`Update All`), via `dotnet package search/list --format json`
(respects `nuget.config`). Package-id completion answers from the local cache and the global
packages folder; online search of nuget.org sends typed prefixes off the machine, so when it
happens is part of AQ-63. CLI search for private feeds. `Remove` and `Update` check the package id against the project's references. `Add` snapshots the project file for undo. NuGet.Protocol not
used in v1 (no API stability promise). Status: Accepted (AQ-27, D-067).

**System** (D-059): `Show system` (`PropertiesItem`s from `ISystemInfoSource`: hostname, OS
edition and build, kernel, compositor, CPU, GPU and driver, memory, disks, displays, uptime, .NET
runtimes and SDKs) and `Show usage` (AQ-98; `SeriesPoint` stream from `IResourceSampler`, plus
top processes; `Interval` option). Both declare their platforms (D-060). Status: Decided (D-059);
command shapes Accepted (AQ-27, D-067).
