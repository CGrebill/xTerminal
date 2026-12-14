# Spike S-10: local model

Roadmap M0, spike S-10 (gates M3). The report is
[docs/design/research/spikes/S-10.md](../../docs/design/research/spikes/S-10.md).

Throwaway code: never referenced by `src/`, never shipped, not in `xTerminal.slnx`.

## The question (roadmap M0 table)

Gemma 4 E2B-it GGUF (text-only, no vision projector) on Vulkan, partial offload and CPU: time to
first token, tokens/s, RAM and VRAM with xTerminal running; per-request grammar through
LLamaSharp; whether its `IChatClient` emits tool calls; interactive latency during a chat turn;
shortlist accuracy on a first eval set (architecture §8.1, §8.3).

| | |
| --- | --- |
| Go bar (AQ-73, D-067) | **GPU:** time to first token under 2 s for a typical `?` request with a cached preamble, at least 15 tokens/s, and keystroke latency still within §10.6 while generating. **CPU-only** (with a message): at least 5 tokens/s. Below that, the owner decides before M3 starts. |
| If it fails | CPU fallback; smaller shortlist; plain-text command lines without grammar |
| Gates | M3 |

## Get the model

xTerminal ships no model (D-077); neither does this spike. Download the recommended model
(D-010) yourself:

| | |
| --- | --- |
| Repository | [google/gemma-4-E2B-it-qat-q4_0-gguf](https://huggingface.co/google/gemma-4-E2B-it-qat-q4_0-gguf) (Google's own build; Apache 2.0; not gated) |
| File | `gemma-4-E2B_q4_0-it.gguf`, 3,349,516,256 bytes (3.35 GB) |
| sha256 | `fa401b55b07ee70a54c6dae3903c783a6e65064312529ea57175cb5f8dec6634` |
| Don't download | `gemma-4-E2B-it-mmproj.gguf` (the vision projector; the spike is text-only) |

Direct link:
<https://huggingface.co/google/gemma-4-E2B-it-qat-q4_0-gguf/resolve/main/gemma-4-E2B_q4_0-it.gguf>.
Put it anywhere outside the repository, for example `C:\Models\`.

Other Gemma 4 E2B-it builds work too (the prompt uses Gemma 4's turn markers, so other model families would be prompted wrongly): for example `gemma-4-E2B-it-Q4_0.gguf`
(2.84 GB) from [ggml-org/gemma-4-E2B-it-GGUF](https://huggingface.co/ggml-org/gemma-4-E2B-it-GGUF)
or `gemma-4-E2B-it-Q4_K_M.gguf` (3.11 GB) from
[unsloth/gemma-4-E2B-it-GGUF](https://huggingface.co/unsloth/gemma-4-E2B-it-GGUF). The report
records the file name and its sha256.

## Run it on the owner's machine (Windows 11)

Needs the .NET 11 SDK and a current AMD graphics driver (it provides Vulkan). From the
repository root, in PowerShell:

```powershell
powershell -ExecutionPolicy Bypass -File spikes\S10-Model\run.ps1 --model C:\Models\gemma-4-E2B_q4_0-it.gguf
```

It runs three modes, each in its own process, and writes
`spikes\S10-Model\results\S10-windows-<date>.md`. Expect 5 to 15 minutes; CPU mode is the slowest.

| Mode | Backend | GPU layers |
| --- | --- | --- |
| `full` | Vulkan | all |
| `partial` | Vulkan | `--partial-layers` (default 18 of 35) |
| `cpu` | CPU (AVX2/AVX-512 build picked for the processor) | 0 |

Options, after the model: `--modes full,partial,cpu`, `--partial-layers 18`, `--ctx 4096`,
`--threads N` (default: llama.cpp's choice), `--gen-tokens 128`, `--runs 3`, `--eval-limit 20`,
`--skip-no-grammar`, `--smoke` (a quick check that everything loads), `--no-hash`,
`--out <file.md>`, `--note "<text>"`.

**Before you run it:**

- Close other GPU-heavy programs. Leave the desktop as it normally is. To get VRAM headroom with
  xTerminal-like load, keep the S-08 Avalonia harness window open while it runs, and say so with
  `--note`.
- Note the dedicated GPU memory in Task Manager (Performance, GPU) before the run and during the
  `full` mode. The report's VRAM figures are what llama.cpp says it allocated; Task Manager shows
  what the whole machine uses.
- If the `full` mode fails to load (not enough VRAM), run `--modes partial,cpu` and try a few
  `--partial-layers` values; each is one line in the report.

In the container: `spikes/S10-Model/run.sh --model <file.gguf>` (CPU mode only by default).

## What it does

One console app, `S10.Model`. For each mode a child process loads the model with LLamaSharp and:

1. **Load and memory.** Times loading the weights and creating the context (4096 tokens, two
   sequences, unified KV cache, full sliding-window cache). Records working set, private bytes and
   peak working set at four points, and the buffers llama.cpp reports per device (model, KV,
   compute). The VRAM figure is the sum of the GPU device's buffers. It also records the native
   library that was loaded and llama.cpp's "offloaded N/M layers" line, so a Vulkan row that fell
   back to CPU is visible. Automatic fallback is off.
2. **Speed.** Three cold runs of a 25-token prompt that generate exactly 128 tokens (end of
   generation blocked), greedy: prompt-eval tokens/s, time to first token, generation tokens/s.
3. **Per-request grammar.** For each request a GBNF grammar is built from its shortlist of 8
   commands: one alternative per id, each with its own `args` object, producing
   `{"id": ..., "args": {...}}` (architecture §8.3). Two shortlists (A and B) exercise
   per-request grammars on one loaded context. Records the build time and whether llama.cpp
   accepts the grammar.
4. **Time to first token for a `?` request.** Cold (the whole ~470-token prompt evaluated) and with
   a cached preamble: the system turn with the shortlist stays in the KV cache, and only the
   request's own tokens are evaluated (longest common prefix, trimmed with
   `MemorySequenceRemove`).
5. **Eval.** 20 requests, each with an expected command id in default words (architecture §9.6),
   with and without the grammar. Reports valid JSON, id in the shortlist, the expected id, and the
   expected arguments.
6. **Tool calls.** (a) Gemma 4's own tool-call format, with tool declarations in the system turn
   in the template's syntax, through the spike's loop. (b) LLamaSharp's `AsChatClient()` with
   `ChatOptions.Tools`, with its default history transform and with a Gemma 4 one: does the
   response contain `FunctionCallContent`? (First mode only.)
7. **Queue.** One inference thread, two sequences. A 256-token chat turn runs; after a quarter of
   it, a `?` request arrives. FIFO runs it after the chat turn; preemption runs it at the next
   token boundary and then resumes the chat. Reports the `?` request's wait, time to first token
   and completion, and the chat turn's total.

The prompt is built by hand from the GGUF's Gemma 4 template markers (`<|turn>system`, `<|turn>user`,
`<|turn>model`, `<turn|>`), because LLamaSharp's `LLamaTemplate` can't apply the Gemma 4 Jinja
template (`MissingTemplateException`).

## What it can't measure

- **Keystroke latency while generating** (the third GPU bar). There is no xTerminal UI yet. The
  queue test shows how long a short request waits; the UI-thread effect needs the app (M3) or the
  S-08 harness running beside this one.
- **VRAM with xTerminal running.** Only approximated: run it with the S-08 harness open (above).
- **Glass and HUD modes** are re-measured in M4 (roadmap).

## Packages

Checked against each package's nuspec `<license>` (D-011). Not in `Directory.Packages.props`:
spike only, pinned with `VersionOverride`.

| Package | Version | Licence | GPL-3.0 compatible |
| --- | --- | --- | --- |
| LLamaSharp | 0.30.0 | MIT | Yes |
| LLamaSharp.Backend.Cpu (native llama.cpp/ggml, MIT) | 0.30.0 | MIT | Yes |
| LLamaSharp.Backend.Vulkan, .Windows, .Linux (native llama.cpp/ggml, MIT) | 0.30.0 | MIT | Yes |
| Microsoft.Extensions.AI.Abstractions (dependency) | 10.11.0 | MIT | Yes |
| CommunityToolkit.HighPerformance (dependency) | 8.4.2 | MIT | Yes |
| System.Linq.Async, System.Interactive.Async (dependencies) | 7.0.1 | MIT | Yes |
| System.Numerics.Tensors (dependency) | 10.0.13 | MIT | Yes |
| Microsoft.Bcl.AsyncInterfaces, Microsoft.Bcl.Memory (dependencies) | 10.0.13 | MIT | Yes |

The model (Gemma 4 E2B-it, Apache 2.0) is not part of the spike and is never committed.
