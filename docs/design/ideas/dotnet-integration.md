# .NET integration ideas (brainstorm)

> **Historical brainstorm (pre-D-044).** Written when xTerminal was a terminal emulator. Wording
> like "inside the terminal" or "next to the shells" is outdated: see `architecture/external-programs.md` §7.8 and
> roadmap M2 for the current .NET plan. Q-041 is resolved.

> Brainstorm list for D-007. Nothing here is committed scope yet. The owner will rank these (Q-041).

## Project awareness
- Detect `.sln` / `.slnx` / `.csproj` / `global.json` in the current directory and show project
  context (name, target frameworks, SDK version) in the status bar.
- Quick actions for the detected project: build, run, test, watch, publish, clean.

## Smart `dotnet` CLI
- Completion for `dotnet` commands, options, project files and target frameworks (the SDK has
  built-in completion support to build on).
- NuGet package-name and version completion for `dotnet add package`.
- Template-name completion for `dotnet new`.

## Rich output
- Build errors and warnings (`file(line,col): error CS1234`) become clickable links that open
  the file in an editor, plus a collapsible error list.
- Test results summary (pass/fail counts, failed tests clickable), with edge pulse on completion.
- Exception stack traces are highlighted and their frames are clickable.
- `dotnet watch` status shown as a status effect (rebuilding, hot reload applied, rude edit).

## C# inside the terminal
- A C# REPL session type (Roslyn scripting), as a tab or pane next to the shells. Requires JIT,
  which D-005 keeps available.
- Custom commands written as C# scripts (`.csx` or file-based `dotnet run app.cs` style).
- C# as the extension and configuration language.

## AI with .NET context
- The assistant can explain compiler errors and failing tests, using the project and file context.
- Suggest `dotnet` commands from natural language.

## Diagnostics and tools
- Panes for `dotnet-counters` / `dotnet-trace` style live metrics of a running app.
- EF Core migrations helpers, user-secrets helpers.
- MSBuild binary log (`.binlog`) summary.

## Door left open for an IDE
- Embeddable terminal core library and terminal control (see D-007).
- Control API so an IDE can open a terminal, run a command and read structured results.
