# Proposal: the Vocabulary

> **Accepted in principle (D-072); design Proposed (D-070 spec).** Every command has a fixed
> internal id. The words people type are labels for those ids, kept in **one Vocabulary table**
> that users can edit. Aliases are no longer a separate system (D-064 superseded in part): every
> alias is an entry in a row's **other spellings** column. Teaching packs, pack switches and the
> `→` arrow are kept (D-049, D-064). This page replaces `proposals/aliases.md`.
>
> `architecture/language.md` §4.5 is the summary and wins where they differ. "Proposed (D-070 spec)" means
> the details of the one-word language (D-070) and the Vocabulary (D-072): the owner approves them
> as one spec. The word choices AQ-96 to AQ-100 and the word list (AQ-48) are Accepted (D-073,
> architecture §13.10 and §9.6).

## 1. What the Vocabulary is

A command is identified by its **id** (`files.delete`, `git.delete-branch`), never by its words.
Its id has the shape `<module>.<word>[-<kind>]` and never changes after the first release
(architecture §3.1). The Vocabulary maps words to ids:

- the **default word** of each command (one word, normally a verb, D-070) and its **kind word**
  if it has one (`Delete branch feature`);
- the **user's own word**, if they set one;
- **other spellings**: familiar forms (`git status`, `cd ..`, `ls`), shortcuts (`gs`) and
  synonyms (`Erase`), each leading to **one** command line;
- the **arrow** setting: whether `typed → Canonical` is shown when a spelling runs.

Kind, option and role words have rows too, so users can rename `branch`, `Overwrite` or `To`.

| Rule | Status |
| --- | --- |
| Completion, help, Docs and AI suggestions use the user's words | Decided (D-072) |
| Saved things store ids, not words, so they survive renames and show in the user's words (architecture §4.10) | Decided (D-072); forms Proposed (D-070 spec) |
| Default words are **always accepted** as a fallback, so lines copied from docs or GitHub work | Decided (D-072) |
| Renaming never changes behaviour or safety; collisions are refused or flagged when saving | Decided (D-072) |
| Vocabularies export and import; plugins ship their own | Decided (D-072) |
| The rows, layers, validation and UI below | Proposed (D-070 spec) |

## 2. Rows

| Row type | Key (fixed) | Default word | User's word | Other spellings | Arrow |
| --- | --- | --- | --- | --- | --- |
| Command | id, e.g. `git.delete-branch` | `Delete` (+ kind `branch`) | optional | patterns (`git branch -d {Branch}`), optionally with fixed `args` | Always, Until learned, Never, Inherit |
| Word spelling | head token → **command word** (all its readings) | n/a | n/a | `Erase` → `Delete` | Inherit or per row |
| Kind | `kind:branch` | `branch` | optional | single words (the other number is automatic) | n/a |
| Option | `option:Overwrite` | `Overwrite` | optional | single words | n/a |
| Role | `role:To` | `To` | optional (fused forms follow) | none | n/a |

- **Kind, option and role ids are their default words.** Renaming one renames it in every
  command that uses it, which is what a user means by "rename this word".
- **Special words** (`Here`, `Last` ...) and **command keywords** (`Up`, `All`) can't be renamed
  for now. D-072 lists commands, kinds, options and roles only.
- **Fixed-argument shortcuts** (`rel` → `Build Configuration Release`) are spellings with `args`
  on the `project.build` row. They are refused if `args` set an option that raises safety (8).
- **What `Rename command` changes:**
  - `Rename command <word> [kind] <new>` stores a user word **per id**.
  - With a kind (`Rename command Delete branch Prune`), it renames that one id.
  - With a bare word that has several readings (`Rename command Delete Trash`), it renames
    **every** id under that word together, and the preview lists them.
  - Renaming `Delete` to `Remove` is refused while `Remove` is the package word. The refusal
    says so, and suggests renaming the package command first.

## 3. Other spellings (what aliases were)

A spelling is a name that leads to **one command line**:

| Spelling | Becomes |
| --- | --- |
| `git status` | `Status` |
| `gs` | `Status` (a user spelling) |
| `rel` | `Build Configuration Release` (fixed arguments) |
| `cd` | `Navigate` (extra arguments pass through: `cd src` → `Navigate src`) |
| `Erase` | `Delete` (a word spelling: every reading of `Delete`) |

- **Arguments:** tokens after the matched part are appended to the expansion by default. A
  pattern can also place them with `{1}`, `{2}`, `{*}`; `{Name}` captures one value, and `flags`
  maps known flags to option words.
- **One command, no chains.** A spelling never expands to another spelling, so cycles are
  impossible. Several steps belong in a library **Steps** entry (AQ-79, accepted under D-069) or
  a script command (D-047).
- **Leftover tokens are never guessed or dropped.** If the expansion plus the extra tokens
  doesn't bind (`git status -sb`), the spelling doesn't apply and the program reading
  (`Run git status -sb`) runs, with the block naming the nearest descriptive command
  (architecture §4.3, §4.5).
- **No safety bypass.** The expansion goes through the normal parser, binder, preview and
  approval (D-012, D-050). A spelling for `Delete` still previews and asks like `Delete` does.
- **A single-token spelling never equals a command word** (default or user, case-insensitive).
  `copy`, `move`, `clear` and `set NAME=value` need no rows, because those lines already parse
  natively.
- **Multi-token patterns whose head is a command word** (`find . -name`, `export NAME=value`,
  `Show changes`, `Open settings`) are allowed. They apply only when the command reading fails,
  so they can never change what a valid default-word line does.
- **No shadowing.** AQ-10's exception for a user alias that hides a command is dropped: default
  words are always accepted (D-072), so a user spelling can't take a command word.
- **F1 on a spelling** opens its target's docs (D-061).
- **User-facing word:** keep **alias** in commands and the UI (`Create alias gs Status`, as in
  D-070). The Settings column is titled "Aliases (other spellings)".

### Packs

Spellings come in **packs**. Each pack can be switched on or off in Settings → Vocabulary:

| Pack | Source | Examples |
| --- | --- | --- |
| git spellings | Built-in | `git status`, `git commit -m`, `git checkout` |
| .NET CLI spellings | Built-in | `dotnet build`, `dotnet test`, `dotnet add package` |
| Shell spellings (Unix, cmd, PowerShell) | Built-in | `cd`, `ls`, `dir`, `cp`, `rm`, `mkdir` |
| Synonyms | Built-in | `Erase` → `Delete`, `Rerun` → `Run` (AQ-99), `Abort` → `Cancel` (AQ-96) (the word spellings in architecture §9.6) |
| Plugin and data packs | Plugins (D-030, D-032), data packs | whatever the pack defines |
| The user's own | The user | `gs`, `rel`, anything |

Precedence among spellings: **the user's > plugin and data packs > built-in packs**. Commands
always rank above every spelling (architecture §4.3).

### The arrow

When a spelling runs, the block header shows `gs → Status`, in the user's words. While you type,
the expansion appears as a quiet hint, so you see what will run before pressing Enter.

- **Per row, per pack, global:** a row's setting beats its pack's, which beats the global one.
  A user's spelling is its own row.
- **Defaults:** built-in packs and the user's spellings show the arrow (teaching, D-049).
- **Until learned:** an optional mode stops showing the arrow once the descriptive form has been
  typed 5 times (AQ-10).
- **Teaching never rewrites text under the user's fingers.** Ghost text may suggest the
  descriptive form.
- **Non-ReadOnly targets:** a spelling that targets a non-ReadOnly command can set its arrow to
  `never` only when the user typed it in Settings or with `Create alias`. Imported, pack and
  plugin spellings keep the arrow.

### Teaching rows

Each row points at an id; the arrow shows the user's word. Coverage follows a public
common-spellings list, checked by the registry test (AQ-80, accepted under D-069). Map the flags
people actually type, never full flag parity. Bundled single-letter flags (`-la`) are expanded,
and pack authors may mark flags as accepted with no meaning, with a visible note.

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
| shell | `history` | `Show history` (runnable now) |
| shell | `export NAME=value`, `$env:NAME="value"` | `Set NAME=value` |
| shell | `exit` | `Close` (runnable now) |
| shell | `man {X}`, `{X} --help`, `-h`, `/?`, `Get-Help {X}` | `Help {X}` |
| teaching-only | `sudo`, `source`, `touch` | Explain and suggest, never run (AQ-80a, AQ-80g) |
| words | the word spellings in architecture §9.6 | their one target |
| words | `Show changes`; kind spelling `log` under `Show` | `Status`; `Show commits` |
| panels | `Open settings`, `Open chat`, `Open files`, `Open git` ... one per panel kind; `Open panel {Panel}` | `Show settings`, `Show chat`, `Show files`, `Show repository` ... |

Teaching-only rows show a one-line explanation and suggested lines in the chooser, and never
run. Explicit rows cover Windows name clashes (`find . -name`), so a Unix spelling never silently
reaches the same-named Windows tool.

**Changed from the earlier alias design:**
- AQ-80b's separate `rm -r` and `rm` rows are one `rm` family to `Delete`.
- `history` and `exit` are runnable rows, not teaching-only (they amend AQ-80a).
- `export NAME=value` and `$env:` are ordinary pack rows. The old special translation rule in the
  grammar is gone, and `set NAME=value` parses natively as `Set`.
- AQ-10's shadow exception is dropped (3).
- The `Remove File` synonym is gone: `Remove notes.txt` gets a hint for `Delete notes.txt`.
- `Go`, `Make` and `Diff` aren't runnable synonyms, because they're program names. They're
  search-only now.

## 4. Layers and precedence

1. **Built-in defaults**, generated from descriptors at load, so no file can drift. Teaching and
   synonym packs ship as `app\defaults\vocabulary\*.jsonc` and are replaced on upgrade.
2. **Plugin and data-pack vocabularies:** `plugins\<id>\vocabulary.jsonc` and
   `packs\<id>\vocabulary.jsonc`. They set default words for **their own ids only**, and they can
   add spelling packs for any id. They never rename a built-in command or another plugin's
   command.
3. **User overrides:** `data\vocabulary.json`, which replaces `data\aliases.json`.

How the layers combine:
- **Names:** the user's word is shown when set. The default word is **always accepted** as well.
- **Spellings:** user > plugin and data packs > built-in packs. Packs can be switched on and off.
- **Arrows:** row > pack > global.

**Upgrades and clashes between sources:**
- **Built-in default words always win.** If an update adds a built-in word equal to a user word,
  a user spelling or a plugin word, the other row is **flagged**. It gets a notice and stays
  reachable by id, palette and chooser until the user renames it.
- **Two plugins declaring the same word or kind:** both stay typable, and the chooser opens.
  They are never resolved by load order, and neither goes dark.

## 5. Storage

The user layer is JSON with comments and trailing commas (D-019). It's hot-reloaded and written
through the comment-preserving patcher with the durability rules of architecture §10.2. Every
change is journaled, so `Undo` reverses a rename or an import.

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

Spellings with fixed arguments are stored as unbound id forms (architecture §4.10), so a rename
never spoils them.

## 6. How the parser and resolver use it

- **One immutable snapshot.** `IVocabulary` is rebuilt on any change (load, plugin load,
  settings edit, import) and swapped atomically. It holds:
  - `word → set of ids`, with user words, default words and word spellings kept apart for
    diagnostics;
  - the kind, option and role word maps per command word;
  - the compiled spelling patterns.
- **The first parse step** is a lookup in that snapshot (architecture §4.3). Lines in default
  words always resolve to the same ids, whatever the user has renamed (8 makes that hold).
- **Rendering** writes text from a stored id form in the user's current words, and checks that
  the text parses back to the same form; otherwise it adds the kind word, quotes the value or
  uses `.\` (architecture §4.10).

## 7. How renames reach every surface

| Surface | What it uses |
| --- | --- |
| Completion, highlighting, interpretation strip | The current snapshot |
| `Help`, `Help X` | Accepts any word; shows the user's word with "default: Delete" |
| Docs | Reference pages are generated per id and rendered at view time. Examples are stored in default words, checked at build (XT0107), and shown in the user's words; "Try it" inserts the user's words. |
| Search index, palette, Command Index | Re-indexed on a snapshot change; a search for any word, spelling or search-only synonym finds the row |
| AI | The model works in default words, with a short glossary of the user's renames (`line = branch`, `Changes = Status`). Every proposal is re-rendered in the user's words before it fills the input or reaches an approval card (architecture §8.3). |
| History, library, Steps, keybindings, layouts, blocks | Rendered from id forms (architecture §4.10), so no migration is needed |

Scripts, RPC, MCP and docs examples use **default words only**, which are a stable contract
(architecture §3.1). C# scripts can also call a command by id or class.

## 8. Validation

Run on save, import, plugin load and upgrade (analyzer XT0108 at registry validation).

| Check | Scope | On failure |
| --- | --- | --- |
| One command word + kind word, or one plain shape, reaches at most one id | The merged command-word group. The dispatch rules (architecture §4.2) are re-run on it: `git.delete-branch` can be renamed to `Prune`; `files.delete` can't be renamed to `Remove` (Word and Path plain readings would tie). | Refused, with the reason and a suggestion |
| No hub collisions | A user rename may not give a word that has kind words its **first** plain reading taking Path, Word or Text. It also may not give a word that has such a reading its **first** kind words. Built-in words that already have both (`Delete`, `Rename`) are unaffected. Example: renaming `files.list` to `Show` would make `Show tests` collide with `tests` folders. | Refused |
| The default-word fallback stays exact | Every default-word line resolves to the same id as with no user layer | Refused |
| Kind word unique, and not a role, option, special word or keyword | Each command word it appears under | Refused |
| Option word unique | Each command that uses it, against roles, kinds, keywords and special words | Refused |
| Role word | Global; not equal to any option or kind word anywhere | Refused |
| Single-token spelling never equals a command word (default or user) | Global. Multi-token patterns with a command-word head are allowed (3). | Refused (drops AQ-10's exception) |
| Word spelling not a common program name | **Word spellings only** (head → command word, all its readings): `go`, `make`, `diff`, `sort` ... Teaching-pack rows may match program names (`where`, `tree`, `more`). Each such row is an explicit pattern for one id, it shows the arrow, and `Run <program>` stays the runner-up. | Refused in built-in packs; warning for the user's own |
| Spellings may not raise safety | No spelling in any layer may set `args` or `flags` that raise to Destructive (AQ-80b, now every layer) | Refused |
| Reserved | `?`; tokens starting with `#`; `→` and `->`; special words; numbers; path-like or pattern tokens; anything with quotes, spaces or `=` | Refused |
| Plugin collisions | See 4: built-ins win; plugin vs plugin → chooser | Flagged, never resolved by load order |
| Program names in user words | A user word equal to a program on PATH (`git`) | Allowed with a warning: commands outrank programs, and `Run git` still works |

## 9. Safety

- **Renaming never changes behaviour or safety.** The policy store, the D-038 allowlist and the
  approval rules are all keyed by id. `policy.json`'s `allowedCommands` holds ids, so a rename
  never changes what auto-runs.
- **Disguise is shown, not hidden.** Approval cards, Destructive confirmations and the strip show
  the **default** command word, kind word and safety-raising options beside the user's whenever
  they differ: `Trash (default: Delete) bin Forever (default: Permanently)` (architecture §4.8).
- **Arrows on non-ReadOnly spellings** stay on unless the user typed the spelling themselves (3).
- **Import preview.** It lists every changed word. It lists **separately**, and asks to confirm,
  spellings that override an existing spelling or target a Modifies-or-worse command (an
  imported `ls` → `Delete *` can't slip through).
- **User-only commands.** `Rename command`, `Create alias`, `Delete alias` and
  `Import vocabulary` are user-only (architecture §3.4, XT0109), so the AI can't rename commands
  or create aliases. The AI always proposes the real command, not the spelling (D-063).

## 10. Export and import

- **`Export vocabulary <file>`** writes the user layer (names, word spellings, the user's
  spellings, pack settings) with a format version.
- **`Import vocabulary <file>`** (user-only) shows the preview diff (9), runs the full
  validation, and merges into the user layer. If the import is refused, nothing changes.
- **Packs:** shared spelling sets (a "PowerShell habits" pack) ship as data packs or plugins;
  imports are for personal vocabularies.
- **Backups:** `Export settings` includes `vocabulary.json` (architecture §10.2).

## 11. Settings and commands

**Settings → Vocabulary** replaces Settings → Aliases.
- **Tabs:** Commands, Words, Kinds, Options and roles, Packs.
- **Columns:** default word; your word (editable); Aliases (other spellings), as chips with pack
  badges that can be added and removed; arrow; safety badge; id (dim, copyable).
- **Toolbar:** search over every word and id, a "Changed only" filter, Reset row, Reset all,
  Import, Export.
- **Validation:** inline while typing; Save is disabled and the reason shown.
- **Typed equivalents:** `Rename command`, `Create alias`, `Delete alias`, `Show aliases`,
  `Export vocabulary`, `Import vocabulary`. Kinds, options and roles are renamed in Settings only
  (D-048).
- **Result action:** "Make alias…" on any block fills `Create alias ‹Name› <line>`.
- **Everywhere else:** spellings show in completion, the command palette and the Command Index,
  always with their target.

| Command | Example | Id |
| --- | --- | --- |
| `Create alias` | `Create alias gs Status` | `vocabulary.create-alias` |
| `Delete alias` | `Delete alias gs` | `vocabulary.delete-alias` |
| `Show aliases` | `Show aliases` | `vocabulary.show-aliases` |
| `Rename command` | `Rename command Status Changes`, `Rename command Delete branch Prune` | `vocabulary.rename-command` |
| `Export vocabulary`, `Import vocabulary` | `Export vocabulary my-words.json` | `vocabulary.export`, `vocabulary.import` |

Status: Accepted principle (D-072); the default command words (architecture §9.6) and the word
choices AQ-96 to AQ-100 are Accepted (D-073); everything else on this page apart from the rows
marked Decided in 1 is Proposed (D-070 spec).
