# xTerminal architecture §10: Cross-cutting concerns

Part of the [xTerminal architecture](README.md) (index).

## 10. Cross-cutting concerns

### 10.1 Settings (D-019, D-040, D-056)

| Aspect | Design | Status |
| --- | --- | --- |
| Files | Shipped defaults in `app\defaults\` (read-only, replaced on upgrade). The user's `data\settings.json` holds **overrides only**. Keybindings, the Vocabulary, program profiles, layouts and the policy store have their own files next to it so the main file stays readable; all are hot-reloaded and packable (except the policy store, which is never packable). | Decided (D-019, D-040); split Accepted (AQ-43, D-067) |
| Format | JSON with comments and trailing commas, System.Text.Json source-generated contexts | Decided (D-019) |
| One source of metadata (D-056) | Every setting is declared once in a typed section with attributes: type, default, range, description, category, live-preview flag. A **settings registry** (the same pattern as commands) feeds the settings panel, the published JSON schema, palette and settings search, generated docs and the AI's view of settings (found through `search_commands` and `get_help`, 8.3; D-074). Plugin sections live under `plugins.<id>` with their own schema fragments. | Decided (D-056); mechanism Accepted (AQ-43, D-067) |
| Visual values | Every colour, size, radius, blur, density and motion value is a theme token, never hard-coded (D-056). | Decided (D-056) |
| Hot reload | Change feed (M11) → parse → validate → swap an immutable snapshot → `ISettingsSection<T>.Changed`. An invalid edit keeps the last good snapshot and shows a notification with the line number. A file that is invalid at startup follows the durability rules (10.2). | Decided (D-019); details Accepted (AQ-43, D-067) |
| Settings panel (R-017) | Generated from the registry: grouped, searchable, live preview of looks (D-056). Writes go through a small **comment-preserving JSON patcher** that edits only the changed value span (STJ doesn't round-trip comments) and refuses to write a file it couldn't parse. | Decided (D-019, D-056); patcher Accepted (AQ-43, D-067) |
| One way to change a setting | `Set <Key> <Value>` (`settings.set`) is the one way to change every setting except approval rules. Approval rules in `policy.json` are described in the settings registry (schema, docs, read-only AI view) but written only through `ISafetyPolicy.Grant` (8.4). `Set` is a normal command: a `SettingKey` value type (a word; dots allowed, 4.1) takes completion and validation from the settings registry; it is Modifies and reversible (the old value is journaled). The settings panel, palette rows ("Set …") and keybindings all bind it. | Accepted (AQ-43, D-067); the name `Set` Accepted (D-075) |
| The AI changes settings (D-074) | The assistant can change settings when asked, by proposing `Set` lines through the normal harness (8.3): it finds the setting in the settings registry by what it does, and reads its type, range and description so it picks a real key with a valid value. Every change is previewed (old value → new value), needs approval, previews live where the setting allows it, and is undoable (8.4). | Decided (D-074); details Accepted (D-075) |
| User-only settings (D-074) | A setting descriptor can be marked `UserOnly`, like a command (3.4). `Set` on such a key is refused for the AI, RPC and MCP, and allowed from the settings panel, the palette, keybindings and typed input. The AI can read, explain and point to these settings, never change them. Marked user-only (D-074's list): permissions and approval rules (`policy.json`, `Show permissions`); trusted plugins, scripts, repositories and MCP servers, and the MCP server list; the Vocabulary; the AI's own access (what context it may see, the model and where it is downloaded from, turning the assistant on or off); where the data folder is and where plugins load from. The control API settings are user-only too, carried over from the earlier `Security` tag. This replaces that tag, which hid writes from the AI only; RPC and MCP are now refused too, as for user-only commands. | Decided (D-074); control API carried over; the exact key list Accepted (D-075) |
| Secrets | Never stored in settings. A platform secret-store seam (DPAPI) if credentials are ever needed. | Accepted (AQ-50, D-067) |

### 10.2 Persistence and the data folder (D-040)

```
xTerminal\                              (%LOCALAPPDATA%\Programs\xTerminal, per-user; location Provisional in D-040)
  app\                                  binaries, defaults, helpers, MSBuild logger, docs\ (10.10): replaced on upgrade (no ref\: scripts compile with the installed SDK, D-084)
  data\                                 preserved on upgrade; uninstall asks before deleting
    settings.json  keybindings.json  vocabulary.json  programs.json  policy.json  settings.schema.json
    layouts\       named layouts (D-055)
    restore\       session restore: open layout, panels, sessions (name, Here, navigation, environment overlay), running blocks
    history\       history.jsonl
    library\       user entries, imported packs, AI-saved entries (JSON, D-018)
    undo\          journal.jsonl, blobs\
    ai\            conversations\ (D-058)
    commands\      script commands (*.cs), ai\
    plugins\<id>\  extensions\<id>\  packs\<id>\
    models\        GGUF files (relocatable)
    logs\          app-*.log, elevated.log, crash\
    cache\         scripts\, blocks\ (captured text beyond the cap), nuget\ (completion)
    backup\        copies taken before format migrations
    quarantine\    files that failed to parse at startup
    run\           instance.lock, startup phase sentinels, control.json (only while the control API is enabled)
```

| Store | Format | Status |
| --- | --- | --- |
| History, undo journal, library, conversations | JSONL / JSON with in-memory indexes; compacted at startup above a size limit. No SQLite (no native dependency). | Accepted (AQ-43, D-067) |
| Command library (D-018) | One search index over user snippets, history and AI-saved entries, each with a source label. Community cheat sheets and the built-in curated library are cut (D-087). Runnable entries are unbound id forms with typed placeholders keyed by parameter name (4.10), validated against the registry and shown in the user's words. A **Steps** entry is an ordered list of unbound id forms run as separate blocks, stopping at the first Failed or Cancelled one (AQ-79). `Save #n` on any block saves it (`Save #12-#15` saves a Steps entry). Shown in the Command Index's My Library tab; import/export as packs (with the user's Vocabulary spellings, D-072). | Decided (D-018: sources, one index, local storage, import/export; D-057: My Library tab); entry format Accepted (AQ-43, D-067); community cheat sheets and curated library cut (D-087, superseding AQ-95's reference-only rule; curated library: owner to confirm, D-087); Steps entries Accepted (AQ-79, D-069); id forms Accepted (D-075, C3) |
| Session restore (D-024) | Always: the active layout, its panels, and each Console's session with name, Here, navigation stack and environment overlay. Environment variables whose names match the redaction patterns (TOKEN, SECRET, KEY, PASSWORD, PAT) are restored as names only: the variable is **unset**, not empty, and the restored Console's first block lists such names with a "Set" action (AQ-42). Optional (setting, off by default): block results, capped, with the same redaction as history; when on, Problems and Test Results show the restored last results marked stale ("from yesterday 18:02") until the next build or test run (AQ-42). AI conversations are not part of it: they are persisted app-wide by the conversation store (AQ-54). Written on change, debounced. | Decided (D-024: session restore); content Accepted (AQ-42, D-067) |
| Caches | Rebuildable; safe to delete | Accepted (AQ-43, D-067) |
| Backup | `Export settings` and `Import settings`: a zip of `data\` (including `vocabulary.json`) without caches, models, logs and `run\`. | Accepted (AQ-43, D-067) |
| Finding the data | `Show diagnostics` shows the path of `data\`, with an "Open data folder" action. A Docs page, "What xTerminal keeps", is generated from this store list with retention and redaction notes (history, undo blobs, captured-text caches, conversations, the 30-day undo retention). Stores that hold user content get one clear command where they have none (history: `Delete history`, Destructive, with a preview and a confirm). | Accepted (AQ-43, AQ-48, D-067); names Accepted (D-075) |

**Durability.** Status: Accepted (AQ-43, D-067).

| Risk | Rule |
| --- | --- |
| Torn JSON write (crash, power loss) | Every JSON write goes to a temporary file, then `File.Replace`, keeping a `.bak`. |
| Torn last line in a JSONL store | Readers drop a torn final line and log it. |
| A file that fails to parse at startup | Moved to `data\quarantine\<name>.<time>`; the app runs on `.bak` or the defaults, with a notification and an "Open file" action. The patcher never writes into a file it couldn't parse. |
| Format migration | Originals are copied to `data\backup\<fromVersion>\` first. |
| Downgrade (manual updates make rollbacks common, D-031) | Each file carries its format version; a build that finds a newer version opens that store read-only and says so, never downgrading it. |
| Two writers | Only the instance holding `data\run\instance.lock` writes shared stores (5.1). |

### 10.3 Logging and diagnostics

| Element | Design | Status |
| --- | --- | --- |
| Logging | `Microsoft.Extensions.Logging` abstractions with a small rolling file sink in `data\logs`; one logger scope per module and plugin | Accepted (AQ-43, D-067) |
| Metrics | `EventSource` counters: keystroke-to-paint, parse time, command start latency, items/s, queue lengths, frame times, process-host throughput, so standard .NET tools work on xTerminal itself | Accepted (AQ-44, D-067) |
| Commands | `Show diagnostics` (the app log, versions, startup phases, modules, plugins and extensions with load times, registry conflicts, helper and model state, missing tools such as git), `Export diagnostics` (redacted zip) | Accepted (AQ-48, D-067) |
| Network touch points | NuGet search, MCP servers (after v1, D-087), the manual check in `Show updates`. Each has a timeout and an offline state shown in the status bar; nothing on the input path waits for the network. All are listed in the docs and in `Show diagnostics`; per-item switches and an "Offline mode" master switch are part of AQ-63. | Accepted (AQ-63, D-067) |

### 10.4 Security

| Topic | Design | Status |
| --- | --- | --- |
| AI approval | Section 8.4 | Decided (D-012, D-038, D-052) |
| Other invokers | Section 3.8; RPC permissions section 9.4 | Accepted (AQ-06, AQ-33, D-067) |
| Secrets | `Secret` type and `[Sensitive]`; nothing typed into a program's stdin and no secret answer is ever stored; environment values set with `Set NAME=value` are `[Sensitive]` when the name matches the redaction patterns; user-editable redaction patterns (tokens, `password=`, connection strings, `--password` values in `Run` tails) applied before history, restore files, conversations, logs and AI context; history exclusion patterns | Decided (D-038: no-echo input never recorded); rules Accepted (AQ-50, D-067) |
| Build logs | Binlogs opt-in and deleted after reading (they hold environment variables) | Accepted (AQ-29, D-067) |
| Links | Ctrl+click opens; target shown first | Decided (D-038) |
| Images | Size and pixel caps before decoding | Accepted (AQ-45, D-067) |
| IPC | Four separate pipes with minimal surfaces: instance channel (one `open` message, always on, 5.1), child channel (askpass/edit, per-block tokens, job-membership check), control pipe (off by default; ACL + token + permissions), elevated pipe (first-instance flag, PID checks + nonce) | Accepted (AQ-24, D-067) |
| Elevation | Separate helper, fixed catalog, everything logged, idle exit, main app never elevated | Decided (D-052); lifetime and trust Accepted (AQ-56, D-067) |
| Plugins and scripts | Full-trust warning; provenance floor for AI auto-run; banned-API check for scripts; safe mode (10.9); library packs never execute embedded generators (navi-style `$ var:` lines are not run) | Decided (D-032); rest Accepted (AQ-32, D-067) |
| Unsigned elevated helper in a user-writable folder | D-040 (per-user, user-writable folder), D-042 (unsigned) and D-052 (elevated helper) together leave a residual risk: same-user malware can replace the helper, or patch `xTerminal.exe` and its DLLs in the same folder, and the UAC prompt shows "Unknown publisher" for the genuine and a replaced helper alike. A hash check before launch is only a corruption check, not a defence. The catalog limits accidents, not attacks (7.7). AQ-56 (accepted, D-067): at the first elevation the helper is installed into an admin-only folder and always launched from there; the residual risk is documented in SECURITY.md. | Accepted (AQ-56, D-067) |
| Privacy | No telemetry and no automatic crash upload are designed. Crash reports stay local (10.9). What may leave the machine, and when, is AQ-63. | Accepted (AQ-63, D-067) |
| VT-specific D-038 items | OSC 52, DECRQCRA and Kitty graphics no longer apply: nothing is interpreted (D-044) | Accepted (AQ-47, D-067) |

### 10.5 Accessibility (D-038)

Status: reduce motion and the high-contrast theme are Decided (D-038, D-054); real-control peers instead of D-038's custom terminal peer (AQ-47), the announcer and the key assignments are Accepted (AQ-17, D-067).

- Blocks, items, tables, trees and panels are real Avalonia controls with automation peers; no
  custom grid peer. Blocks are named "*command*, *status*, *summary*"; items expose their columns.
- The status stream feeds a **live-region announcer** ("Build failed, 3 errors"), with
  configurable verbosity; the interpretation strip is readable.
- Long captured text needs a text-range provider; whether Avalonia offers one is unconfirmed
  (spike S-09).
- Keyboard paths for everything: blocks (Ctrl+Up/Down), items (arrows), actions (Ctrl+., Shift+F10,
  Menu key), palette, panels (F6 cycles), HUD windows when the HUD comes (Later, D-086; ``Ctrl+` `` hotkey, `Show <panel kind>`, `Focus`, the panel
  switcher, palette focus rules), pending prompts (6.1).
- Reduce motion turns pulses, GIFs and animations down to minimal (D-038, D-054). High-contrast
  theme built in. Text zoom applies everywhere. Strong glass keeps a minimum tint behind text so
  contrast never drops below accessibility levels (D-054).

### 10.6 Performance targets, redefined (D-022)

Same machine as D-022; AI excluded. Status: Accepted (AQ-44, D-067); warm start and memory amended
by D-082 (items 3 and 4); "freeze", "Stop visible" and the keystroke measure defined by D-083.

| Metric | Target |
| --- | --- |
| Warm start to input ready | < 500 ms is the goal, not a release gate (D-082 item 3). M1 works on it (phase timestamps in `--startup-probe`, composite ReadyToRun, deferred work), and the owner decides at the end of M1 whether a small miss ships. Script compiles (D-084) and the AI backend are never on the startup path; restore never waits on the network (7.3). |
| Keystroke to painted input with highlighting and strip | < 16 ms median, < 33 ms p99. For M1 it is measured as input to render complete (the input event to the composition batch that draws it); keystroke-to-photon is measured before M4 (D-083). Re-measured with Glass in M4 (D-086). |
| Parse + classify per keystroke | < 2 ms |
| Completion popup from in-memory sources | < 50 ms; slow sources stream in |
| Enter to block visible with header | < 50 ms |
| In-process command start overhead (bind + policy + block) | < 5 ms; first item painted < 50 ms |
| Captured output | 50 MB/s ingest without UI freeze: no UI frame gap over 100 ms, and the queue between the process host and the UI stays bounded. Stop visible < 300 ms: from Stop to the root process's exit, for a program that obeys Ctrl+C or end of input. A program that ignores both: tree gone within the ladder timeout (3 s, 7.6, D-082). Definitions: D-083. |
| Large result | A table at the 200k-item cap scrolls at 60 fps (virtualized); memory bounded by the caps (6.3) |
| `List` on 10k entries | First items < 100 ms; complete < 1 s |
| `Status` on a 10k-file repo | First items < 300 ms (spike S-12); status-bar refresh never blocks input |
| Cooperative cancellation of built-ins | < 200 ms |
| Idle memory (one Console, 500 blocks, AI not loaded) | About 150 MB, read as the number Task Manager shows for xTerminal and reported in round numbers. A rough aim, not a precise bar: only a clear regression (tens of MB) is a finding (D-082 item 4). |

### 10.7 Testing strategy

Replaces the VT-conformance, golden-screen and shell-integration lines in `contributing/process.md`.
Status: Accepted (AQ-46, D-067).

| Layer | Tests | Runs |
| --- | --- | --- |
| Language | Table-driven golden tests: input → tokens, classes, candidates, bindings, completion, diagnostics (every example in section 4.4). Round-trip: an id form rendered in default words and in renamed words parses back to the same form (4.10). Fuzzing: no throws, bounded time. | Windows and Linux, every PR |
| Registry validation | Every built-in descriptor: naming rules XT0101-XT0109 and XT0201 (summaries, examples that parse and bind to their declared id, safety, a preview path), platform declarations, flat AI schemas within the llama.cpp subset, spelling targets exist, `Format`/`Parse` round-trip in the invariant culture, the dispatch check of 9.6 (no duplicate word and kind, only recorded ties) | Every PR |
| Spelling packs | The §4.4 golden examples and the common-spellings list (AQ-80) kept as a regression test: each line resolves to its expected candidate or teaching entry; no pack row maps to a Destructive option. The owner's history corpus is dropped (D-080). | Every PR |
| Docs | Every example in descriptors **and** in shipped Markdown parses and binds to its declared id against a fixture Here; every F1 target and error id has a page (10.10) | Every PR |
| Commands | Through a test host: fake file system behind `IFileQueries` (including cloud placeholders, reparse points, volumes without a Recycle Bin), effect recorder behind `IEffects` (checks that Preview performs **no** writes and that undo restores snapshots), scripted fake process runner | Every PR |
| Engine | Runner pipeline with fake commands; block state machine; bind-time snapshot rules; preview digest check; undo preconditions; policy matrix per invoker and provenance as a decision table; live-view runs leave no trace | Every PR |
| Process host | Pipeline tests on recorded raw bytes (`\r` progress, prompts without newline, mixed encodings, escapes to strip, binary output). Windows integration with a purpose-built child program: prompts, ignores Ctrl+C, spawns grandchildren that keep the pipe open, opens `CONIN$`, writes OEM bytes; verifies job cleanup, block completion with lingering descendants, the ladder, separate-window mode, detached GUI launches, `.cmd` argument escaping, the base environment | Pipeline every PR; integration every PR on Windows runners |
| Wrappers | git: parser fixtures plus real temporary repos (hooks, conflicts, renames, non-ASCII paths, `safe.directory`, concurrent status and commit). dotnet: recorded logger streams, fixture projects for the logger route and its fallback, a localised (de-DE) MSBuild fixture (wrappers decide from codes and machine formats, never message text), MTP and VSTest runs, package list/search | Fixtures every PR; real tools nightly against the latest SDK |
| Protocol | One contract suite against the in-process adapter and a real out-of-process peer (a sample extension once extensions ship after v1, D-087); all messages validated against the JSON Schema | Every PR |
| API compatibility | PublicApiAnalyzers, package validation, oldest-minor plugin load test | Every PR, from the slice that enables third-party loading |
| Scripting | Compile/load cycles through the installed .NET SDK (D-084); banned-API errors; rejected type registrations; weak-reference unload check (reported, not gating); cache invalidation | Every PR |
| UI | Avalonia.Headless: view snapshots, virtualization, keyboard flows (including focus arbitration, Destructive confirmations and Ctrl+C in the input editor, AQ-77), automation names, layout round-trips (Tiled and floating panels; HUD when it comes, D-086), placeholders for missing contributors | Every PR |
| Data | Durability fixtures: torn JSONL lines, corrupt and newer-version files, migrations with backups; crash-recovery sentinels | Every PR |
| AI | Fake backend for orchestration, the JSON-action loop, shortlist, retries, approval and the request queue; offline eval set (request → expected id form, in default words) with the real model across every surface, reported, not gating | PR / nightly |
| Security | Secrets never reach history, logs, session files or AI context; elevated catalog rejects unknown operations and wrong clients; child-channel tokens can't reach other blocks | Every PR |
| Architecture | Dependency rules of section 2.3 | Every PR |
| Performance | BenchmarkDotNet for parser, completion, text pipeline, result buffer; startup and keystroke-latency harness (D-022 consequence) | Nightly, trends kept |
| Newcomer feedback | No arranged usability test (AQ-93, D-071). GitHub issue templates ("I couldn't find how to…", "this name confused me") and a **Report a problem** link in `Help` that opens a pre-filled issue in the browser; nothing is sent automatically. Reported misses feed the teaching packs and hints. | Continuous, from the first release |

### 10.8 Packaging (D-005, D-029, D-031, D-040, D-042)

| Aspect | Design | Status |
| --- | --- | --- |
| Build | Self-contained ReadyToRun, untrimmed (plugins); composite R2R evaluated by measurement. Helpers NativeAOT. Models never in the installer. Roslyn is not shipped (D-084). AI natives: the CPU llama.cpp backend ships in `app\`; the Vulkan (GPU) backend, about 55 MB, is an optional installer component (D-086); no CUDA backends. They load only when AI is enabled; the installer and the release notes state the Vulkan component's size. | Decided (D-005, D-029; models not bundled: D-010); composite R2R, backends and helpers Accepted (AQ-24, AQ-30, AQ-44, D-067); no Roslyn (D-084); GPU engine optional (D-086) |
| Installer | Per-user, with `app\` and `data\`; an optional component for the AI's GPU engine (D-086); Start menu entries for xTerminal and "xTerminal (safe mode)"; uninstaller that asks before deleting `data\`; optional "Open xTerminal here" (`--here <path>`, forwarded over the instance channel). Upgrades replace `app\` only. Before replacing it, the installer asks a running instance to exit (helpers included) over the instance channel, with Inno Setup's "close applications" as the backstop. Unsigned; README explains SmartScreen. | Decided (D-031, D-040: data next to the app, D-042); install location Provisional (D-040); tool and upgrade handling Accepted (AQ-49, D-067); GPU component Accepted (D-086) |
| Supported platforms | Windows 11 only, x64 first; arm64 once the llama.cpp backend is verified there. Windows 10 is not supported, so Windows 11 APIs (Mica and Acrylic backdrops, modern notification APIs) are used without Windows 10 fallbacks. CPU baseline: R2R targets a recent x86-64 level, with extra startup on older CPUs. | Accepted (AQ-67, D-068) |
| Docs | The build generates the reference pages from descriptors, the settings registry, panel metadata and keybindings, and copies them with the hand-written `docs/user` and `docs/extending` Markdown into `app\docs\` (10.10). | Decided (D-061, D-066); step Accepted (AQ-43, D-067) |
| Helper self-test | At startup (off the input path) the helpers answer `--version` over the child channel. A helper blocked by Smart App Control or antivirus is reported in `Show diagnostics`, and git operations that need it go to the separate window with an explanation. | Accepted (AQ-24, D-067) |
| Smart App Control | M0 ran with Smart App Control in evaluation mode, which says nothing about enforcement (S-16). Before the first public release, the unsigned helpers (D-042) are tested once on a clean Windows 11 VM with enforcement on. | Accepted (D-083) |
| Updates | Manual (D-031). `Show updates` shows what's new in this version (from the docs, D-061) and offers a manual check, instead of any background check. After an update its what's-new part opens without a check and lists changes, disabled plugins and scripts to recompile, and newly auto-runnable commands (8.4). | Decided (D-031); commands Accepted (AQ-49, D-067); one `Show updates` Accepted (D-075) |

### 10.9 Crash recovery

xTerminal is one process (AQ-19), and in-process plugins, scripts, SkiaSharp and llama.cpp can take
it down. Status: Accepted (AQ-19, D-067).

| Concern | Design |
| --- | --- |
| Crash loops | Phase sentinels in `data\run\` (startup, plugin load, layout restore, model load). If the previous run died inside a phase, the next start skips it: plugins disabled, default layout, or AI off or CPU-only. The first block says why and offers re-enable actions. `--safe-mode` and the "xTerminal (safe mode)" Start menu entry do the same on request. |
| Unsealed undo entries | Sealed as Interrupted at startup and undoable through the normal preconditions (5.4). |
| Commands killed by the crash | The restore store records running blocks (bound id form, Here, start time; 4.10). After an unclean exit the restored Console shows "Interrupted by a crash: Run again?" rows (state Interrupted). A row whose line contains `Last`, `Selection` or `#n` opens in the input instead of running (AQ-84). After a normal exit that stopped long-running blocks (5.5), the same rows are offered as "Stopped at exit: Run again?" (AQ-42). |
| Faults outside awaited code | `AppDomain.UnhandledException` and `TaskScheduler.UnobservedTaskException` write a local crash report to `data\logs\crash\` that attributes the fault to a module by its stack, so the next start can offer to disable that plugin. Native faults are attributed by the phase sentinel. Reports never leave the machine on their own (AQ-63). |

### 10.10 Built-in documentation (D-061, D-066)

The docs are one index fed by data the app already has, plus hand-written Markdown. D-066's
"generated at build time" applies to built-ins; everything added at run time is indexed when it
loads. Status: Decided (D-061, D-066: in-app docs, five audiences, generated reference); pipeline
Accepted (AQ-43, AQ-47, D-067).

| Source | Becomes | When |
| --- | --- | --- |
| Built-in command descriptors, the settings registry (D-056), `IPanel` metadata, keybindings, theme tokens, error ids | Reference pages (commands, settings, panels, keys, tokens, errors) | Build time, shipped in `app\docs\` |
| Hand-written `docs/user` and `docs/extending` Markdown (D-066 audiences 3 and 4) | Getting started, concepts, how-to, troubleshooting, extension guides | Build time, shipped in `app\docs\` |
| Plugin Markdown (`IModuleBuilder.AddDocs`), plugin, script, AI-written and extension descriptors, MCP tools, the user's Vocabulary (words and other spellings, D-072) | Pages and reference rows with a source label | Load time; removed when the source unloads |

- **One owner:** the Docs module owns the index, `Help` and F1 targets (2.2). `search_docs` (8.3)
  reads the same index; D-066's `SearchDocs` is the concept name.
- **F1 on anything:** a command in the input, a setting, a panel, a result item, an alias (opens
  its target's page), a chip, badge or state word, and an error id (every `ErrorItem` code has a
  page, 3.9).
- **Pages the reviews asked for**, hand-written: "Coming from bash or PowerShell" (a translation
  table: current directory → Here, last output → `Last`/`#n`, pipeline → actions, `Last` and
  filter, tab → Console, alias → the Vocabulary's other spellings, `sudo` → the shield, Ctrl+R → history search),
  "What the assistant can see" (AQ-90; inference is local, D-010), "What xTerminal keeps" (10.2),
  and one paragraph saying captured runs behave as the tool does in CI (AQ-87).
- **Examples are tests:** examples in descriptors and in Markdown are written in default words,
  declare their expected id, and parse and bind in CI (10.7).
- **The user's words:** reference pages are generated per id and rendered at view time in the
  user's words; examples are shown in the user's words, and "Try it" inserts them; `Help X`
  accepts any word and shows "default: Delete" beside a renamed word (D-072). Accepted (D-075).
- **Report a problem:** `Help` carries a link that opens a pre-filled GitHub issue in the browser;
  nothing is sent automatically (D-071).
