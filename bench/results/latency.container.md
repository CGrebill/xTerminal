# Latency: container

Startup and keystroke latency of the walking-skeleton window (roadmap M0 exit criterion 5; targets: architecture §10.6, D-022). Written by `bench/XTerminal.Latency`. Percentiles interpolate between closest ranks. The targets are for the owner's machine and a self-contained ReadyToRun build; numbers from elsewhere are not go-bar measurements.

## Startup

`artifacts/publish/app/xTerminal` (**self-contained, ReadyToRun**), `--startup-probe`: time from process start to the first rendered frame and the working set then. 10 counted runs after 1 warm-up run(s).

| Metric | Median | P95 | Min | Max | Target |
| --- | --- | --- | --- | --- | --- |
| Startup to first frame | 610 ms | 748 ms | 553 ms | 766 ms | < 500 ms (warm start to input ready) |
| Working set at first frame | 166.3 MB | 166.6 MB | 166.1 MB | 166.6 MB | none: not the idle case (the idle aim, about 150 MB, is for one Console with 500 blocks, D-082) |

| Run | Startup | Working set | Exit |
| --- | --- | --- | --- |
| 1 | 599 ms | 166.5 MB | 0 |
| 2 | 621 ms | 166.1 MB | 0 |
| 3 | 594 ms | 166.1 MB | 0 |
| 4 | 725 ms | 166.3 MB | 0 |
| 5 | 766 ms | 166.2 MB | 0 |
| 6 | 553 ms | 166.6 MB | 0 |
| 7 | 661 ms | 166.3 MB | 0 |
| 8 | 579 ms | 166.6 MB | 0 |
| 9 | 564 ms | 166.3 MB | 0 |
| 10 | 671 ms | 166.3 MB | 0 |

## Keystroke to strip update (headless, not keystroke-to-photon)

Avalonia.Headless with Skia. 15 lines typed one character per keystroke, 20 rounds after a warm-up round: 2740 keystrokes. Every keystroke is checked, untimed: the input holds the typed prefix, the strip is Core's strip for it and a new frame was rendered.

| Interval | Median | P95 | P99 | Max | Mean | Target |
| --- | --- | --- | --- | --- | --- | --- |
| Input to strip text | 0.224 ms | 0.322 ms | 0.452 ms | 3.155 ms | 0.238 ms | |
| Input to headless frame | 11.4 ms | 14.5 ms | 17.1 ms | 30.7 ms | 11.9 ms | < 16 ms median, < 33 ms p99 (keystroke to painted input, photon) |

> **Correction (PR #1 review):** the "Input to strip text" row is not what its label says. In this run the Console listened to `TextChanged`, which Avalonia posts to the dispatcher, so the timer stopped once the TextBox text changed, before the line was interpreted and the strip set. The row needs a rerun with the fixed harness. The "Input to headless frame" row stands: the frame was drawn after the posted interpretation ran, and a probe showed every first frame already held the new strip.

- `inputToStripMs`: TextInput routed event raised on the focused input line (as the keyboard device raises it) -> TextBox updates its text -> the Console interprets the line (Core Interpret) -> strip text set. Synchronous on the UI thread.
- `inputToFrameMs`: inputToStripMs, then the headless render timer driven until the next composition batch is rendered: layout, commit and a Skia frame drawn on the CPU into the headless framebuffer. No OS input queue, GPU, swap chain, desktop compositor or display: not keystroke-to-photon.

| Environment | |
| --- | --- |
| Label | `container` |
| Taken (UTC) | 2026-12-04T09:46:46Z |
| Commit | `ad71786daa23d3d8a7576f168b8be5ec4211aaac` |
| OS | Ubuntu 24.04.5 LTS |
| Runtime | .NET 11.0.0 (X64) |
| Processor | Intel(R) Xeon(R) Processor @ 2.10GHz |
| Logical processors | 4 |
| Harness build | Release |
