# Research

Background findings on candidate technologies. Each file lists its sources and the date they
were checked. Findings are evidence for decisions, not decisions.

| File | Topic | Status |
| --- | --- | --- |
| [ui-rendering.md](ui-rendering.md) | UI framework and GPU text rendering | Complete; fact-checked 2026-12-03 |
| [ai-runtime.md](ai-runtime.md) | Local AI runtime and model (Windows ML, ONNX Runtime GenAI, llama.cpp, Ollama, Gemma 4) | Complete; fact-checked 2026-12-03 |
| [extensions-aot.md](extensions-aot.md) | Extension model vs. NativeAOT/R2R | Complete; fact-checked 2026-12-03 |
| [terminal-core.md](terminal-core.md) | PTY and VT emulation in .NET | Background only since D-044 |
| [media.md](media.md) | Inline images, GIFs, video | Mostly background since D-044 (image decoding section still applies) |
| [shell-integration.md](shell-integration.md) | Shell integration, completion, input ownership | Background only since D-044 (prior art on completion still useful) |
| [process-hosting.md](process-hosting.md) | Running console programs from a GUI app without a terminal | Complete; fact-checked 2026-12-03 |
| [prior-art.md](prior-art.md) | Structured, in-process command shells | Complete; fact-checked 2026-12-03 |
| [structured-tools.md](structured-tools.md) | Structured output from dotnet and git tooling | Complete; fact-checked 2026-12-03 |

## Spike reports

Written by the M0 spikes (roadmap M0). They give evidence from measurements on a real machine, not
decisions. Each has a "Windows 11 result" section from the owner's PC, with the machine, the
numbers and the result against the spike's bar. Container numbers are not go-bar measurements.

| File | Spike | Status |
| --- | --- | --- |
| [spikes/S-01.md](spikes/S-01.md) | S-01: captured programs without a console | Run on Windows 2026-12-06 and in CI (D-081); every matrix row has a suggested route; open points |
| [spikes/S-02.md](spikes/S-02.md) | S-02: stop ladder and jobs | Run on Windows and in CI; ladder misses 300 ms; `npm run dev` does not stop on Ctrl+C or Ctrl+Break alone (cmd.exe asks "Terminate batch job"); the ladder stops it; open points |
| [spikes/S-04.md](spikes/S-04.md) | S-04: encodings | Run on Windows and in CI; Python needs `PYTHONUTF8` or `PYTHONIOENCODING`; .NET and PowerShell lossy |
| [spikes/S-05.md](spikes/S-05.md) | S-05: separate window | Run on Windows; bar met |
| [spikes/S-06.md](spikes/S-06.md) | S-06: script commands (Roslyn) | Run on Windows; bar met |
| [spikes/S-07.md](spikes/S-07.md) | S-07: MSBuild logger | Run on Windows and in CI; SDK 10 clean; net11.0 logger doesn't load on SDK 10; logger TFM open |
| [spikes/S-08.md](spikes/S-08.md) | S-08: Avalonia 12 (GPU, latency, table, startup) | Run on Windows; startup misses 500 ms; by-eye checks not done |
| [spikes/S-10.md](spikes/S-10.md) | S-10: local model | Run on Windows; partial offload crashed; no tool calls from `IChatClient` |
| [spikes/S-11.md](spikes/S-11.md) | S-11: Recycle Bin undo | Run on Windows; UNC and USB not tested |
| [spikes/S-12.md](spikes/S-12.md) | S-12: git status cost | Run on Windows 2026-12-06 |
| [spikes/S-16.md](spikes/S-16.md) | S-16: install paths | Run on Windows; NativeAOT helper not built |
| [spikes/LIST.md](spikes/LIST.md) | Spike LIST (S-18): the Console block list | Run on Windows; keystroke median and memory near or over the bar |
| [spikes/LANG.md](spikes/LANG.md) | Spike LANG (S-17): the command language | Golden sample run on Windows 11; history corpus and writing test dropped (D-080) |
| [m0-triage.md](m0-triage.md) | M0 results triage: misses, M1 checklist, owner questions | Owner questions answered (D-082); M1 engineering points in §3 |
| [m1-build-plan.md](m1-build-plan.md) | M1 build order: 14 slices, slice 1 in detail, open questions | Working plan; defaults in D-089 |
