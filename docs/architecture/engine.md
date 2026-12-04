# xTerminal architecture §5: Execution engine

Part of the [xTerminal architecture](README.md) (index).

## 5. Execution engine

### 5.1 Objects

```mermaid
flowchart TB
    APPS["AppState (one per process)"] --> LAY["Layout model (D-055)"]
    LAY --> P1["Console panels"]
    LAY --> P2["Other panels (AI Chat, Git, Problems, Activity, ...)"]
    P1 --> S["Session: name, Here, navigation stack,<br/>environment overlay, Last"]
    S --> B["Blocks: BoundCommand, state, items (ResultBuffer),<br/>invoker, Here snapshot"]
    APPS --> RUN["CommandRunner"]
    APPS --> ACT["Activity feed (all sessions)"]
    APPS --> CONV["Conversation store (AI Chat, D-058)"]
    APPS --> J["UndoJournal (app-wide)"]
    APPS --> H["HistoryStore (app-wide)"]
    APPS --> LK["ResourceLocks"]
    APPS --> ST["Status stream"]
    APPS --> FT["Focus tracker"]
```

| Decision point | Design | Status |
| --- | --- | --- |
| Process model | One app process per data folder. A second launch, "Open xTerminal here" (`--here <path>`) or a standalone Editor launch (AQ-59) forwards over the **instance channel** to the running instance and exits. One writer for history, journal and session stores. | Accepted (AQ-19, D-067) |
| Instance channel | Always on and separate from the control API (which is off by default, 9.4). Its pipe and mutex names derive from a hash of the absolute data-folder path, so a dev build with another data folder is another instance. Current-user ACL, `FILE_FLAG_FIRST_PIPE_INSTANCE`, exactly one message: `open { here, args }`. The running instance also holds an exclusive lock on `data\run\instance.lock`; a process that can't take the lock never writes shared stores. If forwarding gets no answer within about 2 s, the new process says "Another xTerminal is not responding" and offers Wait, Start read-only or End it. | Accepted (AQ-19, D-067) |
| Session vs panel | A session is the state behind a Console (D-057). A layout may hold none, one or several Consoles (D-055). Each session has its own name, Here (D-053) and AI visibility scope (D-038). "Per tab" in D-038 and D-053 is read as "per Console" (AQ-14). | Accepted (AQ-14, D-067) |
| Console names | Every session has a user-visible, renameable name (default: the folder name of its first Here, made unique). The AI Chat uses it to bring other Consoles into context ("in the Logs console...", D-058); RPC and history show it. | Decided (D-058: Consoles referenced by name); naming rule Accepted (AQ-54, D-067) |
| Layouts without a Console | Commands started from the palette, a keybinding, a panel action or the AI still need a session. Core keeps one hidden background session that no Console shows; it is the target when no Console exists, and its blocks appear in Activity with "Open in Console". | Accepted (AQ-55, D-067) |
| Panel state across hosts | Sessions and blocks live in Core, not in controls, so a session survives being moved between Tiled and HUD hosts, or between layouts, with running commands intact (D-055). | Decided (D-055) |

### 5.2 The run pipeline

Status: Accepted (AQ-04, AQ-05, AQ-06, D-067); preview before AI approval is Decided (D-050, D-012).

```mermaid
sequenceDiagram
    participant In as Input / Palette / Action / AI / RPC
    participant Lang as Language (M2)
    participant Run as CommandRunner (M3)
    participant Pol as SafetyPolicy
    participant Cmd as Command
    participant Blk as Block (M6)
    participant St as Status stream (M7)
    In->>Lang: text or BoundCommand data (target session resolved, 6.5)
    Lang-->>Run: BoundCommand (specials resolved, Here frozen)
    Run->>Blk: create block (Pending): input, canonical, Here, invoker
    Run->>Pol: Decide(bound, invocation)
    alt needs preview (Preview option, approval or confirm)
        Run->>Cmd: RunAsync in Preview mode (effects recorded)
        Cmd-->>Blk: PlannedChange items
        opt Preview option only
            Run-->>Blk: status Previewed; stop
        end
        Run-->>Blk: approval card (canonical text + plan + badges), state AwaitingApproval
        Run->>St: AttentionNeeded(approval)
        Blk-->>Run: approve / edit / deny
        Run->>St: AttentionResolved
    end
    opt Traits.Elevated
        Run->>Run: connect elevated helper (UAC once)
    end
    Run->>Run: recompute preview digest if one was approved; differs → ask again
    Run->>St: CommandStarted
    Run->>Cmd: RunAsync in Run mode
    Cmd-->>Blk: items, messages, progress (batched per frame)
    Cmd-->>Run: completes / throws / cancelled
    Run->>Blk: final state, duration, summary; seal undo entry
    Run->>St: CommandFinished(state)
    Run->>Run: append history
```

```csharp
public interface ICommandRunner { IBlock Start(BoundCommand cmd, ISession session, InvocationInfo invocation); }
public interface ISafetyPolicy  { PolicyDecision Decide(BoundCommand cmd, InvocationInfo invocation); } // Allow | Confirm | Approve | Deny
```

**Block state.** One state machine, used by the Console, Activity, pulse rules, the announcer,
`Last`, history and RPC `block/event`. Status: Accepted (AQ-04, D-067).

```mermaid
stateDiagram-v2
    [*] --> Pending
    Pending --> AwaitingApproval: approval or confirm needed
    Pending --> Queued: concurrency key busy
    Pending --> Running
    AwaitingApproval --> Denied
    AwaitingApproval --> Queued
    AwaitingApproval --> Running
    Pending --> Previewed: Preview option
    Queued --> Running
    Running --> NeedsInput: prompt, stdin, askpass, editor
    NeedsInput --> Running
    Running --> Stopping: Stop / Ctrl+C
    NeedsInput --> Stopping
    Running --> Succeeded
    Running --> Warnings
    Running --> Failed
    Stopping --> Cancelled
    Stopping --> Abandoned: in-process, after 5 s
    Running --> Interrupted: app crashed (found at next start)
```

| Final state | Counts as completed (`Last`, `Run #n`) | Pulse | History entry |
| --- | --- | --- | --- |
| Succeeded | Yes | Success rule (6.6) | Yes |
| Warnings (CompletedWithWarnings) | Yes | Success rule; warning rail colour (AQ-38) | Yes |
| Failed | Yes | Failure | Yes |
| Cancelled, Abandoned | Yes, with partial items | None | Yes |
| Denied | No | None | Yes (marked denied) |
| Previewed | No | None | Yes (marked preview) |
| Interrupted | No | None | Yes (marked interrupted, 10.9) |

A block running in a separate window is `Running` with the sub-status "in a separate window".
Live-view refreshes don't create blocks at all (6.5).

### 5.3 Parallel commands and shared state (D-050)

Every block runs as its own task, off the UI thread; the input is never blocked (D-050).
Status: Decided (D-050: parallel commands); rules Accepted (AQ-15, D-067).

| State | Rule |
| --- | --- |
| **Here** | Resolved at **bind time** and frozen into the BoundCommand, shown in the strip and approval card. A `Navigate` issued while a command runs or awaits approval affects only commands bound later. Each block header shows its folder; `Run #n` uses it ("Run again in C:\src\app"). |
| Environment overlay | Same snapshot rule. |
| `Last`, `Selection` | Resolved at bind time to concrete items of a concrete block. History stores the typed text and the unbound and bound id forms (4.10). `Run #n` (and the footer Run action) replays the frozen bound form, items included, stopping the block first if it is still running (AQ-99); a missing item becomes a per-item error, never a substitute. Recalling the text (Up, Ctrl+R, palette) binds afresh, with the new values in the strip (Accepted, AQ-84, D-069). |
| Session-state commands (`Navigate`, `Set` with an assignment, `Close`) | Declare `Traits.SessionState`; run on the session's **serial queue** in submission order; apply atomically; never wait for regular commands. From non-user invokers, see 3.8 and AQ-57. |
| Tool resources | Commands with the same concurrency key queue: `[Concurrency("git:{RepoRoot}")]` for git writes (index.lock), one key per project for build and test. `Run <program>` lines that match no `readOnly` pattern take the key named by the profile's `concurrency` field (7.4), so captured `Run git commit` queues with `Commit`. The waiting block shows "Waiting for Commit…" (state Queued). Reads take no key; git reads run with `--no-optional-locks` so they never take `index.lock` (7.8). |
| Files in general | No locking (D-048). The preview digest check (section 3.5) catches state that changed between approval and run. |
| Undo journal, history | Append-only under an internal lock. |
| Captured processes | No cap by default; a setting can limit simultaneous ones. |
| Off-screen running blocks | The **Activity feed** (`IActivityFeed`, M6) projects every block across sessions: running, awaiting approval, needs input, recently finished. The Activity panel shows all of it (D-059); a Console's running tray is the same feed filtered to that Console, shown as chips with progress. |

### 5.4 Undo journal (D-050)

| Rule | Status |
| --- | --- |
| One app-wide journal (the file system is global). Entry: `{ id, sessionId, blockId, command (bound id form, 4.10), time, actions: IUndoAction[], sealed }`. | Accepted (AQ-16, D-067); id form Proposed (D-070 spec, C3) |
| `Undo` targets the **target Console's most recent sealed entry** that hasn't been undone. Entries are addressed by their block, so there is one numbering: `Undo #12`. `Show history Undoable` lists all sessions' entries marked undoable, with per-entry `Undo` actions. | Accepted (AQ-16, D-067); names Proposed (D-070 spec) |
| The target is resolved at bind time and shown in the strip with what will be reversed, naming newer blocks that can't be undone. If the target isn't the Console's newest block, Enter asks for an inline confirm. | Accepted (AQ-83, D-069) |
| `Undo` is a command: it runs `CanUndoAsync` on every action, previews what will be reversed, and lists failed preconditions as skipped with the reason instead of pretending. It goes through the normal runner, so safety, logging, AI approval and elevation are reused. | Accepted (AQ-16, D-067) |
| Only sealed entries (completed or cancelled commands) can be undone. Entries left unsealed by a crash are sealed as Interrupted at the next start, so their completed effects can be undone through the normal preconditions (10.9). | Accepted (AQ-16, D-067) |
| Persisted to `data\undo\journal.jsonl` plus `data\undo\blobs\`. Retention: 200 entries or 30 days, and a blob size cap. Survives restarts. | Accepted (AQ-16, D-067) |
| Out-of-process entries store the extension id and token; undo is refused with a clear message if the extension isn't available. | Accepted (AQ-16, D-067) |

### 5.5 Cancellation

| Trigger | Effect | Status |
| --- | --- | --- |
| Ctrl+C with any selection (text or items) in the focused element | Copies (6.1, `IItemTransfer`) | Accepted (AQ-18, D-067) |
| Ctrl+C with no selection, or a block's Stop button | Stops the **focused** block if it is running: cancels `ct` and starts the process ladder (section 7.6). Never "the newest running block": a mis-aimed copy must not kill a long build. D-065 merit note: Ctrl+C to cancel earns its place by habit and speed. | Accepted (AQ-18, D-067) |
| Ctrl+C in the input editor with no selection | Empty or unchanged input: stops the block most recently started from this input, if still running; the strip names it beforehand ("Ctrl+C stops #14 npm run dev"). Input holding text: the first press focuses that block and shows "Ctrl+C again stops *name*"; typed text is kept. Other running blocks need explicit focus. | Accepted (AQ-77, D-069) |
| Second Ctrl+C or Stop | External: escalates at once to job termination. In-process: after 5 s the block offers **Abandon**: detached, marked Cancelled, warning logged (threads can't be killed safely). | Accepted (AQ-18, D-067) |
| `Stop All` | Stops everything in the Console | Accepted (AQ-18, D-067) |
| Close a Console or exit with running blocks | Confirm, then cancel all; per-command jobs end attached children (7.3); detached and separate-window programs follow AQ-60 | Accepted (AQ-18, D-067) |

### 5.6 Error model

| Situation | Representation | User sees | Status |
| --- | --- | --- | --- |
| Parse or bind error | Diagnostics on token spans | Squiggle and message in the strip; no block is created | Accepted (AQ-08, D-067) |
| `CommandException` | `ErrorItem`, Failed | Red header, error card with hint and suggested commands as actions (`Create folder X`) | Accepted (AQ-04, D-067) |
| Per-item failures | `ErrorItem`s, CompletedWithWarnings or Failed with a count | Amber or red header, grouped errors | Accepted (AQ-04, D-067) |
| Unexpected exception | Caught by the runner when it flows through the awaited `RunAsync`; faults outside it (timers, `async void`, native code) are handled by crash recovery (10.9) | "Internal error in *command* (*module* *version*)", collapsed details, Copy details, `Show diagnostics`; logged | Accepted (AQ-04, D-067) |
| External non-zero exit | Failed, unless the program profile maps the code (robocopy 0-7). **stderr is not an error signal** (process-hosting.md §4.1). | Exit code in the header | Accepted (AQ-23, D-067) |
| Cancelled | Cancelled, partial items and journaled effects kept | Grey header | Accepted (AQ-18, D-067) |
| Plugin or script fails to load | Disabled for the run; notification | Other commands unaffected | Accepted (AQ-35, D-067) |
| Any failed block | **Explain** (AI, when available) and **Help** for the command | Actions | Decided (D-008) |

### 5.7 History

- Entries in `data\history\history.jsonl`: typed text, unbound and bound id forms (4.10), spelling used,
  Console name, Here, invoker, start time, duration, final state, summary. Resolved `Last` and
  `Selection` values are capped (count plus the first 50). Live-view refreshes write nothing.
- `Secret`/`[Sensitive]` values are replaced with `‹secret›`; nothing typed into a running
  program's stdin is recorded (7.3, D-038); user exclusion patterns drop entries; redaction rules run before
  writing (section 10.4).
- An in-memory index serves Up/Down (this Console first), Ctrl+R, ghost text, the palette and the
  library's history source (D-018).

Status: Accepted (AQ-43, AQ-50, D-067); id forms Proposed (D-070 spec, C3).
