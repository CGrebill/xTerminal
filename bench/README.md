# Benchmark harness

Status: Implemented (M0 skeleton). Roadmap M0 exit criterion 5; targets in architecture §10.6
(D-022); the Performance row of §10.7; layout D-076.

| Project | Measures |
| --- | --- |
| `XTerminal.Benchmarks` | BenchmarkDotNet: `Interpret` on every line of the language golden corpus, the tokenizer on the same lines, and the Vocabulary snapshot build (with and without a user layer) |
| `XTerminal.Latency` | (a) Startup: launches `xTerminal.exe --startup-probe` several times and reports median and p95 time to the first rendered frame and the working set. (b) Keystroke: types into the Console under Avalonia.Headless and times each keystroke until the strip is updated and until the next headless frame is rendered |

Neither is a test project, so `dotnet test xTerminal.slnx` doesn't run them. Like the tests, they
may reference `XTerminal.UI` and Core internals (the tokenizer, through `InternalsVisibleTo`).
The benchmarks reuse the golden corpus by linking the test files (`GoldenFile.cs`, `FakeHere.cs`,
`TestCommands.cs`, `LanguageTestHost.cs`) and `LanguageGolden.json` with its fixture packs.

## Running

```
dotnet build xTerminal.slnx -c Release
dotnet run -c Release --project bench/XTerminal.Benchmarks -- --label owner
dotnet run -c Release --project bench/XTerminal.Latency -- --label owner
```

| Option | Tool | Meaning |
| --- | --- | --- |
| `--label <label>` | both | Names the result files: lowercase letters, digits and hyphens. Default `local` |
| `--results <folder>` | both | Where results go. Default `bench/results` |
| other options | Benchmarks | Passed to BenchmarkDotNet, for example `--filter '*Tokenize*'` or `--job short` |
| `--app <path>` | Latency | The `xTerminal.exe` to launch. Default: the Release build in `src/XTerminal.App/bin/Release/net11.0-windows/` |
| `--runs <n>`, `--warmup <n>` | Latency | Counted startup runs (default 10) and uncounted runs made first (default 1; the target is a warm start) |
| `--rounds <n>` | Latency | How often every line is typed after an uncounted warm-up round (default 20) |
| `--skip-startup`, `--skip-keystroke` | Latency | Leave a part out |
| `--flood` | Latency | Also measure keystrokes while a program floods its block (headless; build plan 7.6) |
| `--flood-seconds <n>`, `--flood-rate <n>` | Latency | How long the program floods (default 1 s) and the MB/s it aims at (default 50). Their product stays under 60 MB, below the block's 64 MB text cap |

The startup target (§10.6) is for a self-contained ReadyToRun build, so measure one:
`dotnet publish src/XTerminal.App -c Release -r win-x64 --self-contained -p:PublishReadyToRun=true -o artifacts/publish/app`,
then pass `--app artifacts/publish/app/xTerminal.exe`. The result file records which kind of build it
launched (framework-dependent or self-contained, ReadyToRun or IL only). On Linux the startup part
needs a display: run the tool under `xvfb-run -a`. Without one it reports "not measured".

Both tools exit with 1 when a part they were asked for couldn't be measured, and never write
numbers for it.

## Results

Each tool writes `bench/results/<name>.<label>.md` and `.json` (`benchmarks.*`, `latency.*`). The
files hold no machine name, user name or absolute path; the commit comes from the build's
informational version (uncommitted changes aren't shown). BenchmarkDotNet's own artifacts go to
`bench/results/raw/` and its generated projects to `bench/XTerminal.Benchmarks/.bdn/`; git ignores
both.

The committed `*.container.*` files are a sample from the development container (Linux, 4 vCPUs,
Xvfb software rendering; startup measured on a self-contained ReadyToRun `linux-x64` publish). They show the format; they are not go-bar
measurements. Go-bar numbers come from the owner's machine (roadmap M0).

**Trend keeping:** for now only `.github/workflows/bench.yml`, which runs both tools nightly and on
demand on `windows-latest` and uploads `bench/results/` as a workflow artifact kept for 90 days.
Nothing compares runs automatically yet, and hosted-runner numbers are noisy.

## What the keystroke numbers mean

They are **headless**, not keystroke-to-photon. Each keystroke raises the `TextInput` routed event on
the focused input line, as the keyboard device does.

| Interval | Covers |
| --- | --- |
| Input to strip text | The `TextBox` updates its text, the Console interprets the line (Core `Interpret`) and sets the strip text. Synchronous on the UI thread |
| Input to headless frame | The above, then the headless render timer is driven until the next composition batch is rendered: layout, commit and a Skia frame drawn on the CPU |

Not covered: the OS input queue, the GPU, the swap chain, the desktop compositor and the display.
Every keystroke is checked (not timed): the input holds the typed text, the strip is Core's strip
for it, and a new frame was rendered. The `KeyTextInput` helper of Avalonia.Headless isn't used:
it runs dispatcher jobs and a render tick before it returns, so it can't separate the strip time
from the frame time.

The §10.6 keystroke target (< 16 ms median, < 33 ms p99) is keystroke to painted input; spike S-08
measures it on the owner's machine.

## The flood harness (`--flood`)

Build plan 7.6, triage miss 6. A fake program (the scripted launcher the tests use) writes
build-log lines with colour escapes and `\r` progress at a paced rate into a real captured run and
block, shown by the real Console under Avalonia.Headless. Like a real pipe, the program waits while
1 MB is unread. A short warm-up block runs first, untimed. While the program floods, keystrokes are
typed into the Console input and timed to the next rendered frame, with an idle frame between them.
It reports the keystroke median and p99, the longest frame gap, the pipe's and the Console's
high-water marks, the drained MB/s and the working set. Targets: median < 16 ms (Q9), no frame gap
over 100 ms, bounded queues (D-083 item 7). CI runs it on every push as a smoke run that must finish
and report; `bench.yml` runs it nightly. Only the headless mode exists so far: the real-window mode of
build plan 7.6 is not built.
