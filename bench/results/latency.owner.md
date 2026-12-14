# Latency: owner

Startup and keystroke latency of the walking-skeleton window (roadmap M0 exit criterion 5; targets: architecture §10.6, D-022). Written by `bench/XTerminal.Latency`. Percentiles interpolate between closest ranks. The targets are for the owner's machine and a self-contained ReadyToRun build; numbers from elsewhere are not go-bar measurements.

## Startup

`artifacts/publish/app/xTerminal.exe` (**self-contained, ReadyToRun**), `--startup-probe`: time from process start to the first rendered frame and the working set then. 10 counted runs after 1 warm-up run(s).

| Metric | Median | P95 | Min | Max | Target |
| --- | --- | --- | --- | --- | --- |
| Startup to first frame | 613 ms | 654 ms | 599 ms | 662 ms | < 500 ms (warm start to input ready) |
| Working set at first frame | 135.8 MB | 136.1 MB | 135.5 MB | 136.1 MB | none: not the idle case (the idle aim, about 150 MB, is for one Console with 500 blocks, D-082) |

| Run | Startup | Working set | Exit |
| --- | --- | --- | --- |
| 1 | 662 ms | 136.1 MB | 0 |
| 2 | 604 ms | 135.6 MB | 0 |
| 3 | 644 ms | 135.7 MB | 0 |
| 4 | 616 ms | 135.8 MB | 0 |
| 5 | 609 ms | 135.8 MB | 0 |
| 6 | 614 ms | 135.6 MB | 0 |
| 7 | 607 ms | 136.1 MB | 0 |
| 8 | 599 ms | 136.0 MB | 0 |
| 9 | 612 ms | 135.5 MB | 0 |
| 10 | 618 ms | 135.9 MB | 0 |

## Keystroke to strip update (headless, not keystroke-to-photon)

Avalonia.Headless with Skia. 15 lines typed one character per keystroke, 20 rounds after a warm-up round: 2740 keystrokes. Every keystroke is checked, untimed: the input holds the typed prefix, the strip is Core's strip for it and a new frame was rendered.

| Interval | Median | P95 | P99 | Max | Mean | Target |
| --- | --- | --- | --- | --- | --- | --- |
| Input to strip text | 0.086 ms | 0.301 ms | 0.357 ms | 0.978 ms | 0.117 ms | |
| Input to headless frame | 3.339 ms | 4.384 ms | 5.004 ms | 7.180 ms | 3.396 ms | < 16 ms median, < 33 ms p99 (keystroke to painted input, photon) |

> **Correction (PR #1 review):** the "Input to strip text" row is not what its label says. In this run the Console listened to `TextChanged`, which Avalonia posts to the dispatcher, so the timer stopped once the TextBox text changed, before the line was interpreted and the strip set. The row needs a rerun with the fixed harness. The "Input to headless frame" row stands: the frame was drawn after the posted interpretation ran, and a probe showed every first frame already held the new strip.

- `inputToStripMs`: TextInput routed event raised on the focused input line (as the keyboard device raises it) -> TextBox updates its text -> the Console interprets the line (Core Interpret) -> strip text set. Synchronous on the UI thread.
- `inputToFrameMs`: inputToStripMs, then the headless render timer driven until the next composition batch is rendered: layout, commit and a Skia frame drawn on the CPU into the headless framebuffer. No OS input queue, GPU, swap chain, desktop compositor or display: not keystroke-to-photon.

| Environment | |
| --- | --- |
| Label | `owner` |
| Taken (UTC) | 2026-12-06T19:07:54Z |
| Commit | `997ce475b00a1527c23119f635b71de3123e3336` |
| OS | Microsoft Windows 10.0.26320 |
| Runtime | .NET 11.0.0 (X64) |
| Processor | AMD Ryzen 5 5600 6-Core Processor |
| Logical processors | 12 |
| Harness build | Release |
