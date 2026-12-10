# Spike LIST: the Console's block list

Checked: 2026-12-06. Status: **run on the owner's Windows 11 PC** (see "Windows 11 result"). Numbers and the result against each bar are there; open points are for the owner. Earlier container numbers are kept below, and are not go-bar measurements.

> Roadmap M0, Spike LIST (architecture §12.2 S-18, gates M1). Architecture §6.1 and §6.3 (the
> block list, virtualization, frame-batched appends, caps) and §10.6 (targets). This report gives
> evidence, not decisions. The startup, table and composition parts of S-08 that the same harness
> measures are in [S-08.md](S-08.md).

## Question and go bar

| | |
| --- | --- |
| Question | The Console's block list in Avalonia 12: 500 mixed blocks (text, table, file list) with collapsed and off-screen blocks holding data, not controls; one block ingesting captured text at 50 MB/s while the user types; frame-batched appends (§6.3) |
| Go bar | Keystroke < 16 ms median and < 33 ms p99 during the flood; scrolling at 60 fps; idle < 150 MB with 500 blocks (§10.6) |
| If it fails | Collapse finished blocks to summaries by default; per-block scroll regions; a custom virtualizing panel |

## What was built

`spikes/LIST-UI/` ([README](../../../../spikes/LIST-UI/README.md)). One Avalonia 12.2.1 desktop
app (net11.0, code only), with no reference to `src/`:

- **Block list:** a `ScrollViewer` around an `ItemsControl` with a `VirtualizingStackPanel`. Items
  are data objects; a block's controls exist only while the panel realizes it. Collapsed blocks
  show the header and a count. Tables and file lists show their first 200 rows, then "Show all N"
  (§6.3).
- **500 blocks, seeded:** 50% text (5-200 lines, one in ten up to 2,000), 25% table (3-300 rows),
  25% file list (5-500 entries); 30% collapsed. 5.1 MB of item data.
- **Text store:** UTF-8 in pages (4 KB growing to 1 MB) and a packed index per line. Only lines
  on screen become strings and text layouts.
- **Flood:** a background thread writes build-log-like lines with colour escapes and CRLF at
  50 MB/s (paced by the Stopwatch), strips the escapes (D-044), cuts complete lines and queues
  them. The UI thread drains the queue once per frame (§6.3). At the 64 MB per-block cap the
  block is dropped and a new flooded block starts, so the UI stays under fill load for the whole
  run. In the app, text past the cap would go to the overflow file and the UI would have no more
  work.
- **Three layouts for the flooded text** (`--text`): `segments` (inline, split into list items of
  500 lines), `region` (a 30-line scroll region inside the block, pinned to the newest line) and
  `inline` (one list item as tall as all its lines).
- **Keystroke latency:** a background thread timestamps each keystroke just before sending it (with
  `SendInput` on Windows, only while the window is in front), and the end time is when the render
  thread has rendered the composition batch with the change. This is input to render complete,
  not keystroke-to-photon.
- **A headless variant** (Avalonia.Headless, Skia on the CPU) of the memory and append
  measurements.

Run on the owner's machine:
`powershell -ExecutionPolicy Bypass -File spikes\LIST-UI\run.ps1 -Note "<GPU, monitor Hz>"`. It
publishes self-contained ReadyToRun and runs five configurations (see S-08.md); about 15 minutes,
hands off the keyboard.

## Windows 11 result (owner's machine, 2026-12-06)

**Machine (all Windows runs, 2026-12-06):** Windows 11 Pro Insider Preview, build 26320; AMD Ryzen 5 5600 (6 cores, 12 threads); 15.9 GB RAM; AMD Radeon RX 6500 XT (4 GB, driver 32.0.21045.29003); 1920x1080 at 100 Hz; .NET SDK 11.0.100 (10.0.404 also installed); repository at commit `997ce47`. Antivirus and power state were not checked unless a row says so. Not installed: node/npm, Python (only the Microsoft Store stub), docker, az, PowerShell 7, the Visual Studio C++ build tools, the .NET 8 SDK.

Command: `powershell -ExecutionPolicy Bypass -File spikes\LIST-UI\run.ps1` with the owner's note (closed other programs, plugged in, 100 Hz). Full output: `spikes/LIST-UI/results/LIST-windows-20261206-1354.md`. The flood: 50 MB/s raw (about 44 MB/s of text after escapes are stripped), 1,000 keystrokes, one every 25 ms, SendInput.

| Metric (bar) | Performance | Performance, region | Glass | Glass, swap chain | Opaque, `winui` |
| --- | --- | --- | --- | --- | --- |
| Keystroke → render during the flood, median / p99 ms (< 16 / < 33) | 16.78 / 22.60 | 15.97 / 20.88 | 16.80 / 25.78 | 17.06 / 30.67 | 16.76 / 26.59 |
| Control, no text, frame callback each frame, median ms | 16.14 | 15.95 | 16.28 | 16.57 | 16.14 |
| Scrolling the block list, rendered fps (60) | 98.0 | 98.2 | 98.0 | 98.0 | 97.7 |
| Block-list scroll p99 interval, ms | 20.8 | 14.6 | 14.1 | 15.3 | 17.7 |
| Idle, 500 blocks: working set / private MB (< 150) | 193.5 / 158.1 | 162.1 / 137.2 | 163.8 / 146.8 | 163.9 / 142.3 | 164.3 / 147.8 |
| Longest UI frame gap in the flood, ms | 67.9 | 48.1 | 50.5 | 70.4 | 90.8 |
| Memory at the end of the flood (working set MB) | 591 | 494 | 468 | 526 | 463 |

- Blocks hold data, not controls: 3 containers realized for 500 blocks. Add 500 blocks to first frame: 727 ms for the first configuration, 104 to 120 ms for the others.
- The control row is the key reading: with no text at all, a frame callback every frame gives a keystroke median of 15.9 to 16.6 ms, within 0.02 to 0.64 ms of the flood rows (corrected from the raw file). So the flood adds little; the median is already near 16 ms without it. Why the floor is 16 ms on a 100 Hz display was not investigated.
- The `inline` layout (one list item as tall as all its lines) breaks down: in the headless run 1.6 s median per frame, 0 frames/s and 1.7 GB working set. `segments` (500-line items) cost 5.7 ms CPU per frame (median); `region` (a 30-line scroll region) 0.2 ms.
- 17 blocks reached the 64 MB cap during each 25 s flood.
- Headless (CPU, no display): 500 blocks 101 MB working set; unpaced append 594 MB/s (segments) and 620 MB/s (region).

### Against the go bar

| Bar | Result |
| --- | --- |
| Keystroke < 16 ms median during the flood | **Missed by 0.76 to 1.06 ms** in four of five configurations (16.78, 16.80, 17.06, 16.76); **met** with the region layout (15.97, by 0.03 ms; the raw file's detail table rounds it to 16.0). Corrected from the raw file. |
| Keystroke < 33 ms p99 during the flood | **Met** in all five (20.9 to 30.7 ms; the swap-chain Glass is closest). |
| Scrolling at 60 fps | **Met** (98 fps; the display is 100 Hz). Block-list p99 interval 14 to 21 ms. |
| Idle < 150 MB with 500 blocks | **Missed** by working set (162 to 194 MB); the private bytes of four of five configurations are under it (137 to 148 MB; corrected from the raw file). The highest, 193.5 / 158.1 MB, is Performance, the first configuration in the report. The other three `segments` configurations are 163.8 to 164.3 MB, so it is not a property of segments; the cause was not investigated. §10.6 does not say which counter the bar uses (now D-082 item 4, below). |

### Open points for the owner

1. ~~Which memory counter is the §10.6 "150 MB" bar (working set or private bytes)? The result flips on it.~~
   **Answered** by D-082 item 4: idle memory is a rough aim of about 150 MB with one Console and 500 blocks, read as the number Task Manager shows for xTerminal, in round numbers. Only a clear regression (tens of MB) is a finding. That number was not measured in this run.
2. The flood keystroke median is within 1 ms of the 16 ms bar and equals the no-text control row (15.9 to 16.6 ms). Whether to read the bar against the control row is for you to say. The cause of the 16 ms floor is not investigated.
3. Per the roadmap's fallback for a miss: collapse finished blocks to summaries by default, and the region layout, are the candidates; nothing was changed.
4. The by-eye transparency checks were not done (see [S-08](S-08.md)).

## Container result (Linux, no GPU) - not the owner's machine; no go/no-go verdict

Ubuntu 24.04 in a container, 4 vCPU Intel Xeon at 2.30 GHz, no GPU, self-contained ReadyToRun
publish for linux-x64. The desktop numbers come from a real Avalonia X11 window under **Xvfb with
software rendering** at a 60 Hz render timer. Keystrokes were posted through the dispatcher, not
`SendInput` (Windows only). Other agents' builds may have been running in parallel. Full output:
`spikes/LIST-UI/results/LIST-linux-20261204-0348.md`.

**Desktop window under Xvfb (flooded text: segments).** Times in milliseconds.

| Measure | Container value |
| --- | --- |
| Keystroke → render, idle: median / p99 (n=975) | 14.3 / 23.1 |
| Keystroke → render during the 50 MB/s flood: median / p95 / p99 / max (n=975) | 32.0 / 40.0 / 45.9 / 87.2 |
| Control, no text: keystroke → render while a frame callback runs every frame (follow-mode scrolling): median / p99 (n=488) | 30.9 / 40.6 |
| Keystroke → TextInput handler during the flood: median / p99 | 0.3 / 3.5 |
| Raw bytes produced / stripped text drained | 50.0 MB/s / 44.2 MB/s (the raw stream is about 12% escapes and CR) |
| Queue high-water mark; drain per frame median / p99 | 2.9 MB; 0.5 / 2.7 |
| Rendered frames during the flood; longest UI frame gap | 60.9 fps (p99 interval 22.4); 64.7 |
| GCs during the 25.5 s flood (gen0/1/2); total pause | 81/76/74; 288 ms (17 blocks of 64 MB filled and dropped) |
| Scrolling the block list at 2,400 px/s: rendered fps; p99 interval | 60.2 fps; 23.6 |
| Add 500 blocks → first frame | 94 |
| Realized block containers / visuals in the window, with 500 blocks | 3 / 791 |
| Memory with 500 blocks, idle: working set / private / managed heap | 200 / 250 / 34 MB |
| Memory with the empty Console at startup (for comparison): working set / private | 171 / 221 MB |

**Headless (Avalonia.Headless, Skia on the CPU, frames driven by hand).** These are CPU costs of
layout and software rendering per frame, not presented frames, and **not keystroke-to-photon**.

| Measure | Container value |
| --- | --- |
| Memory with 500 blocks: working set / private / managed heap (after GC) | 137 / 144 / 21.5 MB |
| Empty Console window (after GC): working set / managed heap | 81 / 2.7 MB |
| Flood at 50 MB/s, 60 frames/s, **segments**: CPU per frame median / p99 | 15.5 / 37.0 ms (300 of 601 frames over 16.7 ms); drained 44.1 MB/s |
| Same, **region**: CPU per frame median / p99 | 0.4 / 13.2 ms (2 of 601 over 16.7 ms); drained 44.2 MB/s |
| Same, **inline**: CPU per frame median / max | 1,688 / 5,649 ms (7 frames in 10 s); drained 34.5 MB/s; queue reached 248 MB; working set 2.8 GB |
| Append throughput, unpaced: segments / region | 608 / 628 MB/s of stripped text |

An earlier container run (before the control row was added) gave the same picture: flood median
32.8 ms, idle 14.8 ms, inline frames of 0.7-8 s.

## Observations (evidence, not decisions)

From the container runs above.

- **One list item per long output didn't work in the headless runs.** In the `inline` layout,
  frames took 0.7-8 s and memory grew past 1.5 GB (2.8 GB in the second run). This was measured
  headless only, with follow-mode scrolling on. The likely cause, from a debug trace: the
  `VirtualizingStackPanel` estimates the size of unrealized items from the realized ones, and with
  the flooded block (millions of pixels tall) as the only realized item the estimated extent
  jumped to about 500 million pixels. Splitting the text into list items of 500 lines
  (`segments`) or giving the block its own scroll region (`region`) avoided it. Both are close to
  the fallbacks the roadmap lists.
- **The region layout is far cheaper per frame** (headless median 0.4 ms against 15.5 ms),
  because only the region is redrawn, while with segments the whole list scrolls every frame
  (follow mode). The headless cost is dominated by Skia's software rasterizer repainting the
  window; a GPU changes that, so only the owner's numbers tell how much it matters.
- **The extra frame of keystroke latency during the flood isn't caused by the text.** With the
  flood the median was 32.0 ms against 14.3 ms idle, but the control with the same per-frame
  callback and no text gave 30.9 ms. The TextInput handler ran within 0.3 ms (median). So under
  Xvfb, keeping a frame callback running every frame (as follow mode and frame-batched appends
  do) added about one frame between the keystroke and the rendered batch. Whether that happens
  on Windows with a GPU, and in which composition mode, is what the owner's run shows (the
  "Control" row is in every configuration).
- **The UI kept up with 50 MB/s:** drained text matched the produced rate (minus stripped
  escapes), the queue never held more than 2.9 MB, and the drain took 0.5 ms per frame
  (median). Without pacing, the same code drained over 600 MB/s of text headless.
- **Virtualization holds:** with 500 blocks only 3 block containers and 791 visuals existed.
- **Memory:** the 500 blocks' data is 5.1 MB, and the managed heap was 22-34 MB. The first store
  design used 1 MB pages from the start, which put 268 MB on the managed heap for 250 small text
  blocks. Growing pages fixed it. Most of the working set is the runtime, Avalonia, Skia and the
  window itself: 171 MB with an empty Console under Xvfb against 81 MB headless. On Windows it
  depends on the GPU driver, so only the owner's number counts against the 150 MB bar.
- **Memory after floods isn't given back promptly:** the 64 MB blocks go to the large object
  heap; after dropping 17 of them the working set was 461 MB. This matters for the per-block cap
  and for when finished output is released, not for the idle target.
- The **backdrop-blur panel** didn't change keystroke latency under Xvfb (median 14.1 ms), but
  there was no GPU and no real backdrop there.

## For the owner's run

Run `run.ps1` on the owner's PC, with nothing else running and hands off the keyboard. Then
check:

1. The summary table: keystroke during the flood (median and p99) next to the control row,
   scrolling fps and memory with 500 blocks, per configuration.
2. That the report says "Keystrokes sent with: Win32 SendInput". If it says the window never
   came to the foreground, run again and leave the window in front.
3. The monitor refresh rate in `-Note`; frame rates follow it.
4. Segments against region in the Performance rows: the difference decides between the two
   layouts, or the fallback of collapsing finished blocks.
