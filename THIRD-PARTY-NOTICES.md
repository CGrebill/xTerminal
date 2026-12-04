# Third-party notices

xTerminal is licensed under GPL-3.0 (D-011). Every dependency is checked for GPL-3.0
compatibility before it's added (`contributing/process.md`). This file lists each one, its
licence, and whether it ships in the app.

| Package | Version | Licence | Ships in the app | Used for |
| --- | --- | --- | --- | --- |
| Avalonia | 12.2.1 | MIT | Yes (from M1) | UI framework (D-013) |
| Avalonia.Skia, Avalonia.HarfBuzz, Avalonia.Remote.Protocol | 12.2.1 | MIT | Yes (from M1) | Rendering and text shaping, pulled in by Avalonia |
| Avalonia.Themes.Fluent | 12.2.1 | MIT | Yes (from M1) | Base control theme |
| Avalonia.Fonts.Inter | 12.2.1 | MIT (the Inter font itself: SIL OFL 1.1) | Yes (from M1) | UI font (D-025) |
| SkiaSharp (with native assets) | 3.119.4 | MIT | Yes (from M1) | Pulled in by Avalonia.Skia |
| HarfBuzzSharp (with native assets) | 8.3.1.3 | MIT | Yes (from M1) | Pulled in by Avalonia |
| MicroCom.Runtime | 0.11.7 | MIT | Yes (from M1) | Pulled in by Avalonia |
| Avalonia.BuildServices | 12.0.0 | MIT | No (build time only) | Pulled in by Avalonia. Collects anonymous build telemetry unless `AVALONIA_TELEMETRY_OPTOUT=1` is set; CI sets it |
| Avalonia.Headless, Avalonia.Headless.XUnit | 12.2.1 | MIT | No (tests) | Headless UI tests (§10.7) |
| xunit.v3 | 3.2.2 | Apache-2.0 | No (tests) | Test framework (D-076) |
| xunit.runner.visualstudio | 3.1.5 | Apache-2.0 | No (tests) | Test runner |
| Microsoft.NET.Test.Sdk (and the test platform it pulls in) | 18.12.0 | MIT | No (tests) | `dotnet test` support |
