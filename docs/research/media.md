# Inline images, GIFs and video

Checked: 2026-12-03

> Research input for Q-012 (media pipeline for images and GIFs) and R-013/R-014. Video was
> dropped in D-021 (R-015 and background video). It's covered here briefly, as evidence for
> that decision and as a record of what reviving it would cost. Related: D-003 (Windows first),
> D-005 (R2R), D-011 (GPL-3.0), D-013 (Avalonia 12 + Skia), D-022 (performance targets),
> Q-011 (VT engine), Q-034 (security).
>
> Facts come from protocol specs, project docs, NuGet pages and issue trackers as of the check
> date. The GitHub API wasn't available in this session. Dates come from rendered pages, raw files
> on raw.githubusercontent.com, or the nupkg files themselves. "Not verified" means exactly that.

## Summary

- **Three inline image protocols matter: Sixel, Kitty graphics and iTerm2 (OSC 1337 `File=`).**
  None is universal. Windows Terminal speaks only Sixel. kitty and Ghostty don't do Sixel.
  WezTerm, Konsole, iTerm2, VS Code/xterm.js and Warp each mix two or three. A new terminal that
  wants existing tools (chafa, timg, viu, yazi, mpv, `kitten icat`, `imgcat`) to show images
  needs all three.
- **On Windows the PTY decides what reaches us, so test it before anything else.**
  - **Sixel** (a DCS string) passes through the *bundled* `Microsoft.Windows.Console.ConPTY`
    build. The inbox ConPTY on older Windows strips it.
  - **iTerm2 OSC 1337** "can mostly squeeze through conpty" (WezTerm's maintainer).
  - **Kitty graphics** uses APC. One April 2026 report says conhost's state machine consumes APC
    in every shipping build. A February 2025 WezTerm comment says Kitty images started working.
    The sources conflict, so this is unverified.

  This is the spike that `terminal-core.md` already calls for.
- **Kitty graphics is the most capable protocol and the most work.** It supports:
  - IDs and placements,
  - z-order (images under text),
  - animation frames with delta composition (kitty 0.20.0+),
  - Unicode placeholders (U+10EEEE, kitty 0.28.0+), which let images survive tmux and reflow,
  - relative placements (0.31.0+),
  - feature queries (0.50.0+).

  Ghostty 1.4.0 (2026-10-27) says it now covers 100% of the published spec. Windows Terminal
  has no Kitty graphics today. Its canonical issue #8389 was closed "won't fix" in 2020, but it's
  open again. A pinned August 2026 maintainer comment says the team is "experimenting with
  implementing support for this", and an `In-PR` label was added on 2026-11-03.
- **If we adopt XTerm.NET (Q-011), most protocol work is already done.**
  - Its README documents decoding for Sixel, iTerm2, and Kitty (animation, composition,
    placeholders, z-index, chunking, zlib).
  - Kitty transmission is direct-only: file, temp-file and shared-memory are refused by design.
  - It enforces image memory budgets and hands BGRA pixels to the renderer.
  - The host drives animation with `AdvanceAnimations()`.
  - It doesn't document GIF handling for OSC 1337 (iTerm2 images are "painted into strips, as
    Sixel is"), so animated GIFs sent via `imgcat` may render static. Not verified.
- **There's no standard for inline video.** Terminal video players (mpv `--vo=kitty|sixel|tct`,
  timg) decode with FFmpeg/libav themselves and stream frames as ordinary Kitty, Sixel or
  half-block output. Bespoke schemes exist (Terminology's `ESC }` escapes, DomTerm's OSC 72 HTML),
  but they're single-terminal. This supports D-021: a good Kitty/Sixel implementation gets
  tool-driven video "for free", with no decoder dependency in xTerminal.
- **Background images are a solved pattern; animated backgrounds cost more than they look.**
  - Windows Terminal takes `.jpg/.png/.gif` (plus `desktopWallpaper`), stretch mode, alignment
    and opacity.
  - WezTerm has a layered `background` (images, gradients, colours, parallax, hsb). Its animated
    GIF/PNG play only while the window has focus.
  - A static image is one textured quad.
  - An animated GIF forces continuous redraws, and every full-window frame costs about 8 MB of
    RGBA at 1080p.
- **Decoding: use the SkiaSharp that Avalonia already brings.**
  - It's MIT, decodes PNG/JPEG/GIF/WebP through `SKCodec`, and has frame counts.
  - Avalonia 12.2.1 pins SkiaSharp >= 3.119.4. SkiaSharp 4.159.0 went stable only on 2026-12-02.
  - Its net10.0 assembly declares `IsTrimmable=True` and uses `LibraryImport`, per the nupkg.
- **ImageSharp appears to qualify for its Apache-2.0 path but adds friction.** Under the Six
  Labors Split License, software under an open source licence gets Apache-2.0 terms. Apache-2.0
  code may go into GPLv3 projects. Whether a use-conditional grant like this counts as
  GPL-compatible wasn't checked with any authority. Separately, 3.2.0+/4.0.0+ fail
  Release builds of any project that references it directly unless a licence key is present.
  Open-source projects can get assembly-scoped community keys. There's no need for it when Skia
  is already present.
- **Video libraries, for the record:**
  - FFmpeg.AutoGen 9.0.1.1 (MIT bindings; FFmpeg itself is LGPL-2.1+, or GPL-2+ with
    `--enable-gpl`).
  - LibVLCSharp 3.10.2 (LGPL-2.1+; its net10.0 DLL declares `IsAotCompatible=True`).
  - Vortice.MediaFoundation 3.8.3 (MIT, Windows only, missing on Windows N without the Media
    Feature Pack).
  - GirCore.Gst 0.8.1 (MIT bindings, pre-1.0).

  Per the FSF's GPL FAQ matrix, LGPL-2.1, LGPL-3 and GPLv2-or-later code may all be used by a
  GPLv3 program. GPLv2-*only* code may not. FFmpeg builds with `--enable-nonfree` aren't
  redistributable, and codec patents are a separate risk.

## Findings

### 1. Inline image protocols

#### 1.1 Sixel

- **What it is.** It's a DEC (VT340-era) DCS string, `ESC P … q <sixel data> ESC \`. It carries a
  paletted bitmap in 6-pixel-high bands with colour registers. It's simple to decode: a band
  state machine plus palette. The hard parts are cursor placement after the image, scrolling
  behaviour, palette sharing (`CSI ? 1070 h`) and quantisation quality on the encoder side.
  ([XTerm.NET README](https://github.com/tomlm/XTerm.NET),
  [mpv vo docs](https://raw.githubusercontent.com/mpv-player/mpv/master/DOCS/man/vo.rst))
- **Who supports it.** [arewesixelyet.com](https://www.arewesixelyet.com/) (no date on the page;
  newest dated reference August 2026) lists 31 of 55 terminals as supported, including:
  - Windows Terminal from 1.22.10352.0,
  - iTerm2 from 3.3.0,
  - Konsole from 22.04,
  - foot from 1.2.0,
  - mintty from 2.6.0,
  - WezTerm (since 2020),
  - VS Code from 1.80 (image setting must be on),
  - xterm.js (with the image addon),
  - Rio, Contour, mlterm, xterm, tmux (`--enable-sixel`) and Zellij.

  Unsupported: kitty and Ghostty (they use the Kitty protocol instead), Alacritty, GNOME
  Terminal/VTE-based terminals by default, Terminal.app, Warp, PuTTY and conhost.
  Windows Terminal Sixel shipped in 1.22 (August 2024).
  ([WT 1.22 blog](https://devblogs.microsoft.com/commandline/windows-terminal-preview-1-22-release))
- **Known limitations.** Image size must be expressed in pixels, so tools need the cell size in
  pixels. Terminals disagree on padding in the reported pixel size; mpv's docs devote a section
  to this. Sixel has no image IDs or deletion: images are pixels painted into the cell area.
  It's paletted (typically 256 registers), so photos are dithered. It's slow for animation
  because whole frames are re-sent.

#### 1.2 Kitty graphics protocol

The spec is at [sw.kovidgoyal.net/kitty/graphics-protocol](https://sw.kovidgoyal.net/kitty/graphics-protocol/).
The changelog on the page reaches kitty 0.51.1 (2026-11-23).

- **Framing.** `ESC _ G <key=value,…> ; <base64 payload> ESC \` (APC). Base64 chunks are at most
  4096 bytes, `m=1` marks more to come, and only the first chunk carries the full control data.
- **Transmission media (`t`).**
  - `d`: direct, in-band.
  - `f`: a file.
  - `t`: a temp file, which the terminal deletes; the path must contain `tty-graphics-protocol`.
  - `s`: POSIX or Windows shared memory.

  The spec has security rules for file reads: follow symlinks, refuse special files, return one
  generic error.
- **Formats.** RGB (`f=24`), RGBA (`f=32`), PNG (`f=100`). Indexed `f=8`/`f=16` (palette follows
  the terminal colour scheme) arrived in 0.50.0. Optional zlib (`o=z`).
- **Images vs. placements.** Images are transmitted once with an id (`i`) or number (`I`) and
  placed many times (`a=p`, placement id `p`). Placements have:
  - a source rectangle,
  - cell size (`c`, `r`),
  - pixel offsets,
  - `C=1` (don't move the cursor),
  - `z` (negative z draws under text).

  Deletion (`a=d`) has around 20 selectors, by id, cursor, cell, row, column, z or range.
  Lowercase deletes placements; uppercase also frees the data.
- **Animation (0.20.0; composition 0.22.0).**
  - `a=f` transmits frames, which can be partial rectangles over a base frame (`c`), with a gap
    in ms (`z`). A negative gap makes a gapless frame.
  - `a=a` controls playback: `s=1` stop, `s=2` loading (wait at the last frame), `s=3` loop, and
    `v` sets the loop count.
  - `a=c` composes rectangles between frames.
  - The spec explains that the *terminal* times the playback, because client-side timing over
    SSH is unreliable. kitty stores frames on disk with a quota of 5× the image quota.
- **Unicode placeholders (0.28.0).** A virtual placement (`a=p,U=1,c=…,r=…`) is displayed by
  printing U+10EEEE cells. Combining diacritics encode row and column, and the image id goes in
  the foreground colour. Images therefore move with text, survive tmux and pane splits, and work
  in apps that only know how to draw text. Support is detected with `e=T,U=1` (feature queries
  arrived in 0.50.0).
- **Relative placements (0.31.0).** `P`/`Q` set the parent, `H`/`V` offset the child, the
  nesting depth must reach at least 8, and cycles are rejected.
- **Support detection.** Send `a=q` followed by DA1 (`ESC [ c`). If DA1 replies without a query
  reply, the terminal has no support.
- **Who implements it.**
  - The spec lists: Ghostty, Konsole, Warp, wayst, WezTerm, iTerm2, xterm.js, st (patch),
    AbsoluteTelnet and some mobile SSH clients.
  - **Ghostty 1.4.0** (released 2026-10-27) added animation and relative placements and says
    its implementation "now covers 100% of the published specification", which it claims is a
    first outside kitty. Unicode placeholders were already supported.
    ([release notes](https://ghostty.org/docs/install/release-notes/1-4-0))
  - **Konsole's** original merge request implemented a "kitty-based protocol that does not
    support animation or transfer modes other than direct". Yazi uses the "old" (non-placeholder)
    Kitty path for it.
    ([Konsole MR 594](https://invent.kde.org/utilities/konsole/-/merge_requests/594),
    [yazi docs](https://yazi-rs.github.io/docs/image-preview/))
  - **WezTerm** tracks Kitty support in [#986](https://github.com/wezterm/wezterm/issues/986).
    It's enabled with `enable_kitty_graphics=true`. The issue lists animation, shared memory and
    placeholders as work items, and notes that placements are mapped to cells at placement time,
    unlike the spec. That option's doc page returned 404 and the option isn't in the config index,
    so its default and exact coverage are **not verified**.
  - The **xterm.js** image addon calls its Kitty support "WIP"/alpha.
    ([addon README](https://github.com/xtermjs/xterm.js/tree/master/addons/addon-image))
  - **Windows Terminal: not yet, but now being explored.**
    [#17309](https://github.com/microsoft/terminal/issues/17309) was closed in May 2024 as a
    duplicate of [#8389](https://github.com/microsoft/terminal/issues/8389).
    - #8389 was closed "won't fix" on 2020-11-24, with DHowett saying they'd "rather we not plan
      support for a third graphics protocol when we don't even support one".
    - j4james (2021) noted it would first need images to propagate over ConPTY.
    - The issue is open again. On 2026-08-01 lhecker wrote "As we're experimenting with
      implementing support for this", while calling the spec "incredibly complex". The comment
      was pinned and the thread locked on 2026-08-31, and an `In-PR` label was added on
      2026-11-03.
    - No PR or release was confirmed, and the reopen event wasn't seen.

    If Windows Terminal ships Kitty graphics, ConPTY will very likely need to pass APC. That
    bears directly on §1.4. This is inference, not verified.

#### 1.3 iTerm2 Inline Images Protocol (IIP)

The spec is at [iterm2.com/documentation-images.html](https://iterm2.com/documentation-images.html).

- **Framing.** `ESC ] 1337 ; File=[args] : <base64 file> BEL` (or ST). The arguments are:
  - `name` (base64),
  - `size`,
  - `width`/`height` (`N` cells, `Npx`, `N%`, `auto`),
  - `preserveAspectRatio`,
  - `inline=1`.

  With `inline=0` the file is *downloaded* (to Downloads in iTerm2).
- **Multipart (3.5+).** `MultipartFile=…`, then `FilePart=…` chunks, then `FileEnd`. Needed for
  tmux; iTerm2 caps a sequence at 1,048,576 bytes.
- **Payload is a whole file** (PNG, JPEG, GIF, PDF, etc.), decoded by the terminal. iTerm2 plays
  animated GIFs (since 2.9.20150512). That makes it the simplest protocol for tools, and the
  heaviest for the terminal, which needs a general image decoder.
- **No formal spec beyond iTerm2's page.** There's no ID, deletion or z-order model.
- **Who supports it.**
  - iTerm2, WezTerm (`wezterm imgcat`, plus a `doNotMoveCursor=1` extension), VS Code/xterm.js
    (image addon: PNG, JPEG, GIF, QOI, WebP, AVIF; "No animation support"), Tabby, Warp, Bobcat
    and mintty (OSC 1337 `File=` is listed in
    [mintty's CtrlSeqs](https://github.com/mintty/mintty/wiki/CtrlSeqs)).
  - Konsole supports it per a KDE bug report.
  - Rio renders it at wrong sizes, per yazi.

  ([WezTerm imgcat](https://wezterm.org/imgcat.html),
  [xterm.js addon](https://github.com/xtermjs/xterm.js/tree/master/addons/addon-image),
  [yazi](https://yazi-rs.github.io/docs/image-preview/),
  [KDE bug 498207](https://bugs.kde.org/show_bug.cgi?id=498207))

#### 1.4 The Windows/ConPTY problem (critical for D-003)

Programs on Windows write to a console, and ConPTY re-encodes what reaches our PTY. Evidence:

- **Sixel: works with a new enough ConPTY.**
  - WezTerm's maintainer (January 2024) said sixel needs to avoid conpty. In February 2025, users
    confirmed sixel prints once `conpty.dll` and `OpenConsole.exe` are replaced with the Windows
    Terminal 1.22 versions; fixed in nightly.
    ([wezterm#1236](https://github.com/wezterm/wezterm/issues/1236))
  - A termiHub issue (October 2026) says the inbox ConPTY strips Sixel DCS, while the
    sideloaded `Microsoft.Windows.Console.ConPTY` passes it unchanged. They fixed it by bundling
    `conpty.dll` and `OpenConsole.exe`.
    ([termiHub#4121](https://github.com/armaxri/termiHub/issues/4121))
- **iTerm2 OSC 1337: mostly passes.** Wez said it "can mostly squeeze through conpty" (January 2024).
  ([wezterm#1236](https://github.com/wezterm/wezterm/issues/1236))
- **Kitty APC: conflicting.**
  - A wintty umbrella issue (opened 2026-04-16) says APC is "consumed by conhost's state machine"
    and not forwarded in any shipping build, even with bundled ConPTY. It says
    microsoft/terminal PR #17510 forwards recognised VT and #17741 fixes DCS, but neither covers
    APC.
  - It proposes bypassing ConPTY entirely for VT-native children (pwsh, WSL, ssh) with raw pipes.
    ([wintty#263](https://github.com/deblasis/wintty/issues/263))
  - WezTerm's Kitty-on-Windows issue #1673 is reported as still open.
  - Against that, a user in wezterm#1236 (2025-02-17) said "sixel and kitty image support" worked
    on Windows 11 with a nightly build.

  **Not verified either way.**
- **Pixel size.** Windows terminals can't answer the Unix `TIOCGWINSZ` pixel fields, so tools
  such as yazi fall back to configured maximum sizes.
  ([yazi](https://yazi-rs.github.io/docs/image-preview/)) A terminal can still answer XTWINOPS
  pixel queries (`CSI 14 t` / `CSI 16 t`) in-band. Whether those queries and replies traverse
  ConPTY intact is part of the same spike.
- **SSH sessions** (no ConPTY in the path if we host the SSH client ourselves, as `wezterm ssh`
  does) don't have this problem. Neither do macOS or Linux.

#### 1.5 Tools that emit these protocols

| Tool | Output | Licence | Latest seen | Notes |
| --- | --- | --- | --- | --- |
| [chafa](https://github.com/hpjansson/chafa) | Sixel, Kitty, iTerm2, Unicode symbols | LGPL-3.0+ | 1.18.3 (2026-09-23, [NEWS](https://raw.githubusercontent.com/hpjansson/chafa/master/NEWS)) | Animated GIF. 1.18.1 added `--probe-mode`. It picks a protocol per terminal (e.g. Kitty for Ghostty and Warp) and size-corrects for Windows Terminal. |
| [timg](https://github.com/hzeller/timg) | Kitty, iTerm2, Sixel, half/quarter blocks | GPL-2.0 | 1.6.3 (CMakeLists; release date shown only as "27 Sep", year not verified) | Plays **video** via libavcodec/libavformat and animated GIF. `TIMG_ALLOW_FRAME_SKIP` exists for slow links. |
| [viu](https://github.com/atanunq/viu) | Kitty, iTerm2, half blocks; Sixel experimental | MIT | not verified | Animated GIF (loops; `-f` frame rate). |
| [yazi](https://yazi-rs.github.io/docs/image-preview/) | Kitty placeholders, Kitty old, IIP, Sixel, chafa fallback | MIT ([LICENSE](https://raw.githubusercontent.com/sxyazi/yazi/main/LICENSE)) | n/a | Docs say it picks the protocol from `$TERM`, `$TERM_PROGRAM` and `$XDG_SESSION_TYPE` (whether it also probes isn't stated). |
| mpv `--vo=kitty/sixel/tct` | Kitty, Sixel (via libsixel), half blocks | GPLv2+ by default; LGPLv2.1+ when built with `-Dgpl=false` ([Copyright](https://raw.githubusercontent.com/mpv-player/mpv/master/Copyright)) | master docs | Video in the terminal (see §2). |
| `kitten icat` (kitty), `imgcat` (iTerm2/WezTerm) | Kitty / IIP | GPL-3.0 ([kitty LICENSE](https://raw.githubusercontent.com/kovidgoyal/kitty/master/LICENSE)) / GPL-2.0 ([iTerm2 LICENSE](https://raw.githubusercontent.com/gnachman/iTerm2/master/LICENSE)) | n/a | Reference emitters for each protocol. |

#### 1.6 Implementation complexity (relative, for an engine we write or extend)

- **Sixel:** low to medium.
  - Decoder: a band and palette state machine.
  - Storage: pixels painted into line-anchored strips, scrolled with text.
  - Most effort goes into cursor-placement and scrolling conformance.
- **iTerm2 IIP:** low protocol effort, but it needs a full image decoder (PNG/JPEG/GIF/WebP),
  animated GIF playback if we want parity with iTerm2, and multipart assembly. It's also a
  security surface: arbitrary file formats in, plus the `inline=0` "download a file" behaviour.
- **Kitty:** high.
  - It needs an image registry, a placement model independent of cells, z-ordered composition,
    about 20 delete selectors, animation frames with composition and a playback clock, and
    placeholders tied to the cell grid.
  - Quotas and eviction are needed.
  - File, temp-file and shm transmission are a local-only optimisation with path-security rules.
- **XTerm.NET** (candidate engine, Q-011) already implements all three. Per its README:
  - Kitty actions t/T/p/d/q/f/a/c, chunking, zlib, PNG including interlaced, placeholders and
    z-index.
  - Direct transmission only.
  - `MaxImageBytes` 64 MB and `MaxImageRegistryBytes` 32 MB budgets, and `MaxSixelPixels` 4 M.
  - Renderer access via `line.Sixel.CopyPixelsTo` (BGRA, straight alpha) and `line.Placements`
    / `TerminalImage.CurrentPixels`, with a `FrameSerial` for re-upload.
  - Host-driven `AdvanceAnimations(elapsed)` and `HasRunningAnimations()`.

  The README doesn't say how PNG is decoded, and doesn't mention GIF.
  ([XTerm.NET](https://github.com/tomlm/XTerm.NET))
- **libghostty-vt** exposes Kitty graphics state and queries per `terminal-core.md`. Its Sixel
  and IIP handling was not checked (Ghostty itself doesn't do Sixel).

### 2. Video in terminals (dropped by D-021; kept as evidence)

- **There's no cross-terminal standard or active proposal** that this search found.
  - Terminology (EFL) has played inline video since about 2013 via its own `ESC }` … NUL escapes
    (`tycat`), with mute options in its man page (1.14.0).
    ([terminology(1)](https://man.archlinux.org/man/terminology.1.en))
  - DomTerm accepts sanitised HTML via `OSC 72`; whether `<video>` is allowed wasn't confirmed.
    ([DomTerm](https://domterm.org/Wire-byte-protocol.html))
  - mxtty/TTYphoon (GPL-2.0, "very alpha") has rich-content APC/OSC 1701 commands but no video.
    ([mxtty](https://github.com/lmorg/mxtty))
  - A product called Vivido advertises GPU video with a side-channel "Vivid Protocol". Its page
    gave no details, so **not verified**. ([vivido.dev](https://vivido.dev/))
- **How mpv does it** (from the [master `vo.rst`](https://raw.githubusercontent.com/mpv-player/mpv/master/DOCS/man/vo.rst)):
  - **`--vo=kitty`** re-transmits every decoded frame as a Kitty image. It was tested with kitty
    and Konsole.
    - `--vo-kitty-use-shm=yes` sends frames via shared memory, "much faster than sending the
      data as escape codes", but local-only and "not implemented on Windows".
    - Multiplexer passthrough is available for tmux and screen.
  - **`--vo=sixel`** quantises each frame with libsixel (selectable dithering). It needs cell
    and pixel sizes and warns about padding differences.
  - **`--vo=tct`** writes true-colour half-blocks.
  - All three suggest `--profile=sw-fast` for "decent performance".
- **timg** decodes with libavcodec/libavformat and emits Kitty, iTerm2 or Sixel frames, with
  optional frame skipping to keep pace.
- **Consequence.** With good Kitty/Sixel throughput, xTerminal shows terminal video from these
  tools with no decoder of its own. If XTerm.NET is adopted (Q-011), it refuses shm, so mpv's fast path won't
  apply; base64-in-band will be bandwidth-bound.

### 3. Background images, GIFs (and video)

- **Windows Terminal**
  ([profile appearance docs](https://learn.microsoft.com/en-us/windows/terminal/customize-settings/profile-appearance),
  updated 2025-08-21):
  - `backgroundImage` takes a `.jpg/.png/.gif` path or `"desktopWallpaper"`.
  - `backgroundImageStretchMode` (`none`/`fill`/`uniform`/`uniformToFill`), alignment (9
    positions) and `backgroundImageOpacity` 0–1.
  - Per-profile settings and `unfocusedAppearance` overrides.
  - 1.24 allows paths relative to `settings.json`.
  - Experimental HLSL pixel shaders (`experimental.pixelShaderPath`) plus a shader image in
    texture `t1`, and `retroTerminalEffect`.
  - GIF backgrounds animate according to community posts (How-To Geek, Hanselman); the official
    page only lists `.gif` as accepted. **Animation not verified from official docs.**
- **WezTerm `background`**
  ([docs](https://wezterm.org/config/lua/config/background.html), since 20220624):
  - An ordered stack of layers: `File` (PNG, JPEG, GIF, BMP, ICO, TIFF, …), `Gradient` or
    `Color`.
  - Per-layer options:
    - `attachment` (Fixed, Scroll, or Parallax=n),
    - `repeat_x/y`,
    - alignment and offsets,
    - `width`/`height` (Cover, Contain, px, %, cells),
    - `hsb`, `opacity`.
  - **Animated GIF/PNG play only while the window has focus**, and there's a per-layer `speed`.
  - `animation_fps` (default 10) covers cursor and bell easing. Its docs note that higher values
    raise GPU utilisation, and recommend `1` for software rendering.
    ([animation_fps](https://wezterm.org/config/lua/config/animation_fps.html))
- **GPU and CPU cost (analysis; not from a source).**
  - A static background is one texture plus one alpha-blended quad per frame. That's negligible,
    and only redrawn when the terminal redraws anyway.
  - An animated background forces a redraw at the GIF's frame rate even when the terminal is
    idle. Every redraw recomposites the grid (or a cached grid layer), which hurts battery and
    "idle" behaviour.
  - Memory is the bigger trap. One 1920×1080 RGBA frame is about 7.9 MiB, so pre-decoding a
    60-frame full-screen GIF to textures is about 475 MiB. That is three times D-022's
    150 MB idle target.
  - **Mitigations:**
    - Decode frames on demand (stream from the codec), or downscale to the viewport first.
    - Cap the FPS.
    - Pause when unfocused or occluded (WezTerm's rule) and under "reduce motion".
  - In D-014's "Glass" mode, blur plus an animated background compounds the cost.
- Background video was dropped (D-021). If it were revived, it would need hardware decode
  (D3D11VA, VideoToolbox, VA-API) into a GPU texture shared with Avalonia's compositor, as
  `ui-rendering.md` notes.

### 4. .NET decoding libraries

#### 4.1 Still images and GIF animation

- **SkiaSharp** (MIT): [NuGet](https://www.nuget.org/packages/SkiaSharp).
  - 3.x line: 3.119.x. Avalonia.Skia 12.2.1 (2026-12-01) depends on SkiaSharp >= 3.119.4.
    ([Avalonia.Skia](https://www.nuget.org/packages/Avalonia.Skia))
  - 4.x: 4.159.0 stable since 2026-12-02 (rc.2 on 2026-11-27). D-013 already says to avoid
    SkiaSharp 4 until Avalonia ships on it.
  - 3.0 modernised interop to function pointers and `LibraryImport`.
    ([3.0 notes](https://mono.github.io/SkiaSharp/docs/releases/3.0.0.html))
  - **The 3.119.4 nupkg's `net10.0/SkiaSharp.dll` carries `[AssemblyMetadata("IsTrimmable",
    "True")]`** and references `LibraryImportAttribute`. The Apple-platform DLLs also reference
    `DisableRuntimeMarshalling`. I inspected the package
    ([nupkg](https://api.nuget.org/v3-flatcontainer/skiasharp/3.119.4/skiasharp.3.119.4.nupkg));
    NativeAOT itself was not tested.
  - `SKCodec` exposes `FrameCount` (0 for single-frame images). It "may require reading through
    the stream", so later decodes may need a rewind.
    ([API](https://learn.microsoft.com/en-us/dotnet/api/skiasharp.skcodec.framecount))
  - Skia decodes GIF and WebP, and SkiaSharp exposes frame info and repetition count. I only
    confirmed `FrameCount` in this session. **Per-frame decode API details and APNG support are
    not verified.**
- **SixLabors.ImageSharp** (pure managed):
  [NuGet](https://www.nuget.org/packages/SixLabors.ImageSharp) 4.1.4 (2026-11-24), net8.0, about
  348M total downloads.
  - Licence: **Six Labors Split License 1.0**. Apache-2.0 applies if you use it in "software
    licensed under an open source or source-available license", as a transitive dependency, or
    if you're under USD 1M revenue or a non-profit. Otherwise a commercial licence is required.
    ([LICENSE](https://github.com/SixLabors/ImageSharp/blob/main/LICENSE))
  - **New enforcement:** projects that reference it directly "require a valid Six Labors license
    key at build time" from 3.2.0 and 4.0.0. Open-source projects can apply for community keys
    scoped to exact `AssemblyName`s, which "can be committed to a public repo" so contributors
    can build.
    ([docs](https://docs.sixlabors.com/articles/imagesharp/))
  - Users hit this as a broken Dependabot upgrade (May 2026).
    ([discussion #3129](https://github.com/SixLabors/ImageSharp/discussions/3129))
  - The nupkg's ([4.1.4](https://api.nuget.org/v3-flatcontainer/sixlabors.imagesharp/4.1.4/sixlabors.imagesharp.4.1.4.nupkg))
    `build/SixLabors.ImageSharp.targets` runs `ValidateLicenseTask` before
    `CoreCompile`, with `ContinueOnError` only for Debug configurations. Release builds without a
    key fail. I inspected the package.
  - Its net8.0 DLL declares `IsTrimmable=True` (nupkg).
  - Decodes animated GIF, WebP and PNG frames (general knowledge, not re-verified here).
- **StbImageSharp** 2.30.16 (2026-08-08): Unlicense OR MIT, a C# port of stb_image, no
  dependencies. Animated GIF support not verified.
  ([NuGet](https://www.nuget.org/packages/StbImageSharp))
- **Magick.NET** 15.1.1 (2026-11-25): Apache-2.0, ImageMagick native, a 97 MB nupkg. Overkill
  for us. ([NuGet](https://www.nuget.org/packages/Magick.NET-Q8-AnyCPU))
- **Avalonia GIF controls.** Avalonia.Labs.Gif 11.2.0 (2024-10-20; not updated for 12) and
  AnimatedImage.Avalonia (GIF, APNG, WebP). These are UI controls, not a fit for the terminal
  grid, though they may be usable for panels. Not evaluated in depth.
  ([Avalonia.Labs.Gif](https://packages.nuget.org/packages/Avalonia.Labs.Gif),
  [AnimatedImage.Avalonia](https://www.nuget.org/packages/AnimatedImage.Avalonia))

#### 4.2 Video (dropped by D-021; for the record)

- **FFmpeg.AutoGen**: [NuGet](https://www.nuget.org/packages/FFmpeg.AutoGen) 9.0.1.1
  (2026-08-16).
  - The bindings are **MIT** (changed from LGPL); FFmpeg binaries keep their own licences.
  - Package versions track FFmpeg (9.0.1).
  - Variants:
    - `Bindings.DynamicallyLoaded` (lazy runtime loading),
    - `Bindings.DynamicallyLinked` (DllImport),
    - `Bindings.StaticallyLinked` (iOS).
  - The main net8.0 DLL uses `Marshal.GetDelegateForFunctionPointer`
    ([nupkg](https://api.nuget.org/v3-flatcontainer/ffmpeg.autogen/9.0.1.1/ffmpeg.autogen.9.0.1.1.nupkg)
    strings) and carries
    no trimming/AOT metadata. **NativeAOT not verified.**
  - FFmpeg upstream's newest major is 9.1 "Gauss" (2026-11-20).
    ([download](https://ffmpeg.org/download.html))
- **FFmpeg licensing** ([legal](https://ffmpeg.org/legal.html)):
  - LGPL-2.1+ by default. `--enable-gpl` parts (e.g. libx264) make the whole build GPL-2+.
  - The checklist says to build without `--enable-nonfree`.
  - LGPL compliance: dynamic linking, ship the exact corresponding source and configure line,
    attribution, don't rename DLLs.
  - Patents (e.g. MPEG LA pools) are a separate risk, which FFmpeg explicitly can't clear.
  - Under GPL-3.0 (D-011), both LGPL and GPL-2+-or-later builds can be used. That follows the
    FSF's [GPL FAQ compatibility matrix](https://www.gnu.org/licenses/gpl-faq.html#AllCompatibility):
    a GPLv3 program may use LGPLv2.1, LGPLv3 and GPLv2-or-later libraries, but not GPLv2-only
    ones. Apache-2.0 code may go into GPLv3 projects
    ([Apache](https://www.apache.org/licenses/GPL-compatibility.html)). Nonfree builds
    aren't distributable.
- **Sdcb.FFmpeg** 7.0.0 (2024-04-16), LGPL-3.0-only, about 69K downloads: stale.
  ([NuGet](https://www.nuget.org/packages/Sdcb.FFmpeg))
- **LibVLCSharp** 3.10.2 (2026-10-13), LGPL-2.1+ (commercial licence also offered); 4.x previews
  are on feedz.io only.
  ([NuGet](https://www.nuget.org/packages/LibVLCSharp))
  - Its **net10.0 DLL declares `IsAotCompatible=True` and `IsTrimmable=True`**
    ([nupkg](https://api.nuget.org/v3-flatcontainer/libvlcsharp/3.10.2/libvlcsharp.3.10.2.nupkg)
    inspection; not run).
  - Native `VideoLAN.LibVLC.Windows` 3.0.24 is 138.5 MB.
  - `LibVLCSharp.Avalonia` 3.10.2 needs Avalonia >= 11.3.13 and uses native control hosting.
    The tracker has airspace/overlay, Wayland and "D3D11 opens a separate window" issues.
    ([issues](https://code.videolan.org/videolan/LibVLCSharp/-/issues/525))
- **MediaPlayer.Controls** 12.2.0 (2026-11-23), MIT, Avalonia 12.2.0+. It claims GPU playback
  inside the Avalonia compositor (no airspace gap), with native or FFmpeg/LibVLC backends.
  It has about 905 total downloads, so its maturity is unproven.
  ([NuGet](https://www.nuget.org/packages/MediaPlayer.Controls),
  [docs](https://wieslawsoltes.github.io/MediaPlayer))
- **Flyleaf** (LGPL-3.0): FFmpeg + Direct3D 11 via Vortice. **Windows only** (WPF/WinUI); no
  Avalonia. ([repo](https://github.com/SuRGeoNix/Flyleaf))
- **Platform APIs:**
  - **Media Foundation** via Vortice.MediaFoundation 3.8.3 (MIT, 2026-03-04, net8/9/10). AOT
    not documented. Windows **N** editions lack Media Foundation and the H.264/H.265/AAC codecs
    unless the Media Feature Pack is installed.
    ([NuGet](https://www.nuget.org/packages/Vortice.MediaFoundation),
    [MS support](https://support.microsoft.com/en-us/windows/media-feature-pack-for-windows-n-8622b390-4ce6-43c9-9b42-549e5328e407))
  - **AVFoundation** needs either the `net10.0-macos` TFM (full Apple bindings, but builds must
    run on macOS and lose Avalonia's cross-compile) or hand-written Objective-C interop. Avalonia
    itself doesn't use the macOS workload.
    ([Avalonia macOS guide](https://docs.avaloniaui.net/docs/platform-specific-guides/macos))
  - **GStreamer** via GirCore.Gst-1.0 0.8.1 (MIT bindings, 2026-07-12; 0.9.0-preview.2
    2026-11-26; "early development"). GStreamer is LGPL, with patent-encumbered codecs in
    "ugly". The FSF advises unmodified GPL apps not to accommodate non-free plugins.
    ([NuGet](https://www.nuget.org/packages/GirCore.Gst-1.0),
    [GStreamer licensing](https://gstreamer.freedesktop.org/documentation/frequently-asked-questions/licensing.html))

## Options compared

### Inline image protocols

| Option | Platforms (terminals) | Passes Windows ConPTY? | Licence / spec | Maturity / activity | Notes |
| --- | --- | --- | --- | --- | --- |
| **Sixel** | ~31 terminals incl. Windows Terminal 1.22+, iTerm2, WezTerm, Konsole, foot, mintty, VS Code; not kitty/Ghostty/Alacritty/Warp | Yes with bundled ConPTY (WT 1.22-era); inbox on older Windows strips it | DEC legacy; de facto spec (xterm, VT340 docs) | Stable, widely emitted (chafa, timg, mpv, yazi) | Paletted; no IDs or deletion; size in pixels; the only protocol Windows Terminal supports |
| **Kitty graphics** | kitty, Ghostty (100% as of 1.4.0), Konsole (subset), WezTerm (partial, opt-in), iTerm2, Warp, xterm.js (alpha); **not** Windows Terminal yet (being explored, #8389 `In-PR`) | Conflicting reports (APC consumed vs. working); **spike needed** | Open spec on kitty's site | Very active (features through 0.50/0.51, 2026) | Richest: IDs, z-order, animation, placeholders, queries. Most work to implement. |
| **iTerm2 IIP (OSC 1337)** | iTerm2, WezTerm, VS Code/xterm.js, Tabby, Warp, Bobcat, mintty, Konsole | "Mostly" yes (OSC) | Documented by iTerm2 only | Stable; multipart added in 3.5 | Simplest for tools; terminal needs a full decoder; `inline=0` means file download (security) |
| Terminology `ESC }`, DomTerm OSC 72, TTYphoon | Single terminal each | Unknown | Bespoke | Niche | Not worth supporting |

### .NET decoders

| Option | Platforms | NativeAOT compatible? | Licence | Maturity / activity | Notes |
| --- | --- | --- | --- | --- | --- |
| **SkiaSharp 3.119.x** (via Avalonia) | Win/macOS/Linux (+mobile, wasm) | `IsTrimmable=True`, `LibraryImport` (nupkg); AOT not tested here | MIT (Skia: BSD-style, [LICENSE](https://raw.githubusercontent.com/google/skia/main/LICENSE)) | Very active; 4.159.0 stable 2026-12-02 | Already a dependency (D-013). PNG/JPEG/GIF/WebP; `SKCodec` multi-frame |
| SixLabors.ImageSharp 4.1.4 | Any .NET 8+ | `IsTrimmable=True` (nupkg); AOT not verified | Split License (Apache-2.0 for OSS) + **build-time key** | Very active (2026-11-24) | Pure managed, good GIF/WebP frames; key friction for forks and Release builds |
| StbImageSharp 2.30.16 | Any | Not verified (pure managed, no deps) | Unlicense/MIT | 2026-08-08 | Minimal; GIF animation not verified |
| Magick.NET 15.1.1 | Win/macOS/Linux | Not verified | Apache-2.0 | Active (2026-11-25) | 97 MB; overkill |
| FFmpeg.AutoGen 9.0.1.1 (video) | Win/macOS/Linux (bring your own FFmpeg) | Not verified (delegate marshalling in main pkg) | MIT bindings; FFmpeg LGPL-2.1+/GPL-2+ | Active (2026-08-16) | Most flexible; source-distribution duties; codec patents |
| LibVLCSharp 3.10.2 (video) | Win/macOS/Linux/mobile | `IsAotCompatible=True` (net10.0 DLL); not tested | LGPL-2.1+ | Active (2026-10-13) | 138 MB native on Windows; Avalonia view has airspace issues |
| MediaPlayer.Controls 12.2.0 (video) | Avalonia 12 | Not verified | MIT (+ LibVLCSharp LGPL dep) | New (~905 downloads) | Composited GPU path; unproven |
| Vortice.MediaFoundation 3.8.3 (video) | Windows only | Not verified | MIT | 2026-03-04 | Not on Windows N without the Media Feature Pack |
| GirCore.Gst-1.0 0.8.1 (video) | Linux mainly (GStreamer installed) | Not verified | MIT bindings; GStreamer LGPL | Pre-1.0 | Linux path if video ever returns |

## Implications for the design

1. **Q-012 scope is images and GIFs (D-021 stands).** Nothing found weakens D-021. No video
   protocol exists, and terminal video players already work over Kitty/Sixel with their own
   decoders. Supporting the image protocols well is how xTerminal "plays video".
2. **Support all three protocols in the engine.**
   - On Windows, Sixel and iTerm2 are the ones that reach us; Sixel is what tools emit for
     Windows Terminal.
   - Kitty is what Ghostty/kitty-targeting tools emit on macOS, Linux and over SSH.
   - With XTerm.NET (Q-011) this is mostly integration. With libghostty-vt only Kitty was shown
     here, so Sixel and IIP would need checking or our own code.
3. **Make the ConPTY image spike a gating task for Windows.** It extends the `terminal-core.md`
   spike. Use the bundled `Microsoft.Windows.Console.ConPTY` and test:
   - Sixel DCS, OSC 1337 (including multipart) and Kitty APC (direct, chunked),
   - XTWINOPS `CSI 14/16 t` and DA1 round trips,
   - Kitty `a=q` query replies.

   Also watch microsoft/terminal #8389 (Kitty graphics "experimenting", `In-PR` since
   2026-11-03). Windows Terminal shipping Kitty would likely bring APC passthrough to ConPTY,
   which turns the Windows Kitty problem into a ConPTY-version requirement.
   If APC is consumed, options are:
   - (a) accept no Kitty for local Windows sessions,
   - (b) a ConPTY bypass for VT-native children (pwsh, WSL, ssh), as wintty proposes, with its
     own risks,
   - (c) our own SSH/WSL transport that skips ConPTY, as `wezterm ssh` does.
4. **Be detectable.** Tools pick protocols by `TERM_PROGRAM`/`TERM` tables (yazi) or by probing
   (chafa `--probe-mode`, kitty `a=q` + DA1). xTerminal should:
   - advertise Sixel in DA1,
   - answer Kitty queries, XTWINOPS pixel-size queries and XTVERSION,
   - set `TERM_PROGRAM`.

   Expect to upstream small detection patches to chafa, yazi and timg once there's a release.
5. **Renderer contract (D-013).**
   - Decoded BGRA goes into GPU textures (Skia `SKImage`), keyed by image id and frame serial.
   - Draw the passes in order: negative z, then cell backgrounds, then text, then positive z.
   - Run an animation clock only while `HasRunningAnimations()`.
   - Pause animations in hidden tabs and unfocused windows and under reduce-motion (Q-033).
   - Cap texture memory alongside the engine's byte budgets, and count images toward the
     D-022 memory target.
6. **Decoder choice: SkiaSharp, no new dependency.** Use the Skia that Avalonia pins (3.119.x) for
   iTerm2 payloads, PNG via Kitty, and background images and GIFs. Don't add ImageSharp: its
   licence terms appear to give us the Apache-2.0 path, but the build-time key adds contributor and fork friction for
   no gain. Verify that XTerm.NET's OSC 1337 path animates GIFs; if not, xTerminal decodes the
   GIF frames itself with `SKCodec`.
7. **Background images and GIFs (R-014).** Model it on WezTerm's layer stack: image, gradient,
   colour, opacity, fit and alignment, optional parallax, per-profile and unfocused overrides
   like Windows Terminal. For animated GIF backgrounds:
   - stream frames instead of pre-decoding them (memory),
   - downscale to the viewport,
   - play only while focused, with an FPS cap,
   - fall back to the first frame in Performance mode if measurements show input-latency impact
     (D-014, D-022).
8. **Security (Q-034).**
   - Size and pixel caps before decode (decompression bombs).
   - Refuse Kitty file/temp/shm transmission (XTerm.NET already does).
   - Never honour OSC 1337 `inline=0` as a silent file download; prompt or disable it.
   - Strip image sequences from text sent to the AI and from saved scrollback, or cap them.
9. **Licensing (D-011).** The image path (SkiaSharp MIT, Skia BSD-style) only needs attribution
   notices. Avoid GPLv2-*only* components (e.g. bundling timg or iTerm2 code), which the GPL FAQ
   matrix marks incompatible with GPLv3. Running them as external tools is fine. If video is
   ever revived, prefer an LGPL FFmpeg build loaded dynamically, with source-offer duties, or
   LibVLC. Never use `--enable-nonfree`. Treat H.264/HEVC patents separately from copyright.

## Uncertainties

- **ConPTY and Kitty APC:** directly conflicting community reports, and no Microsoft primary
  source found. The same goes for whether XTWINOPS pixel queries and DA1 replies survive ConPTY.
  Needs an empirical test with `Microsoft.Windows.Console.ConPTY` 1.25.x.
- **XTerm.NET:**
  - GIF and animation handling for OSC 1337 isn't documented.
  - The README doesn't say how PNG/JPEG are decoded (a built-in decoder or a dependency?).
  - Sixel/Kitty throughput and NativeAOT behaviour are untested.
- **WezTerm Kitty support:** the doc page for `enable_kitty_graphics` returned 404. Default value
  and feature coverage are not verified; only issue #986 was read.
- **Konsole:** the Kitty subset and placeholder support are based on the original merge request.
  Current behaviour is not verified.
- **Windows Terminal animated GIF backgrounds:** only community sources; the official docs just
  list `.gif` as accepted.
- **SkiaSharp:** the per-frame GIF/WebP decode API and APNG support were not re-verified this
  session (only `FrameCount`). NativeAOT was not tested for any library. `IsTrimmable`/
  `IsAotCompatible` values come from assembly metadata in the nupkgs, which is a declaration,
  not a test.
- **Release dates without years:** timg's release page showed "27 Sep" for 1.6.3 with no year. viu
  and Flyleaf versions were not determined.
- **Third-party compatibility tables:** a terminfo-dev Kitty table was found but discarded as
  internally inconsistent. arewesixelyet.com carries no last-updated date.
- **Vivido** and its "Vivid Protocol": nothing verifiable beyond a tagline.
- **ImageSharp licence fit:** whether the Six Labors Split License's use-conditional Apache-2.0
  grant is GPL-3.0-compatible wasn't checked against the FSF or any other authority. Only
  Apache-2.0 itself was.
- **Windows Terminal Kitty work:** the `In-PR` label and the "experimenting" comment were seen.
  The PR itself, its scope (and whether it includes ConPTY APC passthrough) and any release
  target were not found.
- **ImageSharp community keys:** how forks with different assembly names are handled isn't stated.
  This is moot if we don't adopt ImageSharp.

## Fact-check notes

Fact-check pass on 2026-12-03, limited to the licence and dependency claims that affect
architecture. The ffmpeg.org and Six Labors docs pages were read through a summarising fetch tool
("page summary"). The licence files and nupkgs were read directly.

**Confirmed**
- **FFmpeg licensing.** FFmpeg is LGPL-2.1-or-later, and optional parts are GPL-2-or-later; "If
  those parts get used the GPL applies to all of FFmpeg" (this sentence was grepped from the raw
  HTML). The checklist asks for dynamic linking,
  shipping matching source and a configure-line text file, and avoiding GPL libraries such as
  libx264 when targeting LGPL. Patent issues are explicitly not cleared, and MPEG LA is named
  ([legal](https://ffmpeg.org/legal.html), page summary). The file's GPL-3.0 (D-011) analysis says
  a GPLv3 app can use both LGPL-2.1+ and GPL-2+ FFmpeg builds. That rests on the FSF compatibility
  matrix (FAQ #AllCompatibility), which this pass saw only on a third-party mirror
  ([gpl-faq mirror](https://www.southampton.ac.uk/~qs2g22/mirror/www.gnu.org/licenses/gpl-faq.html),
  page dated 2026-01-13). The matrix table cells were not re-read cell by cell. Patents remain a
  separate risk.
- **FFmpeg.AutoGen 9.0.1.1.** Published 2026-08-16. `LICENSE.txt` inside the nupkg is the MIT
  License (© 2025 Ruslan Balanukhin). The package has no dependencies and targets net8.0,
  netstandard2.0 and netstandard2.1. The earlier LGPL licensing was not re-checked.
- **ImageSharp.**
  - **Licence.** The `LICENSE` file is the "Six Labors Split License Version 1.0, June 2022". It
    gives Apache-2.0 terms when "consuming the Work in for use in software licensed under an Open
    Source or Source Available license" ([LICENSE](https://raw.githubusercontent.com/SixLabors/ImageSharp/main/LICENSE)).
  - **Licence keys.** Build-time keys apply from 3.2.0/4.0.0, to direct dependencies only.
    Assembly-scoped community keys "can be committed to a public repository"
    ([docs](https://docs.sixlabors.com/articles/imagesharp/), page summary).
  - **Latest release.** 4.1.4, published 2026-11-24.
- **SkiaSharp and Avalonia.Skia.** Avalonia.Skia 12.2.1 (2026-12-01) depends on SkiaSharp
  `[3.119.4, )`. SkiaSharp 4.159.0 was published 2026-12-02.

**Not re-checked in this pass:**
- the Kitty graphics protocol changelog;
- Ghostty 1.4.0 release notes;
- arewesixelyet;
- Windows Terminal issue #8389;
- ConPTY Sixel/Kitty passthrough reports;
- mpv VO docs;
- XTerm.NET image budgets;
- SkiaSharp 3.119.4 `IsTrimmable`;
- WezTerm and Windows Terminal background-image docs.
