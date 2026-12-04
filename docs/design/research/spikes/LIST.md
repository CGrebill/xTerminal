# Spike LIST: the Console's block list

Checked: 2026-12-04. Status: **harness done; waiting for the owner's machine.** Only container
numbers exist so far, and they give no go/no-go verdict.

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
