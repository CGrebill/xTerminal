# Proposal: built-in documentation

> **Principle accepted (D-061); design Proposed.** First-class documentation inside xTerminal, for
> both the user and the AI. The pipeline (generation at build time for built-ins, indexing at load
> time for plugins, scripts, extensions, MCP tools and aliases, `IModuleBuilder.AddDocs`) is in
> `architecture.md` §10.10. The build check for missing doc metadata is registry validation for
> built-ins now, analyzers when third-party loading ships (§9.6).

## One source, many views

Documentation is generated from the same metadata that drives the app, plus hand-written pages:

| Source | Becomes |
| --- | --- |
| Command metadata (name, summary, parameters, safety, examples, aliases) | Command reference pages, `Help` output, tooltips, completion hints, AI tool schemas |
| Settings metadata (type, default, range, description) | Settings reference, settings-panel descriptions, JSON schema |
| Panel metadata | Panel reference, the "Add panel" picker |
| Keybindings, aliases, theme tokens | Generated reference tables |
| Hand-written Markdown | Concepts, getting started, how-to guides, troubleshooting, "What's new" |
| Plugin metadata + plugin Markdown | Plugin pages, indexed automatically when the plugin is installed |

All of it ships with the app (offline) and always matches the installed version. The docs are
**in-app only**: no website (D-062).

## For the user

- **Docs panel:** search, rendered pages, cross-links. Each example has a **Try it** button that
  puts the command into the focused Console without running it.
- **F1 on anything:** a command in the input line, a setting, a panel, a result item, an error.
  It opens the matching page.
- **`Help <command>`** in a Console returns the page as a structured result. `Help` alone shows
  getting started.
- **Errors link to docs:** every error has an ID and a "Learn more" link.
- **Teaching aliases** (D-049) link to the real command's page.

## For the AI

- Command schemas are the AI's primary reference. Docs are its secondary reference, retrieved
  on demand (`SearchDocs` tool) instead of stuffed into every prompt.
- Retrieval starts with fast local keyword search (BM25-style). Embedding search can be added
  later if needed.
- The AI cites doc pages in its answers, and the citations are clickable.

## Keeping docs honest

- **Examples are tests:** every example in metadata and Markdown is parsed (and, where safe,
  run) in CI, so docs can't drift from behaviour.
- A command without a summary, parameter descriptions and at least one example fails the build
  (an analyzer), for built-ins and the plugin SDK template alike.
- AI-written script commands (D-050) must include the same doc metadata before they can be
  saved.
