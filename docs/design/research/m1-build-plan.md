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

## 5. Slice 2 in detail: file changes, preview and undo

**Goal.** The owner's second daily task works: copy, move, rename and delete files and folders, see what a change would do first, and undo it, also after a restart. Every write goes through `ctx.Effects`, so `Preview` is exact and undo is journaled. Destructive runs stop at an inline confirmation that shows the plan. A minimal chooser makes collisions and ties pickable.

**Implements.**
- §1.4 M3 (policy Confirm for the user), M5 (effects service, Run and Preview modes), M8 (`ConfirmAsync` only).
- §2.2 and §2.5: `XTerminal.Platform.Windows` with `IRecycleBin` and `IFileErrorExplainer`.
- §3.4 (the safety classifier), §3.5 (Exact and Described previews, the digest), §3.6 (journaled inverses, no silent permanent deletes, the `$I` check), §3.8 (user Destructive → inline confirm), §3.9 (`ctx.Progress`, `ctx.User.ConfirmAsync`, the file-error explainer, per-item errors).
- §5.2 (AwaitingApproval, NeedsInput, Previewed), §5.4 (a persistent app-wide journal, `Undo`, `Undo #n`, `Show history Undoable`, AQ-83), §6.1 (inline prompt and its focus rules, minimal), §6.2 (Plan and Progress views, minimal), §10.2 (data folder, durability rules for the journal).
- OP-07 (checkpoints) and OP-14 (`--data` only).
- Decisions: D-012, D-050, D-061, D-070, D-072, D-073 (words), D-083 item 11, D-089. Rule 4 of AGENTS.md.

**Defaults.** Where the docs leave a choice open, S2 takes the simplest option that fits the architecture. Each is Provisional (technical default) and listed in 5.11; the body states them without repeating the mark. Points that touch Accepted text are owner questions (5.10).

**Two parts.** S2 is built by two agents in order. **S2a** is headless: Extensibility, Core, Modules, a `FakeRecycleBin` and an in-memory file system, and their tests. It passes every gate alone, on Linux, with no Windows project. **S2b** adds `XTerminal.Platform.Windows` and its tests, the UI (prompt, plan, progress, the minimal chooser), App wiring with `--data`, and the TFM changes in App, Architecture.Tests, the bench and CI. Section 5.8 lists everything S2b takes from S2a. Between the two parts the desktop app has no way to answer a prompt; the orchestrator merges both before any release.

**Verified first (2026-12-15): a `net11.0-windows` test project builds on Linux and reports skipped.** This answers the "Verify first in S2" item of section 2. In a scratch copy of `master` at `e6ebe19`, with SDK 11.0.100 on linux-x64 and `CI=true`, I added `src/XTerminal.Platform.Windows` (`net11.0-windows`, `EnableWindowsTargeting`, one `LibraryImport` and one registry read) and `tests/XTerminal.Platform.Windows.Tests` (`net11.0-windows`, xUnit v3, two facts starting with `Assert.SkipUnless(OperatingSystem.IsWindows(), ...)`). App and Architecture.Tests moved to `net11.0-windows`, and App referenced Platform.Windows. Results:

| Step (the `ci.yml` sequence) | Result |
| --- | --- |
| `dotnet restore xTerminal.slnx` | OK |
| `dotnet build xTerminal.slnx --no-restore -c Release` | 0 warnings, 0 errors |
| `dotnet test xTerminal.slnx --no-build -c Release` | exit 0. Platform.Windows.Tests: "Skipped! Failed 0, Passed 0, Skipped 2, Total 2". Architecture.Tests (now `net11.0-windows`, loading `xTerminal.dll`): 12 passed. Core 637 passed and 4 skipped, Modules 48, UI 31, unchanged. |
| `dotnet format xTerminal.slnx --verify-no-changes --no-restore` | exit 0 |
| `build/publish.sh` (win-x64, self-contained, ReadyToRun) | `xTerminal.exe` and `XTerminal.Platform.Windows.dll` published from Linux |

- The fallback `<IsTestProject>false</IsTestProject>` is not needed.
- `SupportedOSPlatformVersion` must not be set on a plain `net11.0-windows` project: it fails with NETSDK1135 ("cannot be higher than TargetPlatformVersion 7.0"). A versioned TFM (`net11.0-windows10.0.22000.0`) would allow it; S2 doesn't need one.
- `LibraryImport` needs `AllowUnsafeBlocks` on the project, as the spike's project has.
- Not verified here: the run on `windows-latest` (the tests must pass there, not skip), and the real port of the P/Invoke code.

### 5.1 Projects and solution

**S2a** changes no project list.
- `tests/XTerminal.Core.Tests/Fakes/InMemoryFileQueries.cs` becomes `Fakes/InMemoryFileSystem.cs`: the same lexical Windows rules, now with file contents (`byte[]`), volumes by root, and `IFileOperations` (5.3). Update its three source links (Modules.Tests, UI.Tests, `bench/XTerminal.Latency`).
- New `tests/XTerminal.Core.Tests/Fakes/FakeRecycleBin.cs` over `InMemoryFileSystem`, linked the same way into Modules.Tests, UI.Tests and the bench (D-089 item 5).
- `CHANGELOG.md`: one entry for S2a.

**S2b:**
- **New `src/XTerminal.Platform.Windows/XTerminal.Platform.Windows.csproj`**: `net11.0-windows`, `EnableWindowsTargeting`, `AllowUnsafeBlocks`, no `SupportedOSPlatformVersion`. It references `XTerminal.Core` only (§2.3: Platform.Windows → Core). `InternalsVisibleTo XTerminal.Platform.Windows.Tests`. Add it to `xTerminal.slnx` under `/src/`.
- **New `tests/XTerminal.Platform.Windows.Tests/`**: `net11.0-windows`, `EnableWindowsTargeting`, references Platform.Windows and Core. Every test starts with `Assert.SkipUnless(OperatingSystem.IsWindows(), "...")`. Add it to the slnx under `/tests/`.
- **`src/XTerminal.App/XTerminal.App.csproj`**: `net11.0-windows` with `EnableWindowsTargeting`, and a `ProjectReference` to Platform.Windows.
- **`tests/XTerminal.Architecture.Tests/`**: `net11.0-windows` with `EnableWindowsTargeting`, and a `ProjectReference` to Platform.Windows (the rules in 5.7).
- **`bench/XTerminal.Latency/StartupLatency.cs:55`** hard-codes `bin/Release/net11.0`; it becomes `net11.0-windows`.
- **CI.** `ci.yml`, `release.yml` and `bench.yml` name no TFM, and the publish scripts publish App by project path, so they need no change (checked above). The first S2b push must show Platform.Windows.Tests *passing* on `windows-latest`.
- `CHANGELOG.md`: one entry for S2b.

### 5.2 Public API: `XTerminal.Extensibility` (S2a)

All preview (D-032, AQ-34), with XML docs (CS1591 is enforced here).

```csharp
// Effects.cs (fill in) — §3.5, §3.6. Paths are absolute Windows paths (D-089 item 2): commands hold resolved values.
public enum DeleteMode { RecycleBin, Permanent }
public enum DeleteOutcome { Recycled, DeletedPermanently }        // DeletedPermanently: can't be undone (D-083 item 11)
public interface IEffects
{
    RunMode Mode { get; }
    // Each method does the change and journals its inverse in Run mode. In Preview mode it changes nothing, writes a
    // PlannedChange to ctx.Out and returns what would exist. A failure throws CommandException (code, hint) from the
    // file-error explainer, so a command can write an ErrorItem per item and go on (§3.9).
    ValueTask<FileEntry> CreateFolderAsync(string folder, CancellationToken ct);              // one folder; the parent exists
    ValueTask<FileEntry> CopyFileAsync(string source, string destination, bool overwrite, CancellationToken ct); // destination: the new file's path
    ValueTask<FileEntry> MoveAsync(string source, string destination, CancellationToken ct);  // file or folder; rename = same parent
    ValueTask<DeleteOutcome> DeleteAsync(string target, DeleteMode mode, CancellationToken ct); // file or folder, as one item
    ValueTask RecordUndoAsync(IUndoAction action, CancellationToken ct);                      // custom steps; ignored in Preview
}

// ParameterAttributes.cs (add) — §3.4 classifier input, declarative so plugins can use it too
/// Marks a path parameter whose files and folders the command deletes to the Recycle Bin. The safety classifier raises
/// the command to Destructive when one of them can't be recycled (§3.6).
[AttributeUsage(AttributeTargets.Property)] public sealed class RecyclesAttribute : Attribute;

// Results.cs (change) — the size enters the digest (§3.5)
public sealed record PlannedChange(PlannedChangeKind Kind, string Target, string? Detail = null, long? Size = null) : IResultItem;

// Progress.cs (new) — §3.9
public interface IProgressReporter { IProgressLane Begin(string label, long? total = null); }  // one lane per call
public interface IProgressLane : IDisposable { void Report(long done, string? detail = null); } // Dispose ends the lane

// Interaction.cs (new) — §3.9, M8 minimal: confirm only; Ask, Choose and EditText are S7
public sealed record ConfirmRequest(string Question, string ConfirmLabel, string CancelLabel = "Cancel",
                                    Safety Safety = Safety.Modifies);  // Destructive: never a bare Enter (§6.1)
public interface IUserInteraction
{
    // The block goes to NeedsInput until the user answers. False when the user says no: the block is then cancelled,
    // so the command's next ct check ends it Cancelled. Throws InvalidOperationException in Preview mode.
    ValueTask<bool> ConfirmAsync(ConfirmRequest request, CancellationToken ct);
}

// Undo.cs (new) — §5.4, OP-07. The hook the Core module needs (§2.3 rule 1): set only for Provenance.Core commands.
public enum UndoEntryKind { Command, Checkpoint }
public enum UndoEntryState { Running, Open, Undone }               // Running: its block hasn't finished (not sealed)
public sealed record UndoEntryInfo(long Id, UndoEntryKind Kind, string ConsoleName, int BlockNumber, bool ThisRun,
    string Text, DateTimeOffset Time, IReadOnlyList<string> Steps, UndoEntryState State, bool Interrupted) : IResultItem;
    // Text: the command in the user's words, or the checkpoint's name. Key "undo:{Id}".
public sealed record UndoStepCheck(long EntryId, string Description, bool CanUndo, string? Reason, PlannedChange Change);
public sealed record UndoPlan(IReadOnlyList<UndoEntryInfo> Entries, IReadOnlyList<UndoStepCheck> Steps); // newest step first
public sealed record UndoStepResult(UndoStepCheck Step, bool Done, string? Problem);
public interface IUndoService                                       // bound to the calling block's Console
{
    ValueTask<IReadOnlyList<UndoEntryInfo>> ListAsync(CancellationToken ct);            // every Console and run, oldest first
    ValueTask<UndoEntryInfo?> LatestAsync(CancellationToken ct);                        // this Console's newest Open command entry, any run
    ValueTask<UndoEntryInfo?> ForBlockAsync(int blockNumber, CancellationToken ct);     // this Console, this run
    ValueTask<UndoEntryInfo?> CheckpointAsync(string? name, CancellationToken ct);      // newest checkpoint with that name (any Console), or the newest
    ValueTask<IReadOnlyList<UndoEntryInfo>> SinceAsync(UndoEntryInfo checkpoint, CancellationToken ct); // entries after it, newest first
    ValueTask<UndoPlan> PlanAsync(IReadOnlyList<UndoEntryInfo> entries, CancellationToken ct);         // CanUndoAsync on every step
    ValueTask<IReadOnlyList<UndoStepResult>> UndoAsync(UndoPlan plan, CancellationToken ct);           // Run mode only; marks the entries Undone
    ValueTask<UndoEntryInfo> CreateCheckpointAsync(string name, CancellationToken ct);                  // Run mode only
}

// CommandContext.cs (add)
public required IProgressReporter Progress { get; init; }
public required IUserInteraction User { get; init; }
public IUndoService? Undo { get; init; }                            // null unless the command's provenance is Core
```

- `IUndoAction` keeps S1's `UndoAsync(CancellationToken)`. §3.6's `UndoContext` arrives with persistent custom steps (5.3 Journal).
- `IFileQueries` is unchanged. Commands read the disk only through it, so Preview reads real state (§3.5).

### 5.3 Core: `XTerminal.Core` (S2a)

**Language** (`Language/`):
- **`Preview` binds.** `CommandBinding.Bind` stops refusing `Preview`. `BoundCommand` gains `bool Preview`; `Session.Start` runs it with `RunMode.Preview`.
- **`CommandForm.FromJson(string)`**, the inverse of `ToJson`, for journal lines. Values are plain strings, lists and booleans; nothing is parsed back into value types, so Q19 doesn't block S2.
- **The Undo target in the strip (AQ-83).** `HereSnapshot` gains `IUndoCache Undo { get; init; }` (default: empty), a synchronous view of the journal for this Console: `UndoTargetInfo? Latest` and `UndoTargetInfo? ForBlock(int n)`, with `record UndoTargetInfo(int BlockNumber, bool ThisRun, string Text, int Steps, bool IsNewestBlock)`. `CommandLanguage.UndoAction = "core.undo"` joins `FolderAction` and `FileAction`. For a `core.undo` reading the strip line adds the target and what it reverses (`▸ Undo · #12 Copy src ToHere (3 steps) · Modifies · Preview`). When the target isn't the Console's newest block, a second line says "#12 isn't the newest block: Enter asks first. Newer blocks stay as they are: #13, #14". With nothing to undo it says "Nothing to undo in this Console". Enter stays `Run`.
- **A lexical note for deletes.** For a parameter marked `[Recycles]`, a UNC path or a path of 260 characters or more adds a strip line "May be permanent: \\server\share has no Recycle Bin". Enter stays `Run`; the runner decides (below). Golden `delete-unknown-existence-single-reading` keeps `Enter == Run`.
- `Desktop` and `Downloads` stay `NotYetSupported` (5.9).

**Runner pipeline** (`Engine/CommandRunner.cs`), replacing S1's:
1. Create the block (Pending). The policy and everything after it now run on the block's task, so `Start` never waits.
2. **Classify.** When the declared safety is `Modifies` and a `[Recycles]` parameter is bound, `ISafetyClassifier.ClassifyAsync` may raise the command to Destructive with reasons. `IBlock.EffectiveSafety` and `IBlock.SafetyReasons` show the result.
3. **Policy** (`SafetyPolicy`, the S1 table): user Destructive or Elevated → `Confirm`; non-user rows are unchanged (denied until M3/M5).
4. **`Preview` option:** a Preview pass writes the plan to `IBlock.Plan`, and the block ends **Previewed**. A preview changes nothing, so it never confirms; Deny still applies.
5. **Confirm:** a Preview pass fills `IBlock.Plan` and its digest. The block goes to **AwaitingApproval** with a `BlockPrompt` ("Delete 2 items permanently? They can't be undone." / "Delete permanently"). No, or Stop → **Denied**, with the summary "Not run: you said no". Yes → a second Preview pass into a scratch buffer. A different digest replaces `Plan` and asks again; the same digest runs (§3.5, checked once).
6. **Run** as in S1: Running, items, the §5.6 outcomes, the seal. The effects service may delete permanently only when step 5 confirmed a Destructive effective safety.
7. `ConfirmAsync` during the run: NeedsInput while the prompt is open, then Running again.

**Digest.** SHA-256 over the sorted lines `kind|target|detail|size` of the `PlannedChange` items in a plan; nothing else enters it (§3.5: no order, temporary names or timestamps). A Described preview (`Undo`) writes `PlannedChange` items too.

**Block additions** (`IBlock`, UI-free):

```csharp
ResultBuffer Plan { get; }                        // what the Preview pass planned; the content of a Previewed block
Safety EffectiveSafety { get; }  IReadOnlyList<string> SafetyReasons { get; }   // after classification
BlockPrompt? Prompt { get; }  event EventHandler? PromptChanged;               // the open confirmation, or null
IReadOnlyList<ProgressLaneInfo> Progress { get; }  event EventHandler? ProgressChanged;
RunMode Mode { get; }

public sealed class BlockPrompt
{
    public PromptKind Kind { get; }               // Confirm (runner, before the run: AwaitingApproval) | Question (ConfirmAsync: NeedsInput)
    public string Question { get; }  public string ConfirmLabel { get; }  public string CancelLabel { get; }
    public Safety Safety { get; }                 // Destructive: the UI never accepts a bare Enter (§6.1)
    public bool Answer(bool confirm);             // false when already answered; thread-safe
}
public sealed record ProgressLaneInfo(string Label, long Done, long? Total, string? Detail, bool Ended);
```

The progress reporter only stores the latest value per lane and raises `ProgressChanged`; the UI coalesces to the frame (§3.9).

**Safety classifier** (`Engine/SafetyClassifier.cs`, `ISafetyClassifier`):
- `ValueTask<BoundCommand> ClassifyAsync(BoundCommand command, CancellationToken ct)` returns the command, or a copy with `EffectiveSafety = Destructive` and `SafetyReasons`. It may only raise (§3.4).
- For each `[Recycles]` path: `IFileQueries.GetAsync` for the size; a folder's size is summed by listing it (cancellable). Then `IRecycleBin.CanRecycleAsync(path, size)`. A "no" gives the reason "permanent: {reason}".
- A missing target is left for the command to report.

**Effects service** (`Engine/EffectsService.cs`, replacing S1's skeleton):
- Holds the mode, the journal entry, `IFileQueries`, `IFileOperations`, `IRecycleBin`, `IFileErrorExplainer`, the blob store, the block's writer and `PermanentAllowed`.
- **Run mode:** do the change, then append the inverse as a journal action line; a failure is passed through the explainer.
- **Preview mode:** check what a run would check (exists, would overwrite, `CanRecycle`), write a `PlannedChange`, and return the entry that would exist.

| Effect | Run | Preview row | Journaled inverse (type id) |
| --- | --- | --- | --- |
| `CreateFolderAsync` | Create the folder | `Create` | `files.created-folder` {path}: remove it if it is still empty |
| `CopyFileAsync` | `File.Copy` (BCL); with `overwrite`, save the old content first | `Create`, or `Modify` "replaces" with the old size; "can't be undone: over the size limit" above the blob cap | `files.created-file` {path, sha256 or size+time}: if unchanged, recycle it. `files.overwritten` {path, blob, sha256}: if the file still has the copied content, write the blob back |
| `MoveAsync` | `File.Move` / `Directory.Move`; across volumes, copy then delete the source once every copy succeeded | `Move` with the destination as detail | `files.moved` {from, to, size, time}: move back if `to` is unchanged and `from` is free |
| `DeleteAsync(RecycleBin)` | `CanRecycleAsync`; yes → `RecycleAsync` and the `$I` check (D-083 item 11); no → permanent only if `PermanentAllowed`, else `CommandException("…has no Recycle Bin, so it wasn't deleted", "files.no-recycle-bin", suggestions: ["Delete <path> Permanently"])` | `Delete` "to the Recycle Bin", or "permanently: {reason}" | `files.recycled` {originalPath, record}: restore it if `originalPath` is free; none when the outcome is `DeletedPermanently` |
| `DeleteAsync(Permanent)` | Delete the file, or the folder recursively (links are removed, never followed) | `Delete` "permanently" | none |

- **Copy preconditions:** SHA-256 for files up to 64 MB; size and last-write time above that and for cloud placeholders (§3.6, §7.8).
- **Undoing a copy recycles the copy.** If the copy can't be recycled, its step can't be undone, with the reason. A permanent delete is never hidden inside an undo.
- **Blobs** are written and flushed before the overwrite. Above 64 MB, or for a cloud placeholder, nothing is saved and the step is reported as irreversible (§3.6).
- An action line is written only after its effect succeeds. A cancelled block keeps its finished steps (§3.6).

**Seams in Core** (§2.5: Core is the only consumer in S2), with Core defaults:

```csharp
public interface IFileOperations                       // default PhysicalFileOperations (BCL, D-089 item 4)
{
    ValueTask CreateFolderAsync(string path, CancellationToken ct);
    ValueTask CopyFileAsync(string source, string destination, bool overwrite, CancellationToken ct);
    ValueTask MoveAsync(string source, string destination, CancellationToken ct);   // IOException 0x80070011 across volumes
    ValueTask DeleteFileAsync(string path, CancellationToken ct);
    ValueTask DeleteFolderAsync(string path, bool recursive, CancellationToken ct);
    ValueTask<Stream> OpenReadAsync(string path, CancellationToken ct);
    ValueTask WriteFileAsync(string path, Stream content, CancellationToken ct);
}

public sealed record RecycleCheck(bool CanRecycle, string? Reason);
public sealed record RecycleOutcome(DeleteOutcome Outcome, string? Record);       // Record: opaque, e.g. the $I path
public interface IRecycleBin                           // default NoRecycleBin: "no Recycle Bin xTerminal can use here"
{
    ValueTask<RecycleCheck> CanRecycleAsync(string path, long size, CancellationToken ct);
    ValueTask<RecycleOutcome> RecycleAsync(string path, CancellationToken ct);  // no UI, never a permanent fallback on purpose; then the $I check
    ValueTask<UndoCheck> CanRestoreAsync(string record, string originalPath, CancellationToken ct);
    ValueTask RestoreAsync(string record, string originalPath, CancellationToken ct);
}

public enum FileVerb { Read, Create, Copy, Move, Rename, Delete }
public interface IFileErrorExplainer                   // default BasicFileErrorExplainer (exception types and HResult numbers)
{ CommandException Explain(Exception error, string path, FileVerb verb); }
```

**Pure Recycle Bin rules in Core** (`Engine/RecycleBinRules.cs`), unit-tested on Linux:
- `RecyclePrediction.Decide(VolumeFacts facts, string fullPath, long size) → RecycleCheck`. It is the S-11 candidate: UNC, network, CD and RAM drives → no; removable → no; no bin (`SHQueryRecycleBin` failed) → no; `NukeOnDelete` → no; size over `MaxCapacity` → no; 260 characters or more → no; else yes.
- `record VolumeFacts(string? Root, DriveKind Kind, bool BinWorks, bool DeleteImmediately, long? MaxCapacityBytes)`.
- `RecycleBinRecord.Parse(ReadOnlySpan<byte>) → (string OriginalPath, long Size, DateTime DeletedUtc)?` reads `$I` versions 1 and 2, ported from `spikes/WinProcess/RecycleBin.cs`.

**Undo journal** (`Engine/UndoJournal.cs`, `Engine/JournalStore.cs`):
- **Entries.** Every entry carries `RunId` (a GUID per `CommandHost`), the Console's name and the block number. `Undo #n` means this run's block n. Bare `Undo` means this Console's newest Open entry, in this run or an earlier one.
- **File.** `data\undo\journal.jsonl`. The first line is `{"format":"xterminal.undo-journal","version":1}`. Then one event per line:

```jsonc
{"e":"begin","id":17,"run":"<guid>","console":"app","block":12,"time":"2026-12-15T10:02:03+01:00","form":{"id":"files.copy","args":{...},"options":{}}}
{"e":"action","id":17,"type":"files.created-file","description":"Delete the copy C:\\work\\a.txt","data":{"path":"C:\\work\\a.txt","sha256":"…"}}
{"e":"seal","id":17,"state":"Succeeded"}           // or Cancelled; "Interrupted" when sealed at load
{"e":"undone","id":17,"by":"<guid>:15","skipped":1}
{"e":"checkpoint","id":18,"run":"<guid>","console":"app","block":13,"time":"…","name":"before cleanup"}
```

- **Writing.** The store holds `journal.jsonl` open for appending, shared for reading only. That makes it the single-writer guard until S13's instance lock: a second instance runs with an in-memory journal and one notice block. Seal, undone and checkpoint lines are flushed to the disk (`Flush(true)`); action lines are flushed normally.
- **Reading** (at host start, on a background task; `UndoJournal.Ready` completes when it is done, and recording and `Undo` await it). Anything the user should know goes to `UndoJournal.Notice` (a string, or null):
  - Drop a torn final line and truncate the file to the last good line before appending (§10.2). Skip a bad line in the middle.
  - An unsealed entry from an earlier run gets a `seal` line with `Interrupted` (§10.9). S2 does this; S13 adds the crash sentinels.
  - A newer `version` → neither read nor written; this run uses an in-memory journal, with the notice "The undo journal was written by a newer xTerminal" (§10.2 downgrade rule).
  - A file that can't be read at all is moved to `data\quarantine\journal.jsonl.<time>`, and the journal starts empty, with a notice.
- **Retention** (§5.4): 200 command entries or 30 days. Compaction runs at load when either limit is passed: write the kept lines to a temporary file, then `File.Replace` with a `.bak` (§10.2). Blobs of dropped entries, and blobs no line names, are deleted.
- **Step types.** Only the step types in the table above persist. A step a module records with `RecordUndoAsync` lives in memory; after a restart it is listed with the reason "Recorded by {module}; can't be undone after xTerminal restarts".
- **`UndoEntry`** (the S1 public record) holds `IReadOnlyList<UndoStep>`, where `UndoStep(string Type, string Description, IUndoAction Action)`, plus `RunId`, `Kind`, `State` and `Interrupted`.

**Undo service** (`Engine/UndoService.cs`) implements `IUndoService` for one block.
- `PlanAsync` runs `CanUndoAsync` on every step, newest entry first and the last-recorded step first.
- `UndoAsync` runs the steps that pass and writes an `undone` line. An entry counts as Undone even when steps were skipped; the skipped steps are listed in the Undo block.
- An entry's `Text` is `ToCanonicalText(form)` in the user's words. When that fails, it is the id and the first argument.
- Entries in state Running (from blocks still running) are never planned; they are listed as skipped with "still running".

**Data folder and durability** (`DataFolder.cs`, `Durable.cs`):
- `public sealed class DataFolder(string root)` exposes `Root`, `UndoJournal` (`undo\journal.jsonl`), `UndoBlobs` (`undo\blobs\`) and `Quarantine` (`quarantine\`). Folders are created on the first write, so starting the app writes nothing; the installer smoke test stays as it is.
- `Durable.WriteAllTextAsync(path, text, ct)`: write a temporary file, flush it, then `File.Replace` keeping a `.bak` (or `File.Move` when there is no original).
- `Durable.ReadJsonLinesAsync(path, ct) → (IReadOnlyList<string> Lines, bool TornTail, int BadLines)`.
- With no data folder (tests, `FixtureHost`, the bench), the journal is in memory and nothing touches the disk.

**Host** (`CommandHostBuilder`, added): `UseFileOperations(IFileOperations)`, `UseRecycleBin(IRecycleBin)`, `UseFileErrorExplainer(IFileErrorExplainer)`, `UseDataFolder(DataFolder)`, `UseSafetyClassifier(ISafetyClassifier)`. `CommandHost.Journal` stays.

**Who gets the undo service.** `CommandContext.Undo` is set only for commands whose descriptor has `Provenance.Core`. `User` and `Progress` are set for every command. `ConfirmAsync` from a `LiveView` invoker returns false without asking, and live views never prompt.

### 5.4 Platform.Windows: `XTerminal.Platform.Windows` (S2b)

Thin P/Invoke adapters only; every rule stays in Core (section 2).
- **`WindowsRecycleBin : IRecycleBin`**, ported from `spikes/WinProcess/RecycleBin.cs`.
  - It gathers `VolumeFacts` with `GetVolumePathNameW`, `GetDriveTypeW`, `SHQueryRecycleBinW`, `GetVolumeNameForVolumeMountPointW` and the `BitBucket\Volume\{guid}` registry values, then asks `RecyclePrediction.Decide`.
  - `RecycleAsync` calls `SHFileOperationW` with `FO_DELETE` and `FOF_ALLOWUNDO | FOF_NOCONFIRMATION | FOF_NOERRORUI | FOF_SILENT`. Then it looks in `<root>\$Recycle.Bin\<SID>\` for a `$I` record whose original path matches and that was deleted at or after the call started (`RecycleBinRecord.Parse`). No record → `DeletedPermanently` (D-083 item 11).
  - `RestoreAsync` moves `$R…` back to the original path and deletes `$I…`, the S-11 path (1-2 ms). The shell's "undelete" verb (378 ms, STA) is not used.
  - Use `LibraryImport` with source-generated marshalling.
- **`WindowsFileErrorExplainer : IFileErrorExplainer`**, wrapping the Core default:
  - a sharing violation (`0x80070020`, `0x80070021`) names the processes holding the file, from the Restart Manager (`RmStartSession`, `RmRegisterResources`, `RmGetList`);
  - plain explanations for reserved names (`CON`, `aux`), trailing dots and spaces, and too-long paths.
  - No suggestions yet: `Stop process` is S5 and `Run #n` is S8 (§3.9 adds them then).
- Known folders, `CopyFile2`, shell open and the rest of §2.5 wait for their slices.

### 5.5 Modules: `XTerminal.Modules` (S2a)

Every word is on the approved list (D-073) and every kind is in §9.6: `Create` (`folder`, `checkpoint`), `Undo` (plain, `checkpoint`), `Show` (`history`). The `files.*` ids are Accepted (§7.8, D-075). Parameter names follow the golden fixtures (`TestCommands.cs`), because forms store them. A prototype of these declarations was interpreted and bound against the S1 fixture; the results are noted below.

| Line | Id | Parameters (type) | Options | Safety, Reversible, Traits |
| --- | --- | --- | --- | --- |
| `Copy <targets> <destination>` | `files.copy` | `Targets` (`IReadOnlyList<FileOrFolder>`, `MustExist`), `Destination` (`FolderPath`, arg 1, role Goal: `To`, `ToHere`) | `Overwrite` | Modifies, WhenJournaled, LongRunning |
| `Move <targets> <destination>` | `files.move` | as `Copy` | none | Modifies, WhenJournaled, LongRunning |
| `Rename <target> <new name>` | `files.rename` | `Target` (`FileOrFolder`, `MustExist`), `NewName` (`Text`) | none | Modifies, WhenJournaled |
| `Delete <targets>` | `files.delete` | `Targets` (`IReadOnlyList<FileOrFolder>`, `MustExist`, `[Recycles]`) | `Permanently` (raises to Destructive) | Modifies, WhenJournaled |
| `Create folder <name>` | `files.create-folder` | `Name` (`FolderPath`) | none | Modifies, WhenJournaled |
| `Undo [#n]` | `core.undo` | `Target` (`BlockRef?`) | none | Modifies, Never |
| `Show history Undoable` | `core.show-history` | none | `Undoable` | ReadOnly |
| `Create checkpoint <name>` | `core.create-checkpoint` | `Name` (`Text`) | none | Modifies, Never |
| `Undo checkpoint [name]` | `core.undo-checkpoint` | `Name` (`Text?`) | none | Modifies, Never |

`Preview` is the reserved option of every command above except `Show history` (§3.5).

**Examples** (all in default words; checked against the fixture, see 5.7):

| Id | `[Example]` lines |
| --- | --- |
| `files.copy` | `Copy README.md docs`, `Copy src\App\Program.cs ToHere`, `Copy app.slnx docs Overwrite`, `Copy README.md docs Preview` |
| `files.move` | `Move README.md docs`, `Move docs To src` |
| `files.rename` | `Rename README.md Notes.md`, `Rename docs "User guide"` |
| `files.delete` | `Delete docs`, `Delete README.md app.slnx`, `Delete docs Permanently` (Enter is `Confirm`) |
| `files.create-folder` | `Create folder assets`, `Create folder docs\images` |
| `core.undo` | `Undo`, `Undo #1`, `Undo Preview` |
| `core.show-history` | `Show history Undoable` |
| `core.create-checkpoint` | `Create checkpoint "before cleanup"` |
| `core.undo-checkpoint` | `Undo checkpoint "before cleanup"`, `Undo checkpoint` |

Prototype results: every line above gives the expected id and binds, except two. `Undo #1` needs a block `#1` in the fixture Console (5.7). The `Preview` lines bind once S2a removes the `NotYetSupported` refusal. `Rename README.md docs\x.md` also binds (`Text` takes it), so the command refuses it.

**Behaviour.**
- **Destination (`Copy`, `Move`).**
  - An existing folder: each target goes inside it, under its own name.
  - Missing, with one target: the copy or the moved item takes that path as its name (`Copy a.txt b.txt`, §4.4).
  - Missing, with several targets: `CommandException("There is no folder <d>.", "files.not-found", suggestions: ["Create folder <d>"])`.
  - An existing file with one file target: `Copy` replaces it only with `Overwrite`; otherwise `files.already-exists` with the hint "Add Overwrite to replace it".
  - A folder into itself or one of its own folders: `files.into-itself`.
  - A target already in the destination (same path): `files.already-there`.
- **`Copy` of a folder** lists it with `ctx.Files.ListAsync(IncludeHidden: true)` and walks it with `CreateFolderAsync` and `CopyFileAsync`. Reparse points inside are not followed: each is skipped with a warning message (§7.8).
  - It lists everything first for the totals, then copies with one progress lane ("Copying", bytes).
  - An existing file inside the destination: a per-item `ErrorItem` unless `Overwrite`, and the copy goes on. The block ends Warnings (§3.9).
  - Items: one `FileEntry` per top-level copy. Summary: "Copied 214 files (38 MB) to C:\work\src; 3 skipped". In Preview: "Would copy 214 files (38 MB) to C:\work\src; 3 would be overwritten".
- **`Move`:** one `MoveAsync` per target (a folder moves as one item). Summary: "Moved 2 items to C:\src\app\docs".
- **`Rename`:** `NewName` must be a plain name: no `\`, `/` or `:`, otherwise `files.invalid-name` with the hint "To put it in another folder: `Move …`". It must not exist already (`files.already-exists`). A change of case only goes through a temporary name.
- **`Delete`:** one `DeleteAsync` per target, `Permanently ? Permanent : RecycleBin`. Outcome messages: "Moved to the Recycle Bin", and for `DeletedPermanently` a warning "Deleted permanently: can't be undone" (D-083 item 11). Summary: "Deleted 2 items (1 permanently)".
- **`Create folder`:** creates missing parent folders too, one `CreateFolderAsync` each, so undo removes them deepest first while they are empty. An existing folder gives `files.already-exists`; an existing file gives `files.not-a-folder`.
- **`Undo`:**
  1. Find the target: `Target` given → `ForBlockAsync(n)`, else `LatestAsync`. None → `undo.nothing` ("Nothing to undo in this Console", hint `Show history Undoable`). A block with no entry → `undo.not-undoable` ("#7 List changed nothing that can be undone"). An Undone entry → `undo.already-undone`.
  2. `PlanAsync`. Preview: write each step's `PlannedChange` and stop. Run: write the steps as `MessageItem`s ("Will restore C:\src\app\bin from the Recycle Bin").
  3. **AQ-83:** if the target isn't `ctx.Invocation.BlockNumber - 1` in this run, `ConfirmAsync("Undo #12 Copy src ToHere? It isn't the newest block; newer blocks stay as they are.", "Undo")`. No → the block is Cancelled.
  4. `UndoAsync`. Each skipped step becomes an `ErrorItem("Skipped: … ", "undo.precondition", hint: reason)`. Summary: "Undid #12 Copy src ToHere: 3 of 4 steps; 1 skipped". A skipped step gives Warnings.
- **`Show history Undoable`:** `ListAsync`, keep Open command entries, newest first, written as `UndoEntryInfo` items. Their `ToText` is `#12 Copy src ToHere · 3 steps · 10:02`, and entries of other runs or Consoles say so. Summary: "4 blocks can be undone"; `Undo #n` works for this run's blocks. Bare `Show history` throws `history.not-yet` ("The command history arrives in a later build. `Show history Undoable` lists what can be undone.") until S8.
- **`Create checkpoint`:** `CreateCheckpointAsync(name)`. Preview writes `PlannedChange(Create, "checkpoint before cleanup")`. Names may repeat; the newest one wins.
- **`Undo checkpoint`:**
  - `CheckpointAsync(name)`. None → `undo.no-checkpoint`, with the names of the existing checkpoints in the hint.
  - `SinceAsync` gives the entries after it, from every Console (the file system is global, §5.4), then `PlanAsync`.
  - With more than one entry, `ConfirmAsync` names them ("Undo 3 blocks since before cleanup: #12, #14, #15?").
  - Then `UndoAsync`, reported as for `Undo`. The checkpoint stays.
- **Error codes** (each gets a Docs page in S12, D-061): `files.already-exists`, `files.already-there`, `files.into-itself`, `files.invalid-name`, `files.no-recycle-bin`, `files.in-use`, `files.access-denied`, `files.read-only`, `files.path-too-long`, `files.reserved-name`, plus S1's `files.not-found` and `files.not-a-folder`; `undo.nothing`, `undo.not-undoable`, `undo.already-undone`, `undo.precondition`, `undo.no-checkpoint`; `history.not-yet`.
- **Spelling packs.** `Files/Packs/files.teaching.jsonc` gains the two rows of the fixture pack: `rm|del|rmdir|Remove-Item` → `files.delete` (never `Permanently`; the `-r`, `-f`, `/s`, `/q` flags are accepted with their notes, AQ-80b) and `mkdir|md` → `files.create-folder`. `cp`, `mv`, `history` and the synonyms pack are S9.
- **Registration.** `CoreModule` adds `typeof(Undo)`, `typeof(ShowHistory)`, `typeof(CreateCheckpoint)` and `typeof(UndoCheckpoint)`. `FilesModule` adds `Copy`, `Move`, `Rename`, `Delete` and `CreateFolder` (D-089 item 6).

### 5.6 UI and App (S2b)

- **Enter.** `EnterAction.Run` and `EnterAction.Confirm` both call `session.Start`; the runner holds a Destructive block at its confirmation. The S1 notice "Destructive commands arrive with their confirmation in a later build" goes.
- **Minimal chooser.** On `EnterAction.Chooser`, a list under the input shows `Interpretation.Choices` (each `Candidate.Text`, its safety, and `ChooserFooter`).
  - Up and Down move; Esc closes and keeps the line.
  - Enter on a runnable choice calls `session.Start(choice, line, Invoker.User)`; on a choice that isn't runnable, it puts `choice.Text` in the input.
  - Tab, badges, preview buttons and "Remember this choice" are S9.
- **Inline prompt** (`BlockViewModel.Prompt`, from `IBlock.Prompt`):
  - The question, a Confirm button labelled with `ConfirmLabel` and an access key it shows (for example Alt+D, "Delete permanently"), and a Cancel button (Esc).
  - Both ignore input for about 500 ms after they appear, and a Destructive confirm never accepts a bare Enter (§6.1, AQ-82).
  - A prompt from the block just started from the input takes focus. Others never take focus while the input has it; the block's rail shows that it is waiting. The tray chip and Ctrl+Shift+Enter arrive with S6 and S11.
- **Plan view.** The block shows `IBlock.Plan` for AwaitingApproval and Previewed blocks: one row per `PlannedChange` (kind glyph, target, detail, size), then the summary. A Previewed block has a **Run it** button that calls `host.Runner.Start(block.Command, session, new InvocationInfo(Invoker.Action, …, RunMode.Run))` (§6.2 "Run it"). Expandable diffs are S3.
- **Progress view.** A bar with label and counts per lane in the block header, from `ProgressChanged`, coalesced with one `Dispatcher.UIThread.Post(…, Background)` per burst. Taskbar progress is S11.
- **Data templates.** `PlannedChange`, `UndoEntryInfo` (block number, text, step count, time, "earlier session"), and `MessageItem` warnings with a warning glyph. Rail classes for AwaitingApproval (add an `Xt.Approval` violet token, §6.6), NeedsInput (the existing token) and Previewed (muted). Each new control gets automation names (§10.5).
- **App** (`Program.cs`, `XTerminalApplication.cs`):
  - `--data <path>` (OP-14) is parsed and added to `Usage`. A relative path is taken from the current folder; a path that is a file exits 2 with "--data needs a folder".
  - Without `--data`: the installed layout (the exe in a folder named `app`) uses `..\data` (D-040, as the installer creates it). Otherwise it is a development build: walk up from the exe to the folder holding `xTerminal.slnx` and use `artifacts\devdata` (OP-14). If no such folder is found, use `%LOCALAPPDATA%\xTerminal\devdata`.
  - The host adds `.UseDataFolder(new DataFolder(root))`, `.UseFileOperations(new PhysicalFileOperations())`, `.UseRecycleBin(new WindowsRecycleBin())` and `.UseFileErrorExplainer(new WindowsFileErrorExplainer())`.
  - A journal notice (read-only, quarantined, second instance) becomes the Console's first `NoticeBlock`.

### 5.7 Tests

**S2a: `tests/XTerminal.Core.Tests/Engine/`** (Linux and Windows; `InMemoryFileSystem`, `FakeRecycleBin`, test commands):

| Test | Checks |
| --- | --- |
| `Preview_writes_nothing` (theory over Copy, Move, Rename, Delete, Create folder test shapes) | The file system and the fake bin are byte-for-byte unchanged; `Plan` has the expected `PlannedChange` rows; the state is Previewed; no journal entry |
| `Preview_returns_planned_entries` | `CopyFileAsync` in Preview returns the `FileEntry` that would exist; "would overwrite" is detected |
| `Digest_ignores_order_and_counts_size` | Same changes in another order → same digest; a different size → a different digest |
| `Confirm_flow_yes_runs_no_denies` | A user Destructive block: Pending → AwaitingApproval with `Prompt` and `Plan` → `Answer(true)` → Running → Succeeded; `Answer(false)` → Denied, nothing changed; `Stop()` while waiting → Denied |
| `Confirm_rechecks_the_digest` | A file added between the preview and `Answer(true)` → a new plan and a new prompt; the second yes runs |
| `Classifier_raises_unrecyclable_delete` | A target on a "no bin" root, a UNC path and a 260-character path are each raised to Destructive with a reason; a recyclable target stays Modifies; `Permanently` is not re-checked |
| `Effects_never_delete_permanently_unconfirmed` | `DeleteAsync(RecycleBin)` on an unrecyclable target without `PermanentAllowed` → `files.no-recycle-bin`, nothing deleted |
| `Silent_permanent_delete_is_reported` | The fake bin "loses" the `$I` record → `DeletedPermanently`, a warning, no undo step (D-083 item 11) |
| `Undo_restores_each_effect` (theory) | Create folder, copy, overwrite (blob), move, rename and recycle are each reversed exactly |
| `Undo_preconditions_skip_with_reason` | A copy changed after the copy, a move target that's gone, a restore path that's taken → skipped with the reason; the other steps run; Warnings |
| `Cancelled_block_keeps_finished_steps` | A copy stopped halfway can be undone for the files it copied (§3.6) |
| `ConfirmAsync_needs_input_and_no_cancels` | NeedsInput while waiting; false → Cancelled; LiveView → false without a prompt; Preview → `InvalidOperationException` |
| `Progress_lanes_report_and_end` | Begin, Report and Dispose are seen through `ProgressChanged`; two lanes stay apart |
| `Undo_service_only_for_core_provenance` | `ctx.Undo` is null for BuiltIn and Plugin commands |
| `Policy_matrix` (updated theory) | User Destructive → Confirm → AwaitingApproval (no longer Denied); Preview runs aren't confirmed; non-user rows unchanged |
| `Journal_round_trip` | Entries, steps, seals, undone and checkpoint lines survive a new host on the same data folder (a temp folder, deleted after) |
| `Journal_torn_tail_is_dropped_and_truncated` | A half line at the end is ignored, then truncated before the next append |
| `Journal_interrupted_entries_are_sealed_at_load` | An unsealed entry of an earlier run → Interrupted, undoable through its preconditions |
| `Journal_newer_version_is_left_alone` | `version: 2` → the file isn't changed; the host has an in-memory journal and a notice |
| `Journal_unreadable_is_quarantined` | Moved to `quarantine\`; empty journal; notice |
| `Journal_retention_compacts_with_backup` | 250 entries → 200 after load; `.bak` written; orphan blobs deleted |
| `Journal_second_writer_gets_memory_journal` | Two hosts on one data folder: the second gets the notice and writes nothing |
| `Custom_steps_are_memory_only` | A `RecordUndoAsync` step can be undone in its run; after a new host it is listed with the restart reason |
| `No_data_folder_touches_no_disk` | A host without `UseDataFolder` writes no file |
| `RecyclePrediction_table` (theory) | The S-11 rules row by row: UNC, network, removable, CD, RAM, bin missing, `NukeOnDelete`, over capacity, ≥ 260 characters, a local fixed volume |
| `RecycleBinRecord_parses_v1_and_v2` | The spike self-test records, with a non-ASCII path |
| `Durable_write_keeps_a_backup` | Temp file + replace; `.bak` present; the original kept when the write fails |
| `Strip_names_the_undo_target` | `Undo` and `Undo #n` lines name the target; "isn't the newest block" names the newer blocks; "Nothing to undo"; Enter stays Run |
| `Strip_notes_unc_delete_without_changing_enter` | `Delete \\server\share\x` keeps `Enter == Run` and adds "May be permanent" |
| `CommandForm_json_round_trips` | `FromJson(ToJson(f))` equals `f` for strings, lists and booleans |

S1 tests that change: `BindTests` `"Change Preview"` binds with `Preview == true`; `RunnerTests.User_destructive_is_denied_until_confirmation_exists` becomes the confirm flow above; the "Provisional: a preview run ends Succeeded" assertion becomes Previewed.

**S2a: `tests/XTerminal.Modules.Tests/`:**

| Test | Checks |
| --- | --- |
| `RegistryValidationTests` (updated) | The registered ids are the nine of 5.5 plus Navigate and List. **XT0105:** each non-ReadOnly command's first example, run in Preview against the fixture, gives at least one `PlannedChange` and leaves the files unchanged. This replaces S1's `Assert.Fail`. **XT0107:** the fixture session first runs `List`, so `#1` exists. `Enter` must be `Run`, or `Confirm` when the candidate's safety is Destructive (`Delete docs Permanently`). XT0101, XT0104, XT0106 and XT0109 are unchanged. |
| `Copy_*` | Into a folder; to a new name; several targets into a missing folder fail; existing without `Overwrite` → per-item error and Warnings; `Overwrite` saves the old content; a folder tree; a link inside is skipped with a warning; into itself fails; the summaries in Run and Preview; cancellation mid-copy keeps finished steps |
| `Move_*` | Into a folder; to a new name; across volumes (two fake roots) as copy and delete; undo moves back |
| `Rename_*` | Plain name; a name with `\` fails with the Move hint; an existing name fails; a case-only rename |
| `Delete_*` | To the bin and back with `Undo`; several targets; `Permanently` confirms, then nothing can be undone; an unrecyclable target confirms and is reported permanent; `rm -rf docs` reaches `Delete docs` and never `Permanently` |
| `Create_folder_*` | With missing parents; existing fails; undo removes only empty folders |
| `Undo_*` | Bare Undo takes the newest Open entry; `Undo #n`; nothing to undo; not undoable; already undone; an older target asks first (AQ-83) and No cancels it; Preview lists the steps and changes nothing; an entry from an earlier run (new host, same data folder) |
| `Show_history_undoable_*` | Lists Open entries newest first, across runs; bare `Show history` fails with `history.not-yet` |
| `Checkpoint_*` | Create then change three things then `Undo checkpoint` reverses all three, newest first, after one confirm; by name; newest of a repeated name; no checkpoint fails; Preview |

`FixtureHost.Build` uses the `InMemoryFileSystem` for queries and operations, and a `FakeRecycleBin`, with no data folder.

**S2b: `tests/XTerminal.Platform.Windows.Tests/`** (each test: `Assert.SkipUnless(OperatingSystem.IsWindows(), …)`; each uses its own folder under `%TEMP%` and removes its bin items with a purge helper):

| Test | Checks |
| --- | --- |
| `Recycle_and_restore_file_and_folder` | Recycle, find the `$I` record, restore by move, same content hash. If `CanRecycle` says no on the runner's volume, the test is skipped with that reason, so a missing bin on `windows-latest` can't fail CI silently or pass falsely |
| `Prediction_matches_the_shell` | For a small file: predicted yes → recycled; outcome read from `$Recycle.Bin` |
| `Long_path_is_predicted_permanent` | The S-15 Files check: a path of 275 characters is predicted "no, path longer than MAX_PATH"; `Delete` of it through a real host is raised to Destructive and confirms; after yes it is gone, with no undo step |
| `Missing_I_record_is_reported_permanent` | The internal `$I` lookup, called for a path the bin doesn't hold, finds nothing, and `RecycleAsync`'s outcome mapping gives `DeletedPermanently` |
| `Sharing_violation_names_the_process` | A file held open with `FileShare.None` → `files.in-use`, and the hint names this test process |
| `Reserved_name_is_explained` | `CON` → `files.reserved-name` |

**S2b: `tests/XTerminal.UI.Tests/`** (headless, `FixtureHost`):
- Enter on `Delete docs Permanently`: the block shows the plan and the prompt; Enter alone doesn't confirm; the Confirm button runs it; Cancel gives Denied and keeps `docs`.
- Enter on `Copy README.md docs Preview`: a Previewed block with plan rows; **Run it** copies.
- `Delete docs`, then `Undo`: `docs` is back. `Undo #1` after a newer block asks first.
- A collision line (`Navigate Up` with a folder `Up`): the chooser opens; Down and Enter runs the second choice; Esc keeps the line.
- A slow fake copy shows a progress bar that ends.
- `Enter_on_any_line_adds_one_entry` keeps passing. `"Delete bin"` (no `bin` in the fixture) stays a notice.

**S2b: `tests/XTerminal.Architecture.Tests/DependencyRuleTests.cs`:**
- add `"XTerminal.Platform.Windows"` to `SrcAssemblies`;
- `Platform_windows_references_only_core_extensibility_and_the_runtime`: every reference is `XTerminal.Core`, `XTerminal.Extensibility`, or starts with `System` or `Microsoft.Win32`;
- `Only_app_references_platform_windows_among_the_src_projects`;
- `Only_platform_windows_declares_native_methods`: no method with `MethodAttributes.PinvokeImpl` in Extensibility, Core, Modules or UI (§2.2 "the only place with Win32 P/Invoke");
- the existing rules keep Core and Modules free of `XTerminal.Platform`.

Both parts end with `dotnet build xTerminal.slnx -c Release` (0 warnings), `dotnet test xTerminal.slnx -c Release` and `dotnet format xTerminal.slnx --verify-no-changes` passing on Linux. S2b's Windows tests must pass on `windows-latest`.

### 5.8 What S2b takes from S2a

S2a lands these, with the signatures above, and S2b changes none of them without updating 5.2-5.3:
- **Core seams:** `IRecycleBin`, `RecycleCheck`, `RecycleOutcome`, `IFileErrorExplainer`, `FileVerb`, `IFileOperations`, `PhysicalFileOperations`, `BasicFileErrorExplainer`.
- **Pure rules:** `RecyclePrediction.Decide`, `VolumeFacts`, `DriveKind`, `RecycleBinRecord.Parse`.
- **Host:** `DataFolder`, and the `CommandHostBuilder` calls `UseDataFolder`, `UseRecycleBin`, `UseFileErrorExplainer` and `UseFileOperations`.
- **The journal notice** that App shows: `CommandHost.Journal.Notice` (string or null) and `CommandHost.Journal.Ready` (a `Task`).
- **Prompt API:** `IBlock.Prompt`, `PromptChanged`, `BlockPrompt` (`Kind`, `Question`, `ConfirmLabel`, `CancelLabel`, `Safety`, `Answer`).
- **Plan and progress:** `IBlock.Plan`, `Mode`, `EffectiveSafety`, `SafetyReasons`, `Progress`, `ProgressChanged`, `ProgressLaneInfo`.
- **Chooser inputs:** `Interpretation.Choices`, `Candidate.Text`, `Candidate.Runnable`, `Candidate.Safety`, `ChooserFooter` (these exist from S1).
- **Item records** for the templates: `PlannedChange` (with `Size`) and `UndoEntryInfo`.
- **Test helpers:** `InMemoryFileSystem` and `FakeRecycleBin` (source-linked into UI.Tests), and `FixtureHost.Build` wiring them.

### 5.9 Out of scope for S2

- **Known folders.** `Desktop` and `Downloads` stay `NotYetSupported`. The S1 code points them to S2, but the S2 row doesn't list `IKnownFolders`; they move to S3 with `Open` and `Find`.
- **`CopyFile2`.** No copy progress inside one file: S2 uses `File.Copy` and reports progress after each file.
- **More prompts.** No `AskAsync`, `ChooseAsync` or `EditTextAsync` (S7). No status stream, `AttentionNeeded`, pulse, taskbar progress or Ctrl+Shift+Enter (S11). No tray chip or Activity (S6).
- **Item actions.** No per-item Undo actions in `Show history Undoable` (they arrive with item actions); the lines to type are shown instead. No footer "Undo" action on blocks.
- **The full chooser** (S9). No history (`Show history` without `Undoable`, `Delete history`: S8).
- **Persistent steps from modules** and §3.6's `UndoContext` (needed before M2's git undo). Out-of-process undo tokens (M5).
- **Other policy rows:** AI, RPC and MCP approval (M3, M5). The setting that confirms every `Modifies` (S10). Elevation (§3.7).
- **Instances and settings:** the instance lock and crash sentinels (S13), apart from sealing interrupted entries at load. No settings (`settings.json`, S10); the blob cap and retention are constants for now.
- **Overwrite for `Move`.** Expandable diffs in the plan view (S3).

### 5.10 Owner questions

These touch Accepted text, so S2 does not settle them. Each has a working default in 5.11 that the owner can overturn.

1. **Where the "no Recycle Bin" check happens.** §3.6 says the effects service asks `CanRecycle` "while binding and previewing", so that "the strip and preview say 'permanent: …'". Binding runs on the keystroke path, which never waits for I/O (§4.2), and the golden case `delete-unknown-existence-single-reading` expects `Enter == Run` for `Delete \\server\share\x`. S2 checks after Enter, in the runner, and the confirm card says "permanent: …". The strip only notes the lexical cases (UNC, long paths) and doesn't change Enter. Is that acceptable, or should a per-volume cache let the strip show every case later?
2. **AQ-83's confirm comes after Enter.** "Enter asks for an inline confirm" is done inside the new `Undo` block (NeedsInput) after it lists the steps. The block is numbered even when the user says no (it ends Cancelled). Acceptable?
3. **Ids.** `core.undo` and `core.show-history` are marked PROVISIONAL in `TestCommands.cs` ("the owner confirms them before any built-in ships"). `core.create-checkpoint` and `core.undo-checkpoint` are new. All four follow the Accepted `<module>.<word>[-<kind>]` shape. Ids never change once shipped (§3.1), so please confirm them before S2 merges.
4. **An overwrite that can't be saved.** Over the blob cap, or for a cloud placeholder, §3.6 marks the overwrite irreversible and §3.8 runs irreversible Modifies for the user. §3.4 defines Destructive as "irreversible loss". S2 follows §3.6 and §3.8: no confirm, and the preview says it can't be undone. Should it raise to Destructive instead?
5. **The journal hook.** The Core module's `Undo`, `Show history Undoable` and the checkpoint commands reach the journal through a new public `IUndoService` that only Core-provenance commands receive (§2.3 rule 1: "the hook becomes public API or the feature moves into Core"). Is a provenance-gated public hook acceptable, or should these commands move into Core?

### 5.11 Provisional defaults for a decision entry

Each item is marked Provisional (technical default) and follows the architecture's direction. The orchestrator can record them as one decision entry, as D-089 did for S1.

1. **Effects take paths.** `IEffects` methods take absolute path strings and return `FileEntry` (follows D-089 items 1-2; §3.5 sketched value types).
2. **Where a preview goes.** Preview-mode output goes to `IBlock.Plan`, not `Items`. A Previewed block shows its plan. **Run it** restarts the same `BoundCommand` in Run mode as `Invoker.Action`.
3. **The digest** is SHA-256 over the sorted `kind|target|detail|size` lines of the plan's `PlannedChange` items. It is recomputed by a second Preview pass after the user confirms; a mismatch replaces the plan and asks again.
4. **`Preview` runs never confirm**, since nothing changes. Deny still applies.
5. **The classifier** runs in the runner after Enter and before the policy, driven by a public `[Recycles]` parameter attribute. A folder's size for `CanRecycle` is summed by listing it. The strip only notes UNC and 260-character paths, without changing Enter (owner question 1).
6. **Recycle Bin rules** (the S-11 `CanRecycle` reasoning and the `$I` parser) are pure code in Core; Platform.Windows only gathers volume facts and calls the shell. The `MAX_PATH` rule stays, because the S-15 long-path check hasn't run and S-11 saw the shell delete a 275-character path permanently.
7. **Restore by move:** `$R` back to the original path, then delete `$I` (S-11: 1-2 ms), not the shell's "undelete" verb.
8. **No silent permanent delete.** The effects service deletes permanently only after a confirmed Destructive run. Otherwise an unrecyclable item gives `files.no-recycle-bin` with the suggestion `Delete <path> Permanently`.
9. **Copy undo.** The precondition is SHA-256 up to 64 MB, and size plus last-write time above that and for cloud placeholders. Undo recycles the copy; when the copy can't be recycled, its step can't be undone.
10. **Overwrite blobs:** `data\undo\blobs\<entry>-<n>.bin`, capped at 64 MB per file. Above the cap it is irreversible and the preview says so (owner question 4).
11. **Copy and Move destinations:** an existing folder → into it; missing with one target → the new name; missing with several → an error suggesting `Create folder`. A collision is a per-item error unless `Overwrite`, which only `Copy` has in S2.
12. **Across volumes,** a move copies, then deletes the source once every copy succeeded.
13. **Links** inside a copied folder are skipped with a warning; a permanent delete removes a link, never its target.
14. **Copying uses `File.Copy`** (BCL, in Core), with progress per file. `CopyFile2` comes later.
15. **`Rename`** takes a plain name (`Text`). A name with `\`, `/` or `:` is refused with a `Move` hint. A case-only rename goes through a temporary name.
16. **`Create folder`** creates missing parents and journals each one. Undo removes them only while empty.
17. **The journal format** is JSONL, version 1: a header line, then `begin`, `action`, `seal`, `undone` and `checkpoint` lines. An action line is written after its effect. Seal, undone and checkpoint lines are flushed to the disk.
18. **Loading the journal:**
    - a torn last line is dropped and truncated; a bad middle line is skipped;
    - unsealed entries of earlier runs are sealed Interrupted at load (this part of S13's row moves to S2);
    - a newer version is neither read nor written, and the run uses an in-memory journal with a notice;
    - an unreadable file is quarantined.
19. **Retention:** compaction at load (200 entries or 30 days) through a temporary file and `File.Replace` with a `.bak`. Orphan blobs are deleted.
20. **One writer:** the open `journal.jsonl` handle is the single-writer guard until S13. A second instance gets an in-memory journal and a notice.
21. **Runs and block numbers:** entries carry a run id. `Undo #n` means this run's block n; bare `Undo` takes the Console's newest Open entry across runs, matched by Console name.
22. **Module steps stay in memory.** Steps recorded with `RecordUndoAsync` are not kept after a restart, and `IUndoAction` keeps S1's signature until persistent custom steps (before M2's git undo).
23. **The journal hook:** `IUndoService` is on `CommandContext.Undo`, set only for Core-provenance commands (owner question 5).
24. **Bare `Undo`** resolves its target when the block runs, from the same journal view the strip reads.
25. **AQ-83's confirm** is asked by the `Undo` block with `ConfirmAsync` after it lists the steps (owner question 2).
26. **Prompt answers:** `ConfirmAsync` returns false and cancels the block when the user says no. No, or Stop, at the runner's confirmation gives Denied.
27. **What Undo marks:** an entry is Undone even when steps were skipped (they are listed). There is no redo; `Undo` is `Reversible.Never`.
28. **Checkpoints** are journal markers. `Create checkpoint <name>` needs a name and is Modifies, `Reversible.Never`. `Undo checkpoint [name]` reverses every Open entry after the newest checkpoint of that name, from every Console, newest first. It confirms when there is more than one entry.
29. **`Show history Undoable`** lists Open entries of every Console and run, newest first. Bare `Show history` fails with `history.not-yet` until S8.
30. **The data folder:** `--data <path>`; else the installed layout's `..\data`; else `artifacts\devdata` beside `xTerminal.slnx` (OP-14); else `%LOCALAPPDATA%\xTerminal\devdata`. It is created on the first write. Hosts without a data folder (tests, bench) keep the journal in memory.
31. **Seams in Core.** `IFileOperations`, `IRecycleBin` and `IFileErrorExplainer` live in Core, its only consumer in S2. The defaults are `PhysicalFileOperations` (BCL), `NoRecycleBin` and `BasicFileErrorExplainer`. If the Files module ever calls the explainer directly, it moves to Extensibility.
32. **`IKnownFolders`** (`Desktop`, `Downloads`) moves from S2 to S3.
33. **Error codes:** the S2 list in 5.5.
34. **Registry validation:** XT0105 runs each modifying command's first example in Preview, which must plan something and change nothing. XT0107 accepts `Confirm` for Destructive examples, and its fixture session holds one `List` block (`#1`).
35. **Windows-only tests** skip on Linux with `Assert.SkipUnless`. The Recycle Bin round trip also skips, with the reason, when `CanRecycle` says no on the CI runner's volume.
36. **The Platform.Windows TFM** is plain `net11.0-windows` with no `SupportedOSPlatformVersion` (NETSDK1135, verified above).
37. **Teaching rows:** `rm|del|rmdir|Remove-Item` and `mkdir|md` move from the fixture pack into `files.teaching.jsonc`.
38. **The minimal prompt and chooser UI:** buttons with access keys, 500 ms input guard, no bare Enter for Destructive, focus only for the block just started. The chooser shows `Choices` with Up, Down, Enter and Esc. Enter starts a runnable choice, or else puts its text in the input.

## 6. Slice 3 in detail: find, view, open and compare

**Goal.** The owner's third daily task works. Find files by name and text, read a file, open it in its app, compare two files and see a folder as a tree. Result tables can be sorted and filtered, and links open with Ctrl+click. Every command is ReadOnly. File content reaches commands through one read path and one shared text codec (§7.7). The views are real controls, each with its automation names (§10.5).

**Implements.**
- §2.5 seams: `IShellOpen` and `IKnownFolders` (moved here from S2, 5.11 item 32).
- §3.4: `Traits.ReadsContent`.
- §3.10: the core item kinds `TextMatch`, `CodeItem`, `ImageResult`, `LinkItem`, `PropertiesItem`, `TreeNode` and `DiffDocument`; `IHasPath` and `IHasLocation`; a minimal `AddItemType` with columns and a default action; and a default action that runs through the language.
- §6.2 views: table (sort and filter), file list, match list, tree, code (plain), image (static), diff (unified), link and properties.
- §6.3: the `View` binary rule, the 200-row first view on sorted results.
- §7.7 `ITextFileCodec` (detection only; saving is S7), §7.8 Files (`Find`, `Find "text"`, `View`, `Open`, `Compare` with two paths, `List Tree`), §10.5 automation names.
- OP-01: `ItemQuery` and the table's sort and filter. The `Filter` command waits for S8 (6.9).
- Decisions: D-038 (Ctrl+click, the target shown), D-044, D-061, D-070, D-072, D-073 (words), D-079, D-086 (one drawing path), D-087 (no exporters), D-088 (stable keys and columns; `Compare` of two files is a plain unified diff; no generic compare), D-089, D-090. AQ-85 (content search), AQ-86 (locations; open-at-line is S7), R-013 (static images).

**Defaults.** As in S2: where the docs leave a choice open, S3 takes the simplest option that fits the architecture. Each one is Provisional (technical default) and listed in 6.11. Points that touch Accepted text are owner questions (6.10).

**Layering.** The five commands live in `XTerminal.Modules`, which sees only Extensibility (§2.3 rule 1). So everything they use reaches them through `CommandContext`: content through `ctx.Files.OpenReadAsync`, detection and decoding through `ctx.Text`, and the default app through `ctx.Shell`. Each one has a Core default, so S3a needs no Windows project. Rules that the UI also needs (image headers, the query) live in Core. The line diff has one consumer, `Compare`, so it stays inside the Files module (6.5) until a second consumer appears.

**Two parts.**
- **S3a** is headless: Extensibility, Core, Modules, the fakes and their tests. It passes every gate alone, on Linux, with no change to Platform.Windows or the UI. The desktop app still runs: the new items show through the S1 fallback template (`ToText()`), and `Open` reports that opening isn't available until S3b wires the Windows adapter.
- **S3b** adds the Windows adapters (`WindowsShellOpen`, `WindowsKnownFolders`, the ANSI code page) and their tests, the views, the default action and Ctrl+click, App wiring, and the UI tests. Section 6.8 lists what S3b takes from S3a.

**Checked first (2026-12-15).** I worked in scratch copies of `master` at `4b9ba66` (SDK 11.0.100, linux-x64). There I declared the five commands of 6.5 (bodies empty) plus `List Tree`, added the fixture files of 6.1 and the teaching rows of 6.5, and ran the whole solution's tests and a probe:
- Every `[Example]` in 6.5 interprets with `Enter == Run`, gives its own id, round-trips through `ToCanonicalText` and binds (XT0107).
- XT0105 fails unless `Safety = Safety.ReadOnly` is written out. The fixture's `TestCommands.cs` leaves it to the default, and the built-ins must not (AGENTS.md rule 4).
- Bare `Compare` and `Compare README.md` read as `files.compare` with `MissingArgument` ("Compare needs Left and Right"), and Enter doesn't run them. `Compare #1 #1` and `Open https://example.com` get no reading ("Left doesn't take '#1'"). The golden file's `git.compare` and `console.compare` cases run against the test registry, so they don't change.
- `View docs` keeps the S1 cross-word hint "docs is a folder: `List docs`".
- `Find README In src` gets no reading ("Find doesn't take 'In'"), because `In` belongs only to the text reading (AQ-85). `Find src\README` is the name search under `src` (6.10 q6).
- `List Desktop` interprets with `Enter == Run`; binding refuses it with `NotYetSupported` until 6.3's `IKnownFolders`.
- **Teaching rows.** With the 6.5 rows in `files.teaching.jsonc`, each line reads as its S3 command, from a built-in spelling: `tree` → `List Tree`, `cat README.md` → `View README.md`, `grep -r TODO`, `rg TODO`, `findstr /s TODO`, `sls TODO` and `Select-String TODO` → `Find "TODO"`, and `find . -name *.cs` → `Find *.cs`. Without the rows, `tree`, `cat` and `grep -r` open the chooser, and `find . -name` gets no reading.
- **Patterns aren't resolved at bind.** `Find ~\*.cs` binds `Pattern` = `Home\*.cs`, and `Find Desktop\*.cs` and `Find %ROOT%\*.cs` stay as typed, because `CommandBinding.IsResolvedPath` leaves out `PathPattern`. Yet the strip already shows `(C:\Users\demo\*.cs)`. A module can't resolve `Home` or the known folders, so 6.3 adds that step to binding.
- **The fixture additions are safe.** New files under `docs` leave every S1 and S2 test passing: Core 699 passed and 5 skipped, Modules 212 (the probe included), UI 44, Architecture 22, and Platform.Windows 7 skipped. A first try that rewrote `README.md` with content moved it in the listing order and broke four tests (two `List` orders, a preview's byte count, a UI row), so `README.md` stays as it is.
- **Avalonia 12 needs `IList`.** The 12.2.1 `Avalonia.Controls` assembly carries the error "Collection implements INotifyCollectionChanged but not IList." for a change-notifying items source that isn't an `IList`. So `ItemQueryView` implements `IList` (6.3).
- **The UI tests draw with Skia** (`UseHeadlessDrawing = false` in `TestApplication`), so an image test can decode a real bitmap.
- **Not verified here:** the command bodies, the views, the Windows adapters on `windows-latest`, and the Linux `dotnet format` run with the real code. The probe's scratch code wasn't formatted.

### 6.1 Projects and solution

**S3a** adds no project.
- **`tests/XTerminal.Core.Tests/Fakes/InMemoryFileSystem.cs`:**
  - `AddBytes(path, byte[])` and `AddText(path, text, Encoding, bool bom)` for codec fixtures;
  - `AddCloudPlaceholder(path, length)`: a `CloudPlaceholder` entry whose content read fails unless the guard allows it (6.3);
  - `ReadCount`, to prove what was opened and what was only listed;
  - `OpenReadAsync` already exists (it serves `IFileOperations`), and it now also implements `IFileQueries`.
- **New `tests/XTerminal.Core.Tests/Fakes/FakeShellOpen.cs`:** it records each path, and it can be scripted to fail with a `CommandException`. Link it the same way as `FakeRecycleBin`: into Modules.Tests, UI.Tests and `bench/XTerminal.Latency`.
- **`tests/XTerminal.Modules.Tests/Fixtures/FixtureHost.cs`:**
  - new files only, under `docs`: `guide.md` (`# Guide`, `Step one`, `TODO: step two`, CRLF), `guide.old.md` (its first two lines) and `logo.png` (a valid 4 × 4 PNG);
  - `.UseShellOpen(new FakeShellOpen())` and `.UseKnownFolders(new HomeKnownFolders(Home))`.
  - The existing entries keep their order and their empty content, so every S1 and S2 test still passes (checked above). Tests that need other content (UTF-16, binary, large or cloud files) add it to their own copy.
- **`tests/XTerminal.Modules.Tests/Fixtures/DirectContext.cs`** and the other hand-built contexts set the two new required members, `Text` and `Shell`.
- `CHANGELOG.md`: one entry for S3a.

**S3b** adds no project either.
- **`src/XTerminal.Platform.Windows/`:** `WindowsShellOpen.cs`, `WindowsKnownFolders.cs`, `WindowsCodePages.cs`, and their `LibraryImport`s in `Native.cs`.
- **`tests/XTerminal.Platform.Windows.Tests/ShellTests.cs`.**
- **`src/XTerminal.UI/Views/`:** a new folder for the item views (6.6). `ConsoleView.axaml` keeps the block template and picks a view per block.
- **`src/XTerminal.App/XTerminalApplication.cs`:** the new `Use…` calls.
- No new package. The table and tree use controls from the `Avalonia` package (`ListBox` with a virtualizing panel, `TreeView`). `Avalonia.Controls.DataGrid` and `TreeDataGrid` are not used, so no licence check is due (§6.2, D-011). Images decode through `Avalonia.Media.Imaging.Bitmap`, which App's `Avalonia.Skia` already brings. UI keeps no direct SkiaSharp reference.
- `CHANGELOG.md`: one entry for S3b.

### 6.2 Public API: `XTerminal.Extensibility` (S3a)

All preview (D-032, AQ-34), with XML docs (CS1591 is enforced here).

```csharp
// CommandAttribute.cs (change) — AQ-85, §7.8: the command reads file content, so cloud placeholders may download
[Flags] public enum Traits { None = 0, ExternalProcess = 1, Network = 2, Elevated = 4, LongRunning = 8, SessionState = 16,
                             ReadsContent = 32 }

// Files.cs (add)
public interface IFileQueries
{
    /* GetAsync, ListAsync, ParentOf as in S1 */
    // Read-only; runs in Preview too. Shared for reading, writing and deleting, so a log being written can be read.
    // A cloud placeholder throws CommandException("files.cloud-only") unless the command declares Traits.ReadsContent.
    ValueTask<Stream> OpenReadAsync(string path, CancellationToken ct);
}
public sealed record FileEntry(/* as in S1 */) : IResultItem, IHasPath { string IHasPath.Path => FullPath; }

// Locations.cs (new) — §3.10, §6.2 capability interfaces
public interface IHasPath { string Path { get; } }                                   // an absolute path
public interface IHasLocation : IHasPath { int Line { get; } int? Column { get; } }  // 1-based; S7 opens the Editor there (AQ-86)

// Items.cs (new) — §3.10 core item kinds. Keys are stable (D-088). ToText is the copy and screen-reader text.
public sealed record TextMatch(string Path, int Line, int Column, int Length, string Preview) : IResultItem, IHasLocation;
    // One per matching line: Column and Length mark the first match. Preview: the line, cut to 400 characters around it.
    // Key "{Path}:{Line}". ToText "{Path}:{Line}:{Column}: {Preview}".
public sealed record CodeItem(string Text, string? Language = null, string? Path = null, int FirstLine = 1) : IResultItem;
    // A segment of at most 500 lines (§6.3, D-083 item 8). Language: a highlighter hint, the lower-case extension
    // without the dot ("cs"); unused until highlighting. Key "code:{Path}:{FirstLine}". ToText = Text.
public sealed record ImageResult(ReadOnlyMemory<byte> Bytes, string MediaType, int Width, int Height, string? Path = null) : IResultItem;
    // R-013: image/png, image/jpeg, image/gif (first frame), image/bmp, image/webp. Width and Height come from the
    // header; views check them again before decoding. Key "image:{Path}" (or a SHA-256 of Bytes).
    // ToText "Image: PNG, 800 × 600 pixels, logo.png".
public sealed record LinkItem(string Target, string Text) : IResultItem, IHasPath;
    // D-038: Ctrl+click runs the type's default action on Target; the view always shows Target. In S3, Target is an
    // absolute path (URLs: 6.10 q5). Path => Target. Key "link:{Target}". ToText "{Text} ({Target})".
public sealed record PropertiesItem(string Title, IReadOnlyList<KeyValuePair<string, string>> Properties) : IResultItem;
    // Key "properties:{Title}". ToText "Title" then "Name: value" lines.
public sealed record TreeNode(string Key, string? ParentKey, IResultItem Value, bool Partial = false) : IResultItem;
    // Streaming trees: a parent is written before its children. Partial: it has children that weren't listed (the cap).
    // ToText = Value.ToText().
public enum DiffLineKind { Context, Added, Removed }
public sealed record DiffLine(DiffLineKind Kind, string Text, int? LeftLine, int? RightLine);
public sealed record DiffHunk(string Path, int LeftStart, int LeftCount, int RightStart, int RightCount,
                              IReadOnlyList<DiffLine> Lines) : IHasLocation;     // Path = the right file; Line = RightStart
    // A hunk is a location, so M2's "Stage src\a.cs:3" can take one; it is not written as an item of its own.
public sealed record DiffDocument(string LeftPath, string RightPath, IReadOnlyList<DiffHunk> Hunks,
                                  string? Note = null) : IResultItem;
    // One per compared pair. Note: "Only line endings differ (CRLF, LF)", "Binary files differ". Key "diff:{LeftPath}|{RightPath}".
    // ToText: the unified diff ("--- left", "+++ right", "@@ -1,3 +1,4 @@", lines with " ", "+", "-"), so copy is a patch.

// Text.cs (new) — §7.7, §6.3. One shared codec for View, Compare, Find "text" and, from S7, the Editor.
public enum LineEnding { None, CrLf, Lf, Cr, Mixed }
public enum ContentKind { Text, Image, Binary }
public sealed record TextFormat(string EncodingName, int CodePage, bool HasBom, LineEnding LineEnding);
    // EncodingName for display: "UTF-8", "UTF-8 with BOM", "UTF-16 LE", "UTF-16 BE", "ANSI (1252)".
public sealed record ContentSniff(ContentKind Kind, TextFormat? Text = null, string? MediaType = null,
                                  int? Width = null, int? Height = null, string? Reason = null);
    // Reason, for Binary: "NUL bytes", "control characters". Text is set only for Kind Text.
public interface ITextFileCodec
{
    int SampleSize { get; }                                         // 65,536 bytes
    ContentSniff Sniff(ReadOnlySpan<byte> head, bool wholeFile);    // pure; head = the first SampleSize bytes (or all)
    TextReader CreateReader(Stream content, TextFormat format);     // content at position 0; skips the BOM; lines without their ends
}

// Shell.cs (new) — §2.5
public interface IShellOpen
{
    // Opens a file or folder in its default app and returns once Windows has started it; never waits for the app.
    // Failures throw CommandException (files.no-app, files.open-cancelled, files.open-unavailable).
    ValueTask OpenAsync(string path, CancellationToken ct);
}

// CommandContext.cs (add)
public required ITextFileCodec Text { get; init; }
public required IShellOpen Shell { get; init; }

// Modules.cs (add) — the §3.10 builder, minimal: noun, columns, default action. Json, Primary and Icon come later.
public enum ColumnFormat { Auto, Bytes }                            // Auto: from the value type
public interface IItemTypeBuilder<T> where T : IResultItem
{
    IItemTypeBuilder<T> Noun(string noun);                          // "File": Last and Selection matching (S8), palette
    IItemTypeBuilder<T> Column<TValue>(string name, Func<T, TValue> value, ColumnFormat format = ColumnFormat.Auto);
    IItemTypeBuilder<T> DefaultAction(string commandId);            // its subject (argument 0) takes the item's IHasPath.Path
}
public interface IModuleBuilder { /* … */ IModuleBuilder AddItemType<T>(string id, Action<IItemTypeBuilder<T>> describe) where T : IResultItem; }
```

- `IHasChildren`, `TextOutput`, `TextLocation` and `ConvertsFrom` are not added here. They come with S4 (`TextOutput`), S7 (`TextLocation`) and S8 (conversions, Q2).
- `PlannedChange`, `IEffects` and the S2 records are unchanged.

### 6.3 Core: `XTerminal.Core` (S3a)

**Text codec** (`Content/TextFileCodec.cs`, namespace `XTerminal.Core.Content`: `public sealed class TextFileCodec : ITextFileCodec`, with the constructors `TextFileCodec()` and `TextFileCodec(int ansiCodePage)` and the property `AnsiCodePage`; an unknown code page falls back to 1252):
- **Order of detection,** as §7.7 gives it:
  1. **BOM:** `EF BB BF` UTF-8, `FF FE` UTF-16 LE, `FE FF` UTF-16 BE. A UTF-32 BOM is not looked for; its NUL bytes make the file binary.
  2. **Image signature:** PNG, JPEG, GIF, BMP or WebP (`ImageHeader` below). When the header also validates, the result is `ContentKind.Image` with the media type and size. A header that doesn't validate falls through to the steps below, so a text file that starts with `BM` or `GIF8` is still text. When the caller passes more than the sample and it starts as a JPEG, the JPEG markers are followed through all of it, because a frame header can come after more than 64 KB of metadata; `View` does this for a JPEG up to the 16 MB cap.
  3. **UTF-16 without a BOM:** in the first 4 KB, at least 90% of the odd bytes are 0 and fewer than 10% of the even bytes are (LE), or the mirror (BE).
  4. **The binary rule** (§6.3 `View`), for 8-bit text: a NUL byte in the first 8,000 bytes (git's rule). Otherwise, control characters other than TAB, LF, CR, FF, BS and ESC that are more than 1% of the sample. For UTF-16: U+0000 or unpaired surrogates above the same 1%.
  5. **UTF-8 validity** of the sample. A sequence cut by the sample's end counts as valid.
  6. **Otherwise the ANSI code page** from the constructor. The default is `CultureInfo.CurrentCulture.TextInfo.ANSICodePage`; S3b's App passes Windows' `GetACP()`. A file in the OEM code page can't be told from ANSI by its bytes, so it reads as ANSI. That is §7.7's rule, and the S3 row's "OEM" fixture checks exactly that.
- **Line ending:** counted over the sample. Only `\r\n` → CrLf, only `\n` → Lf, only `\r` → Cr, a mix → Mixed, none → None.
- `CodePagesEncodingProvider.Instance` is registered once; it is in the shared framework, so this adds no package.
- `CreateReader` returns a `StreamReader` with that encoding and BOM detection off, past the BOM. `ReadLine` splits on `\r\n`, `\n` and `\r`.
- `public static bool IsValidUtf8(ReadOnlySpan<byte> bytes, bool final)` is public, so S4's output decoder (UTF-8, else OEM; D-083 item 2) reuses the check, not the file rule.

**Image headers** (`Content/ImageHeader.cs`, namespace `XTerminal.Core.Content`), pure and used by the codec and the image view:
- `public static bool TryRead(ReadOnlySpan<byte> head, out ImageInfo info)`, with `record ImageInfo(string MediaType, int Width, int Height)`, and `TryRead(ReadOnlySpan<byte> head, long? fileLength, out ImageInfo info)`, which checks a BMP's size field against the file's length when it is known.
- It reads PNG `IHDR`, the GIF logical screen, JPEG `SOFn` (scanning the markers within the bytes it is given), BMP `BITMAPINFOHEADER` (absolute height) and WebP `VP8 `, `VP8L` and `VP8X`.
- It validates more than the signature. The BMP file size field must match the file, and the header size must be 12, 40, 108 or 124. Every size must be positive. JPEG markers must chain. A GIF's first block after the screen descriptor and its colour table must be an extension with a known label, or an image descriptor followed by an LZW code size from 2 to 8, so `GIF89a list` is text. Otherwise `TryRead` returns false.
- `public static class ImageLimits { MaxBytes = 16 MB; MaxPixels = 40,000,000; MaxSide = 16,384; Fits(width, height, bytes) }`. Modules can't see Core, so `View` keeps a copy (`ImageCaps`), and a Modules test keeps the two equal.

**Reading content and cloud placeholders.**
- `PhysicalFileQueries.OpenReadAsync` opens a `FileStream` with `FileShare.ReadWrite | FileShare.Delete` and async I/O.
- The runner gives each block a `ContentGuardFileQueries` over the host's queries. Its `OpenReadAsync` first calls `GetAsync`. On an entry with `CloudPlaceholder`, a command without `Traits.ReadsContent` gets `CommandException("{name} is in the cloud and not on this PC, so {word} doesn't read it.", "files.cloud-only")`.
- Commands with `ReadsContent` read it, and Windows downloads it. They also say so (6.5).
- `ListAsync` and `GetAsync` never open content, so names, sizes and icons never download a file (§7.8).

**Known folders** (§4.2 special words, 5.11 item 32):
- `public enum KnownFolder { Desktop, Downloads }` and `public interface IKnownFolders { string? Find(KnownFolder folder); }`. The Core default is `HomeKnownFolders(home)`: `Home\Desktop` and `Home\Downloads`.
- `CommandHost.Build` reads both once into `HereSnapshot.KnownFolders` (`IReadOnlyDictionary<string, string>`), so binding never calls the seam on the keystroke path (§4.2).
- `CommandBinding.Resolve` resolves `Desktop\…` and `Downloads\…` as it does `Home\…`.
- **Patterns** (`PathPattern`) are resolved at bind too, but only their folder part. A value with a `\` or `/` gets the part before the last separator resolved like a path (Here, `Home` and `~`, `Desktop`, `Downloads`, `%NAME%`), and the last part kept as typed: `Find ~\*.cs` binds `C:\Users\demo\*.cs`. A bare name (`*.cs`, `README`) stays bare. The unbound form keeps the text as written (D-089 item 2). A folder the seam doesn't know keeps `NotYetSupported` ("Desktop isn't available on this PC"). `NotYetSupported` keeps `Last`, `Selection` and `Clipboard` (S8). The strip shows `Desktop (C:\Users\me\Desktop)`.

**Item types** (`Engine/ItemTypes.cs`):
- `public sealed class ItemTypeRegistry`, filled from `AddItemType` at `Build`, holds `ItemTypeDescriptor(string Id, Type Type, string Noun, IReadOnlyList<ItemColumn> Columns, string? DefaultAction, ModuleInfo? Module)`. `Module` is null for a descriptor read from a type's schema.
- `ItemColumn(string Name, ColumnKind Kind, ColumnFormat Format, Func<object, object?> Value)`, where `enum ColumnKind { Text, Number, Time, Boolean, Choice }` follows the value type: strings → Text; integers and floating numbers → Number; `DateTimeOffset` and `DateTime` → Time; `bool` → Boolean; enums → Choice.
- `For(Type)` returns the registered descriptor. Otherwise it returns a **generic one from the schema** (§6.2): the public readable properties of those kinds, in declaration order, without `Key`; no default action; the noun is the type name.
- **Validation at `Build`:** ids are unique and have the shape `xt.<module>.<noun>` or `xt.<noun>`; a type is registered once; a default action names a registered command whose argument 0 is `FilePath`, `FolderPath` or `FileOrFolder`. `CommandHost.ItemTypes` exposes the registry.

**Queries** (`Results/ItemQuery.cs`, namespace `XTerminal.Core.Results`, OP-01; UI-free):

```csharp
public enum FilterOperator { Contains, Is, Above, Below, After, Before }   // OP-01: operator words per column kind only
public sealed record ColumnFilter(string Column, FilterOperator Operator, string Value);   // Value as typed: "10 MB", "2026-12-01"
public sealed record SortKey(string Column, bool Descending = false);
public sealed record ItemQuery(IReadOnlyList<ColumnFilter> Filters, IReadOnlyList<SortKey> Sort, int? Take = null)
{ public static ItemQuery None { get; } = new([], []); }

public sealed class ItemQueryView : IReadOnlyList<object>, IList, INotifyCollectionChanged, IDisposable  // IList: Avalonia 12 requires it (checked); read-only
{
    public ItemQueryView(ResultBuffer buffer, ItemTypeRegistry types);
    public Type? RowType { get; }                     // the first item type in the block other than MessageItem and ErrorItem
    public IReadOnlyList<ItemColumn> Columns { get; }
    public ItemQuery Query { get; }  public IReadOnlyList<string> Problems { get; }   // e.g. "Size: '10 MX' isn't a size"
    public int BufferIndexAt(int position);
    public Task ApplyAsync(ItemQuery query, CancellationToken ct);   // filters and sorts the whole buffer on a worker
    public void Refresh();                            // on the caller's thread: swaps in a finished Apply, takes new items, raises CollectionChanged
}
```

- **Rows** are the items of `RowType` that pass every filter (AND). Messages, errors and other types are not rows; the block shows them after the table in arrival order.
- **Values** are read through the column's getter, so queries see exactly what the columns show.
- **Operators per kind:**
  - Text: `Contains` and `Is` (ordinal, ignoring case);
  - Number: `Above`, `Below` and `Is`; a Bytes column also takes `B`, `KB`, `MB` and `GB`, counted in 1,024s as the views show them;
  - Time: `After` and `Before`, with an ISO 8601 date or date-time, read as local time when it has no offset;
  - Boolean and Choice: `Is` (`true`, `false`, `yes`, `no`; enum names, ignoring case).
- **Problems:** an unknown column, an operator the kind doesn't have, or a value that doesn't parse leaves that filter out and adds a problem. The UI shows the problems; a query never throws.
- **Sort:** by the keys, then by buffer index, so the order is stable and equal items keep their arrival order. Nulls go last in either direction. `Take` applies after the sort.
- **Streaming:** after `ApplyAsync`, each `Refresh` filters only the items appended since the last call. With a sort they go in by binary search (Add events); without one they are appended. A new query raises Reset. The 200-row first view of §6.3 is the first 200 positions of this view, so sorting by Size shows the biggest files even when they arrived last.

**The block's query** (`IBlock`, UI-free): `ItemQuery Query { get; }`, `event EventHandler? QueryChanged`, `void SetQuery(ItemQuery query)` (thread-safe). The table writes it. S8's `Selection`, `Copy #n` and `Filter` read it (OP-01: they honour what the user sees). It is not saved: the restore format is S13.

**Running an item's default action** (`Engine/ItemActions.cs`, §3.10):
- `ItemActions.DefaultFor(object item, ItemTypeRegistry types, CommandRegistry registry) → CommandForm?` takes the type's `DefaultAction` and binds the command's argument 0 to the item's `IHasPath.Path`. A `TreeNode` uses its `Value`'s default action, so a tree row of a `FileEntry` opens it. With no default action, or an item without a path, it returns null.
- `ISession.StartAction(CommandForm form) → ActionStart(IBlock? Block, string Text)`:
  - It renders the form with `ToCanonicalText` in the user's words and interprets that text. This is the one mechanism S1 named for Q19; a path renders quoted, so its spaces round-trip.
  - When Enter is `Run` and the top form's id is the form's id, it starts the line with `Invoker.Action`.
  - Otherwise it returns no block, and the UI puts `Text` in the input (§3.10: "incomplete → the input editor is filled").
  - The block's input shows the rendered text (`Open "C:\src\app\README.md"`), so the action is visible and reusable.

**Host** (`CommandHostBuilder`, added): `UseTextCodec(ITextFileCodec)` (default `new TextFileCodec()`), `UseShellOpen(IShellOpen)` (default `NoShellOpen`: `files.open-unavailable`, "Opening files in other apps isn't available here"), `UseKnownFolders(IKnownFolders)` (default `HomeKnownFolders`). `CommandHost` gains `ItemTypes`, `TextCodec`, `Shell` and `KnownFolders` (the folders read at `Build`). The runner sets `ctx.Text`, `ctx.Shell` and the guarded `ctx.Files` for every command. A Preview pass gets a shell that opens nothing (`PreviewShellOpen`), since a preview changes nothing (§3.5); `Open` then says "Would open README.md".

### 6.4 Platform.Windows: `XTerminal.Platform.Windows` (S3b)

Thin adapters only, as in S2.
- **`WindowsShellOpen : IShellOpen`.** It calls `Process.Start(new ProcessStartInfo(path) { UseShellExecute = true, WorkingDirectory = <parent> })` and disposes the returned `Process` at once, without waiting. .NET runs `ShellExecuteEx` on an STA thread when the caller's thread isn't one, so the adapter needs no COM code. Errors (`Win32Exception.NativeErrorCode`):
  - 1155 `ERROR_NO_ASSOCIATION` → `files.no-app` "No app is set to open .xyz files", with the hint `View <file>`;
  - 1223 `ERROR_CANCELLED` → `files.open-cancelled`;
  - 2, 3 → `files.not-found`;
  - 5 → `files.access-denied`;
  - anything else → the S2 `IFileErrorExplainer`.
- **`WindowsKnownFolders : IKnownFolders`.** `SHGetKnownFolderPath` with `FOLDERID_Desktop` and `FOLDERID_Downloads` (`LibraryImport`, `CoTaskMemFree`). It follows redirection (OneDrive), and it runs once, at `Build`.
- **`WindowsCodePages`.** `GetACP()` gives the system ANSI code page for `TextFileCodec`.
- No shell-open code goes anywhere else. The S2 architecture rule "only Platform.Windows declares native methods" covers the new imports.

### 6.5 Modules: `XTerminal.Modules` (S3a)

Every word is on the approved list (D-073), and every reading is in §9.6: `Find` (Path, Text), `View` (Path), `Open` (Path), `Compare` (two Paths) and `List` (`Tree`). The ids, parameter names and options are the ones in §7.8 and the golden fixture (`TestCommands.cs`), because forms store them (D-072, D-075). No option is added. All five declare `Safety = Safety.ReadOnly` explicitly, as XT0105 requires.

| Line | Id | Parameters (type) | Options | Safety, Traits |
| --- | --- | --- | --- | --- |
| `Find <name or pattern>` | `files.find` | `Pattern` (`PathPattern`) | none | ReadOnly, LongRunning |
| `Find "<text>" [In <folder>]` | `files.find-text` | `Text` (`SearchText`), `Folder` (`FolderPath?`, role Position: `In`, `MustExist`) | `Matching` (`PathPattern`), `Regex`, `CaseSensitive` | ReadOnly, ReadsContent, LongRunning |
| `View <file>` | `files.view` | `File` (`FilePath`, `MustExist`) | none | ReadOnly, ReadsContent |
| `Open <file or folder>` | `files.open` | `Target` (`FileOrFolder`, `MustExist`) | none | ReadOnly |
| `Compare <file> <file>` | `files.compare` | `Left`, `Right` (`FilePath`, `MustExist`) | none | ReadOnly, ReadsContent |
| `List [folder] Tree` | `files.list` (changed) | as in S1 | `Tree` (new), `IncludeHidden` | ReadOnly; LongRunning added |

**Examples** (default words; all checked against the fixture as described at the top of section 6):

| Id | `[Example]` lines |
| --- | --- |
| `files.find` | `Find README` (names containing README), `Find *.cs`, `Find src\*.csproj` |
| `files.find-text` | `Find "TODO"`, `Find "TODO" In src Matching *.cs`, `Find "TODO\|FIXME" Regex`, `Find "Main" CaseSensitive` |
| `files.view` | `View README.md`, `View docs\logo.png`, `View src\App\Program.cs` |
| `files.open` | `Open README.md`, `Open docs` |
| `files.compare` | `Compare docs\guide.old.md docs\guide.md` |
| `files.list` | `List Tree`, `List src Tree` (added to the S1 three) |

**Item types** (`FilesModule.Register`):
- `AddItemType<FileEntry>("xt.files.entry", t => t.Noun("File").Column("Name", f => f.Name).Column("Size", f => f.Length, ColumnFormat.Bytes).Column("Modified", f => f.LastWriteTime).DefaultAction("files.open"))`.
- `AddItemType<TextMatch>("xt.files.text-match", t => t.Noun("Match").Column("File", m => m.Path).Column("Line", m => m.Line).Column("Text", m => m.Preview).DefaultAction("files.open"))`.
- `AddItemType<LinkItem>("xt.link", t => t.Noun("Link").DefaultAction("files.open"))`. The Files module owns it while every S3 link is a path (6.10 q5).

**The shared walk** (`Files/FolderWalk.cs`, internal). It is breadth-first: one `ListAsync` per folder, so results near the root come first and a cap keeps the upper levels whole.
- Hidden entries are skipped, unless `IncludeHidden` is set (List only).
- Reparse points are listed but never entered (§7.3).
- A folder that can't be read gives one `ErrorItem` (`files.access-denied`) and the walk goes on. The block then ends Warnings (§3.9).
- The caller can pass a predicate that skips folders.
- Cancellation is checked between entries.

**Behaviour.**
- **`Find <pattern>`:**
  - **Pattern.** Binding resolves only a pattern's folder part (6.3), so the command splits the value.
    - With a folder part, that absolute folder is where the search starts. A bare pattern searches Here.
    - The last part is the name pattern. Wildcards there are `*` and `?`, matched to the whole name, ignoring case. Without a wildcard, it matches names that contain it (`Find README` finds `README.md`).
    - A wildcard in the folder part → `files.invalid-pattern` ("Wildcards go in the last part: `Find src\*.cs`").
  - **Walk.** From that folder; `bin` and `obj` are searched (names are cheap and `Find *.dll` is useful).
  - **Output.** Matching files and folders are written as `FileEntry` as they are found. Summary: "12 matches in 340 folders". With none, the message "No names match README. To search inside files: `Find "README"`" (§7.8: an empty name search offers the content search).
- **`Find "text"`** (AQ-85):
  - **Scope.** From `Folder` or Here. The walk skips folders named `bin` and `obj` (any case). A file is skipped when:
    - it doesn't match `Matching`, which is a name pattern only. A value with a folder part (bound as an absolute path) → `files.invalid-pattern`, with the hint "`Matching` takes a name; the folder goes after `In`";
    - it is a cloud placeholder (counted);
    - it is larger than 64 MB (counted);
    - or it is binary by the codec's sniff (counted).
  - **Matching.**
    - Plain text: `IndexOf` with `Ordinal` or `OrdinalIgnoreCase` (`CaseSensitive`).
    - `Regex`: .NET `Regex` with `CultureInvariant`, `IgnoreCase` unless `CaseSensitive`, and a 1-second match timeout. A bad expression → `files.invalid-pattern` with .NET's message. A timeout on a line skips that file with an `ErrorItem`.
  - **Output.** One `TextMatch` per matching line. A file's matches are written together as one `WriteMany`, after the file is read, so items arrive grouped by file. Files are read one at a time; parallel reads wait for a measurement.
  - **Summary.** "37 matches in 12 files; 480 files searched (3 binary, 2 in the cloud, 1 over 64 MB skipped)". With none: "No matches in 480 files".
- **`View <file>`:**
  - **Folder.** A folder → `files.not-a-file` with the hint `List <path>`. Binding already hints it (`View docs`).
  - **Sniff.** Read the first `ctx.Text.SampleSize` bytes and sniff them.
  - **Text** → `CodeItem` segments of 500 lines, written as they are decoded; `Language` is the extension.
    - The block stops at 64 MB of text (§6.3's cap), with the message "Showing the first 64 MB of 310 MB. The Editor opens large files (later in M1)".
    - Summary: "README.md · UTF-8 · CRLF · 120 lines".
  - **Image** → one `ImageResult` when the file is at most `ImageLimits.MaxBytes` and the header passes the pixel caps. Summary: "logo.png · PNG · 800 × 600". A file that starts as a JPEG but sniffs binary, and is at most `ImageLimits.MaxBytes`, is read whole and sniffed again, so a frame header after more than 64 KB of metadata is found.
    - Over a cap: a `PropertiesItem` (size, pixels, type, modified), a `LinkItem` "Open logo.png in its default app", and the summary "Too large to show here".
  - **Binary** → a `PropertiesItem` (size, modified, "binary: NUL bytes") and a `LinkItem` "Open data.bin in its default app". Summary: "Binary file, 1.2 MB" (§6.3; 6.10 q3).
  - **Cloud.** A cloud placeholder adds the message "Downloaded from the cloud to read it: 3.1 MB".
  - **A file it can't read,** at the open or partway through: `files.access-denied` ("xTerminal can't read a.txt: access is denied."), `files.in-use` (another program has it), `files.not-found` (it went away), or the system's message. `Compare` names the file that failed, and `Find "text"` writes the same errors as `ErrorItem`s and goes on, skipping a file that went away without one.
- **`Open <target>`:**
  - It calls `ctx.Shell.OpenAsync(target)`. Summary: "Opened README.md". A folder opens in Explorer.
  - **Files that run code or change settings** are refused before the shell is called. A double-click on them in Explorer runs them, so they would bypass `Run`, its profiles and the AI policy (6.10 q2).
    - The extensions: `.exe .com .bat .cmd .ps1 .psm1 .vbs .vbe .js .jse .wsf .wsh .hta .msi .msix .msixbundle .appx .appxbundle .msc .cpl .scr .pif .reg .lnk .url .application .appref-ms`.
    - The error is `files.runs-code`: "Open doesn't start programs or scripts: setup.cmd would run". The hint is `Run .\setup.cmd` for `.exe .com .bat .cmd`, and `View <file>` for scripts and `.reg`.
  - It needs no `ReadsContent`: it never reads content itself.
- **`Compare <left> <right>`:**
  - Both must be files (`files.not-a-file`).
  - **Sniff both.**
    - Either binary or an image: compare the bytes (streamed, stop at the first difference). Write a `DiffDocument` with no hunks and the note "Binary files differ", or the message "The files are the same".
    - Text: read both with their own formats, up to 64 MB or 2,000,000 lines each; over that → `files.too-large-to-compare`.
  - **Diff.** Lines are compared as text, without their line ends. Different line endings or encodings alone give the note "Only line endings differ (CRLF, LF)" or "Only the encoding differs (UTF-8, ANSI (1252))", with no hunks.
    - Before a note names a cause, it is checked. Bytes that aren't valid in the encoding read as U+FFFD on both sides, so with one encoding the bytes other than CR and LF (16-bit units for UTF-16) must match. If they don't, the note is "The files differ in bytes that aren't valid UTF-8 text".
    - With hunks, a difference they can't show is a note too: "Line endings also differ (CRLF, LF)", "The encoding also differs (UTF-8, UTF-16 LE)".
  - **Output.** One `DiffDocument` with 3 lines of context, hunks merged when their context overlaps (as `diff -u`). Summary: "4 changes: +12 −4 lines". Identical files: no item, summary "The files are the same".
  - **The algorithm** (`Files/LineDiff.cs`, internal): Myers' O((N+M)D) algorithm in its linear-space form (the middle snake). Lines are interned to integers, the common prefix and suffix are trimmed first, and `ct` is checked every 1,024 steps. It is in-house, so no package or licence check is needed (D-011).
    - **A cost limit,** like GNU diff's: once a middle-snake search passes max(256, 8·√(N+M)) edit steps, it splits at the furthest point its forward search reached. The script still rebuilds both sides but may not be minimal, and two very different 200,000-line files take seconds, not minutes.
- **`List … Tree`** (Q15):
  - The walk is breadth-first from the folder. Each entry is written as `TreeNode(Key: FullPath, ParentKey: parent's FullPath or null at the top, Value: FileEntry)`.
  - **The cap.** No depth limit; the walk stops after **10,000 entries** (6.11). The folders it didn't list are written with `Partial: true` when first seen, and the block ends with the message "Stopped after 10,000 entries. `List <folder> Tree` shows a smaller part". The state stays Succeeded.
  - A folder it can't read is `Partial` too, with its `ErrorItem`, so it doesn't look like an empty folder.
  - Without `Tree`, `List` is unchanged.
- **Error codes** (each gets a Docs page in S12, D-061):
  - new: `files.cloud-only`, `files.not-a-file`, `files.invalid-pattern`, `files.runs-code`, `files.no-app`, `files.open-cancelled`, `files.open-unavailable`, `files.too-large-to-compare`;
  - reused: `files.not-found`, `files.access-denied`, `files.in-use`.
- **Spelling packs.** `files.teaching.jsonc` gains the fixture rows for ids that exist: `tree` → `files.list` with `Tree`; `cat|type|more|less` → `files.view`; `grep -r {Text}`, `findstr /s {Text}`, `rg {Text}` and `Select-String|sls {Text}` (AQ-85) → `files.find-text`; `find . -name {Pattern}` → `files.find`. `which|where` waits for `core.find-program` (S4), and the synonyms (`Search`, `Read`, `Launch`) wait for S9.
- **Registration.** `FilesModule` adds `typeof(Find)`, `typeof(FindText)`, `typeof(View)`, `typeof(Open)` and `typeof(Compare)`, and the three item types.

### 6.6 UI and App (S3b)

One drawing path (D-086): the views use only the theme tokens of `XTerminalTheme.axaml`, with no mode variants. New tokens: `Xt.DiffAdded`, `Xt.DiffRemoved` and `Xt.Link`. Each view sets the automation names listed with it (§10.5).

- **View choice** (`Views/ViewSelector.cs`, §6.2 order). A block's rows use one view, chosen by `ItemQueryView.RowType`:
  - an exact type (`FileEntry` → file list, `TextMatch` → match list, `TreeNode` → tree, `CodeItem` → code, `DiffDocument` → diff, `ImageResult` → image, `LinkItem` → link, `PropertiesItem` → properties);
  - else `IHasLocation` → match list;
  - else the generic table from `ItemTypes.For(type)`.
  - Items that aren't rows (messages, errors, and items of another type such as `View`'s `PropertiesItem` and `LinkItem` after a binary file) follow the rows in arrival order. Each is shown with its own type's view: a `LinkItem` is a link wherever it appears.
  - Plans and progress keep their S2 templates.
- **Table** (`Views/TableView`; also the base of the file list and match list):
  - A header row of buttons, one per column. A click sorts ascending, then descending, then not at all; Shift+click adds a second key.
  - A filter box filters the first Text column with `Contains`. It writes `IBlock.SetQuery`, and `ItemQueryView.ApplyAsync` runs on a worker.
  - A `ListBox` with a `VirtualizingStackPanel`, bound to the `ItemQueryView`. `Refresh` runs once per coalesced burst, as `Items` does in S1.
  - The first 200 rows, then "Show all N" (still inert, §6.3).
  - Problems show under the filter box.
  - Automation names: the header buttons "Sort by Size, descending"; the filter box "Filter by Name"; each row its `ToText()`, with the columns as "Name: value" in `AutomationProperties.HelpText`.
- **File list:** the table with the S1 glyph column and D-088's columns (Name, Size, Modified).
- **Match list:**
  - Rows are "Line:Column  preview", with the match highlighted from `Column` and `Length`.
  - A file header row appears where the path changes between neighbouring rows (arrival order or a sort by File), so results read grouped by file (AQ-85).
  - Automation: a row is "README.md line 2: TODO write the docs"; a header is "README.md, 3 matches".
- **Code view:**
  - One `SelectableTextBlock` per `CodeItem` in the monospace font, with a line-number gutter from `FirstLine`.
  - A line longer than 10,000 characters is shown cut with "…". Copy and `ToText` keep it whole.
  - Plain until highlighting.
  - Automation: "Lines 1 to 500 of README.md".
- **Image view:**
  - It reads `ImageHeader.TryRead` from `Bytes` itself: views trust no item.
  - Over `ImageLimits`, it shows "Too large to show (W × H)".
  - Otherwise `Bitmap.DecodeToWidth(stream, min(Width, view width × scale))` runs on a worker, and the `Image` is set on the UI thread. A GIF shows its first frame (static until M4).
  - Automation: "Image: PNG, 800 × 600 pixels, logo.png".
- **Diff view:**
  - Per hunk, a header "@@ -1,3 +1,4 @@", then one row per `DiffLine`: the left and right line numbers, the `+`, `−` or space glyph, and the text in the monospace font, on the added or removed token background.
  - Unified only; side-by-side and highlighting come with git in M2.
  - Rows are virtualized (the hunks flattened into one list).
  - A `Note` shows as a message line.
  - Automation: "Added, line 12: text", "Removed, line 9: text", "Unchanged, line 10: text"; a hunk header is "Change at lines 1 to 3, now 1 to 4".
- **Tree view:**
  - An Avalonia `TreeView` over `Views/TreeIndex` (UI, built from `TreeNode`s as they arrive; a parent is always written first).
  - Top-level nodes start expanded, deeper ones collapsed. Children's containers are created only when a node is expanded, which is §6.2's "lazy expansion" for S3.
  - A `Partial` node shows "not listed". Each node uses the file-list glyph and name.
  - Automation: the `TreeViewItem` peers give the level and expanded state; the name is "src, folder" or "Program.cs, 2 KB", with ", not listed" on a partial node.
- **Link view** (D-038):
  - The text, underlined in `Xt.Link`, followed by the target in muted text. The target is also the tooltip, so it is always visible before a click.
  - Ctrl+click, or Ctrl+Enter with the link focused, runs the default action. A plain click only selects.
  - Automation: name "Link: Open logo.png in its default app", help text "C:\src\app\docs\logo.png. Ctrl+click to open".
- **Properties view:** a card with the title and a two-column grid. Automation: the card is named by its title, each row "Name: value".
- **Default actions** (§3.10):
  - Double-click, or Enter on a selected row, in the file list, the match list and the tree calls `ItemActions.DefaultFor` and then `session.StartAction`. The same happens on Ctrl+click of a link.
  - A new block runs it (`Open "C:\src\app\README.md"`). When `StartAction` returns no block, its text goes into the input.
  - A `TextMatch` opens its file without the line until the Editor (S7, AQ-86).
  - Item action menus (Ctrl+., Shift+F10) are S8 (6.9).
- **App** (`XTerminalApplication.cs`): on Windows, add `.UseShellOpen(new WindowsShellOpen())`, `.UseKnownFolders(new WindowsKnownFolders())` and `.UseTextCodec(new TextFileCodec(WindowsCodePages.Ansi))`. Elsewhere (the Linux startup probe) Core's defaults stay.

### 6.7 Tests

**S3a: `tests/XTerminal.Core.Tests/`** (Linux and Windows):

| Test | Checks |
| --- | --- |
| `Codec_detects` (theory over fixtures) | UTF-8 with and without a BOM, UTF-16 LE and BE with a BOM, UTF-16 LE without one, ANSI 1252 (`é` as `0xE9`), an OEM 850 file read as ANSI (the documented rule), an empty file (UTF-8, None), CRLF, LF, CR and Mixed |
| `Codec_binary_threshold` | A NUL at byte 7,999 → Binary; at byte 8,001 in an otherwise clean file → Text; control characters at 0.9% → Text and at 1.1% → Binary; a UTF-16 file isn't binary for its zero bytes |
| `Codec_cut_utf8_sequence_at_sample_end_is_valid` | A 3-byte character split by the 64 KB boundary stays UTF-8 |
| `Codec_reader_skips_bom_and_splits_lines` | `CreateReader` gives the lines without the BOM or their ends |
| `ImageHeader_reads_sizes` (theory) | PNG, GIF, JPEG (with an EXIF block before `SOF0`), BMP (negative height), WebP `VP8`, `VP8L`, `VP8X`; a truncated header → false |
| `Codec_text_that_looks_like_an_image_signature` | A text file starting `BMW notes` or `GIF89 list` sniffs as Text, not Image or Binary |
| `Guard_refuses_cloud_content_without_ReadsContent` | A test command without the trait gets `files.cloud-only`; with it, it reads; `ListAsync` and `GetAsync` never open content (`ReadCount` stays 0) |
| `Bind_resolves_pattern_folder_part` | `Find ~\*.cs` → `C:\Users\demo\*.cs`; `Find Desktop\*.cs` → the seam's Desktop; `Find src\*.csproj` → under Here; `Find *.cs` stays `*.cs`; the unbound forms keep the typed text; `Find "x" Matching *.cs` keeps `*.cs` |
| `Known_folders_bind` | `List Desktop` and `Copy README.md Downloads` bind to the seam's paths; a seam without Downloads gives `NotYetSupported`; `Last` stays `NotYetSupported` (BindTests rows 132-133 change to these) |
| `Item_types_register_and_validate` | Columns, kinds and the default action; a duplicate id or a default action whose argument 0 isn't a path fails `Build`; an unregistered record gets schema columns without `Key` |
| `Query_filters_by_kind` (theory) | Text `Contains` and `Is`; Number `Above "10 MB"` on a Bytes column; Time `After 2026-12-01`; Boolean and Choice `Is`; a bad value and an unknown column become problems, not exceptions |
| `Query_sort_is_stable_with_nulls_last` | Two keys; equal items keep their arrival order; folders' null Size is last in both directions; `Take` after the sort |
| `Query_view_streams_inserts_in_order` | With a sort, items appended over several `Refresh` calls end where a full sort puts them, with Add events at those positions; without a sort, appends; a new query gives Reset |
| `Query_view_first_200_are_the_sorted_first_200` | 1,000 `FileEntry` items sorted by Size descending: positions 0-199 are the 200 largest |
| `Query_view_ignores_messages_and_errors` | `RowType` is `FileEntry` even after a leading `MessageItem` |
| `Block_query_is_thread_safe` | `SetQuery` from two threads raises `QueryChanged` and keeps the last value |
| `StartAction_runs_or_returns_text` | A `files.open` form with a path containing a space starts an Action block whose input reads `Open "C:\…\My Docs\a.txt"`; a form missing its subject returns no block and the text; it renders in a renamed Vocabulary's words |
| `Default_action_for_items` | `FileEntry`, `TextMatch`, `LinkItem` and a `TreeNode` of a `FileEntry` → `files.open` with `Target` = path; `MessageItem` → null |

**S3a: `tests/XTerminal.Modules.Tests/`** (on `FixtureHost` with the files of 6.1):

| Test | Checks |
| --- | --- |
| `RegistryValidationTests` (updated) | The registered ids are S2's eleven plus `files.find`, `files.find-text`, `files.view`, `files.open` and `files.compare`. XT0101-XT0107 pass for each; XT0105 needs `Safety` written out. **XT0201** (new): the item type ids are unique and well formed, and each default action names a registered command |
| `Find_*` | A bare word finds names containing it; `*.cs` and `?` match whole names, ignoring case; `src\*.csproj` searches from `src`; a wildcard in the folder part fails with `files.invalid-pattern`; hidden entries skipped; a link not entered; an unreadable folder gives one `ErrorItem` and Warnings; the no-match message names `Find "README"`; cancellation keeps partial items |
| `Find_text_*` | Plain, `CaseSensitive`, `Regex` (with an invalid expression failing, and a catastrophic pattern hitting the 1 s timeout on a fixture line); `In src`; `Matching *.cs`; `bin` and `obj` skipped; binary, cloud and >64 MB files skipped and counted in the summary; matches arrive grouped by file; the 400-character preview cut; `Column` and `Length` |
| `View_*` | UTF-8 text in 500-line segments with the summary; a UTF-16 file; the 64 MB stop and message (a generated large file); an image → one `ImageResult` with its size; an image over the pixel cap → properties and link; binary → properties and link; a folder → `files.not-a-file`; a cloud placeholder reads with the "Downloaded" message |
| `Open_*` | A file and a folder reach `FakeShellOpen`; `setup.cmd` → `files.runs-code` with the `Run .\setup.cmd` hint, and the shell isn't called; `app.js` → the `View` hint; `NoShellOpen` → `files.open-unavailable` |
| `Compare_*` | `docs\guide.old.md` vs `docs\guide.md` gives the expected hunks and `ToText` patch; identical files; CRLF vs LF only; encoding only; binary files differ and are the same; a file vs a folder fails |
| `LineDiff_*` (internal) | Empty vs empty, empty vs N, insertions, deletions and replacements; the result is minimal (D equals a reference LCS on 500 random pairs); hunks merge when the context overlaps; prefix and suffix trimming; cancellation |
| `List_tree_*` | Breadth-first order; every parent before its children; `IncludeHidden`; the 10,000-entry cap with `Partial` nodes and the message; plain `List` unchanged |
| `Teaching_rows_reach_S3_ids` | `tree`, `cat README.md`, `grep -r TODO`, `rg TODO`, `sls TODO` and `find . -name *.cs` read as the S3 ids with their spelling source |

**S3b: `tests/XTerminal.Platform.Windows.Tests/ShellTests.cs`** (each test: `Assert.SkipUnless(OperatingSystem.IsWindows(), …)`):

| Test | Checks |
| --- | --- |
| `Known_folders_are_absolute_and_exist` | Desktop and Downloads are rooted, and match `Environment.GetFolderPath(SpecialFolder.Desktop)` for Desktop |
| `No_association_is_explained` | A temp file with a random extension → `files.no-app`. If the runner shows the "Open with" dialog instead, the test is skipped with that reason, so it can't hang CI |
| `Missing_file_is_not_found` | → `files.not-found` |
| `Ansi_code_page_is_read` | `WindowsCodePages.Ansi` equals `CultureInfo.CurrentCulture.TextInfo.ANSICodePage` on an en-US runner, or is at least a valid code page |

No test opens a real app on the runner.

**S3b: `tests/XTerminal.UI.Tests/`** (headless, `FixtureHost`, `FakeShellOpen`):
- `List`: a header click sorts by Size (rows reorder, the button's name says "descending"); typing `read` in the filter box leaves `README.md`; `IBlock.Query` holds both.
- `List Tree` shows a `TreeView` whose top items are expanded; a `Partial` node reads "not listed".
- `Find "TODO"` shows a file header row for `docs\guide.md` and its match row; double-click on the match starts `#n Open C:\src\app\docs\guide.md`, and `FakeShellOpen` saw the path.
- `View docs\guide.md` shows a code segment with line numbers 1-3; `View docs\logo.png` shows an `Image` whose decoded source is 4 × 4 (the tests draw with Skia); an over-cap image item shows the "Too large" text without decoding.
- `Compare docs\guide.old.md docs\guide.md` shows added and removed rows with their glyphs.
- A link (the one `View` writes after a binary file, from a test's own binary file): a plain click starts nothing; Ctrl+click and Ctrl+Enter start `Open`; the target text is visible.
- **Automation names:** for each view above, every realized row, header, button and link has a non-empty `AutomationProperties.Name` that matches 6.6. This is the S3 part of S14's closing accessibility check.
- `Enter_on_any_line_adds_one_entry` keeps passing.

**S3b: Architecture tests.** No new project, so no new rule. The S2 rules cover the new imports, and `Modules_reference_only_extensibility_and_the_runtime` covers the new commands.

Both parts end with `dotnet build xTerminal.slnx -c Release` (0 warnings), `dotnet test xTerminal.slnx -c Release` and `dotnet format xTerminal.slnx --verify-no-changes` passing on Linux. S3b's Windows tests must pass on `windows-latest`.

### 6.8 What S3b takes from S3a

S3a lands these with the signatures above. S3b changes none of them without updating 6.2-6.3:
- **Seams:** `IShellOpen`, `IKnownFolders`, `KnownFolder`, `ITextFileCodec`, `TextFileCodec(int ansiCodePage)`, and the builder calls `UseShellOpen`, `UseKnownFolders` and `UseTextCodec`.
- **Items:** `TextMatch`, `CodeItem`, `ImageResult`, `LinkItem`, `PropertiesItem`, `TreeNode`, `DiffDocument`, `DiffHunk`, `DiffLine`; `IHasPath`, `IHasLocation`.
- **Rules the views use:** `ImageHeader.TryRead`, `ImageLimits`, `ItemTypeRegistry.For`, `ItemColumn`, `ColumnKind`.
- **Queries:** `ItemQuery`, `ColumnFilter`, `SortKey`, `FilterOperator`, `ItemQueryView` (a read-only `IList` with `INotifyCollectionChanged`; `RowType`, `Columns`, `Problems`, `BufferIndexAt`, `ApplyAsync`, `Refresh`), `IBlock.Query`, `SetQuery`, `QueryChanged`.
- **Actions:** `ItemActions.DefaultFor`, `ISession.StartAction`, `ActionStart`.
- **Test helpers:** `FakeShellOpen`, the `InMemoryFileSystem` additions, and the `FixtureHost` files.

### 6.9 Out of scope for S3

- **The `Filter` command and "Keep as block"** (OP-01). Both need `Last` or `#n` to bind a collection (OP-03, S8) and a way for a command to read another block (OP-05's `IBlockReader`, S8). `Filter Last Where Size Above "10 MB" SortBy Modified` also needs a grammar for a filter clause of several tokens, which §4 doesn't define (6.10 q4). S3 builds the query, the table and the block's query, so S8 only adds the command.
- **Grouping and the column chooser** of OP-01. S3 sorts and filters; the match list's file headers are a view detail.
- **Open at the line** (`TextMatch`, diff hunks), `IEditorService` and `TextLocation` (S7, AQ-86). The Editor's save with the detected encoding (S7).
- **Item action menus** (Ctrl+., Shift+F10, ranking, multi-selection), `ConvertsFrom` and `TryConvertFrom` (S8, Q2). S3 has only each type's default action.
- **`TextOutput`,** the text view of captured output, D-026 link detectors and URL links (S4). `Find program` (S4).
- **`Compare` with no path or one path** (`git.compare`, M2) and **`Compare #n #m`** (`console.compare`, the generic engine: Later, D-088). Side-by-side and highlighted diffs (M2). With only `files.compare` registered, these lines don't run (see the check at the top of section 6).
- **`View #n As Json`** and the `View` BlockRef reading (S8, OP-15).
- **Expandable diffs in the plan view** (S2 moved them here). In M1 only `Copy … Overwrite` plans a `Modify`. Showing its diff means reading the old content in the preview and putting the diff in the plan, which the digest must ignore. That waits for the first text-writing effect (S7's Editor save) and moves `LineDiff` into Core.
- **Animated GIFs** (M4), SVG (shown as text, since it is XML), ICO and other formats (binary).
- **`.gitignore` awareness** in content search (M2, AQ-85).
- **The per-block item cap** (200k items, §6.3). Each S3 command bounds its own output (64 MB of text, the 10,000-entry tree), but `Find` and `Find "text"` can still exceed it on a huge tree. The general cap arrives with block virtualization (S8).
- **Real lazy loading of a tree,** where expanding a node lists that folder only then. It needs a command that the view can call per node. In S3 the walk is eager and bounded; the view is lazy.
- **Copy of the filtered rows** (`Copy #n`, S8). Copy keeps text, JSON and CSV only (D-087).

### 6.10 Owner questions

These touch Accepted text, so S3 doesn't settle them. Each has a working default in 6.11 that the owner can overturn.

1. **`Regex` is an abbreviation.** AGENTS.md rule 6 and D-045 want whole plain-English words, and XT0104 wants whole words for options. But AQ-85 and §7.8 (Accepted, D-069) name the option `Regex`, and the golden fixture stores it. S3 keeps `Regex`. Keep it, or rename it before any form stores it (for example to `Expression`)?
2. **What `Open` may open, and its safety.**
   - **The tension.** AGENTS.md rule 4 sends processes through `ctx.Processes`, but `ctx.Shell` starts the default app outside it, and outside the job object. §3.4 defines Destructive as "irreversible loss or external effect". A shell open of `.cmd`, `.js` (Windows Script Host) or `.reg` runs code or changes the registry.
   - **The S3 default.** `Open` is declared ReadOnly; the fixture leaves `Safety` to its default, which is ReadOnly. It refuses the file types in 6.5's list, with a `Run` or `View` hint.
   - **Its limits.** The list can't be complete: `.py`, `.jar` and others run code when their associations say so. And from M3, ReadOnly lets the AI run `Open` without asking (§3.8, trusted provenance).
   - **The alternative.** Declare `Open` Modifies, so the AI must ask. Its preview would be an Invocation preview ("would open README.md in Word"), which XT0105 needs and which S4's `Run` needs anyway.
   - Which way, and should the refusal list stay either way?
3. **`View` of a binary file.** §6.3 (Accepted, AQ-45) says `View` shows "binary output, N bytes" with **Save to file**. For `View`, the content is already a file, and `Save #n To` is M2. S3 shows a properties card and an "Open in its default app" link instead. Acceptable?
4. **`Filter` and its grammar.** The S3 row and OP-01 put `Filter` "starting" in M1. OP-01's own example `Filter Last Where Size Above "10 MB" SortBy Modified` has an option (`Where`) whose value is three tokens, which no §4 rule covers. S3 builds the query and the table; the command moves to S8, where `Last`, `#n` and the block reader arrive. Should the filter clause be one option per column kind, a quoted text (`Where "Size Above 10 MB"`), or a new §4 rule? This could be section 4's Q20.
5. **Links to URLs.** D-038 has links "open with Ctrl+click and show the target", and §3.10 says every action is a command. But `Open` has only a Path reading (§9.6), so `Open https://example.com` doesn't bind (checked). S3 links are paths only. When S4's detectors find URLs, should `Open` get a URL reading (a new value type), or should a link's Ctrl+click call `IShellOpen` directly as a UI-only action (`Presentation = Silent`)?
6. **Where a name search looks.** The name reading takes only `Pattern` (§7.8, the fixture), so `Find README In src` doesn't bind ("Find doesn't take 'In'"), while `Find "TODO" In src` does. S3 searches under a folder through the pattern (`Find src\README`) and skips hidden entries with no way to include them. Should the name reading also take `In <folder>` and `IncludeHidden`, as the text reading and `List` do? Adding them later doesn't break stored forms.
7. **`ReadsContent` is a new trait.** §3.4's `Traits` list (Accepted, AQ-15) doesn't have it, but AQ-85 and §7.8 (Accepted) say `Find "text"` "declares `ReadsContent`". S3 adds it as `Traits.ReadsContent` and also declares it on `View` and `Compare`. Confirm the trait, and that `View` and `Compare` may download a cloud file because the user named it.

### 6.11 Provisional defaults for a decision entry

Each item is marked Provisional (technical default) and follows the architecture's direction. The orchestrator can record them as one decision entry, as was done for S1 and S2.

1. **Content reaches commands through Extensibility:** `IFileQueries.OpenReadAsync`, `ctx.Text` (`ITextFileCodec`) and `ctx.Shell` (`IShellOpen`), each with a Core default. Detection rules and image headers live in Core; the line diff lives in the Files module until a second consumer needs it.
2. **`ReadsContent` is a trait flag.** A per-block guard refuses to read a cloud placeholder for commands without it. Listing and stat never open content (owner question 7).
3. **Codec order:** BOM, a validated image header (a bare signature falls through), UTF-16 without a BOM (the 90% and 10% zero-byte rule in the first 4 KB), the binary rule, UTF-8 validity, then the ANSI code page. The sample is 64 KB, except that a JPEG's markers are followed through whatever the caller passes (`View` passes a whole JPEG up to 16 MB). An OEM file reads as ANSI.
4. **The binary rule:** a NUL byte in the first 8,000 bytes, or control characters other than TAB, LF, CR, FF, BS and ESC above 1% of the sample. For UTF-16: U+0000 or unpaired surrogates above 1%.
5. **The ANSI code page** comes from the host: Windows' `GetACP()` in App, the culture's ANSI code page elsewhere.
6. **`View` of text** writes `CodeItem` segments of 500 lines, plain until highlighting, with the extension as the language hint. It stops at 64 MB with a message. `TextOutput` stays S4's.
7. **Images:** PNG, JPEG, GIF (first frame), BMP and WebP. At most 16 MB, 40 megapixels and 16,384 pixels a side, checked from the header by the command and again by the view before decoding. Decoding goes through Avalonia's `Bitmap.DecodeToWidth` on a worker, so there is no new package.
8. **`View` of a binary file,** or an image over a cap, shows a properties card and an "Open in its default app" link (owner question 3).
9. **`Find <pattern>`:** without a wildcard it matches names that contain the word; with `*` or `?` it matches the whole name. Case is ignored. Binding resolves a pattern's folder part like a path (Here, `~`, `Home`, known folders, `%NAME%`) and leaves a bare pattern alone; the folder part sets where to search, and wildcards may appear only in the last part. `Matching` takes a bare name. Hidden entries are skipped; `bin` and `obj` are searched (owner question 6).
10. **`Find "text"`:**
    - It skips `bin` and `obj` folders, hidden entries, cloud placeholders, binary files and files over 64 MB, and counts each skip in the summary.
    - One `TextMatch` per matching line, its first match marked; files are read one at a time, each file's matches written together.
    - A regular expression gets a 1-second match timeout.
11. **The walk** is breadth-first, never enters links, and turns an unreadable folder into one `ErrorItem` (Warnings). A link is a reparse point with a target (a symbolic link or a junction); other reparse points, such as OneDrive's cloud folders, are walked like any folder.
12. **`List Tree` (Q15):** breadth-first, no depth limit, capped at 10,000 entries. Unlisted folders are `Partial` nodes, and a message says where it stopped. The block still ends Succeeded.
13. **`Open`** is ReadOnly. It refuses files that run code or change settings (the list in 6.5, knowingly incomplete), with a `Run` or `View` hint (owner question 2). `WindowsShellOpen` uses `Process.Start` with `UseShellExecute` and never waits.
14. **`Compare`:** an in-house linear-space Myers diff over lines with their line ends removed, 3 lines of context and `diff -u` hunk merging, so no package is added. A GNU-style cost limit keeps two very different files from taking quadratic time, at the price of a diff that may not be minimal. Binary files are compared by bytes. Line-ending-only and encoding-only differences give a note, not hunks, and only after the bytes other than line ends are checked; with hunks, such a difference is a note as well. The limit is 64 MB or 2,000,000 lines per file.
15. **`DiffDocument`** is one item per pair, holding `DiffHunk`s that are locations (the right file and line) for M2's hunk staging. Its `ToText` is a unified patch.
16. **Item shapes:** `TextMatch(Path, Line, Column, Length, Preview)`, `CodeItem(Text, Language, Path, FirstLine)`, `ImageResult(Bytes, MediaType, Width, Height, Path)`, `LinkItem(Target, Text)`, `PropertiesItem(Title, Properties)`, `TreeNode(Key, ParentKey, Value, Partial)`. Keys as in 6.2.
17. **Item types** use a minimal §3.10 builder (`Noun`, `Column`, `DefaultAction`). An unregistered type gets columns from its schema. Ids have the shape `xt.<module>.<noun>`; the Files module registers `FileEntry`, `TextMatch` and, while links are paths, `LinkItem`.
18. **`ItemQuery`:**
    - Filters (AND) with the operators `Contains`, `Is`, `Above`, `Below`, `After` and `Before` per column kind, sort keys, and `Take`.
    - Bad filters become problems, never exceptions.
    - The sort is stable, with nulls last. It applies to the block's main item type; messages and errors stay outside the table.
    - Grouping and the column chooser wait for `Filter` (S8).
19. **The block's query** lives on `IBlock` (`Query`, `SetQuery`, `QueryChanged`), unsaved until S13. The 200-row first view takes the first 200 rows of the sorted, filtered view.
20. **Default actions run through the language:** the form is rendered with `ToCanonicalText` in the user's words, interpreted, and started as `Invoker.Action`. When Enter wouldn't run it, the text goes into the input.
21. **`TextMatch` and `LinkItem`** open their file with `Open` until the Editor (S7) opens at the line.
22. **Known folders** are read once when the host is built (Windows: `SHGetKnownFolderPath`; elsewhere: under Home) and resolved at bind like `Home`.
23. **Views use only Avalonia's own controls** (`ListBox` with virtualization, `TreeView`, `SelectableTextBlock`, `Image`). No DataGrid or TreeDataGrid package, so no licence check is due. The tree expands lazily over an eagerly streamed, bounded listing.
24. **Links** open with Ctrl+click or Ctrl+Enter. A plain click only selects, and the target is always shown inline and as the tooltip (D-038).
25. **Error codes:** the S3 list in 6.5.
26. **Teaching rows:** `tree`, `cat|type|more|less`, `grep -r`, `findstr /s`, `rg`, `Select-String|sls` and `find . -name` move into `files.teaching.jsonc`; `which|where` waits for S4.
27. **Registry validation:** S3 commands write `Safety = Safety.ReadOnly` out (XT0105), and XT0201 checks the item type ids and default actions.

## 7. Slice 4 in detail: running programs and Stop

**Goal.** The owner's fourth daily task works. `Run dotnet build`, `Run git status`, `Run npm install` and the bare forms (`git status`, `dotnet test`) run captured in a block, as plain text that streams while it runs. Stop, the Stop button and Ctrl+C end them quickly and whole: the program, its children and anything they started with `start`. A program that asks a question gets an input line under its block. A block ends when its program ends, even when a build server lives on, and it says which processes are still running. Nothing here emulates a terminal (D-044): no PTY or ConPTY, no character grid, and escape sequences are stripped, never interpreted.

**Implements.**
- §7.2: `ProcessSpec`, `IProcessRunner.StartCaptured`, `IRunningProcess`, `OutputChunk`, `ProcessExit`, `StopLevel`; §3.5's `IEffects.RunChangingAsync` and the Invocation preview; §3.10's `TextOutput`.
- §7.3: resolve (PATH and PATHEXT from the session environment), arguments (`ArgumentList`; `.cmd` and `.bat` through `cmd.exe` with the post-BatBadBut rule), console (pipes and `CreateNoWindow`), job (suspended start, per-command job under `KillOnParentExit`), completion (root exit plus a bounded drain, lingering report), the output pipeline (decoder, escape stripper, line normaliser), input (the input line, masking, "Waiting for input?"), and the quiet hint.
- §7.6 and D-082 item 2: the Stop ladder. §7.7: `xterminal-bridge ctrl-signal` only.
- §5.5: Stop, `Stop #n`, `Stop All`, Ctrl+C on a focused block and from the input (AQ-77), the second press.
- §6.2 Text view and §6.3: segments of about 500 lines, frame-batched drain, the binary rule, the 64 MB text cap with a spill file.
- §3.8: `Run <program>` is Modifies, so the AI must ask with an Invocation preview (M3 wires the AI; S4 only declares it).
- §10.4: nothing typed into the input line is stored; masked answers are never shown.
- OP-15: the `exitCodes` map with state and label, and the `NN%` progress detector.
- Decisions: D-044, D-065 (the `→` arrow for bare programs and `where`), D-070, D-072, D-073 (`Run`, `Stop`, `Find` are on the approved list), D-081 (CI gates on `windows-latest`), D-082 item 2, D-083 items 1-4, 7, 8, D-089, D-090, D-091. AQ-18, AQ-20 (as superseded by D-082), AQ-21 (no SGR), AQ-60 (lifetime, seam only), AQ-61 (`%NAME%` on the argv chips), AQ-77, AQ-78 (operators).

**Defaults.** As in S2 and S3: where the docs leave a choice open, S4 takes the simplest option that fits the architecture. Each one is Provisional (technical default) and listed in 7.11. Points that touch Accepted text, or that move work between the slices of section 2, are owner questions (7.10).

**Layering.** The rules live in Core; Win32 stays thin (section 2, Windows-only rules).
- **Extensibility** gets the process contract of §7.2, without the members S4 has no caller for (7.2).
- **Core** owns everything that can be tested without Windows: resolving a program, building the command line, decoding, stripping, normalising, segments, the binary rule, completion, the Stop ladder, exit codes, the timers for the hints, and the block's live text. It talks to the operating system through one seam, `IProcessLauncher`, which hands back raw streams and a few calls (start, Ctrl+C, terminate, list the job). Core never references `System.Diagnostics.Process` (the architecture test `Only_platform_windows_starts_processes` stays).
- **Platform.Windows** implements `IProcessLauncher` with `Process`, job objects and the bridge, ported from `spikes/WinProcess/`.
- **`xterminal-bridge`** is a NativeAOT helper exe that only sends Ctrl+C to another console (7.4).
- **Modules** get `Run`, `Find program` and `Stop`. They see only Extensibility: `Run` goes through `ctx.Effects.RunChangingAsync`, `Find program` through `ctx.Processes`, and `Stop` through a block control that only core commands receive, as `Undo` receives the journal (D-091).
- **UI** draws the live text and owns keys and focus. It asks Core whom Ctrl+C would stop, so that rule is tested headless.

**Two parts.**
- **S4a** is headless: Extensibility, Core `Processes/`, the block's live text and hints, the Modules commands, `FakeProcessLauncher`, and the pipeline tests on recorded bytes. It passes every gate alone, on Linux, with no change to Platform.Windows, the UI or App. The desktop app still runs: with no launcher wired, `Run` fails with `core.processes-unavailable` ("Running programs isn't available in this build"), and the block's text shows through the S1 fallback template (`ToText()` of each `TextOutput`).
- **S4b** adds `WindowsProcessLauncher` with jobs, the `xterminal-bridge` project and its publish steps, the Windows-only integration tests (they skip on Linux), the text view, the input line, Stop and Ctrl+C in the UI, App wiring, the UI tests, the flood keystroke harness in `bench/`, and the CI changes. Section 7.8 lists what S4b takes from S4a.

**Checked first (2026-12-15).** I worked in a scratch copy of `master` at `8e1c91c` (SDK 11.0.100, linux-x64):
- **The bridge project builds on Linux.** A `net11.0-windows` exe with `EnableWindowsTargeting`, `PublishAot`, `InvariantGlobalization`, `AllowUnsafeBlocks` and three `LibraryImport`s (the 7.4 recipe), added to `xTerminal.slnx`, builds with `CI=true` in Release with 0 warnings, and `dotnet format --verify-no-changes` passes. `dotnet publish -r win-x64` on Linux fails with "Cross-OS native compilation is not supported", as expected: the NativeAOT exe is published only on `windows-latest` (7.1). The restore for that publish pulls the SDK's implicit `Microsoft.DotNet.ILCompiler` 11.0.0 pack; central package management doesn't need a version for it.
- **The lines of 7.5 interpret** against the golden test registry, with a `Stop` test command (`console.stop`: `BlockRef? Block`, keyword `All`, Modifies) added to it. I read the strip and the canonical text of each line; the probe's filter hid the Enter action and the ids, so those are inferred from the strips, not seen:
  - `Stop #14`, `Stop #12`, `Stop All` and bare `Stop` each get the strip "▸ Stop · #14 · Modifies · Can't be undone · Preview" (or without `#14`, or with `All`), with no diagnostic, and their canonical text is the line itself. `Stop #14 #12` gets "Stop doesn't take '#12'". `Stop process` gets "Block doesn't take 'process'" until S5 adds that kind.
  - `Run npm install "is-number@^7"` shows "▸ Run program · npm · install, is-number@^7"; its canonical text drops the quotes it doesn't need. `Run .\build.cmd Release` and `Run .\missing.cmd` both show a Run program strip with no diagnostic: binding doesn't check that an explicit program path exists, so `Run` must (7.5). `Run dotnet test InSeparateWindow` shows `InSeparateWindow` as the flag in the strip, and its canonical text keeps it. `Run git log | more` gets the `ShellOperators` error, and the strip says "Enter opens the chooser" (AQ-78).
  - `Find program git` shows "▸ Find program · git · ReadOnly". `where git` and `which dotnet` show "where git → Find program git" and "which dotnet → Find program dotnet" from the fixture's teaching row, with "Run where git (runner-up)".
  - `Run echo %PATH%` shows the chip `%PATH%` unexpanded: the binder expands `%NAME%` in path values only, so 7.3 adds it for `Run` arguments.
  - In the golden registry, bare `Run` shows "▸ Run project" and `git status` shows "git status → Status", because those test commands exist there. The M1 registry has neither (7.5, owner question 1).
- **Not verified here:** anything that runs a process, the command bodies, the Windows launcher and bridge on `windows-latest`, the UI, and the Modules registry with the real `Run`, `Stop` and `Find program`. The probe's scratch code wasn't formatted.

### 7.1 Projects and solution

**S4a** adds no project.
- **`src/XTerminal.Extensibility/Processes.cs`** (new): the types of 7.2. `Effects.cs`, `CommandContext.cs` and `Results.cs` change as listed there.
- **`src/XTerminal.Core/Processes/`** (new folder, namespace `XTerminal.Core.Processes`): the types of 7.3. `Engine/` changes for the block's live text, hints, Stop and the Ctrl+C target.
- **`src/XTerminal.Modules/Core/`:** `Run.cs`, `FindProgram.cs`, and rows in `Packs/core.teaching.jsonc`.
- **`src/XTerminal.Modules/Console/`** (new namespace `XTerminal.Modules.Console`): `ConsoleModule.cs` (module id `console`) and `Stop.cs`. The first of the `console.*` block commands (§9.6, D-075 item 13).
- **`tests/XTerminal.Core.Tests/Fakes/`:**
  - `FakeProcessLauncher.cs`: scripted processes. A script is a list of steps: write bytes to stdout or stderr, wait for a line on stdin, wait for an interrupt, wait for time, exit with a code, leave lingering processes, ignore Ctrl+C. It records every `LaunchRequest`, every Ctrl+C and terminate call, and what was written to stdin.
  - `ManualTimeProvider.cs`: a `TimeProvider` the test advances by hand, so the 3 s, 10 s and 250 ms timers run without waiting. No `Microsoft.Extensions.TimeProvider.Testing` package.
  - Both are source-linked into Modules.Tests, UI.Tests and `bench/XTerminal.Latency`, as `FakeRecycleBin` is.
- **`tests/XTerminal.Core.Tests/Processes/`:** the pipeline tests of 7.7, with their recorded bytes as C# byte arrays in `Recordings.cs` (each one names what it imitates and where the bytes came from: S-02 and S-04 runs, or the program's documented output).
- **`tests/XTerminal.Modules.Tests/Fixtures/FixtureHost.cs`:**
  - `UseProcessLauncher(new FakeProcessLauncher())` and the session environment `PATH=C:\Tools;C:\Windows\System32`, `PATHEXT=.COM;.EXE;.BAT;.CMD`.
  - Tool files outside Here, so no S1-S3 listing changes: `C:\Tools\git.exe`, `C:\Tools\dotnet.exe`, `C:\Tools\npm.cmd`, `C:\Windows\System32\cmd.exe`, `C:\Windows\System32\where.exe`.
  - The fake answers `dotnet watch` with a process that runs until stopped, for the XT0105 setup (7.5).
- **`tests/XTerminal.Modules.Tests/RegistryValidationTests.cs`:** `ModuleOf` learns `.Console` → `console`; the registered-ids test lists 19 ids; the XT0105 setup adds `Run dotnet watch`.
- `CHANGELOG.md`: one entry for slice 4, shared with S4b.

**S4b** adds one project.
- **`src/XTerminal.Helpers/XTerminal.Helpers.csproj`** (new; Provisional (technical default) name). The one helper project of §2.2 ("one project published twice"); S4 publishes it once, as `xterminal-bridge`, and S7 adds the askpass mode and the second publish.
  - `OutputType` Exe, `TargetFramework` `net11.0-windows`, `EnableWindowsTargeting`, `AssemblyName` `xterminal-bridge`, `PublishAot`, `InvariantGlobalization`, `UseSystemResourceKeys`, `AllowUnsafeBlocks`. No project or package references.
  - `Program.cs` (the `ctrl-signal` mode, 7.4) and `BridgeExitCodes.cs`, which Platform.Windows source-links (§2.2: "a source-linked message file with the app, not an assembly").
  - On Linux and in a plain `dotnet build` it builds as IL, like Platform.Windows (checked above). On `windows-latest`, `dotnet publish src/XTerminal.Helpers -c Release -r win-x64 -o artifacts/helpers` makes the NativeAOT exe.
- **`src/XTerminal.Platform.Windows/`:** `WindowsProcessLauncher.cs`, `JobObject.cs`, `BridgeClient.cs`, `WindowsCodePages.cs` (`Oem`, beside S3's `Ansi`), and their `LibraryImport`s in `Native.cs` (7.4).
- **`tests/XTerminal.Platform.Windows.Tests/`:** `ProcessLauncherTests.cs`, `StopTests.cs`, `BridgeTests.cs`, `CodePageTests.cs` (7.7), and a small console program `tests/XTerminal.Platform.Windows.Tests.Child/` (port of `spikes/WinProcess/Child`) that the tests start: it prints, prompts, ignores or obeys Ctrl+C (`signal` obeys only Ctrl+C and never reads its input, as a dev server), starts grandchildren (`tree` first prints its own `IsProcessInJob`), and runs `start`.
- **`src/XTerminal.UI/Views/TextOutputView.cs`** (the text view), `Views/InputLine.axaml` (the input line under a block), and changes to `ConsoleView` and `BlockViewModel` (7.6).
- **`src/XTerminal.App/XTerminalApplication.cs`:** `UseProcessLauncher(new WindowsProcessLauncher(bridgePath))` on Windows.
- **`bench/XTerminal.Latency/`:** the `--flood` part (7.6, 7.7).
- **`build/publish.ps1`:** publishes `xterminal-bridge.exe` next to `xTerminal.exe`. **`build/publish.sh`** skips it with a note (NativeAOT can't cross-compile to Windows).
- **`.github/workflows/ci.yml`:** on `windows-latest`, publish the bridge before the tests and set `XTERMINAL_BRIDGE` to it; the bridge test loop runs there (7.7). The installer job takes the bridge from `publish.ps1`. `bench.yml` runs the flood harness nightly.
- **`tests/XTerminal.Architecture.Tests/`:** the helper rules of 7.7.
- **`THIRD-PARTY-NOTICES.md`:** a row for `Microsoft.DotNet.ILCompiler` 11.0.0 (MIT; ships in `xterminal-bridge.exe` as the NativeAOT runtime; implicit with `PublishAot`). It is part of the .NET runtime, so it is GPL-3.0 compatible (D-011). No other package.
- `CHANGELOG.md`: the slice 4 entry covers S4b too.

### 7.2 Public API: `XTerminal.Extensibility` (S4a)

All preview (D-032, AQ-34), with XML docs (CS1591 is enforced here). Shapes follow §7.2 and §3.5. Paths are full-path strings, as S2's effects take them.

```csharp
// Processes.cs (new) — §7.2
public sealed record ProcessSpec(
    string Program, IReadOnlyList<string> Arguments,          // ArgumentList, never a joined string
    string WorkingFolder,                                     // a full path
    IReadOnlyDictionary<string, string?>? Environment = null, // on top of the session environment; null value removes
    Encoding? Encoding = null,                                // stdout, stderr and stdin; null = UTF-8 else OEM (7.3)
    bool AllowInput = false,                                  // true: the block shows the input line
    string? Purpose = null);                                  // shown in the Invocation preview and the block header

public interface IProcessRunner
{
    /// Every file a program name would start, in search order (PATH × PATHEXT, or the explicit path). The first one is
    /// what Run starts. Empty when nothing matches. Read-only: runs in Preview too.
    ValueTask<IReadOnlyList<string>> FindProgramAsync(string program, string workingFolder, CancellationToken ct);

    /// Starts a program with the text pipeline. For ReadOnly work; changing work goes through IEffects.RunChangingAsync.
    IRunningProcess StartCaptured(ProcessSpec spec, CancellationToken ct);
    // QueryAsync (machine runs, first used by M2's git wrappers) and RunInSeparateWindowAsync (S5) join later.
}

public interface IRunningProcess : IAsyncDisposable
{
    int ProcessId { get; }
    IAsyncEnumerable<OutputChunk> Output { get; }      // normalised text events, in arrival order, both streams
    ValueTask WriteLineAsync(string line, bool secret = false);   // adds the newline (\r\n in S4; profiles in S5)
    ValueTask CloseInputAsync();
    ValueTask StopAsync(StopLevel level);
    Task<ProcessExit> Exited { get; }                  // after root exit and the drain (7.3)
    // RawStandardOutput (PipeReader) joins with the first byte-parsing wrapper (M2).
}
// ProcessSpec.Encoding must write CR and LF as those single bytes (UTF-8 and the code pages do); UTF-16 and UTF-32 are
// refused before anything starts, with core.unsupported-encoding, because the pipeline splits lines before it decodes (7.3).
// StartCaptured in a Preview pass of a command that isn't ReadOnly throws core.preview-run: a changing command's program
// runs through IEffects.RunChangingAsync, which previews it (§3.5, AGENTS.md rule 4).

/// One press of Stop sends Graceful and Interrupt together (D-082 item 2); Kill is the second press or the 3 s deadline.
public enum StopLevel { Graceful, Interrupt, Kill }   // close input | Ctrl+C to the program's console | end the job

public enum OutputStream { Stdout, Stderr, Input }    // Input: the echo of a line typed into the input line

public enum OutputChunkKind
{
    Line,      // a finished line (its end removed)
    Partial,   // the open line so far; replaces the previous Partial of the same stream (progress bars, prompts)
}

public sealed record OutputChunk(OutputStream Stream, OutputChunkKind Kind, string Text);

public enum ProcessOutcome { Succeeded, Warnings, Failed, Stopped, ForceStopped, Previewed }

public sealed record LingeringProcess(int ProcessId, string Name);

public sealed record ProcessExit(
    int ExitCode, ProcessOutcome Outcome,
    string? Label,                                   // "Files copied", "Crashed (access violation)", null
    TimeSpan Duration,
    IReadOnlyList<LingeringProcess> Lingering)
{
    public string? StopSummary { get; init; }      // "Stopped by Ctrl+C after 2.1 s", or null when nobody stopped it
}

/// A tap on a changing run's output, for wrappers that parse it (M2). The block shows the text either way. Called on the
/// reader thread; an observer that throws is detached and the run goes on.
public interface IProcessObserver
{
    void OnOutput(OutputChunk chunk);
}

// Results.cs (add) — §3.10, §6.2 Text; one item per segment of about 500 lines (D-083 item 8)
public sealed record TextLine(string Text, OutputStream Stream);

public sealed record TextOutput(IReadOnlyList<TextLine> Lines, int FirstLine) : IResultItem
{
    public IReadOnlyList<LinkSpan> Links { get; init; } = [];   // empty until the D-026 detectors (M2)
    public string Key => "text:" + FirstLine;
    public string ToText();                                     // the lines joined with \n; Input lines as ‹text›
}

public sealed record LinkSpan(int Line, int Start, int Length, string Target);

// Results.cs (change) — the Invocation preview (§3.5) and Stop's plan
public enum PlannedChangeKind { Create, Modify, Delete, Move, Run, Stop }

// Effects.cs (add to IEffects) — §3.5
/// Run: starts the program captured and attaches it to the block (live text, input line, Stop), then waits for it.
/// Preview: writes a PlannedChange of kind Run (the Invocation preview) and returns Outcome Previewed.
ValueTask<ProcessExit> RunChangingAsync(ProcessSpec spec, IProcessObserver? observer, CancellationToken cancellationToken);

// CommandContext.cs (add)
public required IProcessRunner Processes { get; init; }
/// The Console's blocks, for Stop. Set only for commands of Provenance.Core (§2.3 rule 1); null otherwise.
public IBlockControl? Blocks { get; init; }

// Blocks.cs (new)
public interface IBlockControl
{
    /// Blocks of this Console that Stop can act on, newest first: running, waiting for input or approval, stopping,
    /// or ended with lingering processes. Never the calling block, and never a Stop block.
    IReadOnlyList<StoppableBlock> Stoppable { get; }

    /// What Stop #n would do to block n, or null when the Console has no block n.
    StoppableBlock? Find(int blockNumber);

    /// One press of Stop on block n (7.3 ladder). Completes when the block has ended or its lingering processes are gone.
    ValueTask<StopResult> StopAsync(int blockNumber, CancellationToken cancellationToken);
}

public enum StopAction { Interrupt, ForceStop, Deny, Cancel, EndLingering, None }

public sealed record StoppableBlock(int BlockNumber, string Text, StopAction NextAction, int LingeringProcesses);

public sealed record StopResult(int BlockNumber, string Text, StopAction Action, string Summary);  // "Stopped by Ctrl+C after 0.1 s"
```

**Not shipped in S4.** `QueryAsync` and `MachineRun` (M2's first machine-format wrapper), `RawStandardOutput` (M2; `PipeReader` is in the shared framework, so it needs no package when it comes), `RunInSeparateWindowAsync` (S5). The interfaces are preview, so adding members later breaks only the host, which implements them.

**`TextOutput` and §3.10.** §3.10 sketches `TextOutput(Lines, Stream, LinkSpans)`. One segment holds stdout and stderr lines in arrival order, so the stream moves onto each line (`TextLine.Stream`). Stderr is not styled as an error (§7.3).

### 7.3 Core: `XTerminal.Core` (S4a)

Everything here is tested on Linux with `FakeProcessLauncher` and `ManualTimeProvider`. The order follows a run: resolve, launch, read, decode, strip, normalise, show, finish, stop.

**The seam** (`Processes/IProcessLauncher.cs`, public so Platform.Windows implements it):

```csharp
public interface IProcessLauncher
{
    /// Starts the process suspended, puts it in its own job, then resumes it (7.4). Never runs a process outside a job.
    /// Throws ProcessLaunchException(Win32Error, message) when it can't.
    ILaunchedProcess Launch(LaunchRequest request);
}

public sealed record LaunchRequest(
    string FileName,
    IReadOnlyList<string> ArgumentList,          // used when RawArguments is null
    string? RawArguments,                        // the whole cmd.exe command line for .cmd and .bat (D-083 item 1)
    string WorkingFolder,
    IReadOnlyDictionary<string, string> Environment,   // the complete block, not a delta
    ProcessLifetime Lifetime = ProcessLifetime.Attached);

public enum ProcessLifetime { Attached }         // Detached and Separate arrive with S5's profiles (AQ-60)

public interface ILaunchedProcess : IDisposable  // Dispose closes handles; it never kills (lingering programs live on)
{
    int ProcessId { get; }
    Stream StandardInput { get; }
    Stream StandardOutput { get; }               // raw bytes
    Stream StandardError { get; }
    int ConsoleCodePage { get; }                 // the OEM code page of the child's console, for the decoder
    Task<int> RootExited { get; }                // the root process's exit code
    ValueTask<InterruptResult> InterruptAsync(); // Ctrl+C through xterminal-bridge (§7.7)
    void Terminate();                            // ends the whole job
    IReadOnlyList<LingeringProcess> ListJob();   // processes still in the job, the root excluded
}

public enum InterruptResult { Sent, BridgeMissing, Failed }
```

`NoProcessLauncher` is the default: `Launch` throws `CommandException` `core.processes-unavailable`. `FakeProcessLauncher` (tests) plays scripts.

**Host** (`CommandHostBuilder`, added): `UseProcessLauncher(IProcessLauncher)`, `UseTimeProvider(TimeProvider)` (default `TimeProvider.System`; also drives the hint timers), `UseProcessSettings(ProcessSettings)`. `ProcessSettings` holds the defaults of §7.3 and D-082/D-083 as values, so S12's settings registry can expose them later: drain 250 ms, force-stop after 3 s, "Waiting for input?" after 3 s, quiet hint after 10 s, 500 lines per segment, 64 MB of text per block, 1,048,576 characters per stored line. `DataFolder` gains `BlockCache`: `data\cache\blocks\<run>\`, one folder per xTerminal run (named from the start time and process id), deleted when that run exits, because blocks aren't saved until S13. Only the instance that holds the journal (the one writer, 5.11 item 20) also deletes run folders left unchanged for 24 hours (a crash), so a second instance never loses its files. An instance holds the journal once it has opened the journal file, and starting writes nothing, so in a data folder with no journal yet (no undoable change so far) the clean-up waits for a later start. The runner sets `ctx.Processes` for every command and `ctx.Blocks` for `Provenance.Core` commands.

**Programs** (`Processes/ProgramCache.cs`, `ProgramResolver.cs`). One cache per environment snapshot (PATH and PATHEXT), shared by the Consoles that use it.
- **Listing.** The host lists each PATH folder through `IFileQueries` in the background as soon as it is built. A folder that can't be listed is skipped. Entries that aren't full paths, and empty entries, are skipped: a bare word never runs something from Here (Windows' own search does look in the current folder first).
- **`IsOnPath(word)`** (the S1 seam, now real): Yes, No, or Unknown while the listing runs. Unknown keeps the S1 rule: the program reading joins a chooser that fills in when the listing ends (`CachesChanged`), and Enter never waits or guesses (§4.2). The listing normally ends long before the window shows.
- **Staleness.** A No is checked again by listing PATH anew when it is older than 30 s, so a tool installed a minute ago is found on the next line. S5 adds the change notice and `Refresh environment`.
- **Resolving at run time** reads the disk, not the cache, so a stale cache never runs the wrong file:
  - A value with `\`, `/` or a drive (`.\build.cmd`, `C:\tools\x.exe`) is a path, full or relative to the working folder. Without an extension, PATHEXT is tried in order.
  - A bare word is looked up in each PATH folder in order, and in each folder with each PATHEXT extension in order (`git` → `git.exe`; `npm` → `npm.cmd`). A word that already ends in one of them (`where.exe`) is tried as written first.
  - **Kinds:** `.exe` and `.com` start directly, unless the PE header says the Windows GUI subsystem: such programs (`notepad`, `devenv`) are refused until S5 runs them detached (AQ-60), with `core.windowed-program` "notepad opens its own window; running windowed programs arrives in a later build", and the hint `Open README.md` when an argument names a file (owner question 6). `.cmd` and `.bat` start through `%ComSpec%` (else `%SystemRoot%\System32\cmd.exe`) with `BatchCommandLine`. `.ps1` (an explicit path only, since PATHEXT doesn't hold it) starts through `pwsh.exe -NoProfile -File` when `pwsh` is on PATH, else `powershell.exe -NoProfile -File`. Anything else is refused: `core.not-a-program` "README.md isn't a program", with the hint `Open README.md`.
  - **Not found:** `core.program-not-found` "npm isn't on PATH". When Here holds a match, the hint says `Run .\npm.cmd`.
  - **A UNC working folder with `.cmd` or `.bat`** is refused: `core.unc-batch` "cmd.exe can't run in a network folder (it would run in C:\Windows instead)". The S5 row lists this; S4 takes the plain refusal now because cmd.exe silently changing the folder is unsafe, and S5 adds the separate-window offer (owner question 5).
- `FindProgramAsync` returns every match in that order; `Find program` shows them.

**Command lines** (`Processes/BatchCommandLine.cs`, `WindowsCommandLine.cs`; ported from `spikes/WinProcess/CmdLine.cs`).
- `BatchCommandLine.Build(script, arguments)` gives `/e:ON /v:OFF /d /c ""<script>" <args>"`. Each argument is quoted when it is empty or has a character outside letters, digits and `#$*+-./:?@\_`; inside quotes `"` becomes `\"` with the backslashes before it doubled, and `%` and a CR are prefixed with `%%cd:~,` (the post-BatBadBut rule, D-083 item 1). A newline in an argument is refused: `core.argument-newline` "cmd.exe can't receive a line break in an argument". A script path with `"` or a trailing `\` is refused the same way.
- `WindowsCommandLine.Join(arguments)` is the MSVCRT quoting rule. It is used only to show a command line (previews, the block header) and in tests that check `Argv.Split(Join(x)) == x`. Launches pass `ArgumentList`.
- **`%NAME%` in `Run` arguments.** `Argv.Split` gains an overload that takes the binder's existing `Expand` (path values, S1) and applies it to the **unquoted** spans of the tail while it splits, so the chips show the expanded values (AQ-61). Inside double quotes `%NAME%` stays literal (language.md, Quoting). An unknown name stays as written. An expanded value is never split again: `%ProgramFiles%\x` stays one argument. As for path values, the binding holds the expanded text, so canonical text and history store it, after §10.4's redaction patterns (owner question 8). `$env:NAME` and a leading `~` keep their S1 warning.

**Environment** (`Processes/ProcessEnvironment.cs`). A launch gets the session environment (`ISessionSnapshot.Environment`), then `ProcessSpec.Environment` on top (a null value removes a name), then `NO_COLOR=1`. Nothing else in S4: `TERM` and `FORCE_COLOR` are never set, and the per-program variables of §7.5 (`GIT_PAGER`, `GIT_TERMINAL_PROMPT`, `PYTHONUTF8`, …) arrive with S5's profiles.

**Reading.** `CapturedRun` (`Processes/CapturedRun.cs`, implements `IRunningProcess`) starts one long-running reader per stream (`TaskCreationOptions.LongRunning`, 16 KB reads). Each stream has its own pipeline, and both feed one ordered channel of `OutputChunk`s, so stdout and stderr lines interleave in arrival order.

**The pipeline per stream** (§7.3: decoder, then stripper, then normaliser):
1. **`OutputDecoder`.** It splits raw bytes at LF and CR (0x0A and 0x0D are never part of a multi-byte character in UTF-8 or in the OEM code pages), so a CR-only progress stream (`git clone`, spinners) is decoded piece by piece. An open unit over 64 KB is passed on in pieces cut at a character boundary. Each finished unit is decoded **on its own**: with `ProcessSpec.Encoding` when given; else as UTF-8 when the bytes are valid UTF-8 (`TextFileCodec.IsValidUtf8`); else with the launcher's `ConsoleCodePage` (D-083 item 2). The open line (no LF yet) is decoded by the same rule, with a cut UTF-8 sequence at its end treated as valid, and decoded again when it finishes. Per line, because one stream can mix both: `cmd /c` scripts call git (UTF-8) and `dir` (OEM). Owner question 3.
2. **`EscapeStripper`** works on characters, after decoding, with state kept across reads. It removes whole: CSI (`ESC [` to a final character `@`-`~`), OSC (`ESC ]` to BEL or `ESC \`), DCS, SOS, PM and APC (`ESC P`, `ESC X`, `ESC ^`, `ESC _` to `ESC \`), and two-character and intermediate forms (`ESC` + characters `0x20`-`0x2F` + a final character). The C1 forms (U+009B CSI, U+009D OSC, U+0090 DCS, U+0098 SOS, U+009E PM, U+009F APC) are removed the same way, and other C1 characters are dropped. CAN and SUB end a sequence. An unterminated string ends after 4,096 characters and the rest is text again, so a stray `ESC ]` can't swallow a build log. OEM bytes `0x80`-`0x9F` decode to letters (`Ç`, `ü`), not C1, so stripping after decoding never eats them. Nothing is interpreted: colours, cursor moves, titles, hyperlinks and progress sequences are all just removed (D-044, AQ-21).
3. **`LineNormaliser`.** CRLF and LF end a line. A lone CR means the next text replaces the line (progress bars). A CR at the end of a read waits for the next character, so a CRLF split across two reads is still one line end. BS deletes one character of the open line. TAB stays. Other C0 characters (NUL, BEL, VT, FF, …) are dropped. A line over 1,048,576 characters is cut there and continues as a new line. It emits `Line` for each finished line and one `Partial` per read when the open line changed. At the end of the stream, a non-empty open line becomes a `Line`.

**Binary output** (`Processes/BinaryDetector.cs`, §6.3 with D-083 item 2's counting rule). Per stream: a NUL in the first 8,000 bytes, or control bytes other than CR, LF, TAB, BS and ESC above 1% of the first 8,000 bytes (or of the whole stream, if it ends sooner), make the stream binary. Invalid UTF-8 doesn't count. From then on its bytes, including the first 8,000, go to `BlockCache\<console>-<block>-stdout.bin` (or `-stderr.bin`) and are not decoded. Text already shown stays. The cache file stops at 64 MB; later bytes are only counted. When the stream ends, the block gets the message "Binary output, 1.2 MB" with the action **Save to file…** (S4b), which copies the cache file where the user chooses (§6.3; over the cap, "the first 64 MB can be saved"). With no data folder (tests), the bytes are only counted and there is no action.

**The block's live text** (`Engine/BlockText.cs`; `IBlock.Text`). The text is the queue between the process host and the UI, and it is bounded.
- **Segments.** Finished lines go into the open segment. It closes when it holds 500 lines, when the command writes another item to the block (a message), or when the run ends. A closed segment is appended to the block's `ResultBuffer` as one `TextOutput` item (`FirstLine` counts from 0 across the block). So the S1 fallback template, `Copy #n` (S8) and the item count see segments as items.
- **Open state.** `IBlockText` holds the open segment's lines, the current `Partial` of each stream, a `Version` that grows on every change, and a `Changed` event raised at most once per change burst. The UI reads a snapshot when it draws (7.6).
- **Typed input.** A line sent from the input line is added as a `TextLine` with `OutputStream.Input`, shown as `‹yes›`; a masked one as `‹hidden›`. Input lines are never written to history, logs or the journal (§10.4), and S13 must leave them out when blocks are saved.
- **The cap.** After 64 MB of text (counted as UTF-8), lines go to `BlockCache\<console>-<block>.txt` instead, and the block shows the `LinkItem` "Output continues in a file (12 MB so far)" whose action is `Open`. S7 replaces it with "Open full output" in the Editor. The 200k-item cap of §6.3 can't be reached first: 64 MB is at most about 130,000 segments.

**Hints** (the run's hint timer in `Processes/CapturedRun.cs`; `BlockHint` in `Engine/BlockText.cs`; `IBlock.Hint`, `HintChanged`). Timers run on the host's `TimeProvider`.
- **"Waiting for input?"** When a running process has had no output for 3 s and a stream has a non-empty open line, the block enters **NeedsInput** with the hint `WaitingForInput`. Output, or a line sent to it, takes it back to Running.
- **Quiet.** No output for 10 s and no open line: the hint `Quiet`, "No output for a while", with the action Stop. The block stays Running, with no pulse or notification, and the hint goes when output arrives (D-083 item 4). S5 adds "Run in separate window" to it.
- **Masking.** `IBlock.InputLine.SuggestMask` is true while the open line matches the words `password`, `passphrase`, `token`, `PIN` or `key` (whole words, case ignored). The UI masks the input line then; the user can also turn masking on or off.

**Completion** (`CapturedRun`, §7.3 Completion).
1. The root process exits. The readers keep going for up to 250 ms (the drain), or until both pipes end.
2. Open lines become `Line`s. The pipeline flushes, and the block's open segment closes.
3. `ListJob()` gives the lingering processes. The block keeps them as `IBlock.Lingering`, writes the message "2 background processes still running: VBCSCompiler, MSBuild. `Stop #12` ends them.", and keeps its Stop action as "End background processes".
4. After the drain the readers keep reading until the pipes close, but drop what they read, so a lingering program never sees a broken pipe and never blocks on a full one.
5. `Exited` completes with the exit code, the outcome, the label, the duration (from start to root exit) and the lingering list.

**Exit codes** (`Processes/ExitCodes.cs`, OP-15). `IProgramProfiles.Find(programPath)` gives a profile with an `exitCodes` map: code → outcome and label. S4 ships `BuiltInProgramProfiles` with one entry, which S5's `programs.json` replaces:
- `robocopy`: 0 Succeeded "No files copied"; 1 Succeeded "Files copied"; 2 Succeeded "Extra files found"; 3 Succeeded "Files copied, extra files found"; 4-7 Warnings "Mismatches found"; 8 and above Failed "Some copies failed".
- Every other program: 0 Succeeded, anything else Failed "Exit code N".
- Windows status codes get a label for every program: `0xC0000005` "Crashed (access violation)", `0xC00000FD` "Crashed (stack overflow)", `0xC0000409` "Crashed (fail-fast)", `0xC0000135` "A DLL it needs wasn't found", `0xC0000142` "Couldn't start (DLL initialisation failed)", `0xC000013A` "Interrupted by Ctrl+C". They show in hex: codes from `0xC0000000` to `0xEFFFFFFF` ("Exit code 0xC0000005: Crashed (access violation)"); other codes, -1 included, in decimal. `Run` repeats Core's `ExitCodes.Format` rule, since modules see only Extensibility. A Failed run's error has the code `core.exit-code`.
- A run stopped by the user is **Stopped** or **ForceStopped** whatever its exit code, and its block ends **Cancelled**: "Stopped by Ctrl+C after 2.1 s" or "Force-stopped after 3 s".

**The `NN%` detector** (`Processes/PercentProgress.cs`, OP-15). When a line has been rewritten by CR at least once and its text ends in a number from 0 to 100 followed by `%` (spaces allowed), that number is the block's progress (`IBlock.Progress`, the S2 bar). A finished line or the end of the run clears it. A line written once ("Coverage: 85%") never counts. It is on for every program; S5's profiles may turn it off.

**The Stop ladder** (`Processes/StopLadder.cs`; §7.6 and D-082 item 2). A pure state machine with the time passed in, tested without threads.

| State | Event | Actions | Next state |
| --- | --- | --- | --- |
| Running (or NeedsInput) | Stop (first press) | Close stdin **and** `InterruptAsync()`, at the same time; start the 3 s deadline; the block shows "Stopping… [Force stop]" | Stopping |
| Stopping | `InterruptAsync` returns `BridgeMissing` or `Failed` | `Terminate()` at once; the summary says why ("Ctrl+C couldn't be sent") | Killing |
| Stopping | Stop (second press), or the deadline | `Terminate()` | Killing |
| Stopping or Killing | The root exits | After the drain, `Terminate()` again if the job isn't empty: the user asked to stop, so lingering processes end too | Done: Stopped, or ForceStopped after `Terminate()` |
| Done with lingering processes | Stop | `Terminate()` | Done, no lingering |

**Blocks without a process.** Stop on a block that runs in-process cancels its token (as in S1-S3). On AwaitingApproval it answers No (Denied, S2). On Pending it cancels before start. A second Stop on an in-process block does nothing more in S4; §5.5's "Abandon" after 5 s waits for S8.

**Effects.** `Effects.RunChangingAsync(spec, observer, ct)` (Core):
- **Preview:** it resolves the program (resolution errors are the same as in a run), then writes `PlannedChange(Run, <program path>, "git commit -F msg.txt in C:\src\app · sets NO_COLOR")` and returns `ProcessExit(0, Previewed, …)`. This is §3.5's Invocation preview. The digest covers the program path, the arguments, the working folder and the variable names, so a changed command line asks again.
- **Run:** it resolves, builds the `LaunchRequest`, launches, attaches the `CapturedRun` to the calling block (live text, input, hints, ladder), passes each chunk to `observer`, and returns `Exited`. A cancelled `ct` (the block's Stop) is a ladder press, never an immediate kill.
- `ProcessRunner.StartCaptured` (Core) is the same pipeline for ReadOnly work. It attaches to the calling block too, so Stop works on it; the caller reads `Output` (S4 has no such caller; the tests do).

**Engine changes.**
- `IBlock` gains `Text` (`IBlockText`), `InputLine` (`IBlockInput`: `IsOpen`, `SuggestMask`, `WriteLineAsync(text, secret)`, `CloseAsync()`; `IBlock.Input` is S1's typed line), `Hint` and `HintChanged`, `Lingering`, and `NextStopAction` (the label of the Stop button). `Stop()` becomes one ladder press; the S1-S3 behaviour stays for in-process blocks.
- **Locks.** A reader thread holds the run's lock while it hands output to the block, which takes the block's write lock and then its state lock. So the block never calls into its run while it holds its own lock: `Lingering` and `NextStopAction` read the run first, then ask it. The reader keeps reading when a step of the pipeline or a handler throws (it drops what follows, so the program never blocks on a full pipe), and the timers' callbacks catch everything.
- **The deadline.** Its timer starts in the same locked step as the first press, so a run that reads as Stopping always has its clock running. A real timer can fire a few milliseconds before its time by the clock; when the deadline's timer fires early, it is set again for the time left, so the force-stop always comes. A token's cancel (`RequestStop`) checks and presses in one step too, so it and a user's Stop arriving together are one press.
- `ISession.InputStopTarget`: the block that Ctrl+C from the input would stop (AQ-77): the newest block started from this Console's input by the user (not an action or a Stop block) whose `NextStopAction` isn't None. The UI shows it and calls `Stop()` on it (7.6). `ISession.StopAllAsync()` serves `Stop All` and closing.
- The states NeedsInput and Stopping are now used. Cancelled gets the stop summaries above.
- The block header shows the command line as it will run (`npm.cmd install is-number@^7` in `C:\src\app`), from `WindowsCommandLine.Join`.

### 7.4 Platform.Windows and the bridge helper (S4b)

Thin adapters, ported from `spikes/WinProcess/`. Every rule they could hold is already in Core.

**`WindowsProcessLauncher : IProcessLauncher`** (`WindowsProcessLauncher.cs`; from `CapturedRun.StartDotNet` and `JobObject.cs`).
1. `ProcessStartInfo`: `FileName`, `WorkingDirectory`, `UseShellExecute = false`, `CreateNoWindow = true` (each child gets its own invisible console, which xTerminal never reads), all three streams redirected and read as raw bytes (`BaseStream`), the environment cleared and filled from the request, `ArgumentList` or, for `.cmd` and `.bat`, `Arguments` = `RawArguments`. `StartSuspended = true` and `KillOnParentExit = true` (.NET 11; the app-level crash backstop).
2. `Process.Start`, then `JobObject.Create()` (no `KILL_ON_JOB_CLOSE`), then `AssignProcessToJobObject`, then `SafeProcessHandle.Resume()`. The per-command job nests under the backstop job. If the assignment fails, the suspended process is terminated and `Launch` throws: a process never runs outside its job.
3. `ConsoleCodePage` = `GetOEMCP()`: a new console starts with the system OEM code page.
4. `RootExited` = `WaitForExitAsync`, then `ExitCode`.
5. `InterruptAsync` → `BridgeClient` (below). It first checks `IsProcessInJob(root, job)`, so the bridge is only ever pointed at a process of this job (§7.7).
6. `Terminate()` = `TerminateJobObject(job, 1)`. It is idempotent.
7. `ListJob()` = `JobObjectBasicProcessIdList` without the root's id, each named from `Process.GetProcessById(id).ProcessName` (a process that is already gone is skipped).
8. `Dispose` closes the job and process handles. With no `KILL_ON_JOB_CLOSE`, lingering processes keep running; the backstop still ends them when xTerminal exits.
- `Win32Exception` codes become `ProcessLaunchException`: 2 and 3 → `core.program-not-found`; 5 → `core.access-denied`; the bad-image errors 11, 191, 193 (`ERROR_BAD_EXE_FORMAT`) and 216 → `core.not-a-program`; 740 (`ERROR_ELEVATION_REQUIRED`) → `core.needs-elevation` "This program asks to run as administrator; that arrives in a later build" (the elevated helper, D-052, M4); others through the S2 `IFileErrorExplainer`.
- **Lifetime.** Only `Attached` exists. Detached and separate-window launches (breakaway from the backstop, a separate non-killing job, AQ-60) are S5; the request record already carries `Lifetime`.

**`BridgeClient`** (`BridgeClient.cs`). It starts `xterminal-bridge.exe ctrl-signal <pid>` with `CreateProcessW` and `DETACHED_PROCESS | CREATE_NO_WINDOW` (`LibraryImport`; `Process.Start` can't create a process with no console), outside the job, waits up to 2 s, and maps the exit code: 0 → `Sent`; no file → `BridgeMissing`; anything else, or no exit in 2 s → `Failed` (logged with the code). The bridge is found next to `xTerminal.exe`, else at `XTERMINAL_BRIDGE` (development and CI). When it is missing, Stop still works through the job, and the Console shows once: "xterminal-bridge.exe is missing, so Stop ends programs at once instead of sending Ctrl+C".

**`xterminal-bridge`** (`src/XTerminal.Helpers/Program.cs`). The exact §7.7 recipe, as the triage asks (§3 process host): no early `FreeConsole`, and the exit code is the failure channel.

```csharp
// xterminal-bridge ctrl-signal <pid>
if (!OperatingSystem.IsWindows()) return BridgeExitCodes.NotWindows;            // 3
if (args is not ["ctrl-signal", var text] || !uint.TryParse(text, out uint pid)) return BridgeExitCodes.BadArguments; // 2
if (!AttachConsole(pid)) return BridgeExitCodes.AttachFailed;                   // 10 (started DETACHED, so it has no console)
SetConsoleCtrlHandler(null, true);                                               // the bridge ignores the Ctrl+C it sends
return GenerateConsoleCtrlEvent(CTRL_C_EVENT, 0) ? BridgeExitCodes.Sent : BridgeExitCodes.SendFailed;  // 0 or 11
```

- No other mode in S4: `edit` and `hold` are S7 and S5, askpass is S7, `mcp` is after v1.
- **Its own P/Invoke.** §2.2 keeps Win32 P/Invoke in Platform.Windows. The helper is the other place by necessity: §7.7's recipe runs `AttachConsole` in a separate process, and an exe of its own (§2.2 code X) loads nothing from the app. The architecture tests keep the rule for every assembly the app loads.
- It builds as IL everywhere (`dotnet build`), and as NativeAOT only with `dotnet publish -r win-x64` on Windows (checked: Linux refuses the cross-OS publish).
- **Publishing.** `build/publish.ps1` runs `dotnet publish src/XTerminal.Helpers -c Release -r win-x64` into the app's publish folder, so the installer packs `xterminal-bridge.exe` next to `xTerminal.exe` and the smoke test checks it is there. `build/publish.sh` prints "xterminal-bridge.exe is published on Windows only (NativeAOT)" and goes on. Helpers are unsigned until D-042's signing; D-083 item 10's Smart App Control check covers it before the first public release.

**`WindowsCodePages`** has `Oem` (`GetOEMCP`) beside S3's `Ansi` (`GetACP`).

### 7.5 Modules: `XTerminal.Modules` (S4a)

Every word is on the approved list (D-073) and every reading is in §9.6: `Run` (a program word or an executable path), `Find` (kind `program`) and `Stop` (BlockRef, keyword `All`). The ids and parameter names are those of the golden fixture (`TestCommands.cs`) and §7.8, and D-075 item 13 accepted `core.run-program` and the `console.*` block commands. `InSeparateWindow` is the fixture's option name (§7.2, a whole PascalCase phrase). No new option. Each command writes `Safety` out (XT0105).

| Line | Id | Parameters (type) | Options | Safety, Traits |
| --- | --- | --- | --- | --- |
| `Run [program] <program> [arguments…]` | `core.run-program` (Kind `program`, optional) | `Program` (`ProgramRef`, position 0), `Arguments` (`[RawTail]`, `IReadOnlyList<string>`) | `InSeparateWindow` (refused until S5) | Modifies, `Reversible.Never`; ExternalProcess, LongRunning |
| `Find program <name>` | `core.find-program` | `Program` (`ProgramRef`, position 0) | none | ReadOnly |
| `Stop [#n]`, `Stop All` | `console.stop` | `Block` (`BlockRef?`, position 0) | keyword `All` | Modifies, `Reversible.Never` |

**Examples** (`[Example]`, default words, each with its expected id; XT0107):

| Command | Examples |
| --- | --- |
| `Run` | `Run dotnet build` (first, so XT0105 previews it), `Run git status`, `Run npm install "is-number@^7"`, `Run .\build.cmd Release` |
| `Find program` | `Find program git`, `Find program dotnet` |
| `Stop` | `Stop All` (first), `Stop #1` |

**Behaviour.**
- **`Run`** (`Modules/Core/Run.cs`):
  1. `InSeparateWindow` → `core.not-yet` "Running in a separate window arrives in a later build" (S5). Declared now so the word never reaches a program as an argument.
  2. `FindProgramAsync(Program, Here)`. None → `core.program-not-found`, with the `Run .\x.cmd` hint when Here has a match.
  3. `ProcessSpec(path, Arguments, Here, AllowInput: true)`; the arguments are already `%NAME%`-expanded by binding.
  4. `await ctx.Effects.RunChangingAsync(spec, null, ct)`.
  5. The outcome becomes the block's: Succeeded → summary "Exit code 0 · 4.2 s" (with the label when there is one: "Files copied · exit code 1 · 2 s"); Warnings → a warning message with the label; Failed → an `ErrorItem` "Exit code 1" (the block ends Failed); Stopped and ForceStopped → Cancelled with the stop summary; Previewed → nothing more (the plan holds the Invocation preview).
  6. A bare program line (`git status`, `dotnet build`) is the S1 resolver's program reading of this command, with the arrow "git status → Run git status" (D-065). Nothing new is needed.
  7. **Bare `Run`** reads as `core.run-program` with `MissingArgument` ("Run needs Program."), since the M1 registry has no `project.run-project`. `Run project app` gets no reading. Both stay so until M2's .NET module (owner question 1).
- **`Find program`** (`Modules/Core/FindProgram.cs`): every match from `FindProgramAsync`, as `FileEntry` items from `ctx.Files.GetAsync` (the S3 file list view), in search order. The summary names the one that runs: "git runs C:\Program Files\Git\cmd\git.exe (2 on PATH)". None → `core.program-not-found`. It never starts anything.
- **`Stop`** (`Modules/Console/Stop.cs`, class `StopBlock`), through `ctx.Blocks`:
  - `Stop #n`: `Find(n)`. A range (`Stop #1-#2`) or another Console's block (`Stop Logs#1`) binds, but Stop takes one block of this Console: `console.no-block` "Stop takes one block of this Console, not #1-#2: `Stop #14` or `Stop All`". `Undo` refuses them the same way, with `undo.not-undoable`. No block n → `console.no-block` "There's no block #20". `NextAction` None → `console.not-running` "#12 isn't running". Preview → `PlannedChange(Stop, "#14 npm run dev", "Ctrl+C, then force-stop after 3 s")` (or "force-stop", "end 2 background processes", "answer No", "cancel"). Run → `StopAsync(n)`, summary "Stopped #14 npm run dev by Ctrl+C after 0.1 s".
  - `Stop All`: every `Stoppable` block at once. None → the message "Nothing is running" (Succeeded).
  - Bare `Stop` → `console.stop-which` "Stop needs a block: `Stop #14` (npm run dev) or `Stop All`", naming up to three stoppable blocks, or "Nothing is running" when there are none. It doesn't guess, even with one running block (as bare `Navigate`, D-089 item 3).
  - A Stop block never targets itself or another Stop block. Stop isn't `SessionState`, so it runs at once beside the blocks it stops.
  - `ctx.Blocks` is null for anything but `Provenance.Core`, so a plugin can't stop blocks; `Stop` throws if it is missing (as `Undo` does).
- **Error codes** (new): `core.processes-unavailable`, `core.program-not-found`, `core.not-a-program`, `core.windowed-program`, `core.unc-batch`, `core.argument-newline`, `core.access-denied`, `core.needs-elevation`, `core.launch-failed`, `core.not-yet`, `core.exit-code`, `core.unsupported-encoding`, `core.preview-run`, `console.no-block`, `console.not-running`, `console.stop-which`.
- **Spelling packs.** `core.teaching.jsonc` gains `which|where {Program}` and `Get-Command|gcm {Program}` → `core.find-program` (arrow always). `where git` then reads "where git → Find program git", with `Run where git` as the runner-up (checked in the golden registry). `taskkill` and `kill` wait for `Stop process` (S5). §9.6's spellings of the words (`Execute`, `Exec`, `Rerun`, `Restart`, `Retry`, `Repeat` for `Run`; `Kill` for `Stop`) wait for S9, as section 6 says for its synonyms. The Files pack's comment about `which|where` goes.
- **Registration.** `CoreModule` adds `Run` and `FindProgram`. The new `ConsoleModule` (`ModuleInfo("console", …)`) adds `Stop`; App registers it with `Provenance.Core`. The registry has 19 commands.
- **XT0105 setup.** `Stop All` previews only when something runs. `FixtureHost.RunAsync` waits for a block to end, so the setup can't use it for a program that runs until stopped. A new `FixtureHost.StartAsync(host, session, line, token)` starts the line and returns once the block is Running. The setup calls it for `Run dotnet watch` (which the fake keeps running) after `Create checkpoint "before cleanup"` and `Create folder seeded`, and the test ends with `session.StopAllAsync()` before the host is disposed (the fake obeys Ctrl+C). `Run dotnet build`'s preview resolves `C:\Tools\dotnet.exe` from the fixture's PATH and changes no file.

### 7.6 UI and App (S4b)

**Text view** (`Views/TextOutputView.cs`; port of `spikes/LIST-UI` `TextLinesView`). A custom control that draws only its visible lines, one `TextLayout` per line, in the monospace theme font.
- One view per segment: each `TextOutput` item is one list item of the block (D-083 item 8), and the open segment is the last one. Height = lines × line height; no scroll region inside the block (the region is the documented fallback, not built). Block virtualization and follow mode are S8.
- Lines over 10,000 characters show cut, with "line truncated, show full" (§6.2), which expands that one line.
- Stdout and stderr look the same (§7.3). Input lines (`‹yes›`, `‹hidden›`) use the muted token. Partial lines draw after the open segment's lines.
- Selection by mouse and Shift+arrows, over lines and segments; Ctrl+C with a selection copies (§5.5 row 1). Automation: the view's name is "Output of #14", and each line is readable through the text pattern.
- **Frame-batched drain** (D-083 item 7, triage miss 6). `IBlockText.Changed` (any thread) sets a dirty flag and, if no frame is requested, calls `TopLevel.RequestAnimationFrame`. The frame callback reads one snapshot per block, adds the closed segments as items, and invalidates the open segment. When nothing changed, no frame is requested, so an idle Console draws nothing (the miss 6 fix). This replaces S1's `Dispatcher.Post(Background)` drain for text; items keep their coalesced burst.
- New theme tokens: `Xt.OutputInput`, `Xt.Hint`.

**Input line** (`Views/InputLine.axaml`). Under a block whose `InputLine.IsOpen` is true:
- A `TextBox`. Enter sends the line (`WriteLineAsync`) and clears the box and its undo stack. Nothing typed is kept (§10.4).
- A "Hide what I type" toggle. It turns on when `SuggestMask` turns true and the user hasn't turned it off for this block; masked text shows as `•`, is sent with `secret: true`, and echoes `‹hidden›`.
- "Close input" sends end of input (`CloseAsync`).
- Automation names carry the block: "Close input for #14", "Hide what I type for #14"; the quiet hint's Stop button is "Stop #14", as the header's is.
- Focus moves to it on its own only when its block enters NeedsInput, is the session's `InputStopTarget`, and the Console input is empty. Esc goes back to the Console input. Automation name: "Input for #14 npm init".

**Hints and Stop.**
- NeedsInput shows "Waiting for input?" above the input line. The quiet hint shows "No output for a while · Stop" under the text; S5 adds "Run in separate window".
- The block header has a Stop button while `NextStopAction` isn't None. Its label follows the action: "Stop", "Force stop" (Stopping), "End background processes" (lingering). It calls `IBlock.Stop()`. Stop becomes visible within 300 ms of the press (§10.6).
- The lingering message and the binary message's "Save to file…" (a save dialog that copies the cache file) show as items.

**Ctrl+C** (`ConsoleView`, §5.5 and AQ-77). In order:
1. A selection in the focused element (text view, item list, input) → copy.
2. Focus inside a block → `Stop()` on that block, if it can be stopped; else nothing.
3. Focus in the Console input, empty or unchanged since recall → `Stop()` on `ISession.InputStopTarget`. S4 has no history recall (S8), so it checks for an empty input; "unchanged since recall" comes with recall. While the input is empty and a target exists, the strip names it beforehand: "Ctrl+C stops #14 npm run dev".
4. Focus in the Console input, holding typed text → the first press focuses the target block and shows "Ctrl+C again stops npm run dev"; the text stays. The second press is rule 2.
5. Ctrl+C or Stop on a Stopping block is the ladder's second press (force-stop).

**App.**
- On Windows: `UseProcessLauncher(new WindowsProcessLauncher())`, whose `BridgeClient` is found by `BridgeClient.Find()`. Elsewhere nothing, so `Run` gives `core.processes-unavailable`.
- `.AddModule(new ConsoleModule(), Provenance.Core)`.
- Quitting with running blocks asks "2 blocks are still running. Stop them and quit?" (§5.5); yes → `StopAllAsync`, then quit. Lingering processes end with the app (the backstop).

**Flood keystroke harness** (`bench/XTerminal.Latency`, `--flood`; triage miss 6). It ports `FloodSource`, `FloodDriver` and `KeystrokeProbe` from `spikes/LIST-UI`, but drives the real pipeline: a `FakeProcessLauncher` script writes 50 MB/s of mixed lines (with CR progress and escapes) into a real `CapturedRun` and block, shown by the real `ConsoleView`. While it floods, keystrokes are typed into the Console input and timed from input event to the composition batch that draws them (`RequestCompositionBatchCommitAsync().Rendered`, the M0 proxy). It reports the keystroke median and p99, the longest frame gap, the text queue's high-water mark, the drained MB/s and the working set. Two modes, as in M0: headless (CI, every run) and a real window (`bench.yml` nightly on `windows-latest`, and on the owner's PC). Targets: median < 16 ms (Q9), no frame gap > 100 ms, bounded queue (D-083 item 7).

### 7.7 Tests

**S4a: `tests/XTerminal.Core.Tests/`** (Linux and Windows). The pipeline tests feed recorded bytes in reads of every size from 1 byte up, so state across reads is always tested.

| Test | Checks |
| --- | --- |
| `Batch_command_line_round_trips` (theory) | The S-02 set of 18 arguments (`^`, `%PATH%`, `&`, `\|`, `<x>`, `"`, trailing `\`, empty, spaces, non-ASCII) gives the spike's exact `cmd.exe` line; a newline, a script with `"` or a trailing `\` is refused |
| `Windows_command_line_join_round_trips` (property-style theory) | `Argv.Split(Join(args))` equals `args` for generated arguments |
| `Program_resolution` (theory) | Bare words over PATH × PATHEXT in order; `where.exe` as written; `.\build.cmd` and a relative path without an extension; a non-full PATH entry and an empty one are skipped; Here is never searched for a bare word (and the hint names Here's match); `.ps1` through `pwsh`, else `powershell`; `README.md` → `core.not-a-program`; a GUI-subsystem header → `core.windowed-program`; UNC Here with a `.cmd` → `core.unc-batch` |
| `Program_cache_states` | Unknown while listing, then Yes or No with `CachesChanged`; a No older than 30 s lists again; resolution reads the disk even when the cache is stale |
| `Percent_expansion_in_run_arguments` | `Run echo %USERPROFILE%` binds `C:\Users\demo`; `Run echo "%USERPROFILE%"` keeps `%USERPROFILE%`; an unknown `%NOPE%` stays; a value with spaces stays one argument; `$env:X` keeps its warning; the chip shows the expanded text |
| `Decoder_per_line` (theory) | UTF-8 lines; a CR-only progress stream decoded per piece; a 200 KB line with no line end passed on in pieces; OEM 437 and 850 lines (`dir` output with `é` as `0x82`); a stream mixing both decodes each line right; a UTF-8 character cut by a read; an open line decoded, then decoded again when finished; a profile encoding wins |
| `Escape_stripper` (theory) | SGR colours; cursor moves; OSC title with BEL and with ST; OSC 8 hyperlinks keep their text; DCS; the C1 forms; CAN ends a sequence; a 5,000-character unterminated OSC ends at 4,096 and the text after it shows; every sequence cut at every byte boundary |
| `Line_normaliser` (theory) | CRLF, LF; `\r` progress (`10%\r20%\r100%\n` → one line `100%`); CRLF split across reads; BS; TAB kept; BEL and NUL dropped; a prompt with no newline stays `Partial`; a 1,048,577-character line is cut |
| `Recorded_runs` (theory over `Recordings.cs`) | `dotnet build` with escapes and CR progress, `npm install` with a spinner, `git clone` progress on stderr, a `Password:` prompt, `cmd /c dir` in OEM 850: the exact `Line`/`Partial` sequence each gives |
| `Binary_detection` | A NUL at byte 7,999 → binary; 1.1% control bytes → binary, 0.9% → text; invalid UTF-8 alone → text; the cache file holds every byte from the first; the 64 MB cache cap; no data folder → only counted |
| `Segments` | 1,250 lines → items of 500, 500 and 250 with the right `FirstLine`; a message closes the open segment early; a partial line carries over; `Version` grows; `Changed` coalesces |
| `Text_cap_spills_to_file` | With a small cap in `ProcessSettings`, later lines go to the block's `.txt` cache file and the block shows the link once; the file is flushed every segment's worth of lines, so it keeps up while the program runs |
| `Input_echo_and_masking` | `‹yes›` echo; a secret line echoes `‹hidden›` and never appears in the block, the journal or history; `SuggestMask` for `Password:`, `Enter passphrase:`, `PIN:` and not for `Keyboard layout:` |
| `Hints_with_manual_time` | 3 s silence with an open line → NeedsInput and back to Running on output; 10 s silence with no open line → `Quiet`, state stays Running, cleared by output; quiet never shows while waiting for input |
| `Completion_root_exit_plus_drain` | Root exits while a lingering process holds the pipe: the block ends after 250 ms, not at EOF; output after the drain is read and dropped; the lingering list and message; `Stop #n` afterwards terminates the job |
| `Stop_ladder` (table theory) | Every row of the 7.3 table: close input and Ctrl+C at the same moment; second press → terminate; 3 s → terminate, also when the timer fires early and on the real clock; `BridgeMissing` and `Failed` → terminate at once; the job is terminated after a stopped root exits; the outcomes and summaries |
| `Stop_without_a_process` | In-process → token cancelled; AwaitingApproval → Denied; Pending → Cancelled |
| `Exit_codes` (theory) | 0 and 1 for any program; robocopy 0, 1, 3, 5, 8, 16; `0xC0000005` and `0xC000013A` labels in hex; a stopped run is Cancelled whatever its code |
| `Percent_progress` | `\r 45%` → 45; `Coverage: 85%` written once → nothing; cleared when the line ends; 101% ignored |
| `Run_preview_is_an_invocation_preview` | Preview writes one `PlannedChange(Run, …)` with the program path, the joined arguments, the folder and `NO_COLOR`; the digest changes when an argument does; nothing is launched |
| `Launch_request` | Environment = session + spec + `NO_COLOR=1`, with a spec null removing a name; `.cmd` → ComSpec and `RawArguments`; `.exe` → `ArgumentList`; a launch exception becomes its error code |
| `Input_stop_target` | The newest user block from the input that can be stopped; skips Stop blocks, action blocks and ended blocks; a block with lingering processes counts |
| `Captured_output_order` | Interleaved stdout and stderr writes keep their arrival order in one segment |
| Robustness | An observer that throws is detached and every line still arrives; reading the stoppable blocks while a program floods output never deadlocks; a corrupt PE header offset is not windowed; typed lines use `ProcessSpec.Encoding`; UTF-16 and UTF-32 are refused; `StartCaptured` in a changing command's preview is refused |

**S4a: `tests/XTerminal.Modules.Tests/`:**

| Test | Checks |
| --- | --- |
| Registry validation | XT0101-XT0109 for the three new commands; `ModuleOf` knows `console`; 19 registered ids; XT0105 previews `Run dotnet build` and `Stop All` (with the `StartAsync` setup and the `StopAllAsync` teardown) with no file change; XT0107 runs every example of 7.5 |
| `Run_runs_and_reports` | Through `FakeProcessLauncher`: exit 0 → Succeeded with "Exit code 0"; exit 1 → Failed; robocopy 1 → Succeeded "Files copied"; a stopped run → Cancelled; `InSeparateWindow` → `core.not-yet`; a missing program → `core.program-not-found` with the Here hint |
| `Bare_program_runs_with_the_arrow` | `git status` and `dotnet build` start `core.run-program` with the strip "git status → Run git status"; a cold cache gives the chooser |
| `Bare_run_needs_a_program` | `Run` → `MissingArgument`, Enter doesn't run; `Run project app` gets no reading |
| `Find_program_lists_matches` | `Find program git` → one `FileEntry`; two matches in PATH order; `where git` reads as `Find program git` with the arrow |
| `Stop_commands` | `Stop #3` on a running fake → the ladder, summary; `Stop #1` (ended) → `console.not-running`; `Stop #99` → `console.no-block`; `Stop #1-#2` and `Stop Logs#1` → `console.no-block`; `Stop All` stops two blocks and not itself; bare `Stop` → `console.stop-which` naming them; a plugin-provenance command gets `ctx.Blocks == null`; a running Stop block is never the Ctrl+C target, listed by bare `Stop`, stoppable by `Stop #n`, or pressed by `StopAllAsync` |

**S4b: `tests/XTerminal.Platform.Windows.Tests/`** (Windows only; each test starts with `Assert.SkipUnless(OperatingSystem.IsWindows(), …)`, so they skip on Linux). They run on `windows-latest` in CI (D-081). Tests that need the bridge find it through `XTERMINAL_BRIDGE`; when `CI=true` and it is missing they fail, so CI can't pass by skipping.

| Test | Checks |
| --- | --- |
| `Launch_is_suspended_then_jobbed` | The root is in its job before it runs (the child's `tree` mode reports `IsProcessInJob` on its first line; .NET's startup is slow enough that this can't catch a resume just before the assignment, so the order of the two calls is checked by reading `WindowsProcessLauncher`); a grandchild and a `start /b` child are in the job |
| `Job_cleanup` | `Terminate` ends the root, grandchildren and `start` children; afterwards `ListJob` is empty and no process of the test is left |
| `Stop_visible_under_300_ms` (50 runs) | From Stop to root exit for a child that obeys only Ctrl+C (`signal`: it never reads its input), and one that exits at end of input: p95 < 300 ms (D-083 item 7) |
| `Stop_ignored_ctrl_c_is_forced_in_3_s` | A child that ignores Ctrl+C and input is gone in 3 s + the terminate time |
| `Bridge_exits_0` (100 runs) | `xterminal-bridge ctrl-signal <pid>` exits 0 every time against a fresh child, and the child sees Ctrl+C (triage §3: 50-100 runs, exit code is the failure channel); bad arguments → 2; a dead pid → 10, through `BridgeClient` (started without a console; a bridge with a console of its own fails `AttachConsole` for any pid) |
| `Npm_install_with_caret` | `npm install "is-number@^7" --dry-run` through `npm.cmd` and the batch rule exits 0 (skipped when npm isn't on the runner) |
| `Npm_run_dev_stops` | A `.cmd` that runs a long program that obeys only Ctrl+C (the child's `signal` mode, standing in for `node`) stops with one Stop: no "Terminate batch job (Y/N)?" hang (S-02) |
| `Lingering_and_build_server` (triage miss 9) | `dotnet build-server shutdown` first; then a build of a small project: the block ends at root exit; VBCSCompiler and MSBuild nodes are listed system-wide with their job membership; the report says whether they were in the job and whether they survived the block. The answer goes into §7.3 |
| `Start_window_closes` (triage miss 10, Q7) | A `.cmd` running `start "" cmd /k echo hi`: after `Terminate`, is the new window's host (OpenConsole or Windows Terminal) still there? Recorded either way; the test fails only on a crash. The answer goes into §7.3 and the Stop docs |
| `Code_page_65001` (Q6) | A .NET child and `pwsh` under `cmd /c chcp 65001 >nul & <child>` print 7 non-ASCII names: decoded right or not. Recorded either way; it informs owner question 3 |
| `Oem_and_utf8_decode` | `cmd /c dir` of a folder with `é` decodes through OEM; `git --version` and a UTF-8 child decode as UTF-8 |
| `Launch_errors` | A missing file → `core.program-not-found`; a text file renamed `.exe` → `core.not-a-program` |

**S4b: `tests/XTerminal.UI.Tests/`** (headless):

| Test | Checks |
| --- | --- |
| `Text_view_draws_visible_lines_only` | 10,000 lines in 20 segments: only the visible lines are laid out; a 20,000-character line is cut with the show-full link |
| `Frame_drain_stops_when_idle` | With no change, no animation frame is requested; one change → one frame |
| `Input_line_masks_and_forgets` | A `Password:` partial turns masking on; Enter sends with `secret`; the box and its undo stack are empty after Enter |
| `Ctrl_c_rules` | The five rules of 7.6 in order, with the strip text "Ctrl+C stops #2 …" and "Ctrl+C again stops …" |
| `Stop_button_labels` | "Stop", "Force stop", "End background processes" follow `NextStopAction`; automation names |
| `Hints_show` | "Waiting for input?" and the quiet hint appear and go with the state |

**S4b: `tests/XTerminal.Architecture.Tests/`:** `XTerminal.Helpers.csproj` has no `ProjectReference` or `PackageReference`; no src project references it; it sets `PublishAot`; `Only_platform_windows_starts_processes` and the native-methods rule still hold for Core, Modules, UI and Extensibility (the helper is an exe of its own, §2.2 code X, and is not loaded by these tests).

**S4b: `bench/XTerminal.Latency --flood`:** the harness of 7.6; its headless mode runs in CI as a smoke run (it must finish and report), the real-window mode nightly.

Both parts end with `dotnet build xTerminal.slnx -c Release` (0 warnings), `dotnet test xTerminal.slnx -c Release` and `dotnet format xTerminal.slnx --verify-no-changes` passing on Linux. S4b's Windows tests must pass on `windows-latest`.

### 7.8 What S4b takes from S4a

S4a lands these with the signatures above. S4b changes none of them without updating 7.2-7.3:
- **Extensibility:** `ProcessSpec`, `IProcessRunner`, `IRunningProcess`, `StopLevel`, `OutputStream`, `OutputChunk`, `OutputChunkKind`, `ProcessExit`, `ProcessOutcome`, `LingeringProcess`, `IProcessObserver`, `TextLine`, `TextOutput`, `LinkSpan`, `PlannedChangeKind.Run` and `Stop`, `IEffects.RunChangingAsync`, `CommandContext.Processes` and `Blocks`, `IBlockControl` and its records.
- **The seam:** `IProcessLauncher`, `LaunchRequest`, `ProcessLifetime`, `ILaunchedProcess`, `InterruptResult`, `ProcessLaunchException`, `UseProcessLauncher`, `UseTimeProvider`, `ProcessSettings`, `DataFolder.BlockCache`.
- **What the UI reads:** `IBlock.Text` (`IBlockText`: open lines, partials, `Version`, `Changed`), `IBlock.InputLine` (`IBlockInput`), `Hint`, `HintChanged`, `Lingering`, `NextStopAction`, `Stop()`; `ISession.InputStopTarget`, `StopAllAsync`.
- **Also shipped by S4a beyond the list above:** `ProcessExit.StopSummary`, the error code `core.exit-code`, and the builder's `UseProcessLauncher`, `UseTimeProvider` and `UseProcessSettings` on `CommandHost.CreateBuilder()`.
- **Test helpers:** `FakeProcessLauncher`, `ManualTimeProvider`, `Recordings.cs`, `FixtureHost.StartAsync`, and the `FixtureHost` PATH, tools and environment.

### 7.9 Out of scope for S4

- **Profiles and routing** (S5): `programs.json`, user overrides, the shipped routing entries, refusal detectors and "Always for this", `killLingering`, profile `encoding` and `newline`, the per-program variables of §7.5 (`GIT_PAGER=cat`, `GIT_TERMINAL_PROMPT=0`, `GIT_FLUSH=1`, `PYTHONUNBUFFERED=1`, `PYTHONUTF8=1`), and the `Run` classifier from profiles (readOnly, denyArgs, destructive). Until S5, `git` runs captured with no git variables: a sign-in may wait silently (the quiet hint and Stop cover it) or open Git Credential Manager's own window. The seams S5 needs are in place: `IProgramProfiles` (exit codes now, the rest later), `ProcessSpec.Environment` and `Encoding`, `LaunchRequest.Lifetime`, and the hint's action list.
- **The separate window** (S5): `Run … InSeparateWindow` (refused with `core.not-yet`), `Open window`, `Run #n InSeparateWindow`, `hold`, and the "Run in separate window" action on the quiet and waiting hints.
- **Windowed and detached programs** (S5, AQ-60): `Lifetime` detached from the PE header, breakaway from the backstop. S4 refuses GUI-subsystem programs (owner question 6).
- **Environment commands** (S5): `Set`, `Refresh environment`, `Show environment`, `Import environment`. S4 reads the session environment as S1 built it.
- **`Stop process`**, concurrency keys and the Queued state (S5).
- **Askpass, the bridge's `edit` and `hold` modes, the Editor, and "Open full output"** (S7). The text cap's link opens the file with `Open` until then.
- **`Run #n`** (`console.run`, S8), history recall of runs, block virtualization, follow mode, Ctrl+F, `Copy #n`, and §5.5's "Abandon" for in-process blocks (S8).
- **D-026 detectors** (file paths, `file(line,col)`, URLs, stack frames, MSBuild diagnostics). The roadmap places "Clickable locations" in M2, so `TextOutput.Links` stays empty. This corrects 6.9, which pointed them at S4. S3's owner question 5 (URL links) therefore waits for M2 too.
- **`QueryAsync`, `MachineRun` and `RawStandardOutput`** (M2's first wrappers), and the AI's approval flow for `Run` (M3; S4 only declares Modifies and builds the Invocation preview).
- **Elevated programs** (M4, D-052): error 740 is reported, not handled.
- **The in-block git sign-in** (S-03, D-082 item 1).

### 7.10 Owner questions

These touch Accepted text or move work between slices, so S4 doesn't settle them. Each has a working default in 7.11 that the owner can overturn.

1. **Bare `Run` and `Run project` in M1 (section 4, Q4).** The golden file reads bare `Run` as `project.run-project` (Here's project), and the roadmap's M1 Programs row lists `Run project`. But the project reading goes through providers, and the .NET provider is M2. S4 registers only `core.run-program`, so bare `Run` says "Run needs Program." and `Run project app` gets no reading. Is that acceptable for M1, or should S4 add a minimal `project.run-project` that runs `dotnet run` in Here's project?
2. **Stop's id, module and gate.** `Stop` is `console.stop` in a new `console` module (a namespace in `XTerminal.Modules`) registered with `Provenance.Core`, and it reaches blocks through `ctx.Blocks` (`IBlockControl`), which only core commands receive, as `Undo` receives the journal. Bare `Stop` names the running blocks instead of stopping the only one. Confirm the id, the module, the gate, and the bare-`Stop` rule (D-075 item 13 accepted the `console.*` ids as a group; D-090 asks for ids to be confirmed before the first release).
3. **Decoding and stdin (section 4, Q6; D-083 item 2).** S4 chooses UTF-8 or OEM **per line**, so a script that mixes git and `dir` reads right; the cost is that an OEM line that happens to be valid UTF-8 is read as UTF-8 (rare outside ASCII, where both agree). Stdin stays UTF-8 as D-083 says (a `ProcessSpec.Encoding`, when a command gives one, is used for stdin too), but a .NET console child reads its input in the OEM code page, so a typed `é` arrives wrong; ASCII answers (y, n, paths) are fine. The 65001 check (7.7) will say whether `chcp 65001` helps. Keep per line and UTF-8 stdin, or send stdin in the console's OEM code page by default?
4. **Windows opened with `start` (section 4, Q7; D-083 item 3).** S4b's test records whether a window opened by `start` closes when Stop ends its job. If it stays open, should Stop also close it (it is outside the job, so xTerminal would have to find it by process tree), or should the Stop docs just say so?
5. **The UNC refusal moves from S5 to S4.** With Here on `\\server\share`, cmd.exe runs a `.cmd` in `C:\Windows` instead, after a warning nobody sees. S4 refuses with `core.unc-batch`; S5 adds the separate-window offer. Agree to the move?
6. **Windowed programs before S5 (AQ-60).** AQ-60 runs GUI-subsystem programs detached, which needs S5's lifetime work. Run attached in S4, `notepad` would hold its block open, and Stop would force-close it after 3 s, losing unsaved work. S4 refuses them (`core.windowed-program`, with an `Open` hint). Refuse, or run them attached with Stop limited to Ctrl+C (no force-stop)?
7. **The flood keystroke fallback (section 4, Q9).** If the frame-loop fix (no frame requested while idle) doesn't bring the keystroke median during the 50 MB/s flood under 16 ms, §6.3 and §10.6 have no fallback. Options: lower the drain to every second frame during a flood, cap the text drained per frame, or accept the measured median for M1.
8. **What history stores for `%NAME%` in `Run` arguments.** AQ-61 shows the expansion on the argv chips, and for path values the stored form keeps the translated text. S4 does the same for `Run`, so `Run curl -H "x" %API_TOKEN%` stores the token's value in history unless a §10.4 redaction pattern catches it. The alternative keeps the typed `%NAME%` in the stored form and expands at each run, which needs the binder to keep which spans were quoted. Store expanded (consistent with paths), or typed (no values in history)?
9. **What the 64 MB text cap counts, and a limit for the spill file (§6.3, D-067).** The cap counts the text as UTF-8, as 7.3 says, but each line also costs about 40 bytes of memory (the line object, the string header and the list slot), and the UI's rows add more. Measured in Core alone: 6.7 million lines of 9 characters fill the cap and use 514 MB; 2 million empty lines use 77 MB but count 1.9 MB, so an output of empty lines could reach about 2.6 GB before the cap. Past the cap, the spill file has no limit: a runaway program at S4b's measured 24 MB/s writes about 86 GB an hour. Options: charge each line its size in memory (UTF-16 plus about 48 bytes) against a cap of about 128 MB, or add a line cap (say 1 million lines); and stop the spill file at a limit (say 1 GB), then count lines only and say "Output over 1 GB isn't kept". S4 keeps the cap as specified and only flushes the spill file every segment's worth of lines.
10. **`Preview` at the end of a `Run` line.** Everything after the program is the program's text (`language.md`, Accepted), so `Run git status Preview` passes `Preview` to git, and Enter runs it. Now that `Run` starts programs, a user who types `Run rm -rf build Preview` to see the Invocation preview gets a real run. Options: take a trailing unquoted `Preview` off the tail as the binder already takes `InSeparateWindow` (a quoted `"Preview"` still reaches the program), or keep the rule and warn in the strip.
11. **`StartCaptured` in a preview.** §7.2 says only `QueryAsync` runs in Preview. S4 refuses `StartCaptured` in the Preview pass of a command that isn't ReadOnly (`core.preview-run`), so a changing command can't run a program before approval, and lets a ReadOnly command's run go ahead. The stricter option refuses it in every Preview until M2's `QueryAsync`. Keep the narrow rule?

### 7.11 Provisional defaults for a decision entry

Each item is marked Provisional (technical default) and follows the architecture's direction. The orchestrator can record them as one decision entry, as was done for S1, S2 and S3.

1. **API staging:** S4 ships `ProcessSpec`, `IProcessRunner` (`FindProgramAsync`, `StartCaptured`), `IRunningProcess` (without `RawStandardOutput`), `OutputChunk`, `ProcessExit`, `StopLevel`, `IProcessObserver` and `TextOutput`. `QueryAsync`, `MachineRun` and `RawStandardOutput` wait for M2, `RunInSeparateWindowAsync` for S5. Paths in `ProcessSpec` are full-path strings, as in S2's effects.
2. **`StopLevel`:** Graceful = close input, Interrupt = Ctrl+C through the bridge, Kill = end the job. One Stop sends Graceful and Interrupt together (D-082 item 2).
3. **`OutputChunk`** is a line event: `Line` (finished) or `Partial` (the open line, replacing the previous one of its stream).
4. **`TextOutput`** is one segment: `TextLine`s with their stream, `FirstLine`, and `Links` (empty until M2). One segment mixes stdout and stderr in arrival order, so the stream is per line, not per item (§3.10 had it per item).
5. **`Run` goes through `IEffects.RunChangingAsync`** (§3.5): an Invocation preview in Preview mode (`PlannedChangeKind.Run`), and the attached captured run otherwise. `StartCaptured` is the same pipeline for ReadOnly work.
6. **One seam to the OS:** Core's `IProcessLauncher` hands back raw streams, the root's exit, the console code page, `InterruptAsync`, `Terminate` and `ListJob`. Core never references `System.Diagnostics.Process`; `NoProcessLauncher` is the default elsewhere.
7. **Program resolution:** PATH × PATHEXT from the session environment, in order; non-full and empty PATH entries skipped; Here never searched for a bare word; path values relative to Here. `.cmd` and `.bat` through ComSpec with the D-083 rule; `.ps1` through `pwsh -NoProfile -File`, else Windows PowerShell; GUI-subsystem programs refused until S5 (owner question 6); other files refused with an `Open` hint.
8. **The program cache** is listed in the background at startup, answers Unknown until then (the S1 chooser rule; Enter never waits), re-lists a No older than 30 s, and is never trusted at launch, which reads the disk.
9. **`%NAME%` in `Run` arguments** is expanded by the binder while it splits the tail, in unquoted spans only (inside quotes it stays literal, as for paths), with unknown names kept and no re-splitting. The binding, canonical text and history hold the expanded text, as for path values (AQ-61), after §10.4's redaction (owner question 8).
10. **Environment:** session environment, then the spec's variables, then `NO_COLOR=1`. Nothing else until S5.
11. **Decoding per line:** units end at LF or CR, and an open unit over 64 KB is cut at a character boundary; each unit is decoded with the profile encoding, else as UTF-8 when it is valid UTF-8, else with the child console's OEM code page; the open line is decoded provisionally and again when finished. Stdin uses `ProcessSpec.Encoding` when it is given, else UTF-8 (owner question 3). An encoding whose CR and LF aren't single bytes (UTF-16, UTF-32) is refused with `core.unsupported-encoding`.
12. **Stripping after decoding**, on characters: CSI, OSC, DCS, SOS, PM, APC, the two-character and intermediate forms, and the C1 forms; CAN and SUB end a sequence; an unterminated string ends after 4,096 characters. Nothing is interpreted.
13. **Normalising:** CRLF and LF end a line; a lone CR makes the next text replace the line; BS deletes one character; TAB kept; other C0 dropped; lines cut at 1,048,576 characters.
14. **Binary output:** per stream, D-083's counting rule over the first 8,000 bytes; the bytes go to a cache file capped at 64 MB; the message "Binary output, N MB" with "Save to file…".
15. **Segments:** 500 lines, closed early by another item or the end of the run; the open segment, partials and a version live on `IBlock.Text`; closed segments are `TextOutput` items in the block's buffer.
16. **The text cap:** 64 MB of text per block, then a cache file in the run's own `data\cache\blocks\<run>` folder (deleted when the run exits; the journal holder clears folders left by a crash after 24 hours) and a link that opens it.
17. **Completion:** root exit plus a 250 ms drain; output after the drain read and dropped until the pipes close; the lingering list as a message and as the Stop action "End background processes".
18. **The ladder:** first press closes input and sends Ctrl+C together; the second press, the 3 s deadline, or a bridge that is missing or fails ends the job. After a stopped root exits, the job is ended too, lingering processes included. Stopped runs end Cancelled whatever their exit code.
19. **The bridge:** `xterminal-bridge ctrl-signal <pid>`, started with `DETACHED_PROCESS` outside the job and only for a process of the caller's job; the exact §7.7 recipe; exit codes 0 sent, 2 bad arguments, 3 not Windows, 10 attach failed, 11 send failed; a 2 s wait. Found next to the app, else through `XTERMINAL_BRIDGE`; when missing, Stop ends the job at once and the Console says so once.
20. **The helper project** is `src/XTerminal.Helpers`, the one place outside Platform.Windows with Win32 P/Invoke (an exe of its own that the app never loads): one project, published once in S4 as `xterminal-bridge`, again in S7 as askpass; `net11.0-windows`, IL in a normal build, NativeAOT only by `dotnet publish -r win-x64` on Windows (`publish.ps1`, CI); `publish.sh` skips it.
21. **Exit codes:** 0 Succeeded, other Failed "Exit code N", Windows status codes labelled in hex; robocopy is the one built-in `exitCodes` entry until S5's `programs.json`.
22. **The `NN%` detector** reads only lines rewritten by CR, 0-100, and is on for every program.
23. **Hints:** "Waiting for input?" after 3 s of silence with an open line (NeedsInput); the quiet hint after 10 s with no open line (stays Running), with Stop only until S5.
24. **Masking:** suggested while the open line holds `password`, `passphrase`, `token`, `PIN` or `key` as a whole word; a per-block toggle; masked lines echo `‹hidden›`. Typed lines are never stored.
25. **The input line** takes focus on its own only when its block is the Ctrl+C target, needs input, and the Console input is empty. Enter sends with `\r\n`; "Close input" sends end of input.
26. **Commands:** `Run` (`core.run-program`, Modifies, ExternalProcess and LongRunning; `InSeparateWindow` refused until S5), `Find program` (`core.find-program`, ReadOnly, `FileEntry` items in search order), `Stop` (`console.stop`, Modifies, in the new `console` module with core provenance; bare `Stop` names the blocks; owner question 2).
27. **Stop targets:** never itself or another Stop block; in-process blocks get their token cancelled, approval prompts a No, pending blocks a cancel; ended blocks with lingering processes get the job ended.
28. **Ctrl+C target from the input:** the newest user block started from the input that can still be stopped, computed in Core (`ISession.InputStopTarget`).
29. **Teaching rows:** `which|where` and `Get-Command|gcm` → `Find program`.
30. **The UNC refusal** for `.cmd` and `.bat` comes in S4, without the separate-window offer (owner question 5).
31. **Text view:** one custom control per segment that draws visible lines only; a frame-batched drain through `RequestAnimationFrame` that requests nothing while idle; no in-block scroll region; lines cut at 10,000 characters with "show full".
32. **Quitting with running blocks** asks once, then stops them all.
33. **Tests:** pipeline tests feed recorded bytes in every read size; Windows integration tests skip on Linux but fail on CI when the bridge is missing; the 65001, `start`-window and build-server checks record their answer and fail only on a crash.
34. **Error codes:** the S4 list in 7.5.
35. **Robustness:** the block never calls into its run while holding its own lock; the readers keep reading after a pipeline or handler failure, dropping what follows; an observer that throws is detached; timer callbacks catch everything; a deadline timer that fires early is set again for the time left; `RequestStop` checks and presses in one step.
36. **Previews of programs:** `StartCaptured` in the Preview pass of a command that isn't ReadOnly is refused with `core.preview-run` (owner question 11).
