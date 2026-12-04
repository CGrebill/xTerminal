# Proposal: harnessing the AI

> **Proposed.** How xTerminal gets reliable, useful behaviour from a small local model (Gemma 4 E2B,
> D-010) on modest hardware (4 GB VRAM). The guiding idea: **the model proposes, xTerminal disposes.**
> Deterministic code does everything it can; the model fills the fuzzy gaps; every model output
> is validated by the same machinery that validates the user's typing.
>
> **Note:** `architecture/ai.md` §8 refines this design and wins where they differ (AQ-30, accepted as
> recommended, D-067):
> five flat tools in which the AI writes command lines (§8.3) instead of one tool per command;
> a shortlist of at most 8 descriptors; approval cards with Approve / Edit / Deny; `?` exchanges
> recorded as history entries; no `ReadFile` tool (a read-only `View` through `run_command`
> if needed); `Create command ... With Assistant` instead of `New Command` (AQ-48). "Fix" is a
> label over `Explain` with the diagnostic and its source span, and "Summarise" moves to the
> backlog (AQ-91, accepted under D-069). `SearchDocs` stays the concept name for `search_docs`.
>
> **Commands are one word (D-070) and their words live in the Vocabulary (D-072).** For the AI
> this means (Accepted (D-075), architecture §8.3):
> - **Grammar per shortlisted id.** Each shortlisted command id becomes one alternative: its
>   command word, its kind word if it has one (then **required**), and its role, option and
>   keyword words. A line that binds to an id outside the shortlist (`Delete feature` binding
>   `files.delete` when only `git.delete-branch` was shortlisted) is a tool error, never an
>   approval card.
> - **The model works in default words.** The shortlist, help, docs, learned examples and the
>   grammar use default words only, and no spellings are sent. A one-line glossary of the user's
>   renames (`line = branch`, `Changes = Status`) is added to the prompt, so requests in the
>   user's words are understood. The evaluation suite runs once, in default words.
> - **The user sees their own words.** Every proposal is stored as an id form and re-rendered in
>   the user's words, with explicit kind words, before it fills the input (`?`) or reaches an
>   approval card. Code spans in chat prose that parse as command lines are re-rendered the same
>   way.
> - **Ties and hints.** The harness waits (with a timeout) for unknown existence checks before
>   classifying a result. A remaining tie comes back as a tool error listing the explicit forms
>   (`Run project app`, `Run program app`), and so do habit hints (`Add file.cs` → `Stage file.cs`;
>   `Run` on a test project → `Test`). Both count toward the 2 retries.
> - **User-only commands** (`Approve`, `Deny`, `Rename command`, `Create alias`, `Delete alias`,
>   `Import vocabulary`, `Trust ...`, `Install plugin`, `Uninstall plugin`, `Share`) are never in
>   the shortlist or grammar, and are refused if called anyway.
>
> **The AI can change settings (D-074).** It proposes `Set` lines, found through
> `search_commands` (still five tools), with a preview of old → new, approval and undo. Safety and
> trust settings are user-only. See §9 and architecture §8.3, §8.4 and §10.1.

## 1. Deterministic first

Many "smart" features need no model at all:
- completion, the Vocabulary's spellings (aliases), help and docs lookup,
- clickable errors,
- result actions,
- "did you mean" for typos (edit distance over the command index).

The model is used where language understanding is actually needed: natural language → command,
explaining errors, summarising output, writing script commands, answering questions.

## 2. The pipeline for "do something"

```mermaid
flowchart LR
    A[User request] --> B[Retrieve: top-N relevant commands from the index]
    B --> C[Model proposes a command call, constrained to valid JSON for those schemas]
    C --> D[Validate with the real parser and binder]
    D -->|invalid| C
    D --> E[Preview, for modifying commands]
    E --> F{Approval policy: safety metadata}
    F -->|safe| G[Run]
    F -->|needs approval| H[Approval card] --> G
    G --> I[Structured result goes back into context]
    I --> J{Done? step limit}
    J -->|no| B
```

Key techniques:
- **Small tool sets:** never show the model hundreds of commands. Retrieval picks the most
  relevant 5–15 command schemas per step.
- **Constrained decoding:** llama.cpp's grammar/JSON-schema support forces syntactically valid
  tool calls. The model can't produce a malformed command.
- **Real validation:** the proposed call goes through the same parser and binder as typed input.
  Errors are fed back for a bounded retry (e.g. 2 attempts).
- **Preview before approval** (D-050): the approval card shows what will actually happen.
- **Bounded loops:** a step limit and token budget per request. The user can always stop.

## 3. Context building

- Context comes from **structured blocks**, not raw text: command, status, and summarised result
  (counts, the first errors, key fields). Full results are fetched on demand with a tool.
- It defaults to the **focused Console** (D-058). Other Consoles, files or docs are added by
  reference or retrieval.
- A **token budget manager** decides what fits and summarises older blocks.
- **Secret redaction** runs before anything reaches the model (D-038).
- **Transparency:** the chat shows exactly what context the AI saw ("AI saw: 3 blocks, 1 file").

## 4. Performance on small hardware

- Reuse the KV cache for the fixed system prompt and tool preamble (prompt caching in llama.cpp).
- Load the model on demand and unload it when idle (D-022).
- Stream tokens to the UI. Explanations start appearing immediately.
- Keep prompts short. Instructions live in code paths, not paragraphs.

## 5. Script commands written by the AI (D-050)

The model writes C# against the command API. Then:
1. It's compiled with Roslyn, and compiler errors are fed back for a bounded fix loop.
2. The result opens in the Editor for review, with its doc metadata (D-061).
3. It's saved as a command only after approval, and runs under the normal safety and approval
   rules.

## 6. Quality: an evaluation harness

- A versioned suite of prompts with expected commands or outcomes ("delete the bin folders" →
  `Delete **\bin Preview`). The suite runs once, in default words.
- It runs nightly and whenever prompts, retrieval or the model change, and reports accuracy,
  invalid-call rate and latency.
- This is how model upgrades (E2B → E4B → newer) and prompt changes are judged, by evidence.

## 7. Backends and degradation

- The default is local LLamaSharp + Gemma 4 E2B (D-010) behind `IChatClient`.
- Other backends (Ollama, OpenAI-compatible, cloud endpoints with API keys) are **deferred**
  (D-062). `IChatClient` keeps the door open, so adding one later touches only the backend.
- No model downloaded, or too slow: AI features show what they need, and everything else works.

## 8. One harness, many surfaces

There is **one** AI harness: a single service in the core that owns the model, the pipeline
(§2), context building (§3), safety and approval, and the evaluation suite. Chat, fuzzy
commands and the other AI features are **surfaces** on top of it. They differ only in four
settings:

| Surface | Trigger | Where the answer appears | Steps | Memory |
| --- | --- | --- | --- | --- |
| **Fuzzy command** (Console) | Start the line with **`?`**, e.g. `? delete all the bin folders` (D-063) | The proposed command goes into the **input line**, as if you'd typed it, with a one-line explanation. You press Enter to run it. | One | None |
| **AI Chat** panel (D-058) | Typing in the chat | The conversation. Proposed commands appear as cards with Run / Edit / Preview; results stream back in | Several, with a step limit | Per conversation |
| **Inline actions** | `Explain #12`, "Explain this error", and "Fix" (Explain with the diagnostic and its source span, AQ-91) on a block or Problems item. "Summarise" is in the backlog. | A small popover next to the item, with "Continue in chat". A Fix answer may propose a command line through the normal approval card or the input line. | One | None |
| **Write a command** (D-050) | `Create command Tidy With Assistant "clean bin and obj"` / from chat | Editor, with a compile-and-fix loop (§5) | Several | Per task |

Why one harness:
- **Same rules everywhere.** Retrieval, constrained calls, validation, redaction, approval and
  the step limit are written once. A surface can't skip safety by accident.
- **One model in memory.** With 4 GB VRAM, there's one loaded model and one request queue.
  Interactive requests (a fuzzy command, an inline action) go ahead of a long chat turn, and
  background work comes last.
- **Surfaces hand off.** A fuzzy command or inline action has "Continue in chat", which opens a
  new chat conversation seeded with that exchange. Fuzzy commands are recorded in the Console's
  history and become blocks, so the chat can see them as context.
- **Fuzzy commands teach.** The fuzzy command never runs anything directly. It writes the real,
  self-descriptive command into your input line, in your own words (the same idea as the teaching
  spellings, D-049, D-072).
  You learn the syntax and keep full control. Over time you need the AI less.
- **One evaluation suite** covers every surface, because they all go through the same pipeline.
- **Plugins** get the same harness through the plugin API (D-032), rather than talking to the
  model directly.

## 9. Tools the AI gets

- Every command, as a tool with its schema and safety level, chosen per request by retrieval.
- `SearchDocs`, `GetBlockResult`, `ReadFile` (within limits), `ListCommands`.
- MCP servers (D-030), surfaced as more tools under the same approval policy.
- **Settings metadata** (D-074, D-056). The AI can change settings when asked ("make the glass
  less transparent", "use a bigger font"). It finds the setting by what it does, reads its type,
  range and description, and proposes a `Set` line.

In the architecture (§8.3) these become the five flat tools, and settings need no sixth one:
`search_commands` also returns settings (key, type, range or choices, current value,
description), and `get_help` takes a setting key. How a settings change works:

| Step | What happens | Status |
| --- | --- | --- |
| Find | `search_commands` matches the request against each setting's name, description and category. A hit is a `Set` row with the template `Set <key> <value>`. | Decided (D-074); details Accepted (D-075) |
| Write | The grammar allows only the shortlisted keys, and only the allowed choices for enum and boolean values. Out-of-range numbers fail at binding and come back as a tool error with the range. | Proposed |
| Approve | `Set` is Modifies, so the AI always asks. The card shows **old value → new value**; looks preview live while the card is open and revert on Deny. | Decided (D-074, D-012) |
| Undo | The old value is journaled; `Undo` puts it back. | Decided (D-074) |
| User-only | Safety and trust settings can't be changed by the AI: permissions and approval rules; trusted plugins, repositories and MCP servers; the Vocabulary; the AI's own access; the data folder and plugin paths. The control API settings stay user-only too (carried over from the earlier `Security` tag). The AI can explain them and open Settings at the key. | Decided (D-074); control API carried over; exact key list Proposed |
