# xTerminal architecture §2: Module and assembly layout

Part of the [xTerminal architecture](README.md) (index).

## 2. Module and assembly layout

### 2.1 Rule: an assembly needs a hard boundary

Every part is a module behind a small interface (D-048). A module gets its **own assembly** only
when one of these boundaries must be enforced by the compiler or the loader:

| Code | Boundary |
| --- | --- |
| **P** | Public contract with its own version |
| **U** | Must stay UI-free (embeddable core, D-007) |
| **T** | Different target framework, OS-specific target or NativeAOT |
| **L** | Heavy or native dependency that must load lazily (LLamaSharp). Roslyn was the other example; it is no longer shipped (D-084). |
| **X** | Separate process |
| **D** | Third-party dependency kept out of the embeddable core (StreamJsonRpc, the MCP SDK) |

Everything else is a namespace behind an interface inside an existing assembly. In particular,
built-in modules (Core commands, Files, Git, DotNet, NuGet, Editor, System, Assistant, Docs) are
namespace-level modules, each registered through its own `IModule`, in two assemblies.
Status: Accepted (AQ-01, D-067).

### 2.2 Assemblies

Status of every row: Accepted (AQ-01, D-067), except where the Status column names a
decision for part of it.

| Assembly | Kind | Boundary | Contents | Status |
| --- | --- | --- | --- | --- |
| `XTerminal.Extensibility` | **Public plugin API**, UI-free | P, U | Attributes, `ICommand`, `Command<TItem>`, `CommandContext`, `IResultWriter`, core item records, read-only views of the activity feed and the notification log (for `Show activity` and `Show notifications`), `IValueType<T>`, completion contracts, `IEffects`, `IUndoAction`, `IProcessRunner`, `IUserInteraction`, `IModule`, settings-section contracts, the `IAssistant` facade, the public platform seams modules consume (2.5). Depends only on the BCL and `Microsoft.Extensions.*.Abstractions`. | Decided (D-032: separate API package); name Accepted (AQ-02, D-067) |
| `XTerminal.Extensibility.UI` | **Public plugin API**, Avalonia | P | `IPanel`, `IResultView`, `IStatusItem`, `IItemTransfer`, theme-token access. Only plugins that draw UI reference it. | Accepted (AQ-02, D-067) |
| `XTerminal.Protocol` | **Public wire contract** | P, U | JSON-RPC DTOs and JSON Schema for `xtp/1`. No dependency on the rest of xTerminal, so an IDE or any .NET client can use it alone. | Decided (D-030: versioned protocol); name Accepted (AQ-02, D-067) |
| `XTerminal.Core` | Internal, **embeddable core**, OS-neutral | U | Language (tokenizer, candidates, binder, Vocabulary snapshot and spelling matcher, completion orchestration, token classes), registry, runner, safety policy, effects service, undo journal, sessions, blocks and activity feed, status stream, prompt service, history, settings and settings registry, change feed, pack loader, module and plugin host, panel layout **model** (no controls), the OS-neutral process layer (contracts, output text pipeline, program profiles, environment composition), `CommandHost` builder. | Decided (D-007, D-060: UI-free, OS-neutral core); split Accepted (AQ-01, D-067) |
| `XTerminal.Platform.Windows` | Internal, `net11.0-windows` | U, T | The Windows implementations of the seams in 2.5: process launcher (`CreateNoWindow`, job objects, ctrl-signal), environment source, Recycle Bin, `CopyFile2`, known folders, shell open, clipboard, file-error explainer, elevation launcher, PDH, DXGI and WMI sources, tray icon, global hotkey, window placement. The only place with Win32 P/Invoke. | Decided (D-003, D-060: OS services behind interfaces) |
| `XTerminal.Scripting` | Internal | none since D-084 (was L) | Compiling script commands with the user's installed .NET SDK (`dotnet build` of a small generated project, SDK 10 or later; D-084), the banned-API analyzer that runs inside the SDK's compiler, compile cache, collectible load contexts. It no longer references Roslyn, so boundary L no longer applies; whether it stays an assembly is open. | Accepted (AQ-35, D-067); SDK route Accepted (D-084) |
| `XTerminal.Ai` | Internal, UI-free | U, D | The one AI harness (D-062): orchestrator, context builder, command shortlist, the five tools, approval bridge, request queue, conversation store, model manager, MCP client (after v1, D-087) | Decided (D-010, D-062: one harness); assembly Accepted (AQ-01, D-067) |
| `XTerminal.Ai.LlamaSharp` | Internal backend, lazy | L | LLamaSharp `IChatClient` backend and llama.cpp native payloads: the CPU engine always, the Vulkan (GPU) engine only when its optional installer component is installed (D-086). Never loaded when AI is off (D-004). | Decided (D-010); GPU engine optional (D-086) |
| `XTerminal.Rpc` | Internal, UI-free | U, D | `xtp/1` server and client: IDE control API (v1), out-of-process extensions and the MCP server adapter (both after v1, D-087), permission manager | Decided (D-007, D-030: one protocol for both); library and wire shape Accepted (AQ-58, D-067) |
| `XTerminal.Modules` | Built-in modules, UI-free | U | Namespaces, one `IModule` each: Core commands (`Navigate`, `Set`, `Undo`, `Run`, history, library and Vocabulary commands, diagnostics, `Show activity`, `Show notifications`), Files, Git, DotNet, NuGet, Editor (document model and `IEditorService`), System (`Show system`, `Show usage`), Assistant commands, Docs (index, `Help` and F1 targets; the one owner of `Help`, 10.10). References only `Extensibility`. | Decided (D-032, D-046: built-ins are modules on the plugin API, each wrapper its own module) |
| `XTerminal.Modules.UI` | Built-in module UI | n/a | Panels and views of the modules above: Files, Git, .NET Project, Problems, Test Results, Editor, Diff, System Monitor, System Info, AI Chat, Docs, Command Index, and the Activity live view, which merges the former Notifications panel as a filter (Accepted: AQ-02, D-067; merged: D-087); status items. References only `Extensibility.UI` and `Extensibility`. | Decided (D-032: AI chat and other built-in panels on the plugin API) |
| `XTerminal.UI` | Host infrastructure, Avalonia 12 | n/a | Panel hosts (Tiled with floating panels inside the window; HUD later, D-086), Console (block list, input editor, strip, running tray), palette, Settings panel host, status bar, pulse overlay, themes, built-in core item views. These are the explicit exceptions to rule 1 in 2.3. | Decided (D-013, D-055); moving Activity and Notifications out to `Modules.UI` Accepted (AQ-02, D-067) |
| `XTerminal.App` (`xTerminal.exe`) | Executable | composition root | Startup, single instance (5.1), DI wiring, plugin, script and extension discovery, crash recovery (10.9) | Accepted (AQ-19, D-067) |
| `XTerminal.MSBuild.Logger.dll` | `net10.0`, loaded by the user's MSBuild | T | Custom `-logger:` forwarding build events as JSON lines over a pipe. References nothing of ours. Targets a TFM that every supported SDK's MSBuild loads (D-081); a net11.0 build crashes SDK 10 (S-07). | Accepted (AQ-29, D-067); TFM Accepted (D-083) |
| `xterminal-askpass.exe`, `xterminal-bridge.exe` | Helper exes, NativeAOT, one project published twice | X, T | Askpass prints the user's answer to a prompt (git, ssh). Bridge modes: `edit` (git editor), `ctrl-signal`, `hold`, `mcp` (after v1, D-087). They share a source-linked message file with the app, not an assembly. | Accepted (AQ-24, D-067) |
| `xterminal-elevated.exe` | Elevated helper, NativeAOT | X, T | Fixed catalog of privileged operations (D-052) | Decided (D-052); catalog Accepted (AQ-25, D-067) |

NativeAOT for sub-components is allowed by D-005.

### 2.3 Dependency direction

Status: Accepted (AQ-01, D-067).

```mermaid
flowchart BT
    subgraph PUB["Public, versioned"]
        EXT["XTerminal.Extensibility<br/>(UI-free plugin API + seams)"]
        EXTUI["XTerminal.Extensibility.UI<br/>(Avalonia plugin API)"]
        PROTO["XTerminal.Protocol<br/>(wire DTOs + schema)"]
    end
    subgraph CORE["Embeddable, UI-free core (D-007, D-060)"]
        COREA["XTerminal.Core<br/>(language, engine, OS-neutral process layer)"]
        RPC["XTerminal.Rpc"]
        SCR["XTerminal.Scripting"]
        AI["XTerminal.Ai"]
        AIL["XTerminal.Ai.LlamaSharp (lazy)"]
    end
    WIN["XTerminal.Platform.Windows"]
    subgraph MODS["Built-in modules (public API only)"]
        MOD["XTerminal.Modules"]
        MODUI["XTerminal.Modules.UI"]
    end
    UI["XTerminal.UI (Avalonia 12)"]
    APP["xTerminal.exe (composition root)"]
    HELP["askpass / bridge / elevated helpers"]
    LOG["MSBuild logger (net10.0)"]

    EXTUI --> EXT
    COREA --> EXT
    WIN --> COREA
    RPC --> COREA
    RPC --> PROTO
    SCR --> COREA
    AI --> COREA
    AIL --> AI
    MOD --> EXT
    MODUI --> EXTUI
    UI --> COREA
    UI --> EXTUI
    APP --> UI
    APP --> RPC
    APP --> SCR
    APP --> AIL
    APP --> WIN
    APP --> MOD
    APP --> MODUI
    HELP -. "named pipes (shared message file)" .-> APP
    LOG -. "named pipe" .-> MOD
```

**Rules (checked by architecture tests, section 10.7):**

1. Built-in modules, plugins and scripts reference only `Extensibility` and `Extensibility.UI`.
   If a built-in needs an internal hook, the hook becomes public API or the feature moves into
   Core. This is what proves the plugin API (D-032). The only exceptions are the host
   infrastructure parts of `XTerminal.UI` listed in 2.2 (panel hosts, Console, palette, settings
   host). The Activity panel, with notifications as one of its filters (D-087), is an ordinary
   live view over read-only public views, the same ones `Show activity` and `Show notifications`
   read (D-059; Accepted: AQ-02, D-067).
2. `Core` never references Avalonia, LLamaSharp, Roslyn, StreamJsonRpc, the MCP SDK or any
   OS-specific API (D-060). It sees processes, platform services, AI and scripting only through
   interfaces defined in `Extensibility` or `Core`, implemented elsewhere and wired by `App`.
   `UI` and modules reach the AI only through the `IAssistant` facade.
3. `App` is the only composition root.
4. Only the helpers are NativeAOT. Everything else ships ReadyToRun, untrimmed (D-005, D-029).
5. The public API exposes no third-party types except Avalonia (in `Extensibility.UI` only) and
   `Microsoft.Extensions.*.Abstractions`. The AI is exposed as the narrow `IAssistant` facade,
   not `IChatClient` (AQ-02).

### 2.4 The embeddable core (D-007)

| Embedding style | What it uses | Status |
| --- | --- | --- |
| Out-of-process (the stable IDE door) | `xtp/1` over a named pipe: open sessions, run commands, read structured results, subscribe to block events. In v1; the planned editor app drives xTerminal this way (D-085, D-087). | Decided (D-007, D-030); in v1 (D-087) |
| Headless in-process (IDE, tests) | `Extensibility`, `Core`, `Platform.Windows`, `Modules`; optionally `Ai`, `Scripting`. A combined work under GPL-3.0 (D-011, D-028). The embedding API is marked unstable. | Accepted (AQ-34, D-067) |
| In-process with UI | The above plus the Console control from `XTerminal.UI` | Accepted (AQ-34, D-067) |

```csharp
var host = CommandHost.CreateBuilder()
    .UseDataFolder(dataPath)
    .UsePlatform(WindowsPlatform.Create())            // or fakes in tests
    .AddModule<CoreModule>().AddModule<FilesModule>().AddModule<GitModule>()
    .Build();

ISession session = host.Sessions.Create(name: "app", here: @"C:\src\app");
IBlock block = session.Submit("Status", Invoker.User);         // same path the UI and RPC use
await foreach (BlockEvent e in block.Events) { /* ItemsAppended, Progress, StateChanged ... */ }
```

### 2.5 Platform seams (D-003, D-060)

Interfaces live in `Extensibility` (when modules consume them) or `Core`; implementations live in
`Platform.Windows`. Each has a Windows implementation first. A platform that lacks a seam reports
it through `IPlatformCapabilities`, and the registry hides commands that need it (3.4).
Status: Decided (D-003, D-060: OS services behind interfaces); the seam list is Accepted (AQ-01, D-067).

| Seam | Windows 11 (first; D-068) | Later platforms |
| --- | --- | --- |
| `IProcessLauncher` | Pipes + `CreateNoWindow`, per-command job object, suspended start, ctrl-signal | Process group; SIGINT, SIGTERM, SIGKILL; absent on Android |
| `ISeparateWindowLauncher` | New console shown by the default terminal application | Launch the user's terminal app |
| `IEnvironmentSource` | Machine and user variables from the registry; `WM_SETTINGCHANGE` notifications | Login environment |
| `IRecycleBin` | Shell Recycle Bin, with `CanRecycle(path, size)` (volume, bin present, quota, path length) | Platform trash |
| `IFileErrorExplainer` | Maps common HRESULTs to `ErrorItem`s; Restart Manager names locking processes | Platform equivalents |
| `IElevation` | `xterminal-elevated.exe` via UAC | Not supported at first |
| `IKnownFolders`, `IShellOpen`, `IFileIcons`, `IClipboard` | Shell APIs | Platform equivalents |
| `ISystemInfoSource` | WMI and registry (D-059) | `/proc`, sysctl, Android APIs |
| `IResourceSampler` | PDH counters (CPU, disk, network, GPU engines), DXGI (VRAM) (D-059) | Platform counters |
| `IWindowEffects` | Windows 11 backdrops, no Windows 10 fallbacks (D-068): Glass, the only drawing path (D-086), uses Acrylic → tint → opaque, with Mica as an optional "subtle" style (AQ-94, D-069, amending D-014) | Per-OS fallback |
| `IWindowPlacement` | Topmost, snap, per-monitor placement, monitor fingerprint (D-055) | Per-OS |
| `ITrayIcon` | Notification-area icon, menu, state badge (D-057); needed only by the HUD, which moves to Later (D-086) | Per-OS; absent on Android |
| `IGlobalHotkey` | `RegisterHotKey`: the opt-in bring-forward hotkey (OP-19, kept by D-087), and later the HUD hotkey (D-057, D-086) | Per-OS |
| `IHostfxrLocator` | hostfxr environment info | Platform lookup |
| `IPlatformCapabilities` | Which seams exist (`ExternalProcess`, `Elevation`, `RecycleBin`, `Tray`, ...) | Same contract |

CI builds and tests the UI-free core on Linux as well as Windows, so platform leaks surface early.
