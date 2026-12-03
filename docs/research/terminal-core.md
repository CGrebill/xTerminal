# Terminal core: PTY and VT emulation in .NET

Checked: 2026-12-03

> Research input for Q-011 (VT parser and emulation core: build, port or adopt?), with knock-on
> effects for D-001 (needs PTY hosting and a full VT emulator), D-003 (Windows first, PTY behind an
> interface), D-005 (R2R, keep components AOT-friendly), D-006/Q-032 (licence; the owner has since
> chosen GPL-3.0) and D-007 (the core must be a UI-independent library). Findings are evidence, not
> decisions. Facts come from NuGet pages, official docs and project READMEs as of the check date.
> GitHub API access was not available in this session, so star counts and commit dates come from
> rendered GitHub pages and may be approximate. "Not verified" means exactly that.

## Summary

- **Windows PTY: use ConPTY, and bundle the out-of-band build.** `CreatePseudoConsole` has been in
  kernel32 since Windows 10 1809. Microsoft also ships `conpty.dll` plus `OpenConsole.exe` as the
  MIT-licensed NuGet package `Microsoft.Windows.Console.ConPTY`: stable 1.25.261109001 (2026-11-11),
  preview 1.26.261109003-preview (2026-11-11). The inbox conhost only gets fixes with OS feature
  updates. The bundled one carries the rewritten "ConPTY v2" from Windows Terminal 1.22 (faster,
  fewer reflow bugs) and lets an app pin a tested version.
  ([NuGet](https://www.nuget.org/packages/Microsoft.Windows.Console.ConPTY),
  [WT 1.22 blog](https://devblogs.microsoft.com/commandline/windows-terminal-preview-1-22-release),
  [terminal#17608](https://github.com/microsoft/terminal/discussions/17608))
- **Cross-platform PTY: Porta.Pty is the clear adopt candidate.** MIT, v2.2.4 (2026-11-09),
  net10.0. It wraps ConPTY (out-of-band first, inbox as fallback) on Windows. On Linux and macOS it
  uses a bundled native C shim (`libporta_pty`; linux-x64/arm64, osx-x64/arm64) that does
  `forkpty`+`exec` in native code. Interop is source-generated and it works under `PublishAot`.
  It has about 394K downloads, but it is effectively one maintainer.
  ([NuGet](https://www.nuget.org/packages/Porta.Pty), [repo](https://github.com/tomlm/Porta.Pty))
- **The older .NET PTY libraries are stale.** Microsoft's `vs-pty.net` (Pty.Net, MIT) last
  committed in May 2024 and uses winpty before Windows 1809. Quick.PtyNet targets netstandard2.0 only,
  depends on a WinPty package and states no licence on NuGet. XtermSharp's last commit is from 2020.
  VtNetCore is unlisted and unmaintained since 2019.
- **There are now two credible VT engines for .NET, one managed and one native.**
  (a) **XTerm.NET** (MIT, v3.0.3, 2026-11-09, pure C#, a port of xterm.js by the Porta.Pty author).
  It has a broad modern feature set: Kitty keyboard, OSC 8/52/133, Sixel/Kitty/iTerm2 images,
  reflow and DECSLRM, and it references esctest. Its NativeAOT status and performance are not
  documented.
  (b) **libghostty-vt** (MIT, C ABI declared stable at 1.0 on 2026-11-06, current 1.0.2), the
  engine behind Ghostty and the JetBrains IDEs' terminal. Neovim is replacing libvterm with it.
  It is reachable from .NET through community bindings (DeBlasis.GhosttyVt 1.4.1, LibGhostty.Net
  1.0.2, RoyalApps GhosttySharp) or our own P/Invoke.
  ([XTerm.NET](https://www.nuget.org/packages/XTerm.NET),
  [libghostty 1.0](https://mitchellh.com/writing/libghostty-1-0), [lib.ghostty.org](https://lib.ghostty.org/))
- **The parser is the easy part.** Paul Flo Williams' DEC state machine (14 states, 14 actions)
  is the de facto reference: vt100.net, last modified 2017. The hard parts are screen semantics,
  Unicode width/graphemes, reflow, scrollback memory, images and the modern protocol extensions.
- **Modern extensions all have reachable specs.** Truecolor (SGR 38:2/48:2), bracketed paste
  (2004), focus events (1004) and SGR mouse (1006) are in xterm ctlseqs (patch #413,
  2026-12-01). Synchronized output (mode 2026) is specified by Contour's vt-extensions and
  supported by Windows Terminal, Ghostty, kitty, WezTerm, iTerm2 and others. OSC 8 has Egmont
  Koblinger's spec. The Kitty keyboard protocol is implemented by Microsoft Terminal, Ghostty,
  WezTerm, alacritty, foot, iTerm2 and xterm.js.
- **Conformance tooling exists but is GPL/Python and xterm-centric.** vttest (BSD, maintained by
  Thomas Dickey) is interactive. esctest2 (GPL-2.0, Dickey + Nachman) is automatic and expects an
  xterm or iTerm2-like ideal. We can use both as external tools; they don't need to be linked or
  redistributed.
- **Scrollback and reflow designs have converged.** They use a ring buffer of rows (Alacritty) or
  a linked list of fixed-size, pooled memory pages (Ghostty's PageList). A per-row "soft-wrapped"
  flag lets resize join and split logical lines. Ghostty 1.4 added byte-based *and* line-based
  scrollback limits and compresses idle scrollback.
- **Recommendation (detailed below): adopt Porta.Pty behind our own `IPty` interface, and spike two
  VT engines (XTerm.NET vs. libghostty-vt) behind our own `ITerminalEngine` interface before
  committing.** Don't build a parser from scratch for v1. Writing our own screen model is justified
  only if neither engine can expose the block/command structure D-002/D-008 needs.

## Findings

### 1. Pseudo-terminal access

#### 1.1 Windows: ConPTY (inbox vs. bundled)

- **API.** `CreatePseudoConsole(COORD size, HANDLE hInput, HANDLE hOutput, DWORD dwFlags, HPCON*)`
  is in Kernel32.dll. The minimum is Windows 10 1809 / Server 2019, desktop apps only. Input and
  output are UTF-8 with VT sequences, and the pipes must be **synchronous** I/O. The only
  documented flag is `PSEUDOCONSOLE_INHERIT_CURSOR` (1), which makes the host send a DSR cursor
  query that the caller *must* answer from a background thread or it can hang. Companions are
  `ResizePseudoConsole` and `ClosePseudoConsole`. The doc page was last updated 2024-02-23.
  ([CreatePseudoConsole](https://learn.microsoft.com/en-us/windows/console/createpseudoconsole),
  [Creating a pseudoconsole session](https://learn.microsoft.com/en-us/windows/console/creating-a-pseudoconsole-session))
- **Windows 11 24H2 lifecycle change.** `ReleasePseudoConsole` (build 26100+) gives up ownership
  of the HPCON so the pseudoconsole exits when its clients disconnect. From 26100,
  `ClosePseudoConsole` returns immediately instead of waiting indefinitely. Before this, the
  output pipe might never reach EOF after the child exits.
  ([ReleasePseudoConsole](https://learn.microsoft.com/en-au/windows/console/releasepseudoconsole))
  Per the WT 1.22 blog, the 24H2 API was also "brought out to the ConPTY NuGet package". A
  third-party write-up says the standalone `conpty.dll` exports `ReleasePseudoConsole`, which would
  make it available on older Windows when bundled (secondary source, not verified against the
  package contents).
- **The ConPTY v2 rewrite.** Windows Terminal 1.22 (preview 2024-08-27; stable reported as 2025-02-05)
  "replaces the old console hosting subsystem (ConPTY v1) with a completely new one". The
  vendor claims 2x I/O for SGR-heavy and up to 16x for plaintext workloads. A Microsoft commenter
  says the new implementation is under 15% of the old code size, that "reflow bugs were fixed",
  and that the OS-inbox ConPTY "can only be updated with the next proper OS upgrade".
  ([blog](https://devblogs.microsoft.com/commandline/windows-terminal-preview-1-22-release))
- **Why Windows Terminal (and others) bundle OpenConsole.** In terminal#17608 the maintainers
  give three reasons (Dustin Howett, 2024-06-26/27; Leonard Hecker, 2025-10-20):
  - Fixes can't be backported cheaply. About 1,000 files have changed since Windows 10 20H1, and
    feature changes must be gated behind flags.
  - OpenConsole is only synced into the OS at major releases.
  - So Microsoft ships `conpty.dll` + `OpenConsole.exe` on NuGet so apps can "bundle a specific
    version, as they would any library".

  One caveat from James Holderness in the same thread: bundling doesn't change the *inbox* conhost
  that other launch paths use, for example `cmd.exe` started from WSL.
  ([discussion](https://github.com/microsoft/terminal/discussions/17608))
- **NuGet package facts.** `Microsoft.Windows.Console.ConPTY` is MIT and lives in the
  microsoft/terminal repo. It is a native package (works on Windows 10 17763+). Stable is
  1.25.261109001 (2026-11-11). Previous stables: 1.25.260930003 (2026-10-02) and 1.24.260710001.
  The preview channel is 1.26.x. It has about 358K total downloads; its top dependent is Porta.Pty.
  ([NuGet](https://www.nuget.org/packages/Microsoft.Windows.Console.ConPTY))
- **Practical pitfalls.** These come from a third-party Rust crate's documentation (secondary, but
  consistent with the Microsoft docs above):
  - `conpty.dll` and `OpenConsole.exe` must be a matched pair. The DLL looks for OpenConsole next
    to itself, then in an architecture subfolder, then falls back to inbox conhost.
  - Closing the *input* pipe closes the terminal.
  - `ClosePseudoConsole` can deadlock if nobody drains output, on pre-24H2 builds.
  - `ResizePseudoConsole` makes the host repaint and re-emit the screen.
  - Reads split UTF-8 and escape sequences, so decode across reads.
  - Killing the shell doesn't kill its descendants. Use a Job Object.

  ([conpty-oxide pitfalls](https://docs.rs/crate/conpty-oxide/0.1.2/source/docs/conpty-pitfalls.md))
- **ConPTY and reflow.** Historically ConPTY did its own line wrapping, so emulators couldn't tell
  soft wraps from hard newlines. xterm.js therefore disables reflow on Windows unless the backend
  is ConPTY with build >= 21376, where "native text wrapping sequences are output correctly".
  ([xterm.js 5.3 typings](https://unpkg.com/browse/xterm@5.3.0/typings/xterm.d.ts))
  This matters for us. The resize/reflow behaviour on Windows depends on the ConPTY build we bundle,
  and it must be tested specifically.

#### 1.2 Linux and macOS: openpty/forkpty

- The POSIX route is `openpty`/`forkpty` (or `posix_openpt` + `grantpt` + `unlockpt`), then
  `setsid` + `TIOCSCTTY` in the child, then `execve`, and `TIOCSWINSZ` for resize.
- **Don't `fork` from managed code.** Porta.Pty does the fork+exec in a small native C shim so
  "no managed code runs in the forked child". It cites W^X enforcement in .NET 7+. More generally,
  only async-signal-safe code is safe between `fork` and `exec` in a multi-threaded process, and the
  .NET runtime is always multi-threaded.
  ([Porta.Pty README](https://github.com/tomlm/Porta.Pty))
  W^X has been on by default since .NET 7 and can be disabled with
  `DOTNET_EnableWriteXorExecute=0`. Sources disagree on whether it started in .NET 6 or 7, and the
  official doc page was not found in this check
  ([.NET 7 Preview 3](https://devblogs.microsoft.com/dotnet/announcing-dotnet-7-preview-3/)).
- The consequence for us: a pure P/Invoke `forkpty` from C# is a known trap. We need either a native
  helper library per RID (Porta.Pty's approach, also node-pty's) or a spawn API that supports
  session/controlling-terminal setup. Prebuilt shims mean we ship native binaries per RID, but
  that works with both R2R and NativeAOT.

#### 1.3 Existing .NET PTY libraries

| Library | Status (as checked) | Notes |
| --- | --- | --- |
| **Porta.Pty** | 2.2.4, 2026-11-09; 18 releases since 2025-12-23; MIT; about 394K downloads; ~39 stars | net10.0 only (2.0 dropped netstandard2.0). Depends on `Microsoft.Windows.Console.ConPTY` (>= 1.24.260710001). Native shim for 4 Unix RIDs. NativeAOT demo is documented for win-x64/win-arm64; AOT on Unix RIDs isn't documented. Job Objects for clean kill. Sets `TERM=xterm-256color`. Used by Iciclecreek.Avalonia.Terminal, Ivy, and Zaneris/passenger (975 stars). ([NuGet](https://www.nuget.org/packages/Porta.Pty), [repo](https://github.com/tomlm/Porta.Pty)) |
| **Pty.Net** (microsoft/vs-pty.net) | Last commit 2024-05-14 (nuget.config); substantive commits 2021; MIT; 72 stars; no releases listed | "Idiomatic bindings for forkpty()". Uses winpty before Win10 1809 and a side-by-side conhost after. Effectively dormant. ([repo](https://github.com/microsoft/vs-pty.net), [commits](https://github.com/microsoft/vs-pty.net/commits/main)) |
| **Quick.PtyNet** | 1.0.5, 2026-10-30; netstandard2.0; ~21.7K downloads | Appears to be a repackaged Pty.Net. Depends on `Quick.PtyNet.WinPty`. **No licence shown on NuGet**, so it can't be used until clarified. ([NuGet](https://www.nuget.org/packages/Quick.PtyNet/)) |
| **LibGhostty.Net** | 1.0.0-1.0.2 all on 2026-08-02; MIT; <1K downloads | Bundles its own PTY host (ConPTY + OpenConsole on win-x64; Unix helper on linux/osx) together with libghostty-vt. Young and lightly used. ([NuGet](https://www.nuget.org/packages/LibGhostty.Net)) |
| Others seen | MiniPty, Terminal.Pty, LinuxPty.NET, Neon.WinTTY, ConPtySharp | Not evaluated in depth. Small download counts. Some are Linux-only or Windows-only. |

### 2. VT/xterm parser and emulator libraries usable from .NET

#### 2.1 XTerm.NET (managed C#)

- **Facts.** MIT; latest 3.0.3 (2026-11-09); 3.0.0 was 2026-10-14 and 2.0.0 2026-09-01; about
  134K downloads; net10.0, no dependencies. Authors are Tom Laird-McConnell (also Porta.Pty) and
  John Campion Jr. The repo has about 44 stars and 529 commits, with CI ("BuildAndRunTests"). The
  most recent commits are dated 2026-11-09.
  ([NuGet](https://www.nuget.org/packages/XTerm.NET), [repo](https://github.com/tomlm/XTerm.NET),
  [commits](https://github.com/tomlm/XTerm.NET/commits/main))
- **Origin.** The licence section calls it "a port of" xterm.js (MIT), with wcwidth tables and
  libX11 Xcms colour code. The required notices are in THIRD-PARTY-NOTICES.txt.
- **Features claimed (README/NuGet):**
  - Headless design. Normal and alternate screens, scrollback, reflow (images on wrapped lines are
    dropped when the column count changes).
  - DECSLRM left/right margins. 256 and true colour.
  - Kitty keyboard protocol with progressive enhancement. Mouse and focus input encoding.
  - OSC 8, 52, 66 (text sizing), 133 (shell integration; command state is exposed publicly as of
    3.0.3), 9/99/777 notifications and 22 pointer shapes.
  - Sixel, Kitty graphics (direct transmission only; file-based transmission is refused by
    design) and iTerm2 images. Image memory budgets.
  - Modes 2027 (grapheme width) and 2048 (in-band resize). XTGETTCAP.
  - DECRQCRA, off by default for privacy; must be enabled for an esctest run.
- **Gaps / risks.**
  - No published benchmarks.
  - Nothing documented on NativeAOT or trimming.
  - Breaking API changes at each major version: 2.0 removed the per-cell image API, and 3.0
    changed Sixel storage.
  - Small maintainer base. The pace is very fast: 3 major versions in about 10 months.
  - Width rules deliberately differ from the Terminal Unicode Core proposal in some cluster cases.
  - Its compliance graphic could not be read, so its esctest pass rate is **not verified**.
- **Ecosystem.** Used by Iciclecreek.Avalonia.Terminal 4.1.4 (MIT; XTerm.NET 3.0.3 + Porta.Pty
  2.2.4 + Avalonia 12 + SkiaSharp.HarfBuzz; about 31K downloads), AvaloniaTerminal and
  SvcSystems.UI.Terminal.
  ([NuGet](https://www.nuget.org/packages/Iciclecreek.Avalonia.Terminal))

#### 2.2 libghostty-vt (native C ABI, from Ghostty)

- **Facts.** MIT; 1.0 released 2026-11-06; current 1.0.2. "The C ABI is stable from 1.0."
  Stability policy:
  - semantic versioning;
  - opaque handles and enum-keyed getters/setters;
  - newer headers against an older library return `GHOSTTY_UNSUPPORTED`;
  - ABI checks with libabigail in CI.

  It has its own release cycle, separate from the Ghostty app. Dependencies are permissive
  (simdutf, Google Highway, Wuffs, a Unicode table), with "no copyleft code in the dependency tree".
  ([announcement](https://mitchellh.com/writing/libghostty-1-0), [docs](https://lib.ghostty.org/))
- **Platforms.**
  - CI-tested on Linux glibc/musl x86_64/aarch64, macOS 13+, iOS, FreeBSD, Windows x86_64,
    Android and wasm32.
  - Windows arm64 is built but **not tested**.
  - Windows ships as a DLL + PDB + import lib + static lib, built with the GNU ABI, with CI
    verifying that MSVC programs can link.
  - The build needs Zig. Release tarballs include a dependency tarball for offline builds. The
    required Zig version wasn't stated on the pages read.
- **Users.** JetBrains IDEs' terminal; Neovim (an approved PR replacing libvterm, waiting for a
  tagged release, per the announcement); an experimental KDE Konsole replacement; Turborepo,
  OrbStack and others.
- **Scope.** Terminal state (screen, cursor, scrollback), a formatter (plain text/styled output),
  standalone parsers and encoders (key, mouse) and Kitty graphics. It does **not** include
  rendering or a PTY; the embedder supplies those (the "Ghostling" example is ~1,500 lines of C).
- **.NET bindings (all community, none official):**
  - **DeBlasis.GhosttyVt** 1.4.1 stable (2026-10-22), with CI prereleases daily up to 2026-12-03.
    The 1.4.1 stable was **published before the libghostty-vt 1.0 release (2026-11-06)**, and every
    later build of this package is a `1.4.2-ci.*` prerelease. Judging by publish dates alone, this
    package has no stable release built against 1.0 yet. It bundles its own native library, so this
    is not an incompatibility finding, and other bindings were not checked (fact-check 2026-12-03).
    MIT, net9.0, about 12K downloads. Uses source-generated `LibraryImport` ("AOT-compatible
    native surface"). Exposes Terminal, RenderState, KeyEncoder/MouseEncoder, OSC/SGR parsers,
    Formatter, Kitty image queries and a raw generated ABI. Natives: win-x64, linux-x64 (glibc
    2.31+) and osx-arm64 only.
    ([NuGet](https://www.nuget.org/packages/DeBlasis.GhosttyVt))
  - **LibGhostty.Net** 1.0.2 (2026-08-02), MIT, net10.0. Bundles libghostty-vt + PTY host for
    win-x64, linux-x64/arm64 and osx-x64/arm64. It predates the 1.0 ABI, so it may be stale.
    ([NuGet](https://www.nuget.org/packages/LibGhostty.Net))
  - **RoyalApps.RoyalTerminal** (MIT, by Royal Apps). An Avalonia terminal stack with *both* a
    native Ghostty-backed VT processor (`...Terminal.Vt.Ghostty`, about 30K downloads) and a
    pure-managed one (`...Terminal.Vt.Managed` 0.7.2, 2026-11-04; 0.8.0-preview.2 on 2026-11-15),
    selected by `VtProcessorPreference` (Auto/Managed/Native). It shows the "two engines behind one
    interface" pattern in practice.
    ([NuGet](https://www.nuget.org/packages/RoyalApps.RoyalTerminal.Terminal.Vt.Managed/))

#### 2.3 Older / dormant .NET options

- **XtermSharp** (Miguel de Icaza; MIT; about 192 stars). Last commits are 2020-12-04 (backports from
  SwiftTerm). The README says it lacks scrollback-reflow and grapheme cluster support. There are no
  NuGet releases from the repo. Dormant; it is historically the ancestor of SwiftTerm.
  ([repo](https://github.com/migueldeicaza/XtermSharp),
  [commits](https://github.com/migueldeicaza/XtermSharp/commits/master))
- **VtNetCore** 1.0.30 (2019-07-26). Unlisted; NuGet says "not being actively maintained".
  ([NuGet](https://www.nuget.org/packages/VtNetCore))
- **libvterm** (C, by Paul Evans). Latest tarball 0.3.3; the page was last modified 2023-01-15. It
  would need our own bindings. Neovim, its biggest user, is moving to libghostty-vt.
  ([libvterm](https://www.leonerd.org.uk/code/libvterm/)) Licence not stated on that page
  (believed MIT; not verified this session).
- **Windows Terminal's own control** (wrapped by EasyWindowsTerminalControl,
  Devolutions.Terminal.Control and WPF-UI.Terminal, the dependents of the ConPTY package).
  Windows-only, WPF/WinUI. Doesn't fit D-003/D-007.

### 3. Reference specs and conformance tests

- **Parser state machine.** Paul Flo Williams, "A parser for DEC's ANSI-compatible video
  terminals", vt100.net. First published 2002-03-11, last modified 2017-08-25. It has 14 states
  (ground, escape, CSI/DCS sub-states, OSC string, SOS/PM/APC string) and 14 actions (print,
  execute, collect, param, esc/csi_dispatch, hook/put/unhook, osc_start/put/end, ...).
  Limitations to handle ourselves:
  - It is defined over 8-bit bytes, not UTF-8. Modern terminals decode UTF-8 in "ground" and
    usually don't treat raw 0x80-0x9F as C1 controls in UTF-8 mode.
  - OSC per DEC is minimal; xterm-style OSC payloads and BEL termination are extensions.
  - Parameters beyond 16 are ignored, and values up to at least 16383 must be accepted.
  - Sub-parameters with colons (e.g. `38:2::r:g:b`, underline styles `4:3`) are not covered.

  ([vt100.net](https://vt100.net/emu/dec_ansi_parser))
- **xterm ctlseqs** (Thomas Dickey). Updated for XTerm patch #413 (2026-12-01). It documents
  DECSET 1004 (focus events), 1006 (SGR mouse), 2004 (bracketed paste) and SGR 38:2/48:2 truecolor
  in both colon and semicolon forms. The OSC section (OSC 8/52) and mode 2026 weren't in the
  portion read.
  ([ctlseqs](https://invisible-island.net/xterm/ctlseqs/ctlseqs.html))
- **vttest.** Interactive, menu-driven tests for VT100 through VT520 and xterm features: cursor
  movement, character sets, BCE, double-size, rectangles, checksums. BSD-licensed (relicensed 2007);
  versioned by patch date; page copyright runs through 2026.
  ([vttest](https://invisible-island.net/vttest/))
- **esctest / esctest2.** Automatic tests of "xterm, but without bugs in George's opinion" (George
  Nachman, iTerm2 author). It runs as `esctest.py --expected-terminal=xterm|iTerm2`. The
  maintained fork is `ThomasDickey/esctest2` (GPL-2.0, ~63 commits). The original moved to
  `gitlab.freedesktop.org/terminal-wg/esctest`.
  ([esctest2](https://github.com/ThomasDickey/esctest2),
  [mirror](https://github.com/migueldeicaza/esctest))
  Using it in CI needs a harness that runs the Python suite against our terminal through a PTY. It
  relies on DECRQCRA/checksum reports, which XTerm.NET disables by default.
- **Synchronized output (DEC mode 2026).** BSU `CSI ? 2026 h` / ESU `CSI ? 2026 l`. While the mode is
  set, the renderer keeps showing the last complete frame while parsing continues. Detection is
  DECRQM `CSI ? 2026 $ p`, where reply 1 or 2 means supported. The spec sets no fixed timeout;
  implementers choose one.

  Supported by: Alacritty, Contour, foot, Ghostty, iTerm2, Kitty, mintty, Warp, WezTerm, Windows
  Terminal, xterm.js, Zellij and others. VTE/gnome-terminal: "not yet".
  ([spec](https://github.com/contour-terminal/vt-extensions/blob/master/synchronized-output.md))
  This matters for a GPU renderer: it is a cheap way to avoid tearing during TUI redraws.
- **OSC 8 hyperlinks.** `OSC 8 ; params ; URI ST`, closed by `OSC 8 ;; ST`. The optional `id=`
  groups cells. The de facto URI limit is about 2000 bytes (VTE/iTerm2 2083), and VTE limits ids to
  250 bytes. Security guidance:
  - don't open on a plain click;
  - show the URI;
  - allowlist well-known schemes and confirm others.

  ([spec](https://gist.github.com/egmontkob/eb114294efbcd5adb1944c9f3cb5feda))
- **Kitty keyboard protocol.** Progressive enhancement flags: 1 disambiguate, 2 event types
  (press/repeat/release), 4 alternate keys, 8 all keys as escapes, 16 associated text. Apps set
  them with `CSI = flags ; mode u` or push/pop with `CSI > flags u` / `CSI < n u`. Main and
  alternate screens keep separate stacks. Support is queried with `CSI ? u` plus DA1.

  Implemented by kitty, alacritty, foot, ghostty, iTerm2, Microsoft Terminal, rio, Warp, WezTerm
  and xterm.js. It solves the Ctrl+I/Tab, Ctrl+M/Enter and Esc-timing ambiguities.
  ([kitty docs](https://sw.kovidgoyal.net/kitty/keyboard-protocol/))
- **Program status: OSC 7501 (new, 2026-10-06).** A proposed protocol from Mitchell Hashimoto. A
  program reports `state=idle|working(progress)|done|blocked(kind=permission|question|auth)|error`
  with optional `app`/`msg`. It is implemented in libghostty and has proof-of-concept emitters for
  Terraform, Claude Code, Codex and Homebrew.
  ([post](https://mitchellh.com/writing/program-status-osc7501))
  This maps directly onto our "edge pulse" status effects (Q-027). It is still a proposal, not a
  standard.
- **Shell integration (OSC 133) and others.** These belong to `shell-integration.md`. Note that
  both XTerm.NET and libghostty-vt already parse OSC 133.

### 4. Scrollback storage and reflow-on-resize

- **Ring buffer of rows (Alacritty).** `Storage<T>` keeps `inner: Vec<Row<T>>` with a `zero`
  offset. Scrolling is a modular add on `zero`, so no rows move in memory. `len` shrinks scrollback
  without truncating the allocation, and up to `MAX_CACHE_SIZE` (1,000) spare rows are kept for
  reuse. Simple and fast, but the memory is cell-array based: wide rows × many lines adds up.
  ([storage.rs](https://github.com/alacritty/alacritty/blob/master/alacritty_terminal/src/grid/storage.rs))
- **Paged memory (Ghostty PageList).** A doubly-linked list of page-aligned, fixed-size memory
  pages holding cells plus per-page style/grapheme/hyperlink tables. Standard pages come from a
  pool, and oversize pages (many emoji/styles/links) are `mmap`ed directly. When the scrollback
  limit is hit, the oldest page is recycled as the newest, so no allocation is needed. A January
  2026 leak came from recycling non-standard pages.
  ([Hashimoto, 2026-01-10](https://mitchellh.com/writing/ghostty-memory-leak-fix))
  According to a changelog aggregator (not verified against the official notes), Ghostty 1.4.0
  (2026-11-04):
  - renamed `scrollback-limit` to `scrollback-limit-bytes` and added `scrollback-limit-lines`;
  - compresses idle scrollback;
  - raised the default from 10 MB to 50 MB;
  - made reflow with large scrollback about 6x faster.

  ([Softpedia changelog](https://mac.softpedia.com/progChangelog/Ghostty-Changelog-143498.html))
- **Reflow algorithm (common pattern).** Each row carries a "soft-wrapped" flag (Alacritty's
  `WRAPLINE` on the last cell).
  - On *grow*: pull cells from the following wrapped row into the previous one, and delete rows
    that become empty.
  - On *shrink*: split rows at the new width and carry the overflow into a new wrapped row.
  - Wide characters that would straddle the edge get a spacer.
  - The cursor (including pending-wrap state) is reflowed with its line.

  ([resize.rs](https://github.com/alacritty/alacritty/blob/master/alacritty_terminal/src/grid/resize.rs))
  xterm.js is moving to a "LogicalLine" model, where each physical BufferLine is a sub-range of a
  logical line. This avoids cell copies during reflow (PR #5797).
  ([xterm.js #4800](https://github.com/xtermjs/xterm.js/issues/4800))
- **Design notes for us.**
  - (a) A *logical-line* model (store unwrapped lines; compute wrapping per width) makes reflow
    and AI/scrollback search cheap. A *physical-row* model is simpler for the hot write path.
  - (b) Limit scrollback in bytes, not just lines, because images and graphemes blow up line-based
    estimates.
  - (c) On Windows, reflow correctness also depends on ConPTY's wrapping behaviour (section 1.1).
  - (d) Alternate-screen content is normally not reflowed or kept in scrollback.
  - (e) Persisting or compressing old scrollback (Ghostty 1.4) is a later optimization.
  - (f) Shell-integration marks and command blocks (D-002/D-008) must survive reflow. XTerm.NET
    explicitly preserves OSC 133 marks through reflow.

## Options compared

### PTY layer

| Option | Platforms | NativeAOT compatible? | Licence | Maturity / activity | Notes |
| --- | --- | --- | --- | --- | --- |
| **Porta.Pty 2.2.4** | Win (ConPTY OOB + inbox fallback), linux-x64/arm64, osx-x64/arm64 | Yes per README (source-generated interop; demo for win-x64/arm64; Unix AOT not documented) | MIT | Active: 2.2.4 on 2026-11-09; ~394K downloads; 1 main maintainer | net10.0. Pulls in the ConPTY NuGet. Best current fit. |
| **Own P/Invoke + ConPTY NuGet + own Unix shim** | Any we build | Yes (we control it) | Ours + MIT (ConPTY) | n/a | ~1-2 kLOC plus a C shim per RID. Fallback if Porta.Pty stalls. Could fork Porta.Pty (MIT). |
| Microsoft Pty.Net (vs-pty.net) | Win/Linux/macOS | Unknown (older interop) | MIT | Dormant (last commit 2024-05) | winpty legacy. Not recommended. |
| Quick.PtyNet 1.0.5 | Win (WinPty), Unix | Unknown | **Not stated** | Low activity | Licence unclear, so it can't be used as is. |
| LibGhostty.Net PTY host | win-x64, linux, osx | Unknown | MIT | Young (2026-08), <1K downloads | Only interesting bundled with its VT engine. |

### VT engine

| Option | Platforms | NativeAOT compatible? | Licence | Maturity / activity | Notes |
| --- | --- | --- | --- | --- | --- |
| **XTerm.NET 3.0.3** (managed) | Anything .NET 10 runs on | Not documented; likely (no deps), needs a test | MIT (+ xterm.js/wcwidth notices) | Very active (3 majors in 2026; latest 2026-11-09); ~134K downloads; ~44 stars | Broad modern features (Kitty kbd/graphics, Sixel, OSC 8/52/133, reflow, DECSLRM). No benchmarks. API churn. Pure C#, so debuggable and extensible in-process. |
| **libghostty-vt 1.0.2** (native) via P/Invoke | Win x64 (tested), Win arm64 (built, untested), Linux, macOS, + more | Yes (plain C ABI with `LibraryImport`) | MIT; permissive deps | Stable ABI since 2026-11-06; production in Ghostty and JetBrains; Neovim adopting | Fastest and most battle-tested core available. Native binary per RID; Zig build toolchain. Interop cost per frame (render-state API mitigates). |
| DeBlasis.GhosttyVt 1.4.1 (binding) | win-x64, linux-x64, osx-arm64 | Claims AOT-compatible | MIT | Active (daily CI builds) | Missing linux-arm64, osx-x64 and win-arm64 natives. Single maintainer. Stable 1.4.1 was published before libghostty-vt 1.0; this package's later builds are CI prereleases only. net9.0. |
| RoyalApps.RoyalTerminal Vt.Managed / Vt.Ghostty | Win/Linux/macOS | Unknown | MIT | Active (0.7.2, 0.8 preview, Nov 2026) | Pre-1.0. Tied to its Avalonia stack. Useful as a reference design. |
| XtermSharp | Any .NET | Unknown | MIT | Dormant since 2020 | No reflow or graphemes. Not recommended. |
| VtNetCore | netstandard | Unknown | (see repo) | Abandoned 2019 | Not recommended. |
| libvterm 0.3.3 via P/Invoke | Any C | Yes | (believed MIT; not verified) | Slow; last tarball page 2023 | Neovim leaving it. Weaker on modern extensions. |
| **Build our own** in C# | Any | Yes (by design) | Ours (GPL-3.0) | n/a | Full control over block model and memory. Very large effort: parser ~1 week; screen + Unicode + reflow + images + protocols + conformance = many months. |

## Implications for the design

1. **Q-011: adopt and wrap, don't build first.** Define our own `ITerminalEngine` (bytes in;
   events, render snapshot, scrollback queries, marks out) and `IPty` (spawn, read, write,
   resize, kill, exit). Put them in the UI-independent core library (D-007). Run a 1-2 week
   spike with **XTerm.NET** and **libghostty-vt** (via DeBlasis.GhosttyVt or a thin binding of our
   own) behind the same interface. Measure:
   - throughput (e.g. `cat` of a large file, SGR-heavy output);
   - memory per 100K scrollback lines;
   - esctest2/vttest results;
   - R2R and NativeAOT publish.
2. **Selection criteria that favour each engine.**
   - XTerm.NET: pure C#. It fits the .NET-centric goals (D-007/D-009), can be extended in-process
     for our block/AI model, and has no per-RID native build.
   - libghostty-vt: proven at scale, a stable ABI, likely higher performance and better Unicode
     correctness.

   The risks are mirrored. XTerm.NET has a tiny maintainer base with breaking changes. Ghostty
   needs a native build per RID and has less control over its internals. Forking XTerm.NET (MIT)
   is a realistic fallback if upstream stalls.
3. **PTY: adopt Porta.Pty, pin the ConPTY NuGet.** Pin and test a specific
   `Microsoft.Windows.Console.ConPTY` version (currently 1.25.261109001) and ship `conpty.dll` +
   `OpenConsole.exe` as a matched pair. That gives consistent ConPTY v2 behaviour on Windows 10
   and 11 regardless of OS build (D-003). Keep `IPty` thin so we can fork or replace Porta.Pty.
4. **Licence (owner has chosen GPL-3.0).** Every recommended component is MIT and can be
   combined into a GPL-3.0 work. We keep their copyright and licence notices (XTerm.NET also
   carries xterm.js and wcwidth notices; libghostty-vt carries its deps' notices). The ConPTY
   package is MIT, so redistributing `OpenConsole.exe` inside a GPL app is fine as far as its
   licence goes. esctest2 is GPL-2.0, but it's a *test tool* we run, not code we link or ship, so
   it doesn't affect the app licence. We just shouldn't copy its code into the product.
5. **NativeAOT/R2R (D-005).** Porta.Pty and the Ghostty bindings use source-generated interop and
   are AOT-friendly. XTerm.NET's AOT status needs a publish test. All candidates work under R2R.
6. **Edge pulse and AI context (Q-027, D-008).** Pick an engine that exposes OSC 133 marks and
   command state as data. XTerm.NET does as of 3.0.3. Also consider supporting **OSC 7501**
   (program status), which gives edge-pulse states (working/blocked/done/error) straight from
   tools such as AI CLIs. Support OSC 9;4 progress and 9/99/777 notifications too.
7. **Security (Q-034).**
   - Keep OSC 52 clipboard *read* disabled or prompt-gated.
   - Leave DECRQCRA off by default (it can leak screen contents).
   - Follow the OSC 8 guidance: modifier-click, show the URI, allowlist schemes.
   - Refuse Kitty graphics file/shm transmission from remote sessions.
8. **Testing (Q-031).** Plan a CI harness that drives esctest2 through our PTY + engine headlessly,
   plus golden-screen snapshot tests. Run vttest manually per release.
9. **Scrollback.** Expose limits in bytes (and optionally lines). Keep a logical-line index for
   search/AI so the AI can read scrollback without re-joining wrapped rows. Test resize on Windows
   with the bundled ConPTY.

## Uncertainties

- **GitHub metadata.** The GitHub API wasn't reachable in this session. Stars, commit counts and
  dates come from rendered pages via a summarizer and may be slightly off. The XTerm.NET
  conformance graphic couldn't be read, so its esctest pass rate is unknown.
- **XTerm.NET.**
  - NativeAOT/trimming compatibility and throughput are undocumented.
  - It's unclear whether it parses mode 2026 (synchronized output). It isn't in the feature list
    read; not verified.
  - Its exact relationship to XtermSharp, if any, wasn't checked.
- **libghostty-vt.**
  - The pages read didn't explicitly list reflow, the Kitty keyboard encoder or mode 2026, though
    Ghostty the app supports them (Kitty keyboard and 2026 per the spec lists above).
  - The required Zig version and whether official prebuilt binaries are published weren't
    confirmed. Ghostty announced it is "leaving GitHub" (2026-04-28), so the canonical source
    location may have moved.
  - Windows arm64 is "built, not tested".
- **ConPTY.**
  - It's unclear whether ConPTY v2 passes through *unrecognized* or newer sequences (OSC 8, OSC 133,
    OSC 7501, Kitty keyboard negotiation, mode 2026, Sixel/Kitty graphics) unchanged, or swallows
    or re-renders them. This is critical for images and shell integration on Windows and needs an
    empirical test with the bundled 1.25 package.
  - Undocumented ConPTY flags (e.g. win32-input-mode, resize quirk, passthrough) weren't verified
    from primary sources.
  - It's unclear whether the NuGet's `conpty.dll` exports `ReleasePseudoConsole` on pre-24H2
    Windows. That comes from a secondary source.
- **Ghostty 1.4.0 scrollback details** come from a changelog aggregator, not the official release
  notes.
- **W^X history.** The .NET version where W^X became the default (6 vs. 7) is reported
  inconsistently. Either way it is on in .NET 11.
- **Licence gaps.** The libvterm and VtNetCore licences weren't read directly. Quick.PtyNet shows no
  licence on NuGet.
- **Porta.Pty under NativeAOT on Linux/macOS** isn't documented. Only the Windows AOT demo is.

## Fact-check notes

Fact-check pass on 2026-12-03. NuGet data came from the registration API and the nupkg contents
were inspected directly. Web pages were read through a summarising fetch tool ("page summary").

**Confirmed**
- **ConPTY package.** `Microsoft.Windows.Console.ConPTY` 1.25.261109001 was published
  2026-11-11T18:47Z under MIT. Preview 1.26.261109003-preview is listed. The NuGet page says it
  "should work on all versions of Windows 10.0.17763.0 and above", and its top dependent is
  Porta.Pty (about 388K downloads) (page summary). 1.24.260710001 was published 2026-07-13.
- **Porta.Pty 2.2.4.**
  - Published 2026-11-09 under MIT (licence expression), with a single `net10.0` target. It
    depends on `Microsoft.Windows.Console.ConPTY` `>= 1.24.260710001`, so an app that wants 1.25.x
    must reference it directly.
  - `runtimes/` holds `libporta_pty` for linux-x64, linux-arm64, osx-x64 and osx-arm64.
  - The packaged README says: "Out-of-band ConPTY ... falling back to the in-box console host when
    it is unavailable" and "Native AOT: Interop is source-generated, so the library works in a
    `PublishAot` application".
- **XTerm.NET 3.0.3.** Published 2026-11-09 under MIT, `net10.0`, with no dependencies. The feature
  list was not re-checked.
- **libghostty-vt 1.0.** The post is dated 2026-11-06. It confirms semver with strict ABI promises,
  libabigail CI, MIT with "no copyleft code" in the dependency tree, Windows x86_64 tested and
  Windows arm64 built but untested, JetBrains IDE terminal use, and an approved but unmerged
  Neovim PR ([post](https://mitchellh.com/writing/libghostty-1-0), page summary).
- **DeBlasis.GhosttyVt 1.4.1.** Published 2026-10-22 under MIT, `net9.0`. Its `runtimes/` holds
  only win-x64, linux-x64 and osx-arm64.
- **vs-pty.net.** The latest commits on `main` are 2024-05-14 ("Update nuget.config") and then
  2021-11-01 ([commits](https://github.com/microsoft/vs-pty.net/commits/main), page summary).

**Corrected or added**
- **DeBlasis.GhosttyVt timing.** Stable 1.4.1 (2026-10-22) was published before libghostty-vt 1.0
  (2026-11-06), and later builds are `1.4.2-ci.*` prereleases. Findings and the options table now
  say so. This is inferred from publish dates only; ABI compatibility was not tested.

**Not re-checked in this pass:** the microsoft/terminal discussion #17608 quotes, the Windows
Terminal 1.22 ConPTY performance figures, "current 1.0.2" for libghostty-vt, synchronized output
support, the xterm.js reflow typings, OSC 7501, and esctest2's licence.
