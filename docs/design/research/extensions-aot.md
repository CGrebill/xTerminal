# Extension model vs. NativeAOT / ReadyToRun

Checked: 2026-12-03

Scope: what NativeAOT and ReadyToRun (R2R) each allow for runtime extensibility in modern .NET
(9/10/11), and which extension architectures fit each. Covers in-process .NET plugins,
out-of-process JSON-RPC extensions, WASM plugins, embedded scripting, hybrid hosting, and how
existing terminals do extensions. This is evidence for the open decisions on compilation mode
(R2R vs. NativeAOT) and on the extension model. It is not a decision.

How things were checked:
- Official docs: Microsoft Learn, VS Code API docs, Windows Terminal docs, WezTerm docs, GNU GPL FAQ.
- NuGet metadata: versions, publish dates and licences, from the registration and search APIs.
- Downloaded `.nupkg` files, inspected for target frameworks, native RIDs and the
  `IsAotCompatible`/`IsTrimmable` assembly-metadata markers, plus a `strings` scan for
  dynamic-code API names.
- GitHub HTML pages (issues, PRs, READMEs, release lists), read through a summarising fetch tool.
  The GitHub API itself was **blocked** from this environment.
- **Quotation caveat:** the fetch tool paraphrases pages with a small model. Only the Microsoft
  Learn pages and the GNU GPL FAQ came back as raw text, so only those quotes are verbatim.
  Wording attributed to GitHub threads, the Island blog, the StreamJsonRpc docs, Avalonia,
  VS Code and WezTerm pages is paraphrase.
- gnu.org's licence list could not be fetched (503 / connection closed). The GPL FAQ could.

Evidence grades used below:
- **documented**: the project or vendor states it.
- **marker only**: an assembly-metadata marker or API name was found by inspection. This is not
  proof of behaviour.
- **reported**: issue reports or third-party posts.
- **unverified**: inference or not checked.

## Summary

- **NativeAOT cannot load managed plugin assemblies at runtime.** Microsoft lists "No dynamic
  loading, for example, `Assembly.LoadFile`" and "No runtime code generation" as NativeAOT
  limitations (Learn, page dated 2026-11-03). A custom `AssemblyLoadContext` + DLL-in-a-folder
  plugin model is therefore **only possible with a JIT host** (framework-dependent, self-contained,
  R2R or composite R2R). .NET 11 (GA 2026-11-10) did not change this.
- **R2R keeps the full runtime: JIT, `AssemblyLoadContext` and Reflection.Emit.** In-process .NET
  plugins work as usual. The costs:
  - R2R assemblies are about **2-3x larger** than IL-only ones.
  - Composite R2R requires self-contained deployment.
  - **Trimming is effectively off the table** for a host that loads third-party plugins. Microsoft
    names "dynamic assembly loading" as a known trimming incompatibility.
- **No published desktop comparison of NativeAOT vs. R2R vs. composite R2R was found.** The only
  numeric comparison is an ASP.NET minimal-API benchmark on Linux (startdebugging.net, 2026-05):
  - startup: 37 ms NativeAOT vs. 84 ms R2R
  - working set: 18 MB vs. 39 MB
  - publish size: 13 MB vs. 91 MB

  Its provenance is weak (AI-assisted site, and a suspicious build string), so treat it as
  directional only. The repo must measure its own.
- **.NET 11 raised the R2R code target to x86-64-v3 (AVX2) on Windows and Linux.** Microsoft
  warns of "additional startup overhead" on supported hardware below that level. My reading,
  not documented, is that R2R code is skipped there and methods are JIT-compiled. This affects
  R2R, not NativeAOT.
- **A hybrid is technically possible but not supported for third parties.** A NativeAOT executable
  can start CoreCLR through `hostfxr` in the same process, and **Microsoft's own .NET 11 SDK does
  this**:
  - The .NET 11 SDK enables a NativeAOT `dotnet` entry point by default, and other commands
    "transparently fall back to the managed CLI" (SDK what's-new page).
  - The SDK design doc says that fallback runs through the hostfxr APIs in the same process.

  However:
  - No guidance supports it for third-party apps.
  - A live bug (dotnet/runtime#137854, opened 2026-11-18) comes from the two runtimes' signal
    handlers interfering.
  - It needs a CoreCLR runtime on disk, and it means two GCs.
- **Out-of-process extensions over JSON-RPC are the one model that is independent of the host's
  compilation mode.**
  - Extensions can be any language, including JIT-compiled .NET with full reflection.
  - They are crash-isolated and match how VS Code (extension host), LSP and Warp (MCP) work.
  - StreamJsonRpc 2.26.150 (MIT, 2026-10-19) documents a NativeAOT path: source-generated proxies
    plus `NerdbankMessagePackFormatter`, or the "semi-safe" `SystemTextJsonFormatter` with a
    source-generated `JsonSerializerContext`.
- **WASM plugins are viable but immature in .NET.**
  - Wasmtime .NET 50.0.1 (2026-11-06, Apache-2.0 WITH LLVM-exception) ships a new
    `Wasmtime.Components` API (found by inspecting the package). Its completeness is uncertain: a
    maintainer said "Resources" are still missing. Its NativeAOT/static-link PR #348 is still
    open, and it emits an IL2104 trim warning.
  - Extism.Sdk's last release is 1.10.0 (2025-12-01). There is no `win-arm64` native runtime
    package, and the sponsor company's focus has shifted.
- **Embedded scripting under NativeAOT:**
  - **Good candidates:** Jint 4.18.2 (JavaScript, BSD-2, 2026-11-30; its net10.0 build carries
    the `IsAotCompatible` marker) and Lua-CSharp 0.5.8 (pure C# Lua 5.2, MIT, 2026-10-25, source
    generator, no runtime IL generation).
  - **Poor fits:** NLua (native Lua via KeraLua) is reflection-based, contains Reflection.Emit
    references, and has open NativeAOT bug reports. PowerShell hosting (SDK 7.7.0, net11.0) is
    not expected to work under NativeAOT; run `pwsh` out of process instead.
- **Other terminals:**
  - WezTerm uses Lua config with hot reload, event hooks and git-URL plugins.
  - Windows Terminal only has declarative JSON "fragments" (profiles, schemes, actions; media
    since 1.24).
  - Warp (client open-sourced April 2026, AGPL/MIT) extends mainly through MCP servers and skills.
  - Hyper's JS/npm plugin model is in an **archived repo (2026-11-04)**.
  - Tabby (Electron/Angular) loads npm plugins.
- **GPLv3 (now chosen) interacts with the extension boundary.** In the GPL FAQ's view:
  - Dynamically linked or shared-address-space plugins that share data structures form a "single
    combined program".
  - Pipes, sockets and exec are "normally" separate programs.
  - Scripts that reach GPL facilities through interpreter "bindings" are effectively linked to
    them.

  An out-of-process protocol gives the clearest licence separation for third-party extensions.

## Findings

### 1. What NativeAOT allows and forbids (relevant to extensions)

- **Official limitations** ([Native AOT deployment overview](https://learn.microsoft.com/en-us/dotnet/core/deploying/native-aot/), ms.date 2026-11-03):
  - "No dynamic loading, for example, `Assembly.LoadFile`."
  - "No runtime code generation, for example, `System.Reflection.Emit`."
  - "Requires trimming."
  - It implies single-file compilation.
  - `System.Linq.Expressions` "always use their interpreted form".
  - No built-in COM on Windows.
  - Generic instantiations over structs are all pre-generated, which can grow the binary.
  - Supported targets (.NET 9+): Windows x64/Arm64/x86, Linux x64/Arm64/Arm, macOS x64/Arm64.
  - Linux binaries run only on the same or newer distro version than they were built on.
  - Status: documented.
- **What this means for `AssemblyLoadContext`:** the type exists in the NativeAOT CoreLib, but
  there is no loader behind it. A search snippet of
  [`AssemblyLoadContext.NativeAot.cs`](https://source.dot.net/System.Private.CoreLib/System/Runtime/Loader/AssemblyLoadContext.NativeAot.cs.html)
  shows `LoadFromAssemblyName` forwarding to `Assembly.Load`, which can resolve only assemblies
  compiled into the image. Status: reported; seen in a search snippet only, file not opened.
  - A practitioner write-up says the same in paraphrase: NativeAOT removed the assembly loader,
    so the team's plugin system could not survive in its existing form
    ([Island blog](https://www.island.io/blog/how-moving-to-net-nativeaot-broke-and-saved-our-plugin-system)).
    The page shows a date of 2026-11-12, which I could not cross-check.
- **Reflection still works for what the compiler kept.** Reflection by name on trimmed-away
  members fails silently or throws. Library authors should mark AOT-safe libraries with
  `<IsAotCompatible>true</IsAotCompatible>`, which turns on the trim, single-file and AOT
  analyzers.
  - **New in .NET 10:** `IsAotCompatible` is emitted as assembly metadata. Apps can set
    `VerifyReferenceAotCompatibility=true` to get warning IL3058 for references without it
    ([same Learn page](https://learn.microsoft.com/en-us/dotnet/core/deploying/native-aot/)).
  - Status: documented. This is the marker inspected in the package checks below.
- **JSON configuration needs source generation under AOT/trimming.**
  - System.Text.Json uses reflection by default. Source generation works through a
    `partial class : JsonSerializerContext` with `[JsonSerializable(typeof(T))]`, in metadata or
    fast-path ("Serialization") modes.
  - `JsonSerializerIsReflectionEnabledByDefault=false` makes reflection fallbacks throw early,
    and is automatically false when `PublishTrimmed` is on.
  - The non-generic `JsonStringEnumConverter` is not supported under NativeAOT; use
    `JsonStringEnumConverter<TEnum>` ([STJ source generation](https://learn.microsoft.com/en-us/dotnet/standard/serialization/system-text-json/source-generation),
    ms.date 2025-11-13).
  - Status: documented.
  - Implication: settings, keybindings and theme files are fine under NativeAOT, as long as their
    schema is known at build time. Plugin-defined settings with arbitrary shapes must be handled
    as `JsonNode`/`JsonElement`, not bound to plugin types.
- **.NET 11 NativeAOT changes are performance-only:**
  - interface dispatch through a shared helper, which reduces size at call sites;
  - `Assembly.GetCallingAssembly()` works when stack-trace data is present;
  - Runtime Async is supported under NativeAOT and R2R.

  Nothing in .NET 11 adds dynamic loading to NativeAOT
  ([What's new in .NET 11 runtime](https://learn.microsoft.com/en-us/dotnet/core/whats-new/dotnet-11/runtime),
  ms.date 2026-11-10, "last updated for the GA release"). Status: documented.

### 2. What ReadyToRun allows

- **R2R is precompiled native code stored alongside IL. The JIT stays available**, and tiered
  compilation later replaces hot R2R methods with JIT-optimised code. Assemblies "grow to between
  two to three times larger". R2R must be published for a specific RID
  ([ReadyToRun overview](https://learn.microsoft.com/en-us/dotnet/core/deploying/ready-to-run),
  ms.date 2021-08-23, page updated 2026-11-10). Status: documented.
- **Because the JIT and loader are present, everything a normal CoreCLR app can do still works**:
  `AssemblyLoadContext`, `AssemblyDependencyResolver`, collectible (unloadable) contexts,
  Reflection.Emit, compiled expression trees, and hosting PowerShell or Roslyn scripting.
  - Microsoft's plugin tutorial
    ([Create a .NET Core application with plugins](https://learn.microsoft.com/en-us/dotnet/core/tutorials/creating-app-with-plugin-support),
    ms.date 2026-02-04) describes the model:
    - a shared contract assembly referenced with `<Private>false</Private>` /
      `<ExcludeAssets>runtime</ExcludeAssets>`;
    - `<EnableDynamicLoading>true</EnableDynamicLoading>` in plugins;
    - one `AssemblyLoadContext` per plugin.
  - Plugins "can't introduce new frameworks into the process". The host must reference every
    shared framework that plugins need.
  - The tutorial also warns: "Untrusted code cannot be safely loaded into a trusted .NET process.
    To provide a security or reliability boundary, consider a technology provided by your OS or
    virtualization platform."
  - Status: documented.
- **Composite R2R** compiles a set of assemblies, including the framework when self-contained,
  together for more cross-assembly optimisation.
  - It is supported only for self-contained apps; `PublishReadyToRunComposite` is ignored
    otherwise.
  - It is "significantly larger" and much slower to compile, and the compiled assemblies must ship
    together.
  - Since .NET 7 it is the default for self-contained single-file apps that use R2R
    ([ReadyToRun overview](https://learn.microsoft.com/en-us/dotnet/core/deploying/ready-to-run)).
    Status: documented.
  - Microsoft's narrower guidance that composite mainly pays off when tiered compilation is
    disabled, or for best startup on self-contained Linux, came to me second-hand through a search
    summary of Learn/devblogs. Status: reported.
  - **Plugin consequence:** plugins are not part of the composite image. They load as ordinary
    IL, or their own R2R, and are JIT-compiled as needed. Status: unverified inference from how
    composite works.
- **Trimming and plugins don't mix.** "Trimming and dynamic assembly loading is a common problem
  for systems that support plugins or extensions ... Trimming relies on seeing all assemblies at
  build time ... it's not possible for the trimmer to identify what code is needed"
  ([Known trimming incompatibilities](https://learn.microsoft.com/en-us/dotnet/core/deploying/trimming/incompatibilities)).
  Status: documented.
  - An R2R host that supports in-process .NET plugins should therefore ship untrimmed. This makes
    it much bigger than NativeAOT.
- **.NET 11 R2R changes** ([What's new in .NET 11 runtime](https://learn.microsoft.com/en-us/dotnet/core/whats-new/dotnet-11/runtime)):
  - **The R2R target is now x86-64-v3 on Windows and Linux**, which includes AVX/AVX2/BMI/FMA.
    It stays x86-64-v2 on macOS x64.
  - On Arm64 the target is `armv8.2-a + RCPC` on Windows and `armv8.0-a + LSE` on Linux.
  - The JIT/AOT minimum is now x86-64-v2.
  - "For ReadyToRun-capable assemblies, there might be additional startup overhead on some
    supported hardware that doesn't meet the expected support."
  - `Comparer<T>.Default` / `EqualityComparer<T>.Default` are now specialised in R2R images.
    Previously they forced a JIT fallback.
  - Status: documented.
  - The mechanism is my inference, not documented: on a pre-AVX2 x64 machine, the R2R code is
    skipped and the methods are JIT-compiled.

### 3. Startup, memory and size: NativeAOT vs. R2R vs. composite R2R

- **No first-party or independent desktop-app benchmark** comparing all three on the same app was
  found.
- **Avalonia's Native AOT page** (last updated 2026-05-07, written for Avalonia 12+) claims
  faster startup "particularly beneficial for desktop applications", a smaller memory footprint
  and smaller size with trimming. It gives **no numbers**
  ([Avalonia docs](https://docs.avaloniaui.net/docs/deployment/native-aot)).
  - It requires compiled bindings, avoiding dynamic XAML loading, and compile-time DI.
  - It notes that some third-party controls are not AOT-compatible.
  - Status: documented, qualitative only.
- **The only numbers found** are from an ASP.NET Core minimal API on Ubuntu 24.04 / Ryzen 9 7950X
  ([startdebugging.net, 2026-05-22](https://startdebugging.net/2026/05/native-aot-vs-readytorun-vs-jit-in-dotnet-11/)).

  | Metric | Plain JIT (framework-dependent) | Self-contained R2R | NativeAOT |
  | --- | --- | --- | --- |
  | Time to first request | 118 ms | 84 ms | 37 ms |
  | Working set after warm-up | 41 MB | 39 MB | 18 MB |
  | Publish size | 4.3 MB + shared runtime | 91 MB | 13 MB |
  | Steady-state throughput | 412k req/s | 410k req/s | 396k req/s |

  - **Caveats:**
    - The site states it uses an AI agent for research and writing.
    - The quoted runtime build `11.0.0-rc.2.25557.4` carries a 2025-style build-date stamp that
      doesn't fit a .NET 11 RC2.
    - It is a web workload, not a GUI.
    - No composite-R2R column.
  - Status: reported, **indicative only**.
- **Reasoning for a GUI terminal** (unverified): the gap is likely to persist in direction.
  - NativeAOT has no JIT warm-up and no IL/metadata to map.
  - An untrimmed R2R app carries the whole framework, roughly 70-100+ MB on disk for
    self-contained.
  - GPU, font and shader initialisation, and UI-framework startup, may dominate wall-clock startup
    in either mode.
  - **Measuring this on the chosen UI stack is a prerequisite for the decision.**

### 4. Hybrid approaches: can a NativeAOT host run JIT-compiled plugins?

Three different things are easily conflated:

1. **A NativeAOT host starting CoreCLR in-process via `hostfxr`.**
   - The supported native-hosting route is: `nethost` → `hostfxr` →
     `load_assembly_and_get_function_pointer`
     ([Write a custom .NET host](https://learn.microsoft.com/dotnet/core/tutorials/netcore-hosting)).
   - **Microsoft's own .NET 11 SDK uses this pattern.**
     - The .NET 11 SDK "now enables the NativeAOT-compiled `dotnet` CLI host by default" (opt out
       with `DOTNET_CLI_ENABLEAOT=false`). "Commands that can run entirely without the managed
       runtime execute natively. Every other command transparently falls back to the managed
       CLI" ([What's new in the .NET 11 SDK](https://learn.microsoft.com/en-us/dotnet/core/whats-new/dotnet-11/sdk),
       ms.date 2026-11-10, GA).
     - The design doc says the NativeAOT bridge uses the hostfxr native hosting APIs to start
       CoreCLR in the same process for that fallback
       ([dotnet/sdk `dotnet-aot/DESIGN.md`](https://github.com/dotnet/sdk/blob/main/src/Cli/dotnet-aot/DESIGN.md),
       `main` branch, read 2026-12-03; paraphrased).
   - **It has rough edges:**
     [dotnet/runtime#137854](https://github.com/dotnet/runtime/issues/137854) (opened 2026-11-18,
     open, milestone 12.0.0) reports that when the NativeAOT part and CoreCLR both run as Linux
     PID 1, the NativeAOT runtime's SIGCHLD handler reaps CoreCLR's child processes and
     `WaitForExit` hangs.
   - The maintainers treat this as a bug rather than an unsupported configuration. **No
     documentation supports this hybrid for third-party apps.** Status: documented for the SDK's
     own use; unverified as a supported pattern.
   - **Consequences** (inference):
     - It needs a CoreCLR runtime installed or bundled, which gives back most of the size win.
     - It means two GCs and two sets of signal handlers in one process.
     - Only a C ABI (`UnmanagedCallersOnly` function pointers) crosses between the NativeAOT
       host and the CoreCLR plugins. Managed objects and interfaces do not.
     - Debugging across the boundary is hard; the SDK design doc calls the hostfxr call "opaque".
   - For a terminal this offers little over running the same CoreCLR plugins in a child process.
2. **Plugins compiled as NativeAOT shared libraries.**
   - Each plugin is its own NativeAOT `.so`/`.dll` exposing `UnmanagedCallersOnly` C exports.
   - Each carries its own runtime and GC, so only blittable or handle data can cross, and plugins
     can't be unloaded.
   - The Island write-up runs each such plugin in **its own small host process** and talks to it
     over a versioned message stream
     ([Island blog](https://www.island.io/blog/how-moving-to-net-nativeaot-broke-and-saved-our-plugin-system)).
     So in practice this becomes an out-of-process model.
   - Several NativeAOT libraries in one process are said to work, each with an independent
     runtime/GC, with poor diagnostics ([dotnet/runtime#49686](https://github.com/dotnet/runtime/issues/49686),
     maintainer comments from 2022). The fetched summary of that thread was garbled, so treat
     this as reported.
3. **Two CoreCLR instances in one process are unsupported.** The hosting layer supports one
   runtime per process ([native-hosting design doc](https://github.com/dotnet/runtime/blob/main/docs/design/features/native-hosting.md);
   [dotnet/runtime#12018](https://github.com/dotnet/runtime/issues/12018)). Status: reported, via
   search summaries of those pages.

Also note: .NET 11 CoreCLR has an **interpreter**, used on iOS/Mac Catalyst for code that isn't
R2R-compiled ([.NET MAUI moves to CoreCLR](https://devblogs.microsoft.com/dotnet/dotnet-maui-moves-to-coreclr-in-dotnet-11/),
2026-05-13). It is part of CoreCLR, not NativeAOT, and is not a desktop plugin mechanism. Status:
reported, via search summary.

### 5. Out-of-process extensions over JSON-RPC / stdio

- **The precedents:**
  - **VS Code** runs extensions in an "Extension Host" (local Node.js, web worker, or remote).
    The stated goal is that extensions can't hurt startup, slow UI operations or modify the UI,
    and they activate lazily through activation events
    ([VS Code Extension Host](https://code.visualstudio.com/api/advanced-topics/extension-host),
    page dated 2026-12-02). The fetched page did not itself state "separate process". That
    detail is from general knowledge and is unverified here.
  - **LSP** is JSON-RPC 2.0 with HTTP-like `Content-Length` headers. The current spec is 3.18,
    with 3.19 upcoming ([LSP 3.17 spec page](https://microsoft.github.io/language-server-protocol/specifications/lsp/3.17/specification/)).
  - **Warp** uses MCP servers, also JSON-RPC, "as plugins" for its agents
    ([Warp MCP docs](https://docs.warp.dev/agents/capabilities/mcp/)).
- **StreamJsonRpc** (Microsoft, used by Visual Studio): **2.26.150**, published 2026-10-19, MIT,
  targets net8.0/net9.0/netstandard2.x. The net8/net9 builds carry the `IsTrimmable` marker. The
  absence of `IsAotCompatible` is uninformative, because there is no net10 build.
  - Its [NativeAOT guide](https://microsoft.github.io/vs-streamjsonrpc/docs/nativeAOT.html)
    documents an AOT path:
    - set `EnableStreamJsonRpcInterceptors=true` in every project that calls `JsonRpc.Attach`;
    - use source-generated proxies for `[JsonRpcContract]` interfaces;
    - use `NerdbankMessagePackFormatter` ("best and safest"), or `SystemTextJsonFormatter` with
      `TypeInfoResolver` set to a source-generated context, which is a "semi-safe" experience;
    - the `AddLocalRpcTarget` overload taking `RpcTargetMetadata`;
    - `RegisterGenericType` for `IAsyncEnumerable<T>`/`IProgress<T>` with value-type `T`.
  - RPC-marshalable objects are not AOT-safe with the STJ formatter. The guide steers away from
    the default `JsonMessageFormatter`, which is Newtonsoft-based.
  - Status: documented, partially AOT-safe (my summary of the guide, not its wording).
- **Properties of this model** (inference, consistent with the sources above):
  - The host can be NativeAOT while extensions are anything: .NET with full JIT, reflection and
    `AssemblyLoadContext`, Node, Python, Rust, or shell scripts.
  - A crash or hang in an extension doesn't take down the terminal.
  - It can be OS-sandboxed later.
  - The same protocol can serve future IDE integration, either through the terminal acting as a
    JSON-RPC peer or by speaking LSP/MCP-like protocols.
  - **The costs:**
    - per-call latency, too high for per-cell rendering hooks;
    - a process per extension, or a shared extension host;
    - an API surface designed as messages, not object graphs.
- **For in-terminal UI contributed by extensions** (panels, decorations), the out-of-process model
  means declarative UI descriptions sent over the wire, as VS Code's webviews/contribution points
  do. Extensions don't get live UI objects. Status: unverified design inference.

### 6. WASM plugins

- **Wasmtime for .NET** ([repo](https://github.com/bytecodealliance/wasmtime-dotnet),
  [NuGet `Wasmtime`](https://www.nuget.org/packages/wasmtime)):
  - **50.0.1**, published 2026-11-06, `Apache-2.0 WITH LLVM-exception`.
  - Targets net10.0/net8.0/netstandard2.x.
  - Native RIDs in the package: win-x64, win-arm64, linux-x64, linux-arm64, osx-x64, osx-arm64.
    There is no musl build (inspected).
  - Neither `IsAotCompatible` nor `IsTrimmable` markers are present, even in the net10.0 build,
    where the marker could exist. The DLL references `MakeGenericType`/`MakeGenericMethod`
    (marker only; probably reflection paths for typed host callbacks).
  - **NativeAOT:**
    - [PR #348 "Support for native AOT & static linking"](https://github.com/bytecodealliance/wasmtime-dotnet/pull/348)
      was opened 2025-11-03 and is **still unmerged**. A maintainer comment on 2026-10-10 says
      they would still like to merge it.
    - [Issue #372](https://github.com/bytecodealliance/wasmtime-dotnet/issues/372) reports IL2104
      ("Assembly 'Wasmtime.Dotnet' produced trim warnings") on a .NET 9 AOT publish. The program
      still worked.
    - So it probably runs under NativeAOT with warnings, but is not annotated or guaranteed.
      Status: reported.
  - **Component Model / WIT:**
    - [Issue #324](https://github.com/bytecodealliance/wasmtime-dotnet/issues/324) is open. On
      2026-11-02 a maintainer said component work was merged (PR #346) but not yet on NuGet, and
      that "Resources" were still missing.
    - **The 50.0.1 package, published four days later, does contain a `Wasmtime.Components`
      namespace** (`ComponentLinker`, `ComponentInstance`, `ComponentValue`,
      `WithComponentModel` config, `wasmtime_component_*` imports). So a first component API
      appears to have shipped (inspected).
    - Its completeness (resources, WIT bindgen) and API stability are unverified.
- **Authoring .NET plugins as WASM:**
  - `componentize-dotnet` (`BytecodeAlliance.Componentize.DotNet.Wasm.SDK`, latest seen
    0.8.0-preview00011) builds WASI 0.2 components through NativeAOT-LLVM
    ([NuGet](https://www.nuget.org/packages/BytecodeAlliance.Componentize.DotNet.Wasm.SDK/)).
  - It is still preview. Status: reported (search summary; package page not opened).
- **Extism** ([.NET SDK repo](https://github.com/extism/dotnet-sdk)):
  - `Extism.Sdk` **1.10.0**, published 2025-12-01, BSD-3-Clause, targets net8.0/net9.0/netstandard2.1.
  - `Extism.runtime.all` **1.13.0**, published 2025-11-25. Native packages: win-x64, linux-x64,
    linux-arm64, linux-musl-arm64, osx-x64, osx-arm64.
  - **There is no `Extism.runtime.win-arm64` package and no `linux-musl-x64`** (NuGet returned
    404).
  - The SDK DLLs carry `IsTrimmable`. The absence of `IsAotCompatible` is not informative,
    because its highest target is net9.0 and the marker only exists from .NET 10.
  - [PR #77 "make the SDK AOT friendly"](https://github.com/extism/dotnet-sdk/pull/77) was
    merged 2024-03-06. Status: reported.
  - Strengths: plugin authoring in many languages through PDKs, host functions, fuel limits,
    precompiled plugins.
  - **Activity concern:** no SDK release in about 12 months. A search result says Dylibso
    "announced the sunsetting of its earlier mcp.run and XTP offerings" to refocus
    ([ai.engineer listing](https://ai.engineer/orgs/dylibso)). Status: reported; Extism's own
    status in 2026 is unverified.
- **WASM in general:** a WASM sandbox gives in-process isolation, with memory and CPU (fuel)
  limits, independent of .NET compilation mode. The plugin API must be expressed as WIT or C-ABI
  imports/exports, which is similar in effort to a JSON-RPC schema. Toolchains for writing plugins
  in C# are still preview.

### 7. Embedded scripting

| Engine | Latest (NuGet) | Licence | Implementation | NativeAOT evidence |
| --- | --- | --- | --- | --- |
| **Jint** (JavaScript) | 4.18.2, 2026-11-30 | BSD-2-Clause | Pure C# interpreter | **net10.0 build has `IsAotCompatible` marker** (marker only). Repo has `Jint.AotExample`, `Jint.TrimmedExample` and a source-generator interop project (from `main` README; [repo](https://github.com/sebastienros/jint)). Reflection-based CLR interop needs care under trimming. |
| **Lua-CSharp** (`LuaCSharp`) | 0.5.8, 2026-10-25 | MIT | Pure C# Lua 5.2, source generator (`[LuaObject]`) | README says it runs in managed C# without runtime IL generation and supports Unity IL2CPP/AOT; NativeAOT not named explicitly ([repo](https://github.com/nuskey8/Lua-CSharp)). No `IsAotCompatible` marker. Status: reported. |
| **NLua** + KeraLua | NLua 1.7.9 (2026-05-01), KeraLua 1.4.11 (2026-10-19) | Licence URL only; licence text **not read** (believed MIT, unverified) | P/Invoke to native Lua (KeraLua ships win/linux/osx/mobile natives) | NLua DLL references `DefineDynamicAssembly` (Reflection.Emit) (marker only). Open issues [#500](https://github.com/NLua/NLua/issues/500) and [#530](https://github.com/NLua/NLua/issues/530) report reflection failures under NativeAOT (e.g. a dictionary property reads `nil`). Status: reported, **poor fit for NativeAOT**. KeraLua alone (raw Lua C API) is plain P/Invoke and likely fine (unverified). |
| **MoonSharp** (Lua 5.2) | 3.0.0-beta.1, 2026-07-04; last stable 2.0.0 from **2016** | Licence file; only the copyright header was read (believed BSD-3, unverified) | Pure C# | Targets net45/netstandard2.0 only; references `Compile`/`MakeGenericType` (marker only). Maturity concern; status unverified. |
| **ClearScript V8** | 7.5.1.1, 2026-09-04 | Licence file **not read** (believed MIT, unverified) | Native V8 + reflection-heavy host binding | No AOT statement found; unverified. Large native payload. |
| **PowerShell SDK** | 7.7.0, 2026-11-10, targets **net11.0** | MIT | Full PowerShell engine | A maintainer speculated in 2022 that you "probably won't be able to utilize the PowerShell SDK in projects that are native AOT compiled"; later users report runtime failures ([discussion #17025](https://github.com/PowerShell/PowerShell/discussions/17025)). Status: reported, **treat as incompatible**. Fine in an R2R/JIT host. |

Notes:
- **Sandboxing:**
  - Jint's `main` README describes `UntrustedCodeLimits` and a `ForUntrustedCode` profile
    (timeouts, statement/memory/recursion caps, CLR access off). It also says plainly that Jint
    "is an in-process interpreter, not an OS security boundary". These features may be in the
    unreleased Jint 5 line rather than 4.18.2; unverified.
  - Lua-CSharp's README notes that memory limits can't be strictly enforced per state, and that a
    count hook can't interrupt a blocking C# host call.
- **Performance:** for config and event hooks (the WezTerm model), interpreter speed is rarely
  the bottleneck. For per-output-line hooks (syntax highlighting, triggers) it can be; unverified.

### 8. How existing terminals do extensions

- **WezTerm (Rust):**
  - Config is a Lua file that returns a config table.
  - It hot-reloads on change, and most options apply immediately.
  - It supports Lua modules and per-window overrides ([config files](https://wezterm.org/config/files.html)).
  - Plugins are git repos loaded with `wezterm.plugin.require(url)` and exporting
    `apply_to_config`, with manual `update_all()` ([plugins](https://wezterm.org/config/plugins.html)).
  - No sandboxing is described.
  - Event hooks use `wezterm.on` (linked from docs, not read).
  - The last tagged release is still **20240203-110809-5046fc22**
    ([releases](https://github.com/wez/wezterm/releases)). The releases page points to nightly
    builds; how active they are was not checked.
- **Windows Terminal (C++):**
  - "JSON fragment extensions" let other apps add or modify profiles and add color schemes; per
    the search summary, actions since 1.21.
  - Fragments live in `%ProgramData%`/`%LocalAppData%\Microsoft\Windows Terminal\Fragments\{app}`,
    or are declared through a packaged-app `AppExtension` named
    `com.microsoft.windows.terminal.settings`.
  - **Since 1.24, fragments can ship media** (icons, background images, pixel shaders), and web
    URLs are no longer fetched
    ([JSON fragment extensions](https://learn.microsoft.com/en-us/windows/terminal/json-fragment-extensions),
    ms.date 2025-11-10).
  - There is no code-execution plugin model.
  - A secondary source says fragments can't change global settings or keybindings.
  - A Settings-UI "Extensions" page exists according to third-party articles; the page I tried
    returned 403. Unverified.
- **Warp (Rust):**
  - The client was **open-sourced in April 2026**: UI framework crates under MIT, the rest under
    AGPL-3.0. Server and Drive stay closed
    ([Help Net Security, 2026-04-30](https://www.helpnetsecurity.com/2026/04/30/warp-open-source-client/);
    [Warp blog](https://www.warp.dev/blog/warp-is-now-open-source)). Status: reported (search
    summaries).
  - Extensibility is through MCP servers ("act as plugins" for agents), skills directories
    (`SKILLS_DIRS`), CLI-agent integrations and Workflows in Warp Drive
    ([2026 changelog](https://docs.warp.dev/changelog/2026/)).
  - No general UI plugin API was found.
- **Hyper (Electron/JS):**
  - Plugins are npm packages ([hyper.is](https://hyper.is/), via search summary). The
    commonly described mechanics (decorating React components, Redux middleware) were not
    re-checked this session; unverified.
  - **The [vercel/hyper](https://github.com/vercel/hyper) repository was archived on 2026-11-04.**
    The newest release is `4.0.0-canary.5`; the year was not shown, and it is believed to be 2023
    (unverified).
  - A community fork (Hyperia) exists. Status: reported.
- **Tabby (Electron/Angular/TypeScript):**
  - Plugins are npm packages with the `tabby-plugin` keyword, discovered by an in-app Plugin
    Manager (search summary of the [repo](https://github.com/Eugeny/tabby) and npm pages).
  - That they run in-process with full Node/Electron access is my inference from the
    architecture; unverified.
  - The latest release is v1.0.238 (07 Oct; year inferred as 2026 from asset timestamps).
- **Pattern across terminals** (inference):
  - Native-code terminals (WezTerm, Windows Terminal, Warp) avoid in-process native or
    managed-code plugins. They expose either a scripting language (Lua), declarative JSON, or
    out-of-process protocols (MCP).
  - Only the Electron terminals run arbitrary third-party code in-process.

### 9. GPLv3 and the extension boundary

The project licence is now GPLv3. The following is from the [GNU GPL FAQ](https://www.gnu.org/licenses/gpl-faq.html)
(fetched 2026-12-03). It is the FSF's interpretation, not legal advice.

- **Dynamically linked plugins** (#GPLPlugins): "If the main program dynamically links plug-ins,
  and they make function calls to each other and share data structures, we believe they form a
  single combined program." The same applies to shared memory with complex data structures.
  - **In-process .NET plugins (`AssemblyLoadContext`) fall here.** My inference, not stated in
    the FAQ: in-process WASM or script plugins that share complex data structures with the host
    are likely to be treated the same way.
  - A combined-program plugin must be under "the GPL or a GPL-compatible free software license"
    (#GPLAndPlugins).
- **Separate programs** (#MereAggregation): "pipes, sockets and command-line arguments are
  communication mechanisms normally used between two separate programs", unless the semantics are
  "intimate enough, exchanging complex internal data structures".
  - **Out-of-process JSON-RPC extensions are normally separate works.** The protocol should
    exchange domain messages, not mirror the host's internal objects.
- **Interpreters** (#IfInterpreterIsGPL): scripts are "just data" to the interpreter, but "when
  the interpreter is extended to provide 'bindings' to other facilities ... the interpreted
  program is effectively linked to the facilities it uses through these bindings".
  - User scripts that call a GPL terminal's Lua or JS API would, in the FSF's view, need
    GPL-compatible terms if distributed.
- **Licences of the candidate libraries:** MIT (StreamJsonRpc, Lua-CSharp, PowerShell, per NuGet
  licence expressions), BSD-2/BSD-3 (Jint, Extism) and Apache-2.0 WITH LLVM-exception (Wasmtime)
  are generally regarded as GPLv3-compatible. NLua, KeraLua, ClearScript and MoonSharp licence
  texts were not read. **I could not fetch the FSF licence list this session**,
  so this is not re-verified.
- **If the owner wants to allow proprietary or non-GPL extensions**, the usual options are:
  - an out-of-process protocol boundary; or
  - an explicit additional permission (a "plugin exception") under GPLv3 section 7.

  Both are unverified here and need legal review.

## Options compared

Extension architectures, in relation to the host's compilation mode:

| Option | Platforms | Works in a NativeAOT host? | Works in an R2R / JIT host? | Licence (key deps) | Maturity / activity (as of 2026-12-03) | Notes |
| --- | --- | --- | --- | --- | --- | --- |
| In-process .NET plugins (`AssemblyLoadContext`) | Win/Linux/macOS (all CoreCLR RIDs) | **No** (no dynamic loading; documented) | **Yes** (documented tutorial, .NET 11) | Runtime (MIT) | Mature, first-party | No isolation; host can't be trimmed; plugins tied to the host's .NET major version; FSF: combined work under GPL |
| NativeAOT host + CoreCLR via `hostfxr` (in-process hybrid) | Win/Linux/macOS | Technically yes (.NET 11 SDK ships this pattern, on by default) | n/a | Runtime (MIT) | **No documentation for third parties**; open bug #137854 | Needs CoreCLR on disk; two GCs; C-ABI-only boundary; hard to debug |
| Plugins as NativeAOT shared libraries (C ABI) | Per-RID builds | Yes (as native libs) | Yes | — | Pattern, not a library (Island write-up) | Each plugin has its own runtime/GC; no unload; per-OS/arch builds; best run in a helper process |
| Out-of-process extensions over JSON-RPC/stdio (e.g. StreamJsonRpc 2.26.150) | Any | **Yes** (host side: partially AOT-safe, documented guide) | Yes | MIT | Mature (VS, VS Code-style, LSP, MCP precedents) | Crash isolation; any language; latency per call; declarative UI only; cleanest GPL separation |
| WASM via Wasmtime .NET 50.0.1 | win-x64/arm64, linux-x64/arm64, osx-x64/arm64 (no musl) | Probably, with trim warnings (reported); AOT PR #348 unmerged | Yes | Apache-2.0 WITH LLVM-exception | Active releases; first `Wasmtime.Components` API present in 50.0.1 (inspected), "Resources" reportedly missing | Sandboxed, fuel/memory limits; API via imports/exports or WIT; C# authoring via preview `componentize-dotnet` |
| WASM via Extism (.NET SDK 1.10.0 / runtime 1.13.0) | win-x64, linux-x64/arm64, linux-musl-arm64, osx-x64/arm64; **no win-arm64** | Likely ("AOT friendly" PR merged 2024); no net10 build, so no marker possible | Yes | BSD-3-Clause | **No release since 2025-12**; sponsor refocused | Nice PDK story; risk on Windows on Arm and on longevity |
| Jint 4.18.2 (JS) | Any (pure managed) | **Likely yes** (`IsAotCompatible` marker on net10.0) | Yes | BSD-2-Clause | Very active | ES test262 ~99.9% (README); in-process, not a security boundary |
| Lua-CSharp 0.5.8 (Lua 5.2) | Any (pure managed) | Likely (no runtime IL generation; IL2CPP-tested; NativeAOT not stated) | Yes | MIT | Active, pre-1.0 | Source-generated bindings; Lua 5.2 not 5.4; UTF-16 strings by default |
| NLua 1.7.9 / KeraLua 1.4.11 (native Lua) | Win/Linux/macOS/mobile natives | **Poor** (Reflection.Emit refs; open AOT bugs) | Yes | MIT | Active | Real Lua (C); reflection-based object bridge |
| MoonSharp 3.0.0-beta.1 | Any (netstandard2.0) | Unverified | Yes | BSD-style | Last stable 2016; beta 2026-07 | Maturity risk |
| PowerShell SDK 7.7.0 (hosted) | Win/Linux/macOS | **No** (reported) | Yes (net11.0) | MIT | First-party, active | Alternative: run `pwsh` as a child process (works with any host) |
| Declarative JSON fragments (Windows Terminal style) | Any | Yes (STJ source gen) | Yes | — | Mature pattern | Themes, profiles, command library entries; no code execution |

Compilation-mode summary (startup and memory numbers are indicative only; see §3):

| Mode | Dynamic plugin loading | Trimming | Indicative startup / RSS / size (web benchmark) | Notes |
| --- | --- | --- | --- | --- |
| NativeAOT | No | Required | 37 ms / 18 MB / 13 MB | All deps must be AOT/trim-clean; per-RID builds on matching OS toolchain |
| Self-contained R2R | Yes | Possible but incompatible with plugins | 84 ms / 39 MB / 91 MB | JIT present; tiering replaces hot R2R code; x86-64-v3 R2R target in .NET 11 |
| Self-contained composite R2R | Yes (plugins JIT/own R2R) | Same as above | No numbers found | Default for single-file + R2R since .NET 7; larger, slower build |

## Implications for the design

1. **Decouple the extension model from the compilation-mode decision.** Make the primary
   third-party extension mechanism **out-of-process over JSON-RPC**: an extension-host process or
   one process per extension, using stdio or named pipes.
   - The R2R-vs-NativeAOT choice then becomes purely a startup, size and dependency question,
     and can be revisited after measurement.
   - It also gives crash isolation, any-language extensions, and full JIT-compiled .NET
     extensions; the "custom commands/extensions" and ".NET integration" items are satisfied
     even under a NativeAOT host.
   - It gives a protocol that can later grow into IDE integration, and the clearest GPLv3
     boundary.
   - It costs latency, so hot-path hooks need a different tier (point 3).
2. **If the host stays NativeAOT-capable, every in-process dependency must be AOT/trim-clean.**
   - Use STJ source generation for all config, with
     `JsonSerializerIsReflectionEnabledByDefault=false` and `JsonStringEnumConverter<T>`.
   - Use StreamJsonRpc with source-generated proxies and the Nerdbank.MessagePack or STJ
     formatter; NativeAOT support is partial (see §5).
   - Turn on `IsAotCompatible` and the AOT analyzers across projects from day one, so
     regressions surface early. `VerifyReferenceAotCompatibility` will be noisy: any dependency
     built before .NET 10 lacks the marker even if it is AOT-safe.
   - The UI framework's AOT story (see ui-rendering.md) is the other gating factor.
3. **For a lightweight in-process tier** (config logic, keybindings, event hooks such as
   command-finished "edge pulse" triggers, and prompt/command-library snippets), the
   NativeAOT-compatible candidates are:
   - **Jint** (JS; `IsAotCompatible`-marked, very active);
   - **Lua-CSharp** (Lua 5.2, MIT, source-generated bindings), WezTerm-style.

   NLua and PowerShell hosting would force R2R. Under GPLv3, scripts that use the terminal's
   binding API are arguably linked to it (FSF view). Document a licence stance for user scripts.
4. **Treat in-process .NET plugins as an R2R-only option.** If the owner wants them (for example,
   for deep .NET/IDE integration), that is an argument for R2R, at the cost of:
   - no trimming, and a large self-contained payload;
   - plugins pinned to the host's .NET major version: PowerShell 7.7 already targets net11.0, and
     .NET 11 is an STS release;
   - no isolation;
   - combined-work GPL status.
5. **Defer WASM.**
   - Wasmtime .NET is actively released, and its first component API arrived in 50.0.1, but it is
     reportedly incomplete.
   - NativeAOT support for Wasmtime is an unmerged PR, and C# plugin authoring is preview.
   - Extism has no win-arm64 runtime and uncertain momentum.
   - Revisit in 2027 if sandboxed in-process plugins become a requirement.
6. **Adopt declarative "fragments" for themes, profiles and command-library entries**, as Windows
   Terminal does, including media resources. They are AOT-safe and cover a large share of
   customisation without any code execution.
7. **Measure before committing to NativeAOT vs. composite R2R.** On the chosen UI stack, measure
   cold and warm start, RSS and install size on Windows x64/Arm64, Linux and macOS. Include a
   pre-AVX2 x64 machine to see the .NET 11 R2R target effect.
8. **The local AI runtime (llama.cpp, now chosen) can live in either tier** (reasoning only):
   - in-process through P/Invoke, which works with both NativeAOT and R2R;
   - as an out-of-process server behind the same JSON-RPC style of boundary, which would also
     isolate model crashes and memory from the terminal.

## Uncertainties

- **No measured desktop comparison** of NativeAOT vs. R2R vs. composite R2R startup, RSS and size
  was found. The only numbers are a web-workload blog of questionable provenance; its build string
  looks inconsistent.
- **The hybrid NativeAOT + hostfxr/CoreCLR model** is evidenced by:
  - the .NET 11 SDK's documented NativeAOT entry point with managed fallback;
  - the SDK design doc (`main` branch), which describes the same-process hostfxr fallback;
  - one bug report.

  Its support status for third-party apps is undocumented, and Windows and macOS behaviour was
  not checked.
- **Wasmtime component API:** the 50.0.1 package contains `Wasmtime.Components` types, found by
  `strings` inspection only. I did not check whether it matches the merged PR #346 or how
  complete it is.
- **Absent `IsAotCompatible` markers** are only meaningful on net10.0+ builds. For packages whose
  newest target is net8/net9 (StreamJsonRpc, Extism.Sdk, NLua), the absence says nothing.
- **`AssemblyLoadContext.NativeAot.cs` behaviour** was seen only in a search snippet. The source
  file was not opened.
- **dotnet/runtime#49686:** the fetched summary was partly garbled ("separate process with its own
  GC"). Read it as "independent runtime/GC per NativeAOT library".
- **AOT compatibility of individual libraries** is mostly **marker only** or **reported**. I did
  not compile test apps with `PublishAot`. In particular:
  - Jint's `IsAotCompatible` marker and AOT example folders don't prove its CLR-interop paths are
    warning-free.
  - Lua-CSharp doesn't name NativeAOT explicitly.
  - Wasmtime works "with warnings" according to a single report.
  - StreamJsonRpc's guide states no minimum version.
- **Jint sandbox features** (`UntrustedCodeLimits`, `ForUntrustedCode`) come from the `main`
  README, which describes an unreleased Jint 5. Availability in 4.18.2 is unverified.
- **Extism** project health in late 2026 is unknown; the evidence is only a stale-release
  observation and a secondary listing about Dylibso.
- **Release years** for Hyper `4.0.0-canary.5` (believed 2023) and Tabby v1.0.238 (believed 2026)
  were inferred; the pages omit years.
- **Windows Terminal "Extensions" settings page** and the claim that fragments can't change
  globals/keybindings come from secondary sources and were not verified.
- **Warp open-sourcing** date comes from search summaries of the Warp blog and news articles. The
  licence split was confirmed in the fact-check pass from the repo README ("`warpui_core` and
  `warpui` crates ... MIT"; "The rest of the code ... AGPL v3").
- **GPL licence compatibility** of MIT/BSD/Apache-2.0-with-LLVM-exception was not re-verified,
  because the FSF licence list was unreachable. The whole GPL section reflects the FSF's
  interpretation and is not legal advice.
- **The .NET 11 interpreter** and MAUI/CoreCLR statements came from search summaries of devblogs
  posts, not full reads.
- **VS Code's extension host process model:** the fetched page did not explicitly say "separate
  process".

## Fact-check notes

Fact-check pass on 2026-12-03. Microsoft Learn pages were fetched in full, including their ms.date
metadata. GitHub issue pages were read through a summarising fetch tool ("page summary").

**Confirmed**
- **NativeAOT limitations.** The page (ms.date 2026-11-03) lists "No dynamic loading, for example,
  `Assembly.LoadFile`", "No runtime code generation, for example, `System.Reflection.Emit`",
  "Windows: No built-in COM" and "Requires trimming". It also says "The `IsAotCompatible` assembly
  metadata was introduced in .NET 10" and that `VerifyReferenceAotCompatibility` emits IL3058
  ([page](https://learn.microsoft.com/en-us/dotnet/core/deploying/native-aot/)). The list does not
  forbid loading native libraries, so native or out-of-process plugins remain possible.
- **Trimming and plugins.** The quote "Trimming relies on seeing all assemblies at build time ...
  it's not possible for the trimmer to identify what code is needed" is verbatim (ms.date
  2023-11-08, [page](https://learn.microsoft.com/en-us/dotnet/core/deploying/trimming/incompatibilities)).
  "Ship untrimmed" is a fair inference, not a quote.
- **.NET 11 hardware baseline and R2R targets** (ms.date 2026-11-10, updated for GA):
  - **Minimum:** x86-64-v2 on all OSes.
  - **x64 R2R target:** x86-64-v3 on Windows and Linux; Apple is unchanged.
  - **Arm64 R2R target:** `armv8.2-a + RCPC` on Windows and `armv8.0-a + LSE` on Linux.
  - **Startup:** "there might be additional startup overhead on some supported hardware".
  - **Source:** [page](https://learn.microsoft.com/en-us/dotnet/core/whats-new/dotnet-11/runtime).
    The file already states all of this.
- **dotnet/runtime#137854.** The title is "Linux PID 1: NativeAOT can reap a CoreCLR child, leaving
  Process.WaitForExit blocked". It was opened 2026-11-18, is open, and has milestone 12.0.0
  ([issue](https://github.com/dotnet/runtime/issues/137854), page summary).
- **Warp licence split.** `warpui_core`/`warpui` are MIT and the rest is AGPL v3
  ([README](https://raw.githubusercontent.com/warpdotdev/warp/master/README.md)). The FSF says
  GPLv3 and AGPLv3 modules may always be linked with each other (FAQ #AGPLGPL, mirror below).
  Under GPLv3 section 13, though, AGPL-covered parts keep their network-use clause.
- **GPL FAQ quotes (section 9).** gnu.org returned 503 and then a connection reset in this pass, so
  the quotes were re-read from the FSF mirror that `shell-integration.md` uses
  ([gpl-faq mirror](https://www.southampton.ac.uk/~qs2g22/mirror/www.gnu.org/licenses/gpl-faq.html),
  page "Updated: 2026/01/13"). The #GPLPlugins sentence ("If the main program dynamically links
  plug-ins, and they make function calls to each other and share data structures, we believe they
  form a single combined program"), the #MereAggregation sentence ("pipes, sockets and
  command-line arguments are communication mechanisms normally used between two separate
  programs") and the #IfInterpreterIsGPL "bindings" sentence all match verbatim. The mirror is
  third-party, so this confirms the quotes as of the mirrored page date, not as of 2026-12-03.
- **Licence compatibility** (previously "not re-verified"). The mirrored FSF licence list (dated
  2026-04-22) says Apache-2.0 is "compatible with version 3 of the GNU GPL" (not GPLv2) and Expat
  ("MIT") is "compatible with the GNU GPL"
  ([license-list mirror](https://www.southampton.ac.uk/~qs2g22/mirror/www.gnu.org/licenses/license-list.html)).
  "Apache-2.0 WITH LLVM-exception" is not listed on that page, so its status is not confirmed
  here.

**Not re-checked in this pass:** the StreamJsonRpc AOT guide and version, the Wasmtime .NET PR #348
status, NLua issue #500, the plugin tutorial wording, the .NET 11 SDK NativeAOT CLI host and its
DESIGN.md, and the vercel/hyper archive date.
