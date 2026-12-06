# WinProcess spike report (S-01, S-02, S-04, S-05, S-11, S-16)

Numbers from this machine. Evidence only: the go/no-go call against the roadmap's go bars is the owner's, written in `docs/design/research/spikes/`.

- Generated: 2026-12-06 20:02
- OS: Microsoft Windows 10.0.26100 (Windows Server 2025 Datacenter 24H2, build 26100.33828), X64
- CPU: AMD EPYC 7763 64-Core Processor, 4 logical processors
- .NET: .NET 11.0.0; harness 1.0.0.0; build Release
- Harness: console window after FreeConsole = none (like the GUI app); harness itself in a job = yes
- Child: `D:\a\xTerminal\xTerminal\spikes\WinProcess\private\publish\Child.exe`; ctrl-signal helper: `D:\a\xTerminal\xTerminal\spikes\WinProcess\private\publish\Child.exe`
- Tools: git found, dotnet found, npm found, npx found, node found, docker found, gh found, az found, winget found, pip found, python found, pwsh found, powershell found


## S-02 Stop ladder and jobs


### Suspended start, per-command job, nesting under the backstop

Each launcher starts `Child wait` suspended, assigns it to a new per-command job (no limits, not kill-on-close), then resumes it. DotNet = .NET 11 `StartSuspended` + `KillOnParentExit` + `SafeProcessHandle.Resume()`; Native = own `CreateProcessW` with `CREATE_SUSPENDED` and an own kill-on-close backstop job.

| Launcher | Assign to per-command job | In per-command job | In some job | Resumed with | Launch to resumed | Child printed ready | Alive 500 ms after the job handle closed |
| --- | --- | --- | --- | --- | --- | --- | --- |
| DotNet | ok | yes | yes | SafeProcessHandle.Resume() | 2 ms | yes | yes |
| Native | ok | yes | yes | ResumeThread | 2 ms | yes | yes |

Backstop: a sacrificial copy of the harness starts `Child wait` with the launcher, prints its pid, and is then killed (only that process). The row says whether the child died with it.

| Launcher | Child alive before | Child died with its parent | Reported |
| --- | --- | --- | --- |
| DotNet | yes | yes, within 9 ms | child 9100 (in per-command job: yes, assign: ok) |
| Native | yes | yes, within 13 ms | child 960 (in per-command job: yes, assign: ok) |

Helper round trip (start `Child.exe ctrl-signal`, attach, send CTRL_C, exit), 5 runs against `Child ignore`: median 67 ms, min 67 ms, max 70 ms; events seen by the target: 5 of 5; failures: helper exit -1073741510. The shipped helper is NativeAOT; with the default JIT-built child this includes .NET startup. Run with `--helper <NativeAOT Child.exe>` for the real figure (README).


### Stop: each step alone, then the ladder

Times are from Stop requested. Signal = the step returned (for the helper: helper exited). Root exit = the command's own process exited. Tree gone = the per-command job has no active process; it is polled, so it is quantised to the Windows timer tick (about 15 ms), while root exit is exact. A sibling `Child wait` runs beside each target; it must survive. Cap: 3 s per step, then the job is killed and the row says so. Architecture §10.6 asks for Stop visible < 300 ms.

| Target | Launcher | Step | Stopped | Signal | Root exit | Tree gone | Ended by | Sibling alive | Output after Stop / detail |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Child wait (obeys Ctrl+C) | DotNet | CloseInput | no | 0 ms | n/a | n/a | did not stop; job killed | yes | (nothing) |
| Child wait (obeys Ctrl+C) | DotNet | CtrlCHelper | yes | 67 ms | 69 ms | 69 ms | helper failed | yes | `ot ControlC, exiting`; helper exit -1073741510 |
| Child wait (obeys Ctrl+C) | DotNet | CtrlBreakGroup | yes | 72 ms | 72 ms | 73 ms | CtrlBreakGroup | yes | `ot ControlBreak, exiting`; helper exit 0 |
| Child wait (obeys Ctrl+C) | DotNet | JobTerminate | yes | 0 ms | 3 ms | 4 ms | JobTerminate | yes | (nothing) |
| Child wait (obeys Ctrl+C) | DotNet | Ladder | yes | n/a | 578 ms | 578 ms | ctrl-signal failed | yes | `ot ControlC, exiting`; helper exit -1073741510 |
| Child wait (obeys Ctrl+C) | Native | CloseInput | no | 0 ms | n/a | n/a | did not stop; job killed | yes | (nothing) |
| Child wait (obeys Ctrl+C) | Native | CtrlCHelper | yes | 71 ms | 74 ms | 74 ms | helper failed | yes | `ot ControlC, exiting`; helper exit -1073741510 |
| Child wait (obeys Ctrl+C) | Native | CtrlBreakGroup | yes | 71 ms | 72 ms | 72 ms | CtrlBreakGroup | yes | `ot ControlBreak, exiting`; helper exit 0 |
| Child wait (obeys Ctrl+C) | Native | JobTerminate | yes | 0 ms | 4 ms | 4 ms | JobTerminate | yes | (nothing) |
| Child wait (obeys Ctrl+C) | Native | Ladder | yes | n/a | 584 ms | 584 ms | ctrl-signal failed | yes | `ot ControlC, exiting`; helper exit -1073741510 |
| Child ignore (ignores Ctrl+C) | DotNet | CloseInput | no | 0 ms | n/a | n/a | did not stop; job killed | yes | (nothing) |
| Child ignore (ignores Ctrl+C) | DotNet | CtrlCHelper | no | 73 ms | n/a | n/a | did not stop; job killed | yes | `gnored ControlC`; helper exit 0 |
| Child ignore (ignores Ctrl+C) | DotNet | CtrlBreakGroup | no | 70 ms | n/a | n/a | did not stop; job killed | yes | `gnored ControlBreak`; helper exit 0 |
| Child ignore (ignores Ctrl+C) | DotNet | JobTerminate | yes | 0 ms | 4 ms | 4 ms | JobTerminate | yes | (nothing) |
| Child ignore (ignores Ctrl+C) | DotNet | Ladder | yes | n/a | 3576 ms | 3576 ms | job kill | yes | `gnored ControlC`; helper exit -1073741510 |
| Child ignore (ignores Ctrl+C) | Native | CloseInput | no | 0 ms | n/a | n/a | did not stop; job killed | yes | (nothing) |
| Child ignore (ignores Ctrl+C) | Native | CtrlCHelper | no | 68 ms | n/a | n/a | did not stop; job killed | yes | `gnored ControlC`; helper exit -1073741510 |
| Child ignore (ignores Ctrl+C) | Native | CtrlBreakGroup | no | 67 ms | n/a | n/a | did not stop; job killed | yes | `gnored ControlBreak`; helper exit 0 |
| Child ignore (ignores Ctrl+C) | Native | JobTerminate | yes | 0 ms | 4 ms | 4 ms | JobTerminate | yes | (nothing) |
| Child ignore (ignores Ctrl+C) | Native | Ladder | yes | n/a | 3574 ms | 3574 ms | job kill | yes | `gnored ControlC`; helper exit -1073741510 |
| Child read (exits on EOF) | DotNet | CloseInput | yes | 0 ms | 7 ms | 7 ms | CloseInput | yes | `tdin EOF` |
| Child read (exits on EOF) | DotNet | CtrlCHelper | yes | 75 ms | 76 ms | 76 ms | helper failed | yes | (nothing); helper exit -1073741510 |
| Child read (exits on EOF) | DotNet | CtrlBreakGroup | yes | 89 ms | 88 ms | 89 ms | CtrlBreakGroup | yes | (nothing); helper exit 0 |
| Child read (exits on EOF) | DotNet | JobTerminate | yes | 0 ms | 4 ms | 4 ms | JobTerminate | yes | (nothing) |
| Child read (exits on EOF) | DotNet | Ladder | yes | n/a | 5 ms | 5 ms | close stdin | yes | `tdin EOF` |
| Child read (exits on EOF) | Native | CloseInput | yes | 0 ms | 5 ms | 5 ms | CloseInput | yes | `tdin EOF` |
| Child read (exits on EOF) | Native | CtrlCHelper | yes | 72 ms | 72 ms | 72 ms | helper failed | yes | (nothing); helper exit -1073741510 |
| Child read (exits on EOF) | Native | CtrlBreakGroup | yes | 73 ms | 72 ms | 74 ms | CtrlBreakGroup | yes | (nothing); helper exit 0 |
| Child read (exits on EOF) | Native | JobTerminate | yes | 0 ms | 4 ms | 4 ms | JobTerminate | yes | (nothing) |
| Child read (exits on EOF) | Native | Ladder | yes | n/a | 7 ms | 7 ms | close stdin | yes | `tdin EOF` |
| Child tree (2 grandchildren) | DotNet | CloseInput | no | 0 ms | n/a | n/a | did not stop; job killed | yes | `ready pid=8476` / `ready pid=1364` |
| Child tree (2 grandchildren) | DotNet | CtrlCHelper | yes | 99 ms | 98 ms | 100 ms | CtrlCHelper | yes | `got ControlC, exiting` / `got ControlC, exiting`; helper exit 0 |
| Child tree (2 grandchildren) | DotNet | CtrlBreakGroup | yes | 108 ms | 113 ms | 113 ms | CtrlBreakGroup | yes | `got ControlBreak, exiting` / `got ControlBreak, exiting`; helper exit 0 |
| Child tree (2 grandchildren) | DotNet | JobTerminate | yes | 0 ms | 6 ms | 6 ms | JobTerminate | yes | (nothing) |
| Child tree (2 grandchildren) | DotNet | Ladder | yes | n/a | 578 ms | 581 ms | ctrl-signal | yes | `got ControlC, exiting` / `got ControlC, exiting`; helper exit 0 |
| Child tree (2 grandchildren) | Native | CloseInput | no | 0 ms | n/a | n/a | did not stop; job killed | yes | `eady pid=5256` / `ready pid=5976` |
| Child tree (2 grandchildren) | Native | CtrlCHelper | yes | 99 ms | 99 ms | 101 ms | CtrlCHelper | yes | `got ControlC, exiting` / `got ControlC, exiting`; helper exit 0 |
| Child tree (2 grandchildren) | Native | CtrlBreakGroup | yes | 84 ms | 84 ms | 85 ms | CtrlBreakGroup | yes | `got ControlBreak, exiting` / `got ControlBreak, exiting`; helper exit 0 |
| Child tree (2 grandchildren) | Native | JobTerminate | yes | 1 ms | 6 ms | 6 ms | JobTerminate | yes | (nothing) |
| Child tree (2 grandchildren) | Native | Ladder | yes | n/a | 595 ms | 601 ms | ctrl-signal | yes | `got ControlC, exiting` / `got ControlC, exiting`; helper exit 0 |
| python loop.py | DotNet | CloseInput | no | 0 ms | n/a | n/a | did not stop; job killed | yes | (nothing) |
| python loop.py | DotNet | CtrlCHelper | yes | 74 ms | 75 ms | 78 ms | helper failed | yes | `ot KeyboardInterrupt`; helper exit -1073741510 |
| python loop.py | DotNet | CtrlBreakGroup | yes | 81 ms | 77 ms | 81 ms | CtrlBreakGroup | yes | (nothing); helper exit 0 |
| python loop.py | DotNet | JobTerminate | yes | 0 ms | 2 ms | 2 ms | JobTerminate | yes | (nothing) |
| python loop.py | DotNet | Ladder | yes | n/a | 572 ms | 587 ms | ctrl-signal failed | yes | `ot KeyboardInterrupt`; helper exit -1073741510 |
| dotnet run (console app) | DotNet | CloseInput | no | 0 ms | n/a | n/a | did not stop; job killed | yes | (nothing) |
| dotnet run (console app) | DotNet | CtrlCHelper | yes | 72 ms | 98 ms | 98 ms | CtrlCHelper | yes | `ot ControlC`; helper exit 0 |
| dotnet run (console app) | DotNet | CtrlBreakGroup | yes | 70 ms | 94 ms | 94 ms | CtrlBreakGroup | yes | `ot ControlBreak`; helper exit 0 |
| dotnet run (console app) | DotNet | JobTerminate | yes | 0 ms | 13 ms | 13 ms | JobTerminate | yes | (nothing) |
| dotnet run (console app) | DotNet | Ladder | yes | n/a | 597 ms | 597 ms | ctrl-signal failed | yes | `ot ControlC`; helper exit -1073741510 |
| npm run dev (.cmd shim) | DotNet | CloseInput | no | 0 ms | n/a | n/a | did not stop; job killed | yes | (nothing) |
| npm run dev (.cmd shim) | DotNet | CtrlCHelper | no | 72 ms | n/a | n/a | did not stop; job killed | yes | `ot SIGINT` / `Terminate batch job (Y/N)?`; helper exit 0 |
| npm run dev (.cmd shim) | DotNet | CtrlBreakGroup | no | 73 ms | n/a | n/a | did not stop; job killed | yes | `erminate batch job (Y/N)?` / `^C`; helper exit 0 |
| npm run dev (.cmd shim) | DotNet | JobTerminate | yes | 0 ms | 3 ms | 3 ms | JobTerminate | yes | (nothing) |
| npm run dev (.cmd shim) | DotNet | Ladder | yes | n/a | 585 ms | 595 ms | ctrl-signal | yes | `ot SIGINT` / `Terminate batch job (Y/N)?`; helper exit 0 |


### Block completion: root exit versus pipe EOF

Completion is the root's exit plus a 250 ms drain (§7.3). EOF is watched for up to 8 s more.

| Case | Root exit | EOF | EOF within the drain | In the job at root exit | New visible windows | Output |
| --- | --- | --- | --- | --- | --- | --- |
| Child holders 2 3000 (grandchildren keep the pipe 3 s) | 90 ms | 3148 ms | no | conhost(5636), Child(5844), Child(6544) | n/a | `started holders 5844,6544; root exits now` |
| .cmd that runs `start` (one /b, one new window) | 30 ms | 4102 ms | no | conhost(6708), Child(3804), Child(4248), conhost(6164) | WindowsTerminal(10096, not in job) "Terminal"; OpenConsole(6084, not in job) "" | `starting` / `cmd done` |


### `dotnet build` twice: build-server survival

| Run | Exit | Root exit | EOF | In the job at root exit | In the job after the drain (left running) | Build 1's processes now |
| --- | --- | --- | --- | --- | --- | --- |
| build 1 | 0 | 556 ms | 548 ms | none | none | n/a |
| build 2 | 0 | 497 ms | 488 ms | none | none | build 1 left none |

The job handles are closed without terminating, so the servers keep running; they are still in the backstop job and end when the harness exits.


### .cmd escaping

`echo-args.cmd` runs `Child echo-args %*`, which prints its argv as JSON. Rule = the documented rule (`cmd.exe /e:ON /v:OFF /d /c ""script" args"`, `CmdLine.ForBatch`). Naive = `Process.Start` on the .cmd with `ArgumentList` (Windows runs cmd.exe implicitly).

| Argument | Rule | Naive |
| --- | --- | --- |
| `pkg@^1` | ok | wrong: `["pkg@1"]` |
| `react@^18` | ok | wrong: `["react@18"]` |
| `a b` | ok | ok |
| `say "hi"` | ok | ok |
| `100%` | ok | ok |
| `%PATH%` | ok | wrong: `["C:\\Program","Files\\PowerShell\\7;C:\\Program","Files\\dotnet;C:\\Program","Files\\MongoDB\\Server\\7.0\\bin;C:\\vcpkg;C:\\tools\\zstd;C:\\hostedtoolcache\\windows\\stack\\3.11.1\\x64;C:\\cabal\\bin;C:\\\\ghcup\\bin;C:\\mingw64\\bin;C:\\Program","Files\\dotnet;C:\\Program","Files\\MySQL\\MySQL","Server","8.4\\bin;C:\\Program","Files\\R\\R-4.6.2\\bin\\x64;C:\\SeleniumWebDrivers\\GeckoDriver;C:\\SeleniumWebDrivers\\EdgeDriver\\;C:\\SeleniumWebDrivers\\ChromeDriver;C:\\Program","Files","(x86)\\sbt\\bin;C:\\Program","Files","(x86)\\GitHub","CLI;C:\\Program","Files\\Git\\bin;C:\\Program","Files","(x86)\\pipx_bin;C:\\npm\\prefix;C:\\hostedtoolcache\\windows\\go\\1.26.11\\x64\\bin;C:\\hostedtoolcache\\windows\\Python\\3.12.10\\x64\\Scripts;C:\\hostedtoolcache\\windows\\Python\\3.12.10\\x64;C:\\hostedtoolcache\\windows\\Ruby\\3.3.14\\x64\\bin;C:\\Program","Files\\OpenSSL\\bin;C:\\tools\\kotlinc\\bin;C:\\hostedtoolcache\\windows\\Java_Temurin-Hotspot_jdk\\17.0.21-100000002\\x64\\bin;C:\\Program","Files\\ImageMagick-7.1.2-Q16-HDRI;C:\\Program","Files\\Microsoft","SDKs\\Azure\\CLI2\\wbin;C:\\ProgramData\\kind;C:\\ProgramData\\Chocolatey\\bin;C:\\Windows\\system32;C:\\Windows;C:\\Windows\\System32\\Wbem;C:\\Windows\\System32\\WindowsPowerShell\\v1.0\\;C:\\Windows\\System32\\OpenSSH\\;C:\\Program","Files\\WSL\\;C:\\Program","Files\\PowerShell\\7\\;C:\\Program","Files\\Microsoft\\Web","Platform","Installer\\;C:\\Program","Files\\Microsoft","SQL","Server\\170\\Tools\\Binn\\;C:\\Program","Files\\Microsoft","SQL","Server\\Client","SDK\\ODBC\\170\\Tools\\Binn\\;C:\\Program","Files\\dotnet\\;C:\\Program","Files","(x86)\\Windows","Kits\\10\\Windows","Performance","Toolkit\\;C:\\Program","Files","(x86)\\WiX","Toolset","v3.14\\bin;C:\\Program","Files\\Microsoft","SQL","Server\\130\\DTS\\Binn\\;C:\\Program","Files\\Microsoft","SQL","Server\\140\\DTS\\Binn\\;C:\\Program","Files\\Microsoft","SQL","Server\\150\\DTS\\Binn\\;C:\\Program","Files\\Microsoft","SQL","Server\\160\\DTS\\Binn\\;C:\\Program","Files\\Microsoft","SQL","Server\\170\\DTS\\Binn\\;C:\\ProgramData\\chocolatey\\lib\\pulumi\\tools\\Pulumi\\bin;C:\\Program","Files\\CMake\\bin;C:\\Strawberry\\c\\bin;C:\\Strawberry\\perl\\site\\bin;C:\\Strawberry\\perl\\bin;C:\\ProgramData\\chocolatey\\lib\\maven\\apache-maven-3.9.16\\bin;C:\\Program","Files\\Microsoft","Service","Fabric\\bin\\Fabric\\Fabric.Code;C:\\Program","Files\\Microsoft","SDKs\\Service","Fabric\\Tools\\ServiceFabricLocalClusterManager;C:\\Program","Files\\LLVM\\bin;C:\\Program","Files","(x86)\\LLVM\\bin;C:\\Program","Files\\nodejs\\;C:\\Program","Files\\Git\\cmd;C:\\Program","Files\\Git\\ucrt64\\bin;C:\\Program","Files\\Git\\usr\\bin;C:\\Program","Files\\GitHub","CLI\\;c:\\tools\\php;C:\\Program","Files","(x86)\\sbt\\bin;C:\\Program","Files\\Amazon\\AWSCLIV2\\;C:\\Program","Files\\Amazon\\SessionManagerPlugin\\bin\\;C:\\Program","Files\\Amazon\\AWSSAMCLI\\bin\\;C:\\Program","Files\\Microsoft","SQL","Server\\130\\Tools\\Binn\\;C:\\Program","Files\\mongosh\\;C:\\Users\\<user>\\.dotnet\\tools;C:\\Users\\<user>\\.cargo\\bin;C:\\Users\\<user>\\AppData\\Local\\Microsoft\\WindowsApps"]` |
| `a&b` | ok | wrong: `["a"]` |
| `a\|b` | ok | no argv: `'b' is not recognized as an internal or external command,` / `operable program or batch file.` |
| `<x>` | ok | no argv: `The syntax of the command is incorrect.` |
| `!bang!` | ok | ok |
| `trail\` | ok | ok |
| `C:\dir with space\` | ok | ok |
| `` | ok | ok |
| `日本語 ü` | ok | ok |
| `^caret` | ok | wrong: `["caret"]` |
| `a"b c"d` | ok | ok |
| `x,y;z=w` | ok | ok |
| `(paren)` | ok | ok |

| Real npm | Exit | Output |
| --- | --- | --- |
| `npm install "is-number@^7" --dry-run` (rule) | 0 | `add is-number 7.0.0` / `added 1 package in 572ms` |

