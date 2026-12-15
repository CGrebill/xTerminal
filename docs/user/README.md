# xTerminal user guide

> **Planned.** This is the outline of the user wiki. Each milestone from M1 on ships the user docs
> for its own commands (`design/roadmap.md`). Nothing here describes a released build yet.

These pages are the source of the in-app **Docs** panel (D-061, D-066). They ship with the app,
match the installed version and work offline. There is no docs website (D-062); the Markdown is
also readable on GitHub. The in-app assistant reads the same pages when it answers.

## Concepts at a glance

xTerminal is a command environment for .NET developers on Windows 11. It is not a terminal and
does not run a shell. In a **Console** you type one word and its arguments (`Status`,
`Navigate src`, `Delete bin`). Each run becomes a numbered **block** (`#12`) of typed results:
files, commits, build errors, tests. Each result offers the commands that apply to it. Commands
work in **Here**, the Console's current folder. Familiar spellings still work and teach the new
word: `git status → Status`. You can rename any word in the **Vocabulary**. A line starting with
**`?`** asks the local assistant for a command, which it puts in the input for you. Commands that
change things can be previewed, and many can be undone. The assistant never changes anything
without your **approval**. Every surface is a **panel**: panels tile in one window (**Tiled**) or
float inside it. A desktop-wide **HUD** comes later (D-086).

## Outline

| Section | Pages (planned) |
| --- | --- |
| Getting started | Install; the first run and the welcome block; your first commands; coming from bash or PowerShell (a translation table) |
| Concepts | Console; blocks; Here; panels; Tiled and floating panels; the Vocabulary and other spellings (the `→` arrow); `?` and the assistant; approval, preview and undo; what xTerminal keeps; what the assistant can see |
| How-to guides | Files and folders; running programs (captured, or in a separate window); git; .NET build, test and packages; the Command Index and My Library; renaming words; changing settings (in Settings, with `Set`, or by asking the assistant, D-074); layouts and floating panels; looks (themes and Glass; D-086) |
| Troubleshooting | A program waits for input or needs a real console; captured output looks like it does in CI; plugins disabled after a crash (safe mode); reporting a problem (Help's **Report a problem** link opens a GitHub issue; nothing is sent automatically, D-071) |
| Reference | **Generated** from metadata at build time, never hand-written: commands, settings, panels, keys, theme tokens, errors and the Vocabulary (architecture §10.10) |

## Rules for these pages

- Write command examples in default words, one-word style. Each example declares the command id it
  expects; CI parses and binds every example (architecture §10.7, §10.10).
- The Docs panel shows examples in the user's own words and offers **Try it**, which puts the
  example into the Console input without running it.
- Use the glossary: Console, block, Here, separate window (architecture §1.2).
