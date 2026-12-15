# Extending xTerminal

> **Planned.** This is the outline of the docs for extension authors. The design is in
> [architecture §9](../architecture/extensibility.md) and [§8.7](../architecture/ai.md) (MCP).
> Pack formats are documented in M1, script commands in M3, and plugins and the control API in M5
> (`design/roadmap.md`). Out-of-process extensions and MCP come after v1, with their docs (D-087).

These pages ship in the in-app Docs panel (D-066). There is no docs website (D-062).

## The layers

xTerminal has one command model. Built-in commands, plugins, script commands and out-of-process
extensions all add commands to the same registry, so they get completion, help, the palette and
the assistant for free. Layer numbers are D-030's.

| Layer | What you write | Can add | Isolation | Status |
| --- | --- | --- | --- | --- |
| 1. JSON packs | JSON files, no code | Themes, vocabularies and spelling packs, library packs, keybinding sets, program profiles, completion data for external programs, pulse rules, layouts, settings defaults | None needed; never code | Decided (D-030) |
| 2. Out-of-process extensions (`xtp/1`) | A program in any language, speaking JSON-RPC | Commands that return core result items, progress, prompts, pulses, notifications. No UI | Separate process | Decided (D-030); after v1 (D-087) |
| 3. In-process plugins | A .NET assembly against `XTerminal.Extensibility` | Everything a built-in module can do, including panels and views | None; full trust | Decided (D-032) |
| 4. Script commands | A `.cs` file in `data\commands\`, compiled with your installed .NET SDK (D-084) | Commands and spellings only | None; full trust | Decided (D-030, D-047, D-084) |
| MCP | An MCP server | Tools for the assistant (in), and xTerminal's tools for other AI clients (out) | Separate process | Decided (D-030); after v1 (D-087) |

The same `xtp/1` protocol is also the **control API** that lets an IDE or another program run
commands and read structured results (D-007, D-030). It is in v1 and off by default (D-087). The
planned C# editor app drives xTerminal this way (D-085).

## Outline

| Section | Pages (planned) |
| --- | --- |
| Overview | Which layer to choose; the command model; safety, approval and the user-only rules; naming rules (one word, kind words, ids) |
| JSON packs | Pack format and versioning; themes; **vocabulary packs** (default words for your own command ids, and other spellings with the `→` arrow); library packs; keybindings; program profiles; layouts |
| Script commands | Your first script command (`Create command`); the .NET SDK it needs (D-084); the API; banned APIs and why; compile errors; when to move to a plugin |
| In-process plugins | The plugin SDK (`XTerminal.Extensibility`, `.UI`); `IModule`; commands, value types, item types, views and panels; settings sections; docs pages (`AddDocs`); trust and the GPL-3.0 combined-work note; testing |
| Out-of-process extensions (after v1, D-087) | Manifest; `xtp/1` methods; permissions (`read`, `run`, `contribute`); versioning |
| Control API | Connecting to the control pipe; running commands in a Console; reading blocks and events |
| MCP (after v1, D-087) | Adding MCP servers for the assistant; the xTerminal MCP server |
| Reference | The plugin API, the `xtp/1` methods and JSON Schema, the analyzer rules XT0101-XT0109 and XT0201. Whether these are generated is not decided yet |

## Rules every extension follows

- Every command has a fixed id, a summary, parameter summaries and at least one example (D-061).
- Every command declares its safety. The assistant, RPC and MCP need approval for anything beyond
  trusted read-only commands (D-012, architecture §3.8).
- User-only commands and settings (approving, trusting, installing plugins, changing the
  Vocabulary, safety settings) are refused from the AI, RPC and MCP (architecture §3.4, D-074).
  Out-of-process extensions reach xTerminal through RPC, so they can't use them.
- A pack or plugin sets default words only for its own command ids. It can add spellings for any
  command, but never renames another command (`design/proposals/vocabulary.md` §4).
- Command words follow [architecture §9.6](../architecture/extensibility.md).
