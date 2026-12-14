# Spike LANG: the command language against real lines

Roadmap M0, Spike LANG (S-17). The report is
[docs/design/research/spikes/LANG.md](../../docs/design/research/spikes/LANG.md).

A small console app. It reads command lines and prints, for each one, how the M0 command
language (`src/XTerminal.Core/Language`) resolves it, then a summary. It uses Core's public API
only. The commands are the golden-test descriptors (`tests/XTerminal.Core.Tests/Language/TestCommands.cs`,
linked as source), and the Vocabulary is built from the golden-test spelling packs. Nothing runs:
the language never executes anything.

Throwaway code: never referenced by `src/`, never shipped, not in `xTerminal.slnx`.

## Run it

```powershell
$env:DOTNET_CLI_TELEMETRY_OPTOUT = 1
dotnet build spikes/LANG/LANG.csproj -c Release
dotnet run --project spikes/LANG -c Release -- spikes/LANG/samples/golden-app.txt
```

Or pipe lines in: `Get-Content lines.txt | dotnet run --project spikes/LANG -c Release`.

| Option | Meaning |
| --- | --- |
| `<file>...` | Read lines from these files. Without files, read stdin. |
| `--fixture <name>` | Resolve against a fixture of `LanguageGolden.json` (default `app`: Here is `C:\src\app`). |
| `--here <folder>` | Resolve against the real machine: real folders and files with `<folder>` as Here, real programs on PATH. Branches and packages aren't read; they count as unknown. The Console has no blocks, so `Last` names nothing. |
| `--user <file>` | A user Vocabulary layer, in the shape of `data\vocabulary.json` (architecture §4.5). |
| `--quiet` | Print only the summary. |

### Input format

- One command line per line. Empty lines are skipped, and so are lines starting with `//`.
- To score a line against the go bar, add a tab and the id you meant, for example
  `rm -rf bin<TAB>files.delete`. Use `none` when the line should not run anything.
- A labelled line is a hit when that id is the top candidate (Enter runs it or asks to confirm),
  or is among the chooser's first three choices. This is the go bar's test.

### Output

For each line:

- The line, and for labelled lines, hit or MISS.
- One of four results:
  - `runs`: the explicit form, id and safety. A Destructive line says "confirms".
  - `chooser`: the reason and the first three choices.
  - `diagnostic`: why nothing runs.
  - `ai`: a `?` line.
- The time to parse and classify the line.
- The interpretation strip, one `|` line per strip line.

The summary gives:

- How many lines fell into each of the four results, and how many have a top candidate.
- Chooser reasons.
- The hit rate for labelled lines.
- Parse and classify time: mean, p50, p95, p99 and max, plus how many lines took over 2 ms and
  which line was slowest. Every line is interpreted once to warm up before it is timed.

## What the owner runs

### 1. The private history corpus

Spike LANG (b) is the owner's own command history.

1. Redact it, then put it under `spikes/LANG/private/`. That folder is git-ignored and must never
   be committed.
2. Label at least a sample with the intended ids.
3. Run it against the real folder the lines were typed in, and keep the output in `private/` too:

```powershell
dotnet run --project spikes/LANG -c Release -- --here C:\src\myproject spikes/LANG/private/history.txt > spikes/LANG/private/history-out.txt
```

### 2. The 20-task writing test

The owner writes 20 everyday tasks with only completion and the strip to help (prior-art.md §4).
Completion doesn't exist yet (M1), so for now this spike stands in for the strip:

1. Write each task's line into `private/tasks.txt` with the intended id.
2. Run the spike and count the hits. The go bar is 18 of 20 unaided.

## Limits

- The commands are test fixtures that mirror the §4.4 examples. They are not the real built-ins,
  so lines for commands that don't exist yet (`Show stashes`, `Clean`) won't resolve.
- The `--here` caches are simple synchronous reads written for this spike. Core's real caches
  arrive with their modules.
- The numbers are only meaningful on the owner's machine (Windows 11). The report gives a
  container result as a first look.
