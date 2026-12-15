# xTerminal architecture §4: The command language

Part of the [xTerminal architecture](README.md) (index).

## 4. The command language

Design rule, from the AppleScript and Ubiquity lessons (prior-art.md §4): **strict grammar,
forgiving front end.** The grammar is small and exact. Completion, the interpretation strip,
candidate ranking, other spellings and the AI absorb the fuzziness. Nothing runs on a guess.

**One word, then arguments (D-070).** A line is one **command word**, normally a verb, followed
by its arguments: `Copy src ToHere`, `Delete bin`, `Find "TODO"`, `Commit "Fix login"`,
`Undo #12`. The kind of thing comes from the typed arguments. When the arguments can't tell
kinds apart, a **kind word** comes first: `Delete branch feature`, `Show history`. The words are
labels in the **Vocabulary** (D-072, 4.5); a command itself is identified by its id
(`files.delete`), and saved things store ids (4.10).

Status: the principles are Decided (D-070, D-072). Everything in 4.1 to 4.10 that D-070 changes
is **Accepted (D-075)**. Where it overrides an earlier Accepted answer, the conflict is
listed in 13.10 (C1 to C13). Rules the spec leaves alone keep their status.

### 4.1 Grammar (EBNF sketch)

Three rules:

1. **A line is `Word args...`.** The first token is a command word: one word, normally a verb.
2. **A kind word, if any, comes directly after the command word.** It belongs to a closed set
   declared per command word (`Delete branch feature`, `Show history`). It's an argument, and
   completion offers it.
3. **Otherwise the arguments decide.** Each value type's `Parse` decides whether it accepts a
   token. **Shapes** (4.2) only break ties between plain readings of the same command word. If
   two readings still fit, the chooser opens. Nothing is guessed (AQ-08).

```ebnf
line          = ai_request | invocation | unparsed ;       (* one command per line, D-047 *)
ai_request    = "?" , { any } ;                            (* the only AI trigger, D-063 *)
invocation    = command_word , [ kind_word ] , { argument } ;
command_word  = word ;           (* Vocabulary lookup: user word, default word or word spelling *)
kind_word     = word ;           (* only from the closed kind set of that command word *)
argument      = role_word , value                          (* To C:\Backups   From Clipboard *)
              | fused_role                                 (* ToHere  FromClipboard  IntoDesktop *)
              | option_word , [ value ]                    (* Overwrite   Depth 3   Version 4.0.1 *)
              | keyword                                    (* per command: Up  Back  All  Failed  Changed *)
              | value ;                                    (* positional *)
role_word     = "To" | "Into" | "From" | "In" | "At" | "With" | "Using" | "As" ;   (* defaults; renamable, 4.5 *)
special_word  = "Here" | "Last" | "Selection" | "Clipboard" | "Home" | "Desktop" | "Downloads" ;
fused_role    = role_word , special_word ;                 (* written without a space *)
value         = special_word | block_ref | assignment | quoted | location | path_like | pattern
              | number , [ unit ] | url | word ;
block_ref     = [ console_name ] , "#" , digits , [ "-#" , digits ] ;   (* #12, Logs#12, #12-#15; the # unquoted *)
location      = path_like , ":" , digits ;                 (* src\a.cs:3 *)
assignment    = name , "=" , [ any ] ;                     (* NAME=value, the = unquoted: Set A="b c", Set "A"=b *)
quoted        = '"' , { any - '"' | '""' } , '"' ;         (* may span lines; "" is a literal quote; special
                                                              characters inside are text: "#"12, "*".cs (D-079) *)
path_like     = token containing \ / : or starting with . or ~ ;   (* a dot alone never makes a token path-like;
                                                              ~ first means Home, quoted or not: "~\My Docs" (D-079) *)
pattern       = token containing an unquoted * or ? ;      (* only for PathPattern parameters *)
program_form  = "Run" , [ "program" ] , ( word | executable_path ) , raw_tail , [ "InSeparateWindow" ] ;
raw_tail      = the rest of the line as raw text, split by CommandLineToArgvW rules ;
unparsed      = anything with no runnable candidate → chooser from the search index ;
```

| Rule | Detail | Status |
| --- | --- | --- |
| Case | Words match case-insensitively. **Display casing:** the command word is capitalised, kind words are lowercase, and options, roles, special words and keywords are PascalCase: `Delete branch feature`, `Copy src ToHere`, `List src Tree`. | Accepted (AQ-07, D-067); display casing Accepted (D-075) |
| Command word | The first token, looked up in the Vocabulary snapshot (4.5): the user's word, the default word or a word spelling. One word; multi-word names only as recorded exceptions, and there are none today (9.6). A token that is a command word is always the command, never a folder of the same name: `build` runs `Build`, the strip shows `Navigate build` as the runner-up, and `.\build` reaches the folder (C10). | Decided (D-070); details Accepted (D-075) |
| Kind words | See the kind-word table below. | Decided (D-070); details Accepted (D-075) |
| Number | Kind words are declared in their natural number (`Show branches`, `Delete branch`). The other number is accepted as a kind spelling unless it's itself a kind of the same command word. This replaces plural folding of nouns; AQ-81's collisions are gone with the nouns (D-070). | Accepted (D-075) |
| Role words | A closed, language-level set following Ubiquity's semantic roles: goal (`To`, `Into`), source (`From`), position (`In`, `At`), instrument (`With`, `Using`), alias/format (`As`). Command authors pick roles; they never invent marker words (AppleScript's terminology lesson). Role words can't be option names. `For` is a valued option, not a role (`Show commands For file`). Users may rename role words in the Vocabulary (4.5); the set stays closed. | Accepted (AQ-07, D-067); renaming Accepted (D-075) |
| Fused roles | A token that is exactly role word + special word is split: `ToHere` = `To Here`. Only the fixed special-word list fuses, so `Tomato` never splits. Displayed fused, as in the owner's `Copy src ToHere`. | Accepted (AQ-07, D-067) |
| Option words | Bare whole words (`Overwrite`, `IncludeHidden`, `Permanently`). Valued options take the next value: `Depth 3`. No dashes, no single letters (D-045). An option can't equal a kind word of its command word or a special word (XT0104). `Test`'s options are `Matching` (the same word as `Find`'s) and the keywords `Failed` and `Changed`; `Last` stays a special word only (C12). | Decided (D-045); valued form Accepted (AQ-07, D-067); new rules Accepted (D-075) |
| Keywords | Per-command closed words that beat values (`Navigate Up`, `Stop All`, `Discard All`, `Test Failed`). A command may declare two words for one keyword: `Import environment VisualStudio` also accepts `Developer`. Special words and keywords can't be renamed for now (4.5). | Accepted (AQ-07, D-067); two-word keywords Accepted (D-075) |
| Quoting | Double quotes only; `""` inside is a literal quote. No backslash escapes, so Windows paths stay literal. **A quoted token is always a literal value**, never a keyword or kind word, and it is offered to every value reading, not only `Text`. A token that a quote only partly covers (`"U"p`) is never a command word, kind, role, option, keyword or operator either (D-078). **Special characters need no quotes, and quotes turn them off:** a token's special shape (block reference `#n`, pattern `*` or `?`, assignment `=`) comes only from its unquoted characters. `Run #14` and `Find *.cs` need no quotes; `Undo "#"12` is the text `#12`, `Find "*".cs` is the same as `Find "*.cs"`, and `Set A="b c"` and `Set "A"=b` are assignments. Known limit (LANG.md item 12, open): value types see only the text and whether it is quoted, so a token that mixes quoted and unquoted special characters is read as a whole. `Find "*"?.cs` is the pattern `*?.cs`, and `Find "a=b"*` searches contents for `a=b*`. **A path with spaces goes in quotes as a whole**, and in a path value a leading `~` followed by `\`, `/` or nothing still means Home: `Open "~/My Docs/Document.docx"`, `"~\My Docs"`, `~"\My Docs"`. A quoted `"~"` is the same as `~`, also where `~` is the `Home` keyword (`Navigate "~"`) or a spelling row's literal `~` (`cd "~"`). The rest of the path is kept as typed. The first separator after `~` is stored as `\` (`~/src` and `Home\src` store the same form); this is an implementation default the owner hasn't confirmed against D-079's "kept as typed" (LANG.md item 8, open). A folder named `~` is written `.\~`. Inside quotes `%NAME%` stays literal, and a special word is a folder of that name (`"Home\src"` is `.\Home\src`). | Accepted (AQ-07, D-067); partly quoted tokens Accepted (D-078); special characters and `~` Accepted (D-079) |
| Keyword beats value | A bare word matching a kind word, keyword, option or role of the command word is that word. To pass it as a value, quote it or give a path form: `Navigate "Up"`, `Navigate .\Up`, `Delete ".\branch"`. | Accepted (AQ-07, D-067); kind words added, Accepted (D-075) |
| Token rules | A dot never makes a token path-like on its own: `Microsoft.Extensions.Logging` and `dotnet.defaultConfiguration` are words. `Branch` accepts `/` (`Switch feature/login`, `Delete branch release/1.2`). `PackageId` and `SettingKey` accept dots. `FilePath`, `FolderPath` and `FileOrFolder` accept quoted tokens (`Delete "My Folder"`). | Accepted (D-075) |
| Globbing, variables | No implicit globbing: `*.cs` is a `PathPattern` only for parameters that accept patterns. No environment-variable expansion except inside `Run` arguments; expansion in path values follows AQ-61 (accepted, D-067; 3.3). Special words cover the common cases. | Accepted (AQ-07, D-067) |
| `Run` arguments | Everything after the program token is raw text, split with the Windows argv rules (`CommandLineToArgvW`) into `ArgumentList`, because that is how the target program reads it, so pasted `git commit -m "fix \"x\""` and `dotnet test --filter "Name~A\|B"` behave as they do elsewhere. The strip shows the resulting argv as one chip per argument before anything runs. Single quotes are not quotes on Windows; when the tail contains them, the strip warns. **Shell operators** that stand alone and are unquoted (`&&`, `\|\|`, `\|`, `>`, `>>`, `<`, `2>&1`, `&`, a lone `;`) are flagged: the strip explains that xTerminal runs one command per line and Enter opens the chooser with translations instead of passing them as arguments; characters inside a larger token (`-clp:NoSummary;ForceNoAlign`) and quoted operators pass through unchanged. `%VAR%` expansion shows on the argv chips (D-065 merit note: `%VAR%` is how Windows tools and their docs spell variables, and the expansion is always visible); a `$env:NAME` or leading `~` that will pass through literally gets a strip warning (a bare `$NAME` is a legitimate argument for many programs and passes without a warning). | Accepted (AQ-07, D-067); operators Accepted (AQ-78, D-069); `$env:` warning Accepted (AQ-61, D-067) |
| Sequencing, pipes | None. No `;`, `&&` or `\|`; `\|` stays reserved (D-047, N-07). A line that contains them anyway gets a diagnostic, never silent argv (AQ-78). `set NAME=value` parses natively as `Set`; `export NAME=value` and `$env:NAME="value"` are ordinary teaching spellings of `Set` (4.5, C7), so there is no special translation rule. | Decided (D-047); pipes Accepted (AQ-11, D-067); operator lines Accepted (AQ-78, D-069); `export`/`$env:` as spellings Accepted (D-075) |
| Abbreviations | Prefixes and fuzzy matches feed completion only. Running needs whole words or a spelling in the Vocabulary. | Accepted (AQ-08, D-067) |

**Kind words.** Status: Decided (D-070); details Accepted (D-075).

| Rule | Detail |
| --- | --- |
| What a kind word is | The kind of thing a command acts on, as one plain English word: `branch`, `alias`, `history`, `checkpoint`. It's an argument, not part of the name (D-070). |
| Closed per command word | The set is the union of the kinds declared by that word's commands, and completion lists it with summaries. **Plugins may not add kinds to a built-in word if one of its plain readings takes a bare word that has no existence check** (4.2): `Find`, `Add`, `Commit`, `Stash`, `Help`, `Watch`. There, a new kind would silently change what a default-word line does (`Find cache`). The built-in kind sets of those words **freeze at the first release**. On every other word, a plugin kind that matches something that exists opens the chooser (collision rule below), so it can't change a line's meaning silently. |
| Position | Only directly after the command word. A word later in the line is never read as a kind. |
| Required or optional | **Required** when the subject can't be told apart from a sibling's by shape (a branch name and a folder name are both bare words), or when the bare verb wouldn't say what it acts on (`Refresh environment`, `Gather panels`). It's also required **for safety** on `Stop process`, which kills a process outside xTerminal. **Optional** only where it forces one side of a recorded tie: `Run program`, `Run project`. |
| Default word | The subject item type's noun (`.Noun("Branch")`, 3.10) where there is one. Kinds with no item type (`updates`, `panels`, `usage`) declare their own. |
| Collision with an existing thing | If a plain reading would also bind that token to something that exists, or whose existence is **unknown** (4.2), Enter opens the **chooser** (AQ-08). Kind words are picked to make this rare (9.6). |
| Kind hint | If the plain reading fails and a kinded sibling would bind, the diagnostic suggests the kinded line without running it: `Delete feature` → "No file or folder `feature` here. Did you mean `Delete branch feature`?" |
| Cross-word hints | The same mechanism across words, fired from the token's shape before any network lookup. A path-like token, an extension, or something that exists in Here triggers it: `Remove notes.txt` → "to delete a file: `Delete notes.txt`"; `Add src\a.cs` → "to stage a change: `Stage src\a.cs`"; `Restore a.cs` → "`Discard a.cs`"; `Run` on a test project → "`Test`"; `View src` → "`List src`"; `Cancel` with nothing in progress → "to stop a running command: `Stop #n`"; bare `Update` → "`Update All` for packages; `Show updates` for xTerminal". |

**Special words** (resolved at bind time, section 5.3):

| Word | Meaning |
| --- | --- |
| `Here` | The session's current folder |
| `Last` | The items of the most recent block in this session whose state counts as **completed** (5.2) and that produced items. Live-view refreshes never count. Bound to that block's id, so later blocks can't change it. The strip names it: `Last (#12, 14 files)`, the form of 4.8 (D-078). |
| `Selection` | The selected items in the last-focused result view: a block in this Console or a live panel (Files, Git) bound to it |
| `Clipboard` | Typed items if the clipboard holds xTerminal's private format (6.1), else its file list, else its text. Approval needed for non-user invokers (3.8). |
| `Home`, `Desktop`, `Downloads` | Known folders via `IKnownFolders` |

### 4.2 Shapes, dispatch and binding

`Parse` on each value type decides whether a token is accepted. A **shape** is the class of tokens
a value type accepts, and it is consulted only to keep the plain readings of one command word
apart (XT0103). Status: Accepted (D-075).

| Shape | Tokens | Value types |
| --- | --- | --- |
| None | no positional argument | readings whose subject defaults (`Build` → Here's project) |
| BlockRef | `#n`, `Name#n`, `#n-#m` **only**; never `Last` or `Selection` | `BlockRef`, ranges |
| Assignment | `NAME=value` with the `=` unquoted (D-079) | `EnvAssignment` |
| Location | `path:line` | `FileLocation` |
| Path | Path-like tokens, bare words, and patterns containing `*` or `?`. Quoted tokens are accepted by `FilePath`, `FolderPath`, `FileOrFolder`, `ProjectPath` and executable paths. **`PathPattern` declines them.** | `FilePath`, `FolderPath`, `FileOrFolder`, `PathPattern`, `ProjectPath`, executable paths |
| Number | digits with an optional unit | `Number`, `Size`, `Duration` |
| Url | scheme `://` | `Url` |
| Text | quoted tokens (and bare words where Text is the only reading) | `Text`, `Secret`, `SearchText` |
| Items | `Last`, `Selection`, `Clipboard` | types that declare `ConvertsFrom<TItem>` (static, 3.10) |
| CommandLine | a token that is a command word, plus the rest of the line | `CommandRef`, `CommandLine` |
| Word | bare words; dots allowed; `/` allowed for `Branch` | `Branch`, `PackageId`, `SettingKey`, `ConsoleName`, program name |

**Dispatch rules (XT0103):**

- **Distinct signatures.** Plain readings of one command word need pairwise distinct signatures:
  the shapes of their positional arguments in order, with the required count. `Compare` has `()`
  and `(Path)` for git, `(Path, Path)` for files and `(BlockRef, BlockRef)` for runs (the general
  compare engine, Later: D-088). A reading
  that is only missing required arguments isn't runnable.
- **Overlapping shapes are refused except as a recorded tie.** Word, Path and Text overlap on bare
  words. There is **one** recorded tie, `Run app`: a folder `app` holds a project, and `app` is a
  program on PATH. Each side can be forced: `Run project app` (or `Run .\app`) and
  `Run program app`. Every recorded tie must have a forcing form for each side.
- **No tie in `Find`.** `Find`'s name reading takes a `PathPattern`, so a bare word or a pattern
  means names. `PathPattern` declines quoted tokens and `SearchText` takes quoted tokens only, so
  a quoted token means contents: `Find "TODO"` has exactly one reading, and `Find "*.cs"`
  searches contents for the literal text `*.cs`. So does `Find "*".cs`: a quoted `*` is text (D-079).
- **No tie in `Watch`.** Keyword beats value: a token that is a command word starts the
  CommandLine reading (`Watch Test`). A path form forces the project reading (`Watch .\Test`).
- **Items dispatch is static.** Value types declare `ConvertsFrom<TItem>`. For each registered
  item type, at most one plain reading per command word may accept it. `Explain` has a single
  reading whose subject accepts BlockRef, items and paths, so `Explain Last` can't tie.
- **`Copy Last` can't silently copy files.** The destination of `Copy` and `Move` is
  **required**: a second bare positional, or `To`/`ToHere`. So `Copy Last` isn't runnable, and
  the hint offers `Copy Last ToHere` or `Copy #n` (the block).
- **No duplicate (word, kind) pair.**

**Existence.** Path: the stat cache, kept warm by the change feed (M11). Branch: the git module's
cached ref list. PackageId: the project's cached references. ConsoleName: the live registry.
Text never "exists". All lookups are synchronous reads of caches, so `Parse` stays under 2 ms.
**Unknown** (cold cache, slow or network drive) counts as a possible collision: Enter opens the
chooser, which fills in as checks complete. **Enter never waits and never guesses.** Existence
is consulted only for collisions and the `Run` tie, never for a single-reading command:
`Delete \\server\share\x` runs its one reading and validates at run time.

**Three kinds of dispatch, kept apart:**

1. **Command-word dispatch** (this section): kind word or shapes → id, at parse and bind time,
   shown in the strip.
2. **Provider dispatch** (3.1, D-049): the tool behind one task command, chosen by what is in
   Here. It covers `Build`, `Test`, `Run` (project), `Watch` (project), `Clean`, `Publish`,
   `Restore`, `Create project` and the package commands `Add`, `Remove`, `Update`,
   `Find package` and `Show packages`. An npm plugin adds a provider, not a kind word.
3. **`Run` readings:** with no argument or a project path it runs the project; with a word or an
   executable path (`.exe`, `.cmd`, `.bat`, `.ps1` per profile) it runs a program; with `#n` it
   replays block n's frozen binding (AQ-84a), stopping the block first if it's still running, and
   the strip says "stops #14, then runs it again" (AQ-99). `Run program x` and `Run project x`
   force a reading.

**Binding order within one candidate.** Status: Accepted (AQ-07, D-067).

1. Role-marked values fill the parameter with that role.
2. Option words and keywords fill options.
3. Remaining values fill positional arguments in order, by type.
4. Defaults apply (`Configuration` from the `dotnet.defaultConfiguration` setting, 3.3).
5. Special words are resolved by the target parameter's value type.
6. Validation runs; diagnostics attach to token spans.

**Missing required argument:** nothing is guessed.
- The strip shows a placeholder chip: `Copy src To ‹Destination›`.
- If the last-focused result view has a compatible selection, the strip shows
  `Targets = Selection (D:\x)` as a **visible** proposed binding, which Enter accepts.
- Otherwise Enter opens completion for that argument.

### 4.3 Resolution: sources, precedence and the Enter rule

```mermaid
flowchart LR
    T["Text + caret + ParseContext<br/>(session, registry and Vocabulary snapshots)"] --> Q{"Starts with ?"}
    Q -->|yes| AIQ["AI harness: fuzzy command (D-063)<br/>fills the input, never runs"]
    Q -->|no| L["Tokenizer<br/>(quotes, fused words, paths)"]
    L --> S1["1. Commands (command word +<br/>kind word, or plain readings by shape)"]
    L --> S2["2. The user's spellings"]
    L --> S3["3. Plugin and data-pack spellings,<br/>then built-in teaching packs"]
    L --> S4["4. Existing path (item default action;<br/>never for a command word)"]
    L --> S5["5. Program on PATH<br/>(Run program)"]
    L --> S6["6. Fuzzy matches and<br/>index search"]
    S1 & S2 & S3 & S4 & S5 & S6 --> B["Bind each candidate"]
    B --> R["Rank: source precedence,<br/>then score within a source"]
    R --> STRIP["Interpretation strip:<br/>top candidate + runner-up"]
    R --> D{"Top candidate runnable,<br/>unique among its readings,<br/>not fuzzy, collision-free?"}
    D -->|yes| RUN["Enter runs it"]
    D -->|no| CH["Enter opens the chooser"]
```

```csharp
public interface ICommandLanguage
{
    ParseResult Parse(string text, ParseContext ctx);                        // synchronous, < 2 ms
    BindResult Bind(ParseCandidate candidate, ParseContext ctx);            // → BoundCommand or diagnostics
    ValueTask<CompletionList> CompleteAsync(string text, int caret, ParseContext ctx, CancellationToken ct);
    RenderResult ToCanonicalText(CommandForm form, ParseContext ctx);       // user's words; round-trips or fails (4.10, D-078)
}
```

How a line resolves. Status: Accepted (D-075).

1. Look the head token up in the Vocabulary snapshot (4.5). The result is a set of ids, or a
   spelling expansion.
2. If the next token is an unquoted kind word of that set, keep the commands with that kind.
   Also keep the plain readings if the token binds to something that exists, or whose existence
   is unknown (a collision).
3. Otherwise keep the plain readings, bind each, and break ties by shape (4.2).
4. Enter runs only a candidate that is **runnable**, **unique within its source** (two runnable
   readings of one word are not unique), **not fuzzy** and **collision-free**. Otherwise the
   chooser opens, listing each reading in its explicit form, with bound values, safety and
   preview.

| Rule | Detail | Status |
| --- | --- | --- |
| Source precedence | Commands (core and built-in before plugins and scripts) > the user's spellings > plugin and data-pack spellings > built-in teaching packs (D-064, D-072) > existing path > program on PATH > fuzzy matches. Precedence applies among **valid** candidates: if the command reading fails to bind (`find /i "x" a.txt`), the valid program reading becomes the top candidate and the strip says why. A token that is a command word never falls through to "existing path" (C10). AQ-10's exception for a user alias that shadows a command is dropped: a user spelling can never equal a command word (C2). | Decided (D-064, D-072) for the spelling order; Accepted (AQ-08, D-067); shadow exception removed, Accepted (D-075, C2) |
| Enter runs | Only when the top candidate is **runnable** (all required arguments bound, sync validation passed), **unique** within its source and among the command word's readings, **not a fuzzy correction**, and there is **no collision**: a special word, keyword or kind word that also names something that exists, or whose existence is unknown (`Navigate Up` while a folder `Up` exists; `Delete branch` while a folder `branch` exists). | Accepted (AQ-08, D-067); readings and unknown existence Accepted (D-075) |
| Otherwise | Enter opens the **chooser**: ranked candidates, each in its explicit form with bound values, safety badge and preview button. Up/Down, Enter to run, Tab to copy into the input. A "Remember this choice" toggle writes a spelling for heads that **aren't** command words (typos, unknown words). For a tie between readings of one command word it isn't offered; the chooser teaches the explicit form instead (C11). A line with shell operators also lands here, with translations, never as argv (AQ-78). | Accepted (AQ-08, D-067); remember limited, Accepted (D-075, C11); operator lines Accepted (AQ-78, D-069) |
| Nothing runnable | Enter opens the chooser filled from the **search index** by keyword (commands, spellings, library, docs; D-061), with the search-only words of 9.6 used as synonyms, so `diff` finds `Compare`. No model is involved. An empty result names `Show commands` and F1. The hint always says "start the line with `?` to ask the assistant": documentation, not a trigger (D-063). | Decided (D-063) for the `?` hint; chooser Accepted (AQ-13, D-067) |
| Hints | Kind hints and cross-word hints (4.1) appear in the strip and as diagnostics; they suggest a line and never run it. | Accepted (D-075) |
| `?` lines | Never parsed as commands. The rest of the line goes to the AI harness, which puts a proposed command into the input line with a one-line explanation; the user presses Enter (D-063). | Decided (D-063) |
| Runner-up | The strip always shows the runner-up from another source (`Run git status` under `git status → Status`; `Navigate build` under `build`); Alt+Down then Enter selects it, so Down stays history (4.9). | Accepted (AQ-08, D-067); key Accepted (AQ-82, D-069) |
| `Run` readings | Replace the old `Run` collision rule: project, program or block replay by shape, with `Run program` and `Run project` forcing a side of the one recorded tie (4.2). | Accepted (D-075) |
| Bare program | `npm install` (not a command word, no spelling) resolves through source 5 and shows `npm install → Run npm install`. | Accepted (AQ-08, D-067) |
| Bare path | `..` or `C:\src` navigates; `notes.md` opens. This reuses the item type's default action rather than adding a rule. A token that is a command word is never a bare path (C10). | Accepted (AQ-08, D-067); command-word exception Accepted (D-075, C10) |
| Short forms (D-053) | Replaced by plain readings (C6). AQ-09's guarantee carries over: built-in plain readings are a stable contract, plugins can't add a plain reading to a built-in word, and plugins can't add kinds to built-in words whose plain readings take unchecked bare words (4.1). Stored things hold ids (4.10), so they never change meaning when plugins arrive. | Decided (D-053, superseded in part by D-070); Accepted (D-075, C6) |
| Non-user invokers | AI: a tie comes back as a **tool error listing the explicit forms**, after the harness has waited (with a timeout) for unknown existence (8.3). RPC and keybindings: refused with the same list. | Accepted (D-075) |

### 4.4 Worked examples

Status: illustrates 4.1 to 4.3; Accepted (D-075), on the Accepted rules of AQ-07 and AQ-08.

| Input | Resolution | Outcome |
| --- | --- | --- |
| `Copy src ToHere` | `files.copy`; `src` is a Path | Runs; Here is frozen at bind |
| `Copy a.txt b.txt` | Second positional is the destination | Copies a.txt to b.txt |
| `Copy Last` | Destination missing | Not runnable; hint `Copy Last ToHere`, or `Copy #n` for the block |
| `Navigate Up` | `Up` is a Navigate keyword | Runs. If `.\Up` exists, the chooser opens (collision); `Navigate "Up"` reaches the folder. |
| `Navigate src` | Value relative to Here | Runs if it exists; otherwise an inline diagnostic with fuzzy folder suggestions |
| `Delete bin` | Path | Runs (Recycle Bin, undoable) |
| `Delete bin Permanently` | Destructive option | Inline confirm with preview |
| `Delete branch feature` | Kind word | Runs `git.delete-branch` |
| `Delete feature` (no such file; a branch exists) | Plain reading fails | Kind hint `Delete branch feature`; nothing runs |
| `Delete branch` while a folder `branch` exists | Kind word collides with a value | Chooser |
| `build` typed in a repository with a `build` folder | Command word wins (C10) | Runs `Build`; strip runner-up `Navigate build` |
| `List` / `List src Tree IncludeHidden` | Folder listing | Runs |
| `View notes.txt` / `View src` | File content / cross-word hint | Runs / "src is a folder: `List src`" |
| `Find README` / `Find *.cs` / `Find "TODO" In src Matching *.cs` | Names / names / contents | Runs; an empty name search offers `Find "README"` |
| `Find package Serilog` | Kind word; provider by Here | Package search |
| `Show history` / `Show` | Kind / no plain reading | Runs / chooser listing every `Show` kind |
| `Show changes` | No such kind; spelling `Show changes → Status` | Runs `Status` with the arrow |
| `Status` | git status of Here's repository | Runs; outside a repository it says so |
| `Commit "Fix login"` | Message | Runs (staged changes only, 7.8) |
| `Switch feature/login` / `Switch mode HUD` | Branch / kind | Runs |
| `Stage src\a.cs:3` | Location | Stages the change containing line 3 |
| `Build` / `Test Matching Login` / `Test Failed` / `Run` | Here's project (provider) | Runs |
| `Run npm install` / `Run .\build.cmd` | Program word / executable path | Runs, captured (section 7) |
| `npm install` | Program on PATH | `npm install → Run npm install`, captured |
| `Run app` (folder `app` with a project, and `app.exe` on PATH) | Recorded tie | Chooser: `Run project app`, `Run program app` |
| `Run #14` (still running) | BlockRef | Stops #14, then replays its binding |
| `Watch Test` / `Watch .\Test` / `Watch #12` | CommandLine / project / live panel | Runs |
| `Undo #12` | BlockRef | Runs after showing the target (AQ-83) |
| `Set NAME=value` / `Set dotnet.defaultConfiguration Release` | Assignment / setting key | Environment overlay / setting |
| `git status` | Teaching spelling | `git status → Status`; runner-up `Run git status` |
| `git status -sb` | Spelling pattern doesn't consume `-sb` | Falls back to `Run git status -sb`; block notes "No descriptive form for `-sb`; ran git directly." |
| `git rebase -i main` | No spelling | `Run git rebase -i main`, captured; `GIT_SEQUENCE_EDITOR` opens the todo file in the Editor (D-059) |
| `cd ..` | Teaching spelling | `cd .. → Navigate Up` |
| `rm -rf build` | Teaching spelling | `rm -rf build → Delete build` (Recycle Bin, never `Permanently`) |
| `Copy src ToHere Preview` | Universal option | Preview only; nothing changes |
| `Help` / `Help Delete branch` | No argument / `CommandRef` with kind | Welcome page and hints / help page |
| `how do I undo my last commit` | No runnable candidate | Enter opens the chooser from the search index (`Undo`, docs on commits); the hint mentions `?` |
| `? delete the bin folders` | AI request (D-063) | The input gets `Delete **\bin Preview` (section 8.5); nothing runs until Enter |

### 4.5 Vocabulary and other spellings (D-072, D-064)

Every command has a fixed id. The words people type are labels for those ids, kept in **one
Vocabulary table** that the user can edit (D-072). Aliases are no longer a separate system: every
alias is an entry in a row's **other spellings** column. Teaching packs, pack switches, the `→`
arrow and "until learned" are kept (D-049, D-064). The full design is in
`design/proposals/vocabulary.md`, which replaces `design/proposals/aliases.md`. Status: Decided (D-072:
principle); the design below is Accepted (D-075).

| Row type | Key (fixed) | Default word | User's word | Other spellings | Arrow |
| --- | --- | --- | --- | --- | --- |
| Command | id, e.g. `git.delete-branch` | `Delete` (+ kind `branch`) | optional | patterns (`git branch -d {Branch}`), optionally with fixed `args` | Always, Until learned, Never, Inherit |
| Word spelling | head token → **command word** (all its readings) | n/a | n/a | `Erase` → `Delete` | Inherit or per row |
| Kind | `kind:branch` | `branch` | optional | single words (the other number is automatic) | n/a |
| Option | `option:Overwrite` | `Overwrite` | optional | single words | n/a |
| Role | `role:To` | `To` | optional (fused forms follow) | none | n/a |

- **Kind, option and role ids are their default words.** Renaming one renames it in every command
  that uses it. Special words and command keywords can't be renamed for now.
- **`Rename command <word> [kind] <new>`** stores a user word per id. With a kind
  (`Rename command Delete branch Prune`) it renames that one id; with a bare word that has several
  readings (`Rename command Delete Trash`) it renames every id under that word together, and the
  preview lists them. A rename that would make two readings tie is refused with the reason
  (`Delete` → `Remove` is refused while `Remove` is the package word).
- **Layers:** built-in defaults (generated from descriptors at load; teaching and synonym packs
  in `app\defaults\vocabulary\*.jsonc`, replaced on upgrade); plugin and data-pack vocabularies,
  which set default words for **their own ids only** and may add spelling packs for any id; and
  the user's overrides in `data\vocabulary.json`, which replaces `data\aliases.json`. The user's
  word is shown when set, and the **default word is always accepted** as well. Spellings: user >
  plugin and data packs > built-in packs. Arrows: row > pack > global.
- **Clashes between sources:** built-in default words always win. If an update adds a built-in
  word equal to a user word, a user spelling or a plugin word, the other row is **flagged**: it
  gets a notice and stays reachable by id, palette and chooser until the user renames it. Two
  plugins declaring the same word or kind both stay typable and the chooser opens; nothing is
  resolved by load order.
- **One immutable snapshot** (`IVocabulary`) is rebuilt on any change (load, plugin load,
  settings edit, import) and swapped atomically. Lines in default words always resolve to the
  same ids, whatever the user has renamed.

```jsonc
// data\vocabulary.json: the user's layer, overrides only (JSON with comments, D-019)
{
  "version": 1,
  "commands": {
    "git.status":    { "name": "Changes", "spellings": [ { "match": "gs", "arrow": "never" } ] },
    "project.build": { "spellings": [ { "match": "rel", "args": { "Configuration": "Release" } } ] }
  },
  "words":   { "Trash": "Delete" },
  "kinds":   { "branch": { "name": "line" } },
  "options": { "Overwrite": { "name": "Replace" } },
  "packs":   { "teaching.unix": { "enabled": false }, "teaching.git": { "arrow": "until-learned" } }
}
```

```jsonc
// app\defaults\vocabulary\teaching.git.jsonc: a built-in pack
{ "pack": "teaching.git", "title": "git spellings", "arrow": "always",
  "spellings": [
    { "match": "git status",              "id": "git.status" },
    { "match": "git commit -m {Message}", "id": "git.commit" },
    { "match": "git branch -d {Branch}",  "id": "git.delete-branch" },
    { "match": "ls|dir|gci",              "id": "files.list", "flags": { "-a|-Force": "IncludeHidden" } },
    { "match": "sudo", "teach": "xTerminal asks for admin rights itself when a command needs them." }
  ] }
```

| Rule | Status |
| --- | --- |
| A spelling expands to **one** command line; it never expands to another spelling (no chains) and never bypasses parsing, binding, preview or approval. | Decided (D-064, D-072) |
| **A single-token spelling never equals a command word** (default or user, case-insensitive). Multi-token patterns whose head is a command word (`find . -name`, `export NAME=value`, `Show changes`, `Open settings`) are allowed; they apply only when the command reading fails, so they can never change what a valid default-word line does. This drops AQ-10's shadowing (C2). | Accepted (D-075, C2) |
| Patterns match whole tokens; `{Name}` captures one value; `flags` maps known flags to option words. Tokens after the matched part are appended to the expansion (`cd src` → `Navigate src`), or placed with `{1}`, `{*}`. | Accepted (AQ-10, D-067) |
| **Leftover tokens are never guessed or dropped.** If the expansion plus the appended tokens doesn't bind (`git status -sb`), the spelling candidate is invalid and the program reading (`Run git status -sb`) becomes the top candidate by the normal precedence rule (4.3); the block names the nearest descriptive command. | Accepted (AQ-10, D-067) |
| The block header shows `typed → Canonical` (the arrow), rendered in the user's words. It is configurable per row, per pack and globally; built-in packs and the user's spellings default to showing it. A spelling that targets a non-ReadOnly command can set its arrow to `never` only when the user typed it in Settings or with `Create alias`; imported, pack and plugin spellings keep the arrow. | Decided (D-049, D-064, D-072); `never` limit Accepted (D-075) |
| An optional `until learned` mode (stop showing the arrow once the descriptive form has been typed 5 times) | Accepted (AQ-10, D-067) |
| Teaching never rewrites text under the user's fingers; ghost text may suggest the descriptive form. | Accepted (AQ-10, D-067) |
| Spellings reference ids, so renames don't break them; spellings with fixed arguments (the old `line` aliases) are stored as unbound id forms (4.10). F1 on a spelling opens its target's docs (10.10). | Accepted (AQ-03, AQ-10, D-067); id forms Accepted (D-075, C3) |
| **Validation** on save, import, plugin load and upgrade (XT0108): a command word plus kind word, or one plain shape, reaches at most one id; renames may not create a word that has kind words **and** a plain reading taking Path, Word or Text (renaming `files.list` to `Show` would make `Show tests` collide with `tests` folders); every default-word line still resolves to the same id as with no user layer; kind, option and role words don't collide; word spellings aren't common program names (`go`, `make`, `diff`, `sort`); reserved tokens (`?`, `#…`, `→`, `->`, special words, numbers, path-like tokens, quotes, spaces, `=`) are refused. | Accepted (D-075) |
| **Safety.** Renaming never changes behaviour or safety: the policy store, the D-038 allowlist and approval rules are keyed by id (8.4). Approval cards, Destructive confirmations and the strip show the **default** command word, kind word and safety-raising options beside the user's whenever they differ (4.8). **No spelling in any layer may set `args` or `flags` that raise safety to Destructive** (AQ-80b, now every layer). An import preview lists every changed word, and separately asks to confirm spellings that override an existing one or target a Modifies-or-worse command. Vocabulary commands are user-only (3.4), so the AI can't rename commands or create aliases. | Decided (D-072: renaming never changes behaviour or safety); details Accepted (D-075) |
| Managed with `Create alias gs Status`, `Delete alias gs`, `Show aliases`, `Rename command`, `Export vocabulary`, `Import vocabulary`, the "Make alias" action on any block (it fills `Create alias ‹Name› <line>`), and **Settings → Vocabulary**, which replaces Settings → Aliases (tabs: Commands, Words, Kinds, Options and roles, Packs; columns: default word, your word, "Aliases (other spellings)", arrow, safety badge, id). Kinds, options and roles are renamed in Settings only (D-048). The user-facing word stays **alias**. | Accepted (AQ-48, D-067) for managing aliases; names and Vocabulary UI Accepted (D-075) |
| Spellings a pattern can't express: a greedy final path for `Navigate` only (`cd Program Files` binds one path, shown in the strip), an explicit, never auto-run `Run cmd /d /c <line>` candidate in the chooser for unmapped cmd built-ins (a one-shot captured child process, not a hosted shell, D-044), and an offer to join pasted lines that end in `\`, `^` or a backtick. The cmd candidate is never offered for a line with shell operators (AQ-78). D-065 merit note: each keeps pasted or habitual text working once, visibly, without adding shell syntax to the language. | Accepted (AQ-62, D-067) |
| Teaching-pack coverage: a public common-spellings list checked by the registry test; teaching-only entries that explain and suggest but never run (`sudo`, `source`, `touch`); one `rm` row family to `Delete`, never to a Destructive option; explicit rows for Windows name clashes (`find . -name`); viewer spellings (`cat`, `type`, `less`) to `View`; bundled single-letter flags (`-la`) expanded; flags marked as accepted with no meaning. Map the flags people type, never full flag parity. `exit` and `history` are now runnable rows (C9). | Accepted (AQ-80, D-069); amended for one-word names, Accepted (D-075, C9) |

**Teaching rows** (each points at an id; the arrow shows the user's word). Status: Accepted
(AQ-80, D-069) for the coverage; the targets are Accepted (D-075).

| Pack | Spelling | Becomes |
| --- | --- | --- |
| git | `git status` | `Status` |
| git | `git commit -m {Message}` | `Commit {Message}` |
| git | `git add {Path}` / `git restore --staged {Path}` | `Stage {Path}` / `Unstage {Path}` |
| git | `git checkout {Branch}`, `git switch {Branch}` | `Switch {Branch}` |
| git | `git checkout -b {Branch}`, `git switch -c {Branch}` | `Create branch {Branch} Switch` |
| git | `git branch -d {Branch}` | `Delete branch {Branch}`. `-D` isn't mapped: it's destructive and falls through to `Run git`. |
| git | `git branch -m {Old} {New}` | `Rename branch {Old} {New}` |
| git | `git branch`, `git log`, `git stash list` | `Show branches`, `Show commits`, `Show stashes` |
| git | `git diff [{Path}]` | `Compare [{Path}]` |
| git | `git stash`, `git stash pop` | `Stash`, `Unstash` |
| git | `git push`, `git pull`, `git fetch` | `Push`, `Pull`, `Fetch`. Never `Push Force`: no row in any layer maps to an option that raises safety to Destructive. |
| git | `git restore {Path}`, `git checkout -- {Path}` | `Discard {Path}` |
| git | `git merge --continue`, `git rebase --continue` / `git merge --abort`, `git rebase --abort` | `Continue` / `Cancel` (AQ-96) |
| .NET | `dotnet build/run/watch/clean/publish/restore` | `Build`, `Run`, `Watch`, `Clean`, `Publish`, `Restore`; flags as in AQ-89 |
| .NET | `dotnet test`, `dotnet test --filter {Filter}` | `Test`, `Test Matching {Filter}` |
| .NET | `dotnet add package {Id}`, `dotnet remove package {Id}` | `Add {Id}`, `Remove {Id}` |
| .NET | `dotnet new {Template} -n {Name}` | `Create project {Name} Template {Template}` |
| .NET | `dotnet --list-sdks`, `dotnet --info` | `Show system` |
| shell | `cd {Folder}`, `cd ..`, `cd -`, `cd ~` | `Navigate {Folder}`, `Navigate Up`, `Navigate Back`, `Navigate Home` |
| shell | `ls`, `dir`, `gci`; `tree` | `List`; `List Tree` |
| shell | `cat`, `type`, `more`, `less {File}` | `View {File}` |
| shell | `rm`, `del`, `rm -r`, `rm -rf`, `rmdir /s`, `Remove-Item -Recurse` | `Delete {Path}`. One row family, because files and folders are one command. It always goes to the Recycle Bin and never maps to `Permanently`; `-f` is accepted as having no meaning, with a note. |
| shell | `cp`, `mv`, `ren` | `Copy`, `Move`, `Rename` |
| shell | `mkdir`, `md` | `Create folder` |
| shell | `cls` | `Clear` |
| shell | `grep -r`, `findstr /s`, `rg`, `Select-String`, `sls` | `Find "{Text}"` |
| shell | `find . -name {Pattern}` | `Find {Pattern}` |
| shell | `which`, `where {Program}` | `Find program {Program}` |
| shell | `nano`, `notepad {File}` | `Edit {File}` (runner-up `Run notepad`) |
| shell | `start {File}` | `Open {File}` |
| shell | `top`, `htop` | `Show usage` (AQ-98) |
| shell | `history` | `Show history` (runnable now, C9) |
| shell | `export NAME=value`, `$env:NAME="value"` | `Set NAME=value` (C7) |
| shell | `exit` | `Close` (runnable now, C9) |
| shell | `man {X}`, `{X} --help`, `-h`, `/?`, `Get-Help {X}` | `Help {X}` |
| teaching-only | `sudo`, `source`, `touch` | Explain and suggest, never run (AQ-80a, AQ-80g) |
| words | the word spellings in 9.6 | their one target |
| words | `Show changes`; kind spelling `log` under `Show` | `Status`; `Show commits` |
| panels | `Open settings`, `Open chat`, `Open files`, `Open git` ... one per panel kind; `Open panel {Panel}` | `Show settings`, `Show chat`, `Show files`, `Show repository` ... |

### 4.6 Completion

Status: serves R-011 (Accepted in design/requirements.md); sources by position and template placeholders Accepted (AQ-07, D-067); the positions below Accepted (D-075).

| Position | Sources |
| --- | --- |
| Command-word slot | The user's command words, each with a summary listing its kinds ("Delete: files and folders; branch, alias, history"). Then spellings with their target, library entries, history, and programs on PATH last. Commands not supported on this platform never appear (3.4). |
| After the command word | **Kind words first**, with summaries and a **safety badge** (`Delete history` shows Destructive). Then the plain readings' value completions and keywords. |
| Argument slot | For the chosen reading: the parameter's `IValueType.CompleteAsync` (paths relative to Here, branches, package ids, enum values), accepted special words, unused role and option words |
| After `Run <program>` | Program completion from data in packs; for `dotnet`, `--cli-schema` plus `dotnet complete` (structured-tools.md §2.6); otherwise paths. Fig-style specs (MIT) could be imported into packs later. |

- Every item has a description (fish's discoverability rule), in the user's words.
- Local sources answer synchronously within the keystroke budget; slow ones (git, NuGet) stream in
  and are cancelled by the next keystroke. Completion never waits on the network: NuGet answers
  from the local cache and global packages folder first (10.3).
- Completion inserts quotes when a value needs them.
- **Template ghost text:** once a command is chosen, unfilled required parameters appear as
  placeholders (`Delete branch ‹Name›`, `Copy src To ‹Destination›`); Tab moves between them.
  Library templates (D-018) use the same mechanism.

### 4.7 Syntax highlighting (R-019)

Status: serves R-019 (Accepted in design/requirements.md); token classes Accepted (AQ-07, D-067); every look is a theme token (D-056); the kind-word class Accepted (D-075).

The classifier runs on every keystroke from `ParseResult.Tokens`; there is no regex grammar.

| Token class | Example | Look (theme token) |
| --- | --- | --- |
| Command word | `Delete` | Accent |
| Kind word | `branch` | Keyword look, accent tint |
| Role, option, command keyword | `To`, `Overwrite`, `Up` | Keyword |
| Special word | `Here`, `Last` | Italic; tooltip shows the resolved value |
| Value: valid / invalid / not yet checked | `src`, `srcx` | Default / wavy underline with message / dimmed |
| Spelling text | `git status` | Dimmed, inline `→ Status` hint |
| Program | `npm` | Program colour |
| Error | Unknown word | Red underline with suggestions |

### 4.8 The interpretation strip

Status: Accepted (AQ-08, D-067); the reading names and default words beside renamed ones Accepted (D-075);
the reversibility words Accepted (D-078).

A one-to-three-line area under the input, updated on every keystroke. It never runs anything.

```
 C:\src › app ›  copy C:\templates\web tohere
 ▸ Copy · folder C:\templates\web · To Here (C:\src\app) · Modifies · Undoable · Preview
   Run program copy …   (runner-up)
```

It names the reading in the user's words (`▸ Delete · folder bin (C:\src\app\bin) · Modifies ·
Undoable · Preview`, `▸ Delete branch · feature · Modifies · Undoable · Preview`) with each bound value resolved
(`Here (C:\src\app)`, `Last (#12, 14 files)`), safety, reversibility for commands that change things
(`Undoable` or `Can't be undone`, D-078), preview availability, the
elevation shield, binding diagnostics at the token, kind hints and cross-word hints (4.1), the
teaching line for spellings, the argv chips of a `Run` tail, the runner-up (`folder build here:
Navigate build`, C10), and the hint "start the line with `?` to ask the assistant" when nothing
matches (D-063). When the user's words differ from the defaults, the strip, approval cards and
Destructive confirmations show the **defaults too**: the command word, the kind word and options
that raise safety (`Trash (default: Delete) bin Forever (default: Permanently)`). It also names
what a key will act on before it acts: the Ctrl+C target when the input has focus (AQ-77), the
`Undo` target (AQ-83), a block that `Run #n` will stop first (AQ-99), and why a line with shell
operators won't run as typed (AQ-78). This is the main defence against "easy to read, hard to
write".

### 4.9 The input editor (D-023)

| Feature | Design | Status |
| --- | --- | --- |
| Control | A real Avalonia text control, so IME and UI Automation come with it. The input line starts as a plain `TextBox` with inline highlighting, AQ-51's fallback. AvaloniaEdit (MIT) stays the candidate, shared with the Editor module (D-059): S-08 did not check it on Avalonia 12, so it is checked in CI, with its licence check (D-011), before the Editor work. | Accepted (AQ-51, D-067); plain `TextBox` first Accepted (D-083) |
| Keys | Arrows, Ctrl+arrows, Home/End, Shift selection, Ctrl+Z. No vi/emacs modes; keybindings come from the registry so keymaps stay possible. | Decided (D-023) |
| Enter / Shift+Enter | Enter runs or opens the chooser. Shift+Enter inserts a newline **within one command** (multi-line quoted values such as commit messages). | Decided (D-023); semantics Accepted (AQ-12, D-067) |
| Paste of several command lines | Not run as a sequence (D-047). The lines become a visible **queue**: line 1 in the input, each Enter fills the next one, one command per line. Also offered: save them as a Steps entry, and, from M3, `Create command ‹Name› From` the lines. | Accepted (AQ-12, D-067); queue and steps Accepted (AQ-79, D-069) |
| Ghost text | History first (prefix match, weighted by the same Here), then library. Accept with → (or Tab when no menu is open). There is no AI ghost text: the model is only called through `?` and explicit AI actions (D-063). | Decided (D-023) for history; no AI ghost text Accepted (AQ-68, D-067) |
| History keys | Up/Down when single-line with no menu: this Console first, then global. Ctrl+R opens history search in the palette component. The runner-up uses Alt+Down, so Down always means history; one generated key table (`Show shortcuts`) lists every input-editor key. | Accepted (AQ-43, D-067); key table Accepted (AQ-82, D-069) |
| Here chip | Breadcrumb left of the input; clicking a segment runs `Navigate <segment>` as a block. | Accepted (AQ-08, D-067) |
| `?` and unparsed text | A leading `?` sends the line to the AI, which fills the input; it never runs anything from here (D-063). Unparsed text without `?` opens the index chooser (4.3). | Decided (D-063); chooser Accepted (AQ-13, D-067) |

### 4.10 Stored forms (D-072)

Saved things store ids, not words (D-072). There are two **id forms** (C3):

- **Unbound:** `{ "id": "files.delete", "args": { "Targets": ["bin"] }, "options": { "Permanently": false } }`.
  Values are as written: relative paths, `Here`, `Last`, placeholders. Parameter names are C#
  property names, and values use the invariant `Format` (3.3).
- **Bound:** the same, plus the resolved values (absolute paths, resolved items, Here, the
  environment snapshot), as in AQ-84a.

Text is **rendered** from an id form in the user's current words whenever it's shown. Rendering
must round-trip: `ToCanonicalText` checks that `Parse(render)` yields the same form, and otherwise
adds the kind word, writes a Home path as `~\…` (quoted when needed: `Navigate "~\My Docs"`, or
`Navigate ~\src` while `.\Home\src` exists; D-079), quotes the value or uses `.\`. When no text parses
back, the result fails and the caller reports it; nothing is stored as text that reads differently (D-078). Fills for the AI's `?` and approval cards
always keep explicit kind words. Status: Decided (D-072: saved things store ids); the forms below
Accepted (D-075).

| Store | Form |
| --- | --- |
| History (5.7) | Typed text + unbound form + bound form + the spelling used. Up and Ctrl+R recall the **typed text**, or the unbound form rendered if the typed text no longer parses to the same id. Recall binds afresh (AQ-84). |
| My Library entries, Steps (10.2, AQ-79) | Unbound, with placeholders keyed by parameter name |
| Undo journal, `Run #n` replay, session restore, interrupted blocks | Bound (journal descriptions are rendered) |
| Keybindings (6.4) | `{ "key": "F5", "command": { "id": "project.build", "options": { "Configuration": "Release" } } }`, the full unbound form. A hand-written `"line"` is accepted, parsed with default and user words. |
| Named layouts and live panels (6.5) | Unbound for panels and refresh triggers ("command X finished" by id); bound for `Watch #n` |
| `policy.json` `allowedCommands` (8.4) | Command ids, so renaming never changes what auto-runs |
| `policy.json` `allowedRunPatterns` | Unchanged: program words, not vocabulary |
| Spellings with fixed arguments | Unbound |
| AI examples (OP-13), accepted proposals | Unbound; conversation prose stays text |
| Exported blocks (`.xtblocks`) | Cut: there are no `.xtblocks` files (D-087). The `BlockRecord` format stays for session restore (row above). |
| Cheat-sheet imports (AQ-95) | Cut: community cheat sheets are dropped (D-087). |
| Docs `[Example]`, script text lines, RPC `session/run` text, MCP | **Default words only**, which are a stable contract (C4, C8). Scripts can also call by id or class. Each docs example declares its expected id; XT0107 parses and binds it against a fixture Here, so it doesn't depend on the build machine's file system. |
