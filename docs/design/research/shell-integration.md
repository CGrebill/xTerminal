# Shell integration, completion, and input ownership

Checked: 2026-12-03

> Research input for **Q-040** (input editor design), and for the consequences of **D-002**
> (app-owned input editor, provisional). Also relevant to **R-004** (edge pulse needs
> command start/end and exit codes), **R-011** (tab completion), **R-003/D-018** (command
> library sources), **D-012/Q-042** (deciding which commands are "safe"), **D-010**
> (llama.cpp/GGUF AI backend), **D-011** (GPL-3.0) and **D-003** (Windows first).
> Findings are evidence, not decisions.
>
> **How things were checked.** Sources were official docs (Microsoft Learn,
> code.visualstudio.com, kitty, Ghostty, iTerm2, WezTerm, Warp, Zellij, fish) and project
> files read directly from `raw.githubusercontent.com`. These included VS Code's
> `terminal-suggest` extension and pwsh integration script, the inshellisense, Wave, Warp and
> withfig repositories, and LICENSE files. Versions and dates come from the npm, crates.io,
> Go-proxy and NuGet registries.
>
> **Gaps.** The GitHub API and github.com feeds were not reachable from this session, so
> "last commit" dates were not checked and release dates come from the package registries.
> The freedesktop/GitLab copy of the semantic-prompts spec was blocked (bot wall / HTTP 429),
> so OSC 133 details come from the kitty, fish, Windows Terminal and Zellij docs. gnu.org
> returned 503, so FSF licence statements come from a mirror of the FSF licence list
> (page dated 2026-08-25).

## Summary

- **OSC 133 is the de-facto standard, and VS Code's OSC 633 is a superset.** OSC 133 has four
  marks: A prompt start, B command start, C command executed, D finished with an exit code.
  Windows Terminal, VS Code, kitty, Ghostty, WezTerm, iTerm2 and Zellij all consume it.
  OSC 633 adds an explicit command line (`E`, with a nonce against spoofing) and properties
  (`P;Cwd=`, `HasRichCommandDetection`, and others). Current-directory reporting is split
  across OSC 7, OSC 9;9 (ConEmu/Windows Terminal), `OSC 1337;CurrentDir` and `OSC 633;P;Cwd`.
  A new terminal should **consume all of them** and **emit OSC 633 plus OSC 133 from its own
  scripts**.
- **Auto-injection is now the norm. Windows Terminal is the exception.** VS Code, kitty and
  Ghostty inject their integration with no dotfile edits. VS Code describes its mechanism as
  "injecting arguments and/or environment variables". kitty documents its mechanism per shell:
  zsh via `ZDOTDIR`, fish via `XDG_DATA_DIRS`, bash via `--posix`+`ENV`. Ghostty's docs don't
  describe its mechanism. iTerm2 3.5+ has an opt-in automatic mode. Windows Terminal still
  asks users to edit their pwsh/cmd/bash/zsh/fish profiles by hand.
- **Some shells now emit OSC 133 themselves.** fish 4.x emits A/B/C/D, `cmdline_url` and
  OSC 7 natively. zsh development sources emit OSC 133 (zsh-users list, Feb 2026). For
  PowerShell I found **nothing**: neither the 7.6 material nor the 7.7 what's-new page
  (PSReadLine 2.4.5) mentions prompt marks. bash and cmd don't emit them either. cmd cannot
  report exit codes from `PROMPT` at all. Clink (GPL-3.0) can add integration codes to cmd.
- **Windows caveat: ConPTY and OSC ordering.** The long-standing bug "ConPTY pass-through
  doesn't maintain order" (terminal#8698) was closed in Aug 2024 by the ConPTY rewrite
  (PR #17510, shipped in WT 1.22). But VS Code's docs (updated 2026-12-02) still say ConPTY
  can misplace command decorations, and that VS Code compensates with heuristics. The
  integration path needs a spike on the bundled ConPTY before we rely on it for blocks or
  edge pulse.
- **Warp is the reference for app-owned input, and its client is now open source.** The
  client has been **AGPL-3.0** since Apr 2026; the UI crates are MIT. It uses bootstrap
  scripts for bash, zsh, fish and PowerShell that hook precmd/preexec and send JSON inside
  DCS sequences. Each block holds two grids, the alt-screen is a separate grid, and nested
  shells and ssh are "Warpified" by running a setup script in the session. Remote completions
  run as in-band background commands. Supported shells are bash, zsh, fish 3.6+ and pwsh
  7+ on macOS and Linux; on Windows, PowerShell 7/5, WSL2 and Git Bash.
  **"Windows Command Prompt (cmd.exe) is not currently supported."** Warp also notifies on
  long-running commands (default threshold 30 s) and on password prompts.
- **Most of the industry overlays the shell's own line instead of replacing it.** VS Code
  terminal IntelliSense, inshellisense (MIT, 0.1.0, 2026-11-10) and Windows Terminal's
  experimental completion menu all leave the shell in charge of the line. They read it from
  the screen using prompt marks, show a popup, and type the accepted text back into the shell.
  Wave Terminal (Apache-2.0, v0.14.5) says since v0.8 that it "supports your standard
  terminal prompts and command completions". Whether it ever had an app-owned input line
  was not verified.
- **Completion data sources.**
  - **Fig specs** (withfig/autocomplete): MIT, 600+ tools. They are TypeScript with
    JavaScript `postProcess` and generator functions, so a .NET host needs a JS engine or a
    translation step. Suggestions can carry an `isDangerous` flag (e.g. `rm -r/-f/-P`,
    `git pull --rebase`). Fig used it to disable auto-execute. The npm registry's
    last-modified date is 2025-05. The upstream Amazon Q CLI is no longer actively
    maintained, and Amazon points users to the closed-source Kiro CLI.
  - **Carapace**: MIT, carapace-bin v1.8.5 (2026-11-23). A Go binary with a JSON
    `_carapace export` mode, PowerShell support, cmd support via Clink, and bridges to
    fish, zsh, bash, inshellisense and other completers. It is the most practical
    out-of-process source.
  - **pwsh**: the in-process .NET API `CommandCompletion.CompleteInput` (wraps
    `TabExpansion2`). `Microsoft.PowerShell.SDK` 7.7.0 (MIT) targets **net11.0**.
  - **Other shells**: fish has `complete -C`, bash has `compgen`. zsh has no clean API.
- **Command library licences are all GPL-3.0-compatible, with attribution or provenance
  caveats.**
  - tldr-pages: content is **CC BY 4.0**, which the FSF says is compatible with all GPL
    versions; attribution is required.
  - navi: Apache-2.0; its `cheats` repo is CC0.
  - Warp workflows: Apache-2.0. Their format has `author`/`source_url` fields and names
    StackOverflow as an example source, so check the provenance of individual entries. I
    didn't check any entries.
  - cheat.sh: MIT server, but it aggregates upstreams under several licences and is an
    online service, which conflicts with D-018 "local only".
- **Implication for D-002.** An app-owned editor is achievable for *local, integrated*
  pwsh/bash/zsh/fish. It needs (a) injected integration that reports prompt, command, exit
  code and cwd, (b) a robust "at a prompt" state machine with passthrough, and (c) a
  fallback. For ssh, nested shells, cmd and unknown shells, the realistic fallback is the
  overlay model (read the line from the grid and type completions in), not bare passthrough.
  AI suggestions and library insertion can work in both modes.

## Findings

### 1. The shell-integration protocols

#### 1.1 OSC 133 ("FinalTerm" / FTCS / semantic prompts)

The core sequences, as documented by Windows Terminal (as of WT 1.18, page updated 2026-12-01)
([WT docs](https://learn.microsoft.com/en-us/windows/terminal/tutorials/shell-integration)):

| Sequence | Name | Meaning |
| --- | --- | --- |
| `OSC 133;A ST` | FTCS_PROMPT | Prompt starts |
| `OSC 133;B ST` | FTCS_COMMAND_START | Prompt ends, user input starts |
| `OSC 133;C ST` | FTCS_COMMAND_EXECUTED | Input ends, command output starts |
| `OSC 133;D[;<exit>] ST` | FTCS_COMMAND_FINISHED | Command ends. `0` means success; any other value is an error; omitted means unknown |

Extensions in use (not all terminals support all of them):

- **kitty** ([shell-integration docs, "Notes for shell developers"](https://sw.kovidgoyal.net/kitty/shell-integration/)):
  - `A;k=s` marks a secondary (PS2) prompt.
  - `A;redraw=0` means the shell won't redraw on resize.
  - `A;special_key=1`.
  - `A;click_events=1|2` means the shell handles clicks, which arrive as SGR mouse events.
    Without it, kitty fakes arrow keys, which kitty calls "not fully robust".
  - `C;cmdline=…` (bash `%q` quoting) or `C;cmdline_url=…` (URL-escaped) carries the command
    text.
  - kitty itself does **not** emit B in zsh, because of ZLE hook problems.
- **Zellij 0.45** ([docs](https://zellij.dev/documentation/shell-integration.html)) also
  accepts the `N`, `P`, `L` and `I` sub-commands from Per Bothner's semantic-prompts proposal,
  plus `err=` to mark failure. I could not fetch the proposal text itself
  ([GitLab copy](https://gitlab.com/PerBothner/terminal-specifications/-/blob/db0fe47574838d99f55129d03332ea2a6be930dd/proposals/semantic-prompts.md)
  was rate-limited).
- **The `cl=` option is unsettled.** A zsh-users post (2026-02-11) says zsh's development
  build emits OSC 133 with `cl=m`, which kitty treats as "fake cursor movements on click". The
  post proposes `click_events=1` instead
  ([zsh-users 30446](https://zsh.org/mla/users/2026/msg00032.html)). Ghostty also parses
  these options, but I could not find its official reference page.

#### 1.2 OSC 633 (VS Code)

From the [VS Code docs](https://code.visualstudio.com/docs/terminal/shell-integration)
(page dated 2026-12-02):

- **Marks.** `A`/`B`/`C`/`D` work as in OSC 133.
- **`E ; <commandline> [; <nonce>]`** sets the command line explicitly.
  - It escapes `;`, characters ≤ 0x20 and `\` using `\xAB` / `\\`.
  - The nonce "can be used to verify the sequence came from the shell integration script to
    prevent command spoofing".
- **`P ; <Property>=<Value>`** sets properties: `Cwd`, `IsWindows` and
  `HasRichCommandDetection`. VS Code's own pwsh script also sends `Prompt=` and
  `PromptType=` (starship, oh-my-posh, posh-git), plus a nonce-protected `EnvJson`
  ([shellIntegration.ps1](https://raw.githubusercontent.com/microsoft/vscode/main/src/vs/workbench/contrib/terminal/common/scripts/shellIntegration.ps1)).
- **Other sequences.** VS Code also understands OSC 133 (A–D only, "more limited") and
  `OSC 1337` `CurrentDir`/`SetMark`.
- **Quality levels.** It reports integration quality as "None / Basic / Rich". Basic means,
  for example, the command location is known but not the exit code.

Two details in the pwsh script matter for us:

- **Hooking PSReadLine.** It replaces `PSConsoleHostReadLine` to capture the accepted line
  and emit `633;E` and `633;C`. It only sends "command executed" when PSReadLine is loaded.
  Without PSReadLine, detection degrades.
- **Windows 10 nonce.** It skips sending the nonce on Windows 10 "as it seems to echo to the
  terminal". That is a ConPTY-era quirk worth testing.

#### 1.3 Working-directory reporting

| Sequence | Used by | Notes |
| --- | --- | --- |
| `OSC 7;file://host/path` | WezTerm, kitty (`kitty-shell-cwd://` variant), fish (native), Ghostty, Zellij, Wave | POSIX path and host, so it can tell local from remote ([WezTerm](https://wezterm.org/shell-integration.html), [kitty](https://sw.kovidgoyal.net/kitty/shell-integration/), [fish](https://fishshell.com/docs/4.9/terminal-compatibility.html)) |
| `OSC 9;9;<path>` | Windows Terminal (ConEmu origin), Zellij | Must be a **Windows** path; WSL and cygwin need `wslpath`/`cygpath` ([WT docs](https://learn.microsoft.com/en-us/windows/terminal/tutorials/shell-integration)) |
| `OSC 633;P;Cwd=` | VS Code, Zellij | Escaped value |
| `OSC 1337;CurrentDir=` | iTerm2, VS Code, Zellij | |

Zellij treats remote and network paths reported this way as not updating the pane's cwd
([docs](https://zellij.dev/documentation/shell-integration.html)).

#### 1.4 Private channels beyond OSC 133

- **Warp.** Hooks are JSON payloads inside DCS sequences, decoded into typed hook events
  (`Preexec`, `Precmd`, `CommandFinished`, …). `precmd` carries cwd and git state. The same
  channel works in reverse: Warp writes a command into the shell and has the output wrapped
  in markers so it can be extracted as out-of-band data
  ([Warp blog, 2026-04-29](https://www.warp.dev/blog/block-model-behind-warps-agentic-development-environment)).
- **Wave Terminal.** Its bash integration uses `OSC 16162` with `A`/`C`/`D`/`M` (metadata as
  JSON) plus OSC 7, and relies on `bash-preexec`
  ([bash_bashrc.sh](https://raw.githubusercontent.com/wavetermdev/waveterm/main/pkg/util/shellutil/shellintegration/bash_bashrc.sh)).
- **kitty.** Uses `DCS @kitty-…` for internal messages such as clone-in-kitty (chunked,
  base64 environment).
- **WezTerm.** Uses `OSC 1337;SetUserVar` for per-pane variables that drive titles and status
  ([WezTerm](https://wezterm.org/shell-integration.html)).
- **Windows Terminal's experimental "shell completion protocol"** (1.19 Preview):
  - A key binding sends `F12,b`. A PSReadLine handler then calls `TabExpansion2` and emits
    `OSC 633;Completions;<replIndex>;<replLength>;<cursor>;<JSON>`, which WT renders as a
    menu.
  - It is PowerShell-only and needs PSReadLine. It is "highly experimental", and the page
    says the syntax "WILL break"
    ([WT wiki](https://github.com/microsoft/terminal/wiki/Experimental-Shell-Completion-Menu)).

#### 1.5 What shells emit natively (no script)

| Shell | Native integration | Source |
| --- | --- | --- |
| fish 4.x | OSC 133 A (with `click_events`), B, C (with `cmdline_url`), D, plus OSC 7 and OSC 0/1 titles; kitty keyboard protocol; bracketed paste | [fish 4.9 terminal compatibility](https://fishshell.com/docs/4.9/terminal-compatibility.html) |
| zsh (dev sources, 2026) | OSC 133 with `cl=m` (release version not identified) | [zsh-users 2026-02](https://zsh.org/mla/users/2026/msg00032.html) |
| Nushell | Reportedly emits OSC 133 (0.111+); **not verified** from Nushell docs | Secondary only |
| PowerShell 7.6 / 7.7 (PSReadLine 2.4.5) | Nothing found. The 7.7 what's-new page (updated 2026-09-22) lists no prompt-mark feature. Integration is a user or terminal-supplied `prompt` function | [What's new in 7.7](https://learn.microsoft.com/en-us/powershell/scripting/whats-new/what-s-new-in-powershell-77), [PSReadLine release notes](https://learn.microsoft.com/powershell/module/psreadline/about/about_psreadline_release_notes), [WT docs](https://learn.microsoft.com/en-us/windows/terminal/tutorials/shell-integration) |
| bash | None. Uses `PROMPT_COMMAND`/`PS0`/`PS1` (bash ≥ 4.4 for PS0) or `bash-preexec` (MIT) | [WT docs](https://learn.microsoft.com/en-us/windows/terminal/tutorials/shell-integration), [bash-preexec LICENSE](https://raw.githubusercontent.com/rcaloras/bash-preexec/master/LICENSE.md) |
| cmd.exe | Only via `PROMPT` (`$e]133;…`). **Cannot report an exit code**, so there is no success/failure colouring | [WT docs](https://learn.microsoft.com/en-us/windows/terminal/tutorials/shell-integration) |
| cmd + Clink | Clink setting `terminal.shell_integration` (auto/on/off) sends WT-style integration codes. Clink is **GPL-3.0** and injects into cmd.exe | [clink.md](https://raw.githubusercontent.com/chrisant996/clink/master/docs/clink.md), [Clink LICENSE](https://raw.githubusercontent.com/chrisant996/clink/master/LICENSE) |

### 2. How terminals install integration, and what they build on it

| Terminal | Install / injection | Shells | Features built on it |
| --- | --- | --- | --- |
| **Windows Terminal** ([docs](https://learn.microsoft.com/en-us/windows/terminal/tutorials/shell-integration)) | **Manual.** The user edits the pwsh `prompt`, cmd `PROMPT`, `.bashrc`, `.zshrc` or fish `conf.d`. Marks are stable since 1.21, and `autoMarkPrompts` is on by default since 1.22 ([1.22 blog](https://devblogs.microsoft.com/commandline/windows-terminal-preview-1-22-release)) | pwsh, cmd (no exit code), bash ≥ 4.4, zsh, fish | Scrollbar marks coloured by exit code; `scrollToMark`; `selectCommand`/`selectOutput`; new tab in same cwd; "recent commands" Suggestions UI; experimental pwsh completion menu |
| **VS Code** ([docs](https://code.visualstudio.com/docs/terminal/shell-integration)) | **Automatic** "injecting arguments and/or environment variables" at launch. Manual fallback: `code --locate-shell-integration-path <shell>`. A nonce comes in via `VSCODE_NONCE` and is unset immediately | bash, zsh, fish, pwsh; Git Bash on Windows | Exit-code decorations and rerun menu; Ctrl+Up/Down navigation; sticky scroll; command guide; quick fixes (port in use, `git push` upstream); recent commands/dirs; cwd links; terminal IntelliSense |
| **kitty** ([docs](https://sw.kovidgoyal.net/kitty/shell-integration/)) | **Automatic** since 0.24. Sets `KITTY_SHELL_INTEGRATION`. zsh via `ZDOTDIR` (its `.zshenv` restores the user's). fish via a temporary `XDG_DATA_DIRS` entry. bash in POSIX mode with `ENV` pointing at the script, which then restores normal startup. **No files modified** | bash, zsh, fish | Jump to prompt; last command output in pager; click to move cursor; no confirm-close at a prompt; titles; clone shell; `kitten ssh` brings integration to remote hosts. Command-finished notifications (`notify_on_cmd_finish`, default min 5 s) are seen only in a [commit mirror](https://git.wessel.gg/mirrors/kitty/commit/24bb28b773c549368b639105b959388755b51ca7), not the docs |
| **Ghostty** ([docs](https://ghostty.org/docs/features/shell-integration)) | **Automatic.** Detects the shell by basename. Needs `GHOSTTY_RESOURCES_DIR`. macOS `/bin/bash` is not supported | bash, zsh, fish, elvish, nushell (no pwsh) | No confirm-close at a prompt; new split in same cwd; prompt redraw on resize; select output; `jump_to_prompt`; Alt+click cursor; optional `sudo`/`ssh-env`/`ssh-terminfo` wrappers. Only the *initial* shell gets integration |
| **WezTerm** ([docs](https://wezterm.org/shell-integration.html)) | Manual source of `wezterm.sh`. Auto-enabled only by Fedora/Debian/Arch packages via `/etc/profile.d`. Windows: OSC 7 from a cmd `PROMPT` or pwsh `prompt`, or Clink | bash, zsh; cmd/pwsh (cwd only) | Semantic zones; `ScrollToPrompt`; select output; user vars for status |
| **iTerm2** ([docs](https://iterm2.com/documentation-shell-integration.html)) | Opt-in "Load shell integration automatically" (3.5+) for login shells and SSH profiles; otherwise a curl installer that edits dotfiles. **Triggers** (regex) for hosts with no scripts | bash, zsh, fish, tcsh, xonsh | Marks (red on failure); "alert on next mark"; per-host command history and recent dirs; profile switching by host; scp upload/download; SSH integration (3.7+) |
| **Zellij 0.45** ([docs](https://zellij.dev/documentation/shell-integration.html)) | **No injection.** Consumes whatever the shell or other terminals' scripts emit | Any that emits 133/633 | Select command+output; prompt navigation; copy last output; **notifications for failed commands, or successes longer than `done_threshold_secs` (10 s)** |
| **Warp** ([blog](https://www.warp.dev/blog/block-model-behind-warps-agentic-development-environment), [subshell docs](https://docs.warp.dev/terminal/warpify/subshells)) | **Automatic** bootstrap for the launched shell. For nested shells, Docker, `poetry shell`, `wsl` and similar, Warp offers to "Warpify" and runs a setup script in-session. An rc-file DCS snippet (`SourcedRcFileForWarp`) skips the prompt | bash, zsh, fish (≥ 3.6 for subshells), PowerShell | Blocks, input editor, completions, highlighting, workflows, AI. See §4.1 |

**Long-command notifications** (relevant to R-004 edge pulse) exist as:

- Zellij's threshold-based notices;
- iTerm2's "alert on next mark";
- kitty's `notify_on_cmd_finish` (mirror source only).

All of them derive from the A/C/D marks plus timestamps. None needs extra shell cooperation.

### 3. Windows and ConPTY specifics

- **OSC ordering through ConPTY.**
  - [terminal#8698](https://github.com/microsoft/terminal/issues/8698), "Conpty 'pass-through'
    doesn't maintain order of operations", was closed as completed on 2024-08-01 with commit
    450eec4 / PR #17510 ("Goodbye VtEngine Edition"), the ConPTY rewrite that shipped in
    WT 1.22.
  - Before that, maintainers said "there will always be cases of this with our approach"
    (2021), and in 2023 that a fix was still needed.
  - The duplicate [terminal#17314](https://github.com/microsoft/terminal/issues/17314)
    (2024-05) showed an OSC between two strings coming out of ConPTY after both.
  - The 1.22 release notes describe the rewrite ("ConPTY v2") but say nothing explicit about
    OSC ordering ([1.22 blog](https://devblogs.microsoft.com/commandline/windows-terminal-preview-1-22-release)).
- **VS Code still compensates.** Its docs still say "ConPTY can misplace command decorations"
  and that it uses heuristics to correct them
  ([VS Code docs](https://code.visualstudio.com/docs/terminal/shell-integration), 2026-12-02).
  Whether that reflects the inbox ConPTY (only updated with OS upgrades) or also the bundled
  v2 is **not verified**. `terminal-core.md` already recommends bundling
  `Microsoft.Windows.Console.ConPTY`.
- **An older failure mode.** A 2022 Nushell report found that OSC 133 output broke rendering
  in WT, and suggested not emitting OSC 133 under ConPTY
  ([terminal#13710](https://github.com/microsoft/terminal/issues/13710)). It is probably
  superseded by ConPTY v2, but not verified.
- **cmd.exe has no exit code** in prompt-based integration. Both Warp and VS Code leave cmd
  out of their rich integration. Warp's
  [supported-shells page](https://docs.warp.dev/getting-started/supported-shells/) states
  "Windows Command Prompt (cmd.exe) is not currently supported" (issue #5882). A search
  snippet of Warp's
  [Windows Terminal migration page](https://docs.warp.dev/getting-started/migrate-to-warp/migrate-to-warp-from-windows-terminal/)
  appeared to list cmd. I didn't fetch that page, and the supported-shells page is
  authoritative.
- **WSL.** Paths in OSC 9;9 must be translated with `wslpath -w`. WT's zsh and fish samples
  do this.
- **PowerShell execution policy.** VS Code notes that pwsh integration requires permission to
  run scripts. An injected `-File`/dot-sourced script is subject to execution policy, and
  group policy can block it.

### 4. Terminals and tools that own or augment the input line

#### 4.1 Warp (app-owned input, blocks)

- **Licence and status.**
  - The client is open source since late April 2026 at
    [github.com/warpdotdev/warp](https://github.com/warpdotdev/warp).
  - The README says: "Warp's UI framework (the `warpui_core` and `warpui` crates) are
    licensed under the MIT license… The rest of the code… is licensed under the AGPL v3"
    ([README](https://raw.githubusercontent.com/warpdotdev/warp/master/README.md),
    [LICENSE-AGPL](https://raw.githubusercontent.com/warpdotdev/warp/master/LICENSE-AGPL),
    [Warp blog](https://www.warp.dev/blog/warp-is-now-open-source)).
  - The server and cloud agent platform remain closed (secondary reporting).
  - GPL-3.0 §13 allows combining with AGPL-3.0 works (our `LICENSE`, §13). Copying Warp code
    would bring AGPL's network-interaction clause onto those parts. Reading it for design
    ideas carries no such obligation.
- **Mechanism.**
  - Bootstrap scripts for bash (via bash-preexec), zsh, fish and PowerShell hook
    precmd/preexec and emit DCS+JSON.
  - Each block is a command-side grid (prompt and command) plus an output grid. It becomes
    largely immutable once the next block starts.
  - The **alt-screen is a separate grid outside the block list** and is replaced wholesale
    when the TUI exits.
  - Scrollback uses a packed `FlatStorage`. A `SumTree` gives O(log n) viewport lookups
    ([blog](https://www.warp.dev/blog/block-model-behind-warps-agentic-development-environment)).
- **Prompt.** Users choose a "Warp prompt" or "Shell (PS1)" as input type, so the user's PS1
  can be kept ([Warp docs](https://docs.warp.dev/terminal/appearance/prompt.md)). An earlier
  blog said PS1 was unsupported, so this changed over time.
- **Interactive programs (not verified for the terminal itself).** The only statement I found
  is from Warp's separate *Agent CLI* product. A search summary of its docs says input to a
  still-running command is forwarded to that process, so password prompts and REPLs work
  ([docs](https://docs.warp.dev/agents/cli/input-and-shell-commands/)). The alt-screen grid
  (above) covers full-screen TUIs. I found no Warp terminal doc on how line-mode interactive
  programs (password prompts, `python`, `read`) receive keystrokes. The terminal does offer
  notifications for long-running commands and password prompts (`long_running_threshold`,
  default 30 s) ([docs export](https://docs.warp.dev/_llms-txt/terminal.txt)).
- **Nested shells and SSH ("Warpify").**
  - Recognised commands include `bash`/`zsh`/`fish`, `docker`/`podman exec|run`,
    `poetry shell`, `wsl`, `gcloud compute ssh` and others. Users can add regexes or a
    denylist.
  - Requirements: bash, zsh or fish ≥ 3.6 must be the default shell in containers and SSH
    sessions.
  - In remote sessions, completions and highlighting run as **in-band background commands
    in a non-interactive subshell during idle time**. They can be disabled
    (`DisableInBandCommands`)
    ([docs](https://docs.warp.dev/terminal/warpify/subshells)).
  - Remote SSH hosts: macOS and Linux with bash or zsh only; Windows hosts are not supported
    (Warp FAQ in [docs export](https://docs.warp.dev/_llms-txt/terminal.txt)).
- **Known friction.** Some prompt frameworks (e.g. Powerlevel10k) were listed as
  incompatible with bootstrapping, in an older known-issues page
  ([known issues](https://docs.warp.dev/~/revisions/zYzsbzFaklYrr1LkzoZm/help/known-issues)).
  Current status was not verified.

#### 4.2 Wave Terminal

- Apache-2.0 ([LICENSE](https://raw.githubusercontent.com/wavetermdev/waveterm/main/LICENSE)).
- `package.json` on main says **0.14.5**. The release date was reported as 2026-04-16 by an
  aggregator, which is not verified.
- Since v0.8 it presents itself as working with "your standard terminal prompts and command
  completions… with all shells"
  ([v0.8 post](https://blog.waveterm.dev/introducing-the-new-wave-terminal-v08)). That
  suggests shell-owned input with its own block/layout UI. The post does not say whether v0.7
  had an app-owned command input; that is **not verified**. v0.14 added durable SSH sessions
  ([release notes](https://docs.waveterm.dev/releasenotes)).
- Integration uses `OSC 16162` plus OSC 7 (see §1.4).

#### 4.3 VS Code terminal IntelliSense (overlay on shell-owned input)

- The bundled `terminal-suggest` extension "provides terminal suggestions for zsh, bash,
  fish, and pwsh" and is enabled with `terminal.integrated.suggest.enabled`
  ([README](https://raw.githubusercontent.com/microsoft/vscode/main/extensions/terminal-suggest/README.md)).
- **Where completions come from**
  ([terminalSuggestMain.ts](https://raw.githubusercontent.com/microsoft/vscode/main/extensions/terminal-suggest/src/terminalSuggestMain.ts),
  read 2026-12-03):
  - **Fig specs:**
    - 14 VS Code-authored specs (`git`, `gh`, `npm`, `code`, `cd`, `set-location`, …);
    - about 100 "upstream" specs vendored from withfig/autocomplete by
      `scripts/update-specs.js`.
  - **Shell globals**, gathered by running a **separate child process** per shell type and
    **caching** the result per machine, remote and shell:
    - pwsh: `Get-Command … | ConvertTo-Json`;
    - bash: `compgen -b` plus `help <builtin>`;
    - zsh: `${(k)builtins}`;
    - fish: its own query.
    The docs say to run "Terminal: Clear Suggest Cached Globals" when new commands aren't
    picked up.
  - **File system:** files, folders and `cdPath`.
- **Limitation of this approach.** Functions and aliases defined in the *live* session after
  start-up aren't seen until the cache is refreshed, because globals come from a fresh process
  rather than from the user's running shell.
- Accepting a suggestion sends text into the shell. The shell still owns the line, its
  history and its key bindings.

#### 4.4 inshellisense (Microsoft, MIT)

- **Status.** 0.1.0 published 2026-11-10 ([npm](https://www.npmjs.com/package/@microsoft/inshellisense));
  0.0.1 GA was 2026-03-22.
  - README: "a terminal native runtime for autocomplete which has support for 600+ command line
    tools", on Windows, Linux and macOS.
  - Shells: bash, zsh, fish, pwsh, Windows PowerShell, cmd (experimental), xonsh, nushell
    ([README](https://raw.githubusercontent.com/microsoft/inshellisense/main/README.md)).
- **Architecture.**
  - It spawns the user's shell in `node-pty` and mirrors it in `@xterm/headless`.
  - Its own prompt-start and prompt-end OSC markers are injected via shell plugins; for cmd,
    via `PROMPT`.
  - It reads the command line from the emulated buffer and runs Fig specs
    (`@withfig/autocomplete` 2.675.0) against it.
  - "All other keys are passed through to the shell"; Tab, arrows and Esc are only captured
    while suggestions are visible
    ([package.json](https://raw.githubusercontent.com/microsoft/inshellisense/main/package.json),
    [isterm/pty.ts](https://raw.githubusercontent.com/microsoft/inshellisense/main/src/isterm/pty.ts)).
- **Relevance.** It is a working blueprint for the overlay/hybrid model inside a terminal we
  control. We already own the PTY and the grid, so no nested PTY is needed.

#### 4.5 Fig / Amazon Q / Kiro completion specs

- **Spec repository.** [withfig/autocomplete](https://github.com/withfig/autocomplete) is
  **MIT** ("Copyright (c) 2021 Hercules Labs Inc. (Fig)",
  [LICENSE](https://raw.githubusercontent.com/withfig/autocomplete/master/LICENSE)).
  - No archive notice; about 4,900 commits.
  - npm `@withfig/autocomplete` latest is 2.692.3 (ISC in npm metadata). The registry's
    "modified" timestamp is **2025-05-05**.
  - `@withfig/autocomplete-types` 1.31.0 has a registry "modified" timestamp of 2024-05.
  - **Activity appears to have slowed.** Commit dates were not verified.
- **Format.** Specs are **TypeScript modules** compiled to JS. They are declarative trees of
  subcommands, options and args, *plus* code:
  - generators with `script: [...]` (a command to run) and `postProcess: (out) => …`
    (JavaScript that parses its output);
  - custom generators;
  - `git.ts` imports an `ai` generator from `@fig/autocomplete-generators`;
  - `git.ts` has 31 script/postProcess sites in 9,812 lines.
  - Suggestions can carry **`isDangerous: true`**. Examples: `rm` options `-r/-R`, `-P` and
    `-f`; in `git.ts`, `pull --rebase` and `checkout -f/--discard-changes`
    ([git.ts](https://raw.githubusercontent.com/withfig/autocomplete/master/src/git.ts),
    [rm.ts](https://raw.githubusercontent.com/withfig/autocomplete/master/src/rm.ts)).
    - Per the type definitions: "If true, Fig will not enable its autoexecute
      functionality… We signal this by changing the icon to red"
      ([types/index.d.ts](https://raw.githubusercontent.com/withfig/autocomplete-tools/main/types/index.d.ts)).
    - It is a hand-curated hint, not a safety classification.
  - Consuming them from .NET therefore needs either an embedded JS engine to run generators,
    or a build-time conversion. The conversion handles the static parts and drops or
    re-implements generators.
- **Upstream product.** The Amazon Q Developer CLI repo states: "This open source project is
  no longer being actively maintained and will only receive critical security fixes. Amazon Q
  Developer CLI is now available as Kiro CLI, a closed-source product"
  ([README](https://raw.githubusercontent.com/aws/amazon-q-developer-cli/main/README.md)).
  The spec repo's future therefore depends on community and secondary consumers (VS Code,
  inshellisense, Carapace's bridge).

#### 4.6 Carapace

- **Versions and licence.** [carapace-bin](https://github.com/carapace-sh/carapace-bin) is MIT
  ([LICENSE](https://raw.githubusercontent.com/carapace-sh/carapace-bin/master/LICENSE)).
  - Latest **v1.8.5, 2026-11-23**; library `carapace` v1.18.2, 2026-11-11 (Go module proxy).
  - It is "a multi-shell multi-command argument completer".
- **Shells:** Bash, Cmd (experimental, via Clink), Elvish, Fish, Nushell, Oil, PowerShell,
  Tcsh (experimental), Xonsh, Zsh ([docs](https://carapace-sh.github.io/carapace-bin/)).
- **Bridges** to other completion systems ([docs](https://carapace-sh.github.io/carapace-bin/print.html)):
  argcomplete, aws, bash, carapace, clap (experimental), click, cobra, complete, fish,
  inshellisense, jj, kingpin, kitten, powershell, urfavecli, yargs, zsh.
  - They are enabled with `CARAPACE_BRIDGES='zsh,fish,bash,inshellisense'`.
  - User YAML specs live in `~/.config/carapace/specs`.
- **Programmatic use.** `<cmd> _carapace export <args…>` prints JSON with `version`,
  `messages`, `nospace`, `usage`, and `values[]` (`value`, `display`, `description`, `style`,
  `tag`) ([export docs](https://carapace-sh.github.io/carapace/carapace/export.html)).
  - I did not verify running the top-level `carapace <completer> export …` form against
    carapace-bin.
- **PowerShell setup.** It needs `Set-PSReadlineKeyHandler -Key Tab -Function MenuComplete`.
  Completer priority on Windows is: user, system, matching shell, windows, common, bridge.

#### 4.7 Shell-native completion APIs a .NET app can call

- **PowerShell (best fit).**
  - `System.Management.Automation.CommandCompletion.CompleteInput(string input, int
    cursorIndex, Hashtable options[, PowerShell ps])` invokes `TabExpansion2`. It returns
    completions with a replacement start and length
    ([API docs](https://learn.microsoft.com/en-us/dotnet/api/system.management.automation.commandcompletion.completeinput)).
  - **`Microsoft.PowerShell.SDK` 7.7.0**: MIT, published 2026-11-10, has a **net11.0**
    dependency group ([NuGet](https://www.nuget.org/packages/Microsoft.PowerShell.SDK/7.7.0)).
  - The same SDK provides the PowerShell tokenizer and parser for syntax highlighting.
  - **Caveat:** an in-process runspace is *not* the user's live pwsh session. It lacks their
    profile, aliases, functions, `$PWD` and loaded modules unless they are replicated.
    Querying the live session requires a round-trip through the PTY, as Windows Terminal's
    experimental protocol and Warp's in-band commands do.
- **PowerShell predictors.** PSReadLine 2.2.2+ on PowerShell 7.2+ loads `ICommandPredictor`
  plugins, which are binary .NET modules registered with `SubsystemManager`.
  - Predictors **must answer within 20 ms**. The list view doesn't support multi-line
    suggestions ([docs](https://learn.microsoft.com/en-us/powershell/scripting/dev-cross-plat/create-cmdline-predictor),
    2025-12-08).
  - This is a way to put AI or library suggestions into a **shell-owned** pwsh line. A
    local LLM must answer asynchronously or from a cache to meet 20 ms.
- **fish.** `complete -C "<string>"` "makes complete try to find all possible completions
  for the specified string" ([fish docs](https://fishshell.com/docs/current/cmds/complete.html),
  page for fish 4.9.3).
- **bash.** `compgen` (VS Code uses `compgen -b`). Invoking programmable completions
  (`complete -F` functions) from outside an interactive session is possible but brittle. That
  is general knowledge, not verified here.
- **zsh.** There is no clean non-interactive completion API. Community tools capture
  completions by driving zsh in a `zpty`. Not verified here.

### 5. Shell-owned vs app-owned input

| Capability | Shell-owned (+ OSC 133 / overlay) | App-owned editor (Warp-style) |
| --- | --- | --- |
| **Tab completion** | The user's real completions (PSReadLine, bash-completion, zsh `compsys`, fish), which see live session state. A GUI popup is possible as an overlay (VS Code, inshellisense) but must coexist with the shell's own Tab handling | Uniform GUI completions across shells, but completion data must be rebuilt from specs, Carapace, PowerShell SDK and live-session queries. Risk of being worse than zsh/fish native completions for power users |
| **Syntax highlighting** | Only what the shell does (PSReadLine colours, fish, zsh-syntax-highlighting). The terminal can't recolour the line safely because the shell redraws it | Full control: a per-shell tokenizer (PowerShell parser in-process; tree-sitter-bash and others) and consistent theming |
| **AI suggestions** | Ghost text needs the shell's cooperation (pwsh `ICommandPredictor`, zsh-autosuggestions-like plugins), or an overlay drawn over the grid. Accepting means typing into the PTY | Natural: inline ghost text, multi-line, explain/fix, with no shell plugin. Latency can't block typing. Easy to gate execution behind D-012 approval, because the app sees the whole line before the shell does |
| **Command-library insertion** (placeholders) | Insert by typing or bracketed-pasting into the PTY. Placeholder filling has to happen in a dialog *before* insertion | Placeholders become editable fields in the editor (navi/Warp-workflow style) |
| **Exit codes and edge pulse (R-004)** | The same in both models: comes from `133;D` / hooks | The same |
| **User muscle memory** | Preserved: vi/emacs modes, custom PSReadLine bindings, zle widgets, history search | Must re-implement key bindings, history search and multi-line rules. Users' existing line-editor config is lost at our prompt |
| **TUIs, REPLs, passwords** | Nothing to do | Needs reliable "at prompt" detection and immediate passthrough. Warp gives the alt-screen its own grid. How Warp routes keystrokes to line-mode programs was not verified from terminal docs |
| **ssh, nested shells, containers** | Works everywhere; integration only if the remote shell emits marks | Needs a re-bootstrap per session (Warp's "Warpify", kitty's `kitten ssh`, Ghostty's `ssh-env`), or a fallback |
| **cmd.exe** | Works (no exit codes) | Possible only by typing lines into cmd; no reliable command-finished or exit code without Clink |
| **Accessibility / IME** | The terminal grid's existing support | An editor control gives better IME and screen-reader support than a grid, which is a plus. VS Code even swaps in a PSReadLine build with screen-reader mode |
| **Risk** | Low | High. Shell and plugin incompatibilities (Warp lists prompt frameworks); every shell needs a bootstrap |

### 6. Command-library and cheat-sheet sources

| Source | Content licence | Tool licence | Format | Activity | GPL-3.0 fit |
| --- | --- | --- | --- | --- | --- |
| **tldr-pages** ([LICENSE.md](https://raw.githubusercontent.com/tldr-pages/tldr/main/LICENSE.md)) | **CC BY 4.0** | `scripts/` MIT | Markdown; `{{placeholder}}` in commands; platforms `common`, `linux`, `osx`, `windows`, … (e.g. `pages/windows/robocopy.md`) | Active. Node client `tldr` 3.5.0 (2026-03-30); Rust client tealdeer 1.9.1 (2026-10-24) | FSF: CC BY 4.0 "is compatible with all versions of the GNU GPL" ([FSF list mirror, 2026-08-25](https://www.southampton.ac.uk/~qs2g22/mirror/www.gnu.org/licenses/license-list.html)). Must keep attribution and a licence notice |
| **navi** ([LICENSE](https://raw.githubusercontent.com/denisidoro/navi/master/LICENSE)) | Community `denisidoro/cheats` is **CC0** ([LICENSE](https://raw.githubusercontent.com/denisidoro/cheats/master/LICENSE)) | Apache-2.0; navi 2.24.0 (2026-02-22, crates.io) | `.cheat`: `% tags`, `# description`, command with `<var>`, `$ var: <shell cmd>` value generators ([syntax](https://raw.githubusercontent.com/denisidoro/navi/master/docs/cheatsheet/syntax/README.md)) | Moderate | CC0 and Apache-2.0 are compatible. **`$ var:` lines run shell commands**, so treat them as untrusted (D-012) |
| **cheat.sh** ([README](https://raw.githubusercontent.com/chubin/cheat.sh/master/README.md)) | **Mixed**: aggregates chubin/cheat.sheets (MIT), tldr-pages (CC BY), cheat/cheat, learnxinyminutes, StackOverflow (CC BY-SA) and others | Server MIT | HTTP service (`curl cheat.sh/tar`) or self-hosted | Unclear | Per-upstream review needed. StackOverflow is CC BY-SA. The online service conflicts with D-018 (local only) and leaks queries |
| **Warp workflows** ([repo](https://raw.githubusercontent.com/warpdotdev/workflows/main/README.md), [LICENSE](https://raw.githubusercontent.com/warpdotdev/workflows/main/LICENSE)) | Apache-2.0 | n/a | YAML: `name`, `command` with `{{arg}}`, `tags`, `description`, `source_url`, `author`, `shells`, `arguments[name, description, default_value]` ([FORMAT.md](https://raw.githubusercontent.com/warpdotdev/workflows/main/FORMAT.md)) | Also served at commands.dev | Apache-2.0 is compatible with GPL-3.0. **Provenance caveat:** FORMAT.md's `author`/`source_url` fields give "if this workflow was generated from StackOverflow" as their example. StackOverflow content is CC BY-SA. Individual entries were not checked |
| **Fig specs** (see §4.5) | MIT | n/a | TypeScript | Slowing | Compatible; also a source of per-option descriptions and `isDangerous` |

## Options compared

| Option | Platforms | NativeAOT compatible? | Licence | Maturity / activity | Notes |
| --- | --- | --- | --- | --- | --- |
| OSC 133 marks (consume and emit) | All | N/A (protocol) | Open convention | Universal: WT, VS Code, kitty, Ghostty, WezTerm, iTerm2, Zellij; native in fish 4.x | Minimum for prompt navigation, exit-code marks and edge pulse. Extensions (`k=s`, `cmdline_url`, `click_events`) vary |
| OSC 633 (VS Code) | All | N/A | Open (documented by Microsoft) | Mature; VS Code and Zellij | Adds the explicit command line (`E`) with a nonce, plus properties. Best base for our own scripts |
| OSC 7 / 9;9 / 1337 cwd | All | N/A | Open | Universal | Accept all; emit OSC 7 (POSIX shells) and 9;9 or 633 `Cwd` (pwsh) |
| Private DCS/OSC JSON channel (Warp, Wave style) | All | N/A | Ours | Warp, Wave | Needed for richer metadata (git state, env, completions). Must be nonce-protected |
| `bash-preexec` | bash | N/A (script) | MIT | Widely used (Warp, Wave) | Gives bash preexec/precmd. Conflicts with other `PROMPT_COMMAND`/DEBUG-trap users; Wave bails out under `extdebug` |
| Clink for cmd | Windows | N/A (separate process; DLL-injects into cmd) | **GPL-3.0** | Active (version not checked) | Only route to rich cmd integration and completions. Ship it as an optional, separate component |
| PowerShell SDK in-process (`CompleteInput`, parser) | Win/macOS/Linux | **Not verified; likely no** (heavy reflection). R2R is fine (D-005) | MIT | 7.7.0, 2026-11-10, net11.0 | Excellent pwsh highlighting and completions, but not the user's live session state. Large dependency |
| PSReadLine `ICommandPredictor` module | Where pwsh 7.2+ runs | Runs inside pwsh, so N/A for our host | MIT (PowerShell) | Stable since 2021 | Puts AI and library suggestions into a shell-owned pwsh line. 20 ms budget |
| Fig specs + embedded JS engine | All | Depends on engine (not verified) | Specs MIT | Slowing (npm 2025-05; upstream product closed) | Richest static spec corpus (600+). Generators are JS. VS Code and inshellisense use it |
| Carapace (`_carapace export` subprocess) | Win/macOS/Linux | **Yes** (out-of-process Go binary) | MIT | Very active (v1.8.5, 2026-11-23) | Many completers plus bridges to fish, zsh, bash and inshellisense. JSON contract. Matches the extensions-aot.md out-of-process direction |
| Overlay on shell-owned line (VS Code / inshellisense model) | All | Yes (our code) | Ours (ideas from MIT projects) | Proven in VS Code and inshellisense | Read the line between `B` and the cursor from our grid; popup or ghost text; insert by typing into the PTY. Works over ssh and in nested shells when marks are present |
| App-owned editor (Warp model) | All | Yes (our code) | Ours (Warp is AGPL-3.0; reference only unless we accept AGPL parts) | Proven only by Warp | Highest UX ceiling and highest cost. Per-shell bootstrap and Warpify-like re-bootstrap needed |
| tldr-pages | Data | N/A | CC BY 4.0 (content) | Active | Attribution UI and NOTICE needed. Has Windows pages |
| navi cheats | Data | N/A | CC0 (cheats); Apache-2.0 (tool) | Moderate | Best placeholder and value-generator format; the generators execute commands |
| Warp workflows | Data | N/A | Apache-2.0 | Moderate | YAML with typed arguments; check entries that may come from StackOverflow (per the `source_url`/`author` fields) |
| cheat.sh | Online/data | N/A | Mixed | Unclear | Doesn't fit "local only"; mixed upstream licences |

## Implications for the design

**Realistic design options**, from least to most ambitious:

- **(A) Shell-owned plus integration.** This is Windows Terminal and VS Code without
  IntelliSense. It covers edge pulse, marks, navigation, selection and cwd. It does not meet
  D-002 or R-011's goals.
- **(B) Shell-owned plus overlay (hybrid).** This is the VS Code IntelliSense and
  inshellisense model:
  - our popup and ghost text are drawn over the grid;
  - the line is read from the grid between the `133;B` mark and the cursor;
  - the result is inserted by writing to the PTY.
  It works with any shell that emits marks, including over ssh. It keeps users' line editors
  and gives AI and library features in every session.
- **(C) App-owned editor at integrated prompts, with (B) and then passthrough as fallbacks.**
  This is closest to D-002. The editor appears only when our injected integration has
  confirmed an idle prompt in a known shell. Otherwise the session degrades to (B), or to
  plain passthrough when there are no marks.
- **(D) App-owned everywhere (Warp).** Requires re-bootstrapping every nested or remote shell.
  Warp still limits remote hosts to bash and zsh on macOS and Linux, and has no Windows remote
  hosts.

The evidence suggests **(C) built on top of (B)**. Build the shared parts once and treat the
full editor as a mode:

- integration scripts;
- prompt state machine;
- completion engine;
- popup and ghost-text UI;
- PTY insertion.

That keeps D-002's benefits locally and limits risk.

**For Q-040 specifically:**

1. **"At a prompt" detection.**
   - Use our own injected scripts, emitting OSC 633 (A/B/C/D/E/P) plus OSC 133 for
     compatibility, and a nonce as VS Code does.
   - State machine:
     - after `A` and `B` with no `C`, the shell is at a prompt;
     - after `C`, a program is running, so use passthrough;
     - alt-screen on means passthrough, always.
   - Also treat these as "not at prompt":
     - a PS2 continuation (`k=s`);
     - output that arrives after `B` without `C` (e.g. async prompt redraws).
   - Without `C` (pwsh without PSReadLine, cmd), only (B) is safe.
   - **Inject automatically**, kitty-style, with no dotfile edits:
     - zsh: `ZDOTDIR` shim (kitty-documented);
     - bash: `--posix` + `ENV` (kitty-documented);
     - fish: `XDG_DATA_DIRS` (kitty-documented);
     - pwsh: launch arguments that dot-source our script. This is a **proposal to be tested**;
       VS Code's exact pwsh arguments were not read.
   - Detect a shell's native OSC 133 (fish 4.x, newer zsh) and avoid double marks.
2. **Completion sources and priority.**
   - pwsh:
     - live-session `TabExpansion2`, via an in-band request like WT's experimental protocol;
     - backed by an in-process PowerShell SDK runspace for highlighting and fast static
       completion.
   - bash, zsh and fish: Carapace (MIT, out-of-process JSON) with its fish, zsh and bash
     bridges.
   - Also: `complete -C` for fish, the file system, history, the command library and AI
     (asynchronous, never blocking a keystroke).
   - **Fig specs are optional.** Their JavaScript generators make them costly in .NET.
     Carapace already bridges inshellisense, the Fig-spec runtime.
3. **Handing the line to the shell.** This is a proposal to be tested; none of it was verified
   against sources here.
   - Write it to the PTY as bracketed paste followed by Enter, or as plain text when the shell
     hasn't enabled bracketed paste.
   - The shell then records history and runs it exactly as typed.
   - Verify that the shell's own line editor is empty first: send a kill-line or Ctrl+U
     equivalent only if we own the prompt.
   - Multi-line input needs per-shell rules. For example, a newline sent outside bracketed
     paste is likely to execute each line. Test per shell (PSReadLine, readline, ZLE, fish).
4. **ssh and nested shells.**
   - Detect them from the `C` command text (`ssh`, `docker exec`, `wsl`, `bash`, …), as
     Warp's subshell list does.
   - Offer to bootstrap, or fall back to (B) or passthrough.
   - Ghostty's `ssh-env`/`ssh-terminfo` and `kitten ssh` show the opt-in wrapper approach.

**R-004 (edge pulse).** Build it from `133;D`/`633;D` exit codes plus `C`→`D` duration.
Precedents:

- Zellij's 10 s threshold;
- Warp's 30 s `long_running_threshold`, plus password-prompt notifications;
- kitty's `notify_on_cmd_finish` (5 s minimum, from a mirror only).

cmd without Clink has no exit code, so use a neutral pulse there.

**D-012 / Q-042 (safe-command classification).**

- An app-owned or overlay editor sees the full command line before the shell does. That is
  where AI-proposed commands are gated.
- Fig's `isDangerous` flag is a hand-curated "don't auto-execute" hint on some options
  (e.g. `rm -rf`, `git checkout -f`). The PowerShell AST, with verbs such as
  `Remove-*`/`Set-*` versus `Get-*`, is another possible input to a classifier. Neither is a
  complete safety classification.
- navi `$ var:` generators and Fig `script` generators execute commands themselves, so they
  must go through the same policy.

**D-010 (llama.cpp) and AI suggestions.**

- Ghost text must be asynchronous, cancellable on each keystroke, and never on the typing
  path.
- In a shell-owned pwsh line, a predictor has a hard 20 ms budget. Only cached or precomputed
  AI suggestions fit, so the app-owned or overlay path suits a local LLM better.

**D-018 / D-011 (library sources).**

- Ship **tldr-pages** (CC BY 4.0: attribution screen plus NOTICE), **navi cheats** (CC0) and
  **Warp workflows** (Apache-2.0; check entries whose `source_url` points to StackOverflow)
  as importable local data.
- Avoid **cheat.sh** as a runtime service.
- Keep each entry's source and licence label. D-018 already plans a source label per entry.

**Licensing.**

- Warp's client is AGPL-3.0. GPL-3.0 §13 allows combining, but copying code would bring AGPL
  terms onto those parts. Use it as a design reference only.
- Clink is GPL-3.0, which is fine to bundle or recommend.
- Carapace, inshellisense, bash-preexec, Fig specs and the PowerShell SDK are MIT.

## Uncertainties

- **ConPTY v2 and OSC ordering.** Whether the bundled ConPTY (1.25.x) now delivers OSC 133/633
  in order relative to text is unconfirmed. #8698 is closed against the rewrite, but VS Code
  still documents misplaced decorations. **Needs a spike** with pwsh and bash (WSL) on the
  bundled ConPTY.
- **Native OSC 133 in zsh and Nushell.** The zsh release that ships it was not identified,
  and the Nushell claim came from a secondary source.
- **PowerShell.** I found no evidence of built-in OSC 133 in PowerShell 7.6/7.7 or PSReadLine
  2.4.5, but did not read the full changelogs.
- **Warp on Windows and cmd.** The supported-shells page says cmd is not supported. A search
  snippet of the migration page suggested otherwise; that page was not fetched. Warp's
  PowerShell bootstrap details (how it hooks PSReadLine) were not read from source.
- **Warp and interactive programs.** How Warp's terminal (not the Agent CLI) routes keystrokes
  to running line-mode programs such as password prompts and REPLs was not verified.
- **Wave Terminal.** The v0.8+ input model is inferred from marketing text, and whether v0.7
  had an app-owned input is not verified. The v0.14.5 release date is from an aggregator.
- **Package dates.** npm dates are the registry's "modified" timestamps, which can move
  without a release.
- **kitty `notify_on_cmd_finish`.** Seen only in a commit mirror; defaults were not checked
  against the current docs.
- **Fig specs.** The repository's last commit date and the exact spec count were not verified
  ("600+" is from the inshellisense README). The npm `@withfig/autocomplete` licence field
  says ISC while the repo LICENSE is MIT; both are GPL-compatible.
- **Carapace.** I did not run `carapace <cmd> _carapace export` end to end, and did not check
  Windows/pwsh export behaviour or latency.
- **NativeAOT.** Microsoft.PowerShell.SDK's NativeAOT and trimming status, and any .NET JS
  engine's (e.g. Jint) suitability for Fig generators, were not verified. R2R (D-005) makes
  this less pressing.
- **Clink.** Its current version, and whether its integration codes include exit codes for
  cmd, were not checked.
- **Semantic-prompts spec.** The primary text of Per Bothner's proposal (the `N`/`P`/`L`/`I`
  and `aid=` semantics) could not be fetched; the details come from Zellij's docs.
- **gnu.org.** The FSF list was read from a mirror (dated 2026-08-25) because gnu.org returned
  HTTP 503.
- **cheat.sh upstreams.** The licences of cheat/cheatsheets and learnxinyminutes were not
  checked.

## Fact-check notes

Fact-check pass on 2026-12-03. This file already had its own fact-check pass, so this one
re-checked a single claim.

- **Confirmed: Warp licence split.** The repo README says "Warp's UI framework (the `warpui_core`
  and `warpui` crates) are licensed under the MIT license. The rest of the code in this repository
  is licensed under the AGPL v3"
  ([README](https://raw.githubusercontent.com/warpdotdev/warp/master/README.md), read directly).
  Under a GPLv3 project, the MIT crates can be reused. The FSF says GPLv3 and AGPLv3 modules may
  be linked (FAQ #AGPLGPL, read from the
  [FSF mirror](https://www.southampton.ac.uk/~qs2g22/mirror/www.gnu.org/licenses/gpl-faq.html)),
  but AGPL-covered parts keep their network-use clause (GPLv3 section 13).
- **Not re-checked in this pass:** the other shell-integration claims (Windows Terminal and VS Code
  docs, ConPTY #8698, VS Code terminal-suggest, Fig specs, Amazon Q/Kiro, Carapace, the PowerShell
  SDK, PSReadLine predictors, tldr-pages/CC BY).
