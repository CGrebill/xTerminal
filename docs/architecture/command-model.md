# xTerminal architecture §3: The command model

Part of the [xTerminal architecture](README.md) (index).

## 3. The command model

### 3.1 One model, several front-ends

The canonical model is **data**: serializable descriptors and serializable items. C# attributes are
the convenient way to produce it; JSON from an out-of-process extension is the other.

```mermaid
flowchart LR
    A["C# class + attributes<br/>(built-ins, plugins, scripts, wrappers)"] -->|"descriptor reader at load"| D["CommandDescriptor<br/>(serializable)"]
    B["Out-of-process extension<br/>registry/registerCommands (JSON)"] --> D
    C["Packs: spellings, vocabularies,<br/>library templates, keybindings"] -->|"map to existing ids"| D
    D --> R["Registry (M1, D-016)"]
    R --> P["Parser, completion, highlighting"]
    R --> H["Palette, menus, keybindings, Help, Docs (D-061)"]
    R --> X["Runner, safety, preview, undo"]
    R --> AIx["AI shortlist and tool schemas"]
    R --> RPC["RPC registry/query, MCP"]
```

| Choice | Design | Status |
| --- | --- | --- |
| Definition | A sealed class per command. Typed properties are parameters; attributes carry the metadata. | Accepted (AQ-03, D-067) |
| Descriptor production | Reflection at load in v1, measured from the first slice. A descriptor cache or a source generator is added only if startup measurements need it; either emits the same descriptors, so nothing downstream changes. | Accepted (AQ-03, D-067) |
| Everything downstream | Sees only descriptors, never reflection | Accepted (AQ-03, D-067) |
| Stable ids | `<module>.<word>[-<kind>]`: `files.copy`, `git.delete-branch`. Required, never derived from words, and never changed after the first release; ids get a one-time tidy-up to this shape before it (C1). The stable contract is ids, parameter names (C# property names), kind, option and role ids, each value type's invariant `Format`, **and shipped default words**: a changed default keeps its old word as a permanent accepted fallback (C4). Saved things store ids (4.10), so history, keybindings and library entries survive any rename. Words the user chooses are not part of the contract (D-072). | Accepted (AQ-03, D-067); id shape and contract amended, Accepted (D-075, C1, C4) |
| Task-centric dispatch (D-049) | A task command (`Build`, `Test`, `Add`) is defined once and delegates to **providers** chosen by what is in Here (`IBuildProvider.CanHandle`). The .NET module provides the dotnet provider; others can follow without a new name. The package commands (`Add`, `Remove`, `Update`, `Find package`, `Show packages`) use providers too, so an npm plugin adds a provider, not a kind word. If more than one provider applies, the user picks; never a silent choice. Provider dispatch is separate from command-word dispatch (4.2). | Decided (D-049); mechanism Accepted (AQ-03, D-067); package providers Accepted (D-075) |

### 3.2 Defining a command

Status: Accepted (AQ-03, D-067); names follow D-045, D-049 and D-070; the `[Command]` shape
(word, `Kind`, `Id`) Accepted (D-075).

```csharp
[Command("Copy", Id = "files.copy", Summary = "Copies files and folders.",
         Safety = Safety.Modifies, Reversible = Reversible.WhenJournaled, Category = "Files")]
[Produces(typeof(FileEntry))]
public sealed class Copy : ICommand
{
    [Argument(0, Summary = "Files and folders to copy")]     public required IReadOnlyList<FileOrFolder> Targets { get; init; }
    [Argument(1), Role(Role.Goal, Summary = "Where to put the copy")]   // required: a second value, To or ToHere
                                                              public required FolderPath Destination { get; init; }
    [Option(Summary = "Replace files that already exist")]    public bool Overwrite { get; init; }

    public async ValueTask RunAsync(CommandContext ctx, CancellationToken ct)
    {
        await foreach (var file in ctx.Files.EnumerateAsync(Targets, ct))
        {
            FileEntry copy = await ctx.Effects.CopyFileAsync(file, Destination, Overwrite, ct); // previewed + journaled
            ctx.Progress.Advance(file.Length);
            ctx.Out.Write(copy);
        }
    }
}
```

Several commands can share a command word. A **kind word** keeps them apart when shapes can't
(4.1, 4.2):

```csharp
[Command("Delete", Id = "files.delete", Summary = "Moves files and folders to the Recycle Bin.",
         Safety = Safety.Modifies, Reversible = Reversible.WhenJournaled)]          // plain reading
public sealed class Delete : ICommand
{
    [Argument(0)] public required IReadOnlyList<FileOrFolder> Targets { get; init; }
    [Option] public bool Permanently { get; init; }                                 // raises to Destructive
}

[Command("Delete", Kind = "branch", Id = "git.delete-branch", Summary = "Deletes a git branch.",
         Safety = Safety.Modifies, Reversible = Reversible.WhenJournaled)]          // kind word required
public sealed class DeleteBranch : ICommand
{
    [Argument(0)] public required Branch Name { get; init; }
    [Option] public bool Force { get; init; }       // classifier: Force → Destructive (unmerged commits)
}

[Command("Approve", Id = "safety.approve", UserOnly = true)]    // AiVisible = false; refused from RPC/MCP
public sealed class Approve : ICommand { [Argument(0)] public BlockRef Pending { get; init; } }
```

Core contracts (sketch):

```csharp
public interface ICommand { ValueTask RunAsync(CommandContext ctx, CancellationToken ct); }

public abstract class Command<TItem> : ICommand where TItem : notnull   // yield-style adapter
{
    protected abstract IAsyncEnumerable<TItem> RunItemsAsync(CommandContext ctx, CancellationToken ct);
}

public sealed class CommandContext          // the only door to services; every member is fakeable
{
    public ISessionSnapshot Session { get; }   // Here, environment overlay, session id: frozen at bind
    public InvocationInfo Invocation { get; }  // invoker, provenance, block id, mode (Run | Preview)
    public IResultWriter Out { get; }
    public IProgressReporter Progress { get; }
    public IUserInteraction User { get; }      // Confirm, Ask (text/secret), Choose, EditText (M8)
    public IEffects Effects { get; }           // every side effect goes here (M5)
    public IFileQueries Files { get; }         // read-only file system queries
    public IProcessRunner Processes { get; }   // queries; changing runs go through Effects
    public ICommandInvoker Commands { get; }   // run other commands; invoker is inherited
    public ISessionMutator? SessionState { get; } // only for commands with Traits.SessionState
    public IServiceLookup Services { get; }    // module services and provider sets
    public IAssistant? Ai { get; }             // null when AI is off
    public ISettingsSection Settings { get; }  // this module's section
    public ILogger Log { get; }
}

public interface IResultWriter                 // thread-safe; callable from callbacks and workers
{
    void Write<T>(T item) where T : notnull;
    void WriteMany<T>(IEnumerable<T> items) where T : notnull;
    void Message(Severity severity, string text);
    void Summary(string text);                 // one line: header, notifications, AI context
}
```

### 3.3 Parameters and binding

| Aspect | Design | Status |
| --- | --- | --- |
| Kinds | `[Argument(position)]` positional; `[Role(Role.Goal)]` role-marked (role words in section 4.1); `[Option]` option word (bool = flag, other types = word followed by value). Names are whole PascalCase words (D-045). | Accepted (AQ-07, D-067) |
| Subject | The parameter that actions, `Last` and `Selection` bind to: argument 0 unless `[Subject]` marks another. | Accepted (AQ-03, D-067) |
| Required and defaults | C# `required`. Defaults may be special values (`FolderPath.Here`). A missing required argument is never guessed silently (section 4.4). | Accepted (AQ-08, D-067) |
| Collections | `IReadOnlyList<FilePath>` accepts several values, `Last` or `Selection`. | Accepted (AQ-11, D-067) |
| Built-in value types | `Text`, `Secret`, `Number`, `Size` (`10 MB`), `Duration` (`2 days`), `Date`, `Bool`, `Choice<TEnum>`, `FilePath`, `FolderPath`, `FileOrFolder`, `PathPattern`, `Url`, `CommandRef`. Modules add `Branch`, `Commit`, `Remote`, `Stash`, `ProjectPath`, `PackageId`, `PackageVersion`, `TargetFramework`, `TestFilter`. | Accepted (AQ-03, D-067) |
| Validation | Synchronous `Parse` while typing; async checks (path exists, branch exists) run during the strip update and again before running. `[MustExist]`, `[MustNotExist]`, range attributes, and `IValidatableCommand` for cross-parameter rules. | Accepted (AQ-03, D-067) |
| Sensitive values | The `Secret` value type, or `[Sensitive]` on any parameter: redacted in history, logs, session restore and AI context (section 10.4). | Accepted (AQ-50, D-067) |
| Culture | Canonical text, `Format` and `Parse` are **culture-invariant** (`1.5 MB`, ISO dates), because id forms store values as `Format` text (4.10) and docs, scripts and RPC lines in default words must parse on any machine. The strip and views show the user's culture (`1,5 MB` on de-DE); JSON, RPC and AI context use invariant forms. | Accepted (AQ-64, D-067) |
| Expansion in path values | `FilePath`, `FolderPath` and `PathPattern` expand `%VAR%` and a leading `~` while binding, always showing the expanded value in the strip (AQ-61, D-067). These are input spellings the binder translates (`~\src → Home\src`), and stored forms keep the translated form, not the literal `%VAR%` (D-065: translation, not a second syntax). | Accepted (AQ-61, D-067) |
| M0 API names | `Severity` lives in Extensibility (used by `IResultWriter`); `OptionAttribute.Safety` (an option that raises safety), `KeywordAttribute`, `RawTailAttribute`, `Role.Format` and `ProgramRef` stand. `IValueType` gets the `BindContext` shown below in M1, and Core's type-based existence checks move behind value types then. | Accepted (D-078) |
| Command defaults (D-056) | A module declares its defaults as an ordinary settings section (`AddSettingsSection`, 9.2), and a parameter default may name a setting (`Configuration` defaults to `dotnet.defaultConfiguration`). Binding step 4 (4.2) reads it, and the strip shows the value as "from settings". A generic per-parameter override waits until a need appears (D-048). | Decided (D-056: command defaults are settings); mechanism Accepted (AQ-43, D-067) |

```csharp
public interface IValueType<T>
{
    string Name { get; }                                          // "Folder": help, placeholders, errors
    BindResult<T> Parse(ValueToken token, BindContext ctx);       // quoting, special words, diagnostics with spans
    ValueTask<IReadOnlyList<CompletionItem>> CompleteAsync(CompletionRequest req, CancellationToken ct);
    bool TryConvertFrom(ItemRef item, out T value);               // FileEntry -> FolderPath, Diagnostic -> FilePath
    string Format(T value);                                       // canonical text; must round-trip through Parse
    JsonSchemaNode Schema { get; }                                // flat: no $ref, no anyOf (section 8.3)
}
```

`Format` matters because actions, the AI and every stored id form **render command lines**
(4.10). Every value round-trips to text, so every invocation can be shown and edited as text in
the user's words.

### 3.4 Command metadata: safety, platforms, docs

| Field | Values | Effect | Status |
| --- | --- | --- | --- |
| `Safety` | `ReadOnly`, `Modifies`, `Destructive` | Drives AI approval (D-012, D-038) and user confirmation (section 3.8). `Destructive` = irreversible loss or external effect (permanent delete, force push, discard uncommitted changes). | Decided (D-012, D-044); values Accepted (AQ-03, D-067) |
| `Traits` | `ExternalProcess`, `Network`, `Elevated`, `LongRunning`, `SessionState` | `Elevated` always needs approval for the AI (D-052). `SessionState` commands run on the session's serial queue (section 5.3). | Decided (D-052) for Elevated; rest Accepted (AQ-15, D-067) |
| Safety classifier | `ISafetyClassifier.Classify(bound) → Safety` | Refines safety from arguments (`Push Force` is Destructive; a delete whose target has no Recycle Bin is Destructive, 3.6). It may only **raise** the static level. For `Run <program>`, the program profile's patterns act as the classifier (section 7.4). | Accepted (AQ-06, D-067) |
| Provenance | Core, BuiltIn, Plugin, Script, AiScript, Extension | Set by the loader, never by the command. A floor in the AI policy (section 8.4). | Accepted (AQ-32, D-067) |
| `Reversible` | `Always`, `WhenJournaled`, `Never` | Whether the block offers Undo (section 3.6) | Decided (D-050) |
| `[Produces(typeof(T))]` | item types | Action discovery, view pre-selection before the first item, AI descriptions, help | Decided (D-050) |
| `Platforms` | `[SupportedOn(...)]`; default = the module's platforms (default: all) | The registry filters at registration against `IPlatformCapabilities`, so palette, completion, Command Index, Docs, the AI shortlist and RPC `registry/query` all agree. Commands with `Traits.ExternalProcess` or `Traits.Elevated` are automatically limited to platforms that have `IProcessLauncher` or `IElevation`. RPC `registry/query` lists hidden commands with the reason. | Decided (D-060: commands declare platforms); field Accepted (AQ-03, D-067) |
| `Summary`, parameter summaries, `Remarks`, `[Example(text, description)]` | strings | Help, Docs panel, F1, Command Index, completion, `get_help` and `search_docs`. Examples are written in default words and declare their expected id; every example must parse and bind (registry validation, 10.7; XT0107). Mandatory for every command, AI-written ones included. | Decided (D-061: doc metadata mandatory); fields Accepted (AQ-03, D-067) |
| `EnabledWhen`, `Category`, `Keybinding` | predicate, strings | Palette, menu and keybinding enablement and grouping | Decided (D-016) |
| `Word`, `Kind`, `KindOptional` | strings, bool | The default command word (one word, XT0101) and the kind word, if any (a kind's id is its default word). `KindOptional` only where the kind forces one side of a recorded tie (`Run program`, `Run project`). They replace the verb and noun, and `DefaultForVerb` is removed (C6). | Decided (D-070); fields Accepted (D-075) |
| `Id` | `<module>.<word>[-<kind>]` | Required; never derived from words (3.1) | Accepted (AQ-03, D-067); shape Accepted (D-075, C1) |
| `AiVisible` | default true | Hides UI toggles from the AI | Accepted (AQ-30, D-067) |
| `UserOnly` | default false | Implies `AiVisible = false`. Refused from the AI, RPC and MCP; allowed from keybindings, the palette and actions. Declared by `Approve`, `Deny`, `Rename command`, `Create alias`, `Delete alias`, `Import vocabulary`, `Trust`, `Install plugin`, `Uninstall plugin` and `Share`; excluded from AI shortlists and grammars (XT0109). OP-12's `ui.approve` stays a separate, restricted capability. **Settings keys carry the same flag** (D-074, 10.1): `Set` itself is not user-only, but a key marked `UserOnly` (safety and trust settings) is refused when `Set` binds it for the AI, RPC or MCP, and is left out of the AI's grammar. Unlike a user-only command, a user-only setting stays readable: the AI can find it, read it and explain it. | Accepted (D-075); settings keys Decided (D-074), details Accepted (D-075) |
| `Typable` | default true | `false` hides a command from the parser, completion and palette while keeping it in the registry for policy, history and Activity (used for MCP tools, 8.7) | Accepted (AQ-33, D-067) |
| `Presentation` | `Block` (default), `Silent` | UI-only commands (`Create console`, `Show repository`, `Switch layout`, `Collapse #12`) don't create blocks | Accepted (AQ-17, D-067) |

### 3.5 Preview: the effects service (D-050)

`Preview` is a reserved option word on every command whose effective safety is not `ReadOnly`
(`Delete Last Preview`). Every such command has a preview at one of three fidelity levels;
there is no "no preview" case. Status: Decided (D-050: preview exists); mechanism Accepted (AQ-05, D-067).

| Level | Source | Example | Used by |
| --- | --- | --- | --- |
| **Exact** | The runner runs the command with `Mode = Preview`. `ctx.Effects` records planned effects instead of performing them and returns planned results (a `FileEntry` for the copy that would exist). | "Copy 214 files (38 MB) to C:\work\src; 3 would be overwritten" | Commands that do their writes through `ctx.Effects` (files, settings, snapshots) |
| **Described** | The command implements `IPreviewable.DescribeAsync` and returns `PlannedChange` items, often from a tool's dry-run mode. | "Would stage 4 files" (from `git add --dry-run`) | Wrappers with a dry-run; extensions via `command/preview` |
| **Invocation** | Generated by the host from the descriptor and the process plan: program, argument array, working folder, names of injected variables, files the command declares it may touch. | "Would run `git commit -F <message file>` in C:\src\app" | Commands that run a changing external process with no dry-run; `Run <program>` |

```csharp
public interface IEffects
{
    ValueTask<FileEntry> CopyFileAsync(FileEntry source, FolderPath target, bool overwrite, CancellationToken ct);
    ValueTask<FileEntry> MoveAsync(FileOrFolder source, FolderPath target, CancellationToken ct);
    ValueTask DeleteAsync(FileOrFolder target, DeleteMode mode, CancellationToken ct); // RecycleBin | Permanent
    ValueTask WriteFileAsync(FilePath path, ReadOnlyMemory<byte> content, CancellationToken ct);
    ValueTask SnapshotFileAsync(FilePath path, CancellationToken ct);           // before a tool edits it
    ValueTask<ProcessExit> RunChangingAsync(ProcessSpec spec, IProcessObserver? o, CancellationToken ct);
    ValueTask RecordUndo(IUndoAction action);                                   // custom undo (git, packages)
    IElevatedOperations Elevated { get; }                                       // only if Traits.Elevated
}
```

**Read-only work runs in preview too.** Queries (`ctx.Files`, `ctx.Processes.QueryAsync`) run
normally in Preview mode, so a preview is computed from real state. Only effects are simulated.
This gives one limit, stated as an authoring rule in the plugin guide: **an Exact preview is valid
only when the command's queries don't depend on its own earlier effects** (creating a folder and
then listing it; checking "would overwrite" against files it copied a moment ago). A command that
breaks the rule implements `IPreviewable` and previews at the Described level. Analyzers can't
check this; review and tests do.

**The approved preview is a contract, checked once.** When a preview was shown for approval (AI,
RPC, or a user confirmation), the runner recomputes it just before the approved run and compares
a canonical **digest** of the planned effects: sorted targets, kinds and sizes, with no ordering,
temporary names or timestamps. If the digest differs, the block shows the new plan and asks again;
otherwise the command runs unguarded. This covers "the state changed while the approval card was
open" (D-012, D-050) without pausing a half-applied operation mid-run. For Described and
Invocation levels, the digest is the described changes or the process invocation.

**How far a preview can be trusted** depends on provenance:

| Provenance | Preview label on approval cards |
| --- | --- |
| Core, BuiltIn | As computed |
| Script, AiScript | As computed; scripts are compiled with a banned-API check (9.3), so their writes have to go through `ctx.Effects` and `ctx.Processes`. AiScript cards also show the script source. |
| Plugin, Extension | "Reported by the command, not verified": a plugin can call `System.IO` or P/Invoke directly and record no effects. |

The banned-API check limits accidents, not malice: reflection still gets around it, and in-process
code is full trust (D-032).

The registry validation test (rule XT0105) fails any built-in modifying command that has no
effects, no `IPreviewable` and no external-process plan, so the Invocation level always exists.

### 3.6 Reversibility and undo records

```csharp
public interface IUndoAction                         // serializable: type id + JSON payload
{
    string Description { get; }                       // "Restore 3 files from the Recycle Bin"
    ValueTask<UndoCheck> CanUndoAsync(CancellationToken ct);   // preconditions: hash, HEAD, existence
    ValueTask UndoAsync(UndoContext ctx, CancellationToken ct);
}
```

| Effect | Journaled inverse | Status |
| --- | --- | --- |
| Delete (Recycle Bin, the default) | Restore from the Recycle Bin (spike S-11). Only when `IRecycleBin.CanRecycle` holds at bind and preview time, and the bin holds the item's `$I` record after the delete (below). | Decided (D-050); precondition Accepted (AQ-05, D-067); `$I` check Accepted (D-083) |
| Delete permanently | None; the command is `Destructive` | Accepted (AQ-05, D-067) |
| Copy | Delete the created copies to the Recycle Bin, if unchanged (hash; metadata for cloud placeholders) | Accepted (AQ-05, D-067) |
| Move, Rename | Move back, if the target is unchanged | Accepted (AQ-05, D-067) |
| Overwrite file | Restore the saved old content from `data\undo\blobs` (size-capped; above the cap, or for a cloud placeholder, the effect is marked irreversible and the preview says so) | Accepted (AQ-05, D-067) |
| Tool edits a known file (`Add` edits the `.csproj`) | Restore the snapshot, only if the file still has the post-command hash | Accepted (AQ-05, D-067) |
| `Commit` (git commit) | Custom: `git reset --soft <parent>`, only if HEAD is still the new commit | Accepted (AQ-28, D-067) |
| `Stage`, `Switch`, `Add` | `Unstage`; switch back (tree clean); `Remove` | Accepted (AQ-28, D-067) |
| `Delete branch` | Recreate the branch at the recorded commit, if the name is free. `Delete branch Force` on unmerged commits is Destructive. | Accepted (D-075) |
| `Delete history` | None; Destructive, with a preview and a confirm | Accepted (D-075) |
| `Rename command`, other Vocabulary edits and `Import vocabulary` | Restore the previous user layer (4.5) | Accepted (D-075) |

**No silent permanent deletes.** Some targets have no Recycle Bin: network and UNC shares, mapped
drives, many removable drives, items over the bin's quota, some long paths. The effects service
asks `IRecycleBin.CanRecycle(path, size)` while binding and previewing. If it fails, the effective
safety becomes `Destructive`, so the strip and preview say "permanent: \\server\share has no
Recycle Bin" and the confirmation and D-012 "always approve" rules apply on their own. The delete
call itself never lets the shell fall back to a permanent delete or show its own dialog; a
failure becomes a per-item `ErrorItem`.

**Check after the delete** (Accepted, D-083). S-11 showed the shell deleting a 275-character path
and an over-size file permanently, with no error. So the shell delete is called only when
`CanRecycle` says yes, and afterwards the effects service checks that the bin holds the item's
`$I` record. If it doesn't, the item is reported as "Deleted permanently: can't be undone" and no
undo entry is journaled for it. `CanRecycle` predicted both S-11 cases; whether long paths can be
recycled at all is checked in S-15.

**Cloud placeholders** (OneDrive, Dropbox): undo preconditions use metadata (file id, size,
last-write time) instead of a content hash, and undo blobs are not saved for them, so neither
preview nor undo triggers a download (7.8).

A cancelled command's completed effects stay journaled, so a half-finished copy can be undone.
Out-of-process extensions return an opaque `undoToken`; the journal stores it and later sends
`command/undo` with it.

### 3.7 Elevation (D-052)

A command that needs admin rights declares `Traits.Elevated` and does its privileged work only
through `ctx.Effects.Elevated`, whose operations are exactly the elevated helper's fixed catalog
(section 7.7). Commands never send code to the helper. The runner starts the helper (one UAC
prompt) before running, and the helper exits when idle (D-052). Elevated commands always need AI
approval (D-052) and get a shield badge.

The helper limits accidents and logs every operation; it is **not** a boundary against code that
already runs as the same user (UAC isn't one either). The unsigned helper in a
user-writable folder is handled by AQ-56 (accepted as recommended, D-067): at the first elevation,
under the UAC prompt that happens anyway, the helper is installed into an admin-only folder
(`%ProgramFiles%\xTerminal\Elevated\`) and always launched from there. It keeps D-052's idle model
with a short idle timeout (60 s). Status: Decided (D-052); catalog Accepted (AQ-25, D-067).

### 3.8 Approval and confirmation per invoker

The AI column is Decided (D-012, D-038, D-050, D-052); the rest is Accepted (AQ-06, D-067). Every "approve" and "confirm" shows the preview first, at the best fidelity available
(3.5); Destructive uses the strongest available.

| Effective safety | User (typed, palette, keybinding, action, undo, re-run) | AI | RPC client / out-of-process extension / MCP client |
| --- | --- | --- | --- |
| ReadOnly, trusted provenance | run | run if allowed by the policy store (seeded by the "trusted ReadOnly" rule, 8.4), else approve with preview | run with `session.run.readonly` permission, else approve with preview |
| ReadOnly, untrusted provenance | run | **approve**, preview shown | approve, preview shown |
| Modifies, reversible | run (Undo is the net) | **approve**, preview shown | approve, preview shown |
| Modifies, irreversible | run | **approve**, preview shown | approve, preview shown |
| Destructive | **confirm inline with preview** | **always approve** with preview, whatever the settings | always approve with preview |
| Elevated | UAC plus confirm with preview | **always approve** with preview | always approve with preview |
| `Run <program>` without a matching profile pattern | run | approve, Invocation preview (counts as Modifies) | approve, Invocation preview |

- **Nested invocations** (`ctx.Commands.RunAsync`) inherit the **root** invoker, so an AI-started
  script that deletes files still asks.
- **Prompts during an AI run** go to the user, never to the model.
- **Live views** (`Invoker.LiveView`) may run only commands whose effective safety is ReadOnly;
  `Watch #n` is disabled for anything else (6.5, AQ-100).
- **`Clipboard` for non-user invokers:** a command bound with the `Clipboard` special word by any
  invoker other than the user needs approval, and the value is redacted in AI context (D-038's
  prompt-gated clipboard reads, applied to xTerminal's own word).
- **User-only commands** (`UserOnly`, 3.4) run only for the user; the AI, RPC and MCP are
  refused.
- **Session-state commands** (`Navigate`, `Set` with an assignment) from a non-user invoker change the
  Here the user's next line binds to. They need approval and the strip announces the change
  (AQ-57, D-067).
- A setting can make the user confirm every `Modifies` command too.
- Every "always allow" or "trust" choice is written to one policy store (8.4).

### 3.9 Cancellation, progress, errors inside a command

| Concern | Design | Status |
| --- | --- | --- |
| Cancellation | `ct` fires on Stop, Ctrl+C (section 5.5), closing the Console, app exit, or RPC `$/cancelRequest`. Commands pass it to I/O and process calls. Partial items are kept. | Accepted (AQ-04, D-067) |
| Progress | `ctx.Progress.Begin(label, total?)` returns a handle; several handles make several lanes (one per project in a solution build). Updates are coalesced to the frame rate. Also drives taskbar progress. | Accepted (AQ-04, D-067) |
| Expected failures | `throw new CommandException(message, code, hint, suggestions)` → `ErrorItem`, state Failed. Suggestions are commands, shown as actions. Every error code links to its Docs page (D-061). | Accepted (AQ-04, D-067) |
| Common file failures | The effects service and the Files module pass I/O exceptions through `IFileErrorExplainer` (2.5), so every file command explains them the same way: a sharing violation names the locking processes (Restart Manager) with `Stop process ‹name›` (Modifies, confirm) and `Run #n` (retry) actions; read-only attribute → `Run #n ClearReadOnly`; access denied → `Run #n Elevated` only if the command has an Elevated path; reserved names (`CON`, `aux`), trailing dots and too-long paths get a plain explanation. | Accepted (AQ-04, D-067) |
| Per-item failures | Write `ErrorItem`s and continue; final status CompletedWithWarnings or Failed with a count ("3 of 120 files failed"). | Accepted (AQ-04, D-067) |
| Inline prompts | `ctx.User.ConfirmAsync`, `AskAsync(prompt, secret: true)`, `ChooseAsync`, `EditTextAsync` (short text inline; long text opens the Editor through `IEditorService`, 7.7). Secret answers are never stored anywhere. Focus rules in 6.1. | Accepted (AQ-04, D-067) |

### 3.10 Result items, views and actions

**Core item kinds** (in `Extensibility`). Every item serializes to JSON and gives `ToText()` for
copy, AI and RPC.

| Item | Purpose | Default view | Status |
| --- | --- | --- | --- |
| `TextOutput(Lines, Stream, LinkSpans)` | Captured program text and plain text | Text (monospace, line-virtualized) | Accepted (AQ-04, D-067) |
| `MessageItem(Severity, Text)` | Info, success, warning lines | Message line | Accepted (AQ-04, D-067) |
| `ErrorItem(Message, Code?, Location?, Hint?, Suggestions, Details?)` | Structured errors | Error card | Accepted (AQ-04, D-067) |
| Progress (handles) | Determinate or indeterminate | Bar in the header | Decided (D-044) |
| `PlannedChange(Kind, Target, Detail?)` | Preview, approval, undo descriptions | Plan list with inline diffs | Decided (D-050) |
| `CodeItem(Text, Language)`, `DiffDocument` | Highlighted code and diffs | Code, diff (side-by-side or unified) | Decided (D-020) |
| `ImageResult(Bytes, MediaType)` | Images and GIFs (R-013) | Image | Decided (D-021, D-044) |
| `LinkItem(Target, Text)` | URLs, files, locations | Link (Ctrl+click, D-038) | Decided (D-038, D-044) |
| `PropertiesItem(pairs)`, `TreeNode(Key, ParentKey?, Value)` | Key/value; streaming trees | Property card; tree | Accepted (AQ-04, D-067) |
| `SeriesPoint(Series, Time, Value)` | Streaming numeric samples (CPU, memory, network) | Chart (line) | Decided (D-059: System Monitor graphs); shape Accepted (AQ-04, D-067) |

**Domain item types** are plain records registered with metadata:

```csharp
builder.AddItemType<FileEntry>("xt.files.entry", t => t
    .Noun("File")                                  // Last/Selection matching, palette scoping
    .Key(f => f.FullPath)
    .Primary(f => f.Name).Icon(f => f.IsFolder ? Icons.Folder : Icons.ForExtension(f.Extension))
    .Column("Size", f => f.Length, Format.Bytes).Column("Modified", f => f.LastWriteTime)
    .DefaultAction("files.open")
    .Json(FilesJsonContext.Default.FileEntry));
```

**Actions (D-050) are derived, not hand-listed.** The commands offered on an item of type `T`:

1. commands whose subject value type `TryConvertFrom`s a `T` (`FilePath` accepts `FileEntry`,
   `GitChange` and the location of a `Diagnostic`); the type declares this statically as
   `ConvertsFrom<T>`, so items dispatch is checked at registration (4.2);
2. plus commands with `[ActionFor(typeof(T))]`, which can also set the default action and a key.

Ranking: explicit default first, then use frequency, then safety (read-only first; destructive last
and red). Running an action builds a BoundCommand with the subject bound:

- complete → it runs as a new compact block, under the policy in section 3.8;
- incomplete → the input editor is filled with its text in the user's words, caret on the first
  missing argument;
- Alt+Enter on any action puts it in the input editor instead of running it.

Multi-selection offers only commands whose subject is a collection.

The default action of any item with a location (`IHasLocation`: a `Diagnostic`, a test failure's
stack frame, a D-026 link span, a `TextMatch`) opens that file **at the line and column**, in the
built-in Editor or the external command the user chose (Accepted, AQ-86, D-069).

**Block actions are commands too.** Footer actions take a `BlockRef` value (`#12` in the
Console it belongs to) as their subject: `Run #12`, `Copy #12 As Json`, `Save #12`,
`Explain #12`, `Undo #12`, `Collapse #12`, `Share #12`. Hunk staging is `Stage` with a location
(`Stage src\a.cs:3`) over a `DiffHunk` item; the Plan view's "Run it" is `Run #12` without
`Preview`; the approval card's Approve, Edit and Deny are `Approve #15`, `Edit #15` and
`Deny #15` (`Approve` and `Deny` are user-only, 3.4). UI-only ones are `Presentation = Silent`. So "action" has one definition, and every action is reachable from the
palette, keybindings, the AI and RPC (D-016, `design/panels.md` contract).

Status: Decided (D-050, D-016); visible blocks and `BlockRef` Accepted (AQ-17, D-067); the block
command names Accepted (D-075).

### 3.11 One model for every source

| Source | Produces descriptors by | Runs | Provenance | Status |
| --- | --- | --- | --- | --- |
| Core and UI commands (`Navigate`, `Undo`, `Help`, `Create console`, `Show settings`) | Attributes | In-process (UI commands only when a UI exists) | Core | Decided (D-016) |
| Built-in modules (Files, Git, DotNet, library) | Attributes | In-process, default load context | BuiltIn | Decided (D-032) |
| Native wrappers | Attributes (they are modules or plugins) | In-process code driving a tool through `IProcessRunner` | BuiltIn / Plugin | Decided (D-046) |
| Plugins | Attributes | In-process, one load context each | Plugin | Decided (D-032) |
| Script commands | Attributes, after xTerminal compiles the file; one word (`Create command Tidy`), and on an existing word the scaffold asks for a required kind word | In-process, collectible load context | Script / AiScript | Decided (D-047); mechanism Accepted (AQ-35, D-067) |
| Out-of-process extensions | JSON in `registry/registerCommands`; on a shared command word they must declare a required kind word | Extension process; items come back as JSON | Extension | Decided (D-030); after v1 (D-087) |
| Spellings (Vocabulary), library templates, keybindings | Data mapping to existing ids | n/a | Same as the target | Decided (D-018, D-049, D-072) |
| MCP tools | Discovered from configured servers; registered as descriptors `mcp.<server>.<tool>` with `Typable = false` | Through the normal runner, policy, history and Activity; offered to the AI only (their names don't follow D-045) | Extension | Accepted (AQ-33, D-067); after v1 (D-087) |

How each feature works from serializable data alone. Out-of-process support is staged through
`xtp/1` capability flags (AQ-58): the **v1** column is what the first protocol version carries;
the rest arrives as later capabilities without breaking v1 peers. Third-party out-of-process
extensions themselves ship after xTerminal v1 (D-087); the protocol versions don't change.

| Feature | In-process | Out-of-process v1 | Out-of-process later |
| --- | --- | --- | --- |
| Parsing, binding | Descriptor + value types | Same descriptor; parameters typed as text, number, bool or choice, validated by the host | Extension-defined value types via `valueType/validate` |
| Completion | `IValueType<T>.CompleteAsync` | Static choices in the descriptor | `completion/provide` |
| Safety | Descriptor + classifier | Descriptor + provenance floor (an extension's own "read-only" claim never makes it auto-run on its own) | Same |
| Preview | Effects or `IPreviewable` | Host-built Invocation level | `command/preview` |
| Undo | `IUndoAction` | Never reversible | Opaque `undoToken` + `command/undo` |
| Items and views | Records + registered views | Core item kinds only | Custom item types with declarative view descriptors |
| Actions | Subject value-type conversion | On core item kinds only | Item schemas declare value-type conversions |
