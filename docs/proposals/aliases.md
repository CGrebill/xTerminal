# Proposal: aliases

> **Accepted in principle (D-064); details Proposed.** Aliases are modular data. Built-in
> teaching aliases, plugin aliases and the user's own aliases all work and display the same way.

## What an alias is

An alias is a name that expands to **one command line**:

| Alias | Expands to |
| --- | --- |
| `git status` | `Show Changes` |
| `gs` | `Show Changes` |
| `rel` | `Build Project Configuration Release` (fixed arguments) |
| `cd` | `Navigate` (any extra arguments pass through: `cd src` → `Navigate src`) |

Arguments after the alias are appended to the expansion by default. An expansion can also place
them explicitly with `{1}`, `{2}`, `{*}`.

Aliases are deliberately limited to one command. Several steps belong in the Command Library
(D-018) or a script command (D-047), not in aliases (D-048). Library entries are single command
templates today; whether the library gets a **Steps** entry kind is AQ-79 (`architecture.md`
§13.9).

Leftover tokens are never guessed or dropped: if the expansion plus the extra tokens doesn't
bind (`git status -sb`), the alias doesn't apply and the program reading runs, with the block
naming the nearest descriptive command (`architecture.md` §4.5, AQ-10).

Proposed (AQ-80): when a familiar spelling needs a different command, the pack uses a separate match row rather
than a flag map: `rm -r {Path}` → `Delete Folder {Path}` (Recycle Bin), `rm {Path}` →
`Delete File {Path}`. A pack row never maps to a Destructive option. Habits with no single
command (`sudo`, `export`, `source`) get teaching-only entries that explain and suggest but never
run. Coverage follows a public common-spellings list (AQ-80).

## Packs and precedence

Aliases come in **packs**. Each pack can be switched on or off in Settings → Aliases:

| Pack | Source | Examples |
| --- | --- | --- |
| Git spellings | Built-in | `git status`, `git commit -m`, `git checkout` |
| .NET CLI spellings | Built-in | `dotnet build`, `dotnet test`, `dotnet add package` |
| Unix / Windows shell spellings | Built-in | `cd`, `ls`, `dir`, `cp`, `rm`, `mkdir` |
| Plugin packs | Plugins (D-030, D-032) | whatever the plugin defines |
| **My Aliases** | The user | `gs`, `rel`, anything |

Precedence: **My Aliases > plugin packs > built-in packs**. A user alias can override a built-in
one. Commands rank above all aliases, except a My Aliases entry confirmed as shadowing a command
(see Rules; `architecture.md` §4.3, AQ-10).

## The arrow

When an alias runs, the block header shows `gs → Show Changes`. While you type, the expansion
appears as a quiet hint, so you see what will run before pressing Enter.

- **Per alias:** "Show arrow" on or off. Some users want `gs` to show its target, others want it
  silent.
- **Per pack:** a default for the whole pack.
- **Global:** a setting for all aliases. The built-in packs default to showing the arrow
  (teaching, D-049). User aliases also default to showing it, and can be turned off.

## Creating and managing aliases

- In a Console: `New Alias gs "Show Changes"`, `Remove Alias gs`, `Show Aliases`.
- **Result action** on any block: "Make alias…" pre-fills the command.
- **Settings → Aliases:** table with search, packs, per-alias toggles, conflict warnings.
- Stored in `data/aliases.json` (JSON with comments, D-019). Export and import together with the
  Command Library (D-018).
- They show in completion, the command palette and the Command Index (My Library tab), always
  with their target. F1 on an alias opens the target command's docs (D-061).

## Rules

- **No safety bypass:** the expansion goes through the normal parser, binder, preview and
  approval (D-012, D-050). An alias for `Delete Folder` still asks.
- **Shadowing:** an alias that hides a real command name needs explicit confirmation and shows
  a warning marker.
- **No chains:** an alias can't expand to another alias. Cycles are impossible by construction.
- **The AI** reads aliases as data: it can suggest one ("you run this often: make it an alias?"),
  but it always proposes the real command, not the alias (D-063).
