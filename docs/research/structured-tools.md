# Structured output from dotnet and git tooling

Checked: 2026-12-03

> Research input for D-046 ("external tools go through native wrappers") and Q-026 (LibGit2Sharp
> vs. the git CLI). Question: how can a C# command such as `Show Changes` or `Build Project` get
> **structured data** from the tools a .NET developer uses, so that a wrapper returns typed
> results and never scrapes human-readable text? Findings are evidence, not decisions.
>
> **How things were checked.** Package versions, dates, licences and target frameworks came from
> the NuGet v3 API (registration and flat-container endpoints, which back the nuget.org pages
> cited below). The LibGit2Sharp native-binaries `.nupkg` was downloaded and its contents listed.
> libgit2 source was read at the exact commit LibGit2Sharp ships, via `raw.githubusercontent.com`.
> Other primary sources were Microsoft Learn (MSBuild, .NET CLI, NuGet, testing, winget,
> System.IO), git-scm.com, the dotnet/runtime, microsoft/testfx, microsoft/MSBuildLocator and
> microsoft/winget-cli source trees, docs.npmjs.com, pip.pypa.io and msbuildlog.com.
>
> **Gaps.** This session runs on Linux. **Nothing here was run on Windows, and no prototype
> code was written.** The GitHub API (releases, issues) was not reachable, so LibGit2Sharp 0.32
> release notes and several issue threads could not be read. Claims that rest on a search-engine
> summary instead of a page that was opened are marked *(secondary)*. This is not legal advice;
> the licence reading needs a proper review.
>
> Related files: [process-hosting.md](process-hosting.md) covers how a child process is started,
> its pipes, consoles and encodings. [extensions-aot.md](extensions-aot.md) covers R2R/NativeAOT
> and plugin loading. This file does not repeat them.

## Summary

- **There are three tiers of "getting data from a tool"**: (1) an in-process library or API
  (LibGit2Sharp, Microsoft.Build, NuGet.Protocol, the winget COM API); (2) a child process that
  writes a **documented machine format** (git porcelain v2 `-z`, `--format` with NUL separators,
  MSBuild `-getProperty`/`-getItem` JSON, binary logs, SARIF, TRX, `dotnet package list --format
  json`, `npm --json`, `pip list --format json`); (3) scraping text meant for humans. Tier 2 is
  **not** scraping: git promises porcelain output "will remain stable across Git versions and
  regardless of user configuration"
  ([git-status](https://git-scm.com/docs/git-status)). Tier 3 is what D-046 wants to avoid.
- **git: both LibGit2Sharp and the git CLI are viable; they fail differently.** LibGit2Sharp
  0.32.0 (published 2026-07-24) targets `net472`/`net8.0` and bundles **libgit2 1.8.6**, while
  libgit2 itself has since tagged 1.8.7 and 1.9.7 and `v2.0.0-rc.1` (tagged-commit dates
  2026-08-13 and 2026-10-14)
  ([NuGet](https://www.nuget.org/packages/LibGit2Sharp/0.32.0),
  [libgit2 changelog](https://github.com/libgit2/libgit2/blob/main/docs/changelog.md),
  [libgit2 tags](https://github.com/libgit2/libgit2/tags)). At that
  commit libgit2 shows no sparse-checkout or hook-running code. For repositories with
  `core.repositoryformatversion` ≥ 1, it rejects any `extensions.*` key except `noop`,
  `objectformat` and `worktreeconfig` (unless the caller allow-lists it). These points come
  from reading the source; see Findings. git porcelain is complete and stable but means one
  process per query.
- **Licence: libgit2 is "GPLv2 only" plus a linking exception.** The exception grants "unlimited
  permission to link the compiled version of this library into combinations with other programs,
  and to distribute those combinations without any restriction coming from the use of this file"
  ([COPYING](https://github.com/libgit2/libgit2/blob/main/COPYING)). On that reading a GPL-3.0
  app may link it, but this is an interpretation to confirm, not a settled fact. LibGit2Sharp
  itself is MIT.
- **MSBuild in-process is possible but couples the app to the SDK's runtime version.**
  By default MSBuildLocator skips any SDK whose major.minor is newer than the host's runtime
  (an `allowQueryAllRuntimeVersions` option turns the check off; see 2.1)
  ([source](https://github.com/microsoft/MSBuildLocator/blob/master/src/MSBuildLocator/DotNetSdkLocationHelper.cs)).
  A .NET 11 app therefore cannot load a .NET 12 SDK's MSBuild. Microsoft.Build 18.12.2
  (2026-11-11) targets `net11.0` and `net472`
  ([NuGet](https://www.nuget.org/packages/Microsoft.Build/18.12.2)).
- **Out-of-process `dotnet build` still gives structured data** without that coupling: a custom
  logger DLL (`-logger:`), a binary log (`-bl`) read with MSBuild.StructuredLogger (MIT), JSON
  from `-getProperty`/`-getItem`/`-getTargetResult` (MSBuild 17.8+), and compiler SARIF via the
  `ErrorLog` property
  ([command line](https://learn.microsoft.com/en-us/visualstudio/msbuild/msbuild-command-line-reference),
  [evaluate items](https://learn.microsoft.com/en-us/visualstudio/msbuild/evaluate-items-and-properties),
  [ErrorLog](https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/compiler-options/errors-warnings)).
  The terminal logger (`-tl`) is explicitly not for parsing: "Don't parse the output or
  otherwise rely on it remaining unchanged."
- **Tests have a real structured protocol.** Microsoft.Testing.Platform (MTP) test apps speak a
  JSON-RPC "server mode" protocol with a ready-made, MIT-licensed, source-only C# client
  (`Microsoft.Testing.Platform.ServerMode.Client.Sources` 2.5.3)
  ([protocol](https://github.com/microsoft/testfx/blob/main/docs/mstest-runner-protocol/001-protocol-intro.md),
  [NuGet](https://www.nuget.org/packages/Microsoft.Testing.Platform.ServerMode.Client.Sources)).
  VSTest projects give TRX files (`--logger trx`) and have the MIT TranslationLayer API.
- **The dotnet CLI itself has JSON in places**: `dotnet package list --format json`,
  `dotnet package search --format json`, and (since .NET 10) `--cli-schema` on every command,
  which emits the command tree as JSON. That last one is directly useful for completion and
  for wrapping `dotnet` subcommands
  ([.NET 10 SDK what's new](https://learn.microsoft.com/en-us/dotnet/core/whats-new/dotnet-10/sdk)).
  `dotnet --list-sdks`, `dotnet sln list` and `dotnet --info` are text only, but hostfxr has a
  native API that returns installed SDKs and runtimes as structs.
- **File operations: .NET covers most of it, with gaps.** .NET handles long paths implicitly.
  `File.Copy` calls `CopyFileEx` with no progress callback, and `System.IO.Directory` still has
  no `Copy` method, so the owner's `Copy Folder ToHere` example needs its own recursive copy (or
  a `CopyFileEx`/`CopyFile2` P/Invoke for progress). Recycle-bin delete exists in
  `Microsoft.VisualBasic.FileIO` (Windows only, via `SHFileOperation`). Symlink creation passes
  the unprivileged flag automatically.
- **Package managers:** npm (`--json`, "not supported by all npm commands"), pip
  (`--format json`) and the NuGet search API have machine-readable output. **`winget list` has
  no JSON option**
  ([winget list](https://learn.microsoft.com/en-us/windows/package-manager/winget/list)), but
  winget has a COM/WinRT API (`Microsoft.Management.Deployment.PackageManager` with
  `FindPackagesAsync`, `InstallPackageAsync` with progress, and more) shipped as MIT NuGet
  packages that target `net8.0-windows10.0.26100`.

## Findings

### 1. git

#### 1.1 LibGit2Sharp: version, targets, native payload

- **Current version:** 0.32.0, published 2026-07-24. Dependency groups are `.NETFramework4.7.2`
  and `net8.0`. It depends on `LibGit2Sharp.NativeBinaries` `[2.0.324]` exactly. The package
  licence file is MIT ([NuGet](https://www.nuget.org/packages/LibGit2Sharp/0.32.0),
  [LICENSE.md](https://github.com/libgit2/libgit2sharp/blob/master/LICENSE.md)). Earlier
  releases were 0.31.0 (2024-12-03) and 0.30.0 (2024-03-19). The gaps between releases were
  about 9 and then 20 months, so releases are infrequent and irregular.
- **No release notes for 0.32.** The nuspec's `releaseNotes` link points to `CHANGES.md` at
  commit `eaa698d`, and that file still ends at v0.31
  ([CHANGES.md@eaa698d](https://github.com/libgit2/libgit2sharp/blob/eaa698d078941fd5e3cc82b59b885cd35d8cc0f8/CHANGES.md)).
  What 0.32 changed can't be verified here, because the GitHub releases API was unreachable.
- **Native binaries 2.0.324** (2026-07-20) contain `git2-5853918.dll` for win-x86, win-x64 and
  win-arm64, plus Linux and macOS builds. They also contain `libgit2_hash.txt` =
  `5853918c4c6a7b12f8becf4bd11ff4362ebb9020` (from the downloaded `.nupkg`;
  [NuGet](https://www.nuget.org/packages/LibGit2Sharp.NativeBinaries/2.0.324)). At that commit
  `include/git2/version.h` says **`LIBGIT2_VERSION "1.8.6"`**
  ([version.h@5853918](https://github.com/libgit2/libgit2/blob/5853918c4c6a7b12f8becf4bd11ff4362ebb9020/include/git2/version.h)).
- **Upstream is ahead.** libgit2 `main` reports `2.0.0-rc.1`. Its changelog says v1.9.0 "is
  expected to be the final release in the libgit2 v1.x lineage" and that v2.0 brings "API and
  ABI changes to support SHA256"
  ([changelog](https://github.com/libgit2/libgit2/blob/main/docs/changelog.md)). LibGit2Sharp
  therefore ships the 1.8 line, one minor release behind the last 1.x (1.9). The 2.0 ABI break,
  now at release-candidate stage on `main`, is still ahead of it.
- **Patch releases since 0.32 (fact-check 2026-12-03).** Upstream tags (read with
  `git ls-remote` and shallow fetches of the tags) show `v1.8.7` and `v1.9.7`, both with
  commit dates of 2026-08-13, and `v2.0.0-rc.1` with a commit date of 2026-10-14 (commit dates,
  not published release dates)
  ([tags](https://github.com/libgit2/libgit2/tags)). So "v1.9.0 is the final 1.x" means the
  final 1.x *minor* line; patch releases continue. v1.8.7 "is a security release with one
  change": escaping remote repository paths in the **libssh2** transport
  ([changelog@v1.8.7](https://github.com/libgit2/libgit2/blob/v1.8.7/docs/changelog.md)).
  The native binaries are built with `-D USE_SSH=exec`
  ([build.libgit2.ps1](https://github.com/libgit2/libgit2sharp.nativebinaries/blob/master/build.libgit2.ps1),
  [build.libgit2.sh](https://github.com/libgit2/libgit2sharp.nativebinaries/blob/master/build.libgit2.sh)),
  so that fix probably does not affect them (inference). The point stands that
  LibGit2Sharp lags upstream patch releases by months.
- **Windows build flags:** the native Windows builds use `-D USE_SSH=exec -D USE_HTTPS=Schannel`
  ([build.libgit2.ps1](https://github.com/libgit2/libgit2sharp.nativebinaries/blob/master/build.libgit2.ps1)).
  TLS goes through the Windows certificate store, and SSH runs an external `ssh` (see 1.3).
- **.NET 10/11 support** is an inference: the `net8.0` asset loads on .NET 10/11 by normal TFM
  compatibility, but no `net10.0`/`net11.0` asset exists. LibGit2Sharp 0.30 had "Updates for
  trimming compatibility"
  ([CHANGES.md](https://github.com/libgit2/libgit2sharp/blob/master/CHANGES.md)). That doesn't
  matter for an R2R + JIT app, where P/Invoke into the native DLL works normally.

#### 1.2 Licence: libgit2 GPLv2 with linking exception, in a GPL-3.0 app

From [libgit2 COPYING](https://github.com/libgit2/libgit2/blob/main/COPYING):

- "the only valid version of the GPL as far as this project is concerned is _this_ particular
  version of the license (ie v2, not v2.2 or v3.x or whatever)".
- Linking exception: "the authors give you unlimited permission to link the compiled version of
  this library into combinations with other programs, and to distribute those combinations
  without any restriction coming from the use of this file. (The General Public License
  restrictions do apply in other respects; for example, they cover modification of the file,
  and distribution when not linked into a combined executable.)"
- COPYING also lists bundled third-party code under other licences: zlib, ISC (clar), PCRE2,
  **LGPL-2.1 (winhttp definition files)**, MIT (SHA1DC, ntlmclient, llhttp), public domain and
  BSD-style.

Reading (needs legal review, not a fact):

- GPLv2-only code and GPL-3.0 code can't normally be combined. The linking exception is what
  makes the combination possible: as long as libgit2 is used **unmodified** and "linked into a
  combination", the GPL-2.0 terms add no restriction on the combined work, so a GPL-3.0 app
  should be able to ship it.
- Open point: LibGit2Sharp loads `git2-<hash>.dll` by P/Invoke as a **separate file**, not as a
  statically linked part of one executable. The parenthetical names "distribution when not
  linked into a combined executable" as still under the GPL. Most readers treat a dynamically
  loaded, unmodified DLL shipped with the app as "linked", but the text doesn't say so. To be
  safe, ship the libgit2 licence file (the nupkg already includes `libgit2/libgit2.license.txt`)
  and point to the matching source.
- Modifying libgit2 would put the modified code under GPLv2-only, which can't be relicensed to
  GPL-3.0. So: **don't patch libgit2**.

#### 1.3 libgit2 feature gaps at the shipped commit (1.8.6)

Read directly from source at `5853918`:

- **Repository extensions:** `builtin_extensions[] = { "noop", "objectformat", "worktreeconfig" }`.
  `check_extensions` returns early when the repository format version is below 1. For version
  1 and above, any other `extensions.*` key fails `check_valid_extension` with "unsupported
  extension name" unless the caller registers it as a user extension
  ([repository.c@5853918](https://github.com/libgit2/libgit2/blob/5853918c4c6a7b12f8becf4bd11ff4362ebb9020/src/libgit2/repository.c)).
  LibGit2Sharp exposes "Set / get supported extensions" (#1908,
  [CHANGES.md](https://github.com/libgit2/libgit2sharp/blob/master/CHANGES.md)).
  - Consequence (inference): repositories that git creates with newer extensions, such as
    partial-clone promisor remotes or a non-default ref storage format, are refused or, if the
    extension is force-allowed, mishandled. Which extensions current git writes by default was
    not checked.
- **Sparse checkout:** the word "sparse" does not appear in `src/libgit2/checkout.c` (2,813
  lines), `status.c` (584 lines) or `index.c` (3,978 lines) at that commit. Each file was
  fetched with HTTP 200 and then grepped. Neither `include/git2/sparse.h` nor
  `src/libgit2/sparse.c` exists (HTTP 404). A 2022 PR (#6394) proposed
  basic sparse support *(secondary; merge status not verified)*. Treat sparse checkout as
  unsupported.
- **Shallow clone:** supported since LibGit2Sharp 0.31 (`FetchOptions.Depth`)
  ([CHANGES.md](https://github.com/libgit2/libgit2sharp/blob/master/CHANGES.md)).
- **Hooks:** `src/libgit2/commit.c` (1,191 lines, HTTP 200) contains no reference to hooks. In
  `repository.c`, "hooks" appears only as a path item (`GIT_REPOSITORY_ITEM_HOOKS`). So a
  LibGit2Sharp commit almost certainly does not run `pre-commit`/`commit-msg` hooks, and a
  wrapper would have to run them itself. This is inferred from the source; it was not run. The
  Rust crate `git2-hooks` describes itself as one that "adds git hook functionality on top of
  git2-rs" ([docs.rs](https://docs.rs/crate/git2-hooks/latest)), which supports this reading.
- **SSH:** `USE_SSH=exec` runs an external OpenSSH. The command comes from `GIT_SSH_COMMAND`,
  then `GIT_SSH`, then `core.sshCommand`, with a default of `"ssh"`
  ([ssh_exec.c@5853918](https://github.com/libgit2/libgit2/blob/5853918c4c6a7b12f8becf4bd11ff4362ebb9020/src/libgit2/transports/ssh_exec.c)).
  libgit2 1.8 calls this "optional, experimental support for invoking OpenSSH"
  ([1.8.0 changelog](https://github.com/libgit2/libgit2/blob/v1.8.0/docs/changelog.md)). This
  depends on `ssh.exe` being on PATH, and any passphrase or host-key prompt would hit the
  console problem described in [process-hosting.md](process-hosting.md). This was not tested.
- **Worktrees:** an API exists, and 0.31 fixed "Repository.Worktrees.Add leaves now worktree
  empty" ([CHANGES.md](https://github.com/libgit2/libgit2sharp/blob/master/CHANGES.md)).
  libgit2 documents path-reporting differences (trailing slashes). It also treats **Windows
  junctions as symlinks, where Git for Windows treats them as directories**
  ([differences-from-git.md@5853918](https://github.com/libgit2/libgit2/blob/5853918c4c6a7b12f8becf4bd11ff4362ebb9020/docs/differences-from-git.md)).
  So `Show Changes` could disagree with `git status` in a repository that contains junctions.
- **No GC/maintenance:** "libgit2 has no functionality to remove objects"
  ([changelog](https://github.com/libgit2/libgit2/blob/main/docs/changelog.md), v1.9.0 notes).
- **Credentials:** libgit2 has no built-in Git Credential Manager integration; a LibGit2Sharp
  caller supplies credentials in a callback. That is an inference from the API shape and was
  not verified against docs. A possible route is to call `git credential fill` as a child
  process *(unverified)*.

#### 1.4 Precedent: GUI clients moving from libgit2 to git.exe

- GitKraken (2023-08-14) said it was migrating from libgit2 to the git executable because
  "there is an order of magnitude difference in development between Git and libgit2", libgit2
  "tends to focus on features required for Git hosts, not clients", and because of "poor LFS
  performance, SSH configuration support"
  ([GitKraken blog](https://gitkraken.com/blog/gitkraken-client-migrating-from-libgit2-to-git-executable)).
- Visual Studio 2015 used LibGit2Sharp, and VS 2017 reportedly switched to `git.exe` *(secondary:
  [Andrew Lock](https://andrewlock.net/git-integration-improvements-in-visual-studio-2017),
  [InfoQ](https://www.infoq.com/news/2017/03/vs2017-git); no current Microsoft statement found)*.

#### 1.5 git CLI machine-readable formats (tier 2)

Latest git is **2.56.1, released 2026-10-26** ([git-scm.com](https://git-scm.com/)).

- **`git status --porcelain=v2 -z [--branch] [--show-stash]`**
  ([git-status](https://git-scm.com/docs/git-status)):
  - Porcelain output "will remain stable across Git versions and regardless of user
    configuration".
  - v2 has typed records:
    - `1 <XY> <sub> <mH> <mI> <mW> <hH> <hI> <path>` (ordinary change)
    - `2 ... <X><score> <path><sep><origPath>` (rename/copy)
    - `u ...` (unmerged)
    - `? <path>` (untracked)
    - `! <path>` (ignored)
  - Headers: `# branch.oid`, `# branch.head`, `# branch.upstream`, `# branch.ab +<ahead>
    -<behind>` and `# stash <N>`. "Parsers should ignore headers they don't recognize."
  - With `-z`, "pathnames are printed as is and without any quoting and lines are terminated
    with a NUL". This removes `core.quotePath` escaping, which is the usual source of parsing
    bugs.
- **`git log -z --format=...`**: `-z` "Separate[s] the commits with NULs instead of newlines".
  With `--raw`/`--numstat` it also uses NULs as field terminators and leaves pathnames
  unmunged. `%x00` in a format emits a NUL byte, so fields can be split by NUL. Dates can be
  machine-friendly with `--date=iso-strict` or `--date=unix`, and `%(trailers)` exposes
  trailers ([git-log](https://git-scm.com/docs/git-log)).
- **`git for-each-ref --format=...`**: the `%(fieldname)` interpolation supports `%00`. Useful
  fields include `refname`, `objectname`, `upstream`, `upstream:track` (`[ahead N, behind M]`
  or `[gone]`), `HEAD`, `worktreepath` and `committerdate`. There is **no JSON output**; the
  only quoting modes are `--shell`, `--perl`, `--python` and `--tcl`
  ([git-for-each-ref](https://git-scm.com/docs/git-for-each-ref)).
- git has no general `--json` flag on any of these commands. Structure comes from
  NUL-delimited, documented field layouts, not from JSON.

#### 1.6 Other git options

- **Managed (pure .NET) git libraries** *(secondary: one search; none was opened and maintenance
  status was not checked)*:
  - SharpGit2 (1.0.0-alpha.1) and GitDotNet (0.1.81-alpha) claim read/write support.
  - ManagedGitLib, GitCore and GitReader are read-only.
  - AmpScm is described as Apache-2.0 and fully managed.
  - XenoAtom.Interop.libgit2 is another libgit2 binding.
  None looks like a mature LibGit2Sharp replacement; read-only ones could serve status-bar
  style queries.
  ([SharpGit2](https://www.nuget.org/packages/SharpGit2/),
  [GitDotNet](https://www.nuget.org/packages/GitDotNet),
  [ManagedGitLib](https://www.nuget.org/packages/ManagedGitLib/),
  [GitCore](https://github.com/Viir/GitCore), [AmpScm](https://www.github.com/AmpScm/AmpScm),
  [XenoAtom.Interop.libgit2](https://www.nuget.org/packages/XenoAtom.Interop.libgit2))
- **Bundling git itself (MinGit):** Git for Windows publishes MinGit, "an intentionally minimal,
  non-interactive distribution of Git for Windows" with "third-party applications as its
  intended audience".
  - It omits Perl and Tcl/Tk.
  - Hooks and aliases are only partly supported because "there is no `/usr/bin/bash`", though
    "most aliases and hooks work in MinGit" and a shell is available as `/bin/sh`
    ([MinGit](https://gitforwindows.org/mingit)). Scripts with a `#!/usr/bin/bash` shebang
    will not run. Git for Windows' terminal prompt also tries `bash` first and falls back to
    `CONIN$` when bash is missing
    ([git-for-windows compat/terminal.c@83482f6](https://github.com/git-for-windows/git/blob/83482f6816194cd897e71ccb8e4885f7e8b2ea2c/compat/terminal.c)).
  - Bundling it would remove the "git must be installed" dependency of the CLI route. It is
    GPLv2 software run as a separate program, not linked. The licence statement itself was not
    opened.
  - A NuGet package `Git-Windows-Minimal` (2.56.1) also exists *(secondary)*.
- Hybrid: LibGit2Sharp for fast **read-only** queries (status bar, branch name, log for a panel,
  diff for a viewer) and the git CLI for **writes and network** (commit with hooks, push/pull
  with GCM/SSH, sparse/partial repositories). This combination is an option the evidence
  suggests, not something verified.

### 2. dotnet build, test and restore

#### 2.1 MSBuild in-process (Microsoft.Build + MSBuildLocator)

- **Versions:**
  - Microsoft.Build 18.12.2, published 2026-11-11, MIT, targets `net11.0` and `net472`
    (18.10.1 and later are all `net11.0`)
    ([NuGet](https://www.nuget.org/packages/Microsoft.Build/18.12.2)).
  - Microsoft.Build.Locator 1.11.2, published 2025-11-25, MIT, targets `net8.0` and `net46`
    ([NuGet](https://www.nuget.org/packages/Microsoft.Build.Locator/1.11.2)).
- **Rules** ([Find MSBuild and use its API](https://learn.microsoft.com/en-us/visualstudio/msbuild/find-and-use-msbuild-versions)):
  - Reference the Microsoft.Build packages with `ExcludeAssets=runtime`; "you must not
    distribute its assemblies with your application".
  - Register an instance before any method that touches `Microsoft.Build` types is JIT-compiled.
  - The .NET Core build of the Locator "can only find instances of MSBuild built with .NET Core,
    the MSBuild used by `dotnet.exe` in .NET SDK installations".
- **Runtime coupling (source):** `DotNetSdkLocationHelper.GetInstance` skips an SDK when
  `major > Environment.Version.Major || (major == Environment.Version.Major && minor >
  Environment.Version.Minor)`, because "Components of the SDK often have dependencies on the
  runtime they shipped with"
  ([source](https://github.com/microsoft/MSBuildLocator/blob/master/src/MSBuildLocator/DotNetSdkLocationHelper.cs)).
  - So a .NET 11 app can host the .NET 11 SDK's MSBuild (and older ones), but **not** a .NET 12
    SDK. When a user installs .NET 12 and their `global.json` pins it, in-process builds stop
    working until the app moves to .NET 12.
  - There is an `allowQueryAllRuntimeVersions` switch that skips this check. Whether the newer
    SDK's tasks then actually run on the older runtime was not verified. The source comment
    suggests they often won't.
- **SDK lookup order:** `DOTNET_ROOT`, the current process path if it is dotnet.exe,
  `DOTNET_HOST_PATH`, `DOTNET_MSBUILD_SDK_RESOLVER_CLI_DIR`, then `PATH`
  ([README](https://github.com/microsoft/MSBuildLocator/blob/master/README.md)).
- **Self-contained hosts:** not verified. One community thread reports a self-contained
  single-file Roslyn tool failing to open a solution through the Locator *(secondary:
  [answeroverflow](https://www.answeroverflow.com/m/1127945269779107921))*. The app is
  self-contained (it carries its own runtime), so this needs a prototype.
- **What you get in-process:** `ILogger` events (errors and warnings with file, line, column
  and code; project start/finish; target and task events), evaluated `Project` objects
  (properties, items) and `BuildResult`s. Inference from the API, not prototyped: MSBuild
  still launches its own worker node processes for `-m` builds, and tasks run in the hosting
  process, so a misbehaving task can crash or hang the app.
- **ReadyToRun/JIT:** loading SDK assemblies at run time requires JIT and dynamic assembly
  loading. This works in an R2R app and is impossible under NativeAOT (see
  [extensions-aot.md](extensions-aot.md)).

#### 2.2 MSBuild out-of-process with structured channels (tier 2)

All of these work through `dotnet build`, `dotnet publish` and `dotnet msbuild`. The
[MSBuild command-line reference](https://learn.microsoft.com/en-us/visualstudio/msbuild/msbuild-command-line-reference)
says those commands "pass these switches to MSBuild ... however `dotnet run` does not".

- **Custom logger:** `-logger:[LoggerClass,]LoggerAssembly[;LoggerParameters]`. The app ships a
  small logger DLL that MSBuild loads into its own process; the logger forwards
  `BuildEventArgs` to the app over a named pipe. `-distributedLogger` attaches a forwarding
  logger to each node. `-noConsoleLogger` silences the text logger. This needs a prototype; how
  common it is among IDE-like tools was not checked. Constraint (inference): the logger DLL must target
  a framework the SDK's MSBuild can load, so `netstandard2.0` or the SDK's own TFM, not the
  app's `net11.0` if an older SDK runs the build.
- **Binary log:** `-bl[:file.binlog][;ProjectImports=None|Embed|ZipFile]` "Serializes all build
  events to a compressed binary file". A binlog "can be 'played back' by passing it to
  msbuild.exe as an argument instead of a project/solution"
  ([command line](https://learn.microsoft.com/en-us/visualstudio/msbuild/msbuild-command-line-reference)).
  - Read it with **MSBuild.StructuredLogger 2.3.269** (2026-10-28, MIT, `net10.0` and
    `netstandard2.0`; [NuGet](https://www.nuget.org/packages/MSBuild.StructuredLogger/2.3.269)).
    `BinaryLog.ReadBuild` gives a tree and `BinLogReader` gives raw records
    ([msbuildlog.com](https://msbuildlog.com/)).
  - Caution: the binlog "contains and exposes all environment variables", and secrets in them
    end up in plaintext ([msbuildlog.com](https://msbuildlog.com/)). Delete it after reading or
    keep it in a private location.
  - A binlog is written as the build runs, but reading it live is not a documented scenario;
    use the custom logger for live progress.
- **Evaluation and target results as JSON (MSBuild 17.8+):** `-getProperty`, `-getItem` and
  `-getTargetResult`. A single property is plain text; several properties, or any item or
  target result, come out as JSON (`{"Properties":…, "Items":…, "TargetResults":…}`). Without
  `-target`, "no targets are built"
  ([evaluate items and properties](https://learn.microsoft.com/en-us/visualstudio/msbuild/evaluate-items-and-properties)).
  - Good for `Show Project Info` (TargetFramework, OutDir, PackageReference items) without
    hosting MSBuild.
- **Compiler diagnostics as SARIF:** `-p:ErrorLog=diag.sarif,version=2.1` makes the C# compiler
  write a SARIF 2.1.0 log of all compiler and analyzer diagnostics
  ([errors-warnings](https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/compiler-options/errors-warnings)).
  This covers only the compiler (csc), not other MSBuild tasks or NuGet.
- **Canonical text format (fallback):** MSBuild and VS recognize
  `Origin : Subcategory Category Code : Text`, for example
  `Main.cs(17,20): warning CS0168: ...`. Category "must not be localized"
  ([diagnostic format](https://learn.microsoft.com/en-us/visualstudio/msbuild/msbuild-diagnostic-format-for-tasks)).
  This is documented and parseable, but the message text is localized and the line comes from
  a text logger.
- **Console and terminal logger:** `--tl:[auto|on|off]`. `auto` enables the terminal logger only
  if stdout isn't redirected ([dotnet build](https://learn.microsoft.com/en-us/dotnet/core/tools/dotnet-build)).
  For the terminal logger: "Don't parse the output or otherwise rely on it remaining unchanged
  in future versions"
  ([command line](https://learn.microsoft.com/en-us/visualstudio/msbuild/msbuild-command-line-reference)).
  For a captured text view, use `-tl:off -clp:NoSummary;ForceNoAlign;DisableConsoleColor` (all
  documented `-clp` parameters). `-v` sets verbosity (`q`, `m`, `n`, `d`, `diag`).

#### 2.3 dotnet restore

- **Restore output is a file:** restore writes `project.assets.json`, which "lists the
  dependencies of your application". Restore runs implicitly from `build`, `test`, `run`,
  `publish` and `pack`, and `--no-restore` turns that off
  ([dotnet build](https://learn.microsoft.com/en-us/dotnet/core/tools/dotnet-build)).
  `project.assets.json` is JSON, so a wrapper can read the resolved package graph after a
  restore. Its schema was not examined here; NuGet.ProjectModel (part of the NuGet Client SDK,
  "lock files, assets file") has types for it
  ([NuGet Client SDK](https://learn.microsoft.com/en-us/nuget/reference/nuget-client-sdk)).
- **Restore diagnostics** (NU1xxx warnings and errors) come from MSBuild targets in the same
  `dotnet build`/`dotnet restore` run. The inference is that they arrive through the same
  channels as build diagnostics (custom logger, binlog, canonical text lines); this was not
  verified. `dotnet package list --format json` gives the resolved package view (2.5).

#### 2.4 dotnet test

- **Two modes**
  ([unit testing with dotnet test](https://learn.microsoft.com/en-us/dotnet/core/testing/unit-testing-with-dotnet-test),
  updated 2026-11-10):
  - VSTest mode is the default.
  - MTP mode is opted into with `global.json` `{"test":{"runner":"Microsoft.Testing.Platform"}}`
    (.NET 10 SDK and later; MTP 1.7 or newer). Since .NET 11 the `DOTNET_TEST_RUNNER`
    environment variable does the same.
  - Running MTP projects in VSTest mode "is considered legacy".
- **VSTest structured output:**
  - `--logger trx` / `--logger "trx;LogFilePrefix=..."` writes TRX (XML) under
    `--results-directory`, `TestResults` by default
    ([dotnet test (VSTest)](https://learn.microsoft.com/en-us/dotnet/core/tools/dotnet-test-vstest)).
  - Exit codes are only 0 or 1.
  - The programmatic path is **Microsoft.TestPlatform.TranslationLayer** 18.12.0 (MIT,
    2026-11-11; [NuGet](https://www.nuget.org/packages/Microsoft.TestPlatform.TranslationLayer)),
    the `VsTestConsoleWrapper` API IDEs use. Not opened in detail here.
- **MTP structured output:**
  - **TRX:** `--report-trx` needs `Microsoft.Testing.Extensions.TrxReport` (2.5.3, MIT) in
    each test project, "Otherwise, the test application rejects the option with MTP exit code
    5"
    ([unit testing with dotnet test](https://learn.microsoft.com/en-us/dotnet/core/testing/unit-testing-with-dotnet-test)).
  - **Server mode (JSON-RPC):** the test executable runs with
    `--server jsonrpc --client-host <host> --client-port <port>` over loopback TCP. Requests
    and notifications include `initialize`, `testing/discoverTests`, `testing/runTests`,
    `testing/testUpdates/tests` (results as they happen) and `testing/testUpdates/attachments`
    (TRX, coverage). A JSON Schema is published. It currently advertises
    `multiRequestSupport: false`
    ([protocol intro](https://github.com/microsoft/testfx/blob/main/docs/mstest-runner-protocol/001-protocol-intro.md)).
  - The canonical client is the source-only, MIT
    `Microsoft.Testing.Platform.ServerMode.Client.Sources` 2.5.3. It "compiles the same protocol
    and serialization source files the server uses, so it is wire compatible by construction"
    ([NuGet](https://www.nuget.org/packages/Microsoft.Testing.Platform.ServerMode.Client.Sources)).
  - A separate binary named-pipe protocol (`--server dotnettestcli`) is what `dotnet test`
    itself uses ([protocol intro](https://github.com/microsoft/testfx/blob/main/docs/mstest-runner-protocol/001-protocol-intro.md)).
- **Licence note:** some MTP extensions are not MIT. `Microsoft.Testing.Extensions.CodeCoverage`
  and `...Retry` carry a custom licence URL instead of an SPDX expression (NuGet registration
  data). That doesn't affect the app unless it redistributes them; they are the user's test
  dependencies.

#### 2.5 NuGet

- **NuGet.Protocol 8.0.0** (2026-11-10, Apache-2.0, `net10.0` and `net472`;
  [NuGet](https://www.nuget.org/packages/NuGet.Protocol/8.0.0)) offers `PackageSearchResource`,
  `FindPackageByIdResource`, `PackageMetadataResource` and authenticated sources.
  - Support policy: "We do not guarantee API stability, as our team's responsibility is
    tooling, not libraries"
    ([NuGet Client SDK](https://learn.microsoft.com/en-us/nuget/reference/nuget-client-sdk)).
  - Apache-2.0 is compatible with GPL-3.0 (D-011 lists it as fine).
- **Plain HTTP alternative:** the NuGet V3 search endpoint returns JSON and can be called with
  `HttpClient` + `System.Text.Json` and no NuGet libraries
  ([Search API](https://learn.microsoft.com/en-us/nuget/api/search-query-service-resource);
  doc page not opened). The `azuresearch-usnc.nuget.org/query` endpoint was called from this
  session and returned JSON.
  - Missing from that path: `nuget.config` source and credential handling, which NuGet.Protocol
    (with NuGet.Configuration) gives you.
- **CLI JSON:**
  - `dotnet package search <term> --format json` returns
    `{"version":2,"problems":[],"searchResult":[{"sourceName":…,"packages":[{"id","latestVersion","totalDownloads","owners"}]}]}`
    (.NET 8.0.2xx and later;
    [dotnet package search](https://learn.microsoft.com/en-us/dotnet/core/tools/dotnet-package-search)).
  - `dotnet package list --format json [--output-version 1]` works with `--outdated`,
    `--vulnerable`, `--deprecated` and `--include-transitive` (.NET SDK 7.0.200 and later). It
    auto-restores since .NET 10
    ([dotnet package list](https://learn.microsoft.com/en-us/dotnet/core/tools/dotnet-package-list)).

#### 2.6 dotnet CLI introspection and completion

- **`--cli-schema` (.NET 10+)** is "available on all CLI commands. When used, it outputs a JSON
  representation of the CLI command tree for the invoked command or subcommand". The JSON has
  `name`, `version`, `description`, `arguments` (with `arity`), `options` (with `helpName`) and
  `subcommands`
  ([.NET 10 SDK what's new](https://learn.microsoft.com/en-us/dotnet/core/whats-new/dotnet-10/sdk)).
  A wrapper or the completion engine can read the grammar of the installed SDK instead of
  hard-coding it.
- **`dotnet complete [--position N] "<line>"`** returns candidates one per line; this is the
  dynamic completion back end. Since .NET 10, `dotnet completions script <shell>` makes
  "hybrid" scripts that still "fall back to the `dotnet complete` command for dynamic content
  (such as NuGet package IDs)"
  ([enable tab completion](https://learn.microsoft.com/en-us/dotnet/core/tools/enable-tab-autocomplete),
  updated 2026-12-01). For xTerminal, `dotnet complete` is a newline-separated, tier-2-ish
  source of dynamic values such as package IDs. Its output format is not formally specified.
- **Text-only commands:**
  - `dotnet --list-sdks`, `--list-runtimes` and `--info` print text
    ([dotnet](https://learn.microsoft.com/en-us/dotnet/core/tools/dotnet)).
  - Structured alternative: hostfxr exports `hostfxr_get_dotnet_environment_info`, which returns
    `hostfxr_dotnet_environment_info` with arrays of `{version, path}` SDKs and `{name, version,
    path}` frameworks ([hostfxr.h](https://github.com/dotnet/runtime/blob/main/src/native/corehost/hostfxr.h)).
    It can be called by P/Invoke from the app once `hostfxr.dll` is located (MSBuildLocator
    already does this kind of lookup).
  - `dotnet sln list` prints project paths as text
    ([dotnet sln](https://learn.microsoft.com/en-us/dotnet/core/tools/dotnet-sln)). The
    structured alternative is **Microsoft.VisualStudio.SolutionPersistence** 1.0.52 (MIT,
    `net8.0`/`net472`), the library that reads and writes `.sln`/`.slnx`
    ([NuGet](https://www.nuget.org/packages/Microsoft.VisualStudio.SolutionPersistence),
    [repo](https://github.com/microsoft/vs-solutionpersistence)). Its API was not examined.

### 3. Native file and process operations in .NET (Windows)

- **Long paths:** ".NET Core and .NET 5+ handles long paths implicitly and doesn't perform a
  `MAX_PATH` check" ([file path formats](https://learn.microsoft.com/en-us/dotnet/standard/io/file-path-formats)).
  Internally, `PathInternal.EnsureExtendedPrefixIfNeeded` adds `\\?\`, as seen in
  `CreateSymbolicLink`
  ([Interop.CreateSymbolicLink.cs](https://github.com/dotnet/runtime/blob/main/src/libraries/Common/src/Interop/Windows/Kernel32/Interop.CreateSymbolicLink.cs)).
  Child processes such as git have their own long-path rules; this doesn't extend to them.
- **No directory copy and no progress in System.IO:**
  - `System.IO.Directory` in .NET 11 has `Move`, `Delete`, `CreateSymbolicLink`,
    `ResolveLinkTarget` and enumeration, but **no `Copy`**
    ([Directory, net-11.0](https://learn.microsoft.com/en-us/dotnet/api/system.io.directory?view=net-11.0)).
    An API proposal for `Directory.Copy` stalled on agreeing an error policy *(secondary:
    [dotnet/runtime#60903](https://github.com/dotnet/runtime/issues/60903))*. Microsoft's docs
    show a hand-written recursive copy *(secondary: search hit, page not opened;
    [how to copy directories](https://learn.microsoft.com/en-us/dotnet/standard/io/how-to-copy-directories))*.
  - `File.Copy` on Windows calls `CopyFileEx(src, dst, IntPtr.Zero, IntPtr.Zero, ref cancel,
    flags)`, a **null progress routine**
    ([Interop.CopyFile.cs](https://github.com/dotnet/runtime/blob/main/src/libraries/Common/src/Interop/Windows/Kernel32/Interop.CopyFile.cs)).
    Per-file byte progress and cancellation need the app's own P/Invoke to `CopyFileEx` or
    `CopyFile2` with a callback, or a stream copy that reports progress. (These Win32 APIs'
    progress callbacks are from general knowledge; their docs were not opened here.)
  - `Microsoft.VisualBasic.FileIO.FileSystem.CopyDirectory` exists in the BCL
    ([FileSystem.vb](https://github.com/dotnet/runtime/blob/main/src/libraries/Microsoft.VisualBasic.Core/src/Microsoft/VisualBasic/FileIO/FileSystem.vb)).
    It takes one of two paths:
    - With a `UIOption` (and an interactive session) it calls `ShellCopyOrMove`, which uses
      `SHFileOperation` and reports progress only in the shell's own dialog.
    - Without UI it walks the tree in managed code (`CopyOrMoveDirectoryNode`), collecting
      per-file errors.
    Neither path gives a progress callback, so it doesn't give structured progress.
  - **Symlinks and junctions while copying:** a recursive copy must decide whether to follow
    them. `EnumerationOptions.AttributesToSkip` should be able to skip `ReparsePoint`
    *(from API knowledge, not re-checked)*. dotnet/runtime#52666 asks for better control
    *(secondary)*.
- **Recycle bin:** `FileSystem.DeleteFile/DeleteDirectory(path, UIOption, RecycleOption.SendToRecycleBin)`
  is documented for net-11.0 in `Microsoft.VisualBasic.Core.dll`
  ([DeleteFile](https://learn.microsoft.com/en-us/dotnet/api/microsoft.visualbasic.fileio.filesystem.deletefile)).
  - Its source calls `SHFileOperation` with `FOF_ALLOWUNDO` and throws
    `PlatformNotSupportedException` off Windows
    ([FileSystem.vb](https://github.com/dotnet/runtime/blob/main/src/libraries/Microsoft.VisualBasic.Core/src/Microsoft/VisualBasic/FileIO/FileSystem.vb)).
  - "The `showUI` and `recycle` parameters are not supported in applications that are not user
    interactive". That doesn't apply here, since xTerminal is interactive.
  - Whether `SHFileOperation` handles paths longer than MAX_PATH was not verified; the modern
    shell API for this is `IFileOperation` (COM) *(not opened here)*.
- **Symlinks:** `File.CreateSymbolicLink` / `Directory.CreateSymbolicLink` pass
  `SYMBOLIC_LINK_FLAG_ALLOW_UNPRIVILEGED_CREATE` on Windows 10 build 14972 and later. That flag
  works only when "Developer Mode" is on; otherwise the call needs elevation
  ([Interop.CreateSymbolicLink.cs](https://github.com/dotnet/runtime/blob/main/src/libraries/Common/src/Interop/Windows/Kernel32/Interop.CreateSymbolicLink.cs)).
  .NET has no API to create junctions (that would need `DeviceIoControl` with
  `FSCTL_SET_REPARSE_POINT`; inference, not checked).
- **Processes:** see [process-hosting.md](process-hosting.md).

### 4. winget, npm, pip and others

- **winget CLI:**
  - `winget list` has no JSON or output-format option; its full options table was checked
    ([winget list](https://learn.microsoft.com/en-us/windows/package-manager/winget/list),
    2026-07-19). Requests for machine-readable `list` output go back years *(secondary:
    [#3051](https://github.com/microsoft/winget-cli/issues/3051),
    [#2032](https://github.com/microsoft/winget-cli/issues/2032))*.
  - `winget export` writes JSON to a file (secondary, not opened).
- **winget COM/WinRT API:** `Microsoft.Management.Deployment` (contract version 31, "For version
  1.31") ([PackageManager.idl](https://github.com/microsoft/winget-cli/blob/master/src/Microsoft.Management.Deployment/PackageManager.idl)).
  - `PackageManager` provides `GetPackageCatalogByName`, `GetLocalPackageCatalog` and
    `CreateCompositePackageCatalog`.
  - `PackageCatalogReference.ConnectAsync()` connects to a catalog, and `FindPackagesAsync(FindPackagesOptions)`
    searches it.
  - The actions report progress through `IAsyncOperationWithProgress`:
    `InstallPackageAsync`/`UpgradePackageAsync` (`InstallProgress`),
    `UninstallPackageAsync`, `DownloadPackageAsync` and `RepairPackageAsync`.
- **winget packaging:** `Microsoft.WindowsPackageManager.ComInterop` (MIT; latest stable 1.29.380,
  1.30.100-preview) targets `net8.0-windows10.0.26100`.
  `Microsoft.WindowsPackageManager.InProcCom` 1.30.310 (MIT) ships "In-Proc Com Binaries"
  ([ComInterop](https://www.nuget.org/packages/Microsoft.WindowsPackageManager.ComInterop),
  [InProcCom](https://www.nuget.org/packages/Microsoft.WindowsPackageManager.InProcCom)).
  - Implication: the app's TFM would need to become `net11.0-windows10.0.26100` (or similar)
    to consume the projection. Today's `xTerminal.csproj` is plain `net11.0`.
  - Activating the out-of-proc COM server from an unpackaged, self-contained app was **not
    verified**.
  - winget is delivered through App Installer as an MSIX package, so "the WinGet CLI is not
    supported in the system context"
    ([troubleshooting](https://learn.microsoft.com/en-us/windows/package-manager/winget/troubleshooting)).
- **Microsoft.WinGet.Client PowerShell module:** documented for repair and for use in the system
  context ([troubleshooting](https://learn.microsoft.com/en-us/windows/package-manager/winget/troubleshooting)).
  Its cmdlets return objects, but using them means hosting PowerShell. The COM API is the
  direct route.
- **npm:** `--json`: "Whether or not to output JSON data, rather than the normal output. Not
  supported by all npm commands"
  ([npm config](https://docs.npmjs.com/cli/v11/using-npm/config), docs show 11.21.3 as
  "Legacy"). Which commands support it was not enumerated; `ls`, `outdated`, `audit` and
  `view` are the usual ones *(unverified here)*.
- **pip:** `pip list --format json` (values: `columns`, `freeze`, `json`)
  ([pip list](https://pip.pypa.io/en/stable/cli/pip_list/), docs v26.3).

## Options compared

### git

| Option | Data quality | Coverage of git features | Process cost | Licence (GPL-3.0 app) | Runtime notes | Main risks |
| --- | --- | --- | --- | --- | --- | --- |
| LibGit2Sharp 0.32.0 (libgit2 1.8.6) | Typed objects in-process | No sparse checkout, no partial clone, no hooks, no GC; only 3 known repository extensions; junctions differ from Git for Windows; SSH via external `ssh` (experimental) | None per call | MIT wrapper; libgit2 GPLv2-only + linking exception (review needed) | net8.0 asset; P/Invoke native DLL; fine with R2R | Lags upstream; infrequent, irregular releases (9 and 20 month gaps); 2.0 ABI break ahead; behaviour can differ from `git` |
| git CLI, porcelain v2 `-z` / `--format` + `%x00` / `for-each-ref` | Stable documented records, NUL-delimited | Everything the user's git does: hooks, GCM, SSH config, LFS, sparse, worktrees | One process per query | git is GPLv2, but run as a separate program (not linked) | Needs git on PATH, or a bundled MinGit | Process overhead for frequent status; credential/SSH prompts need console handling (process-hosting.md) |
| Hybrid (LibGit2Sharp for reads, CLI for writes and network) | Both | Full, if routed correctly | Low for reads | As above | As above | Two code paths; reads and writes may see repo state differently |
| Scraping `git status` human output | Poor | Full | One process | n/a | n/a | Locale, config and colour dependent; git documents porcelain for exactly this reason |

### dotnet build, test and package data

| Option | Structured? | Live progress? | Couples app to SDK runtime? | Licence | Notes |
| --- | --- | --- | --- | --- | --- |
| In-process MSBuild (Microsoft.Build + Locator) | Yes, full `BuildEventArgs` and evaluation model | Yes | **Yes**: SDK major.minor must be ≤ app runtime | MIT | Requires JIT; tasks run inside the app; self-contained host unverified |
| `dotnet build` + custom `-logger` DLL over a pipe | Yes, same event types | Yes | No (logger must target a TFM the SDK can load) | MIT (own code) | Prototype needed; the usual IDE pattern |
| `dotnet build -bl` + MSBuild.StructuredLogger | Yes, complete | After the build (replay) | No | MIT | Binlog holds env vars and secrets; can be large |
| `-getProperty`/`-getItem`/`-getTargetResult` JSON | Yes, JSON | No | No | n/a | MSBuild 17.8+; ideal for project info queries |
| `-p:ErrorLog=x.sarif,version=2.1` | Yes, SARIF 2.1.0 | No | No | n/a | Compiler and analyzer diagnostics only |
| Canonical `file(l,c): error CODE: text` lines | Semi (documented format) | Yes (line by line) | No | n/a | Message text localized; fallback only |
| Terminal logger (`-tl`) output | No | Yes | No | n/a | Explicitly "Don't parse the output" |
| MTP server mode + ServerMode.Client.Sources | Yes, JSON-RPC | Yes (`testUpdates`) | No | MIT | Needs MTP 1.7+ test projects |
| VSTest TRX (`--logger trx`) / TranslationLayer | TRX XML / API | TRX: no; API: yes | No | MIT | Default mode for most existing projects |
| `dotnet package list/search --format json` | Yes, JSON | No | No | n/a | `list` auto-restores (.NET 10+) |
| NuGet.Protocol 8.0.0 | Typed | n/a | No | Apache-2.0 | "We do not guarantee API stability" |
| `--cli-schema`, hostfxr env-info API | JSON / native structs | n/a | No | n/a (MIT runtime) | For completion and SDK discovery |

### Package managers and file operations

| Need | Structured route | Fallback |
| --- | --- | --- |
| winget search/install/upgrade with progress | COM API `Microsoft.Management.Deployment` (MIT projection, Windows-specific TFM) | `winget` CLI text (no JSON for `list`) |
| npm | `--json` on supported commands | text |
| pip | `pip list --format json` | text |
| Folder copy with progress | Own recursive copy + `CopyFileEx`/`CopyFile2` callback (P/Invoke) | `File.Copy` per file (file-count progress only) |
| Delete to recycle bin | `Microsoft.VisualBasic.FileIO.FileSystem` (`SHFileOperation`) or `IFileOperation` COM | n/a |

## Implications for the design

These are evidence for D-046 and Q-026, not decisions.

- **A "documented machine format from a child process" tier should be a first-class wrapper
  type** alongside "in-process library". Most of what D-046 needs is available without hosting
  anything: git porcelain v2 `-z`, MSBuild JSON/binlog/SARIF/custom logger, MTP JSON-RPC, NuGet
  JSON, `npm --json`, `pip --format json`. That keeps the app decoupled from SDK and runtime
  versions and from GPLv2 linking questions, and it is still structured (no scraping).
- **Q-026 (LibGit2Sharp vs. git CLI):** the evidence favours the CLI for anything that writes
  or touches the network, because of hooks, credential managers, SSH config, sparse/partial
  repositories and junction semantics, and because client vendors moved that way. LibGit2Sharp
  remains attractive for cheap, frequent reads such as the status bar and the log panel. If it
  is used, the wrapper must handle "unsupported extension" errors by falling back to the CLI.
  Measuring `git status --porcelain=v2 -z` cost on a large repository on Windows would settle
  whether the read path needs LibGit2Sharp at all.
- **`Build Project` probably wants out-of-process MSBuild with a custom logger** (live,
  structured events), with `-bl` as an optional "capture everything" mode. The reason: an
  in-process build ties the app to "SDK ≤ app runtime", and users routinely install newer SDK
  previews. In-process evaluation (no build) could still be used for quick project queries
  when the SDK is old enough, though `-getProperty`/`-getItem` JSON may be simpler.
- **`Run Tests` can be truly structured for MTP projects** via the JSON-RPC client, with live
  per-test updates. VSTest projects fall back to TRX after the run, or to the TranslationLayer
  API. Detect the mode from `global.json` or `DOTNET_TEST_RUNNER`.
- **Completion for wrapped `dotnet` commands** can come from `--cli-schema` (static grammar) plus
  `dotnet complete` (dynamic values). This matches the D-044 idea that completion comes from
  typed parameter metadata.
- **`Copy Folder ToHere` must be xTerminal's own code.** .NET 11 has no `Directory.Copy`, and
  `File.Copy` gives no progress. A native command needs its own policies (overwrite, symlinks
  and junctions, errors, cancellation) and a `CopyFileEx`/`CopyFile2` progress callback, which
  feeds D-044's "progress" result type. Recycle-bin delete is available without new
  dependencies.
- **winget as a native wrapper** needs a Windows-specific TFM, or a separate wrapper module
  with its own TFM (fits D-048 modularity). It also needs a prototype for COM activation from
  an unpackaged app.
- **Licences:** everything found here is MIT or Apache-2.0 except libgit2 (GPLv2-only +
  linking exception, plus some LGPL-2.1 winhttp definition files bundled in libgit2). D-011
  says every dependency must be GPL-3.0-compatible, so libgit2 needs an explicit licence
  review before it is adopted.

## Uncertainties

- **libgit2 + GPL-3.0:** compatibility through the linking exception is a reading, not
  confirmed. Open questions: dynamic P/Invoke loading of a separately shipped DLL versus "linked
  into a combined executable", and the bundled LGPL-2.1 winhttp definition files. This needs
  legal review.
- **LibGit2Sharp 0.32.0 changes** are unknown: CHANGES.md wasn't updated and the GitHub API was
  unreachable. Maintenance cadence was inferred from release dates only.
- **libgit2 gaps** come from grep and reading source at `5853918`, not from running code.
  Sparse checkout, hooks and the extension list should be confirmed with a test repository on
  Windows. Which extensions current git (2.56) writes by default was not checked.
- **libgit2 `USE_SSH=exec` on Windows:** untested. Which `ssh.exe` it finds, and how prompts
  behave with no console, are unknown.
- **MSBuildLocator in a self-contained .NET 11 app:** unverified; only one secondary report.
  Prototype `RegisterDefaults`/`RegisterMSBuildPath` with the app as actually published.
- **Custom MSBuild logger out of process:** the required TFM for the logger DLL across SDK
  versions, and whether `-logger` loads it into every worker node or only the central node
  (`-distributedLogger` semantics), need a prototype.
- **MTP server mode for `dotnet test`-style orchestration:** the JSON-RPC client launches one
  test app. Building and finding all test executables in a solution (what `dotnet test` does)
  is the wrapper's job. Not prototyped.
- **winget COM** activation from an unpackaged, self-contained, possibly elevated app; and
  whether `ComInterop` works with a `net11.0-windows` TFM. Neither was verified.
- **`SHFileOperation` and long paths** in the VB recycle-bin path: not verified.
- **`dotnet complete` output format** is not formally specified, and the `--cli-schema` JSON
  schema is shown only by example.
- **npm `--json` coverage** per command was not enumerated.
- **Visual Studio's current git architecture** rests on 2017-era secondary sources.

## Fact-check notes

Checked 2026-12-03 by a second pass that tried to refute the key claims against primary
sources (NuGet registration API, downloaded `.nupkg`, raw source files, upstream tags).
Nothing was run on Windows.

| Claim | Verdict | Primary source |
| --- | --- | --- |
| LibGit2Sharp 0.32.0 published 2026-07-24, `net472`/`net8.0`, depends on NativeBinaries 2.0.324 = libgit2 `5853918` = `LIBGIT2_VERSION "1.8.6"` | Confirmed (registration API: 0.32.0 at 2026-07-24T07:36Z, exact dependency `[2.0.324]`; the 2.0.324 nupkg holds `git2-5853918.dll` for win-x86/x64/arm64; `version.h` at that commit says 1.8.6) | [NuGet](https://www.nuget.org/packages/LibGit2Sharp/0.32.0), [version.h@5853918](https://github.com/libgit2/libgit2/blob/5853918c4c6a7b12f8becf4bd11ff4362ebb9020/include/git2/version.h) |
| "v1.9.0 is the last 1.x and v2.0 brings API/ABI changes" | Quote confirmed; **added context:** patch releases v1.8.7 and v1.9.7 (commit dates 2026-08-13) and `v2.0.0-rc.1` (commit date 2026-10-14) exist. v1.8.7 is a libssh2-only security fix; the native binaries use `USE_SSH=exec`, so it probably does not apply (inference). | [changelog](https://github.com/libgit2/libgit2/blob/main/docs/changelog.md), [changelog@v1.8.7](https://github.com/libgit2/libgit2/blob/v1.8.7/docs/changelog.md), [build.libgit2.ps1](https://github.com/libgit2/libgit2sharp.nativebinaries/blob/master/build.libgit2.ps1) |
| libgit2 is "v2, not v2.2 or v3.x" plus a linking exception; GPL-3.0 compatibility needs legal review | Confirmed verbatim, including the parenthetical about "distribution when not linked into a combined executable". The section already flags that the DLL ships as a separate file. No legal verdict is given here. | [COPYING](https://github.com/libgit2/libgit2/blob/main/COPYING) |
| At `5853918`, only `noop`, `objectformat`, `worktreeconfig` are built-in extensions; others fail with "unsupported extension name" unless allow-listed | Confirmed (`builtin_extensions[]` and `check_valid_extension` in `repository.c`) | [repository.c@5853918](https://github.com/libgit2/libgit2/blob/5853918c4c6a7b12f8becf4bd11ff4362ebb9020/src/libgit2/repository.c) |
| MSBuildLocator skips SDKs whose major.minor is newer than the host runtime | Confirmed as the **default**: the check is skipped when `allowQueryAllRuntimeVersions` is true. The Summary now says "by default"; section 2.1 already noted the switch. | [DotNetSdkLocationHelper.cs](https://github.com/microsoft/MSBuildLocator/blob/master/src/MSBuildLocator/DotNetSdkLocationHelper.cs) |
| MSBuild 17.8+ `-getProperty` (multiple), `-getItem`, `-getTargetResult` print JSON; without `-target` no targets are built | Confirmed. A single `-getProperty` prints plain text, and `-getTargetResult` builds its targets. | [Evaluate items and properties](https://learn.microsoft.com/en-us/visualstudio/msbuild/evaluate-items-and-properties) |
| git porcelain "will remain stable"; `--porcelain=v2 -z` paths unquoted, NUL-terminated | Confirmed in git's `git-status` documentation source | [git-status](https://git-scm.com/docs/git-status) |
| MinGit: "intentionally minimal, non-interactive", for third-party apps; hooks/aliases partly supported | Confirmed; **added:** a shell is available as `/bin/sh` and "most aliases and hooks work"; only `/usr/bin/bash` scripts fail. | [MinGit](https://gitforwindows.org/mingit) |
| Microsoft.Testing.Platform.ServerMode.Client.Sources 2.5.3 | Version confirmed (published 2026-11-11); protocol details not re-read | [NuGet](https://www.nuget.org/packages/Microsoft.Testing.Platform.ServerMode.Client.Sources) |

Not re-checked in this pass: `--cli-schema`, `Directory`/`CopyFileEx`, the winget COM API,
the terminal-logger "don't parse" quote, and the Microsoft.Build 18.12.2 publish date.
