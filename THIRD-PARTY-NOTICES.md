# Third-party notices

xTerminal is licensed under GPL-3.0 (D-011). Every dependency is checked for GPL-3.0
compatibility before it's added (`contributing/process.md`). This file lists each one, its
licence, and whether it ships in the app.

| Package | Version | Licence | Ships in the app | Used for |
| --- | --- | --- | --- | --- |
| Avalonia | 12.2.1 | MIT | Yes (from M1) | UI framework (D-013) |
| Avalonia.Skia, Avalonia.HarfBuzz, Avalonia.Remote.Protocol | 12.2.1 | MIT | Yes (from M1) | Rendering and text shaping, pulled in by Avalonia |
| Avalonia.Themes.Fluent | 12.2.1 | MIT | Yes (from M1) | Base control theme |
| Avalonia.Desktop | 12.2.1 | MIT | Yes (from M1) | Desktop startup for `xTerminal.exe` |
| Avalonia.Win32, Avalonia.X11, Avalonia.Native, Avalonia.FreeDesktop, Avalonia.FreeDesktop.AtSpi | 12.2.1 | MIT | Yes (from M1) | Platform backends, pulled in by Avalonia.Desktop |
| Avalonia.Angle.Windows.Natives | 2.1.27548.20260419 | BSD-3-Clause (ANGLE, licence file in the package) | Yes (from M1) | OpenGL ES on Direct3D for the Windows backend, pulled in by Avalonia.Win32 |
| Tmds.DBus.Protocol | 0.94.1 | MIT | Yes (from M1) | D-Bus client for the Linux backend, pulled in by Avalonia.FreeDesktop |
| Avalonia.Fonts.Inter | 12.2.1 | MIT (the Inter font itself: SIL OFL 1.1) | Yes (from M1) | UI font (D-025) |
| SkiaSharp (with native assets) | 3.119.4 | MIT | Yes (from M1) | Pulled in by Avalonia.Skia |
| HarfBuzzSharp (with native assets) | 8.3.1.3 | MIT | Yes (from M1) | Pulled in by Avalonia |
| MicroCom.Runtime | 0.11.7 | MIT | Yes (from M1) | Pulled in by Avalonia |
| Avalonia.BuildServices | 12.0.0 | MIT | No (build time only) | Pulled in by Avalonia. Collects anonymous build telemetry unless `AVALONIA_TELEMETRY_OPTOUT=1` is set; CI sets it |
| Avalonia.Headless, Avalonia.Headless.XUnit | 12.2.1 | MIT | No (tests, benchmarks) | Headless UI tests (§10.7); Avalonia.Headless also runs the keystroke-latency harness (`bench/XTerminal.Latency`) |
| xunit.v3 | 3.2.2 | Apache-2.0 | No (tests) | Test framework (D-076) |
| xunit.runner.visualstudio | 3.1.5 | Apache-2.0 | No (tests) | Test runner |
| Microsoft.NET.Test.Sdk (and the test platform it pulls in) | 18.12.0 | MIT | No (tests) | `dotnet test` support |
| BenchmarkDotNet, BenchmarkDotNet.Annotations | 0.16.0-preview.2 | MIT | No (benchmarks) | Benchmark harness (`bench/XTerminal.Benchmarks`, §10.7). A preview: 0.15.8, the latest stable, doesn't recognise .NET 11 |
| Perfolizer, Pragmastat | 0.7.5, 14.0.1 | MIT | No (benchmarks) | Statistics, pulled in by BenchmarkDotNet |
| CommandLineParser | 2.9.1 | MIT (licence file in the package) | No (benchmarks) | Command-line options, pulled in by BenchmarkDotNet |
| Iced, Gee.External.Capstone | 1.21.0, 2.3.0 | MIT (Capstone.NET bundles the native Capstone library, BSD-3-Clause upstream) | No (benchmarks) | Disassembly diagnoser, pulled in by BenchmarkDotNet |
| Microsoft.CodeAnalysis.CSharp, Microsoft.CodeAnalysis.Common, Microsoft.CodeAnalysis.Analyzers | 5.6.0, 5.6.0, 5.3.0 | MIT | No (benchmarks) | Pulled in by BenchmarkDotNet |
| Microsoft.Diagnostics.Runtime, Microsoft.Diagnostics.Tracing.TraceEvent, Microsoft.Diagnostics.NETCore.Client | 4.1.745802, 3.2.5, 0.2.661903 | MIT | No (benchmarks) | Diagnosers, pulled in by BenchmarkDotNet |
| Azure.Core, Azure.Identity, System.ClientModel, System.Memory.Data, Microsoft.Identity.Client, Microsoft.Identity.Client.Extensions.Msal, Microsoft.IdentityModel.Abstractions | 1.53.0, 1.21.0, 1.10.0, 10.0.3, 4.83.1, 4.83.1, 8.14.0 | MIT | No (benchmarks) | Pulled in by Microsoft.Diagnostics.Runtime |
| Microsoft.Bcl.AsyncInterfaces, System.Security.Cryptography.ProtectedData | 10.0.11, 4.5.0 | MIT (ProtectedData: licence URL to the .NET corefx licence) | No (benchmarks) | Pulled in by BenchmarkDotNet and Microsoft.Identity.Client.Extensions.Msal |
| Inno Setup (build tool, not a package; installed in CI with Chocolatey) | 6.7.1 | Inno Setup License (permissive, zlib-style: use, change and redistribute, keeping the copyright notices; text at jrsoftware.org/files/is/license.txt). The authors ask commercial users to buy a licence | No; its setup and uninstaller code is part of the installer (`build/installer/xTerminal.iss`, AQ-49) | Builds the per-user installer |
| deniszykov.WebSocketListener | 4.2.19 | MIT (licence URL) | No (benchmarks) | Pulled in by BenchmarkDotNet |
| Microsoft.DotNet.ILCompiler, runtime.win-x64.Microsoft.DotNet.ILCompiler | Matches the SDK in `global.json` (implicit; not in `Directory.Packages.props`) | MIT (part of .NET) | Its NativeAOT runtime is compiled into `xterminal-bridge.exe` (build plan 7.4) | The NativeAOT compiler, referenced by the SDK when `src/XTerminal.Helpers` is published with `PublishAot`. No new package is added to any project |
