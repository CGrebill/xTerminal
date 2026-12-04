# Proposal: built-in documentation

> **Principle accepted (D-061); design Proposed.** First-class documentation inside xTerminal, for
> both the user and the AI. The pipeline (generation at build time for built-ins, indexing at load
> time for plugins, scripts, extensions, MCP tools and Vocabulary spellings,
> `IModuleBuilder.AddDocs`) is in `architecture/cross-cutting.md` §10.10. The build check for missing doc metadata is registry validation for
> built-ins now, analyzers when third-party loading ships (§9.6).

## One source, many views

Documentation is generated from the same metadata that drives the app, plus hand-written pages:

| Source | Becomes |
| --- | --- |
| Command metadata (id, default word, kind word, summary, parameters, safety, examples) | Command reference pages (one per id), `Help` output, tooltips, completion hints, AI tool schemas |
| Settings metadata (type, default, range, description) | Settings reference, settings-panel descriptions, JSON schema |
| Panel metadata | Panel reference, the "Add panel" picker |
| Keybindings, the Vocabulary (words and other spellings), theme tokens | Generated reference tables |
| Hand-written Markdown | Concepts, getting started, how-to guides, troubleshooting, "What's new" |
| Plugin metadata + plugin Markdown | Plugin pages, indexed automatically when the plugin is installed |

All of it ships with the app (offline) and always matches the installed version. The docs are
**in-app only**: no website (D-062).

## For the user

- **Docs panel:** search, rendered pages, cross-links. Each example has a **Try it** button that
  puts the command into the focused Console without running it.
- **F1 on anything:** a command in the input line, a setting, a panel, a result item, an error.
  It opens the matching page.
- **`Help <command>`** in a Console returns the page as a structured result: `Help Copy`,
  `Help Delete branch` (a kind word picks one reading; `Help Show` lists every kind of `Show`).
  `Help` alone shows the welcome page and hints.
- **Report a problem:** Help has a link that opens a pre-filled GitHub issue in the browser.
  Nothing is sent automatically (D-071).
- **Errors link to docs:** every error has an ID and a "Learn more" link.
- **Teaching spellings** (D-049, aliases in the Vocabulary, D-072) link to the real command's page.

## In the user's words (D-072)

Users can rename commands, kind words, options and roles in the Vocabulary
(`proposals/vocabulary.md`). The docs follow. Status: Proposed (D-070 spec).

- **Pages are per command id** and rendered at view time in the user's current words. A renamed
  command shows "default: Delete" next to the user's word.
- **Examples are stored in default words,** each with the command id it expects, and shown in
  the user's words. "Try it" inserts the user's words.
- **`Help` accepts any word:** the user's word, the default word or a spelling.
- **Search** over the docs finds a page by any of its words, spellings or search-only synonyms,
  and is re-indexed when the Vocabulary changes.

## For the AI

- Command schemas are the AI's primary reference. Docs are its secondary reference, retrieved
  on demand (`SearchDocs` tool) instead of stuffed into every prompt.
- The AI reads docs and examples in **default words**; its proposals are shown to the user in
  the user's words (`architecture/ai.md` §8.3).
- Retrieval starts with fast local keyword search (BM25-style). Embedding search can be added
  later if needed.
- The AI cites doc pages in its answers, and the citations are clickable.

## Keeping docs honest

- **Examples are tests:** every example in metadata and Markdown is parsed (and, where safe,
  run) in CI, so docs can't drift from behaviour. Each example declares the id it expects, and
  the check (XT0107) parses and binds it against a fixture Here, so it doesn't depend on the build
  machine's files: `Delete branch feature` must reach `git.delete-branch`.
- A command without a summary, parameter descriptions and at least one example fails the build
  (an analyzer), for built-ins and the plugin SDK template alike.
- AI-written script commands (D-050) must include the same doc metadata before they can be
  saved.
