# xTerminal architecture §8: AI subsystem

Part of the [xTerminal architecture](README.md) (index).

## 8. AI subsystem

### 8.1 Structure: one harness (D-004, D-008, D-010, D-058, D-062)

```mermaid
flowchart LR
    subgraph AIM["XTerminal.Ai: the one harness (D-062)"]
        FAC["IAssistant facade<br/>(chat, ? fuzzy command, Explain, write a command)"]
        Q["Request queue<br/>(interactive first, chat next, background last)"]
        CTX["Context builder<br/>(target Console + named Consoles)"]
        SL["Command shortlist<br/>(search index)"]
        TL["Tools: search_commands (also settings), get_help,<br/>search_docs, run_command, read_block (+ MCP tools)"]
        CS["Conversation store"]
        MM["Model manager"]
        MCPC["MCP client (after v1)"]
    end
    CHAT["IChatClient pipeline<br/>(logging, redaction middleware)"]
    LS["XTerminal.Ai.LlamaSharp<br/>Gemma 4 E2B-it GGUF (D-010)"]
    LANG["Language (M2)"]
    RUN["Runner (M3): policy, preview, approval"]
    FAC --> Q --> CTX --> CHAT
    FAC --> CS
    FAC --> SL
    CHAT --> TL
    TL -->|"command line"| LANG --> RUN
    MCPC --> TL
    CHAT --> LS
    MM --> LS
```

| Element | Design | Status |
| --- | --- | --- |
| One harness | AI Chat, `?` fuzzy commands, inline actions (Explain) and AI-written commands are surfaces on one harness: one pipeline, one safety path, one model and one request queue. Plugins reach it only through `IAssistant`. The queue's "background" tier holds only long work the user started (drafting a command with `Create command ... With Assistant`); nothing enters the queue without a user action (D-063). | Decided (D-062); queue tiers Accepted (AQ-30, D-067) |
| Backend seam | `Microsoft.Extensions.AI.IChatClient`; LLamaSharp + Gemma 4 E2B-it GGUF is the only backend for now. Other backends (Ollama, OpenAI-compatible, cloud) are deferred; the seam keeps the door open. | Decided (D-010, D-062) |
| Backend capabilities | What `IChatClient` lacks lives on an app-level `IAssistantBackend`: constrained completion with a per-request grammar (`SupportsGrammar`, `CompleteConstrainedAsync`), load, unload, offload choice. | Accepted (AQ-30, D-067) |
| Placement | In-process for v1, backend assembly loaded lazily; the seam keeps a sidecar process possible if crashes or memory pressure appear. | Accepted (AQ-30, D-067) |
| GPU engine | The AI's Vulkan engine (about 55 MB) is an optional installer component. Without it the assistant runs on the CPU engine. Its size is stated in the installer and the release notes (10.8). | Accepted (D-086) |
| Model manager | **User-supplied GGUF files (D-077).** xTerminal ships no model and downloads none. The user adds one or more `.gguf` files: on first run (the welcome block offers "Choose a model file…" or "Skip"), in Settings → Assistant → Models, or with `Install assistant <file.gguf>`. Files are **used in place** by default (they're large); "Copy into the data folder" (`data\models`, D-040) is an option. Each entry: display name (from GGUF metadata), path, size, architecture and quantisation, context length, a RAM/VRAM fit estimate from the file size and detected VRAM, per-model offload (auto: Vulkan / partial / CPU, with an override; Vulkan only when the optional GPU engine is installed, D-086) and context-size settings. **One model is active** at a time (4 GB VRAM); switching unloads the old one. Removing a model unregisters it (and deletes the copy only if xTerminal made it). A moved or missing file shows "Missing" with a **Locate** action. The chat template comes from the GGUF metadata; vision projector files are ignored. Models outside the tested list are marked "not tested with xTerminal", and `Test assistant` runs the quick eval set (ai-harness §6) on the active model and shows its accuracy and speed. A "Get a model" link in the docs and the welcome block opens the recommended model's page in the browser (Gemma 4 E2B-it, D-010); there is no in-app downloader. Load on first use, unload after idle (D-022). "Disable AI" switch. Model settings are user-only (D-074). | Decided (D-010, D-040, D-077) |
| Graceful degradation | No model or weak hardware: every AI surface shows "Set up the assistant"; nothing else changes (D-004). The index chooser (4.3) works without a model. A `?` line with no model ready opens the index chooser for the text after `?`, with "Set up the assistant" (or, before M3, "not in this version") as the last row, so the advertised hint never dead-ends; no model call is involved (D-063). | Decided (D-004); `?` fallback Accepted (AQ-13, D-067) |
| Chat | **One shared AI Chat panel** with several conversations (new, history) (D-058). Conversations live in an app-level `IConversationStore` (list, new, open), each recording the Consoles it referenced; persisted under `data\ai\conversations\` with the history redaction rules. Retention and restore details: AQ-54. | Decided (D-058); store and persistence Accepted (AQ-54, D-067) |

### 8.2 Context from structured blocks

D-008's "read the visible screen and the scrollback" becomes "read the Console's blocks" (AQ-47).

| Rule | Detail | Status |
| --- | --- | --- |
| Scope | The target Console (the focused or last-focused one, fixed when a turn starts), plus Consoles named in the conversation ("in the Logs console...") and blocks the user shares explicitly. A `Clear` marks where the default context of that Console starts; blocks shared or named explicitly still count (AQ-84). | Decided (D-038, D-058); clear boundary Accepted (AQ-84, D-069) |
| Session facts | Here, git branch, detected project and SDK | Accepted (AQ-30, D-067) |
| Per block | Canonical command, Here, state, duration, summary, item counts by type, first N items as compact JSON from the item schema, **all** `ErrorItem`, `Diagnostic` and `PlannedChange` items, captured text tail-truncated. Full results are fetched on demand with `read_block`. | Accepted (AQ-30, D-067) |
| Budget | Newest blocks first; older blocks reduced to one line. Small prompts for a small model. The chat shows what the AI saw ("3 blocks from app, 1 from Logs"); a `?` proposal shows the same as a "used: Here, #12-#14" line, clickable to the redacted context (AQ-90). | Accepted (AQ-30, D-067); `?` line Accepted (AQ-90, D-069) |
| Redaction | `Secret`/`[Sensitive]` values, anything typed into a program's stdin and secret prompt answers never enter context; a redaction middleware strips token-like strings before inference. | Decided (D-038); patterns Accepted (AQ-50, D-067) |

### 8.3 Commands as tools, sized for a ~2B model

A 2B model can't hold hundreds of tool schemas, and llama.cpp converts only a flat subset of JSON
Schema to grammars (no nested `$ref`, no `anyOf` with `properties`, no number bounds; prior-art.md
§4). So the assistant gets **five flat tools** and acts by **writing command lines in xTerminal's
own syntax**. Status: Accepted (AQ-30, D-067), which also reconciles this with the
per-command calls sketched in `design/proposals/ai-harness.md`.

| Tool | Input | Output |
| --- | --- | --- |
| `search_commands` | `query: string` | Top ≤ 8 descriptors from the search index (commands, library, settings), in default words: template, summary, safety, one example. A setting comes back as a `Set` row (below). |
| `get_help` | `command: string` | Generated help for one command, with examples, or for one setting key (its full description, type, range and current value) |
| `search_docs` | `query: string` | Top doc passages with page ids, which the answer cites as clickable links (D-061) |
| `run_command` | `commandLine: string` | The block summary (section 8.2), after the approval policy |
| `read_block` | `blockId: string` | A block summary, or more items of it |

- **The loop is the harness's own, not MEAI function invocation.** Each step, the orchestrator asks
  the model for exactly one JSON action `{ "tool": ..., "argument": ... }`, constrained by a grammar
  generated for that request through `IAssistantBackend.CompleteConstrainedAsync`. Whether
  LLamaSharp's `IChatClient` adapter emits tool calls for Gemma 4 at all is checked by spike S-10,
  but the design doesn't depend on it.
- **A grammar alternative per shortlisted id.** Inside the grammar, `run_command`'s argument is
  one of the shortlisted ids: its command word; its kind word if it has one, which is then
  **required**, optional kinds included; that command's role, option and keyword words; and
  values, with shape patterns where a shape has one (BlockRef `#\d+`, quoted text, numbers with
  units), otherwise free strings. A plain reading appears only if its own id was shortlisted, and a
  line that binds to an id outside the shortlist (`Delete feature` binding `files.delete` when only
  `git.delete-branch` was shortlisted) is a **tool error**, never an approval card. User-only
  commands (3.4) are never in the shortlist or grammar, and are refused if called anyway.
- **The model works in default words** (C13). The shortlist, `get_help`, `search_docs`, OP-13
  examples and the grammar use default words only, and no spellings are sent. A one-line
  **glossary of the user's renames** (`line = branch`, `Changes = Status`) is added to the prompt,
  so requests phrased in the user's words are understood. The eval set runs once, in default
  words.
- **The user sees their own words** (D-072). Every proposal is re-rendered from its unbound id
  form in the user's words, with explicit kind words (4.10), before it fills the input (`?`) or
  appears on an approval card; this keeps D-063's "propose the real command, not the alias". In
  chat prose, code spans that parse as command lines are re-rendered the same way.
- `run_command`'s argument goes through the **same language and runner** as typed input:
  candidates, binding diagnostics, safety, preview, approval, history, teaching, undo, with
  invoker = AI. There is no second execution path to secure.
- A binding error is returned to the model as a tool error with the diagnostics, so it can fix the
  line (up to 2 retries) before anything reaches the user. A step limit and token budget bound
  every request. The harness waits for unknown existence checks, with a timeout, before
  classifying a result; a remaining tie comes back as a tool error listing the explicit forms
  (4.3), and the cross-word hints of 4.1 come back the same way (`Add file.cs` → `Stage file.cs`;
  `Run` on a test project → `Test`). Both count toward the 2 retries.
- **Changing settings (D-074).** "Make the glass less transparent" or "use a bigger font" is
  handled like any other request; there is no separate settings tool, so the count stays at five.
  - **Finding the setting.** The settings registry (10.1) already feeds the search index, so
    `search_commands` finds settings by what they do: it matches the request against each
    setting's name, description and category, the same rows the palette shows. A setting hit is a
    `Set` row: key, type, range or allowed values, default, current value, a one-line
    description, whether it previews live, and the template `Set <key> <value>`. Setting rows and
    command rows share the limit of 8.
  - **Writing the line.** A shortlisted setting adds a `Set` alternative to the grammar: the key
    is one of the shortlisted keys; a value with fixed choices (an enum, a boolean, a theme name)
    is one of those choices; other values use their shape pattern or a free string. The grammar
    can't hold number bounds, so a value out of range is a binding error, returned as a tool
    error with the allowed range (it counts toward the 2 retries).
  - **User-only settings** (10.1) come back with a "user-only" mark and are left out of the
    grammar. The assistant can explain them and offer to open the Settings panel at that key,
    but a `Set` on one is refused.
  - The `Set` line then runs through the normal path: preview, approval and undo (8.4).
- Status: the five tools and one execution path Accepted (AQ-30, D-067); the per-id grammar,
  default-word prompting and re-rendering Accepted (D-075, C13); settings through
  `search_commands` and `Set` Decided (D-074), details Accepted (D-075).

**Per-command schemas still exist.** One exporter turns any descriptor into a flat schema (one
property per parameter: string with description, `enum`, `number`/`integer`, `boolean` for option
flags; domain values as strings parsed by their value type). It is used by the MCP server (after v1, D-087), by
`registry/query` over RPC and by generated docs, keyed by id with parameter names as properties.
Every per-command call from those clients becomes an unbound id form (4.10) and runs through the
same path.

### 8.4 Safety, approval and preview-before-approve (D-012, D-038, D-050, D-052)

```mermaid
flowchart TB
    S["BoundCommand from the AI"] --> E{"Effective safety = max(static,<br/>classifier, profile patterns for Run)"}
    E -->|"Destructive or Elevated"| ASK["Preview (strongest fidelity),<br/>then always ask"]
    E -->|Modifies| ASKP["Preview, then ask"]
    E -->|ReadOnly| PROV{"Provenance trusted?<br/>(Core, BuiltIn, or a plugin / script /<br/>extension the user marked trusted)"}
    PROV -->|no| ASK2["Preview, then ask"]
    PROV -->|yes| AL{"Allowed by the policy store?"}
    AL -->|yes| AUTO["Run without asking"]
    AL -->|no| ASK3["Preview, then ask"]
```

**One policy store.** Everything that decides "may this run without asking" lives in
`data\policy.json` (schema-backed, one Settings page and `Show permissions`), written only
through `ISafetyPolicy.Grant(...)`, which refuses Destructive and Elevated and which the AI can't
call. `programs.json` keeps only the shipped classification (`readOnly`, `denyArgs`,
`destructive`), never user grants.

| Section of `policy.json` | Holds |
| --- | --- |
| `trustedSources` | Plugins, scripts and extensions the user marked trusted (`Trust plugin X`, `Trust command Y`) |
| `allowedCommands` | The D-038 allowlist: the implicit rule "every trusted `ReadOnly` command" plus explicit user exceptions (removals and additions), keyed by command id, so renaming never changes what auto-runs (4.10) |
| `allowedRunPatterns` | Read-only `Run` patterns added by "Always allow" |
| `allowedMcpTools` | MCP tools allowed to run without asking (8.7) |
| `peerGrants` | Per-peer RPC permissions (9.4) |

| Rule | Status |
| --- | --- |
| The D-038 allowlist is the rule "trusted ReadOnly" plus user exceptions, user-editable. Built-in read-only commands added by an update follow the rule, and `Show updates` lists newly auto-runnable commands; they are auto-allowed by the rule (AQ-32, D-067). For `Run <program>`, profile `readOnly` patterns (argument-aware through `denyArgs`) count as allowed and `destructive` patterns force "always ask"; an unmatched external counts as Modifies. | Decided (D-038); rule form Accepted (AQ-32, D-067) |
| **Provenance floor:** self-declared safety of plugins, scripts, extensions and especially AI-written scripts is not trusted for auto-run until the user marks that source trusted. | Accepted (AQ-32, D-067) |
| **Preview before approval (D-050):** every approval card, in the block and in the AI Chat, shows the command text as the user would type it, in the user's words with explicit kind words and the default words beside any renamed ones (4.8), each resolved argument (as in the strip), effective safety with the reason, and the preview at the best fidelity available, labelled per provenance (3.5). `AttentionNeeded` fires. Approve / Edit (opens the text in the input editor) / Deny. | Decided (D-050, D-012) |
| Just before an approved run, the preview digest is checked again; a difference re-asks (3.5). | Accepted (AQ-05, D-067) |
| The card can add a **read-only** `Run` pattern ("Always allow `git log *`"), checked against `denyArgs` so it can't cover `git log --output=x`. Pre-approving `Modifies` commands for the AI would amend D-012 and is **not** offered. | Decided (D-012); Accepted (AQ-31, D-067) |
| Destructive and elevated commands can never be allowlisted. | Decided (D-012, D-038, D-052) |
| Prompts raised during an AI run go to the user, never to the model. | Accepted (AQ-06, D-067) |
| **Settings changed by the AI (D-074).** A `Set` from the AI is Modifies, so it always asks (pre-approving Modifies isn't offered, AQ-31). Its preview is Exact (3.5): the card shows each key with **old value → new value**. A setting with the live-preview flag (looks: glass, colours, fonts, sizes) is applied to a temporary snapshot while the card is open and dropped on Deny, so the user sees the change before approving. The old value is journaled, so `Undo` (or Undo on the block) puts it back. **User-only settings** (10.1) are refused at binding for the AI, whatever the approval. A `?` request ("? bigger font") fills the input with the `Set` line, with `Preview` appended (AQ-90); the user's Enter is the approval. | Decided (D-074); details Accepted (D-075) |

### 8.5 Assistant surfaces

All surfaces are on the one harness (D-062) and follow `design/proposals/ai-harness.md` §8 (Proposed).
`?` is the only **free-text** trigger in the input line (D-063). Named AI commands and result
actions (`Explain #n`, `Create command ... With Assistant`) are explicit, user-initiated
invocations of the surfaces D-062 lists, not automatic calls; this reading is recorded as a wording
clarification in 11.3 (AQ-47).

| Surface | Trigger | Behaviour | Memory | Status |
| --- | --- | --- | --- | --- |
| Fuzzy command | A Console line starting with `?` (D-063); the only trigger, no hotkey, never automatic | The AI **fills the input** with a proposed command and a one-line rationale; the strip interprets it; you press Enter or edit. You see and learn the real command. Logged in the Console's history. A Modifies proposal with an Exact or Described preview gets `Preview` appended by the harness, and the rationale names the safety (AQ-90). | None; "Continue in chat" starts a new conversation seeded with the exchange | Decided (D-063) |
| AI Chat panel | Typing in the one shared chat (D-058) | Conversation with tool use over the target Console and named Consoles. Proposed commands appear as approval cards; executed ones become real blocks in the target Console, badged "by assistant". | Per conversation | Decided (D-058) |
| Inline actions | `Explain #n`, Explain on an `ErrorItem`, `Diagnostic` or `TestResult` (D-008, D-009); user-initiated actions. "Ask AI to fix" on a `Diagnostic` is Explain with its source span, whose answer may propose a command line through the normal approval card or the input line (AQ-91) | A small popover next to the item, with "Continue in chat" | None | Decided (D-008); popover Accepted (AQ-30, D-067); Fix Accepted (AQ-91, D-069) |
| Write a command | `Create command <Name> With Assistant "description"`, or from the chat | Section 8.6 | Per task | Decided (D-050); name Accepted (AQ-48, D-067); one-word form Accepted (D-075) |
| Ghost text | None from the model: it is only called through `?` and explicit AI actions (D-063); history and library ghost text stay (4.9) | n/a | n/a | No AI ghost text: Accepted (AQ-68, D-067) |

### 8.6 AI-written script commands (D-050)

```mermaid
sequenceDiagram
    participant U as User
    participant A as Assistant
    participant S as Scripting (installed .NET SDK, D-084)
    participant E as Editor (review)
    U->>A: Create command Tidy With Assistant "clean bin and obj under a folder"
    A->>A: shortlist APIs; draft C# against XTerminal.Extensibility (template + API summary + doc metadata)
    A->>S: compile with the banned-API analyzer (diagnostics only, nothing loaded)
    S-->>A: diagnostics (up to 3 fix rounds)
    A->>E: source + descriptor card (name, parameters, declared safety, examples, warnings)
    U->>E: review, edit, Approve
    E->>S: save to data\commands\ai\Tidy.cs, compile, validate docs, load (provenance AiScript)
    S-->>U: block "New command: Tidy" + Help + Try with Preview
```

Declared safety in a script **can't be verified**: the banned-API check (9.3) makes accidental
direct writes a compile error, but in-process C# can still do anything through reflection. A
script must carry the same doc metadata as any command (summary, parameter summaries, at least one
example) before it can be saved (D-061). AI-written commands start untrusted: whenever the AI wants
to run one, it asks, whatever the declared safety, until the user marks it trusted, and the
approval card shows the source. Status: Accepted (AQ-32, D-067).

AI-written commands compile like every script command, with the user's installed .NET SDK. Without
an SDK they are unavailable and xTerminal says why (D-084).

### 8.7 MCP (D-030)

MCP in (the assistant using MCP servers' tools) and MCP out (other AIs using xTerminal's commands)
come **after v1** (D-087, superseding D-030's "first version" for MCP). The design below stands for
then.

| Direction | Design | Status |
| --- | --- | --- |
| Client | Configured servers (`settings.json` → `mcp.servers`). Each tool is registered as a descriptor `mcp.<server>.<tool>` with `Typable = false`, offered to the assistant only (its name doesn't follow D-045), and runs through the normal runner: a block "assistant used *tool* from *server*", history, Activity, policy. A call always asks, except a tool that declares `readOnlyHint`, comes from a server the user marked trusted, and is in `allowedMcpTools`. A tool with `destructiveHint` always asks, even if allowed (D-012, D-038). Broader allowlisting would amend D-012 and is not offered (AQ-31). | Decided (D-030, D-012); policy Accepted (AQ-33, D-067); after v1 (D-087) |
| Server | `xterminal-bridge mcp` bridges stdio to the control pipe and exposes the five tools (and optionally per-command schemas) with invoker = MCP client, under the same policy and RPC permissions. Off by default. | Decided (D-030); default Accepted (AQ-33, D-067); after v1 (D-087) |
| SDK | The MCP SDK must pass a licence check under D-011. | Decided (D-011) |
