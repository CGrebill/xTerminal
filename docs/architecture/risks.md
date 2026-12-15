# xTerminal architecture §12: Risks and mitigations

Part of the [xTerminal architecture](README.md) (index).

## 12. Risks and mitigations

### 12.1 Risks

| Risk | Impact | Mitigation |
| --- | --- | --- |
| English-like syntax is easy to read but hard to write (AppleScript) | Users fight the command line | Strict small grammar; one word per task (D-070); interpretation strip on every keystroke; chooser instead of guessing; kind and cross-word hints; teaching spellings; index chooser on unparsed lines; `?` fills the input; golden tests from real transcripts early |
| Ambiguity grows as plugins add commands | Plain readings or kind words change meaning | Id forms in every store (4.10); no plugin plain readings on built-in words, and frozen kind sets where a bare word has no existence check (4.1); ambiguous lines never auto-run; built-in default words win on upgrade and other rows are flagged (4.5); conflict report in `Show diagnostics` |
| Teaching spellings mislead (`git status -sb` isn't `Status`) | Wrong results | Exact patterns; unmapped arguments run the real program with an explanation; a common-spellings list as a regression test; separate rows when a spelling needs another command (AQ-80) |
| Shell habits reach programs as typed (`a && b`, `\| findstr`, `> out.txt`, `rm -rf` with rm.exe on PATH) | Silent misbehaviour; a permanent delete without a confirm | Operator tokens flagged and translated (AQ-78); shipped `destructive` profile patterns for `rm` (7.4); `rm -r` translated to the undoable `Delete` (AQ-80) |
| Only the designer ever tests the language | First-week users hit collisions and dead ends nobody saw | GitHub issue templates and a Report a problem link in `Help` (D-071); one-word names and kind words remove AQ-81's collisions (D-070); the dispatch and folder-clash checks of 9.6 |
| `Show` has 29 kinds | Hard to discover | Completion lists kinds first with summaries; `Show` + Enter opens the chooser with every kind; `Help Show` lists them. 13 of the kinds are panels, so `Show` reads as one idea: "bring up a view". |
| Kind word or command word vs an existing folder or branch | Wrong target, or a line that runs the command instead of reaching a folder | The chooser on a collision, and unknown existence also opens it (4.2); kind words chosen to be rare folder names (9.6); quotes or `.\` always mean the value; a command word wins over a folder and the strip offers `Navigate <folder>` (C10) |
| Renames break shared text, or an imported vocabulary disguises a destructive command | Copied lines fail; a harmless-looking word deletes | Default words are always accepted and are a stable contract (C4); scripts, RPC and docs use default words; default words shown on every approval and confirmation; imports list risky spellings separately; spellings can't raise safety (4.5) |
| The AI approves, renames or invents words | Silent changes; invalid lines | Approval, trust, plugin and vocabulary commands are user-only (3.4, XT0109); the per-id grammar forbids invented kind words and two-word heads; binding errors go back as tool errors (8.3) |
| Captured programs hang on invisible `CONIN$` prompts | Stuck blocks | Profile env hooks, askpass and edit bridge, `GIT_TERMINAL_PROMPT=0`, "Waiting for input?", the "No output for a while" hint (D-083), shipped routing entries (7.4), Stop always works (job), `Run #n InSeparateWindow` |
| Graceful Ctrl+C for children | Rough cancellation | S-02 showed Ctrl+C reaching only the command's tree. Stop closes input and sends Ctrl+C together, then terminates the job after 3 s (D-082). Fallbacks: CTRL_BREAK, then job termination |
| Tools behave differently without a TTY (`npx` assumes `--yes`) | Unexpected changes, especially by the AI | Profile notes shown on approval cards; un-wrapped programs always need AI approval unless matching a read-only pattern |
| Loss of colour in captured output disappoints | Cosmetic | Wrappers give rich native views for daily tools; N-04 answered: strip (AQ-21, D-067) |
| Effects-based preview runs a command twice | Cost on large operations; logic that diverges between modes; commands that read their own effects preview wrongly | Queries are cheap and real; the digest check before an approved run catches state changes; the authoring rule sends self-dependent commands to the Described level; Invocation level for the rest |
| Plugins write files without `ctx.Effects` | An empty preview for a modifying command | Banned-API check for scripts; "not verified" label for plugin and extension previews (3.5) |
| Wrapper scope creep (D-046) | Schedule | Short first list (AQ-27); captured fallback always works; one module per wrapper; tier-2 formats keep each small |
| Tool formats change (MSBuild events, MTP, `--format json`) | A wrapper breaks on a new SDK | Version checks; canonical-line fallback; nightly tests against the latest SDK |
| git per-query process cost; status colliding with writes | Slow status bar; `index.lock` failures | Change-feed debounce; one query feeds status bar and panel; `--no-optional-locks`; git's built-in fsmonitor (spike S-12) |
| Script commands depend on the user's .NET SDK (D-084) | No script or AI-written commands without an SDK; SDK builds are slower than built-in Roslyn was | Roslyn is not shipped (D-084); xTerminal says why when no SDK is found; compile cache, startup never compiles; M3 measures the SDK route on the owner's PC; scripts limited to commands and spellings; best-effort unload with a restart hint (S-06) |
| Small local model is weak at choosing commands | Poor AI help | Five tools, shortlist, a grammar per shortlisted id in default words, retries on bind errors, approval cards in the user's words with default words beside renamed ones, eval set across every surface |
| 4 GB VRAM is shared with the desktop and Avalonia | Model doesn't fit; slow tokens | Text-only model, partial offload chosen from measured headroom (S-10), one request queue |
| Avalonia 12 on net11.0, R2R; AvaloniaEdit unverified | Platform risk | S-08 ran on Avalonia 12 without AvaloniaEdit. The input line starts as a plain `TextBox`; AvaloniaEdit is checked in CI before the Editor work (D-083) |
| HUD mode costs latency or misbehaves across monitors | Feature quality | Composition-mode questions answered by S-08 before HUD work (AQ-37); one focus tracker; monitor-relative placement; HUD after Tiled in the slices, now moved to Later, with floating panels inside the window in M4 (D-086) |
| Public API churn before it settles | Plugins break | Preview label until third-party loading; built-ins use it daily; `[Experimental]`; package validation |
| Out-of-process model drifts from in-process | "Same model" claim fails; IDE API decays | Serializable descriptors canonical; one contract suite on both transports; sample extension in CI once extensions ship after v1 (D-087) |
| Self-declared safety of plugins, scripts, AI code | AI auto-runs something harmful | Provenance floor; classifiers only raise; destructive and elevated always ask |
| Unsigned elevated helper in a user-writable folder | Same-user malware could hijack a UAC prompt | Helper installed into an admin-only folder at first elevation (AQ-56, D-067); the remaining same-user risk stated plainly in SECURITY.md |
| In-process plugins and scripts are full trust | Crashes or misuse | Warnings, safe mode and phase sentinels (10.9), per-module crash attribution, out-of-process layer for risky code (after v1, D-087) |
| Large results consume memory | Freezes | Caps; captured text beyond the cap to a file opened in the Editor; virtualization |
| One process: a crash takes every panel | Lost work | Debounced restore store, persisted journal, interrupted-block rows, crash-loop sentinels (10.9) |
| Data-folder corruption or a downgrade | Lost settings and history | Atomic writes, quarantine, backups before migration, read-only newer stores (10.2) |
| Stale environment in a long-lived process | `npm` "not found" after installing Node | Base environment rebuilt from the registry and refreshed on `WM_SETTINGCHANGE` (7.3) |
| .NET 11 is STS | Runtime support ends | Planned .NET 12 LTS move (AQ-34) |
| Libraries not yet licence-checked (table control, AvaloniaEdit, chart drawing, MCP SDK (after v1, D-087), installer, TextMateSharp) | GPL conflict | Check each under D-011 before adoption; THIRD-PARTY-NOTICES |
| Pressure to add a terminal "just for one program" | Vision erodes | The separate window covers it outside the app; editable profiles; the principle restated in the plugin guide |

### 12.2 Spikes (each has a fallback)

| # | Question | If it fails |
| --- | --- | --- |
| S-01 | Under `CreateNoWindow`, does git without askpass hang on `CONIN$`, and does `GIT_TERMINAL_PROMPT=0` turn that into a fast failure? Do console grandchildren stay windowless? With S-02, a short matrix of daily CLIs (git, dotnet, npm/npx, docker, gh, az, winget, pip): which refuse, change behaviour or wait without a console (AQ-87)? | Route affected programs to the separate window; extend profiles (the matrix becomes `programs.json` entries) |
| S-02 | Does `ctrl-signal` (started detached; CTRL_C to group 0 of the child's own console) stop `dotnet run`, `npm run dev` and `python`, reaching only that tree? Do `StartSuspended` + per-command job + resume work nested under `KillOnParentExit`? `dotnet build` twice in a row, `npm run dev`, and a `.cmd` that runs `start`: pipe EOF, block completion, job membership, build-server survival. `npm install "pkg@^1"` through cmd escaping. | `CreateNewProcessGroup` + CTRL_BREAK; else close stdin → job kill; own `CreateProcess` P/Invoke with `CREATE_SUSPENDED` |
| S-03 | Does Win32-OpenSSH honour `SSH_ASKPASS_REQUIRE=force` without a console? Do GCM dialogs parent to the app window? Not run in M0; runs in M1 (D-082). | Route the affected git operations to the separate window. In force until S-03 passes (D-082, 7.5). |
| S-04 | What bytes do `cmd /c dir`, a .NET console app and Python write for non-ASCII names under `CreateNoWindow`? | Per-program encoding entries |
| S-05 | Separate-window mode with Windows Terminal as default terminal: exit code and job membership preserved? | Use the `hold` wrapper's exit code relayed over the child channel |
| S-06 | Roslyn compile → collectible load context → does unload free memory? Compile latency (cold, with Roslyn R2R) and Roslyn size? Compiling against shipped reference assemblies vs the app's implementation assemblies? (The shipped route is now the installed SDK, without Roslyn, D-084.) | Restart hint after N reloads (the default anyway); rely on the cache |
| S-07 | Which TFM can every supported SDK load for the MSBuild logger? What happens when the logger can't load? Central vs distributed logger behaviour with worker nodes? | Console-logger lines and SARIF; replay a binlog after the build |
| S-08 | Avalonia 12 on net11.0, self-contained R2R: startup, memory; AvaloniaEdit and TextMateSharp on Avalonia 12; a virtualizing table at the 200k cap. Rendering: is the composition mode per process or per window, and can it change at run time? Can the low-latency swap chain draw any per-pixel-transparent window? Keystroke-to-photon in the composition mode without blur vs the low-latency swap chain. Does in-app backdrop blur work over Mica or Acrylic windows? | Adjust targets; plain `TextBox` editor; another grid control; AQ-37 options |
| S-09 | Can a screen reader read captured text and result tables? | Custom automation peers |
| S-10 | Gemma 4 E2B on the RX 6500 XT (Vulkan, partial offload, CPU): time to first token, tokens/s; per-request grammar through LLamaSharp; whether its `IChatClient` emits tool calls for Gemma 4; VRAM headroom with xTerminal running in Glass and HUD modes (HUD now Later, D-086); the text-only model without the vision projector; interactive latency while a chat turn runs; shortlist accuracy on an eval set | CPU fallback; smaller shortlist; plain-text command lines without grammar |
| S-11 | Can an item be restored from the Recycle Bin programmatically (needed for Undo of deletes)? Does `CanRecycle` predict the shell's behaviour on UNC, USB, oversized and long paths? | Undo opens the Recycle Bin with the item selected; delete undo marked "assisted"; treat unknown volumes as Destructive |
| S-12 | Cost of `git --no-optional-locks status --porcelain=v2 -z` on a large repo on Windows | git's built-in fsmonitor, and `--untracked-files=no` for the status-bar count. No libgit2 in v1 (AQ-28). |
| S-13 | MTP server-mode orchestration across a solution | Captured text summary plus exit code (tier 3) for MTP; TRX for VSTest only |
| S-14 | Elevated pipe authentication under over-the-shoulder UAC (a different account) | Pipe created by the app with a one-time nonce and explicit SID grant |
| S-15 | Can external programs use a working folder longer than `MAX_PATH`? | The 8.3 short path if one exists; otherwise refuse with a clear error |
| S-16 | Install to a path with spaces and non-ASCII characters: git commit (editor), git fetch (askpass), `dotnet build` (logger argument), `.cmd` shims. Are unsigned NativeAOT helpers blocked by Smart App Control or antivirus? | Quote and escape per route; helper self-test routes affected operations to the separate window (10.8) |
| S-17 | Command language (the roadmap's Spike LANG; added by AQ-72, D-067). Does a prototype tokenizer, candidate generation, binder, Vocabulary snapshot, spelling matcher and strip text resolve every example of section 4.4, a redacted corpus of the owner's real command lines (kept out of the public repository) and the common-spellings list (AQ-80)? Can the owner write 20 everyday tasks with only completion and the strip to help? The corpus and the 20-task test are dropped (D-080); the §4.4 examples and the common-spellings list remain. | Change the grammar rules (AQ-07, AQ-08) before M1, not after |
| S-18 | Block list (the roadmap's Spike LIST; added by AQ-72, D-067). In Avalonia 12, do 500 mixed blocks, with collapsed and off-screen blocks holding data rather than controls, stay within the keystroke, scrolling and memory targets of 10.6 while one block ingests captured text at 50 MB/s? | Collapse finished blocks to summaries by default; per-block scroll regions; a custom virtualizing panel |

### 12.3 Suggested first slices (Accepted: AQ-46, D-067; re-cut into roadmap milestones, AQ-70)

Every slice ends releasable (D-033), so the installer and release pipeline come early. The owner
adopted the roadmap's milestones M0 to M5 (AQ-70, D-067), which keep this content but re-cut it;
the milestone order governs.

1. **Spikes S-01 to S-05, S-08 and S-16**, plus the `Extensibility` and `Core` skeleton running
   headless golden tests.
2. **Usable core and first release:** Tiled panel host with the Console, input editor with
   completion, highlighting and strip; Core and Files modules; effects, preview and undo; captured
   `Run`, separate-window route, program profiles, base environment; blocks with basic views;
   palette, settings registry and panel, themes, pulse, history, Activity, Docs and `Help`;
   durability and crash recovery; installer and release pipeline (D-031, D-041).
3. **Developer wrappers and panels:** git (all of D-020) with the askpass and editor bridge and the
   Editor module; dotnet build, test, run, project awareness; NuGet; System Monitor and System
   Info; Git, .NET Project, Problems, Test Results, Diff and Command Index panels.
4. **AI:** model manager, the harness and its five tools, `?`, approval cards, the AI Chat with
   conversations, Explain, `Create command ... With Assistant`.
5. **Extensibility and HUD:** `xtp/1` v1 extensions and control API, packs, MCP, HUD mode with tray
   and hotkey; then script commands and third-party plugins per AQ-34. D-030's "first version" for
   layer 2 means the first feature-complete release, so it lands here (AQ-46, D-067). Later
   decisions change this slice: the desktop-wide HUD moves to Later and M4 builds floating panels
   inside the window (D-086); third-party out-of-process extensions and MCP move to after v1,
   while the control API stays in v1 (D-087).
