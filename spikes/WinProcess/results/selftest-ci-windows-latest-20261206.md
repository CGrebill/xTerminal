# WinProcess spike report (S-01, S-02, S-04, S-05, S-11, S-16)

Numbers from this machine. Evidence only: the go/no-go call against the roadmap's go bars is the owner's, written in `docs/design/research/spikes/`.

- Generated: 2026-12-06 20:00
- OS: Microsoft Windows 10.0.26100 (Windows Server 2025 Datacenter 24H2, build 26100.33828), X64
- CPU: AMD EPYC 7763 64-Core Processor, 4 logical processors
- .NET: .NET 11.0.0; harness 1.0.0.0; build Release
- Harness: console window after FreeConsole = none (like the GUI app); harness itself in a job = yes
- Child: `D:\a\xTerminal\xTerminal\spikes\WinProcess\private\publish\Child.exe`; ctrl-signal helper: `D:\a\xTerminal\xTerminal\spikes\WinProcess\private\publish\Child.exe`
- Tools: git found, dotnet found, npm found, npx found, node found, docker found, gh found, az found, winget found, pip found, python found, pwsh found, powershell found


## Self-test

| Check | Result | Detail |
| --- | --- | --- |
| batch escape `pkg@^1` | pass | `"pkg@^1"` |
| batch escape `a b` | pass | `"a b"` |
| batch escape `plain-arg_1.txt` | pass | `plain-arg_1.txt` |
| batch escape `` | pass | `""` |
| batch escape `C:\dir\` | pass | `"C:\dir\\"` |
| batch escape `a"b` | pass | `"a""b"` |
| batch escape `100%` | pass | `"100%%cd:~,%"` |
| batch escape `日本` | pass | `日本` |
| batch escape `a&b` | pass | `"a&b"` |
| batch escape refuses a newline | pass |  |
| ForBatch command line | pass | `/e:ON /v:OFF /d /c ""C:\x\npm.cmd" install "react@^18""` |
| MSVCRT quote `a` | pass | `a` |
| MSVCRT quote `a b` | pass | `"a b"` |
| MSVCRT quote `` | pass | `""` |
| MSVCRT quote `a"b` | pass | `"a\"b"` |
| MSVCRT quote `c:\d e\` | pass | `"c:\d e\\"` |
| $I v2 parse | pass | (C:\Users\x\Documents\notes ü.txt, 1234, 12/4/2026 10:30:00 AM) |
| $I v1 parse | pass | D:\a.txt |
| report table escapes \| and newlines | pass |  |
| excerpt strips escape sequences | pass | `red` / `next` |
| sizeof STARTUPINFOW (x64) | pass | 104 (x64 header size 104) |
| sizeof PROCESS_INFORMATION (x64) | pass | 24 (x64 header size 24) |
| sizeof SECURITY_ATTRIBUTES (x64) | pass | 24 (x64 header size 24) |
| sizeof JOBOBJECT_BASIC_LIMIT_INFORMATION (x64) | pass | 64 (x64 header size 64) |
| sizeof IO_COUNTERS (x64) | pass | 48 (x64 header size 48) |
| sizeof JOBOBJECT_EXTENDED_LIMIT_INFORMATION (x64) | pass | 144 (x64 header size 144) |
| sizeof JOBOBJECT_BASIC_ACCOUNTING_INFORMATION (x64) | pass | 48 (x64 header size 48) |
| sizeof SHFILEOPSTRUCTW (x64) | pass | 56 (x64 header size 56) |
| sizeof SHQUERYRBINFO (x64) | pass | 24 (x64 header size 24) |
| launch: argv round-trips through ArgumentList | pass | `["a b","say \u0022hi\u0022","","trail\\","\u65E5\u672C\u8A9E \u00FC","C:\\dir with space\\"]` |
| drain: root exit comes before EOF when grandchildren hold the pipe | pass | root exit 88 ms, EOF 1668 ms, exit 0 |
| prompt: the partial line is seen before any input, then the answer | pass | first output 70 ms; `Name: Hello, Ada` |
| close stdin: a reading child exits on EOF | pass | exit 0 6 ms after close |

33 of 33 checks pass.

