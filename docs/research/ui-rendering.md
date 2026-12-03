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
  `CompositionDrawingSurface`. Route (b) is what Windows Terminal/Ghostty-style renderers
  need. ([custom rendering docs](https://docs.avaloniaui.net/docs/graphics-animation/custom-rendering))
- **Window "glass" is uneven across OSes in every stack.** In Avalonia: Windows gets
  Transparent/Blur/AcrylicBlur/Mica. On macOS, AcrylicBlur maps to an `NSVisualEffectView`
  behind-window blur in source, although the docs say "Transparent only". On Linux X11, Blur
  works only under KWin. Avalonia's own Wayland blur-behind is "planned", and nothing covers
  GNOME. ([X11 source](https://raw.githubusercontent.com/AvaloniaUI/Avalonia/master/src/Avalonia.X11/TransparencyHelper.cs),
  [macOS source](https://raw.githubusercontent.com/AvaloniaUI/Avalonia/master/src/Avalonia.Native/TopLevelImpl.cs),
  [12.1 blog](https://avaloniaui.net/blog/release-12-1))
- **Avalonia 12.2 (2026-11-23) added in-app backdrop effects and composition brushes.**
  These are relevant to glassy floating panels drawn *over the terminal*, which don't depend
  on the OS compositor. ([12.2.0 release](https://github.com/AvaloniaUI/Avalonia/releases/tag/12.2.0))
- **Uno Platform 7.0 (Apache-2.0, Nov 2026) is a credible alternative.** It is Skia-only now,
  uses Vulkan by default on Windows/Linux, ships SkiaSharp 4, supports NativeAOT on desktop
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

