# Spike LIST (S-18) and the GPU and latency parts of S-08

Roadmap M0: Spike LIST (architecture §12.2 S-18) and the rendering, latency, table, startup and
transparency parts of S-08. The reports are
[docs/design/research/spikes/LIST.md](../../docs/design/research/spikes/LIST.md) and
[docs/design/research/spikes/S-08.md](../../docs/design/research/spikes/S-08.md).

Throwaway code: never referenced by `src/`, never shipped, not in `xTerminal.slnx`. It references
no `src/` project.

## The questions (roadmap M0 table)

| Spike | Question | Go bar | If it fails | Gates |
| --- | --- | --- | --- | --- |
| **LIST** | The Console's block list in Avalonia 12: 500 mixed blocks (text, table, file list) with collapsed and off-screen blocks holding data, not controls; one block ingesting captured text at 50 MB/s while the user types; frame-batched appends (§6.3) | Keystroke < 16 ms median and < 33 ms p99 during the flood; scrolling at 60 fps; idle < 150 MB with 500 blocks (§10.6) | Collapse finished blocks to summaries by default; per-block scroll regions; a custom virtualizing panel | M1 |
| **S-08** (parts here) | Self-contained R2R startup and memory; virtualizing table at the 200k cap; composition mode per process or per window; transparency on the low-latency swap chain; keystroke latency in both modes; in-app blur over Mica/Acrylic (§6.7) | Warm start < 500 ms and idle < 150 MB (§10.6); keystroke < 16 ms median | Adjust targets; plain `TextBox` input; another table control; AQ-37 options | M1, M4 |

Not here: AvaloniaEdit and TextMateSharp on Avalonia 12 (the other part of S-08). The headless
smoke test of S-08 part 1 is in `spikes/S08-Avalonia/`.

## What it does

One Avalonia 12 desktop app, `LIST.UI` (net11.0, code only, no XAML). It builds on Linux and
Windows; Windows 11 is the target. Its parts:

| Part | What it is |
| --- | --- |
| Block list | A `ScrollViewer` around an `ItemsControl` with a `VirtualizingStackPanel`. Items are data objects (`Block`); a `BlockView` exists only while the panel realizes its block. Collapsed blocks show only the header and a count. Tables and file lists show their first 200 rows, then "Show all N" (§6.3). |
| 500 blocks | Seeded (42): 50% text (5-200 lines, one in ten up to 2,000), 25% table (3-300 rows), 25% file list (5-500 entries); 30% collapsed. |
| Text | `TextLineStore`: UTF-8 in pages (4 KB growing to 1 MB) and a packed index per line. `TextLinesView` turns only the lines on screen into strings and text layouts. |
| Flood | `FloodSource`: a background thread produces build-log-like lines with colour escapes and CRLF at 50 MB/s (paced by the Stopwatch), strips escapes (never interprets them, D-044), cuts complete lines and queues them. Back-pressure at 256 MB queued, like a full pipe. `FloodDriver` drains the queue once per frame on the UI thread (§6.3). At the per-block cap (64 MB, §6.3) the block is dropped and a new flooded block starts, so the UI is under fill load the whole time. In the app the text past the cap would go on into an overflow file and the UI would have nothing more to do. |
| Flooded text layout (`--text`) | `segments` (default): inline, split into list items of 500 lines. `region`: a 30-line scroll region inside the block, pinned to the newest line. `inline`: one list item as tall as all its lines (see the report: the virtualizing panel's size estimate breaks down). |
| Input | A plain `TextBox` (the fallback input of AQ-51). |
| Keystrokes | A background thread timestamps each keystroke just before sending it. On Windows it uses `SendInput` (the OS input queue), and only while the spike's window is in the foreground, so it never types into another program. Elsewhere it posts a `TextInput` event through the dispatcher. The end time is when the render thread has rendered the composition batch with the change (`Compositor.RequestCompositionBatchCommitAsync().Rendered`). This is "input to render complete", not keystroke-to-photon: DWM composition and scan-out are not included. |
| Frames | `TopLevel.RequestAnimationFrame` ticks (UI thread) and rendered composition batches (render thread), both recorded. |
| 200k table | A stock `ListBox` (default `VirtualizingStackPanel`) over 200,000 records, with recycled rows of five `TextBlock`s. No third-party grid. |
| Window modes | `--window opaque` (Performance), `acrylic` or `mica` (Glass: transparent window, tinted Console). Every bench also sets each transparency hint in turn and records what Avalonia reports (`ActualTransparencyLevel`). |
| Backdrop blur | A palette-like panel with Avalonia 12.2's `BackdropEffect` (blur radius 24) over the block list; keystroke latency is measured with it shown. |
| Composition mode (`--composition`) | `lowlatency`, `winui`, `winui-swapchain` (`UseCompositionSwapChain`), `directcomposition`, `redirection`, or `default` (Avalonia's own order, with fallback). The others are requested without fallback, so the mode that runs should be the one asked for: Avalonia's XML docs say it throws when no listed mode matches (not tested: the owner's run asked only for modes that exist). It is a `Win32PlatformOptions` value: one per process, so each configuration runs in its own process. |

Commands of `LIST.UI` (the run scripts use `report`):

| Command | Does |
| --- | --- |
| `report` | Everything: startup runs, one `bench` process per configuration, the `headless` run; writes `--out <file.md>` |
| `bench` | One configuration in a real window, unattended (about 2.5 minutes), then exits |
| `startup` | Starts with an empty Console, prints the time to the first rendered frame with the input focused, then idle memory after 3 s, and exits |
| `show` | Opens the window to look at: F1 cycles opaque / acrylic / mica, F2 shows the backdrop-blur panel, F3 starts and stops the flood, F4 shows the 200k table; click a block header to collapse it |
| `headless` | Avalonia.Headless (Skia on the CPU, no display): block-list memory, per-frame CPU cost while appending, append throughput, the table. Not keystroke-to-photon. |

## Run it on the owner's machine (Windows 11)

Needs the .NET 11 SDK. Close other programs, plug in the power and use the normal monitor at its
normal refresh rate. **Don't touch the mouse or keyboard while it runs** (about 15 minutes): the
bench types into its own window with `SendInput`, and stops typing whenever that window isn't in
front. From the repository root, in PowerShell:

```powershell
powershell -ExecutionPolicy Bypass -File spikes\LIST-UI\run.ps1 -Note "RX 6500 XT, 1080p 60 Hz"
```

`run.ps1` publishes the app self-contained and ReadyToRun (as the app ships, D-005, D-029), with
this command:

```powershell
dotnet publish spikes\LIST-UI\LIST.UI\LIST.UI.csproj -c Release -r win-x64 --self-contained -p:PublishReadyToRun=true -o spikes\LIST-UI\publish\win-x64
```

and then runs `publish\win-x64\LIST.UI.exe report`. The report goes to
`spikes\LIST-UI\results\LIST-windows-<date>.md`. Put the monitor's refresh rate in `-Note`: the
frame numbers depend on it.

The default Windows configurations are: Performance (`lowlatency`, opaque, segments),
Performance with the region layout, Glass (`winui`, acrylic), Glass with the composition swap
chain, and `winui` with an opaque window (AQ-37 option 1). Startup runs 10 times (after one first
run) for `lowlatency` and `winui`. Each bench also measures a control: keystrokes while a frame
callback runs every frame with no text, to separate the cost of continuous frames from the cost
of the flood.

Options after the script's own parameters go to the tool: `--keys 1000` (keystrokes per run),
`--key-interval 25` (ms), `--flood-mbps 50`, `--cap-mb 64`, `--blocks 500`, `--table-rows 200000`,
`--scroll-seconds 6`, `--startup-runs 10`, `--inject auto|dispatcher`, `--segment-lines 500`,
`--region-lines 30`, `--configs "Label=composition:window:text;..."`,
`--startup-configs lowlatency,winui`, `--no-headless`.

To look at it: `publish\win-x64\LIST.UI.exe show --composition winui --window mica`.

**Fill in by eye** (the report can't see the desktop behind the window), in `show` mode:

1. `--composition winui --window acrylic`: is the desktop blurred behind the window?
2. `--window mica`: is Mica visible? Press F2: is the panel's in-app blur visible over the block
   list, and over the Mica window's see-through parts?
3. `--composition lowlatency`, press F1 to acrylic: does anything show through? (The bench also
   records `ActualTransparencyLevel` for this.)

In the container: `spikes/LIST-UI/run.sh --container --note "..."` (it uses `xvfb-run` when there is
no display).

## Windows run

Run once on the owner's Windows 11 PC on 2026-12-06: `results/LIST-windows-20261206-1354.md`,
reported in [LIST.md](../../docs/design/research/spikes/LIST.md) and
[S-08.md](../../docs/design/research/spikes/S-08.md). That run covered `SendInput` and the
foreground check, the `lowlatency`, `winui` and `winui-swapchain` modes, the transparency hints
and the `win-x64` self-contained ReadyToRun publish.

Not covered yet:

- the `directcomposition`, `redirection` and `default` modes, and what happens when a requested
  mode is missing (fallback or the documented throw);
- the three by-eye checks in `show` mode (blur behind acrylic, Mica, the in-app blur);
- tool options passed through `run.ps1` other than `-Note`.

## Packages

Checked against each package's nuspec `<license>` (D-011). Avalonia, Avalonia.Headless,
Avalonia.Themes.Fluent, Avalonia.Fonts.Inter and Avalonia.Skia are already pinned in
`Directory.Packages.props`. Avalonia.Desktop is not: spike only, pinned with `VersionOverride`.

| Package | Version | Licence | GPL-3.0 compatible |
| --- | --- | --- | --- |
| Avalonia.Desktop | 12.2.1 | MIT | Yes |
| Avalonia.Win32, Avalonia.X11, Avalonia.Native, Avalonia.FreeDesktop, Avalonia.FreeDesktop.AtSpi (dependencies) | 12.2.1 | MIT | Yes |
| Avalonia.Angle.Windows.Natives (dependency) | 2.1.27548.20260419 | BSD-3-Clause (ANGLE licence file in the package) | Yes |
| Tmds.DBus.Protocol (dependency, Linux) | 0.94.1 | MIT | Yes |
| Avalonia, Avalonia.Headless, Avalonia.Themes.Fluent, Avalonia.Fonts.Inter, Avalonia.Skia, Avalonia.HarfBuzz, Avalonia.Remote.Protocol | 12.2.1 | MIT | Yes |
| Avalonia.BuildServices (dependency, build only) | 12.0.0 | MIT | Yes |
| MicroCom.Runtime (dependency) | 0.11.7 | MIT | Yes |
| SkiaSharp, SkiaSharp.NativeAssets.* (dependencies) | 3.119.4 | MIT | Yes |
| HarfBuzzSharp, HarfBuzzSharp.NativeAssets.* (dependencies) | 8.3.1.3 | MIT | Yes |

The self-contained publishes also download these packs (nuspecs checked):

| Pack | Version | Licence | GPL-3.0 compatible |
| --- | --- | --- | --- |
| Microsoft.NETCore.App.Runtime.<rid> | 11.0.0 | MIT | Yes |
| Microsoft.NETCore.App.Host.<rid> | 11.0.0 | MIT | Yes |
| Microsoft.AspNetCore.App.Runtime.<rid> (downloaded, not used) | 11.0.0 | MIT | Yes |
| Microsoft.NETCore.App.Crossgen2.<host rid> (ReadyToRun compiler, build only) | 11.0.0 | MIT | Yes |
