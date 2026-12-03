# Proposal: harnessing the AI

> **Proposed.** How xTerminal gets reliable, useful behaviour from a small local model (Gemma 4 E2B,
> D-010) on modest hardware (4 GB VRAM). The guiding idea: **the model proposes, xTerminal disposes.**
> Deterministic code does everything it can; the model fills the fuzzy gaps; every model output
> is validated by the same machinery that validates the user's typing.

## 1. Deterministic first

Many "smart" features need no model at all:
- completion, aliases, help and docs lookup,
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
  `Delete Folder` ×N with Preview).
- It runs nightly and whenever prompts, retrieval or the model change, and reports accuracy,
  invalid-call rate and latency.
- This is how model upgrades (E2B → E4B → newer) and prompt changes are judged, by evidence.

## 7. Backends and degradation

- The default is local LLamaSharp + Gemma 4 E2B (D-010) behind `IChatClient`.
- Optional: Ollama or any OpenAI-compatible endpoint (local or remote) for bigger models.
  Off by default, privacy first. **Open:** allow cloud endpoints with API keys?
- No model downloaded, or too slow: AI features show what they need, and everything else works.

## 8. Tools the AI gets

- Every command, as a tool with its schema and safety level, chosen per request by retrieval.
- `SearchDocs`, `GetBlockResult`, `ReadFile` (within limits), `ListCommands`.
- MCP servers (D-030), surfaced as more tools under the same approval policy.
