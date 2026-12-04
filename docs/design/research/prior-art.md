# Prior art: structured, in-process command shells

Checked: 2026-12-03

> **Context.** This research is for the direction the owner gave on 2026-12-03. xTerminal is
> its own command environment. Commands are C# code that runs in-process and returns structured
> results. For example, `Copy Folder ToHere` runs C# directory-copy code. There is deliberately
> **no** PTY/ConPTY, no VT/ANSI emulator and no screen grid. That direction conflicts with
> D-001 ("terminal emulator, not a new shell") and D-043 ("write our own terminal engine") in
> `decisions.md`. This file doesn't edit those entries. Recording the change is a decision-log
> task. Findings are evidence, not decisions.
>
> **How things were checked.** Primary sources: Microsoft Learn pages (read raw, with their
> `ms.date`), the PowerShell engine source on GitHub (pinned to a commit), the Nushell book
> markdown from its docs repo, the Elvish, xonsh, fish, Oils and Eshell docs, the NuGet and
> crates.io registries, William Cook's HOPL-III AppleScript paper, and Erlewine's Ubiquity paper.
> Secondary sources are marked as such.
>
> **Gaps.** The GitHub API wasn't reachable from this session, so repository archive flags and
> issue bodies were read through raw files or web pages instead. gnu.org returned HTTP 503, so
> the Eshell manual was read from a static mirror and doc.emacsen.de.

## Summary

- **PowerShell is the closest prior art for the command model, and it's .NET.** Cmdlets are
  .NET classes. Typed properties with attributes are the parameters. The runtime does parsing,
  binding, validation, errors and formatting. The same metadata drives `Get-Command`, help and
  tab completion. A C# command model can copy this almost one to one.
- **PowerShell, Nushell, Elvish and xonsh all sit inside a real terminal.** They hand that
  terminal to an external program whenever its output isn't redirected. So they are prior art
  for the *command model only*. They are not prior art for running externals without a terminal.
- **The real precedents for "no terminal" are PowerShell ISE and Emacs Eshell, with Jupyter
  `!` on Windows as a weaker third.** In all of them the output surface is not a terminal
  emulator. ISE (by inference from the PowerShell 7 engine source; ISE itself shipped with
  Windows PowerShell 2.0-5.1, whose engine source has not been published as far as this pass
  found) and IPython on Windows (per a 2014 maintainer
  post) capture externals through pipes. They work for batch tools and fail for interactive or
  full-screen programs. ISE and Eshell dealt with that failure the same way: a list of
  known-interactive programs that get sent to a separate real console or terminal window
  (ISE `$psUnsupportedConsoleApplications` plus `Start-Process`; Eshell "visual commands").
- **PowerShell's engine already has a "GUI host, no console" code path.** In a process with no
  console, `NativeCommandProcessor` allocates a hidden console and then always redirects
  native-command IO (`AlwaysCaptureApplicationIO`). That is the Windows mechanism xTerminal
  would need too. The hidden console is a classic Windows console that nobody renders or
  parses. It is not a pseudo-terminal and involves no VT emulation.
- **Native-command argument passing was hard for PowerShell to get right.** Version 7.3
  added `$PSNativeCommandArgumentPassing`. Windows still defaults to a hybrid mode that keeps
  the old behaviour for `cmd.exe`, batch files and script hosts. Lesson: pass an argument
  *array* (`ProcessStartInfo.ArgumentList`). Never build a command line by concatenating
  strings. Special-case `.cmd`/`.bat`.
- **Byte versus text matters.** PowerShell corrupted binary data between native commands
  until 7.4. Nushell decodes external output as UTF-8 and falls back to binary if that fails.
  If you pipe a table to an external program, Nushell sends the *rendered table*, which
  surprises users. Conversions between structured data and bytes should be explicit.
- **English-like syntax is easy to read and hard to write.** The AppleScript designer's
  retrospective says this outright. Ubiquity, an English-like command line in Firefox, solved
  ambiguity by *showing a ranked list of candidate parses before running anything*. It also
  modelled modifiers ("to", "from", "with") as semantic roles. Both lessons apply directly to
  `Copy Folder ToHere`.
- **For C# snippets: Roslyn scripting works in-process but leaks.** Every
  `CSharpScript.EvaluateAsync` call creates an assembly that is never unloaded. The issue
  (roslyn#41722) has been open since 2020. `dotnet run app.cs` is out-of-process and needs the
  SDK. Polyglot Notebooks and .NET Interactive were deprecated in 2026.
- **The .NET command libraries are current.** System.CommandLine 3.0.0 went stable on
  2026-11-10, with completion sources built in. Spectre.Console.Cli has typed settings and a
  `CancellationToken` in `Execute`. Microsoft.PowerShell.SDK 7.7.0 targets **net11.0** (also
  2026-11-10), so hosting PowerShell in-process is an option for a .NET 11 app.

## Findings

### 1. PowerShell

#### 1.1 Cmdlets as .NET classes

- Microsoft's cmdlet overview says a cmdlet "is implemented in a .NET class that's compiled
  into a .NET assembly". It lists how cmdlets differ from other shells' commands: "Cmdlets are
  instances of .NET classes; they aren't stand-alone executables", and "Cmdlets don't generally
  do their own parsing, error presentation, or output formatting. Parsing, error presentation,
  and output formatting are handled by the PowerShell runtime." ([Cmdlet
  overview](https://learn.microsoft.com/en-us/powershell/scripting/developer/cmdlet/cmdlet-overview),
  ms.date 2026-07-13)
- **Shape of a cmdlet:**
  - a `[Cmdlet]` attribute on the class,
  - public properties marked as parameters,
  - overrides of `BeginProcessing`, `ProcessRecord` (once per input record) and `EndProcessing`,
  - `StopProcessing`, "used to stop processing when the user stops the cmdlet asynchronously
    (for example, by pressing CTRL+C)".

  Parameter sets, dynamic parameters and `ShouldProcess` (WhatIf/Confirm) are all declared,
  not hand-coded. ([same page](https://learn.microsoft.com/en-us/powershell/scripting/developer/cmdlet/cmdlet-overview))
- **Hosting is first-class.** An app can add cmdlet classes to an `InitialSessionState`,
  including an empty "constrained runspace". It can then drive pipelines with
  `PowerShell.Create().AddCommand(...).AddParameter(...).Invoke()`. Calling `AddCommand`
  twice pipes the first command into the second. ([Host
  quickstart](https://learn.microsoft.com/en-us/powershell/scripting/developer/hosting/windows-powershell-host-quickstart))
- **The hosting SDK targets .NET 11.** `Microsoft.PowerShell.SDK` 7.7.0 was published
  2026-11-10 with a `net11.0` target group (NuGet registration and nuspec,
  [nuget.org/packages/Microsoft.PowerShell.SDK](https://www.nuget.org/packages/Microsoft.PowerShell.SDK)).
  PowerShell 7.6 (LTS, .NET 10) shipped on 2026-03-18
  ([announcement](https://devblogs.microsoft.com/powershell/announcing-powershell-7-6/)).

#### 1.2 Object pipeline and parameter binding

- **Pipeline binding is by type, by name, and one object at a time.** A parameter accepts
  pipeline input **ByValue** (the type matches or can be converted) or **ByPropertyName** (the
  input object has a property with the parameter's name). `IEnumerable` input is enumerated
  and sent one item at a time. Strings and dictionaries are exceptions.
  ([about_Pipelines](https://learn.microsoft.com/en-us/powershell/module/microsoft.powershell.core/about/about_pipelines),
  ms.date 2025-12-28)
- **Binding failures are hard to debug.** about_Pipelines needs a whole section on
  `Trace-Command -Name ParameterBinding` because users can't otherwise see why an object didn't
  bind. ([same](https://learn.microsoft.com/en-us/powershell/module/microsoft.powershell.core/about/about_pipelines#investigating-pipeline-errors))
- **stdin isn't part of the object pipeline.** "stdin isn't connected to the PowerShell pipeline
  for input." ([same](https://learn.microsoft.com/en-us/powershell/module/microsoft.powershell.core/about/about_pipelines))

#### 1.3 Verb-noun naming and discoverability

- **There is a fixed list of approved verbs, each with an action definition and a list of
  "synonyms to avoid".** For example, `Copy` means "Copies a resource to another name or to
  another container", and the synonyms to avoid are `Duplicate`, `Clone`, `Replicate` and
  `Sync`. "Don't use a synonym of an approved verb. For example, always use `Remove`, never use
  `Delete`." Pairs are defined (`New` vs `Add`, `Get` vs `Read`, `Invoke` vs `Start`).
  ([Approved
  verbs](https://learn.microsoft.com/en-us/powershell/scripting/developer/cmdlet/approved-verbs-for-windows-powershell-commands),
  ms.date 2026-03-30)
- **`Get-Command` reads metadata "directly from the command code, unlike `Get-Help`".** It
  can filter by `-Verb`, `-Noun`, `-ParameterName` and `-ParameterType`. Example 15 finds
  "cmdlets that accept the type of objects that any command returns". It also supports
  `-UseFuzzyMatching` (Damerau-Levenshtein) and `-UseAbbreviationExpansion` (`i-psdf` →
  `Import-PowerShellDataFile`). With an exact name, it auto-imports the module that contains
  the command. ([Get-Command](https://learn.microsoft.com/en-us/powershell/module/microsoft.powershell.core/get-command),
  ms.date 2026-01-18)
- **Command-not-found suggestions became pluggable.** In 7.6 they became an extensible
  "feedback provider". The `CommandPredictor` subsystem (predictive IntelliSense plugins) also
  went mainstream. ([Experimental
  features](https://learn.microsoft.com/en-us/powershell/scripting/learn/experimental-features),
  ms.date 2026-04-20)
- **A verb-less fallback exists but is discouraged.** If a name doesn't resolve, PowerShell
  tries `Get-<name>`. The docs advise against relying on it: "External programs with the same
  name are resolved first", and `Get-Help` and `Get-Command` don't recognise the short form.
  ([about_Parsing](https://learn.microsoft.com/en-us/powershell/module/microsoft.powershell.core/about/about_parsing),
  ms.date 2026-06-29)

#### 1.4 Tab completion from parameter metadata

There is a ladder of mechanisms, from declarative to custom
([about_Functions_Argument_Completion](https://learn.microsoft.com/en-us/powershell/module/microsoft.powershell.core/about/about_functions_argument_completion),
ms.date 2026-01-18):

1. **Enums.**
2. **`ValidateSet`**: validates the value and completes it. `IValidateSetValuesGenerator`
   provides dynamic sets.
3. **`ArgumentCompletions`**: suggestions only, no validation.
4. **`ArgumentCompleter`**: receives the command name, parameter name, word to complete, the
   command AST, and `fakeBoundParameters` (the parameters already typed). That lets a
   completer depend on earlier arguments.
5. **`IArgumentCompleter` plus `IArgumentCompleterFactory`** (7.2+): reusable, parameterised
   completer attributes such as `[DirectoryCompleter(...)]`.
6. **`Register-ArgumentCompleter`**: attaches a completer to commands you don't own.

#### 1.5 Formatting system

- **Data is separated from view.** "The formatting affects the display only. It doesn't affect
  which object properties are passed down the pipeline." Views (Table, List, Wide, Custom) are
  selected by .NET type name (`<ViewSelectedBy><TypeName>`). The first matching view wins.
  Formatting "is applied just before the data is presented to the user". Since PowerShell 6
  the default views are defined in PowerShell source code instead of `.ps1xml` files.
  ([about_Format.ps1xml](https://learn.microsoft.com/en-us/powershell/module/microsoft.powershell.core/about/about_format.ps1xml),
  ms.date 2026-01-18)
- **Known pitfall:** `Format-*` cmdlets emit formatting objects, not the original data. That's
  why "format last" is folk advice. (General PowerShell knowledge; I didn't find a single
  official page that states it as a rule.)

#### 1.6 How PowerShell runs native executables

- **Redirect only when someone consumes the output.** `NativeCommandProcessor.CalculateIORedirection`
  redirects stdout *unless* the native command is last in the pipeline and its output goes to
  the default outputter. In that case it runs "standalone", connected to the real console.
  ([source, pinned to master @ a9cd045, lines
  1779-1869](https://github.com/PowerShell/PowerShell/blob/a9cd0454d4d8e47d158b36b913dd3b73638ed01c/src/System.Management.Automation/engine/NativeCommandProcessor.cs#L1779-L1869))
- **GUI-host path (the most relevant finding for xTerminal).** On Windows desktop, for a
  console application, the engine calls `ConsoleVisibility.AllocateHiddenConsole()`. If the
  process has no console, that function calls `AllocConsole()`, hides the window with
  `SW_HIDE`, restores the foreground window, and sets `AlwaysCaptureApplicationIO = true`.
  From then on, "native commands will always be run redirected".
  ([source, lines
  2464-2517](https://github.com/PowerShell/PowerShell/blob/a9cd0454d4d8e47d158b36b913dd3b73638ed01c/src/System.Management.Automation/engine/NativeCommandProcessor.cs#L2464-L2517);
  call site [lines
  1856-1866](https://github.com/PowerShell/PowerShell/blob/a9cd0454d4d8e47d158b36b913dd3b73638ed01c/src/System.Management.Automation/engine/NativeCommandProcessor.cs#L1856-L1866))
  So PowerShell hosted in a GUI process behaves like xTerminal would: console children get a
  hidden console, and all their IO goes through pipes.
- **PowerShell ISE is the user-visible precedent for that path (inference).** ISE is a GUI
  host, but it runs on Windows PowerShell (2.0-5.1), whose engine source this pass could not
  find published, and the PowerShell 7
  file above contains no `$psUnsupportedConsoleApplications` blocklist (that list is an ISE
  feature). That ISE used the same hidden-console code is an inference from PowerShell 7
  descending from the Windows PowerShell engine, not something read in ISE's source. "You cannot
  run interactive sessions in the ISE, so for example, you cannot run netsh or diskpart
  interactively." ISE keeps a blocklist, `$psUnsupportedConsoleApplications`.
  ([ISE limitations](https://learn.microsoft.com/en-us/previous-versions/windows/desktop/legacy/mt708811(v=vs.85)))
  The PowerShell team blog says `cmd /k` in ISE "will be stuck" until the user presses
  Ctrl+Break. Blocklisted programs fail fast with "Interactive console applications are not
  supported". The recommended workaround is `Start-Process`: "This will launch it into a new
  window, and not block the ISE". It can optionally be wrapped in a profile function such as
  `function vim { start-process vim $args }`.
  ([PowerShell blog, 2009](https://devblogs.microsoft.com/powershell/console-application-non-support-in-the-ise/))
  ISE "is no longer in active feature development" and doesn't support PowerShell 6+.
  ([Introducing the ISE](https://learn.microsoft.com/en-us/powershell/scripting/components/ise/introducing-the-windows-powershell-ise))
- **Argument passing:**
  - "The parsed arguments are then joined into a single string with each parameter separated
    by a space."
  - PowerShell 7.3 added `$PSNativeCommandArgumentPassing` with three modes: `Legacy`,
    `Standard` and `Windows`.
  - Windows defaults to `Windows` mode. It equals `Standard` except that `cmd.exe`,
    `cscript.exe`, `wscript.exe`, and files ending `.bat`, `.cmd`, `.js`, `.vbs` and `.wsf`
    "automatically use the `Legacy` style argument passing". 7.4 added `sqlcmd`.
  - The page warns: "when passing arguments to batch files, the arguments are passed as raw
    command-line strings to `cmd.exe`… untrusted input should be passed another way".
  - The escape hatch is `--%` (stop-parsing).
  - ([about_Parsing](https://learn.microsoft.com/en-us/powershell/module/microsoft.powershell.core/about/about_parsing);
    7.4 changes in [What's new in
    7.4](https://learn.microsoft.com/en-us/powershell/scripting/whats-new/what-s-new-in-powershell-74))
- **Bytes:** "Before PowerShell 7.4, piping or redirecting output from a native program that
  outputs raw byte data converted the output to .NET strings. This conversion caused
  corruption of the raw data output." Since 7.4, bytes are preserved between native commands
  and to files. Merged stderr+stdout is still treated as text.
  ([about_Pipelines](https://learn.microsoft.com/en-us/powershell/module/microsoft.powershell.core/about/about_pipelines#using-native-commands-in-the-pipeline))
- **Exit codes:** `$PSNativeCommandUseErrorActionPreference` (mainstream in 7.4, default
  `$false`) turns non-zero exit codes into PowerShell errors. The docs note the exception that
  "Some native commands, like robocopy use non-zero exit codes to represent information other
  than errors."
  ([about_Preference_Variables](https://learn.microsoft.com/en-us/powershell/module/microsoft.powershell.core/about/about_preference_variables))

### 2. Nushell

Current version: 0.117.0 on crates.io, 2026-11-10 ([crates.io/crates/nu](https://crates.io/crates/nu)).

- **Lookup order:** Nushell checks aliases, custom commands and built-ins before `PATH`. `^`
  forces the external. Arguments are split by Nushell syntax. "Nushell does not automatically
  convert a list into external arguments". Records, closures and durations raise
  `cant_convert`.
  ([Running externals](https://www.nushell.sh/book/running_externals.html); raw markdown
  [book/running_externals.md](https://raw.githubusercontent.com/nushell/nushell.github.io/main/book/running_externals.md))
- **Windows:** Nushell forwards some `CMD.EXE` internal commands to `cmd`. "Nushell can't
  safely pass every argument to these forwarded commands. An argument that contains a line
  break or a `%` is an error." The same applies to embedded double quotes. `.ps1` files run
  through `powershell.exe -File`. This is the same `cmd.exe` quoting wall PowerShell hit.
  ([same file, lines 182-187](https://raw.githubusercontent.com/nushell/nushell.github.io/main/book/running_externals.md))
- **External output into pipelines:** external stdout arrives as bytes that "Nushell will try
  to automatically convert to UTF-8 text". If decoding fails, the next command gets binary.
  ([Pipelines](https://www.nushell.sh/book/pipelines.html))
- **Structured data out to externals:** "A list, range, record or table is rendered by `table`
  with colors turned off, so the external command reads the bordered table you would see on
  screen". The book walks through a broken example and the fix (`to text`).
  ([book/pipelines.md](https://raw.githubusercontent.com/nushell/nushell.github.io/main/book/pipelines.md))
- **Rendering:** results are displayed by a `display_output` hook. The default is
  `if (term size).columns >= 100 { table -e } else { table }`.
  ([same](https://www.nushell.sh/book/pipelines.html))
- **Terminal handoff:** "Without the pipeline, Nushell will not do any redirection, allowing
  it to print directly to the screen." That is the same handoff PowerShell does.
  ([stdout, stderr and exit codes](https://www.nushell.sh/book/stdout_stderr_exit_codes.html))
- **Errors:** a non-zero exit code is an error. `pipefail` is an *opt-out* experimental
  option: "if any external command in a pipeline fails, the whole pipeline fails".
  `complete` returns `{stdout, stderr, exit_code}` as a record.
  ([book/stdout_stderr_exit_codes.md, lines
  71-81](https://raw.githubusercontent.com/nushell/nushell.github.io/main/book/stdout_stderr_exit_codes.md))

### 3. Other shells and command environments

#### Elvish

- **Two channels per pipe.** Every port has a byte channel and a value channel. "Value
  channels only work inside the Elvish process, and are not accessible to external commands."
  ([language reference](https://elv.sh/ref/language.html))
- **No exit statuses.** "Elvish has no concept of exit status. Instead, it has exceptions", and
  "non-zero exit status from external commands are turned into exceptions". JSON
  (`to-json`/`from-json`) bridges values to externals.
  ([unique semantics](https://elv.sh/learn/unique-semantics.html))

#### xonsh

- **Guessing between Python and subprocess mode is a known problem.** xonsh guesses per line:
  "it is not always clear from the syntax alone what mode is desired". `ls -l` becomes Python
  subtraction once `ls` and `l` are variables. "If anything goes wrong, it will favor
  Python-mode." Explicit operators exist to force the mode.
  ([tutorial](https://xon.sh/tutorial.html))
- **Captured commands are lazy objects.** `!()` returns a `CommandPipeline` object (return
  code, output). The `!()` operator "allows for non-blocking execution": you can read the
  output later. "Job control is not implemented for
  captured subprocesses." ([same](https://xon.sh/tutorial.html))

#### Oils / YSH

- **Structure.** YSH is "Shell: The Good Parts + Structured Data + Reflection". J8 Notation is
  built on JSON as the interchange format.
- **Errors.** "YSH keeps track of all errors, and stops by default", unlike POSIX shells, which
  "must ignore many errors".
- ([oils.pub/ysh.html](https://oils.pub/ysh.html))

#### fish

fish's design document is the best short statement of interactive-shell UX values
([fish design](https://fishshell.com/docs/current/design.html)):

- **Orthogonality:** keep the language small.
- **Responsiveness:** don't block on slow filesystems.
- **"Configurability is the root of all evil".**
- **User focus.**
- **Discoverability:** "Everything should be tab-completable, and every tab completion should
  have a description." Every syntax error should come with an error message and a relevant
  help page.

#### Emacs Eshell (a terminal-less precedent)

- **Commands are Lisp, run in-process.** Eshell is a shell written in Emacs Lisp. "It invokes
  no external processes except for those requested by the user." Parenthesised input is
  evaluated as Lisp. A `*` prefix forces the external program.
  ([Eshell manual, static mirror of Emacs 30.2
  docs](https://www.southampton.ac.uk/~qs2g22/mirror/info/misc-30.2/eshell.html))
- **Full-screen programs are routed out.** Programs that aren't line-oriented give "garbage
  output, since the Eshell buffer is not a terminal emulator".
  Programs that need one are listed in `eshell-visual-commands`, `eshell-visual-subcommands`
  (e.g. `git log` but not `git status`) and `eshell-visual-options`. Those run in Emacs's
  separate terminal emulator. The manual warns about git's pager (`less -F`).
  ([Visual commands](https://doc.emacsen.de/eshell/visual-commands.html); official page
  [gnu.org](https://www.gnu.org/software/emacs/manual/html_node/eshell/Visual-Commands.html)
  was HTTP 503 during this check)

#### Jupyter / IPython `!` (a partial terminal-less precedent)

The evidence comes from old IPython mailing-list posts. It shows the approach changing over
time:

- **2005, `popen`:** "ipython steals the stdin and stdout by using popen". As a result you get
  no live progress, and "programs that want the full control of the terminal (try 'vi') won't
  work at all".
  ([ipython-dev, 2005](https://www.python.org/pipermail/ipython-dev/2005-March/000390.html))
- **2010, pexpect on Unix:** for the ZMQ kernel, `!` commands moved to `pexpect`, which runs
  the child on a pseudo-terminal. That makes Unix Jupyter *not* a pure pipes precedent. Fernando
  Perez noted "for Windows things will unfortunately be much less satisfactory".
  ([ipython-dev, 2010](https://www.python.org/pipermail/ipython-dev/2010-August/005407.html))
- **2014, Windows still on pipes:** `subprocess.Popen` with `stdin`/`stdout` set to `PIPE`.
  A maintainer diagnosed a hang: IPython read "all of stdout, and then all of stderr. If a
  process is writing a lot to stderr… it will fill up a buffer, then hang".
  ([ipython-dev, 2014](https://mail.python.org/pipermail/ipython-dev/2014-September/013940.html))
- **Caveat:** these are old posts, not current documentation. See Uncertainties.

#### Warp blocks (UI precedent only)

- **Blocks:** "A Block groups commands and outputs into one atomic unit". It supports copy
  command, copy output, share, bookmark and filter. ([Warp
  blocks](https://docs.warp.dev/terminal/blocks))
- **Mechanism:** covered in `shell-integration.md`. Warp builds blocks on a terminal and shell
  hooks, so only the *UI* carries over to xTerminal.

#### Notebook and REPL engines for C#

- **Polyglot Notebooks and .NET Interactive are deprecated.** The repository README states:
  "Polyglot Notebooks will be deprecated March 27th, 2026", ".NET Interactive will be deprecated
  April 24th, 2026", and "This repository will be archived on April 24th, 2026".
  ([dotnet/interactive
  README](https://raw.githubusercontent.com/dotnet/interactive/main/README.md); press
  coverage: [The Register](https://theregister.com/2026/02/12/polyglot_notebooks_deprecation))
  The GitHub page shows "This repository was archived by the owner on Apr 27, 2026"
  ([dotnet/interactive](https://github.com/dotnet/interactive); read through a web-fetch tool
  because the GitHub API was not reachable), three days after the announced date.
  Its REPL engine was a candidate for embedding. It is no longer a dependency to build on.
- **Roslyn scripting.** The scripting API lets ".NET applications to instatiate a C# engine
  and execute code snippets against host-supplied objects": globals, chained submissions,
  continuing from previous state, `ScriptOptions` for references and imports.
  ([Roslyn Scripting-API-Samples](https://raw.githubusercontent.com/dotnet/roslyn/main/docs/wiki/Scripting-API-Samples.md))
  The package is current: `Microsoft.CodeAnalysis.CSharp.Scripting` 5.12.0 was published
  2026-11-13 ([NuGet](https://www.nuget.org/packages/Microsoft.CodeAnalysis.CSharp.Scripting)).
  **But:** roslyn#41722, "Every CSharpScript.EvaluateAsync() call generates a new assembly that
  does not get unloaded", opened 2020-02-15, is still open on the Backlog milestone. A Roslyn
  team member said: "Unloading is currently not supported."
  ([roslyn#41722](https://github.com/dotnet/roslyn/issues/41722))
- **C# Interactive (csi / VS Interactive Window).** It's a REPL built on the same engine. Its
  wiki page still describes VS 2015-era setup and says it "does not currently support any form
  of debugging".
  ([Interactive-Window.md](https://raw.githubusercontent.com/dotnet/roslyn/main/docs/wiki/Interactive-Window.md))
  I found no newer official statement of its status.
- **File-based apps (`dotnet run app.cs`, .NET 10+).**
  - Configuration lives in `#:package`, `#:sdk`, `#:property`, `#:project` directives, plus
    `#:include` and `#:ref` in .NET 11.
  - The SDK "generates a virtual project and builds your application". Output goes to a temp
    cache keyed by content, directives and SDK version.
  - "Concurrent invocations… can cause errors due to contention over the build output files".
  - .NET 11 can reuse a cached native-AOT build.
  - ([File-based apps](https://learn.microsoft.com/en-us/dotnet/core/sdk/file-based-apps),
    ms.date 2026-11-20)
  - **Consequence:** this runs a *separate process* and needs the .NET SDK installed. It's a
    way to run user scripts as externals. It is not an in-process command mechanism.

#### Command definition libraries for .NET

- **System.CommandLine.**
  - 2.0.0 was published 2025-11-11. **3.0.0 is stable, published 2026-11-10.** 3.0.0 targets
    `net10.0` and `netstandard2.0`. (NuGet registration;
    [nuget.org/packages/System.CommandLine](https://www.nuget.org/packages/System.CommandLine))
  - Completion is part of the model. Enum values and `AcceptOnlyFromAmong` complete
    automatically. `CompletionSources.Add(ctx => …)` returns `CompletionItem`s (label, sort
    text). "Documentation and Detail… aren't yet used". Shell integration goes through the
    `dotnet-suggest` tool.
    ([Tab completion](https://learn.microsoft.com/en-us/dotnet/standard/commandline/how-to-enable-tab-completion),
    ms.date 2025-12-05)
  - I did **not** verify what changed between 2.0 and 3.0.
- **Spectre.Console.Cli.**
  - `Command<TSettings>`, with `CommandSettings` properties marked `[CommandArgument]` and
    `[CommandOption]`.
  - `Execute(CommandContext, TSettings, CancellationToken)`.
  - Type converters and dependency injection.
  - The overview page doesn't mention shell completion.
  - ([spectreconsole.net/cli](https://spectreconsole.net/cli/))

### 4. Natural-language-ish command syntax

- **AppleScript (verb-object, English-like).** William Cook's HOPL-III retrospective
  ([PDF](https://pdos.csail.mit.edu/6.828/2007/readings/applescript.pdf)) makes three points:
  - **Good:** few verbs operating on general nouns. "The analogy with verbs and nouns in
    English helped Kurt win the argument for few commands (verbs) that operate on general
    objects (nouns)." Compare Unix's `lprm`/`rmdir`/`kill`.
  - **Bad:** the syntax. "Although the naturalistic syntax is easy to read, it can make scripts
    much more difficult to write." "The experiment in designing a language that resembled
    natural languages… was not successful… AppleScript only appears to be a natural language:
    in fact, it is an artificial language". "It is too difficult for application developers to
    create terminologies that work well in the naturalistic grammar."
  - **Dialects dropped:** "Later versions of AppleScript dropped support for dialects." In
    hindsight, the authors say it should have shipped the Java-like "Professional" dialect.
- **Mozilla Ubiquity (2008-2010; a natural-language command line in Firefox).**
  - **Ambiguity handling:** "In order to avoid ambiguity, a list of possible parses is
    presented to the user for confirmation before execution… A scoring mechanism is used to
    bring more likely candidates to the top." Verbs have `preview()` and `execute()`.
    ([Erlewine, *Ubiquity: Designing a Multilingual Natural Language
    Interface*](https://mitcho.com/research/ubiquity.pdf))
  - **Argument-first suggestions:** the parser identifies arguments and their roles before the
    verb is known, then suggests matching verbs. "This smart argument-first suggestion aids in
    command discoverability". The paper cites studies that object-action ordering reduces
    errors. ([same](https://mitcho.com/research/ubiquity.pdf))
  - **Semantic roles:** a verb declares a "syntactic frame" of roles plus noun types.
    - object: unmarked
    - goal: "to", "into", "toward"
    - source: "from", "by"
    - position: "in", "at", "near"
    - instrument: "using", "with"
    - format: "in"
    - alias: "as"
    - "It's okay for multiple semantic roles to share the same delimiters".
    - ([mitcho.com, "Rolling out the Roles", 2009-04-09](https://mitcho.com/blog/projects/rolling-out-the-roles))
  - **Fate:** Mozilla Labs stopped official development around early 2010, and a community
    fork continued for a while (secondary:
    [Wikipedia](https://en.wikipedia.org/wiki/Ubiquity_(Firefox));
    [Slashdot, 2010-02-25](https://developers.slashdot.org/story/10/02/25/238259/is-mozilla-ubiquity-dead)).
- **AI translating free text into commands.**
  - Microsoft's AI Shell (`aish` plus a PowerShell module) entered public preview on
    2024-11-19. Preview 6 (2025-08-05) added MCP servers.
    ([announcement](https://devblogs.microsoft.com/powershell/announcing-the-public-preview-of-ai-shell/),
    [Preview 6](https://devblogs.microsoft.com/powershell/preview-6-ai-shell/)) I couldn't
    confirm its 2026 status.
  - For a local model, llama.cpp's GBNF grammars "constrain model outputs". It converts "a
    subset of" JSON Schema to grammars and lists unsupported features: nested `$ref`s,
    `anyOf` mixed with `properties`, `patternProperties`, number bounds. "The JSON schema is
    only used to constrain the model output and is not injected into the prompt."
    ([llama.cpp grammars
    README](https://raw.githubusercontent.com/ggml-org/llama.cpp/master/grammars/README.md))

### 5. Lessons across the prior art

| Area | What worked | What failed / pitfalls | Sources |
| --- | --- | --- | --- |
| Discoverability | Metadata read from the code (`Get-Command -ParameterType`); a fixed verb list with "synonyms to avoid"; fuzzy and abbreviation matching; argument-first verb suggestion | Verb-less shortcuts (`Service` → `Get-Service`) collide with externals; English-like grammars need careful naming that command authors get wrong | [Get-Command](https://learn.microsoft.com/en-us/powershell/module/microsoft.powershell.core/get-command), [Approved verbs](https://learn.microsoft.com/en-us/powershell/scripting/developer/cmdlet/approved-verbs-for-windows-powershell-commands), [Ubiquity](https://mitcho.com/research/ubiquity.pdf), [AppleScript](https://pdos.csail.mit.edu/6.828/2007/readings/applescript.pdf) |
| Quoting / escaping | Typed parameters and argument arrays (`Standard` mode) | String-joined command lines; `cmd.exe` and batch files can't be quoted safely (PowerShell `Windows` mode, Nushell cmd forwarding) | [about_Parsing](https://learn.microsoft.com/en-us/powershell/module/microsoft.powershell.core/about/about_parsing), [Nushell externals](https://raw.githubusercontent.com/nushell/nushell.github.io/main/book/running_externals.md) |
| Paths with spaces | Path is a typed value, not a word | Word-splitting shells need quotes; `~` expansion for natives was only fixed in 7.4-7.6 | [about_Parsing](https://learn.microsoft.com/en-us/powershell/module/microsoft.powershell.core/about/about_parsing), [Experimental features](https://learn.microsoft.com/en-us/powershell/scripting/learn/experimental-features) |
| Composition | Typed pipeline binding; one-at-a-time streaming; a value channel next to a byte channel | Binding failures need a tracer to diagnose; structured→external conversion is implicit and surprising (Nushell tables) | [about_Pipelines](https://learn.microsoft.com/en-us/powershell/module/microsoft.powershell.core/about/about_pipelines), [Elvish](https://elv.sh/ref/language.html), [Nushell pipelines](https://raw.githubusercontent.com/nushell/nushell.github.io/main/book/pipelines.md) |
| Error handling | Exceptions or errors for non-zero exits (Elvish, YSH, Nushell pipefail); structured `complete` record | Some tools use non-zero for information (robocopy), so a per-command opt-out is needed | [Elvish](https://elv.sh/learn/unique-semantics.html), [Nushell](https://raw.githubusercontent.com/nushell/nushell.github.io/main/book/stdout_stderr_exit_codes.md), [preference vars](https://learn.microsoft.com/en-us/powershell/module/microsoft.powershell.core/about/about_preference_variables) |
| Cancellation | `StopProcessing` hook; `CancellationToken` in `Execute` | Console Ctrl+C reaches only processes that share the caller's console (see Implications) | [Cmdlet overview](https://learn.microsoft.com/en-us/powershell/scripting/developer/cmdlet/cmdlet-overview), [Spectre CLI](https://spectreconsole.net/cli/), [GenerateConsoleCtrlEvent](https://learn.microsoft.com/en-us/windows/console/generateconsolectrlevent) |
| Long-running commands | Lazy, non-blocking result objects (xonsh `CommandPipeline`) | No job control for captured commands (xonsh); ISE hangs on programs that wait for input | [xonsh](https://xon.sh/tutorial.html), [ISE blog](https://devblogs.microsoft.com/powershell/console-application-non-support-in-the-ise/) |
| Output rendering | Views chosen by type, separate from data | Format objects replacing data (PowerShell `Format-*`); rendering tied to terminal width (Nushell hook) | [about_Format.ps1xml](https://learn.microsoft.com/en-us/powershell/module/microsoft.powershell.core/about/about_format.ps1xml), [Nushell](https://www.nushell.sh/book/pipelines.html) |
| Interactive / full-screen externals | Route them to a real console window (ISE `Start-Process`, Eshell visual commands) | Running them over pipes hangs or garbles | [ISE limitations](https://learn.microsoft.com/en-us/previous-versions/windows/desktop/legacy/mt708811(v=vs.85)), [Eshell](https://doc.emacsen.de/eshell/visual-commands.html) |

## Options compared

### A. How to define in-process commands

| Model | Metadata for completion/help/AI | Pipeline input | Cancellation | Fit for "C# commands returning structured results" | Notes |
| --- | --- | --- | --- | --- | --- |
| **Own cmdlet-like model** (class plus attributes, like PowerShell `Cmdlet`) | Full control: typed properties, roles, completers, verb list | Can be designed in (ByValue/ByPropertyName) | `CancellationToken` and a stop hook | Best. Shapes everything around xTerminal's grammar | Most work. PowerShell is the blueprint ([Cmdlet overview](https://learn.microsoft.com/en-us/powershell/scripting/developer/cmdlet/cmdlet-overview)) |
| **System.CommandLine 3.0** as parser and binder | Commands, options, arguments, `CompletionSources`, help | None (argv-oriented) | `InvokeAsync` with a token (not verified for 3.0) | Good for parsing and completion; designed for `args[]` of one process | Stable 2026-11-10 ([NuGet](https://www.nuget.org/packages/System.CommandLine)) |
| **Spectre.Console.Cli** | Typed `CommandSettings`, descriptions, converters | None | `CancellationToken` in `Execute` | Good typed-settings model; no completion API seen | ([docs](https://spectreconsole.net/cli/)) |
| **Host PowerShell in-process** (Microsoft.PowerShell.SDK 7.7, net11.0) | Everything PowerShell has (`Get-Command`, completers, formatting) | Full object pipeline | `PowerShell.Stop()`, `StopProcessing` | Commands become cmdlets; inherits PowerShell syntax and its decades of behaviour | Large dependency. Inherits the ISE limitations for natives ([host quickstart](https://learn.microsoft.com/en-us/powershell/scripting/developer/hosting/windows-powershell-host-quickstart), [NuGet](https://www.nuget.org/packages/Microsoft.PowerShell.SDK)) |
| **Roslyn `CSharpScript`** for ad-hoc C# | Roslyn completion is possible but separate | Host-supplied globals | Token on `RunAsync` | For one-off snippets, not the command set | Assemblies never unload (roslyn#41722) |
| **`dotnet run app.cs`** | None at runtime | Text and bytes only (it's an external) | Process kill | User scripts as externals only | Needs the SDK; builds are cached; out-of-process ([docs](https://learn.microsoft.com/en-us/dotnet/core/sdk/file-based-apps)) |

### B. How prior art runs external programs

| Strategy | Who | Works for | Breaks for | Mitigation used |
| --- | --- | --- | --- | --- |
| Hand the real terminal to the external when its output isn't consumed | PowerShell console host, Nushell, Elvish, xonsh `$[]` | Everything | Nothing; but it **requires a terminal**, which xTerminal has ruled out | n/a |
| Always capture through pipes, with a hidden console on Windows | PowerShell in a GUI host (`AlwaysCaptureApplicationIO`), PowerShell ISE | Batch tools: build, status, list, install with flags | Anything that prompts or draws: `cmd /k`, `netsh`, `diskpart`, editors, pagers | Blocklist (`$psUnsupportedConsoleApplications`) plus `Start-Process` into a new window |
| Non-terminal output buffer; known-visual programs run elsewhere | Emacs Eshell | Batch tools; Lisp commands in-process | ncurses tools, pagers | `eshell-visual-commands`/`-subcommands`/`-options` lists send them to a terminal buffer |
| Pipes from a notebook cell (Windows; Unix moved to pexpect/pty in 2010) | Jupyter / IPython `!` | Batch tools | `vi`, live progress (2005); heavy-stderr deadlock on Windows (2014) | pexpect on Unix; reading both streams concurrently |
| Treat structured↔bytes as an explicit conversion | Nushell (`to text`, `complete`), Elvish (`to-json`) | Composing externals with structured commands | Implicit rendering of tables into stdin | Docs tell users to convert explicitly |

## Implications for the design

These are implications, not decisions. Each one follows from the findings above.

1. **Model commands on cmdlets, in C#, without PowerShell's syntax.**
   - A command is a class.
   - Parameters are typed properties with attributes (position, role, required, completer,
     validation).
   - `ExecuteAsync(context, CancellationToken)` returns typed objects.
   - The runtime owns parsing, binding, validation, error presentation and rendering.

   One metadata source then feeds the completion UI, help, command discovery
   (`Get-Command`-style search by noun and by parameter type), the AI's tool schema, and the
   safe-command policy (D-038; compare `ShouldProcess`/WhatIf). System.CommandLine 3.0 can be
   used as the parser and completion backend, or copied. Its `CompletionSources` and
   `CompletionItem` map well onto an in-app completion popup.
2. **Treat `Copy Folder ToHere` as Verb + Noun + role-marked modifiers, with a rigid grammar.**
   - Ubiquity's roles fit:
     - `To…` = goal
     - `From…` = source
     - `With…`/`Using…` = instrument
     - `As…` = alias
     - `In…` = position or format
   - `Here` is a deictic value: the current directory or selection.
   - Keep a fixed verb list with "synonyms to avoid", as PowerShell does. Let synonyms resolve
     through completion and the AI rather than the grammar.
   - AppleScript's lesson is to keep the *grammar* strict and make the *front end* forgiving:
     completion, fuzzy matching, AI rewriting. A loose grammar doesn't help.
3. **Resolve ambiguity by showing candidates, not by guessing.** Ubiquity showed a ranked list
   of parses with a preview before running. xonsh's silent guessing ("favor Python-mode") is the
   counter-example. This also fits the AI path. The model proposes a structured command,
   constrained by a grammar or JSON schema generated from command metadata (llama.cpp GBNF; its
   schema subset rules out nested `$ref`/`anyOf`). The user sees the parsed command and its
   preview before it runs.
4. **External programs: decide up front that xTerminal is a "capture host".** Then follow the
   only prior art that worked without a terminal:
   - Run console programs through pipes, with `ProcessStartInfo.ArgumentList` (never a
     joined string).
   - On Windows, give children a console the user can't see, as PowerShell's
     `AllocateHiddenConsole` does. (Inference, not verified: without a console in the parent,
     each console child would otherwise get its own console.) This is a classic Windows console
     that nobody renders or parses. It is not a PTY or VT layer.
   - Read stdout and stderr concurrently, to avoid the pipe deadlock Jupyter hit.
   - Keep the bytes. Decode to text (UTF-8, with a binary fallback) only at the edge, and make
     structured→stdin conversion explicit (Nushell's lesson).
   - Turn non-zero exit codes into structured errors, with a per-program opt-out (robocopy).
   - Special-case `cmd.exe`, `.cmd` and `.bat` argument passing, or refuse unsafe arguments
     the way Nushell does.
   - Keep a user-editable list of **interactive/visual programs and subcommands**, like Eshell's
     three lists or ISE's blocklist. Launch those in a *separate* console window (Windows'
     own console host or the user's terminal) instead of the app.
   - Expect batch-style use of `dotnet`, `git`, `npm` and `winget` to work. Expect anything that
     prompts, pages or draws a TUI to need that route or non-interactive flags. Tool-specific
     environment settings (pager off, colour off, no prompt) would be the next research topic;
     they're not covered here.
5. **Cancellation needs a console-aware plan on Windows.** `GenerateConsoleCtrlEvent` reaches
   only processes "that share the console associated with the calling process". `CTRL_C_EVENT`
   "cannot be limited to a specific process group". So a hidden console shared with children
   (or one per child) affects whether Ctrl+C can be delivered gracefully before falling back to
   killing the process tree. In-process commands use `CancellationToken`.
6. **Render by type, in real UI.** PowerShell's view selection by type name (table, list, wide,
   custom), with data kept separate from view, carries straight over to Avalonia. Views become
   controls (sortable grids, trees, file lists). The underlying objects stay available for
   piping, copying and AI context. Don't make users write `Format-*` commands that destroy data.
   Warp's block actions (copy input, copy output, share, filter) are a UI checklist for each
   result block.
7. **C# snippets: own the compile-and-load step.** Use Roslyn (scripting or plain compilation)
   in-process. Because #41722 is unfixed, load each compiled snippet into a collectible
   `AssemblyLoadContext`, or accept the leak for short sessions. Treat `dotnet run app.cs` as
   "run a user script as an external" (needs the SDK). Don't build on .NET Interactive or
   Polyglot Notebooks: both were deprecated in 2026, and the repository was archived on
   2026-04-27 (announced for 2026-04-24).
8. **Hosting PowerShell is a real but heavy option.** The 7.7 SDK targets net11.0, so xTerminal
   could expose PowerShell as an extra command source (all of PowerShell's cmdlets, as
   structured objects) next to its own commands. That would reintroduce PowerShell's syntax
   and its native-command quirks, and its natives would most likely behave like ISE's
   (same `AlwaysCaptureApplicationIO` path; not tested in a GUI host).
9. **Keep discoverability as a design law (fish).** Descriptive completions, helpful errors and
   examples, built from the command metadata.

## Uncertainties

- **ConsoleVisibility as shipped.** The PowerShell source was read from `master` at commit
  `a9cd045` (fetched 2026-12-03). I didn't confirm that the `ConsoleVisibility` path is
  identical in the 7.7.0 release tag, and I didn't run it on Windows.
- **Ctrl+C with a hidden console.** I didn't verify whether a GUI process that allocates a
  hidden console can send Ctrl+C to a redirected console child, without also signalling
  itself, in a way that tools like `dotnet` and `git` handle. The documented constraints
  (shared console; `CTRL_C_EVENT` can't target a process group) come from
  [GenerateConsoleCtrlEvent](https://learn.microsoft.com/en-us/windows/console/generateconsolectrlevent)
  (ms.date 2018-07-12). This needs a spike.
- **Jupyter evidence is old.** The Jupyter/IPython `!` findings come from mailing-list posts
  dated 2005-2014, not current documentation. Current kernels may behave differently on both
  Unix and Windows.
- **Notebook terminals not covered.** I didn't research "notebook terminal" products (runbook or
  notebook UIs over a shell) beyond Warp blocks and the deprecated Polyglot Notebooks.
- **System.CommandLine 3.0.** I didn't read the 3.0 release notes, so I can't say what changed
  from 2.0 (API shape, completion, cancellation). The Learn completion page (ms.date
  2025-12-05) describes 2.0.
- **Spectre.Console.Cli completion.** Its overview page doesn't mention completion. I didn't
  check the source for a completion API.
- **PowerShell SDK on .NET 11.** I didn't test the size or startup cost of hosting
  Microsoft.PowerShell.SDK 7.7.0 in a self-contained ReadyToRun app, or whether it trims.
- **C# Interactive (csi).** I found no current official status. The wiki page is VS 2015-era.
- **Statuses I couldn't confirm.** The 2026 status of AI Shell isn't confirmed (latest item
  read: Preview 6, 2025-08-05). Ubiquity's end date relies on secondary sources (Wikipedia,
  Slashdot).
- **Plan 9 not covered.** Plan 9's `rio`/`9term`/`acme` are often cited as terminal-less
  precedents. The 9term man page I read describes raw/cooked heuristics and "hold mode" but
  doesn't state a design position on cursor addressing, so I left it out of the findings.
- **dotnet/interactive archive.** Resolved in the fact-check: the GitHub page says the
  repository was archived on 2026-04-27 ([dotnet/interactive](https://github.com/dotnet/interactive)).
- **Eshell source.** The official gnu.org Eshell pages returned HTTP 503. Eshell quotes come
  from a static mirror of the Emacs 30.2 manual and from doc.emacsen.de.

## Fact-check notes

Checked 2026-12-03 by a second pass that tried to refute the key claims against primary
sources. Nothing was run on Windows.

| Claim | Verdict | Primary source |
| --- | --- | --- |
| In a process with no console, `NativeCommandProcessor` calls `AllocConsole`, hides it with `SW_HIDE`, sets `AlwaysCaptureApplicationIO = true`, after which natives are always redirected | Confirmed in the pinned PowerShell 7 source (call site lines 1856-1866, `ConsoleVisibility` lines 2464-2517 at `a9cd045`) | [NativeCommandProcessor.cs@a9cd045](https://github.com/PowerShell/PowerShell/blob/a9cd0454d4d8e47d158b36b913dd3b73638ed01c/src/System.Management.Automation/engine/NativeCommandProcessor.cs) |
| ISE shows this path ("per the engine source") | **Corrected to inference.** ISE runs on Windows PowerShell 2.0-5.1; no published source for that engine was found. The PowerShell 7 file has no `$psUnsupportedConsoleApplications` list; that list belongs to ISE. Wording changed in the Summary, section 1.6 and Implication 8. | same file; [ISE object model](https://learn.microsoft.com/en-us/powershell/scripting/windows-powershell/ise/object-model/other-useful-scripting-objects?view=powershell-7.4) |
| ISE can't run netsh/diskpart interactively, keeps `$psUnsupportedConsoleApplications`, says to use the classic console; blog workaround is `Start-Process` | Confirmed verbatim ("You cannot run interactive sessions in the ISE…", "a partial list", "use the classic PowerShell console instead"; blog: `start ftp.exe`, "start is an alias to start-process", `cmd /k` "the ISE will be stuck") | [ISE Limitations](https://learn.microsoft.com/en-us/previous-versions/windows/desktop/legacy/mt708811(v=vs.85)), [PowerShell blog 2009-02-04](https://devblogs.microsoft.com/powershell/console-application-non-support-in-the-ise/) |
| Roslyn #41722: each `EvaluateAsync` makes an assembly that is never unloaded; open since 2020-02-15; "Unloading is currently not supported." | Confirmed (issue open, Backlog milestone; comment by a Roslyn team member on 2020-02-15) | [roslyn#41722](https://github.com/dotnet/roslyn/issues/41722) |
| Polyglot Notebooks deprecated 2026-03-27, .NET Interactive 2026-04-24, repository to be archived 2026-04-24 | Confirmed as announced. **Updated:** the repository was actually archived on **2026-04-27**. | [README](https://raw.githubusercontent.com/dotnet/interactive/main/README.md), [dotnet/interactive](https://github.com/dotnet/interactive) |
| System.CommandLine 3.0.0 stable on 2026-11-10; Microsoft.PowerShell.SDK 7.7.0 on 2026-11-10 targeting net11.0 | Confirmed from the NuGet registration API (3.0.0 published 2026-11-10T13:09Z after rc.3 on 2026-10-25; PowerShell.SDK 7.7.0 published 2026-11-10T22:27Z, single dependency group `net11.0`) | [NuGet System.CommandLine](https://www.nuget.org/packages/System.CommandLine), [NuGet Microsoft.PowerShell.SDK](https://www.nuget.org/packages/Microsoft.PowerShell.SDK) |

Not re-checked in this pass: cmdlet overview wording, `$PSNativeCommandArgumentPassing`,
PowerShell 7.4 byte pipelines, Nushell, Eshell, AppleScript, Ubiquity and `dotnet run app.cs`.
