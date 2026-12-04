# UI framework and GPU text rendering

Checked: 2026-12-03

> Research input for Q-010 (UI framework and renderer), with knock-on effects for Q-003
> (platforms), R-005 (glassy transparency), R-009/Q-006 (NativeAOT) and Q-033 (accessibility).
> Findings are evidence, not decisions. Where a claim comes from source code rather than docs,
> the branch/tag is stated. "Not verified" means exactly that.

## Summary

- **Avalonia 12 is the most mature fit.** 12.0 shipped on 2026-04-07; the current release is
  12.2.1 (NuGet, 2026-12-01). MIT licence. Windows, macOS and Linux (X11) are first-class.
  A native Wayland backend is available but experimental and opt-in (12.1+). Its NativeAOT
  publishing is documented. ([blog](https://avaloniaui.net/blog/avalonia-12),
  [NuGet](https://www.nuget.org/packages/Avalonia), [AOT docs](https://docs.avaloniaui.net/docs/deployment/native-aot))
- **A terminal-style glyph atlas is achievable inside Avalonia, by two routes.** (a) Draw with
  SkiaSharp through `ICustomDrawOperation` + `ISkiaSharpApiLeaseFeature` (the lease exposes
  the Skia `GRContext`; see Findings). (b) Render with your own D3D11/Vulkan/Metal code
  into a shared texture and hand it to the compositor through `ICompositionGpuInterop` /
  `CompositionDrawingSurface`. Route (b) is the documented way to run a Windows Terminal/Ghostty-style
  renderer with your own shaders. Issuing raw draw calls inside the render pass via the lease's
  platform graphics context (`TryLeasePlatformGraphicsApi`) may also work, but it is unverified. ([custom rendering docs](https://docs.avaloniaui.net/docs/graphics-animation/custom-rendering))
- **Window "glass" is uneven across OSes in every stack.** In Avalonia: Windows gets
  Transparent/Blur/AcrylicBlur/Mica. On macOS, AcrylicBlur maps to an `NSVisualEffectView`
  behind-window blur in source, although the docs say "Transparent only". On Linux X11, Blur
  works only under KWin (the source reports Blur as unsupported for any other WM name). As of 12.1,
  Avalonia's Wayland blur-behind was "planned". ([X11 source](https://raw.githubusercontent.com/AvaloniaUI/Avalonia/12.2.1/src/Avalonia.X11/TransparencyHelper.cs),
  [macOS source](https://raw.githubusercontent.com/AvaloniaUI/Avalonia/12.2.1/src/Avalonia.Native/TopLevelImpl.cs),
  [12.1 blog](https://avaloniaui.net/blog/release-12-1))
- **Avalonia 12.2 (2026-11-23) added in-app backdrop effects and composition brushes.**
  These are relevant to glassy floating panels drawn *over the terminal*, which don't depend
  on the OS compositor. ([12.2.0 release](https://github.com/AvaloniaUI/Avalonia/releases/tag/12.2.0))
- **Uno Platform 7.0 (Apache-2.0, Nov 2026) is a credible alternative.** As of 7.0 it is Skia-only,
  uses Vulkan by default on Windows/Linux and SkiaSharp 4 by default, supports NativeAOT on desktop
  (since 6.6) and AT-SPI screen readers. It is WinUI-API-shaped. Its custom GPU surface story
  for a terminal is less documented than Avalonia's (see Uncertainties).
  ([InfoQ 7.0](https://infoq.com/news/2026/11/Uno-Platform-6-7-targets),
  [Uno AOT docs](https://platform.uno/docs/articles/features/native-aot.html))
- **.NET MAUI is not a fit for Linux.** Microsoft's supported list is Android, iOS,
  Mac Catalyst and Windows (doc updated 2026-09). Linux comes only through the third-party
  Avalonia MAUI backend, which was still RC on NuGet as of this check.
  ([MS Learn](https://learn.microsoft.com/en-us/dotnet/maui/supported-platforms),
  [NuGet](https://www.nuget.org/packages/Avalonia.Controls.Maui))
- **A fully custom renderer (Silk.NET / Vortice) gives maximum control but owns everything.**
  Windowing, IME, accessibility, blur, menus and the settings UI all become your work.
  Silk.NET 2.23.0 (2026-01-23) is the latest stable; 3.0 is in preview, and Metal bindings
  are not part of it. Vortice.Windows 3.8.3 (2026-03-04) covers D3D11/D3D12 on Windows only.
- **Existing GPU terminals all use the same core design.** They shape runs, rasterize glyphs
  on the CPU on demand into a GPU texture atlas, and draw instanced quads per cell with a
  small shader. Windows Terminal (D3D11 + DirectWrite), Ghostty (Metal/OpenGL, CoreText or
  HarfBuzz), Alacritty (OpenGL, crossfont) and WezTerm (OpenGL default; WebGPU optional) all
  follow it.
- **The .NET terminal projects found are small.** Ntilde (Avalonia + Skia, NativeAOT bundles,
  MIT, ~23 stars), Iciclecreek.Avalonia.Terminal (XTerm.NET + Porta.Pty, Avalonia 12) and
  Centaur (Avalonia + SkiaSharp + HarfBuzz, Windows-only) all render through Avalonia/Skia.
  None documents a dedicated GPU glyph-atlas pipeline.


## Findings

### 1. How existing GPU terminals render text

Every mainstream GPU terminal uses the same core pipeline. It walks the grid and shapes runs
(per font face). Each (font, glyph id) pair is looked up in a hash map. A miss means the glyph is
rasterized on the CPU with the OS or FreeType rasterizer and packed into a GPU texture atlas.
Each glyph is then appended as an instance quad and drawn in a few draw calls with a small
shader. Backgrounds, cursor, selection and underlines are drawn as separate quad passes.

| Terminal | GPU API | Rasterizer / shaper | Atlas notes | Source (checked 2026-12-03) |
| --- | --- | --- | --- | --- |
| Windows Terminal (AtlasEngine) | Direct3D 11 (`BackendD3D`), with a pure Direct2D fallback (`BackendD2D`) "for low latency remote desktop and older/no GPUs" | DirectWrite / Direct2D rasterize; `DWriteTextAnalysis` for shaping | "Custom, performant text renderer with our own glyph cache". It does a font/glyph-pair lookup in the glyph cache hashmap. When full, it flushes quads, then clears and grows the atlas texture. Wide glyphs and ligatures are split so that foreground color can change within a ligature. It uses `stb_rect_pack`. It has a custom HLSL shader hook (`custom_shader_ps.hlsl`). | [atlas/README.md](https://raw.githubusercontent.com/microsoft/terminal/main/src/renderer/atlas/README.md), [dir listing](https://github.com/microsoft/terminal/tree/main/src/renderer/atlas). The 1.21 preview notes say AtlasEngine is the default and the old DxEngine was removed ([devblog, 2024-05-08](https://devblogs.microsoft.com/commandline/windows-terminal-preview-1-21-release/)). |
| Ghostty | Metal (macOS), OpenGL (Linux); one renderer chosen at compile time, over a shared "generic" renderer layer | CoreText for discovery on macOS. Both `font/shaper/coretext.zig` and `font/shaper/harfbuzz.zig` exist in `main` | `src/font/Atlas.zig` is a square texture atlas using a rectangle bin-packing approach (Jylänki / freetype-gl). It keeps separate greyscale and color (emoji) atlases. | [README](https://github.com/ghostty-org/ghostty) (MIT); source files on `main` ([Atlas.zig](https://raw.githubusercontent.com/ghostty-org/ghostty/main/src/font/Atlas.zig), [Metal.zig](https://raw.githubusercontent.com/ghostty-org/ghostty/main/src/renderer/Metal.zig), [OpenGL.zig](https://raw.githubusercontent.com/ghostty-org/ghostty/main/src/renderer/OpenGL.zig)). Ghostty 1.3.0 released 2026-03-09 ([notes](https://ghostty.org/docs/install/release-notes/1-3-0)). |
| Alacritty | OpenGL 3.3 or GLES2 renderer | `crossfont` (native rasterizers; README says it was "made solely for rendering monospace fonts") | `GlyphCache` keyed by font/size/char feeds a GL texture atlas. Insert can return Full/GlyphTooLarge. How a full atlas is handled was not verified. | [0.17.0 source on docs.rs](https://docs.rs/crate/alacritty/0.17.0/source/src/renderer/text/atlas.rs), [crossfont](https://github.com/alacritty/crossfont) |
| WezTerm | `front_end` = `OpenGL` (default; reverted from WebGpu in 20240128), `WebGpu` (Metal / DX12 / Vulkan), or `Software` (auto-selected on Windows RDP) | HarfBuzz + FreeType (not re-verified this pass) | glyph atlas (not re-verified this pass) | [front_end docs](https://wezterm.org/config/lua/config/front_end.html) |

Takeaways for a .NET implementation:

- The **atlas plus instanced quads** design needs the ability to (1) upload sub-rectangles into a
  persistent GPU texture, (2) issue an instanced draw with a custom vertex/pixel shader, and
  (3) present at display refresh rate with low latency. That is easy with raw D3D/Vulkan/Metal.
  Through a 2D library such as Skia it is only approximated (see section 3).
- Every serious terminal keeps a **non-GPU fallback** (WT's D2D backend; WezTerm's Software
  front end for RDP). Plan one too.
- **Color emoji need a second (RGBA) atlas.** Monochrome glyphs go in an alpha-only atlas
  (Ghostty does this).

### 2. Avalonia (current major: 12)

**Versions and licence.** Avalonia 12.0.0 was published to NuGet on 2026-04-07; 12.1.0 on 2026-07-09 (blog post dated 2026-07-08);
12.2.0 on 2026-11-23; 12.2.1 on 2026-12-01 ([releases](https://github.com/AvaloniaUI/Avalonia/releases),
NuGet registration). The core is MIT (nuspec licence expression). Avalonia 12 "targets .NET 10" and
SkiaSharp 3 ([12.0 blog](https://avaloniaui.net/blog/avalonia-12)). Avalonia.Skia 12.2.1 depends
on **SkiaSharp 3.119.4**. Text shaping is in a separate `Avalonia.HarfBuzz` package that depends on
**HarfBuzzSharp 8.3.1.3** and is pulled in by `Avalonia.Desktop` (NuGet nuspecs, checked
2026-12-03). The latest standalone SkiaSharp is 4.159.0 (2026-12-02) and HarfBuzzSharp is
15.0.0.100. That means Avalonia 12.2 is **one SkiaSharp major behind**.

**12.x highlights relevant to us** (from the [12.0 blog](https://avaloniaui.net/blog/avalonia-12),
[12.1 blog](https://avaloniaui.net/blog/release-12-1) and [12.2.0 release notes](https://github.com/AvaloniaUI/Avalonia/releases/tag/12.2.0)):
- Compositor rework, with "up to 1,867%" throughput gain in a 350k-visual scene (vendor benchmark).
- Direct2D1 backend dropped. Compiled bindings on by default.
- Linux **AT-SPI2 accessibility backend** (12.0).
- 12.1: X11 renders at the monitor's max refresh rate instead of being capped at 60 FPS; the same
  applies on Windows for non-WinUIComposition modes. Win32 "Respect IME preedit cursor position".
  Text fallback itemization rework.
- 12.2: composition brushes, **backdrop effects** (blur of whatever is drawn behind a visual;
  [PR #21826](https://github.com/AvaloniaUI/Avalonia/pull/21826), merged 2026-11-13, Skia
  implementation; one unresolved report says it doesn't work over non-opaque windows such as
  Mica), glyph outlines, variable-font axes (`FontVariations`), a new OpenGL context management
  API, EGL dma-buf import, and `Win32PlatformOptions.UseCompositionSwapchain`.
- 12.2.1: "Reduced allocations when glyph text blobs are cached"; Vulkan resize fix.

**GPU backends per OS** (source at tag `12.2.1`):
- Windows: `Win32RenderingMode` = `AngleEgl` (default; OpenGL ES over D3D via ANGLE) → `Software`.
  Opt-in: `Wgl`, `Vulkan`. `Win32CompositionMode` default order: `WinUIComposition` →
  `DirectComposition` → `RedirectionSurface`. `LowLatencyDxgiSwapChain` is documented as "only
  recommended if low input latency is desirable, and there is no need for the transparency and
  styling / blurring offered by WinUIComposition"
  ([Win32PlatformOptions.cs](https://raw.githubusercontent.com/AvaloniaUI/Avalonia/12.2.1/src/Windows/Avalonia.Win32/Win32PlatformOptions.cs)).
  This is a direct **latency vs. acrylic trade-off**.
- macOS: `AvaloniaNativeRenderingMode` default `Metal` → `OpenGl` → `Software`
  ([AvaloniaNativePlatformExtensions.cs](https://raw.githubusercontent.com/AvaloniaUI/Avalonia/12.2.1/src/Avalonia.Native/AvaloniaNativePlatformExtensions.cs)).
  Note that the XML doc comment there still says the default is OpenGl, but the code lists Metal first.
- Linux X11: `X11RenderingMode` default `Glx` → `Software`. Opt-in: `Egl`, `Vulkan`
  ([X11Platform.cs](https://raw.githubusercontent.com/AvaloniaUI/Avalonia/12.2.1/src/Avalonia.X11/X11Platform.cs)).
  Avalonia 11.3.22 and 12.1 added NVIDIA EGL workarounds.
- Linux Wayland: native backend (`Avalonia.Wayland`, MIT on NuGet, 12.1.0+) is **experimental and
  opt-in** (`UseWayland()`; not picked by `UsePlatformDetect()`). It uses EGL with an optional dmabuf path.
  "KDE-specific features (global app menu, window icons, blur-behind) are planned as follow-ups"
  ([12.1 blog](https://avaloniaui.net/blog/release-12-1)). Otherwise apps run under XWayland.
  An earlier Avalonia post (2025-09-19) said AGPL/commercial dual-licensing of Wayland was "under
  consideration" ([blog](https://avaloniaui.net/blog/bringing-wayland-support-to-avalonia)), but the
  shipped NuGet package's nuspec says MIT.

**Custom drawing and GPU access** ([custom rendering docs](https://docs.avaloniaui.net/docs/graphics-animation/custom-rendering)):
- `Render(DrawingContext)` provides `DrawGlyphRun` for pre-shaped glyphs and `FormattedText`/`TextLayout`.
  This is the simplest route; the Iciclecreek terminal uses it. It is not an atlas.
- `ICustomDrawOperation` runs in the render pass. `ISkiaSharpApiLeaseFeature.Lease()` returns
  `SkCanvas`, `GrContext`, `SkSurface` and `TryLeasePlatformGraphicsApi()`, which returns an
  `IPlatformGraphicsContext`. All of these are marked `[Unstable]`
  ([source @12.2.1](https://raw.githubusercontent.com/AvaloniaUI/Avalonia/12.2.1/src/Skia/Avalonia.Skia/ISkiaSharpApiLeaseFeature.cs)).
  With Skia you can approximate an atlas: keep a glyph atlas `SKImage` (GPU-backed via `GrContext`)
  and draw with `SKCanvas.DrawAtlas` / `DrawVertices`. Skia's GPU backend also keeps its own internal glyph
  atlas for text, so drawing cached `SKTextBlob`s is already atlas-backed inside Skia. This is
  general Skia background knowledge and was not re-verified in this pass.
  The docs warn that `ICustomDrawOperation` "bypasses Avalonia's scene graph caching".
- `CompositionCustomVisualHandler` gives per-frame callbacks on the render thread (`RequestNextFrameRendering`).
- **GPU interop** (`ICompositionGpuInterop`, `CompositionDrawingSurface`): import an external GPU
  image and semaphores, then `UpdateWithKeyedMutexAsync` / `UpdateWithTimelineSemaphoresAsync`. Handle
  types: images `D3D11TextureNtHandle`/`VulkanOpaqueNtHandle` and semaphores `D3D11Fence`/`VulkanOpaqueNtHandle`
  on Windows; image `IOSurfaceRef` and semaphore `MetalSharedEvent` on macOS (no Metal texture handle is listed;
  inference: a Metal renderer would have to draw into an IOSurface-backed texture); images `DmaBuf`/`VulkanOpaqueFd` and semaphore
  `VulkanOpaqueFd` on Linux ([docs](https://docs.avaloniaui.net/docs/graphics-animation/custom-rendering),
  [API](https://docs.avaloniaui.net/api/avalonia/rendering/composition/icompositiongpuinterop)).
  This lets an **own D3D11/Vulkan/Metal atlas renderer** produce the terminal surface while Avalonia
  composes panels, overlays and effects around and over it. The cost is cross-API synchronization
  and one extra composition copy/blend per frame (latency not measured).
- `OpenGlControlBase` gives a GL context inside a control. It is the classic route on ANGLE/GLX/EGL.
- Third-party GPU renderers for Avalonia exist only as previews (e.g. `ProGPU.Avalonia.*`; VelloSharp).
  They are not evaluated.

**Window transparency / "glass"** (`TransparencyLevelHint` list with fallback; `Background` must be
`Transparent`; check `ActualTransparencyLevel`):
- Windows: all levels. `Transparent` (7+), `Blur`, `AcrylicBlur` (10 1803+), `Mica` (11 only). Windows
  can suppress them in battery saver or RDP ([Windows guide](https://docs.avaloniaui.net/docs/platform-specific-guides/windows)).
  Acrylic needs the `WinUIComposition` mode (see above).
- macOS: the docs say "macOS supports only Transparent". However, the source at 12.2.1 maps `AcrylicBlur` →
  `AvnWindowTransparencyMode.Blur` → shows an `NSVisualEffectView` with
  `NSVisualEffectBlendingModeBehindWindow` (HUDWindow material on 10.14+)
  ([TopLevelImpl.cs](https://raw.githubusercontent.com/AvaloniaUI/Avalonia/12.2.1/src/Avalonia.Native/TopLevelImpl.cs),
  [AutoFitContentView.mm](https://raw.githubusercontent.com/AvaloniaUI/Avalonia/12.2.1/native/Avalonia.Native/src/OSX/AutoFitContentView.mm),
  [WindowBaseImpl.mm](https://raw.githubusercontent.com/AvaloniaUI/Avalonia/12.2.1/native/Avalonia.Native/src/OSX/WindowBaseImpl.mm)).
  So **behind-window vibrancy exists on macOS but is undocumented** and the material is fixed.
- Linux X11: `Transparent` when a compositor is running. `Blur` **only when the WM name is "KWin"**, via
  `_KDE_NET_WM_BLUR_BEHIND_REGION` ([TransparencyHelper.cs @12.2.1](https://raw.githubusercontent.com/AvaloniaUI/Avalonia/12.2.1/src/Avalonia.X11/TransparencyHelper.cs)).
  On any other X11 WM (e.g. GNOME/Mutter), Avalonia reports Blur as unsupported, so expect plain
  transparency. As of the 12.1 blog (2026-07-08), the native Wayland backend had no blur-behind
  ("planned"). The 12.2.0 notes read did not mention Wayland blur, but that list was truncated, so
  12.2.x status is unconfirmed.
- Portable alternative: 12.2's in-app `BackdropEffect` (blur of the app's own content) works
  regardless of the OS, but it cannot blur the desktop behind the window.

**NativeAOT.** Officially documented: `PublishAot`, `IsAotCompatible` on all projects, compiled bindings,
no runtime XAML loading. `BuiltInComInteropSupport=false` is "Necessary before Avalonia 12.0"
([docs](https://docs.avaloniaui.net/docs/deployment/native-aot)). Limitations: dynamic control creation
needs trimmer config, and some third-party controls are not AOT-compatible. The Ntilde terminal ships
NativeAOT bundles for win-x64, linux-x64, linux-arm64 and osx-arm64 on Avalonia ([repo](https://github.com/benyblack/ntilde)).

**IME.** The docs table lists Windows Full, macOS Full, Linux "Full, through IBus or Fcitx". A
custom text-input control (the terminal surface) must implement `TextInputMethodClient`
(`CursorRectangle`, `SetPreeditText`, surrounding text) and register on focus
([text input docs](https://docs.avaloniaui.net/docs/input-interaction/text-input)). The X11 options
note that IME is enabled by default only if the user's input language is Mandarin, Japanese,
Vietnamese or Korean (X11Platform.cs @12.2.1). Wayland `text-input` support in the new backend
is not verified.

**Accessibility.** AutomationPeer model; UIA on Windows, NSAccessibility on macOS, AT-SPI2 on
Linux (12.0+). Custom controls override `OnCreateAutomationPeer`
([docs](https://docs.avaloniaui.net/docs/app-development/accessibility)). A terminal needs a
text-range provider (UIA TextPattern-like) for screen readers to read the buffer. No
`ITextProvider` was found at the expected path in 12.2.1 (`Automation/Provider/IValueProvider.cs`
exists). Whether a text-pattern equivalent exists is **not verified**.

**Fonts and shaping.** HarfBuzz shaping (Avalonia.HarfBuzz → HarfBuzzSharp 8.3.1.3). The platform
font manager handles fallback, and 12.1 reworked fallback itemization. Color emoji come via Skia. A
terminal still needs its own cell-grid layout (monospace advance, wide chars, ligature policy). Avalonia's
`TextLayout` is a paragraph layout engine and is not suited to per-cell layout.

### 3. Uno Platform (current major: 7)

- **Version/licence:** `Uno.WinUI` 7.0.65 published 2026-11-13 (stable). 7.1 is in `-dev`. Apache-2.0
  (nuspec). 7.0 was covered by [InfoQ on 2026-11-16](https://infoq.com/news/2026/11/Uno-Platform-6-7-targets)
  (the URL slug says 6.7 but the article is about 7.0).
- **As of 7.0** (the coverage doesn't separate 6.7 from 7.0 changes): native rendering retired (Skia everywhere; native views can still be embedded).
  "On Android, Windows and Linux, Skia now renders through Vulkan by default." SkiaSharp 4 is the default
  (Uno co-maintains SkiaSharp). WebGPU backend (wgpu-native outside the browser). AT-SPI screen-reader
  support. Mac Catalyst removed; macOS uses the `net10.0-desktop` head. Apps target net10.0 by default.
  Libraries built for 6.x must be rebuilt (same source).
- **6.6 (blog 2026-07-29):** NativeAOT on Android, iOS, Linux, macOS and Windows. Vulkan was opt-in then
  (OpenGL default). Complete IME composition on all main targets. Automatic font fallback. **Mica
  and Acrylic window backdrops on macOS**. Screen readers on Windows, macOS and WASM; Linux "planned"
  ([blog](https://platform.uno/blog/uno-platform-6-6/), [AOT docs](https://platform.uno/docs/articles/features/native-aot.html)).
  AOT limitations: no `Assembly.LoadFile`, no Reflection.Emit, and `CoreWebView2` doesn't work under AOT on
  Linux/Windows.
- **Linux:** Skia Desktop supports **X11** (and Wayland only via XWayland compatibility, with a DPI-scaling
  caveat) plus a framebuffer target. No native Wayland is documented. Backend order: Vulkan → OpenGL →
  software ([Skia desktop docs](https://platform.uno/docs/articles/features/using-skia-desktop.html)).
- **Custom drawing:** `SKCanvasElement` (Uno.WinUI.Graphics2DSK) draws into the app's existing Skia canvas
  (hardware accelerated, no extra copy). It is unavailable on the WinAppSDK head
  ([docs](https://platform.uno/docs/articles/controls/SKCanvasElement.html)). **No documented equivalent
  of Avalonia's GPU-interop surface or `GRContext` lease was found**, so an own D3D/Vulkan/Metal atlas
  renderer inside Uno is unverified.
- **Window blur on Windows/Linux** under the Skia desktop head: not documented in what was found.

### 4. .NET MAUI

- Microsoft's supported platforms for .NET MAUI 11: Android (API 24+), iOS 12.2+, macOS 12+ **via Mac
  Catalyst**, Windows 10 1809+/11 via WinUI 3; plus Samsung-provided Tizen. **No Linux**
  ([MS Learn, updated 2026-09](https://learn.microsoft.com/en-us/dotnet/maui/supported-platforms)).
  `Microsoft.Maui.Controls` 11.0.10 published 2026-11-11.
- Linux/browser comes only through Avalonia's MAUI backend (`Avalonia.Controls.Maui`). It is built with the
  MAUI team, but the latest NuGet is `11.0.0-rc.3.26301.1434` (still prerelease on 2026-12-03)
  ([NuGet](https://www.nuget.org/packages/Avalonia.Controls.Maui), [announcement](https://avaloniaui.net/blog/net-maui-is-coming-to-linux-and-the-browser-powered-by-avalonia)).
  A community `open-maui/maui-linux` project exists (not evaluated).
- MAUI's native-control model (WinUI/AppKit-via-Catalyst) gives **no common GPU surface**. A terminal would
  need a per-platform renderer anyway. MAUI adds a layer without solving the rendering problem.

### 5. Custom renderer: Silk.NET / Vortice / Metal bindings + own windowing

- **Silk.NET** (MIT, .NET Foundation): latest stable **2.23.0 (2026-01-23)**. It provides windowing/input (GLFW/SDL
  backends), OpenGL, Vulkan, WebGPU, and D3D11/12 bindings (the D3D packages were not re-checked in this pass). **3.0 is in preview**. Preview 1 rewrote bindings
  for OpenGL, OpenAL, OpenCL, OpenXR, SDL3 and Vulkan in an "AOT-friendly" style, and removed SDL2
  ([changelog](https://dotnet.github.io/Silk.NET/docs/v3/CHANGELOG)). No Metal bindings in Silk.NET were found.
- **Vortice.Windows** (MIT): 3.8.3 (2026-03-04). It covers D3D11, D3D12, DXGI, DirectWrite, Direct2D and DirectComposition.
  Windows only.
- **Metal from .NET:** the official `net*-macos` workload (dotnet/macios) includes Metal/AppKit bindings.
  Community: `SharpMetal` 1.1.0 and `Metal.NET` (auto-generated, claims AOT/trimming-ready)
  ([NuGet](https://www.nuget.org/packages/SharpMetal/), [Metal.NET](https://www.nuget.org/packages/Metal.NET)).
- **Windowing alternatives:** SDL3 C# bindings (`ppy.SDL3-CS` 2026.1002.1; `SDL3-CS` previews), Silk.NET.Windowing.
- **What you'd have to build yourself:** cross-platform text input/IME (SDL3 exposes text-editing/IME events; their depth was not verified), screen
  reader trees for UIA, NSAccessibility and AT-SPI, window blur per OS (DWM SystemBackdrop/Acrylic via DWM
  attributes; NSVisualEffectView; KWin blur protocol), and all chrome: tabs, menus, settings panel,
  floating panels, scroll bars and dialogs. This is the approach Ghostty, Alacritty and WezTerm take
  in Zig/Rust, but they do not ship rich panel UIs on the same surface.
- **Hybrid:** host the custom renderer **inside Avalonia** via GPU interop (section 2). This keeps the
  atlas renderer under your control, and Avalonia supplies windowing, IME, a11y, transparency and panels.

### 6. Text shaping, ligatures, emoji, fallback

- **HarfBuzzSharp** (MIT): latest 15.0.0.100 (2026-12, alongside SkiaSharp 4.159.0). SkiaSharp 4.0 stable
  (4.148.0, June 2026) added full OpenType variable-font axis control across SkiaSharp and HarfBuzzSharp
  and color-font palettes ([devblog](https://devblogs.microsoft.com/dotnet/skiasharp-4-0-stable/)).
  Avalonia 12.2.1 packages depend on HarfBuzzSharp 8.3.1.3 / SkiaSharp 3.119.4 (NuGet minimum-version
  dependencies). **Whether an Avalonia 12.2 app can run against SkiaSharp 4.x is unverified.** It is a
  major version with native-library changes, so assume no until tested (Avalonia binds to the native libSkia that its
  packages pull in).
- Terminal-specific shaping: shape per run of same-attribute cells. Ligatures come from HarfBuzz
  `liga`/`calt`. Wide-char/emoji width uses wcwidth/Unicode East-Asian-Width plus the emoji presentation
  policy. WT splits ligature quads to recolor partial ligatures (section 1).
- Font fallback: each stack must answer "which installed font has this codepoint". Skia's
  `SKFontManager.MatchCharacter` (used by Avalonia/Uno) does this over fontconfig, CoreText and DirectWrite.
  A custom renderer needs the same (DirectWrite `IDWriteFontFallback`, CoreText `CTFontCreateForString`,
  fontconfig).

### 7. Existing .NET terminal projects

| Project | Stack | Rendering | Platforms | Licence | Activity (2026-12-03) |
| --- | --- | --- | --- | --- | --- |
| [Ntilde](https://github.com/benyblack/ntilde) | .NET 10, Avalonia, SkiaSharp, Rust PTY backend | "text shaping and GPU glyph caching" in `Ntilde.Rendering` (Skia) | Win/Linux/macOS; **NativeAOT bundles** | MIT | ~23 stars; no GitHub releases listed; winget package exists |
| [Iciclecreek.Avalonia.Terminal](https://github.com/confetty-sh/Iciclecreek.Avalonia.Terminal) (fork of tomlm/…) | Avalonia 12, XTerm.NET emulation, Porta.Pty | Avalonia `DrawingContext`; throttled shared frame (30 FPS default); Sixel/Kitty images as Skia GPU textures | Win/Linux/macOS | MIT | NuGet 1.0.3 |
| [Centaur](https://github.com/Artmann/Centaur) | .NET 9, Avalonia, SkiaSharp, HarfBuzz, ConPTY | SkiaSharp (no atlas mentioned) | Windows only | MIT | 1 star |
| [SvcSystems.UI.Terminal](https://github.com/alexeyzimarev/SvcSystems.UI.Terminal) | Avalonia + XTerm.NET | not stated | – | not checked | – |

**No .NET terminal found has its own D3D/Vulkan/Metal glyph-atlas renderer.** All draw through
Avalonia and Skia. These are README-level claims and have not been benchmarked.

## Options compared

| Option | Platforms (desktop) | NativeAOT compatible? | Licence | Maturity / activity (2026-12-03) | Notes |
| --- | --- | --- | --- | --- | --- |
| **Avalonia 12.2** (Skia; ANGLE/WGL/Vulkan on Win, Metal/GL on macOS, GLX/EGL/Vulkan on X11) | Windows, macOS, Linux X11; Wayland experimental opt-in | **Yes**, documented; a shipping terminal (Ntilde) uses it | MIT (XPF, a WPF compatibility layer, is commercial) | Very active: 12.2.1 on 2026-12-01; roughly monthly patch releases | Best custom-render hooks: Skia lease with `GRContext`, `CompositionCustomVisualHandler`, **GPU interop (D3D11/Vulkan/Metal/dmabuf import)**. Transparency: Win all levels; macOS AcrylicBlur via NSVisualEffectView (undocumented); X11 blur only on KWin. IME on Win/macOS/IBus/Fcitx. A11y on UIA/NSAccessibility/AT-SPI2. Depends on SkiaSharp 3.119.4 (4.x untested) |
| **Uno Platform 7.0** (Skia; Vulkan default Win/Linux, Metal macOS; WebGPU option) | Windows, macOS, Linux X11 (Wayland via XWayland), framebuffer | **Yes** since 6.6 (desktop + mobile), with reflection caveats | Apache-2.0 | Active: 7.0.65 on 2026-11-13; 7.1 in dev | WinUI/XAML API. SkiaSharp 4 default. `SKCanvasElement` for custom Skia drawing; **no documented external-GPU-surface interop found**. Mica/Acrylic on macOS (6.6); Win/Linux blur not documented. IME "complete" per 6.6 blog, but Skia docs still say WIP. AT-SPI added in 7.0 |
| **.NET MAUI 11** | Windows (WinUI 3), macOS (Mac Catalyst); **no Linux** (only via Avalonia MAUI backend, still RC) | Partial (platform-dependent; not evaluated) | MIT | Microsoft-supported; 11.0.10 on 2026-11-11 | Native controls per OS, so no shared GPU surface. A terminal would need separate renderers per platform. Poor fit |
| **Custom: Silk.NET (Vulkan/GL/WebGPU + windowing)** | Win, macOS (via MoltenVK/GL), Linux X11/Wayland (through GLFW/SDL) | Likely; 3.0 bindings are explicitly "AOT-friendly". 2.x AOT not verified | MIT | 2.23.0 on 2026-01-23 (stable); 3.0 in preview | Full control over atlas, latency and present. **You own IME, a11y, blur, all UI chrome.** No Metal bindings |
| **Custom: Vortice.Windows (D3D11/12, DComp, DWrite)** | Windows only | Yes (source-generated COM interop; not re-verified) | MIT | 3.8.3 on 2026-03-04 | Closest to Windows Terminal's AtlasEngine design. Would need a separate Metal and Vulkan/GL path for other OSes |
| **Custom: Metal bindings** (dotnet/macios workload, SharpMetal 1.1.0, Metal.NET) | macOS only | Workload: yes (not re-verified); Metal.NET claims AOT-ready | MIT (SharpMetal/Metal.NET: per NuGet, not re-verified) | Community packages small | Needed only for a fully custom renderer on macOS |
| **Hybrid: Avalonia shell + own GPU atlas renderer via `ICompositionGpuInterop`** | as Avalonia | Yes, as long as the renderer is AOT-clean | MIT + own code | Interop API exists since 11.x; used by third-party 3D engines (e.g. HelixToolkit.Nex) | Avalonia supplies windowing, IME, a11y, transparency, panels and settings UI. The terminal grid is drawn by its own D3D11/Vulkan/Metal atlas renderer. Extra composition step and sync complexity; latency not measured |

## Implications for the design

- **Q-010 (UI framework/renderer).** The evidence favors a two-layer design: a UI shell framework plus
  a terminal-grid renderer behind an interface. This keeps the renderer swappable (R-008 modular):
  1. Skia-in-Avalonia (lease + atlas/`DrawAtlas`, or cached `SKTextBlob`s) as the first and simplest backend.
  2. Optionally, an own D3D11/Vulkan/Metal atlas renderer composed via Avalonia GPU interop, if
     measurements show Skia is the bottleneck.
  Avalonia is the only .NET stack found with documented import of external GPU surfaces on all three
  desktop OSes (on Linux this may need the opt-in EGL or Vulkan mode; see Uncertainties). Uno would need a deeper check before it could host option 2. MAUI is not viable because
  it has no Linux and no shared GPU surface.
- **Q-003 (platforms/order).** Windows has the richest glass (Mica/Acrylic), the best-documented
  Avalonia path and the most precedent (Windows Terminal). macOS is good (Metal default; vibrancy
  exists). Linux is weakest: X11 is fine, Wayland is experimental in Avalonia (XWayland otherwise),
  blur only on KDE, and GNOME gets plain transparency. If Linux is v1, accept "transparent, no blur"
  on GNOME.
- **R-005 (glassy transparency).** Spec it as "best effort per OS" with graceful fallback (Mica → Acrylic →
  Transparent+tint → opaque). On Windows, acrylic needs Avalonia's `WinUIComposition` mode. The
  lowest-latency mode (`LowLatencyDxgiSwapChain`) gives up acrylic, so **latency vs. glass is a
  real trade-off to decide (Q-030)**. Use 12.2's in-app `BackdropEffect` for glassy floating panels
  over the terminal (R-016); it works on every OS because it blurs app content, not the desktop.
  The edge-pulse effect (R-004) can be a composition/Skia overlay.
- **R-009 / Q-006 (NativeAOT).** Avalonia and Uno both support NativeAOT today, and a shipping Avalonia
  terminal publishes AOT on all three OSes. So the UI layer does **not** force R2R. The extension model
  (Q-006) remains the deciding factor. Keep XAML compiled and avoid runtime XAML loading in any case.
- **R-010 (net11.0).** Avalonia 12 targets .NET 10 and Uno 7 apps default to net10.0. Consuming them from
  a net11.0 app is normally fine, but AOT + net11.0 + Avalonia 12.2 is not verified (see Uncertainties).
- **Q-033 (accessibility).** Avalonia and Uno give UIA/NSAccessibility/AT-SPI for the chrome. The terminal
  grid itself needs a custom automation peer exposing text ranges, which is real work in any stack.
  A custom renderer stack would have to build all three platform a11y bridges from scratch.
- **IME / R-011 / Q-002.** The terminal surface must implement Avalonia's `TextInputMethodClient`
  (preedit, cursor rect). This is required for CJK input whether the shell or the app owns the input line.
- **R-013/R-014 (images, GIF, video).** Inline images map naturally to GPU textures in the same pass
  (Iciclecreek already draws Sixel/Kitty images via Skia GPU textures). Video needs a decoder that outputs
  GPU textures. Avalonia's GPU interop (dmabuf/IOSurface/D3D shared handles) is the path for zero-copy
  video frames. That belongs to Q-012.
- **Dependency skew risk.** Avalonia 12.2.1 depends on SkiaSharp 3.119.4 / HarfBuzzSharp 8.3.1.3, and running on 4.x is untested. Do not plan on SkiaSharp 4
  features (Graphite, newer HarfBuzz) until Avalonia ships a release built on them.

## Uncertainties

- **Performance of Skia-in-Avalonia vs. a dedicated atlas renderer** for terminal workloads (throughput,
  input-to-photon latency) is unmeasured. No published benchmark of a .NET terminal was found.
- **macOS blur in Avalonia:** source (12.2.1) maps `AcrylicBlur` to `NSVisualEffectView`, but the official docs
  say only `Transparent` is supported. Real-world behaviour on macOS 26 was not tested. The material is
  hard-coded (HUDWindow).
- **KDE blur for XWayland clients:** whether KWin on Wayland honours `_KDE_NET_WM_BLUR_BEHIND_REGION` for an
  Avalonia X11 window running under XWayland was not verified. Wayland-native blur protocols
  (`org_kde_kwin_blur`, `ext-background-effect`) are not in Avalonia yet.
- **Avalonia Wayland backend:** IME (`text-input-v3`), fractional scaling, decorations and licence
  intent beyond the MIT nuspec were not verified.
- **Avalonia accessibility for text content:** no text-range/TextPattern provider was found at the expected
  path. Whether screen readers can read a custom terminal grid with stock Avalonia APIs is unverified.
- **Avalonia GPU interop on macOS (IOSurface/Metal) and Linux (dmabuf/Vulkan FD):** API docs list
  the handle types, but no first-party sample for each OS was verified, and present latency is unknown.
  On X11 the default renderer is GLX, while dma-buf import landed in the EGL backend (12.2), so Linux
  interop may require opting into `X11RenderingMode.Egl` or `Vulkan`.
- **Raw GPU draws inside Avalonia's render pass** via `TryLeasePlatformGraphicsApi()` (instead of the
  composition interop surface) were not tested. Their state-restoration rules are undocumented.
- **Uno:** whether any API exposes `GRContext` or imports external GPU textures. Whether Mica/Acrylic exist
  on Windows/Linux under the Skia desktop head. The exact 7.0 release date (InfoQ only says "released";
  7.0.65 was published 2026-11-13). Conflicting statements on IME completeness.
- **Silk.NET 3.0:** a mirror claimed Preview 4 is "production-ready"; only Preview 1 was verified from
  official docs. NativeAOT behaviour of Silk.NET 2.23 was not verified.
- **net11.0 + Avalonia 12.2 + NativeAOT:** .NET 11.0.0 is GA on NuGet. Avalonia 12 officially targets .NET 10.
  No Avalonia statement about .NET 11 was found.
- **WezTerm shaping/atlas details** and **Ghostty's per-platform shaper selection** were inferred from file
  names and docs. They were not read in full.
- **.NET terminal projects:** maturity, VT conformance and performance claims are README-level only.
- **Avalonia MAUI backend:** still `rc.3` on NuGet at the time of checking. GA timing is unknown.

## Fact-check notes

Fact-check pass on 2026-12-03. Avalonia source was read directly from the `12.2.1` tag on
raw.githubusercontent.com, and NuGet data came from the registration API. Avalonia docs pages were
read through a summarising fetch tool ("page summary").

**Confirmed**
- **Skia lease.** `ISkiaSharpApiLeaseFeature`, `ISkiaSharpApiLease` (`SkCanvas`, `GrContext`,
  `SkSurface`, `CurrentOpacity`, `TryLeasePlatformGraphicsApi()`) and
  `ISkiaSharpPlatformGraphicsApiLease` are all `[Unstable]`
  ([source](https://raw.githubusercontent.com/AvaloniaUI/Avalonia/12.2.1/src/Skia/Avalonia.Skia/ISkiaSharpApiLeaseFeature.cs)).
- **X11 blur.** `IsSupported(Blur)` returns `_globals.IsCompositionEnabled && _globals.WmName == "KWin"`
  and sets `_KDE_NET_WM_BLUR_BEHIND_REGION`
  ([TransparencyHelper.cs](https://raw.githubusercontent.com/AvaloniaUI/Avalonia/12.2.1/src/Avalonia.X11/TransparencyHelper.cs)).
- **macOS blur.** `TopLevelImpl.cs` maps `AcrylicBlur` to `AvnWindowTransparencyMode.Blur`.
  `WindowBaseImpl.mm` calls `ShowBlur`, and `AutoFitContentView.mm` creates an `NSVisualEffectView`
  with `NSVisualEffectBlendingModeBehindWindow`. The Windows platform guide still says "macOS
  supports only `Transparent`" (page summary), so the docs/source conflict stands.
- **Win32 options.** The `LowLatencyDxgiSwapChain` remark is quoted correctly. Defaults are
  `RenderingMode = { AngleEgl, Software }` and composition `WinUIComposition` → `DirectComposition`
  → `RedirectionSurface`
  ([Win32PlatformOptions.cs](https://raw.githubusercontent.com/AvaloniaUI/Avalonia/12.2.1/src/Windows/Avalonia.Win32/Win32PlatformOptions.cs)).
- **Wayland (12.1).** The blog says "considered experimental, so it isn't picked up by
  `UsePlatformDetect()` yet". It is enabled with `UseWayland()`, renders "through EGL (with an
  optional dmabuf path)", and KDE blur-behind is a planned follow-up
  ([blog](https://avaloniaui.net/blog/release-12-1), page summary).
- **NativeAOT.** `PublishAot`, `IsAotCompatible` and compiled bindings are required, and
  `BuiltInComInteropSupport=false` is "Necessary before Avalonia 12.0"
  ([docs](https://docs.avaloniaui.net/docs/deployment/native-aot), page summary).
- **Packages.**
  - Avalonia.Skia 12.2.1 (2026-12-01, MIT) depends on SkiaSharp `[3.119.4, )`.
  - SkiaSharp 4.159.0 was published 2026-12-02 (MIT).
- **MAUI.** The supported-platforms page (ms.date 2026-09-08) has a `net-maui-11.0` moniker listing
  Android API 24+, iOS 12.2+, macOS 12+ via Mac Catalyst and Windows 10 1809+/11, plus
  Samsung-provided Tizen. There is no Linux
  ([page](https://learn.microsoft.com/en-us/dotnet/maui/supported-platforms)).

**Corrected**
- **12.1 date.** NuGet `published` for Avalonia 12.1.0 is 2026-07-09. 2026-07-08 is the blog post
  date.
- **GPU-interop handle types on macOS.** Metal is only a semaphore type (`MetalSharedEvent`); the
  image type is `IOSurfaceRef`. Fetching the
  [custom rendering docs](https://docs.avaloniaui.net/docs/graphics-animation/custom-rendering) HTML
  directly and grepping it found exactly these handle names: `D3D11TextureNtHandle`,
  `VulkanOpaqueNtHandle`, `D3D11Fence`, `IOSurfaceRef`, `MetalSharedEvent`, `DmaBuf` and
  `VulkanOpaqueFd`. The page lists no KMT or global "shared handle" variant. The Findings text now
  lists these names.
- **HarfBuzzSharp.** Confirmed as well: Avalonia.HarfBuzz 12.2.1 depends on HarfBuzzSharp
  `[8.3.1.3, )` (NuGet registration).

**Not re-checked in this pass:** the Uno Platform 6.6/7.0 claims (including the InfoQ article), and the Windows Terminal AtlasEngine README
wording.
