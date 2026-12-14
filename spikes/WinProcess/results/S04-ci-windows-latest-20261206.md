# WinProcess spike report (S-01, S-02, S-04, S-05, S-11, S-16)

Numbers from this machine. Evidence only: the go/no-go call against the roadmap's go bars is the owner's, written in `docs/design/research/spikes/`.

- Generated: 2026-12-06 20:02
- OS: Microsoft Windows 10.0.26100 (Windows Server 2025 Datacenter 24H2, build 26100.33828), X64
- CPU: AMD EPYC 7763 64-Core Processor, 4 logical processors
- .NET: .NET 11.0.0; harness 1.0.0.0; build Release
- Harness: console window after FreeConsole = none (like the GUI app); harness itself in a job = yes
- Child: `D:\a\xTerminal\xTerminal\spikes\WinProcess\private\publish\Child.exe`; ctrl-signal helper: `D:\a\xTerminal\xTerminal\spikes\WinProcess\private\publish\Child.exe`
- Tools: git found, dotnet found, npm found, npx found, node found, docker found, gh found, az found, winget found, pip found, python found, pwsh found, powershell found


## S-04 Encodings

Folder with 7 names: `café.txt`, `naïve résumé.txt`, `Ελληνικά.txt`, `日本語.txt`, `emoji 😀.txt`, `ü ß €.txt`, `plain.txt`. GetOEMCP = 437, GetACP = 1252. Each output is decoded with each candidate; the cell counts the names that come out exactly, one per line.

| Program | Exit | Names correct by decoder | Bytes of the `café.txt` line | stderr |
| --- | --- | --- | --- | --- |
| cmd /c dir /b | 0 | utf-8 1/7, oem 437 3/7, ansi 1252 1/7, utf-16le 0/7 | `636166822E747874` | (no output) |
| cmd /u /c dir /b | 0 | utf-8 0/7, oem 437 0/7, ansi 1252 0/7, utf-16le 7/7 | `630061006600E9002E00740078007400` | (no output) |
| cmd /c chcp 65001 & dir /b | 0 | utf-8 1/7, oem 437 3/7, ansi 1252 1/7, utf-16le 0/7 | `636166822E747874` | (no output) |
| .NET console app (Child list, default Console encoding) | 0 | utf-8 1/7, oem 437 3/7, ansi 1252 1/7, utf-16le 0/7 | `636166822E747874` | `Console.OutputEncoding=Codepage - 437 (cp 437) GetConsoleOutputCP=437 GetOEMCP=437 GetACP=1252` |
| python, default | 1 | utf-8 0/7, oem 437 0/7, ansi 1252 1/7, utf-16le 0/7 | `636166E92E747874` | `UnicodeEncodeError: 'charmap' codec can't encode character '\U0001f600' in position 6: character maps to <undefined>` |
| python, PYTHONUTF8=1 | 0 | utf-8 7/7, oem 437 1/7, ansi 1252 1/7, utf-16le 0/7 | `636166C3A92E747874` | (no output) |
| python, PYTHONIOENCODING=utf-8 | 0 | utf-8 7/7, oem 437 1/7, ansi 1252 1/7, utf-16le 0/7 | `636166C3A92E747874` | (no output) |
| powershell Get-ChildItem -Name | 0 | utf-8 1/7, oem 437 3/7, ansi 1252 1/7, utf-16le 0/7 | `636166822E747874` | (no output) |
| pwsh Get-ChildItem -Name | 0 | utf-8 1/7, oem 437 3/7, ansi 1252 1/7, utf-16le 0/7 | `636166822E747874` | (no output) |
| git ls-files (core.quotepath=false) | 0 | utf-8 7/7, oem 437 1/7, ansi 1252 1/7, utf-16le 0/7 | `636166C3A92E747874` | (no output) |

| Case | Each line decoded with its own code page | Code pages reported |
| --- | --- | --- |
| Child oem (sample `café ü ß € Ωμέγα 日本 😀` in OEM, ANSI and UTF-8) | oem437: café ü ß ? Ωµ??α ?? ?? (30 bytes)<br>ansi1252: café ü ß € Oµ??a ?? ?? (32 bytes)<br>utf8: café ü ß € Ωμέγα 日本 😀 (44 bytes) | `GetOEMCP=437 GetACP=1252 GetConsoleOutputCP=437` |

| Case | Result |
| --- | --- |
| Non-ASCII arguments through ArgumentList (CreateProcessW) to a .NET child | round-trips |

