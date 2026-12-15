# Changelog

All notable changes are recorded here, in [Keep a Changelog](https://keepachangelog.com/en/1.1.0/)
format. Versions follow [Semantic Versioning](https://semver.org/); before 1.0 they are `0.x`.

## [Unreleased]

### Added

- Design phase complete: vision, decisions D-001 to D-079, architecture, roadmap (`docs/`).
- Solution skeleton (D-076): `XTerminal.Extensibility`, `XTerminal.Core`, tests, architecture
  tests and CI on Windows and Linux.
- The command language in Core: one-word commands, the Vocabulary, spellings with the `→` arrow,
  the chooser, and golden tests for every worked example.
- M0 spike harnesses under `spikes/`.
- D-078 in the command language: chooser for clashing plugin spellings, `1>` and `2>` as operators,
  missing block references, `~\path` and `%VAR%` in path values (`ParseContext.Environment`),
  `RenderResult` from `ToCanonicalText`, `Undoable` / `Can't be undone` in the strip, flagged user
  words (`IVocabulary.Notices`), case-insensitive spelling rows, literal partly quoted tokens, and
  `Severity` in Extensibility.
- D-079 in the command language: quotes turn special characters off (`Undo "#"12` and
  `Find "*".cs` are text; `Set A="b c"` and `Set "A"=b` stay assignments), a quoted path under `~`
  is still under Home (`Open "~/My Docs/Document.docx"`), and a Home path that `Home\…` can't render
  renders as `~\…` (`Navigate "~\My Docs"`).
- The walking-skeleton window (roadmap M0): `XTerminal.UI` with a minimal Console (input line,
  interpretation strip on every keystroke, a block per Enter showing what would run, the chooser's
  candidates or the diagnostic; nothing runs yet), the dark theme tokens, and a read-only demo
  registry; `XTerminal.App` (`xTerminal.exe`) with `--version` and `--startup-probe`; headless UI
  tests; architecture tests for UI and App.
- The benchmark harness (roadmap M0 exit criterion 5): `bench/XTerminal.Benchmarks` (BenchmarkDotNet:
  `Interpret` on the golden corpus, the tokenizer, the Vocabulary snapshot build) and
  `bench/XTerminal.Latency` (startup through `--startup-probe`, headless keystroke-to-strip latency),
  writing Markdown and JSON to `bench/results/`, with a sample from the development container; a
  nightly and on-demand `bench.yml` workflow on Windows that uploads the results as an artifact.
- The release pipeline (roadmap M0 exit criterion 4): `build/publish.ps1` and `build/publish.sh`
  (self-contained, ReadyToRun, untrimmed `win-x64` publish), the per-user Inno Setup 6 installer
  `build/installer/xTerminal.iss` (`%LOCALAPPDATA%\Programs\xTerminal` with `app\` and `data\`, Start
  menu entries for xTerminal and safe mode, upgrades that keep `data\`, an uninstaller that asks before
  deleting `data\`), an `installer` CI job that builds it and smoke-tests a silent install, start,
  upgrade and uninstall in a folder with spaces and non-ASCII characters, and `release.yml`, which
  attaches the installer to a draft GitHub Release for a `v*` tag. `xTerminal.exe` accepts
  `--safe-mode` (no effect yet).
- A `spikes.yml` workflow (D-081) on `windows-latest`: the S-01, S-02 and S-04 tool matrix for
  programs the owner doesn't use (npm, npx, docker, az, pip, python), and the S-07 logger matrix
  with SDK 10 and SDK 11 side by side. Reports go to the job summary and a 30-day artifact.
- The first `spikes.yml` run (47694762206): raw reports in `spikes/WinProcess/results/` and
  `spikes/S07-MSBuildLogger/results/`, and a "CI result" section in spikes S-01, S-02, S-04 and S-07.
- Decisions D-080 to D-083 on the M0 results: no LANG history corpus or writing test (D-080), tool
  matrices in CI and supported SDKs only (D-081), the owner's answers on git sign-in, Stop, startup,
  memory and the M1 checklist (D-082), and technical defaults from the M0 results (D-083). The
  roadmap's M0 status and M1 checklist and `m0-triage.md` follow them.
- Decisions D-084 to D-088 applied to the roadmap and architecture: script commands compile with
  the installed .NET SDK and Roslyn is not shipped (D-084), the C# editor is a separate app after
  v1 (D-085), an optional GPU engine, Glass as the only drawing path, floating panels in the window
  in M4 with the HUD moved to Later, and no scheme import (D-086), v1 connections without
  out-of-process extensions and MCP, which move to Later, no cheat sheets, `.xtblocks` or
  exporters, and one Activity panel (D-087), and compare runs in two steps with Copy as tool
  command cut (D-088).
- M1 slice 1, headless part (S1a; build plan §3, D-089): commands run for real. Extensibility gains
  `Traits`, `[Example]`, `InvocationInfo`, the session snapshot and mutator, `IResultWriter`, the
  `FileEntry`, `MessageItem`, `ErrorItem` and `PlannedChange` items, `CommandException`,
  `IFileQueries`, the `IEffects` and `IUndoAction` skeleton, a filled-in `CommandContext` and
  `IModule`. Core gains `ICommandLanguage.Bind` (typed `BoundCommand`, paths resolved against the
  frozen Here), the §5.2 block states, and the engine: `CommandHost` and its builder, sessions with
  the serial queue and back stack, blocks over an append-only `ResultBuffer`, the runner with the
  user-column `SafetyPolicy`, an in-memory undo journal, the Here cache that never blocks, and
  `PhysicalFileQueries`. New `XTerminal.Modules` with `Navigate` and `List` and their `cd`, `ls`,
  `dir` and `gci` spellings; new `XTerminal.Modules.Tests` with the registry validation test; new
  architecture rules for Modules. Paths follow Windows: a bare drive (`D:`) is its root, `\x` is on
  Here's drive, `//server/share` is a share, and the strip shows the folder that runs. A folder that
  can't be read fails with access denied instead of listing as empty.
- M1 slice 1, Console part (S1b; build plan §3.5): the Console runs lines. It works over a session:
  the Here chip follows Here, and the strip is read again when Here or its caches change. Enter
  starts a numbered block that shows its state on the rail, its summary and duration, and its first
  200 items (files and folders in columns, messages, errors with their hints and "Try:" lines), then
  "Show all N". A line that doesn't run adds an unnumbered notice. `Success` and `Warning` colour
  tokens are added. The App builds the host with the Core and Files modules over the disk and
  opens one Console at Home. The demo registry is removed; the UI tests and the keystroke
  benchmark use the in-memory fixture host.
- M1 slice 2, headless part (S2a; build plan §5): file changes with preview and undo. Extensibility
  gains `IEffects` file operations (`CreateFolderAsync`, `CopyFileAsync`, `MoveAsync`, `DeleteAsync`
  with `DeleteMode` and `DeleteOutcome`), `ctx.Progress` lanes, `ctx.User.ConfirmAsync`,
  `[Recycles]`, `PlannedChange.Size`, and `IUndoService` with `UndoEntryInfo` for core commands. Core
  gains the effects service in Run and Preview modes (never a silent permanent delete), the plan
  digest and the inline confirmation with a recheck before the run, the safety classifier that
  raises a delete the Recycle Bin can't take to Destructive, the `Previewed` path and Preview lines
  that run as previews, prompts and progress on blocks, the persistent undo journal
  (`undo\journal.jsonl` with blobs, torn-tail repair, interrupted entries, quarantine, a newer-version
  guard, a single-writer guard and retention), `DataFolder` and durable writes, the Recycle Bin
  prediction rules and `$I` record parser, and the builder calls `UseDataFolder`, `UseRecycleBin`,
  `UseFileOperations`, `UseFileErrorExplainer` and `UseSafetyClassifier`. The strip names what
  `Undo` reverses and notes deletes that may be permanent. Modules gain `Copy`, `Move`, `Rename`,
  `Delete`, `Create folder`, `Undo`, `Show history Undoable`, `Create checkpoint` and
  `Undo checkpoint`, with the `rm`, `del`, `rmdir`, `Remove-Item`, `mkdir` and `md` spellings. The
  tests use an in-memory file system and a fake Recycle Bin. The desktop app can't answer a prompt
  until the Console part (S2b).
- M1 slice 2, Console and Windows part (S2b; build plan §5): new `XTerminal.Platform.Windows`
  (`net11.0-windows`) with the Windows Recycle Bin (volume facts for the prediction rules, the
  shell's silent delete, the `$I` check that reports a silent permanent delete, restore by moving
  `$R` back) and a file-error explainer that names the programs holding a file (Restart Manager)
  and explains read-only files and names that are too long; its tests skip off Windows. The Console
  shows a block's plan, its inline prompt (Confirm with an access key, Cancel or Esc; both wait
  500 ms, and a Destructive prompt never takes a bare Enter), its progress bars and a **Run it**
  button on Previewed blocks; Enter starts Destructive lines, which wait at their confirmation;
  a minimal chooser (Up, Down, Enter, Esc) opens under the input; plan rows, undo entries and
  warnings have their own templates, and waiting blocks have an approval or input rail. The App
  uses the real Recycle Bin on Windows, keeps the undo journal in a data folder (`--data <folder>`,
  `..\data` when installed, `artifacts\devdata` in a development build) and shows a journal notice
  as the first block. App and the architecture tests target `net11.0-windows`; new architecture
  rules keep P/Invoke in Platform.Windows and only App referencing it.
- M1 slice 3 (build plan §6): find, view, open and compare files. `Find` searches by name, and
  by text with `In`, `Matching`, `Regex` and `CaseSensitive`; `View` shows text with its detected
  encoding, images, or a binary file's properties; `Open` opens a file or folder in its default app
  and refuses programs and scripts; `Compare` shows a unified diff from an in-house line diff; and
  `List … Tree` shows a folder as a tree. Result tables sort and filter, and links open with
  Ctrl+click. Under them: one read path and text codec for file content, a guard that keeps
  commands without `ReadsContent` from downloading cloud files, known folders (`Desktop`,
  `Downloads`), item types with default actions, the block's query, the table, tree, code, image,
  diff, properties and link views with automation names, and the Windows shell, known folders and
  ANSI code page in Platform.Windows.
- M1 slice 4 (build plan §7): running programs and Stop, with no terminal emulation (D-044).
  Extensibility gains the process contract (`ProcessSpec`, `IProcessRunner`, `IRunningProcess`,
  `StopLevel`, `OutputChunk`, `ProcessExit`, `IProcessObserver`), `TextOutput` segments,
  `PlannedChangeKind.Run` and `Stop`, `IEffects.RunChangingAsync`, and `ctx.Processes` and
  `ctx.Blocks` (core commands only). Core gains one seam to the OS (`IProcessLauncher`), program
  lookup over PATH and PATHEXT with a background program cache, the `.cmd` rule of D-083, `%NAME%` in
  `Run` arguments, `NO_COLOR=1`, output decoded per line as UTF-8 else OEM, escape sequences stripped
  and never interpreted, CR progress and `NN%`, binary output and a 64 MB text cap kept in a per-run
  cache folder, 500-line segments, the "Waiting for input?" and quiet hints, the input line with
  masking, completion at root exit plus a 250 ms drain with background processes reported, exit
  codes with labels (Windows status codes in hex) and the robocopy map, and the Stop ladder (Ctrl+C
  with closed input, force-stop after 3 s or a second press). New commands: `Run`, `Find program`
  and `Stop` (new `console` module); `which`, `where`, `Get-Command` and `gcm` teach `Find program`.
  Platform.Windows gains `WindowsProcessLauncher` (each program starts suspended, with no window, in
  a job of its own) and `BridgeClient`; the new NativeAOT helper `xterminal-bridge.exe`
  (`src/XTerminal.Helpers`) sends Ctrl+C and is published next to `xTerminal.exe`. The UI draws a
  program's text in segments, drains it once per animation frame, and adds the input line, the hints,
  the Stop button, Ctrl+C by the rules of AQ-77, and a question before quitting with running blocks.
  Tests use a scripted fake launcher, a manual clock and recorded output; Windows-only integration
  tests skip on Linux, and CI runs the new `bench/XTerminal.Latency --flood` harness as a smoke run.

### Fixed

- The interpretation strip no longer lags one keystroke: the Console updates it on `TextChanging`,
  which Avalonia raises synchronously, not on the posted `TextChanged`. The latency bench now checks
  the strip on every keystroke; the earlier "Input to strip text" figures need a rerun.
- Spikes: the LIST-UI flood drain is bounded per frame, the LIST-UI text store no longer overflows
  after a full 1 MB page, and S12 rejects `--files` below 1000 and `--runs` below 2.
