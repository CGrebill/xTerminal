# M1 build plan

A working plan for building roadmap M1, written at the start of M1 (2026-12-15). It is not a decision record: where it needs a default, D-089 records it. Slices may be split or reordered as work shows.

Basis: `master` at `7099582` plus the D-084..D-088 doc updates, D-001..D-088, roadmap "## M1", `m0-triage.md` §2-§3, and architecture §2-§7 and §10. Bare § numbers are architecture sections. I use the glossary words: Console, Here, block, separate window.

## 1. What exists and what M1 needs

| M1 scope area | Exists today (paths) | Missing for M1 |
| --- | --- | --- |
| Public API (§2.2, §3.2) | `src/XTerminal.Extensibility/`: `CommandAttribute` (word, `Kind`, `Id`, `Summary`, `Safety`, `Reversible`, `UserOnly`, no `Traits`), an empty `CommandContext`, `ICommand`, the parameter attributes (`Argument`, `Role`, `Option`, `Keyword`, `RawTail`, `MustExist`), `Severity`, and the static-abstract `IValueType<TSelf>` with 19 value types including `Choice<TEnum>` (`ValueTypes.cs`) | `[Example]`, `Traits`, `CommandContext` members, `IResultWriter`, core item records, `CommandException`, `IFileQueries`, `IEffects`, `IUndoAction`, `IProcessRunner`, `IUserInteraction`, `IModule`, session snapshot and mutator, `IEditorService`, `IValueType` `BindContext` (D-078 item 11) |
| Registry (§3.1, §3.4) | `src/XTerminal.Core/CommandRegistry.cs`: reflection descriptors (`CommandDescriptor`, `ParameterDescriptor`), unique ids | Traits, examples, provenance, item types (§3.10), settings descriptors (§10.1), module registration, platform filtering, the registry validation test (XT0101-XT0109, XT0201) |
| Language (§4) | `src/XTerminal.Core/Language/*`: tokenizer, resolver, binder, Vocabulary snapshot and spelling packs, strip, `ToCanonicalText`. 176 golden cases in `tests/XTerminal.Core.Tests/Language/` | The `Bind` step to a typed `BoundCommand` (§4.3 sketch), completion (§4.6), highlighting (§4.7), the search index for the index chooser, a real `HereSnapshot` (stat, git, PATH, package and block caches), shipped shell and synonym packs (AQ-80; test copies exist in `tests/.../Packs/`), the Vocabulary user layer and its commands |
| Engine (§5) | Nothing. `BlockState` (4 values) and `BlockInfo` in `Language/Contracts.cs` are only for the language | Sessions, blocks, the runner, the safety policy, `ResultBuffer`, effects, undo journal, history, cancellation, the status stream, activity feed, prompt service |
| Commands (roadmap table) | Only stubs: `src/XTerminal.UI/Demo/DemoCommands.cs` (List, Navigate, Status, Show history, Show commands, Help; they throw if run). The test registry `tests/.../TestCommands.cs` holds about 60 shapes | Every M1 command |
| External programs (§7) | Spike code only: `spikes/WinProcess/` (JobObject, CmdLine, Stopper, RecycleBin, S0x cases), never referenced by `src/` | Core's process layer, `XTerminal.Platform.Windows`, helper exes, profiles, the separate window, the environment |
| UI (§6) | `src/XTerminal.UI/`: `ConsoleView` (plain `TextBox`, strip on every keystroke, Enter appends a static `ConsoleBlock` saying "Nothing ran"), `ConsoleBlock.cs`, `MainWindow`, `Theme/XTerminalTheme.axaml` (dark tokens, Inter), `Demo/DemoHere.cs` (fixed fake Here `C:\src\app`) | Live blocks and item views, virtualization and segments, the chooser, completion, panels and the Tiled host, `Extensibility.UI`, `Modules.UI`, palette, pulse, accessibility peers, the high-contrast theme |
| Platform and data (§10) | `src/XTerminal.App/`: `Program.cs` (`--version`, `--startup-probe`, `--safe-mode` accepted with no effect), `StartupProbe.cs`, composition root wired to `DemoConsole`. `build/` has the installer; `.github/workflows/ci.yml` builds and tests `xTerminal.slnx` on windows-latest and ubuntu-latest | Data folder, settings, durability, single instance, restore, crash recovery, docs pipeline, logging, security redaction |
| Tests | Core.Tests (language golden and decisions, registry), UI.Tests (Avalonia headless `ConsoleViewTests`, `DemoConsoleTests`), Architecture.Tests (`DependencyRuleTests`: Core, Extensibility, UI, App) | Modules.Tests, Platform.Windows.Tests, engine, command and process-pipeline tests, data durability tests |

What D-084..D-088 change for M1. Only Glass ships, and it arrives in M4, so M1 builds no Performance mode and no window glass (D-086). Activity and Notifications are one Activity panel with a filter (D-087). OP-04's generic engine is Later; M1 only keeps stable item keys and columns (D-088). OP-17 is cut (D-088). The `.xtblocks` files and block exporters are cut, and OP-06 keeps only the `BlockRecord` restore format (D-087). Roslyn is gone (D-084), which affects M3, not M1. The Editor must pick a text engine that can grow into the later C# editor app (D-085).

## 2. Slices

The order follows the owner's daily checklist (exit criterion 1): navigate and list, file changes with undo, find and open, then `Run dotnet build/test` with Stop, the git sign-in through the separate window, and `Run git commit` with the Editor. Dependencies come first. Comfort and polish follow.

**How Windows-only parts build and test on Linux.** This rule applies to S2, S4, S5, S7 and S13.
- **Logic lives in Core.** Core holds every rule as pure, OS-neutral code: argv splitting, the `.cmd` escaping rule (D-083 item 1), the output text pipeline, the decoder choice, profile matching, the stop-ladder state machine, `CanRecycle` reasoning, and parsing of the `$I` record and of the environment. These are unit-tested on both OSes against recorded bytes and fakes.
- **Win32 stays thin.** `src/XTerminal.Platform.Windows` is a `net11.0-windows` project with `<EnableWindowsTargeting>true</EnableWindowsTargeting>`, the setup `spikes/WinProcess/WinProcess.csproj` already uses. It holds only P/Invoke adapters behind the §2.5 seams (`IProcessLauncher`, `ISeparateWindowLauncher`, `IRecycleBin`, `IEnvironmentSource`, `IShellOpen`, `IKnownFolders`, `IFileErrorExplainer`, `IGlobalHotkey`). It builds on ubuntu-latest.
- **Windows-only tests skip on Linux.** `tests/XTerminal.Platform.Windows.Tests` is also `net11.0-windows`. Each test starts with xUnit v3 `Assert.SkipUnless(OperatingSystem.IsWindows(), ...)`, so on Linux it builds and reports skipped, and on windows-latest it runs, including a purpose-built child program (§10.7 Process host row).
- **Fakes** (`FakeProcessLauncher` with scripted output and exit, `FakeRecycleBin`, `FakeEnvironmentSource`) live with the Core tests.
- **Verify first in S2.** No .NET SDK was available while writing this plan, so the claim that a `net11.0-windows` test project builds on Linux and reports skipped under `dotnet test xTerminal.slnx` is unverified. Check it first in S2. If it fails, set `<IsTestProject>false</IsTestProject>` on non-Windows hosts for that project. Either way, `ci.yml`, `release.yml` and the bench workflow need a look when the TFMs change.
- **The App and Architecture.Tests TFMs change in S2.** Once App references Platform.Windows, App becomes `net11.0-windows`. `tests/XTerminal.Architecture.Tests` loads `xTerminal.dll` by reference, so it becomes `net11.0-windows` with `EnableWindowsTargeting` too, or it loads App by path. The helper exes are NativeAOT projects that build anywhere and are only AOT-published on windows-latest (§2.3 rule 4).

| # | Slice | Goal and commands | Main types and files | Tests | Depends on |
| --- | --- | --- | --- | --- | --- |
| **S1** | Engine foundation, Navigate, List | Commands run for real. Real Here and navigation; `Navigate <folder>`, `Navigate Up`, `Navigate Back`, `Navigate Home`, `List`, `List IncludeHidden`; the demo registry is gone. Details in section 3. | New `XTerminal.Modules`; Extensibility contracts; Core `Engine/` (runner, policy, sessions, blocks, `ResultBuffer`, effects and journal skeleton, Here cache, `CommandHost`) | Engine, commands, registry validation, UI headless, architecture | — |
| **S2** | File changes, preview and undo | `Copy`, `Move`, `Rename`, `Delete` (Recycle Bin; `Permanently` is Destructive), `Create folder`, `Undo`, `Undo #n`, `Show history Undoable`, `Create checkpoint`, `Undo checkpoint` (OP-07), the `Preview` option on every modifying command, the inline Destructive confirm, and the Undo target in the strip with a confirm when it isn't the newest block (AQ-83) | Extensibility: real `IEffects` methods (§3.5), `PlannedChange`, `IUserInteraction.ConfirmAsync` (M8, minimal), `ctx.Progress` (`IProgressReporter`, §3.9), and a **minimal chooser** (pick from the candidates with Up/Down/Enter/Esc), so collisions and ties stop being dead ends long before S9. Core: the effects service in Run and Preview modes, the preview digest (§3.5), a persistent undo journal at `data\undo\journal.jsonl` plus `blobs\` (§5.4), `DataFolder` and the durability helpers (temp file + `File.Replace`, torn JSONL lines; §10.2), the safety classifier (`CanRecycle` raises to Destructive, §3.6). New `XTerminal.Platform.Windows` with `IRecycleBin` (port `spikes/WinProcess/RecycleBin.cs`, the `$I` check of D-083 item 11) and `IFileErrorExplainer`. Modules `Files/`. `--data <path>` (OP-14). | Effect-recorder tests (Preview writes nothing; undo restores; preconditions skip with a reason), journal durability fixtures, the policy table for user invokers, `CanRecycle` → Destructive, Windows-only Recycle Bin round trip and the long-path case (S-15) | S1 |
| **S3** | Find, View, Open, Compare | `Find <name or pattern>`, `Find "text"` (AQ-85: `TextMatch` items, skips binary, `bin` and `obj`, cloud placeholders), `View` (text with encoding detection; images, R-013, static), `Open` (default app), `Compare a b` (plain unified diff), `List Tree` with the tree view, link items with Ctrl+click (D-038) | Extensibility: `TextMatch`, `IHasLocation`, `ImageResult`, `LinkItem`, `TreeNode`, `DiffDocument` (§3.10). Core: `ITextFileCodec` (§7.7) and binary detection (§6.3 `View` rule). Platform.Windows: `IShellOpen`. Diff: an in-house Myers diff, or a library after its licence check (D-011). UI: minimal text, image, diff, tree, properties and code (plain until highlighting) views, and the table view with sort and filter writing a UI-free `ItemQuery` (OP-01) plus `Filter` (OP-01). Each view ships with its automation names (§10.5). | Fake-file-system tests for each command; `ItemQuery` evaluation over `ResultBuffer`; codec fixtures (BOM, UTF-16, OEM, ANSI); binary threshold; large-image caps | S1 (S2 for `Open` of the actions) |
| **S4** | Captured `Run` and Stop | `Run <program> ...`, `Run .\build.cmd`, `Find program`, `Stop #n`, `Stop All`, Ctrl+C from the input line with the target named in the strip (AQ-77), the stdin line with masking, "Waiting for input?" (3 s), the quiet hint (10 s, D-083 item 4), lingering-descendant report, binary output | Extensibility: `ProcessSpec`, `IProcessRunner`, `IRunningProcess`, `OutputChunk`, `TextOutput` (§7.2). Core `Processes/`: argv split, `.cmd` escaping (D-083 item 1), decoder (UTF-8, else OEM; D-083 item 2), escape stripper and line normaliser (§7.3), the ladder (D-082 item 2), block completion on root exit plus drain, segments of about 500 lines (D-083 item 8). Platform.Windows: `IProcessLauncher` (`CreateNoWindow`, suspended start, per-command job nested under `KillOnParentExit`), ported from `spikes/WinProcess/{JobObject,CmdLine,Stopper}.cs`. New helper `xterminal-bridge` (NativeAOT) with only `ctrl-signal`, using the §7.7 recipe. UI: text view with segments, a frame-batched drain, the stdin box, the Stop button. Also a real `IProgramCache` over PATH and PATHEXT from the session environment, and OP-15's `exitCodes` map with labels and the `NN%` progress detector. | Pipeline tests on recorded bytes (`\r` progress, prompts with no newline, OEM bytes, escapes, binary). Windows integration: job cleanup, Stop visible < 300 ms, the bridge exits 0 on 50-100 runs (triage §3), `npm install "is-number@^7"`, build-server survival (miss 9), whether a `start` window closes (miss 10), the code-page-65001 check. Flood keystroke harness (miss 6) | S1 |
| **S5** | Profiles, environment and the separate window | `programs.json` defaults and user overrides (§7.4) with the D-083 item 5 shipped entries and the `rm` destructive patterns; routing; refusal detectors with "Always for this"; `Run ... InSeparateWindow`, `Open window`, `Run #n InSeparateWindow` with its Modifies warning (AQ-87), `hold`; git sign-in routed to the separate window until S-03 passes (D-082 item 1); `Set NAME=value`, `Refresh environment`, `Show environment`, `Import environment`, `Import environment VisualStudio` (AQ-61); `Stop process`; concurrency keys and the Queued state (§5.3); refusing a UNC Here for cmd-routed programs | Core: the profile loader and matcher, the `Run` classifier from profiles (readOnly, denyArgs, destructive; §8.4 rows for the user only), environment composition (base + overlay + profile + injected set, §7.5). Platform.Windows: `IEnvironmentSource` (registry, the scrub list, the `WM_SETTINGCHANGE` notice), `ISeparateWindowLauncher` (S-05) | Profile matching table tests, routing decisions, environment composition, Windows separate-window integration (exit code kept, Stop works, bring to front) | S4 |
| **S6** | Panel host, Files and Activity | The Tiled host with one default layout (a Console with the Files side panel; split, resize, stack; Ctrl+PageUp/PageDown), the focus tracker and target Console (AQ-37 part), the change feed (M11) that also keeps the stat cache warm, live views (`Invoker.LiveView`), the Files panel (`Show files`), the Activity panel with its notifications filter (D-087) and the running tray, `Watch #n` (AQ-100), `Create console`, `Close`, `Focus`, `Show <panel>` with its `Open <panel>` spellings, drag and drop through `IItemTransfer` | New `XTerminal.Extensibility.UI` (`IPanel`, `IResultView`, `IItemTransfer`) and `XTerminal.Modules.UI` (§2.2). Core: layout model, `IActivityFeed`, `IChangeFeed`. UI: the Tiled host | Layout round-trips, live-view runs leave no trace (§10.7), change-feed debounce and overflow, keyboard tab moves | S1, S3 |
| **S7** | Editor and helpers | The Editor panel (open, save, find, go to line, encoding and line endings kept), `Edit`, `IEditorService.OpenAsync(path, block, ct, at)` with items that have a location opening at the line (AQ-86); the child channel with per-block tokens (§7.7, §10.4); bridge `edit` (`Run git commit` opens the Editor); the askpass helper; the remaining prompts `AskAsync` (text, secret), `ChooseAsync` and `EditTextAsync` (§3.9); S-03 on the owner's PC, then the in-block sign-in once it passes; "Open full output" | Text engine decision first: AvaloniaEdit and TextMateSharp checked on Avalonia 12 in CI, with their licence check (D-083 item 9, D-085). Extensibility: `IEditorService`, `TextLocation`. Modules `Editor/`. Helpers: `xterminal-askpass`, bridge `edit` and `hold`, sharing one source-linked message file | Child-channel token checks (a child can't reach another block), the edit round trip with a fake Editor, Windows integration with real `git commit` | S4, S6 |
| **S8** | History and block commands | History (§5.7) with redaction (§10.4), Up/Down and Ctrl+R, history ghost text, `Show history`, `Delete history` (Destructive), `Run #n` (replays the bound form and stops a running block first, AQ-99, OP-18), `Copy #n` (`As Json`, `As Csv`, `As Command`; Markdown is a section-4 question), `Collapse #n`, `Expand #n`, `Clear`, `Show cleared`, `Last`, `Selection`, `Clipboard` and `#n` bound to collections (OP-03), the paste queue (AQ-79), block-list virtualization, follow mode, Ctrl+F, "Show all N", Here chip breadcrumb clicks, `View #n As Json` (OP-15), and OP-05's script object model (`ctx.Commands` as `ICommandInvoker` with `QueryAsync<T>`, `Items<T>`, `IBlockReader`) | Core: `HistoryStore` (JSONL, bound and unbound forms, §4.10), item conversion for `Last` (needs the §3.3 `TryConvertFrom` decision), and binding from a stored form (`Bind(CommandForm)`, needs Q19). UI: virtualized block list holding data, not controls (§6.3) | Redaction tests (secrets never reach history), replay of the frozen binding, collection binding, virtualization with 500 blocks | S1, S4 |
| **S9** | Input editor, chooser and language completion | Completion (§4.6), inline highlighting in the `TextBox` (§4.7, AQ-51 fallback), the full chooser (S2's minimal one plus Tab to copy the candidate, safety badges and preview buttons, "Remember this choice" C11), the runner-up on Alt+Down, the search index and the index chooser, `?` lines opening the index chooser with "the assistant isn't in this version yet" (AQ-70), operator translations (AQ-78), the shipped shell teaching pack and synonyms pack with the AQ-80 list as a fixture, the generated input-editor key table (AQ-82), the decision entry for the open LANG edge cases and per-character quote information on `ValueToken` (triage §3 Language) | Core: `CompleteAsync`, the search index; the §3.3 `IValueType` shape (section 4) | Golden completion cases, the AQ-80 regression test, `Parse(ToCanonicalText(form))` round trip under a renamed Vocabulary (exit criterion 3) | S1; S8 for history ghost text |
| **S10** | Settings, Vocabulary, packs, palette and keybindings | Data folder settings (`settings.json` with comments, source-generated STJ), the settings registry with `UserOnly` keys (D-074), the comment-preserving patcher, hot reload, `Set <key> <value>`, `Show settings`, the Settings panel; the Vocabulary user layer `data\vocabulary.json` with validation on save and import (XT0108) and the update-notice channel (D-078 item 6); `Rename command`, `Create alias`, `Delete alias`, `Show aliases`, `Export vocabulary`, `Import vocabulary` (`UserOnly`), Settings → Vocabulary, the "Make alias…" action; the pack loader for `data\packs\` (theme, vocabulary and profile packs, D-087); keybindings stored as unbound id forms; the command palette; the menu button; `Show shortcuts` | Extensibility: settings-section contracts. Core: settings registry, patcher, pack loader | Patcher keeps comments, an invalid edit keeps the last good snapshot, user-only keys are refused for non-user invokers, Vocabulary round trips | S6 (hot reload uses the change feed) |
| **S11** | Attention, status and first run | The status stream (M7), `AttentionNeeded` and `AttentionResolved`, pulse rules and hues (AQ-38: violet, purple), status items (Here, running count), the taskbar flash and overlay badge (AQ-66), focus arbitration for prompts and Ctrl+Shift+Enter (§6.1), the welcome block (AQ-53, AQ-92 text for M1), one-time hints | Core status stream; UI pulse overlay (a composition overlay, never on the typing path) | State-to-surface table tests (§6.6), focus-arbitration keyboard tests | S6 |
| **S12** | Docs and diagnostics | The docs pipeline (§10.10): generated reference, shipped `docs/user` Markdown, load-time index, F1 targets, a CI test that every Markdown example parses and binds; `Help` with the welcome page and the **Report a problem** link (D-071); the Docs panel; `Show commands` with the Command Index "All Commands" tab (D-087 keeps it); logging (§10.3); `Show diagnostics` with "Open data folder"; `Export diagnostics`; `Show updates`; error-code pages; pack-format docs; the "Coming from bash or PowerShell" and "What xTerminal keeps" pages | Modules `Docs/` (the one owner of `Help`) | Docs examples test (§10.7 Docs row), every F1 target and error id has a page | S6, S9 |
| **S13** | App lifecycle, restore and security baseline | Single instance, the instance channel and lock (§5.1), `--here`, `--input` (OP-16), session restore with the `BlockRecord` format (OP-06, D-087), Here validated asynchronously with a fallback, names-only variables coming back unset (AQ-42), crash recovery with phase sentinels, safe mode and Interrupted blocks, unsealed journal entries sealed at start (§10.9), quarantine, backup and newer-version read-only (§10.2), redaction of restore files and logs (AQ-50), the opt-in bring-forward hotkey (OP-19, `IGlobalHotkey`), the confirm before closing with running blocks | Core: restore store, sentinels. App: instance channel. Platform.Windows: `IGlobalHotkey` | Data durability fixtures, a crash mid-block gives Interrupted, the security row of §10.7 | S2, S8 |
| **S14** | Accessibility, themes, performance and release | Closing accessibility, since each view slice already ships its automation names: the S-09 result turned into automation peers on blocks, items and captured text, the live-region announcer, keyboard paths, reduce motion, text zoom (§10.5); dark and high-contrast token packs, Inter and JetBrains Mono, Fluent icons (§6.7); performance closure (startup phases in `--startup-probe`, composite ReadyToRun, a pinned composition mode, deferred work, a memory breakdown and the relabel of `latency.owner.md:12`, giving text pages back after a flood, recording the first launch after install); installer "Open xTerminal here" and the safe-mode entry; the Smart App Control test on a clean VM (D-083 item 10); a smoke test on a released Windows 11 build; `THIRD-PARTY-NOTICES.md`; `CHANGELOG.md` | — | Headless automation-name tests, the benchmark trend, the installer CI job | all |

**Early checks that run alongside S1:**
- **S-09** (screen reader) and **S-15** (folders longer than `MAX_PATH`), as the roadmap says. S-15 feeds S2 (recycling long paths) and S4 (a long Here).
- The **AvaloniaEdit and TextMateSharp check on Avalonia 12 in CI, with their licence check** (D-083 item 9). It gates the Editor in S7, and so `Run git commit` on the daily checklist.

**S-03** runs on the owner's PC during S7.

**Coverage check.** This maps the roadmap M1 scope and the triage §3 boxes to slices.
- **Command engine and language:**
  - registry, item types and actions: S1, S3, S8;
  - grammar, binding, completion, highlighting, strip, chooser: S1 (bind), S9;
  - Vocabulary: S10;
  - teaching packs: S1 (minimal `cd` and `ls`), S9 (full);
  - operators and the paste queue: S9, S8;
  - runner, policy, preview, undo, parallel blocks: S1, S2, S5;
  - history, Ctrl+C, the Undo target, `Run #n`, `Clear`, the key table: S8, S4, S2, S9.
- **Commands:**
  - Navigation: S1;
  - Files: S2 and S3, with `Clear` and `Show cleared` in S8;
  - Undo, preview and history: S2 and S8;
  - Programs: S4 and S5;
  - Environment: S5;
  - Blocks: S8, with `Watch #n` in S6, `Stop` in S4 and `Save #n` disabled until M2;
  - Vocabulary and settings: S10;
  - App: `Help`, `Show commands`, `Show diagnostics`, `Export diagnostics`, `Show updates` in S12; `Create console`, `Close`, `Focus`, `Show <panel>` in S6; `Show shortcuts` in S10.
- **External programs:**
  - captured host, ladder, bridge `ctrl-signal`: S4;
  - profiles, environment, separate window, detectors, the `rm` patterns: S5;
  - askpass and bridge `edit` and `hold`: S7.
- **Results and UI:**
  - block list, input editor, strip, running tray: S1, S8, S9, S6;
  - views: S1 (file list, message, error), S2 (plan, progress), S3 (table, tree, code, properties, image, diff, link), S4 (text);
  - Tiled host: S6; live views, Files and Activity: S6;
  - Settings panel: S10; Docs: S12; Editor: S7;
  - follow mode and Markdown copy: S8;
  - palette, keybindings and menu button: S10;
  - status, pulse, taskbar: S11;
  - themes and fonts: S14; first run: S11.
- **Platform and data:**
  - settings and patcher: S10; packs: S10;
  - restore, single instance, durability, crash recovery: S13;
  - docs pipeline: S12; accessibility: S14;
  - security: S8 and S13; installer: S14.
- **Opportunities:** OP-01 S3; OP-03 S8; OP-05 S8; OP-06 S13; OP-07 S2; OP-14 S2; OP-15 S4 (`exitCodes`, the `NN%` detector) and S8 (`View #n As Json`); OP-16 S13; OP-18 S8; OP-19 S13.
- **Prompts (M8):** confirm in S2; text, secret, choose and edit-text in S7; the stdin line in S4.
- **Triage §3:**
  - process host boxes: S4 and S5;
  - Files (Delete check, S-15): S2;
  - UI and performance: segments, "no freeze" and flood in S4; startup, memory, page release and first launch in S14;
  - Language (AQ-80 fixture, LANG decision entry, `ValueToken`): S9;
  - Release: S14. The `v*` tag and interactive uninstall are M0 leftovers for the owner.
- **Not sliced:**
  - `Save #n`, which the roadmap enables in M2;
  - S-12 and the logger items, which are M2 (triage "Carried").

## 3. Slice 1 in detail: engine foundation, Navigate and List

**Goal.** Typed lines run for real through one pipeline: language → `BoundCommand` → runner → block → Console. Two real modules on the public API prove rule 1 of §2.3. `Navigate` changes Here on the session's serial queue. `List` streams `FileEntry` items. The demo registry is deleted.

**Implements.**
- §1.4 M1 (registry), M2 (`Bind`), M3 (runner and policy, user rows), M5 (effects skeleton) and M6 (sessions and blocks).
- §2.2 (`XTerminal.Modules`), §2.3 rules 1-3 and §2.4 (`CommandHost`).
- §3.2 (`CommandContext`, `IResultWriter`), §3.4 (`Traits`, `[Example]`), §3.6 (`IUndoAction`), §3.8 (user column), §3.9 (`CommandException`, per-item errors) and §3.10 (core items).
- §4.2 (existence caches never block), §4.3 (`Bind`) and §4.10 (bound and unbound forms).
- §5.2 (pipeline and states), §5.3 (bind-time Here, the serial queue for `SessionState`), §5.4 (journal entries and sealing, in memory) and §5.6 (error model).
- §6.1 and §6.3 (bounded first view, "Show all N" left as text).
- Decisions: D-012, D-016, D-032, D-048, D-050, D-053, D-061 (examples), D-070, D-072 (ids stored), D-075, D-076 and D-088 (stable keys and columns). Rule 8 of AGENTS.md.

If this is more than a few hours, split it at the UI: **S1a** is headless (Extensibility, Core, Modules and their tests) and **S1b** wires the Console and deletes the demo.

### 3.1 Projects and solution

- **New `src/XTerminal.Modules/XTerminal.Modules.csproj`.** It has a `ProjectReference` to `XTerminal.Extensibility` only, embeds `**/*.jsonc` as resources, and sets `InternalsVisibleTo XTerminal.Modules.Tests`. Its boundary is U, the proof of the plugin API (§2.2, D-032). Add it to `xTerminal.slnx` under `/src/`.
- **New `tests/XTerminal.Modules.Tests/`.** It references Modules, Core and Extensibility. Add it to the slnx.
- **`src/XTerminal.App/XTerminal.App.csproj`.** Add a `ProjectReference` to Modules (App is the composition root).
- **`tests/XTerminal.Architecture.Tests/`:**
  - add a `ProjectReference` to Modules;
  - add `"XTerminal.Modules"` to `SrcAssemblies` and to `ForbiddenInCore`;
  - add the fact `Modules_reference_only_extensibility_and_the_runtime`: every reference of `XTerminal.Modules` is `XTerminal.Extensibility` or starts with `System` or `Microsoft.Extensions.` and ends in `.Abstractions`;
  - add the fact `Only_app_references_modules_among_the_src_projects`, the same way as the UI rule.
- **Shared fakes, linked like `LanguageTestHost.cs` is linked into the bench today:**
  - `tests/XTerminal.Core.Tests/Fakes/InMemoryFileQueries.cs`: Windows path rules applied lexically, so it runs on Linux;
  - `tests/XTerminal.Modules.Tests/Fixtures/FixtureHost.cs`: builds a `CommandHost` with the in-memory files of today's `DemoHere` (`C:\src\app`, `src\App\App.csproj`, `README.md`, `.gitignore` hidden, and so on), Home `C:\Users\demo`, and the Core and Files modules. It lives in Modules.Tests because it needs Modules; Core.Tests must not reference Modules.
  - Link `InMemoryFileQueries.cs` into Modules.Tests, UI.Tests and `bench/XTerminal.Latency`, and `FixtureHost.cs` into UI.Tests and the bench (via `<Compile Include=... Link=...>`). UI.Tests and the bench add references to Modules; they are not `src`, so §2.3 allows it.

### 3.2 Public API: `XTerminal.Extensibility`

Everything here is marked preview (D-032, AQ-34) and gets XML docs, because CS1591 is enforced on this project.

```csharp
// CommandAttribute.cs (add)
[Flags] public enum Traits { None = 0, ExternalProcess = 1, Network = 2, Elevated = 4, LongRunning = 8, SessionState = 16 } // §3.4, AQ-15
public sealed class CommandAttribute { /* existing */ public Traits Traits { get; init; } }

// ExampleAttribute.cs (new) — §3.4, D-061, XT0107. The expected id is the id of the class it decorates.
[AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
public sealed class ExampleAttribute(string text, string description) : Attribute
{ public string Text { get; } = text; public string Description { get; } = description; }

// Invocation.cs (new) — §1.2 invoker and provenance, §3.2
public enum Invoker { User, Palette, Keybinding, Action, Undo, Rerun, LiveView, Ai, Rpc, Mcp, Extension, Script }
public enum Provenance { Core, BuiltIn, Plugin, Script, AiScript, Extension }
public enum RunMode { Run, Preview }
public sealed record InvocationInfo(Invoker Invoker, Provenance Provenance, int BlockNumber, RunMode Mode);

// Session.cs (new) — §3.2 ISessionSnapshot / ISessionMutator, §5.3
public interface ISessionSnapshot                 // frozen at bind
{
    string ConsoleName { get; }
    string Here { get; }                          // absolute Windows path
    string Home { get; }
    IReadOnlyDictionary<string, string> Environment { get; }
}
public interface ISessionMutator                  // only for commands with Traits.SessionState
{
    ValueTask NavigateAsync(string folder, CancellationToken ct);   // pushes the old Here on the back stack
    ValueTask<string?> BackAsync(CancellationToken ct);             // pops; null when the stack is empty
}

// Results.cs (new) — §3.2, §3.9, §3.10
public interface IResultItem { string Key { get; } string ToText(); }    // Key: stable item key (D-088)
public interface IResultWriter                    // thread-safe
{
    void Write<T>(T item) where T : notnull;
    void WriteMany<T>(IEnumerable<T> items) where T : notnull;
    void Message(Severity severity, string text);
    void Summary(string text);
}
public sealed record MessageItem(Severity Severity, string Text) : IResultItem;
public sealed record ErrorItem(string Message, string? Code = null, string? Hint = null,
                               IReadOnlyList<string>? Suggestions = null) : IResultItem;   // suggestions: lines in default words
public sealed record PlannedChange(PlannedChangeKind Kind, string Target, string? Detail = null) : IResultItem; // D-050; used from S2
public enum PlannedChangeKind { Create, Modify, Delete, Move }
public class CommandException(string message, string? code = null, string? hint = null,
                              IReadOnlyList<string>? suggestions = null) : Exception(message) { /* props */ }

// Files.cs (new) — §3.2 IFileQueries; FileEntry here, see section 4, Q1
[Flags] public enum FileEntryAttributes { None = 0, Hidden = 1, System = 2, ReadOnly = 4, ReparsePoint = 8, CloudPlaceholder = 16 }
public sealed record FileEntry(string FullPath, string Name, bool IsFolder, long? Length,
                               DateTimeOffset LastWriteTime, FileEntryAttributes Attributes) : IResultItem
{ public string Key => FullPath; public string Extension => /* lexical */; public string ToText() => Name; }
public sealed record FileListOptions(bool IncludeHidden);
public interface IFileQueries                     // read-only; runs in Preview too (§3.5)
{
    ValueTask<FileEntry?> GetAsync(string path, CancellationToken ct);           // absolute path
    IAsyncEnumerable<FileEntry> ListAsync(string folder, FileListOptions options, CancellationToken ct);
    string? ParentOf(string folder);              // lexical, Windows rules; null at a drive or share root
}

// Effects.cs (new, skeleton) — §3.5, §3.6. The effect methods (copy, move, delete, write) are S2.
public sealed record UndoCheck(bool CanUndo, string? Reason = null);
public interface IUndoAction
{
    string Description { get; }
    ValueTask<UndoCheck> CanUndoAsync(CancellationToken ct);
    ValueTask UndoAsync(CancellationToken ct);    // §3.6 UndoContext arrives with S2's persistence
}
public interface IEffects
{
    RunMode Mode { get; }
    ValueTask RecordUndoAsync(IUndoAction action, CancellationToken ct);  // ignored in Preview mode
}

// CommandContext.cs (fill in) — §3.2; plain init properties so hosts and tests can build one
public sealed class CommandContext
{
    public required ISessionSnapshot Session { get; init; }
    public required InvocationInfo Invocation { get; init; }
    public required IResultWriter Out { get; init; }
    public required IFileQueries Files { get; init; }
    public required IEffects Effects { get; init; }
    public ISessionMutator? SessionState { get; init; }   // set only for Traits.SessionState commands
}

// Modules.cs (new) — §9.2, minimal
public sealed record ModuleInfo(string Id, string Version);
public interface IModule { ModuleInfo Info { get; } void Register(IModuleBuilder builder); }
public interface IModuleBuilder
{
    IModuleBuilder AddCommands(Assembly assembly);            // attribute scan (§9.2), for plugins: one module per assembly
    IModuleBuilder AddCommands(params Type[] commandTypes);   // explicit types: built-ins share one assembly (§2.1), section 4 Q18
    IModuleBuilder AddAliases(string resourceName);           // spelling pack JSON(C) embedded in the module's assembly
}
```

`CoreModule` and `FilesModule` both live in `XTerminal.Modules`, so each must register its own types with `AddCommands(typeof(Navigate))` and `AddCommands(typeof(List))`. Two assembly scans would register every command twice, and `CommandRegistry.Add` throws on the duplicate id. It would also make Core and BuiltIn provenance impossible to tell apart.

### 3.3 Core: `XTerminal.Core`

**Registry** (`CommandRegistry.cs`):
- `CommandDescriptor` gains `Traits`, `IReadOnlyList<ExampleDescriptor> Examples` (a plain `record ExampleDescriptor(string Text, string Description)` read from the attributes, because descriptors are data, §3.1) and `Provenance` (set by the host, never by the command, §3.4).
- `ICommandRegistry` (§1.4 M1) is extracted only if a second implementation appears. Keep the class (D-048).

**Language** (`Language/`):
- `ICommandLanguage` gains `BindResult Bind(Candidate candidate, ParseContext context)`. This is §4.3's `Bind(ParseCandidate)`, with today's `Candidate` standing in for `ParseCandidate`.
  - `Candidate` gets an internal reference to the resolver's `Binding`, set in `Resolver.Publish` from `Reading.Binding`. `Bind` reuses the typed values the binder already parsed from tokens, quoting included.
  - Binding from a stored `CommandForm` is not in S1. Forms keep `Format` text without the token's `Quoted` flag, so `SearchText` (quoted only) and `PathPattern`, `Number`, `BlockRef` and `EnvAssignment` (unquoted only) can't all be rebuilt the same way (Q19). It comes in S8 with history and `Run #n`. One candidate mechanism: render the form with `ToCanonicalText`, which round-trips by construction (D-078 item 9), and interpret that text.
- New `public sealed record BindResult(BoundCommand? Command, IReadOnlyList<LanguageDiagnostic> Diagnostics)`.
- Path values (`ValueShape.Path` and `Location`) are resolved lexically against the frozen Here with `WindowsPath.Resolve`. `Here`, `Home`, `~` and `%VAR%` are resolved too, following D-078 item 8 and D-079 item 2.
- `Last`, `Selection`, `Clipboard`, `Desktop` and `Downloads` give a diagnostic `NotYetSupported` in S1: S8 adds item conversion and `IKnownFolders` (S2).
- `Language/Contracts.cs`: replace `BlockState` with the §5.2 set: `Pending, AwaitingApproval, Queued, Running, NeedsInput, Stopping, Succeeded, Warnings, Failed, Cancelled, Abandoned, Denied, Previewed, Interrupted`. Add `bool IsCompleted` per the §5.2 table. `Rendering.cs:223` keeps `Running`. `FakeHere.cs:186` uses `IsCompleted`. The golden JSON's `"completed"` maps to `Succeeded` in `GoldenFile.cs`.

**Engine** (new folder `Engine/`, namespace `XTerminal.Core.Engine`):

```csharp
public sealed class BoundCommand                     // §1.2, §4.10
{
    public CommandDescriptor Descriptor { get; }
    public CommandForm Unbound { get; }              // values as written (stored by history, S8)
    public CommandForm Bound { get; }                // resolved values: absolute paths (journal, Run #n)
    public string Here { get; }                      // frozen at bind (§5.3)
    public IReadOnlyDictionary<string, string> Environment { get; }
    public Safety EffectiveSafety { get; }           // declared, raised by options (classifier from S2)
    internal ICommand CreateInstance();              // Activator + init setters from the resolved typed values
}

public enum PolicyVerdict { Allow, Confirm, Approve, Deny }
public sealed record PolicyDecision(PolicyVerdict Verdict, string? Reason = null);
public interface ISafetyPolicy { PolicyDecision Decide(BoundCommand command, InvocationInfo invocation); }  // §5.2
public sealed class SafetyPolicy : ISafetyPolicy
// The user family (User, Palette, Keybinding, Action, Undo, Rerun) gets the §3.8 user column: ReadOnly and
// Modifies → Allow; Destructive → Confirm. LiveView: ReadOnly → Allow, otherwise Deny. Every other invoker →
// Deny ("arrives in M3/M5"), and UserOnly with a non-user invoker → Deny. Fail closed.

public interface IBlock                              // §5.1, UI-free and observable
{
    int Number { get; }  string Input { get; }  string? Arrow { get; }  string CanonicalText { get; }
    BoundCommand Command { get; }  string Here { get; }  Invoker Invoker { get; }
    BlockState State { get; }  string? Summary { get; }  DateTimeOffset Started { get; }  TimeSpan? Duration { get; }
    ResultBuffer Items { get; }  int ErrorCount { get; }  string? ItemTypeName { get; }
    event EventHandler<BlockState>? StateChanged;
    Task Completion { get; }
    void Stop();                                     // cancels the token (the ladder is S4)
}

public sealed class ResultBuffer                     // §6.3: append-only, segmented, thread-safe
{
    public int Count { get; }
    public object this[int index] { get; }
    public IReadOnlyList<object> Slice(int start, int count);
    public event EventHandler<ItemsAppendedEventArgs>? ItemsAppended;   // (Start, Count), contiguous, in order
}

public interface ISession                            // §1.2, §5.1
{
    string Name { get; }  string Here { get; }  IReadOnlyList<string> BackStack { get; }
    IReadOnlyList<IBlock> Blocks { get; }
    event EventHandler? HereChanged;
    event EventHandler? CachesChanged;               // the Here cache learned something; re-interpret
    event EventHandler<IBlock>? BlockAdded;
    ParseContext CreateParseContext();               // snapshot: registry, Vocabulary, HereSnapshot, environment
    IBlock Start(Candidate candidate, string typedText, Invoker invoker);   // bind (Here frozen) → runner
    Task Ready { get; }                              // the first listing of Here is cached (see the Here cache below)
}

public interface ICommandRunner { IBlock Start(BoundCommand command, ISession session, InvocationInfo invocation); } // §5.2

public sealed class UndoJournal                      // §5.4, in memory in S1; persisted in S2
{
    public UndoEntry? Latest(string sessionName);    // newest sealed entry not undone
    internal UndoEntry Begin(string sessionName, int blockNumber, CommandForm bound);
}
public sealed record UndoEntry(long Id, string SessionName, int BlockNumber, CommandForm Command,
                               DateTimeOffset Time, IReadOnlyList<IUndoAction> Actions, bool Sealed);

public sealed class CommandHost                      // §2.4
{
    public static CommandHostBuilder CreateBuilder();
    public CommandRegistry Registry { get; }  IVocabulary Vocabulary { get; }  ICommandLanguage Language { get; }
    public ICommandRunner Runner { get; }  UndoJournal Journal { get; }
    public ISession CreateSession(string name, string here);
}
public sealed class CommandHostBuilder
{
    public CommandHostBuilder UseFileQueries(IFileQueries files);
    public CommandHostBuilder UseHome(string home);
    public CommandHostBuilder UseEnvironment(IReadOnlyDictionary<string, string> environment);
    public CommandHostBuilder AddModule(IModule module, Provenance provenance = Provenance.BuiltIn);
    public CommandHost Build();                      // registry from modules, Vocabulary from their alias packs
}
```

**Runner pipeline.** In `CommandRunner`:
1. Create the block in Pending.
2. Ask the policy. Confirm and Approve give the block state Denied with "Confirmation arrives in a later build" in S1, because the prompt service is S2. Deny gives Denied.
3. Set Running. `SessionState` commands go to the session's serial queue (a `Channel<Func<Task>>` drained by one loop, in submission order, §5.3). Others go to `Task.Run`, so the input never blocks (D-050).
4. Build the `CommandContext`: a `SessionSnapshot` from the `BoundCommand`, a `ResultWriter` over the block's buffer, the files, an `EffectsService(Mode, journal entry)`, and a `SessionMutator` only for `SessionState` commands.
5. Await `RunAsync`. The outcomes map to states (§5.6):
   - `CommandException` gives an `ErrorItem` (code, hint, suggestions) and Failed;
   - `OperationCanceledException` on the block's token gives Cancelled, with partial items kept;
   - any other exception gives the `ErrorItem` "Internal error in {id} ({module})" with the details collapsed into `ErrorItem.Hint`, and Failed;
   - a normal finish with `ErrorCount > 0` gives Warnings, else Succeeded.
6. Seal the undo entry. Entries are created only when an action was recorded, and a cancelled block is sealed too (§3.6).
7. Set `Duration` and raise `StateChanged`.

**Here and the caches.** These are in `Engine/HereCache.cs` and `Session.cs`:
- `Session` implements `IBlockCache`. `Last` is the newest block with `IsCompleted` and `Items.Count > 0` (§4.1). `Find(n)` looks up `#n`.
- `HereCache : IPathCache` never touches the disk on the caller's thread (§4.2, §7.3 Paths). `Probe(path)` answers Yes or No when the parent folder's listing is cached. Otherwise it answers Unknown, schedules that listing, and raises `CachesChanged` when it lands, so the Console re-interprets ("fills in as checks complete"). `HoldsProject` and `ListFolders` read the same listings.
- **Deterministic warm-up.** While Here's listing is missing, `.\Up` and `.\Home` are Unknown, so `Navigate Up` and `Navigate Home` are collisions and open the chooser (§4.3). Three rules close that window:
  - creating a session starts listing Here, and `ISession.Ready` completes when it is cached;
  - a `SessionState` block that changed Here completes only after the new Here's listing is cached, so the next line reads a warm cache;
  - every other block re-lists Here when it finishes (the change feed replaces this in S6).
- **What this means for tests and the Console.** Tests and the bench await `session.Ready` and `block.Completion` before they type. `InMemoryFileQueries` completes synchronously, so this costs nothing. One test uses a blocking fake to prove `Probe` never waits. In the real Console only the first moments after start can show a collision notice; the strip corrects itself on `CachesChanged`.
- The other caches are null in S1: git (`InRepository` false, branches No), programs (No; the real PATH cache is S4) and packages (No).

**File system.** `Engine/PhysicalFileQueries.cs` implements `IFileQueries` over `System.IO` (BCL only, no P/Invoke, §2.3 rule 2). It never follows reparse points (§7.3 Paths). Cloud placeholders are read from the `FileAttributes` bits (`RecallOnDataAccess`, `Offline`). See section 4, Q14 on whether it moves to Platform.Windows.

### 3.4 Modules: `XTerminal.Modules`

`Core/CoreModule.cs` (`ModuleInfo("core", ...)`, registers `typeof(Navigate)` and its pack) and `Core/Navigate.cs`:

```csharp
[Command("Navigate", Id = "core.navigate", Summary = "Changes Here.", Traits = Traits.SessionState)]
[Example("Navigate src", "Makes src Here.")]
[Example("Navigate Up", "Goes to the parent folder.")]
[Example("Navigate Back", "Goes back to the previous folder.")]
[Example("Navigate Home", "Goes to your home folder.")]
public sealed class Navigate : ICommand
{
    [Argument(0, Summary = "The folder to go to"), MustExist] public FolderPath? Target { get; init; }
    [Keyword("Up", Summary = "Go to the parent folder")] public bool Up { get; init; }
    [Keyword("Back", Summary = "Go to the previous folder")] public bool Back { get; init; }
    [Keyword("Home", Summary = "Go to the home folder")] public bool Home { get; init; }
    public ValueTask RunAsync(CommandContext ctx, CancellationToken ct);
}
```

- **Target.** `GetAsync` on the target. If it is missing, throw `CommandException("There is no folder <path>.", "files.not-found")`. If it is a file, the hint says "<path> is a file: `Open <path>`".
- **Up.** At a root, throw "Already at the top: <root>".
- **Back.** With an empty stack, throw "There is no earlier folder in this Console".
- **Output.** It writes only `Summary("Here is now <path>")`. No items, so it never becomes `Last`.
- **Bare `Navigate`** throws "Say where to go: `Navigate <folder>`, `Navigate Up`, `Navigate Back` or `Navigate Home`" (section 4, Q12).

`Files/FilesModule.cs` (`ModuleInfo("files", ...)`, registers `typeof(List)` and its pack) and `Files/List.cs`:

```csharp
[Command("List", Id = "files.list", Summary = "Lists a folder's contents.")]
[Example("List", "Lists Here.")]
[Example("List src", "Lists the src folder.")]
[Example("List IncludeHidden", "Lists Here, hidden files included.")]
public sealed class List : ICommand
{
    [Argument(0, Summary = "The folder; Here by default"), MustExist] public FolderPath? Folder { get; init; }
    [Option(Summary = "Include hidden files")] public bool IncludeHidden { get; init; }
    public ValueTask RunAsync(CommandContext ctx, CancellationToken ct);
}
```

- **Behaviour.** The folder is `Folder?.Value ?? ctx.Session.Here`. A missing folder or a file gives a `CommandException` as for `Navigate`. It streams `ListAsync` and writes each `FileEntry` as it arrives: no sort before the first item, for the 10k-entries bar of exit criterion 4. Then it writes `Summary("N folders, M files")`.
- **Sort.** The order is whatever enumeration gives. A sorted view is the table view's job (OP-01, S3).
- **`Tree` is not declared in S1.** It arrives with the tree view in S3, so no example promises it.
- **Spelling packs**, embedded and registered with `AddAliases`. Each holds rows only for ids that exist, because the Vocabulary refuses others (XT0108):
  - `Core/Packs/core.teaching.jsonc`: `cd {Folder}`, `cd ..`, `cd -`, `cd ~`, from the §4.5 shell rows;
  - `Files/Packs/files.teaching.jsonc`: `ls`, `dir`, `gci`;
  - the full AQ-80 pack and the synonyms pack (`Dir` → `List`, §9.6) are S9.

### 3.5 UI and App

- **`ConsoleView(ICommandLanguage language, ISession session)`** replaces the `ParseContext` constructor.
  - The Here chip shows `session.Here`. The view re-interprets on `HereChanged` and `CachesChanged`, posted to the UI thread.
  - **Enter.** With `Current.Enter == EnterAction.Run`, Enter calls `session.Start(Current.Top!, line, Invoker.User)` and appends a `BlockViewModel`. Otherwise it appends a `NoticeBlock`: today's `ConsoleBlock.From` text without `NotRunNote`, unnumbered, with no session block (§5.6: bind errors create none). Confirm says "Destructive commands arrive with their confirmation in a later build".
  - **Keystroke path.** It stays synchronous: `Interpret(text, session.CreateParseContext())`.
- **New `BlockViewModel.cs`** (UI, `INotifyPropertyChanged`) holds the header (`#n` plus the arrow or the input), Here, the state class for the rail, the summary and the duration.
  - `Items` is an `ObservableCollection<object>` filled from `ResultBuffer.ItemsAppended` through one coalesced `Dispatcher.UIThread.Post(..., Background)` per burst. The frame-synchronized drain and segments are S4.
  - It shows at most the first 200 items, then a "Show all N" line that does nothing yet (§6.3).
- **`ConsoleView.axaml`.** Add data templates:
  - `FileEntry`: a folder or file glyph, name, size and modified date in a `Grid`, with the columns of D-088;
  - `MessageItem`;
  - `ErrorItem`: the message, a muted hint, and suggestions as "Try: …" lines;
  - a fallback `TextBlock` with `ToText()`.
  - Rail classes per state. Add `Xt.Success` and `Xt.Warning` tokens to `Theme/XTerminalTheme.axaml`, because only Accent, Failure and NeedsInput exist today.
- **Placeholder text.** `ConsoleView.axaml`'s placeholder names `Status`, which S1 removes; change it to "Type a command, for example List or Navigate src".
- **Delete** `src/XTerminal.UI/Demo/` (`DemoCommands.cs`, `DemoConsole.cs`, `DemoHere.cs`) and `tests/XTerminal.UI.Tests/DemoConsoleTests.cs`. Reduce `ConsoleBlock.cs` to `NoticeBlock`.
- **What happens to the demo's other commands.** `git.status` returns with the git wrapper in M2. `Show history` is S8. `Show commands` and `Help` are S12. The demo's `git status` and `history` spellings go with them.
- **`src/XTerminal.App/XTerminalApplication.cs`** builds the host:
  - `CommandHost.CreateBuilder().UseFileQueries(new PhysicalFileQueries()).UseHome(<user profile>).UseEnvironment(<process env for now; IEnvironmentSource is S5>).AddModule(new CoreModule(), Provenance.Core).AddModule(new FilesModule())`;
  - one session named after Home's folder, with Here = Home (AQ-55, first run; restore is S13).
- **`bench/XTerminal.Latency/KeystrokeLatency.cs`** uses `FixtureHost` instead of `DemoConsole`, typing the S1 examples.

### 3.6 Tests

`tests/XTerminal.Core.Tests/Engine/` (Linux and Windows, in-memory files and test commands):

| Test | Checks |
| --- | --- |
| `Descriptor_reads_traits_examples_and_provenance` | Traits, the example list, provenance from `AddModule` |
| `Bind_keeps_quoting_from_the_candidate` | With a fixture folder `My Docs`, `Navigate "My Docs"` binds to `C:\src\app\My Docs` through the candidate's binding |
| `Bind_resolves_relative_path_against_frozen_here` | `Navigate src` at `C:\src\app` gives the bound `Target` `C:\src\app\src`; the unbound form keeps `src`; `Here` is frozen |
| `Bind_resolves_home_tilde_and_env` | `Navigate ~\x`, `Navigate %ROOT%\x` (D-078 item 8, D-079 item 2) |
| `Bind_reports_last_as_not_yet_supported` | Diagnostic, no command |
| `Runner_readonly_user_succeeds` | State sequence Pending → Running → Succeeded; `Duration` is set |
| `Runner_command_exception_fails_with_error_item` | Code, hint, suggestions kept |
| `Runner_unexpected_exception_is_internal_error` | Failed; the message names the id |
| `Runner_cancel_keeps_partial_items` | Cancelled; items written before the stop remain |
| `Runner_error_items_then_finish_is_warnings` | Warnings |
| `Policy_matrix` (theory) | Each invoker × safety × UserOnly → verdict, including LiveView + Modifies → Deny, Ai → Deny, user Destructive → Confirm → block Denied in S1 |
| `Session_state_commands_run_in_submission_order` | Two `Navigate`s started back-to-back apply in order; the second block's `Here` is the Here at its bind (§5.3) |
| `Back_stack` | `Navigate a`, `Navigate b`, `Back` gives a; `Back` gives the start; `Back` fails |
| `Last_is_newest_completed_block_with_items` | A `List` becomes `Last`; a following `Navigate` doesn't; `#n` resolves |
| `ResultBuffer_concurrent_appends_are_ordered_and_contiguous` | Parallel writers; event ranges cover 0..N-1 with no gap |
| `Undo_entry_created_only_when_recorded_and_sealed_at_end` | A fake Modifies command records an action; the entry is unsealed while running and sealed after Succeeded and after Cancelled; Preview mode records nothing |
| `Two_modules_in_one_assembly_register_once` | `CoreModule` and `FilesModule` each register only their own types; provenance Core vs BuiltIn |
| `Navigate_up_runs_after_ready_and_chooses_when_cold` | Before `Ready` with a blocking fake: `Navigate Up` gives Chooser (collision); after `Ready`: Run |
| `HereCache_never_blocks` | With a fake whose `ListAsync` blocks, `Probe` returns Unknown at once; after release, Yes/No and `CachesChanged` is raised |
| `HereCache_rewarms_on_here_change` | |
| `PhysicalFileQueries_*` | Windows only (`Assert.SkipUnless`): temp folder listing, the hidden attribute, `ParentOf` at the root, no traversal into a junction |

`tests/XTerminal.Modules.Tests/`:

| Test | Checks |
| --- | --- |
| `RegistryValidationTests` (theory over every command of the real modules) | XT0101: the word is in the 58-word list of §9.6, kept as a fixture array. XT0104: option names are whole PascalCase words, none starting with `No`, no single letters. XT0105: safety declared, and a non-ReadOnly command has a preview path (vacuous in S1). XT0106: a summary on the command and on every parameter. XT0107: at least one `[Example]`, and every example interprets against the fixture Here with `Enter == Run` and `Top.Form.Id == command.Id`. Round trip: `Interpret(ToCanonicalText(form)).Top.Form` equals the form (exit criterion 3). XT0109 does nothing yet, since there are no user-only commands. |
| `Navigate_*` | Relative, absolute, `..` form, `Up`, `Up` at the root fails, `Back`, `Back` empty fails, `Home`, a missing target fails with code `files.not-found`, a file target fails with the `Open` hint, the summary text, no items |
| `List_*` | Here by default, a folder argument, hidden entries filtered unless `IncludeHidden`, the summary counts, a missing folder fails, cancellation mid-stream keeps partial items, and with 10k entries the first item is written before enumeration ends (a fake that yields slowly) |

`tests/XTerminal.UI.Tests/ConsoleViewTests.cs`, rewritten on `FixtureHost`, keeps today's strip tests and adds:
- Enter on `List` gives block `#1`, which reaches Succeeded with `FileEntry` rows;
- Enter on `Navigate src` updates the Here chip, and the strip for `List` now reads `C:\src\app\src`;
- Enter on a chooser line adds a notice and no session block (`session.Blocks` is empty);
- with 300 items, 200 rows show plus "Show all 300";
- an empty line adds nothing;
- the window title test stays.

`tests/XTerminal.Architecture.Tests/DependencyRuleTests.cs` gets the new rules of 3.1.

All of `dotnet build`, `dotnet test` and `dotnet format --verify-no-changes` pass on Linux. `CHANGELOG.md` gets an entry.

### 3.7 Out of scope for S1

- **Effects.** No effect methods (copy, move, delete, write), no Recycle Bin, no journal persistence, no `Undo` command, no `Preview` execution or plan view (S2).
- **Prompts.** No prompts or confirmations: Confirm and Approve are Denied.
- **Policy rows** for the AI, RPC and MCP (M3/M5).
- **Data.** No data folder, settings or `--data`.
- **Language UI.** No history or Up/Down, completion, highlighting, chooser UI, or Here chip clicks.
- **Binding.** `Last`, `Selection`, `Clipboard`, `Desktop` and `Downloads` do not bind.
- **Files.** No `List Tree`, sorting or table view.
- **Caches and panels.** No git, program or package caches. No change feed or panels.
- **Blocks.** No block virtualization, segments, follow mode or Ctrl+F. No Stop UI and no Ctrl+C handling (S4).
- **Bind from a stored form** (S8, Q19).
- **Runtime.** No status stream, pulse, `Platform.Windows`, process host, pack loader beyond embedded module packs, or `IValueType` `BindContext`.
- **Commands.** No `Help`, `Show commands`, `Show history` or `Status`.

## 4. Open design questions that block slices

None of these is settled here. "Provisional" means S1 needs a working default that should be recorded as a technical-default entry like D-078 or D-083, which the owner may revisit.

| # | Question | Where the docs leave it open | Blocks |
| --- | --- | --- | --- |
| Q1 | Where do domain item records live? `FileEntry` is a module type (§1.2 "modules add domain kinds"), but `IEffects` in Extensibility returns and takes it (§3.5), and §3.2's `ctx.Files.EnumerateAsync` yields it. Is it in Extensibility, or does `IEffects` use paths? | §1.2, §3.2, §3.5, §2.2 | S1 (provisional: Extensibility), S2 |
| Q2 | The `IValueType` shape. The code is static-abstract `IValueType<TSelf>` with `Parse(ValueToken)` (M0, D-078 item 11). §3.3 sketches an instance interface with `BindResult<T> Parse(ValueToken, BindContext)`, `CompleteAsync`, `TryConvertFrom` and `Schema`, and §9.2 has `AddValueType<T>(IValueType<T>)`. D-078 promises `BindContext` "in M1" without saying which shape. | §3.3, §9.2, D-078 item 11 | S8 (`Last`/`Selection` conversion), S9 (completion), and module value types (`Branch` in M2) |
| Q3 | What a command receives: the value as written (`src`) or resolved (`C:\src\app\src`)? §4.10 defines the bound form with absolute paths, and §3.3 says special words are resolved at bind, but neither says which one the command's properties hold. | §3.3, §4.2 step 5, §4.10 | S1 (provisional: resolved; the unbound form keeps the written text) |
| Q4 | What `Run` with no argument, `Run <project path>` and `Run project x` do in M1. The roadmap's M1 Programs row lists `Run project`, but the project reading dispatches through providers, and the .NET provider is M2. | roadmap M1 Programs row vs M2 (".NET wrapper ... `Run` (Here's project)"), §3.1, §4.2 | S4 |
| Q5 | How profile `args` match (`npm init` but not `npm init -y`; `docker run -it`, split flags, options first), and how winget's source-agreement prompt is reached. | D-083 item 5, §7.4 | S5 |
| Q6 | Whether the UTF-8/OEM choice is per line or per stream, the stdin encoding default, and the result of the code-page-65001 check. | D-083 item 2, §7.3 | S4 |
| Q7 | Whether a window opened by `start` closes when its program is killed. This is an M1 check, and its answer may change the Stop docs. | D-083 item 3, §7.3 Job | S4 |
| Q8 | How xTerminal knows a git operation needs a sign-in, so it can route to the separate window until S-03 passes. Only `GIT_TERMINAL_PROMPT=0`'s fast failure is evidenced. | §7.5 "Git sign-in until S-03 passes" | S5 |
| Q9 | The keystroke median during the 50 MB/s flood (16.76-17.06 ms vs < 16 ms) has no fallback in §6.3 or §10.6. If the frame-loop fix fails, the owner decides. | triage miss 6, D-083 consequences | S4 (exit criterion 4) |
| Q10 | The Editor's text engine. AvaloniaEdit is unverified on Avalonia 12 and its licence check isn't done (D-083 item 9). D-085 requires an engine that can grow into the C# editor app. If AvaloniaEdit fails, the choice is open. | §4.9, §7.7, D-083 item 9, D-085 | S7 (gates `Run git commit` on the checklist), S9 |
| Q11 | Whether `Show notifications` survives as a command (a filter of Activity) after D-087 merged the panels. §2.2 still lists it in Extensibility's read-only views and in Modules' core commands, and §9.6 still lists the `notifications` kind among `Show`'s 29. | §2.2, §2.3 rule 1, §9.6, D-087 item 4 | S6, S11 |
| Q12 | What bare `Navigate` does. Neither §4.4 nor §9.6 nor the golden file covers it. | §4.4, §9.6 | S1 (provisional: a `CommandException` naming the four forms) |
| Q13 | Whether `Copy #n As Markdown` is kept. D-087 item 2 says "Copy and drag keep their text, JSON and CSV formats", while the roadmap's M1 Blocks row, §6.1 (`IItemTransfer`, Markdown) and AQ-17/AQ-45 keep Markdown. `As Command` is not OP-17 (`As ToolCommand`, cut) and stands. | D-087 item 2, roadmap M1, §6.1 | S8 |
| Q14 | Where the real file-system adapter lives. §2.2 puts `CopyFile2`, the Recycle Bin and known folders in Platform.Windows but says nothing of enumeration or stat. A BCL `System.IO` adapter in Core fits rule 2, but Core's lexical `WindowsPath` makes it testable only on Windows. | §2.2, §2.5 | S1 (provisional: Core, Windows-only tests) |
| Q15 | `List Tree`: the depth and size bounds of a tree listing. §6.2 says "lazy expansion" and "streaming trees", but `List` declares only `Tree` and `IncludeHidden` (§9.6), and nothing says how deep a command enumerates. | §6.2 Tree, §9.6 `List` | S3 |
| Q16 | The open LANG edge cases. Mixed quoted and unquoted special characters in one token are read as a whole (item 12). The `~` separator is stored as `\` against D-079's "kept as typed" (item 8). The triage asks for one decision entry. | language.md:73, triage §3 Language | S9 |
| Q17 | Where shared test fakes live for M1. D-076 names one test project per assembly. OP-14's public `XTerminal.Extensibility.Testing` package is placed in M5. | D-076, OP-14 | S1 (provisional: source-linked files, as `LanguageTestHost.cs` is today) |
| Q18 | Module registration granularity. §9.2's `IModuleBuilder.AddCommands(Assembly)` scans a whole assembly, while §2.1 and §2.2 put several namespace-level modules, each with its own `IModule`, in one assembly (`XTerminal.Modules`). | §2.1, §2.2, §9.2 | S1 (provisional: an explicit-types overload) |
| Q19 | How a stored form's values are parsed back. §3.3 says `Format` must round-trip through `Parse`, but `Parse` takes a `ValueToken(Text, Quoted)`, and a form keeps only the text. `SearchText` accepts only quoted tokens; `PathPattern`, `Number`, `BlockRef` and `EnvAssignment` accept only unquoted ones. Which `Quoted` flag applies when history recall, keybindings, `Run #n` or the journal rebuild values (§4.10)? | §3.3 Culture and `Format`, §4.10 | S8 (and S2's journal descriptions) |

