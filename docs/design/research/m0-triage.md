# M0 results triage

> Status: Owner questions answered (D-082), 2026-12-06. Written by an automated review of the M0 owner-PC and CI results; numbers cite the raw files. Decisions are recorded in [decisions.md](../decisions.md), not here.

**Basis.** This triage reads HEAD `9799c4f` on `claude/wizardly-rubin-n3bok6`. The task named `3eada5c`, which holds the owner-PC runs. Three commits followed it: `bccdd07` (D-080), `4af18ad` (D-081) and `9799c4f` (`spikes.yml`).

**New evidence since the analysis.** The first `Spikes` CI run (GitHub run 47694762206, on `9799c4f`) finished with success. Copies of its output are in the working tree but are **not committed**:
- `spikes/WinProcess/results/S0{1,2,4}-ci-windows-latest-20261206.md`
- `spikes/S07-MSBuildLogger/results/S07-ci-windows-latest-20261206.md`

These are behaviour checks on Windows Server 2025, build 26100, under D-081. They are not speed bars. They close several gaps listed below.

## 1. Verdict

### Does the evidence change the architecture?

**Not its structure.** Every main design held up:
- captured programs on pipes with no console;
- a per-command job nested under a kill-on-exit backstop;
- the separate window;
- Roslyn scripts with a compiled-script cache (D-084 later replaced Roslyn with the installed .NET SDK, for size, not because of this evidence);
- the MSBuild logger route;
- the stock virtualizing list for large tables;
- the local model on GPU and on CPU.

**But several Accepted rows are wrong as written.** Each needs a new decision entry that supersedes it:

| Section | Row as written | What the evidence says |
| --- | --- | --- |
| §7.6 Stop ladder (AQ-20, D-067) | Close input, wait 500 ms, then Ctrl+C | The wait makes Stop take 572-614 ms. `npm run dev` only stops when input is closed **and** Ctrl+C is sent (see miss 2). |
| §7.3 Encoding | "UTF-8 by default" | .NET console apps, Windows PowerShell and pwsh 7 write OEM text: 3 of 7 names come out right. |
| §7.3 Arguments | `cmd.exe /d /s /c` | The tested form is `cmd.exe /e:ON /v:OFF /d /c ""script" args"`. |
| §7.3 Job | (silent) | Programs started with `start` (with or without `/b`) are in the job. The console host of a new window (WindowsTerminal, OpenConsole) is outside it; whether that window closes on job kill was not tested. |
| §10.6 | Startup and memory targets (D-022); "freeze"; "Stop visible" | The startup target is missed. No memory counter is named. "Freeze" and "Stop visible" are not defined. |
| §7.8 | (no TFM, no failure rule) | The logger must target net10.0. Failure is detected as "no init line on the pipe". Last-known warnings are kept across incremental builds. |

### Is M0 done?

**No.** Criterion by criterion (roadmap.md:162-170):

| # | Exit criterion | Status | Evidence |
| --- | --- | --- | --- |
| 1 | Every spike has a report with owner-PC numbers; each failed bar has its fallback written into the architecture | **Not met** | (a) S-03 has no report at all. (b) No commit since the runs touches `docs/architecture/` (`git show --stat` on 3eada5c, bccdd07, 4af18ad and 9799c4f). (c) Six WinProcess spikes (S-01, S-02, S-04, S-05, S-11, S-16) have no committed owner-PC raw file. **Waived by owner:** the LANG corpus and writing test (D-080), and the tool rows and SDK 8 (D-081, now run in CI). "Testing is done" is not a recorded decision, so it does not waive S-03 or the written fallbacks. |
| 2 | Shaping AQs for M1 decided | **Met** | "No AQ is open" (roadmap.md:723-726). D-075 accepts the language spec and D-074's details. The superseding entries in section 1 are criterion-1 work. |
| 3 | §4.4 examples run as headless golden tests on Windows and Linux CI | **Met** | 167 of 167 golden cases pass (LANG.md). The `build-and-test (windows-latest)` and `(ubuntu-latest)` jobs passed on 9799c4f (CI run 47694762156). Correction: 167 was the count at `a1a5479`; the file on 3eada5c and 9799c4f has 176 cases (D-079 added 9), and CI run 47694762156 passed all 176 (Core.Tests 0 failed, 0 skipped). |
| 4 | A tagged build produces an installer that installs per-user to a path with spaces, starts, and uninstalls while asking about `data\` | **Partly met** | The CI `installer` job passed on 9799c4f. It covers a silent install to a folder with spaces and non-ASCII characters, start, upgrade, and uninstall with and without `/DELETEDATA` (build/installer/smoke-test.ps1:3-15). Not done: no `v*` tag or release exists on the remote, and `release.yml` is not on `master` (GitHub API 404). The uninstall question (build/installer/xTerminal.iss:97, :124) has only run silently. |
| 5 | Benchmark harness reports startup and keystroke latency for the skeleton | **Met** | bench/results/latency.owner.md:11: 613 ms startup median. Headless keystroke to frame: 3.34 ms median. |

**To close M0:**
- answer the S-03 question (Q1);
- write the fallbacks into the architecture in one docs change, after Q2-Q4;
- commit a redacted owner-PC WinProcess raw file;
- commit the CI result copies;
- push one `v*` tag and do one interactive uninstall.

No more speed testing on the owner's PC is needed for M0.

**Update after D-082 (2026-12-06).** The list above is kept as the record. Where each item stands now:

| Item | Status |
| --- | --- |
| The S-03 question (Q1) | Done. S-03 runs during M1; until it passes, git sign-ins use the separate window (D-082 item 1). It no longer blocks M0. |
| The fallbacks written into the architecture | Mostly done. D-083 is recorded and the architecture is updated with the D-082 and D-083 fallbacks. Remaining: the S-12 touched-files miss (miss 13: whether a status may write the index is an owner question, so §7.8 has no fallback yet) and the flood keystroke miss (miss 6: M1 work, no fallback in §6.3 or §10.6). |
| A redacted owner-PC WinProcess raw file | Optional. Not done. |
| The CI result copies | Done. Committed in `2efe222`. |
| One `v*` tag and one interactive uninstall | Remaining. The owner merges to `master` (so `release.yml` is there), pushes the tag, and runs the uninstall that asks about `data\`. |

The roadmap's M0 section carries the same status.

## 2. Misses, ranked

"Derived" means I computed the number from the cited figures.

### Blocks M1

**1. S-03 (askpass and Git Credential Manager) was never run.**
- **Number vs target:** no report and no raw file. The bar is "`git fetch` over HTTPS and SSH prompts in the block or in a parented GCM dialog" (roadmap.md:127).
- **What is covered:** only git's own askpass, against a local test server with the credential helper off (S-01.md:55-56; S-16.md:51).
- **Not covered:** SSH passphrases, and the Git Credential Manager sign-in dialog.
- **Why it matters:** the M1 checklist needs `Run git fetch` (roadmap.md:336).
- **Fix:** owner question Q1. If deferred, write the roadmap fallback ("route those git operations to the separate window") into §7.5 and §12.2, and test in M1.

**2. Stop takes about 0.6 s, not under 300 ms (S-02).**
- **Owner PC:** the ladder ends a program that obeys Ctrl+C after 579-614 ms (S-02.md:66).
- **CI (WinProcess/results/S02-ci-windows-latest-20261206.md):**
  - `dotnet run` 597 ms (line 91), python 572 ms (line 86), `Child wait` 578 ms (line 46);
  - Ctrl+C alone stops them in 67-99 ms;
  - target < 300 ms (cross-cutting.md:120).
- **Cause:** the 500 ms wait before Ctrl+C (spikes/WinProcess/Stopper.cs:160-165).
- **New in CI:** `npm run dev` does **not** stop on Ctrl+C alone. cmd.exe asks "Terminate batch job (Y/N)?" and waits (lines 93-94). With input closed as well, it stops (ladder, 585 ms, line 96). So the fix must close input **and** send Ctrl+C together.
- **Why it matters:** M1 exit criterion 4, and stopping dev servers every day.
- **Fix:** owner question Q2, then a new decision that supersedes the §7.6 timing. Define "Stop visible" in §10.6.

**3. The fallbacks are not written into the architecture (exit criterion 1).**
- §7.3: Arguments, Encoding, the `start` window outside the job, CONIN$ hint, `gh auth login` routing.
- §7.6: ladder timing.
- §7.8: status-bar slow state; logger TFM and failure rule.
- §10.6: startup, memory counter, "freeze", the render-complete proxy.
- §6.3: segments, never one list item per long output.
- §4.9: plain TextBox input until AvaloniaEdit is checked.
- §10.8: Smart App Control note.
- **Fix:** one docs change after Q2-Q4, in M0.

### Important for M1

**4. Warm start: 534 / 530 ms (empty spike window, in process) and 613 ms (skeleton), against < 500 ms.**
- Sources: spikes/LIST-UI/results/LIST-windows-20261206-1354.md:46-47 and bench/results/latency.owner.md:11.
- The skeleton is 113 ms over (derived). About 80 ms of that is skeleton work on top of an empty window (derived).
- **Why it matters:** an empty Avalonia window already costs about 530 ms, so cutting features can't reach the goal. M1 exit criterion 4 lists warm start < 500 ms.
- **Fix:**
  - phase timestamps in `--startup-probe`;
  - composite ReadyToRun, which D-029 allows;
  - pin the shipped composition mode;
  - defer work the first frame doesn't need.
- The target itself is owner question Q3. Milestone: M1.

**5. Idle memory with 500 blocks: 162.1-193.5 MB working set, 137.2-158.1 MB private, against < 150 MB.**
- Source: LIST raw :30.
- By working set all 5 configurations are over. By private bytes 4 of 5 are under.
- §10.6 names no counter.
- The empty app already uses 111.2-113.7 MB (raw :46-47), and the managed heap is about 22.7 MB (raw :69-70). Most of the budget is runtime, UI and driver, not blocks (inference).
- **Fix:** owner question Q4 (which counter). M1: break the memory down before choosing fixes. Collapsing blocks won't fix it.

**6. Keystroke during the 50 MB/s flood: median 16.76-17.06 ms in 4 of 5 configurations, against < 16 ms.**
- The "region" configuration is 15.97 ms (LIST raw :23).
- An idle control with a per-frame callback is already 15.95-16.57 ms (raw :24), against 6.09-6.51 ms idle (raw :25). The extra cost is one 10 ms frame, from the frame loop, not from the text.
- **Why it matters:** on a 60 Hz display the extra frame is about 16.7 ms (inference from the container run).
- **Fix (M1):** stop requesting frames when nothing changed, and find where input lands relative to the render tick.

**7. Output from .NET console apps and PowerShell is decoded wrongly.**
- On the owner PC, the .NET console app and Windows PowerShell get 3 of 7 names right (S-04.md:46-51).
- In CI (WinProcess/results/S04-ci-windows-latest-20261206.md):
  - pwsh 7: 3 of 7 (line 28);
  - Python by default **fails** with exit 1, UnicodeEncodeError (line 24);
  - Python with `PYTHONUTF8=1`: 7 of 7 (line 25), which confirms §7.5.
- **Why it matters:** `dotnet run` of the user's own app is a core M1 case.
- **Fix (M1):**
  - a new decision for the default decoder: "UTF-8 when valid, else the OEM code page";
  - a CI check whether setting the child console to code page 65001 makes .NET and PowerShell write UTF-8.

**8. S-01 matrix now complete in CI; routing entries not yet written.**
- The owner PC ran 9 of 26 rows. CI ran all 26, with no visible window in any row (WinProcess/results/S01-ci-windows-latest-20261206.md).
- Programs that need the separate window:

  | Program | What happened | CI line |
  | --- | --- | --- |
  | `npm init` | waits | 57 |
  | `docker run -it` | refuses | 64 |
  | `gh auth login` | waits | 67 |
  | `az configure` | refuses | 70 |
  | `winget list` | waits on source agreements | 72 |
  | `python` with no arguments | waits | 78 |

- A program that reads CONIN$ sits silent until killed (line 25; S-01.md:50).
- **Fix (M1):** put these into §7.4's shipped table. Add a "no output for a while: Run in separate window · Stop" hint for silent blocks.

**9. Build servers: survival still not shown.**
- Neither build has a process in the job, on the owner PC (S-02.md:71) or in CI (S02-ci lines 113-114).
- **Why it matters:** §7.3 promises the servers survive and are reported as lingering. If they break away from the job, they also escape Stop.
- **Fix (M1, CI):** run `dotnet build-server shutdown` first, then list VBCSCompiler and MSBuild nodes system-wide with their job membership.

**10. A window opened by `start`: its console host is outside the job.**
- In CI, WindowsTerminal and OpenConsole are "not in job" (S02-ci line 106). Both `Child` programs, one started with `start /b` and one with `start` in a new window, are in the job.
- **Fix (M1):** note it in §7.3. Stop ends the programs; whether the new window closes when its program is killed is not tested, so check it.

**11. AvaloniaEdit and TextMateSharp on Avalonia 12: not run** (S-08.md:8, :77).
- **Fix (M1):** use the AQ-51 fallback (plain TextBox plus inline highlighting) for the input line now. Check AvaloniaEdit in CI, with its licence check, before the Editor work.

**12. Smart App Control: not answered.**
- Smart App Control was in evaluation mode, state 2 (S-16.md:44), so the run says nothing about enforcement.
- This is a consequence of D-042 "Ship unsigned".
- **Fix:** test once on a clean Windows 11 VM with enforcement on, before the first public release.

### M2

**13. S-12 status after every file's timestamp changed: 935 / 940 ms first item (median / p95), against < 300 ms.**
- Source: spikes/S12-GitStatus/results/S12-windows-20261206-1836.md.
- The clean and changed cases are 82-85 ms median.
- **Fix:** write into §7.8 that background queries never write the index (keep AQ-28). The status bar shows the last result with a "refreshing" mark. Re-measure at M2 start on the real repository drive.

**14. S-07 on SDK 10: now met in CI.**
- netstandard2.0 and net10.0 loggers: 56 JSON lines, 1 warning / 1 error, on SDK 10.0.404 and 11.0.100 (S07-ci-windows-latest-20261206.md:39-44).
- A net11.0 logger on SDK 10 crashes MSBuild with MSB1025, exit -532462766 (line 41).
- **Fix (before M2):**
  - the logger targets net10.0;
  - §7.8 detects failure as "no init line", whatever the exit code.

### M3

**15. S-10: the M3 gate is not formally passed.**
- The speed bars are met:
  - GPU: 48.21 tokens/s, cached `?` first token 116 ms median;
  - CPU: 15.76 tokens/s;
  - source: spikes/S10-Model/results/S10-windows-20261206-1908.md.
- The keystroke bar while generating was not measured.
- Partial offload crashed natively (exit -1073740791).
- The numbers are for a third-party Q5_K_M fine-tune, not the recommended QAT q4_0 file (raw :262-273, :334).
- **Fix:** rerun at M3 start with the recommended file and the keystroke harness open.

## 3. Open engineering points for M1

> Update (2026-12-06): Q2 and Q4 are answered. The Stop timing is D-082 item 2. The memory number
> is the one Task Manager shows for xTerminal, as a rough aim in round numbers (D-082 item 4). The
> roadmap's M1 section points to this list.
>
> Update (2026-12-06): D-083 records the rules behind most items below, and the architecture
> states them: the Arguments form, the default decoder, the routing entries and quiet hint, the
> `start` limit, segments, the "no freeze" definition, the render-complete proxy and the Delete
> check. It also settles misses 11 and 12 (a plain `TextBox` input until AvaloniaEdit is checked;
> the Smart App Control test before the first public release). The boxes stay open because the
> work is still M1 (or later) implementation. Still open as questions: the
> code-page-65001 check, how `args` match, winget's source agreement and whether a `start` window
> closes on job kill.

**Process host (§7.3-§7.7)**
- [ ] Stop ladder: close input and send Ctrl+C together. Force stop after 3 s or on a second Stop (D-082 item 2).
- [ ] The ctrl-signal helper exits 0xC000013A on many runs, on the owner PC (S-02.md:55) and in CI (S02-ci line 33 and the Ladder rows).
  - Switch it to the exact §7.7 recipe: `SetConsoleCtrlHandler(NULL, TRUE)` and no early `FreeConsole`.
  - Require exit 0 on 50-100 CI runs.
  - Keep the exit code as its failure channel.
- [ ] Build the helper with NativeAOT on windows-latest when the bridge project is created. Measure Stop on the owner's PC.
- [ ] §7.3 Arguments row: use the tested `cmd.exe /e:ON /v:OFF /d /c ""script" args"`. It passes 18 of 18 arguments, and real `npm install "is-number@^7"` works (S02-ci line 146).
- [ ] Default decoder and the code-page-65001 check (miss 7).
- [ ] Routing entries from the CI matrix (miss 8). Add a silent-block hint after about 10 s with no output and no partial line.
- [ ] Build-server survival check (miss 9). Check whether a `start` window closes when its program is killed (miss 10).
- [ ] Separate window:
  - add a "bring to front" case to the integration test (the visible window belongs to WindowsTerminal.exe, outside the job, S-05.md:47);
  - have the owner rerun it once with "Windows Console Host" as the default terminal.

**Files (§3.6)**
- [ ] Delete:
  - call the shell delete only when CanRecycle says yes;
  - check the bin's `$I` record afterwards;
  - otherwise report "Can't be undone".
  - Reason: the shell silently deleted a 275-character path and an over-size file permanently (S-11.md:49-50).
- [ ] In S-15, check whether long paths can be recycled.

**UI and performance (§6.3, §10.6)**
- [ ] Startup work (miss 4): phase timestamps, composite ReadyToRun, pinned composition mode, deferred work.
- [ ] Memory breakdown (miss 5). Make the harnesses report the counter chosen in Q4.
  - Relabel latency.owner.md:12: its 135.8 MB is at the first frame with an empty Console, not idle with 500 blocks.
- [ ] Remove the extra frame during the flood (miss 6). Keep the control and idle rows in the harness.
- [ ] Segments for long output, never one list item. With one item the UI stalled: 1609 ms per frame and 1703.7 MB (LIST raw :343). Region is the documented fallback.
- [ ] Define "no freeze" in §10.6 as "no UI frame gap over 100 ms, and the queue stays bounded". The longest gap measured was 48.1-90.8 ms; the queue high-water was 2.1-3.5 MB (LIST raw :27, :95-317).
- [ ] Give text pages back after a flood. Working set stayed at 463.3-590.8 MB afterwards (LIST raw :102-318).
- [ ] Record the first launch after install. The lowlatency first run after publish took 7384 ms (LIST raw :46).
- [ ] Accept the render-complete proxy for M1, and say so in §10.6. Measure keystroke-to-photon before M4.

**Language**
- [ ] Write the AQ-80 common-spellings list as a fixture with the shell spelling pack.
- [ ] Record the LANG open edge cases in one decision entry, like D-078. Give ValueToken per-character quote information before plugins load.

**Release**
- [ ] Merge, tag `v*`, and do one interactive uninstall that shows the `data\` question.
- [ ] Before the first public release, run the smoke test and the startup measurement once on a released Windows 11 build. The owner's PC runs Insider Preview build 26320 (S-02.md:48).

**Carried to later milestones**
- M2:
  - S-12 touched case on the real drive;
  - logger TFM net10.0 and failure rule;
  - keep last-known warnings across incremental builds (S07 raw :97-100);
  - deduplicate console lines.
- M3:
  - S-10 rerun;
  - partial-offload probe or a sidecar process;
  - own IChatClient over the low-level loop (AsChatClient emitted 0 tool calls);
  - the fit estimate from GGUF metadata;
  - a clear error for CS8795 (source generators don't run for scripts);
  - a count of unloadable script contexts.
- M4:
  - keystroke-to-photon;
  - by-eye blur checks;
  - confirm AQ-37 option 1 (idle medians 6.47 vs 6.20 ms, raw :25).

## 4. Owner questions

The owner answered all five on 2026-12-06. Each answer became an item of D-082.

**Q1. Git sign-in prompts (S-03).**
One planned check was never done: can `git fetch` ask for your SSH passphrase, or show the Git Credential Manager sign-in, from inside xTerminal? Choose one:
- (a) Do that check on your PC before M1, with your real SSH key and GitHub sign-in.
- (b) For now, open those git commands in a separate window, and test the in-block prompt during M1.

**Recommended: (b).** A separate window is a safe default. So far only a basic name-and-password prompt against a test server has been shown to work.

**Answer: (b).** Became D-082 item 1: git operations that need a sign-in use the separate window; S-03 runs during M1, and the in-block prompt replaces the separate window only once it passes.

**Q2. What Stop does.**
When you press Stop, should xTerminal:
- (a) close the program's input and send Ctrl+C at once, so most programs stop in about a tenth of a second (67-99 ms in the tests); or
- (b) keep the current plan: close input, wait half a second, then send Ctrl+C, so `dotnet run` and dev servers take about 0.6 s?

Either way it force-stops after 3 s, or when you press Stop a second time.

**Recommended: (a).** It meets the 300 ms goal. The CI run also showed that `npm run dev` needs both steps together to stop.

**Answer: (a)**, both steps at once. Became D-082 item 2: Stop closes input and sends Ctrl+C together; the job is terminated after 3 s or on a second Stop. It supersedes the §7.6 timing of AQ-20 (D-067).

**Q3. Startup goal.**
On your PC an empty window opens in about 0.54 s, and the current app in about 0.61 s. Your goal is under 0.5 s. Choose one:
- (a) Keep 0.5 s as a hard goal that blocks the first release.
- (b) Keep 0.5 s as the aim, work on it during M1, and decide at the end of M1 whether a small miss may ship.

**Recommended: (b).** Most of the time is spent by the empty window itself, so the fixes need measuring first.

**Answer: (b).** Became D-082 item 3: warm start < 500 ms stays the goal, not a release gate. M1 works on it, and the owner decides at the end of M1 whether a small miss ships.

**Q4. Which memory number counts.**
The goal is under 150 MB when idle with 500 results in a Console. One Windows count gives 162-194 MB (over), another gives 137-158 MB (mostly under). Should the goal use the number Task Manager shows for xTerminal?

**Recommended: yes.** It is the number you will see. That exact number wasn't measured yet. We will add it, and use the stricter count until then.

**Answer:** a rough estimate is enough; the number need not be exact to the MB. Became D-082 item 4: idle memory is a rough aim of about 150 MB with one Console and 500 blocks, read as the number Task Manager shows for xTerminal, in round numbers. Only a clear regression (tens of MB) is a finding. It supersedes the precision of D-022's memory row and §10.6.

**Q5. Your M1 test week.**
The M1 checklist has you run `npm install`, `npm run dev` and a Python script for a week, but you don't use npm or Python (D-081). Should we:
- replace those lines with programs you use every day, and
- test npm and Python automatically on the cloud Windows machine instead, where they already run?

**Recommended: yes.** Please tell us which programs you run most.

**Answer: yes.** The owner's daily programs are git, dotnet, `cd` and `ls`. Became D-082 item 5: the M1 checklist uses git, dotnet, `Navigate` and `List`; a long-running `dotnet run` or `dotnet watch` is the program stopped from the input line; a git sign-in exercises the separate window. npm, Python, vim and ssh are covered by the CI matrix (D-081).

## 5. Report errors

Claims that the raw data does not support, or that contradict it:

**S-01**
- S-01.md:77 says "6 of the 9 named tools". The rows not run were npm, npx, docker, az and pip, plus python, which the roadmap doesn't name.
- S-01.md:82 says the app "has no rule" for CONIN$. §7.3 already offers the separate window. What is missing is a trigger.

**S-02**
- S-02.md:66 and :80 call the 3.6 s stop of a program that ignores Ctrl+C "Not met". §10.6 allows "tree gone within the ladder timeout".
- S-02.md:54 and :87 say the in-process Ctrl+C is "not viable" and the app "must not send the signal from its own process". The cause was not investigated.
- The front-process handler comment ("shares a console with the worker's children") is wrong: everything runs with CreateNoWindow.

**S-04**
- S-04.md:65 asks the owner something §7.4 already decides: profile `env` and `appendArgs`.

**S-06**
- S-06.md:40 says "177 reference assemblies + API". It is 176 plus the API assembly, 177 files.
- S-06.md:66 says "the first cold sample was 2.6 s". The raw file records no sample order, and the IL maximum is 2788 ms.
- S-06.md:54 says CS8795 is "as the design expects". §9.3 says nothing about source generators.

**S-07**
- S-07.md:60 says SDK 10 is "partly" met and that SDK 8 is "not installed". The owner run was an environment leak, CI now shows SDK 10 clean, and SDK 8 is out of scope (D-081).
- S-07.md:174 expects a too-new logger to fail with MSB1021. It crashes with MSB1025.

**S-08**
- S-08.md:84 marks "Idle < 150 MB" as met for an empty Console. The bar is 500 blocks: 162.1-193.5 MB.
- S-08.md:70 gives the idle range as 6.2-6.5 / 10.8-11.6 ms. The raw values are 6.09-6.51 / 10.83-11.71 ms.
- S-08.md:72 says 36 rows were realized; the raw file shows 36-37.
- S-08.md:33-34 says the owner run "confirms" that Avalonia throws when no listed mode matches. No failing mode was requested, so nothing confirms it.
- S-08.md:89 compares wall time with in-process time.
- The 7384 ms first run is not reported.
- spikes/LIST-UI/README.md still says "Not yet run on Windows".

**LIST**
- LIST.md:81 says private bytes are under 150 MB for "three of five" configurations. The raw file shows four.
- LIST.md:78 says the median was "missed by 0 to 1 ms". The misses are 0.76-1.06 ms.
- LIST.md:69 says the control row is within 0.1-0.7 ms of the flood rows. Recomputed, it is 0.02-0.64 ms.
- Region is "15.97" in the summary row but 16.0 in the detail table.
- The 193.5 MB outlier is the first bench process, not a property of segments.

**S-10**
- S-10.md:41 says the model build "was not checked". The log names it.
- The GGML_ASSERT cause is not in the raw file.
- The sentence about the README's "35 layers" is wrong: n_layer is 35, and 36/36 includes the output layer.
- A stale "Not yet run" paragraph remains.
- Open point 1 is presented as an owner decision. ai.md:73-77 already settles it.

**S-12**
- S-12.md:48 says process start is about 85 ms. It is 69 ms of an 84-88 ms status.
- S-12.md:55 ranges are mixed up: first-item medians are 82-85 ms, p95 up to 89 ms.
- S-12.md:59 blames "a checkout". Only touching the files was measured.
- `core.autocrlf=true` is in the raw file but not in the report.

**bench**
- latency.owner.md:12 labels the 135.8 MB first-frame working set against the 500-block idle bar.

**LANG**
- LANG.md is still "in progress", with owner work pending, and the `~` separator point is still marked open. D-080 and D-079 already settle these.
- cross-cutting.md:136 still names the dropped corpus.

**Commit 3eada5c**
- The message says raw results were added "under each spike's results folder". None exist for WinProcess (six spikes) or LANG.
- spikes/WinProcess/README.md:111 says to keep the raw report in `private/`.

**The analysis this triage started from**
- It said `spikes.yml` had no CI result yet. Run 47694762206 passed. Its copies are in the working tree but not committed.