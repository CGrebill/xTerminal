# xTerminal architecture §9: Extensibility

Part of the [xTerminal architecture](README.md) (index).

## 9. Extensibility

### 9.1 Layers (D-030, D-032)

| Layer | Contributes | Isolation | Load / unload | Status |
| --- | --- | --- | --- | --- |
| 1. Declarative packs (JSON + media) | Themes, vocabularies and spelling packs, library packs, keybinding sets, program profiles, completion data for external programs, pulse rules, layouts, settings defaults | None needed; never code | Hot reload | Decided (D-030): first version |
| 2. Out-of-process extensions over `xtp/1` = **the IDE control API** | v1: commands (descriptor JSON) returning core item kinds, progress, prompts, pulses, notifications. Later capabilities: completion, previews, undo tokens, custom items with declarative views (3.11). No live UI. | Separate process; clearest GPL boundary | Started on first use; restarted with backoff | Decided (D-030); staging Accepted (AQ-58, D-067). The control API is in v1; third-party extensions come after v1 (D-087, superseding D-030's "first version" for them) |
| 3. In-process plugins | Everything modules can do: commands, value types, item types, views, panels, status items, settings, providers, undo actions | None; full trust (D-032 warning) | Loaded at startup; non-collectible; restart to update; safe mode disables (10.9) | Decided (D-032); timing Accepted (AQ-34, D-067) |
| 4. C# script commands | Commands and spellings only (no UI, no item, value or undo types of their own; 9.3) | None; full trust | Compiled with the user's installed .NET SDK (D-084); collectible load context, best-effort unload; hot reload on save | Decided (D-030, D-047); timing and mechanism Accepted (AQ-34, AQ-35, D-067); SDK compile Accepted (D-084) |
| MCP | AI tools in and out | Process | n/a | Decided (D-030); after v1 (D-087) |

**Timing.** D-030 says layers 3 and 4 come "later". D-032 makes built-ins use the layer-3 API, and
D-047/D-050 make scripts central. This design therefore:
- builds and uses the **plugin API from day one** (built-ins compile against it; it carries a
  *preview* label);
- keeps third-party loading of layers 3 and 4 in the "later" slot D-030 gives them, with script
  commands as the **first** later item (D-050's AI-written commands depend on them);
- keeps that order: the adopted roadmap opens script commands in M3, with the assistant (AQ-34,
  AQ-70, D-067).

**Outside connections in v1 (D-087).** v1 has declarative packs, C# script commands (D-084),
in-process plugins, the `xtp/1` control API for driving xTerminal from another app (the editor
app, D-085) and `--input` (OP-16). Third-party out-of-process extensions, MCP in (the assistant
using MCP servers' tools) and MCP out (other AIs using xTerminal's commands) come after v1. The
`xtp/1` contract is still versioned and kept stable from v1, so extensions can be added later
without a new protocol.

### 9.2 Modules and plugins

```csharp
public interface IModule
{
    ModuleInfo Info { get; }                                  // id, version, required API version
    void Register(IModuleBuilder b);
}
public interface IModuleBuilder
{
    IModuleBuilder AddCommands(Assembly assembly);            // attribute scan
    IModuleBuilder AddValueType<T>(IValueType<T> type);
    IModuleBuilder AddItemType<T>(string typeId, Action<ItemTypeBuilder<T>> configure);
    IModuleBuilder AddProvider<TProvider>(TProvider provider);     // e.g. IBuildProvider
    IModuleBuilder AddUndoAction<T>() where T : IUndoAction;       // type id for the journal
    IModuleBuilder AddSettingsSection<T>(string name, JsonTypeInfo<T> info);   // with metadata (D-056)
    IModuleBuilder AddAliases(string resourceName);              // spelling packs and vocabulary rows (4.5)
    IModuleBuilder AddProgramProfiles(string resourceName);
    IModuleBuilder AddDocs(string resourceFolder);                // Markdown pages, indexed at load (10.10)
    IModuleUiBuilder? Ui { get; }                             // null when headless: views, panels, status items
}
```

| Rule | Design | Status |
| --- | --- | --- |
| Folder | `data\plugins\<id>\plugin.json`: `{ id, version, apiVersion, targetFramework, entry, displayName, publisher }` plus the assembly and private dependencies | Decided (D-032: plugins folder) |
| Isolation | One `AssemblyLoadContext` per plugin with `AssemblyDependencyResolver`. Shared assemblies (`Extensibility`, `Extensibility.UI`, Avalonia, `Microsoft.Extensions.*.Abstractions`) always resolve from the default context so types unify. | Decided (D-032) |
| Compatibility | Same API major, minor ≤ host; `targetFramework` not newer than the host runtime; otherwise listed as incompatible with the reason. | Decided (D-032: versioned API) |
| Lifecycle | Not collectible (UI objects make unloading unreliable): update or removal takes effect after a restart. Loaded at startup with reflection; startup cost is measured, and lazy loading (with a descriptor cache keyed by assembly hash and host API version) is added only if measurements need it. | Accepted (AQ-35, D-067) |
| Failure | A command exception fails only its block. A plugin that throws during `Register` is disabled with a notification; the app still starts. Faults outside awaited calls are handled by crash recovery (10.9). In-process code must not use fire-and-forget tasks or `async void`; the plugin guide says so. | Decided (D-032: no crash isolation); rest Accepted (AQ-35, D-067) |
| Missing contributors | Anything that references an unavailable command, panel, item type or undo type (a disabled or incompatible plugin, a removed script) is **kept, never deleted**, and shown as a placeholder: a "Panel from plugin X (disabled: needs API 2.x)" tile in layouts, library, spelling and keybinding rows with an "unavailable" badge. Undo refuses with the reason. All of them are listed in `Show diagnostics`; after an update, `Show updates` lists disabled plugins and scripts that need recompiling. | Accepted (AQ-35, D-067) |
| Trust | First load shows the full-trust warning and records consent; provenance Plugin. | Decided (D-032) |
| Licence | In-process plugins are a combined work under GPL-3.0; the plugin guide says so. Out-of-process extensions are the route for other licences once they ship, after v1 (D-087). | Decided (D-032, D-011) |
| Distribution | Drop a folder in, or `Install plugin <zip or folder>` (user-only; `Uninstall plugin` removes it); no gallery; manual updates like the app (D-031). | Accepted (AQ-35, D-067) |

### 9.3 Script commands (D-047)

| Aspect | Design | Status |
| --- | --- | --- |
| Format | Ordinary `.cs` files in `data\commands\` (AI-written in `data\commands\ai\`) with command classes using the same attributes and base types as plugins. No new dialect, no top-level script syntax: one model from a 20-line script to a plugin. | Decided (D-047) |
| Compile | xTerminal compiles each changed file with the user's installed .NET SDK: `dotnet build` of a small generated project, SDK 10 or later (D-081), into an assembly, and caches the result. Roslyn is not shipped, and neither are reference files in `app\ref\` (D-084). References: `Extensibility` and installed plugins' public assemblies; how the generated project finds them is open. Portable PDBs are embedded, with source paths mapped to `data\commands\*.cs`, so exceptions show file and line. Without an SDK, script commands are unavailable and xTerminal says why (D-084). | Accepted (AQ-35, D-067); SDK route Accepted (D-084, superseding the Roslyn route) |
| Banned APIs | For Script and AiScript provenance, xTerminal's compile step makes it an error to call `System.IO` write and delete APIs, `System.Diagnostics.Process`, `Microsoft.Win32.Registry`, `DllImport`/`LibraryImport`, `Assembly.Load*` or reflection `Invoke`. Writes go through `ctx.Effects`, processes through `ctx.Processes`, so previews stay honest (3.5). The check is an analyzer that runs inside the SDK's compiler (D-084). | Accepted (AQ-35, D-067); analyzer Accepted (D-084) |
| Load | One **collectible** `AssemblyLoadContext` per compiled version. Scripts contribute only commands and spellings: `AddItemType`, `AddValueType` and `AddUndoAction` from a Script or AiScript context are rejected with a clear diagnostic, so completed blocks, the journal and the registry hold only core and module types. Unloading is best effort: each compiled script is a few KB, so a new version loads into a fresh context and an old one that can't unload is left; after N reloads a "restart to reclaim memory" hint appears. A script that needs its own types becomes a plugin. | Accepted (AQ-35, D-067) |
| Cache | `data\cache\scripts\<hash>.dll`, keyed by source hash, API version and compiler version. Startup never compiles (D-084). | Accepted (AQ-35, D-067); startup rule Accepted (D-084) |
| Packages | No NuGet references in v1 (would need restore). Scripts needing packages become plugins. | Accepted (AQ-35, D-067) |
| Errors | Compile errors, banned-API errors and missing doc metadata produce a notification and a `Show scripts` block (all script commands, errors first) with clickable `Diagnostic`s. Doc metadata stays mandatory (D-061); `Create command` pre-fills the summary and one example, so it is never an obstacle. | Accepted (AQ-35, D-067) |
| Authoring | `Create command <Name>` creates the file (one word; on an existing word the scaffold asks for a required kind word) and opens it in the Editor, with compile diagnostics. For IntelliSense in an external IDE it also writes a `commands.csproj` that references `XTerminal.Extensibility` (once the package is published, the package at the running app's API version, rewritten after an update). How it references the API before then is open, since `app\ref\` is not shipped (D-084). xTerminal compiles the sources with the same installed SDK (D-084); a script folder can become a plugin unchanged. | Accepted (AQ-35, D-067); `app\ref\` dropped (D-084) |
| Calling commands | `ctx.Commands.RunAsync(bound)` by typed class or id; root invoker inherited (section 3.8). A text line in a script (`ctx.Run("Delete bin")`) is parsed with **default words only**, which are a stable contract (C4, C8). | Accepted (AQ-06, D-067); text lines Accepted (D-075, C8) |
| C# REPL (D-009, lower priority) | Not a script command (stateful submissions). It has no built-in Roslyn route any more, since Roslyn is not shipped; its approach is decided when it is planned (D-084). | Accepted (AQ-52, D-067); route open (D-084) |

```csharp
// data\commands\CleanOutputs.cs: `Clean outputs src` (Clean is a built-in word, so a kind word is required)
[Command("Clean", Kind = "outputs", Id = "scripts.clean-outputs", Safety = Safety.Modifies,
         Summary = "Moves bin and obj folders under a folder to the Recycle Bin.")]
public sealed class CleanOutputs : Command<FileEntry>
{
    [Argument(0)] public FolderPath Folder { get; init; } = FolderPath.Here;

    protected override async IAsyncEnumerable<FileEntry> RunItemsAsync(
        CommandContext ctx, [EnumeratorCancellation] CancellationToken ct)
    {
        await foreach (var dir in ctx.Files.FindFoldersAsync(Folder, ["bin", "obj"], ct))
        {
            await ctx.Effects.DeleteAsync(dir, DeleteMode.RecycleBin, ct);   // preview + undo for free
            yield return dir;
        }
    }
}
```

### 9.4 Out-of-process extensions and the IDE control API (D-007, D-030)

**One protocol, two roles** (D-030). `xtp/1` is JSON-RPC 2.0; "extension" and "control client" are
capability sets declared in `initialize`, so the IDE door and the extension system can't drift
apart. Everything else in this section (framing, transports, method set, library, version
window, permissions) is Accepted (AQ-58, D-067).

**Timing (D-087).** The control-client role ships in v1: the editor app (D-085) and other
programs drive xTerminal through it. The extension role (third-party out-of-process extensions)
and the MCP bridge come after v1. "v1" in the method table below is the first `xtp/1`
capability set, not xTerminal v1.

- **Wire shape:** LSP-style framing, over stdio for extensions xTerminal starts and a named pipe for
  clients that connect (an IDE or the editor app; after v1, the MCP bridge). Library: StreamJsonRpc (MIT) with the
  System.Text.Json formatter and source-generated contexts. Messages are **domain DTOs**
  (descriptors, BoundCommand data, items), never mirrors of internal objects.
- **Staged by capability flags.** Each method is a versioned contract kept forever (9.5), so v1 is
  small; later capabilities are added without breaking v1 peers.

| Method / notification | Direction | Purpose | In |
| --- | --- | --- | --- |
| `initialize` / `initialized` / `shutdown` | both | Protocol version, capabilities, identity, token | v1 |
| `registry/registerCommands` | peer → host | Contribute descriptors (parameters typed text, number, bool, choice) | v1 |
| `command/execute { invocationId, commandId, args, here }` | host → extension | Run a contributed command | v1 |
| `result/items`, `result/progress`, `result/message` | extension → host | Stream results (core item kinds), keyed by invocation id | v1 |
| `user/confirm`, `user/ask` | extension → host | Inline prompts in the block | v1 |
| `session/list`, `session/run { console, text or commandId+args }`, `session/cancel` | client → host | Control API: run commands in a named Console; `text` uses default words only, `commandId+args` is the id form (4.10) | v1 |
| `block/get`, `block/items` (paged), `block/subscribe` → `block/event` | client ↔ host | Structured results and the same block events the UI consumes | v1 |
| `events/subscribe` | client → host | The status stream (M7), attention events included | v1 |
| `registry/query` | peer → host | Discovery, including commands hidden on this platform and why | v1 |
| `pulse/raise`, `notify` | peer → host | Edge pulse and notifications (D-017) | v1 |
| `$/cancelRequest` | both | Cancellation | v1 |
| `command/preview`, `command/undo { token }`, `completion/provide`, `valueType/validate` | host → extension | Preview, undo, completion, validation | later |
| `registry/registerItemTypes`, `…/registerViews`, `…/registerAliases` | peer → host | Custom item types, declarative views, spelling packs and vocabulary rows for the peer's own ids (4.5) | later |
| `parse/explain`, `completion/get`, `session/create` | peer → host | Language services for an IDE; opening Consoles | later |

**Permissions** (D-030 requires a model from day one). Permissions govern what a peer can do
*through xTerminal*; an extension process already has the user's OS rights, and the docs say so.
v1 has three levels:

| Level | Grants | Extension default | Control client default |
| --- | --- | --- | --- |
| `read` | Read blocks, items, history and events (may include sensitive output) | Ask on first use | Ask on first connect |
| `run` | Request any command; everything except trusted ReadOnly goes through approval like the AI (3.8) | Ask | Ask |
| `contribute` | Register commands; prompts and notifications for its own commands | Granted at install (manifest) | Denied |

- Grants live in the policy store (`peerGrants`, 8.4) and are shown in `Show plugins` and
  `Show connections`. Destructive and elevated commands always ask, whatever the grants.
- **Transport:** the control pipe exists only while the control API is enabled (off by default,
  AQ-33); current-user ACL; pipe name and a random token in `data\run\control.json`, which
  `initialize` must present. Second-instance forwarding uses the separate, always-on instance
  channel (5.1), never the control pipe.
- **Extension manifest** (after v1, D-087; `data\extensions\<id>\extension.json`): id, version, `protocol: "xtp/1"`,
  launch command, declared commands (so palette and completion know them before the process
  starts), requested permissions. A crashed extension's running blocks fail with a clear error.

### 9.5 Versioning and compatibility

| Contract | Scheme | Promise | Enforcement | Status |
| --- | --- | --- | --- | --- |
| `XTerminal.Extensibility` (+ `.UI`) | SemVer on its own line ("API 1.4"); *preview* until third-party loading ships | Minors only add; a major may break after one major of `[Obsolete]`; `[Experimental("XT0xxx")]` for unstable APIs | From the slice that enables third-party loading: PublicApiAnalyzers, SDK package validation against the last shipped API, a compat test loading a plugin built against the oldest supported minor | Decided (D-032: versioned API); details Accepted (AQ-34, D-067) |
| `xtp` protocol | Integer major in `initialize` + capability flags | Additive within a major; unknown fields and notifications ignored; host supports current and previous major | JSON Schema; one contract suite against the in-process adapter and a real out-of-process peer (a sample extension once extensions ship after v1, D-087) | Decided (D-030: versioning and capability negotiation); support window Accepted (AQ-58, D-067) |
| Command ids, item type ids, value type names; shipped default words | Stable strings | Never reused; command ids never change after the first release (one tidy-up before it, C1); a changed default word stays accepted as a fallback (C4) | Registry tests | Accepted (AQ-03, D-067); amended, Accepted (D-075, C1, C4) |
| Packs, settings, `programs.json`, vocabularies, layouts | `$schema` + version | Additive; breaking changes migrated on load | Schema and migration tests with old fixtures | Decided (D-019, D-030) |
| Saved data (history, restore state, journal, library, policy, conversations) | Format version per file | Migrated forward after a backup; never silently dropped; a build that finds a newer version opens that store read-only and says so (10.2) | Fixture tests, including torn and corrupt files | Accepted (AQ-43, D-067) |
| Helper IPC, MSBuild logger | Versioned with the app | Shipped together; logger tolerates older SDKs | Integration tests | Accepted (AQ-24, D-067) |
| .NET runtime | Pinned per release (D-029); move to .NET 12 LTS soon after it ships | Plugins built for net11.0 keep loading on a newer host | Manifest TFM check | Accepted (AQ-34, D-067) |

Rules for API authors: prefer abstract base classes and records with `init` over interfaces that
plugins implement; add interface members only as default members; never change an enum value's
meaning; expose no third-party types beyond section 2.3 rule 5.

### 9.6 Naming guidelines (D-045, D-049, D-070, D-072)

Commands are one word, normally a verb, followed by arguments (D-070); the words are default
labels in the Vocabulary (D-072, 4.5). Words stay plain English, with no abbreviations or jargon
(D-045). Status: Decided (D-070, D-072: principles); the word list below answers AQ-48's "approve
a short verb list" and is **Accepted (AQ-48, D-073)**, with the five word choices AQ-96 to AQ-100
accepted as recommended (D-073). The readings, kinds and analyzer rules stay Accepted (D-075).

**Approved command words.** There are 58 (Accepted, D-073). **Word spellings** are runnable one-word synonyms in the
built-in "synonyms" pack: each has exactly one target, none equals a command word, and none
equals a common program name. **Search-only** words find the command in the palette and index
but never run. Shell and tool habits (`ls`, `tree`, `cat`, `rm`, `cd`, `mkdir`, `grep`, `where`
...) are teaching-pack rows (4.5), not word spellings.

| Word | Meaning | Readings / kinds | Word spellings → this word | Search-only |
| --- | --- | --- | --- | --- |
| `List` | List a folder's contents (read-only) | Folder (Here by default); `Tree`, `IncludeHidden` | Dir | |
| `View` | Show a file's content, or a block in another form | File; BlockRef (`As Json`, `As Table`) | Read | Print |
| `Show` | Bring up a panel or a view of app, repository or machine state (read-only) | 29 kinds (below) | Display, Get | |
| `Status` | Repository state: branch and changed files | none | | |
| `Find` | Search by name (bare word, pattern) or content (quoted) | Path, Text; `program`, `package` | Search, Locate | Query |
| `Open` | Open in the default app; open a new window | Path; `window` | Launch, Start | |
| `Edit` | Open a file in the Editor; put a pending command's text in the input | File; BlockRef | | |
| `Approve` / `Deny` | Answer an approval card (user-only) | BlockRef | Allow, Accept / Reject | |
| `Navigate` | Change Here (D-053) | Folder; `Up`, `Back`, `Home` | | Go |
| `Create` | Make something that didn't exist | 7 kinds | New | Make, Init |
| `Copy` / `Move` / `Rename` | As in a file manager; `Copy #n` copies a block | Path(s) + destination; `Rename` kinds | Duplicate / none / Ren | Clone |
| `Delete` | Destroy a thing (Recycle Bin for files) | Path; `branch`, `alias`, `history` | Erase, Del | Remove (hint) |
| `Add` / `Remove` / `Update` | Put a package into a project, take it out, move it to a newer version (providers) | Package | none / none / Upgrade | Insert, Detach |
| `Install` / `Uninstall` | Add or remove something xTerminal uses (plugins, the assistant's model) | `plugin`, `assistant` | Setup / none | |
| `Stage` / `Unstage` | Mark changes for the next commit, or take them out | Path, Location | | |
| `Commit` | Record staged changes | Message | Checkin | |
| `Discard` | Throw away uncommitted changes to files | Path, `All` | | Reset, Revert |
| `Switch` | Make another variant current | Branch; `layout`, `mode`, `effects` | Checkout | Toggle |
| `Push` / `Pull` / `Fetch` | Exchange commits with a remote | none | | Upload, Download, Sync |
| `Stash` / `Unstash` | Put uncommitted changes aside, or bring them back | none / stash number | Shelve / none | |
| `Continue` / `Cancel` | Finish or cancel a merge, rebase or cherry-pick in progress (AQ-96) | none | none / Abort | |
| `Compare` | Show differences | none, Path(s), BlockRefs | | Diff, Fc |
| `Build` / `Clean` / `Publish` / `Restore` / `Test` | Project tasks (providers, D-049) | Project (Here by default); `Test`: `Matching`, `Failed`, `Changed` | Compile (→ `Build`) | Make |
| `Run` | Run a project, a program, or a block again (AQ-99) | none/Project, program word or executable path, BlockRef; `program`, `project` | Execute, Exec, Rerun, Restart, Retry, Repeat | |
| `Watch` | Run again on change; keep a block live (AQ-100) | none/Project, CommandLine, BlockRef | | |
| `Stop` | Stop running blocks; stop an outside process | BlockRef, `All`; `process` | Kill | |
| `Undo` | Reverse a journaled operation | none, BlockRef; `checkpoint` | Revert, Rollback | |
| `Clear` | Hide a Console's blocks (view only) | Console | Cls | |
| `Close` / `Focus` / `Gather` | Console and window control | Console name; `panels` | Exit, Quit / none / none | |
| `Set` / `Refresh` | Change a setting or environment variable / re-read the environment | Setting key, Assignment; `environment` | Configure, Config / Reload | Reset |
| `Import` / `Export` | Data in and out | kinds | Load / Dump | |
| `Save` | Keep blocks in My Library, or write them to a file (`To`) | BlockRef, range | Bookmark, Keep | |
| `Filter` | Filter and sort a block's items (OP-01) | `Last`, BlockRef | | Sort |
| `Share` | Share a block with the assistant (user-only) | BlockRef | | |
| `Collapse` / `Expand` | Fold a block to its header, or unfold it | BlockRef | Fold / Unfold | |
| `Help` | Help pages; with no argument, the welcome page and hints | CommandRef | Man | |
| `Explain` | Named, user-started AI action (D-062) | BlockRef, items, Path; `package` | | Why |
| `Trust` | Trust a plugin, script command or repository (user-only) | `plugin`, `command`, `repository` | | |

**Changes from the earlier verb list:**
- **Added:** `List`, `View`, `Status`, `Commit`, `Fetch`, `Unstash`, `Continue`, `Cancel`, `Test`,
  `Clear`, `Close`, `Focus`, `Gather`, `Refresh`, `Filter`, `Approve`, `Deny`, `Share`,
  `Collapse`, `Expand`.
- **Changed meaning:** `Save` now means keep a block, in My Library or a file, and no longer means
  commit; `Commit`, `View` and `List` move from "synonyms to avoid" to the list (C5); `Update`
  moves from machine-level software to packages, `Install` and `Uninstall` now cover what
  xTerminal itself uses, and updating xTerminal is `Show updates` (D-031); `Edit` no longer means
  "edit a value" (that's `Set`).
- **Removed:** `Use` and `Toggle`; `Reset` (no command uses it, and resetting a setting stays in
  the Settings UI, D-048); `Start`, now a spelling of `Open`; `Restart` and `Rerun`, now spellings
  of `Run`; `Check`, replaced by `Show updates`; `Abort`, now a spelling of `Cancel`.

**Command words with several readings.** Plain readings are told apart by shape (4.2).

| Word | Plain readings (by shape) | Kind words |
| --- | --- | --- |
| `Show` | none | `activity`, `aliases`, `assistant`, `branches`, `chat`, `cleared`, `commands`, `commits`, `connections`, `diagnostics`, `environment`, `files`, `history`, `library`, `notifications`, `packages`, `permissions`, `plugins`, `problems`, `project`, `repository`, `scripts`, `settings`, `shortcuts`, `stashes`, `system`, `tests`, `updates`, `usage` (29; 13 of them open a panel or a panel tab) |
| `Create` | none | `alias`, `branch`, `checkpoint`, `command`, `console`, `folder`, `project` |
| `Delete` | Path or Items → files and folders | `branch`, `alias`, `history` |
| `Rename` | Path + Word → file or folder | `branch`, `console`, `command` |
| `Open` | Path → default app | `window` |
| `Find` | Path (bare word, pattern) → names; quoted Text → contents | `program`, `package` |
| `Copy` | Path(s) + destination → files and folders; BlockRef → clipboard | none |
| `View` | Path → file content; BlockRef → the block in another form | none |
| `Edit` | Path → Editor; BlockRef → the pending command's text into the input | none |
| `Compare` | none → working changes; one Path → against the last commit; two Paths → files; two BlockRefs → runs (the general compare engine, Later: D-088) | none |
| `Run` | none or project Path → project; Word or executable path → program (**the one recorded tie**); BlockRef → replay | optional `program`, `project` |
| `Watch` | none or project Path → watch; CommandLine (command-word head) → OP-08; BlockRef → live panel | none |
| `Set` | Word + value → setting; Assignment → environment | none |
| `Switch` | Word → branch | `layout`, `mode`, `effects` |
| `Import` / `Export` | none | `environment`, `settings`, `vocabulary` / `settings`, `diagnostics`, `vocabulary` |
| `Save` | BlockRef or range → My Library; `To <file>` → file | none |
| `Undo` | none / BlockRef | `checkpoint` |
| `Explain` | one subject: BlockRef, Items or Path | `package` |
| `Stop` | BlockRef, `All` | `process` |
| `Trust` / `Install` / `Uninstall` | none | `plugin`, `command`, `repository` / `plugin`, `assistant` / `plugin`, `assistant` |
| `Stage` / `Unstage` | Path or Location | none |
| `Add` / `Remove` / `Update` | Word → package (providers) | none |
| `Refresh`, `Gather` | none | `environment`; `panels` |

A scripted check over every reading (58 command words) found no duplicate (word, kind) pair and
exactly one overlap of plain readings, the recorded `Run` tie (Path vs Word); `Find` and `Watch`
are disjoint by the token rules of 4.2. Clash check against common folder names (`tests`,
`scripts`, `packages`, `docs`, `logs`, `data`, `src`, `tools`, `build`, `publish`, `history`,
`console`): `Show` has no plain reading, so its kinds never collide; the kinds on words with a
Path reading are rare folder names (`history` and `console` are the likeliest, and a collision
opens the chooser); `build`, `publish` and `test` are command words that resolve to the command,
with `Navigate <folder>` as the runner-up (C10).

**Multi-word exceptions: none.** `Check For Updates` and `Show What's New` became `Show updates`,
`Use Developer Environment` became `Import environment VisualStudio`, `Open Separate Window`
became `Open window`, `Set Up Assistant` became `Install assistant`, and `Run Tests For Changes`
became `Test Changed`. **Recorded non-verb command word: `Status`**, the target of D-070's own
example.

| Element | Rule | Analyzer |
| --- | --- | --- |
| Command word | One word, PascalCase, on the approved list above. Plugins and scripts can add words, with a warning. No multi-word names except recorded exceptions (none today). Error for built-ins, warning for plugins. | XT0101 |
| Kind word | One lowercase plain-English word: no abbreviation, no program or tool name. Declared only when needed (4.1). Defaults to the item noun. Unique within the command word. Not a role, special word, option or keyword of that word. | XT0102 |
| Dispatch | Distinct signatures. Ties only where recorded (`Run`), each side forcible. No duplicate (word, kind). Static `ConvertsFrom` checked per item type. No plugin plain readings on built-in words, and no plugin kinds on the unchecked-bare-word words (4.1). Out-of-process v1 commands on a shared word need a kind. Replaces `DefaultForVerb` (C6). | XT0103 |
| Options | Whole PascalCase words; positive booleans (`IncludeHidden`, not `NoHidden`); no single letters; not a role word, a kind word of the command word or a special word (`Last`) | XT0104 |
| Safety | Every command declares `Safety`; modifying commands need a preview path | XT0105 |
| Summary | Every command, parameter and item type has one (help, completion, AI, Docs) | XT0106 |
| Examples | Every command has at least one `[Example]` in default words, declaring its expected id; every example parses and binds against a fixture Here (D-061, 4.10) | XT0107 |
| Vocabulary | The validation of 4.5, at registry validation and when saving or importing the Vocabulary | XT0108 |
| User-only | Commands that approve, trust, install plugins or change the vocabulary declare `UserOnly` (3.4) | XT0109 |
| Item types | Serializable shape and a stable id | XT0201 |

The rules are checked by the registry validation test (10.7) for built-ins, and at load for
scripts and AI-written commands. They ship as Roslyn analyzers for plugin authors in the slice
that enables third-party loading (errors for built-ins, warnings for plugins).
