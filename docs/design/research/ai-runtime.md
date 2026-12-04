# Local AI runtime and model

Checked: 2026-12-03

Scope: on-device LLM inference options for a C#/.NET desktop terminal (repo targets `net11.0`),
the model the owner named ("Gemma4:E2B or lighter", "powered by Windows ML"), and how to keep the
assistant cross-platform. This is evidence for Q-004 (AI runtime vs. cross-platform) and, in part,
Q-006 (NativeAOT vs. extensions) and Q-034 (AI data stays local). It is not a decision.

How things were checked: official docs (Microsoft Learn, Google, Ollama), NuGet metadata
(versions, publish dates, licences), and direct inspection of the downloaded `.nupkg` files (RIDs,
native binaries, assembly metadata, MSBuild targets). GitHub (repos, releases, issues) could **not**
be reached from this environment, so claims that only GitHub could settle are marked as
second-hand or unverified.

## Summary

- **"Gemma4:E2B" is real and current.** Google released **Gemma 4** on 2026-04-02. `gemma4:e2b`
  is an Ollama tag. E2B means about **2.3B effective parameters (5.1B including per-layer
  embeddings)**, with a 128K context and text, image and audio input. Surprise: **Gemma 4 is
  Apache 2.0**, not the Gemma Terms of Use. The older **Gemma 3n** E2B/E4B (June 2025) is still
  under the Gemma Terms and is gated on Hugging Face.
- **E2B footprint.** Google's weights-only table gives 11.4 GB (BF16), 5.7 GB (8-bit), 2.9 GB
  (Q4_0) and 1.1 GB in the "mobile" QAT format, plus KV cache on top. Download sizes:
  - Google's own QAT Q4_0 GGUF is **3.35 GB**, plus a 0.99 GB vision/audio projector (mmproj).
  - Unsloth's Q4_K_M GGUF is 3.11 GB.
  - Ollama's `gemma4:e2b` (Q4_K_M) is **4.6 GB**; its QAT variant is 4.3 GB, which roughly equals
    GGUF plus mmproj.
  - The official "qat-mobile" ONNX build is about 2.6 GB.
  - **E4B** is roughly 1.5 to 2x larger.
- **Windows ML is Windows-only.** It is Microsoft's Windows-maintained build of ONNX Runtime
  (GA 2025-09-23), and its licence says "solely for use on Windows". The current packages are
  `Microsoft.WindowsAppSDK.ML` 2.7.0 (2026-11-17) and the standalone
  `Microsoft.Windows.AI.MachineLearning` (2.6.93 stable; 2.9.x experimental). It runs on any
  Windows version that Windows App SDK supports (x64/ARM64). Vendor NPU/GPU execution providers
  (EPs) are downloaded on demand and need **Windows 11 24H2 (build 26100)+**. **Unpackaged
  self-contained** apps are officially supported (about 41 MB extra). **NativeAOT is not
  documented** either way.
- **LLMs on Windows ML go through ONNX Runtime GenAI** (`Microsoft.ML.OnnxRuntimeGenAI.WinML`
  0.20.0, still "0.x preview"). Since 2026-10 Windows ML also has an **experimental llama.cpp/GGUF
  "Text Generation API"** with an OpenAI-compatible endpoint. So "WindowsML-powered Gemma 4 E2B" is
  possible on Windows, but each route has a catch today:
  - **ONNX:** there is no official GenAI-ready Gemma 4 model. We would need a community build or
    our own conversion, which must then be validated.
  - **GGUF:** the official GGUF works, but the API is experimental.
- **ONNX Runtime GenAI is cross-platform.** The 0.20.0 package (2026-11-14) ships win-x64/arm64,
  linux-x64/arm64, osx-arm64, iOS and Android natives. The 0.20.0 native library contains
  `gemma4`, `gemma4_text` and `gemma4_unified` model types. However, **no Microsoft-published,
  GenAI-ready Gemma 4 E2B model** was found; only community and AMD (NPU) builds exist. The
  managed assembly is **not marked trimmable**.
- **LLamaSharp** (MIT, 0.30.0, 2026-10-17, wraps llama.cpp/GGUF) is the most direct
  cross-platform route for Gemma 4 GGUF. It covers win/linux/osx (Metal on osx-arm64) with CUDA 12,
  CUDA 13 and Vulkan backends; Gemma 4 support was added in 0.27.0. It is not marked trimmable, and
  NativeAOT is unverified.
- **Foundry Local** (MIT SDK, `Microsoft.AI.Foundry.Local` 2.5.0, 2026-11-17) is now an
  **in-process, cross-platform** runtime: Windows via Windows ML, Linux (CPU-only in the runtime
  package; CUDA via extra packages), and macOS arm64. It has a model catalog, hardware-specific
  model selection and an optional REST server. It is **marked trimmable**. No Gemma 4 was confirmed
  in its catalog.
- **Ollama as an external backend** sidesteps runtime packaging and NativeAOT entirely
  (out-of-process HTTP). It already serves `gemma4:e2b`. The cost is a separate install/daemon
  dependency. Client: OllamaSharp 5.5.2 ("opt-in Native AOT"). Note that
  `Microsoft.Extensions.AI.Ollama` is abandoned (last version 9.7.0-preview, 2025).
- **The common seam is `Microsoft.Extensions.AI`** (`IChatClient`; MIT; 11.0.1, 2026-11-21; marked
  trimmable; ships a `net11.0` build). The ORT GenAI, LLamaSharp and OllamaSharp assemblies all
  reference `IChatClient`. **Recommendation:** put the assistant behind `IChatClient`, and add
  Ollama or any OpenAI-compatible endpoint as an optional out-of-process backend. For the default
  backend there are two viable strategies (see Implications):
  - **(A) Windows ML first on Windows**, via ORT GenAI WinML or Foundry Local, with an equivalent
    runtime elsewhere. This honours "WindowsML powered" but needs a validated Gemma 4 ONNX build.
  - **(B) GGUF via LLamaSharp everywhere.** Gemma 4 works today, but on Windows this is not
    "Windows ML".

## Findings

### 1. The model: Gemma 4 E2B (and what "Gemma4:E2B" means)

**Gemma 4 exists.** Google's launch post is dated **2026-04-02**. It names four sizes: **E2B, E4B,
26B MoE (3.8B active) and 31B Dense**. It says Gemma 4 "is released under a commercially permissive
**Apache 2.0** license" and that the E2B/E4B edge models target "phones, Raspberry Pi, and NVIDIA
Jetson Orin Nano". Partners listed include llama.cpp, Ollama, LM Studio, MLX, LiteRT-LM,
Transformers and vLLM. **ONNX, Windows and Foundry are not mentioned.**
([Google blog](https://blog.google/innovation-and-ai/technology/developers-tools/gemma-4/), fetched 2026-12-03.)

**The model card lists a fifth model**, "12B Unified" (encoder-free; text, image and audio; 256K
context), which the launch post does not mention. It was presumably added later.
([Gemma 4 model card](https://gemma.ai/models/gemma-4/model-card/), redirected from
ai.google.dev; [HF google/gemma-4-E2B-it](https://huggingface.co/google/gemma-4-E2B-it).)

| Model | Params | Context | Modalities | Notes |
|---|---|---|---|---|
| E2B | 2.3B effective / 5.1B with embeddings, 35 layers | 128K | text, image, audio | ~150M vision + ~300M audio encoders |
| E4B | 4.5B effective / 8B with embeddings, 42 layers | 128K | text, image, audio | |
| 12B Unified | 11.95B | 256K | text, image, audio | encoder-free |
| 26B A4B (MoE) | 25.2B total / 3.8B active | 256K | text, image | |
| 31B Dense | 30.7B | 256K | text, image | |

Source: [model card](https://gemma.ai/models/gemma-4/model-card/). Audio input is capped at 30 s.
E2B benchmarks per Ollama's page: MMLU-Pro 60.0%, LiveCodeBench v6 44.0%
([ollama.com/library/gemma4](https://ollama.com/library/gemma4)).

**"E" = "effective" parameters.** Per-layer embeddings (PLE) make the compute cost closer to a 2B
model, but the stored weights are 5.1B. This is why E2B downloads are larger than a "2B" model would
suggest.

**Licence.** The HF repo `google/gemma-4-E2B-it` is tagged `license:apache-2.0` and is **not gated**
(created 2026-03-02, last modified 2026-11-03, about 2.48M downloads; via the HF API on
2026-12-03). By contrast, [google/gemma-3n-E2B-it](https://huggingface.co/google/gemma-3n-E2B-it) is tagged `license:gemma` and is
**gated (manual)**. It was created 2025-06-12. **If the owner wants a Gemma model, Gemma 4 is both
newer and under a simpler licence than Gemma 3n.** One community ONNX repo
([justinchuby/gemma-4-e2b-it-onnx](https://huggingface.co/justinchuby/gemma-4-e2b-it-onnx)) is tagged `license:gemma`. That looks like a tagging error,
since its base model is Apache 2.0, but it shows that third-party re-uploads should have their
licence checked. I did not re-read the full Gemma Terms of Use text (only relevant if Gemma 3n is
chosen).

**Memory (weights only, from Google's table on [gemma.ai/models/gemma-4](https://gemma.ai/models/gemma-4/)).**
The figures include about 20% load overhead and exclude the KV cache.

| Model | BF16 | SFP8 | Q4_0 | Mobile (LiteRT-LM) | Mobile text-only |
|---|---|---|---|---|---|
| E2B | 11.4 GB | 5.7 GB | 2.9 GB | 1.1 GB | 0.84 GB |
| E4B | 17.9 GB | 8.9 GB | 4.5 GB | 2.5 GB | 2.2 GB |
| 12B | 26.7 GB | 13.4 GB | 6.7 GB | – | – |

Google released **QAT checkpoints** on 2026-06-05
([Google QAT blog](https://blog.google/innovation-and-ai/technology/developers-tools/quantization-aware-training-gemma-4/)).
The blog names desktop runtimes (llama.cpp, Ollama, LM Studio) and on-device runtimes (LiteRT-LM,
Transformers.js), and says the mobile format brings E2B to about 1 GB. The QAT model card lists
four forms: unquantized Q4_0 weights, **GGUF Q4_0** (all sizes), **mobile-optimized wNa8o8** (E2B
and E4B only), and compressed-tensors w4a16 for vLLM
([onnx-community qat-mobile card](https://huggingface.co/onnx-community/gemma-4-E2B-it-qat-mobile-ONNX)).

Official Google repos (HF API, 2026-12-03):
- [google/gemma-4-E2B-it-qat-q4_0-gguf](https://huggingface.co/google/gemma-4-E2B-it-qat-q4_0-gguf):
  `gemma-4-E2B_q4_0-it.gguf` **3.35 GB**, plus `gemma-4-E2B-it-mmproj.gguf` 0.99 GB.
- `google/gemma-4-E2B-it-qat-mobile-transformers`, `-qat-mobile-ct` and `-qat-w4a16-ct`.

The mobile QAT format also exists as ONNX:
[onnx-community/gemma-4-E2B-it-qat-mobile-ONNX](https://huggingface.co/onnx-community/gemma-4-E2B-it-qat-mobile-ONNX)
(Apache 2.0, updated 2026-10-13). Its files are a q2f16 decoder (0.99 GB), q2f16 embed_tokens
(1.30 GB), an fp16 vision encoder (0.19 GB) and a q2f16 audio encoder (0.09 GB), about **2.6 GB**
in total. This is a Transformers.js-style layout, not an ORT GenAI layout (no `genai_config.json`),
so it would need adaptation before ORT GenAI could load it.

**Download sizes.**
- **GGUF**, Unsloth [unsloth/gemma-4-E2B-it-GGUF](https://huggingface.co/unsloth/gemma-4-E2B-it-GGUF) (HF API file list, 2026-12-03): Q3_K_M 2.54 GB,
  Q4_K_S 3.04 GB, **Q4_K_M 3.11 GB**, UD-Q4_K_XL 3.18 GB, Q5_K_M 3.36 GB, Q6_K 4.50 GB, Q8_0
  5.05 GB, BF16 9.31 GB. A separate multimodal projector `mmproj-F16.gguf` is 0.99 GB and is needed
  only for image/audio. There is also a 0.1 GB MTP (speculative-decoding) head. The original
  safetensors are 10.25 GB.
- **Ollama** ([tags page](https://ollama.com/library/gemma4/tags), parsed from the HTML on
  2026-12-03): `gemma4:e2b` = `e2b-it-q4_K_M` **4.6 GB**, `e2b-it-qat` 4.3 GB, `e2b-it-q8_0`
  6.0 GB, `e2b-it-bf16` 10 GB. `gemma4:e4b` (= `latest`) is 6.6 GB, with `e4b-it-qat` at 6.1 GB.
  Ollama's 4.6 GB is larger than Unsloth's 3.11 GB Q4_K_M. Ollama's `e2b-it-qat` (4.3 GB) is very
  close to Google's QAT GGUF (3.35 GB) plus mmproj (0.99 GB), so the likely explanation is that
  Ollama bundles the vision/audio projector. This is an inference, not confirmed.
- **ONNX**: see section 3.

**Gemma 3n (the older E2B/E4B family).** Released June 2025, Gemma Terms of Use, gated on HF.
Ollama lists `gemma3n:e2b` at 7.8 GB and `gemma3n:e4b` at 9.8 GB
([tags](https://ollama.com/library/gemma3n/tags)). The Ollama page shows the q4_K_M tag (7.8 GB)
as *larger* than q8_0 (6.9 GB), which is anomalous, so don't rely on those numbers. An ONNX build
exists at `onnx-community/gemma-3n-E2B-it-ONNX`. There is no reason to choose 3n over 4 for a new
project unless a runtime supports only 3n.

**"Or lighter".** Within Gemma 4, E2B is the smallest model. Lighter options:
- the E2B **mobile QAT** build: about 1.1 GB of weights in memory per Google; available for
  LiteRT-LM and as an ONNX (Transformers.js-layout) export of about 2.6 GB;
- **text-only E2B**: Google's table gives 0.84 GB in mobile format, and several community
  "text-only int4" ONNX exports exist on HF (unvetted);
- non-Gemma small models such as the Qwen/Phi families, which have first-party ONNX builds.

A terminal assistant that only needs text can skip the 0.99 GB mmproj (GGUF) or the vision/audio
encoders (ONNX).

### 2. Windows ML

**What it is.** "the unified and high-performance local AI inferencing framework for Windows,
powered by ONNX Runtime". It is "the Windows-supported and maintained copy of ONNX Runtime (ORT),
available as a system-wide copy or self-contained", with the "Same ONNX APIs". It runs on "Windows
PCs (x64 and ARM64) and Windows Server"
([overview](https://learn.microsoft.com/en-us/windows/ai/new-windows-ml/overview), ms.date
2026-11-13). It became generally available on 2025-09-23
([Windows blog](https://blogs.windows.com/windowsdeveloper/2025/09/23/windows-ml-is-generally-available);
date taken from the URL and search snippet, page not fetched).

**Windows-only, confirmed.** Every doc page is Windows-scoped. The NuGet package's licence
(`Microsoft.Windows.AI.MachineLearning`, Microsoft Software License Terms, requires acceptance)
grants use "**solely for use on Windows**". Two distribution clauses matter if xTerminal is
GPL-licensed (fact-checked 2026-12-03, wording quoted from section 5):
- 5(b)(ii): for distributable code you must "require distributors and external end users to agree
  to terms that protect it and Microsoft at least as much as this agreement".
- 5(c)(ii): you may not "modify or distribute the source code of any distributable code so that
  any part of it becomes subject to any license that requires that the distributable code ... be
  disclosed or distributed in source code form".

Whether bundling it is compatible with GPLv3 is a legal question this research does not answer.
That includes whether the GPL's system-library exception
([FSF FAQ #SystemLibraryException](https://www.southampton.ac.uk/~qs2g22/mirror/www.gnu.org/licenses/gpl-faq.html#SystemLibraryException))
covers it in framework-dependent deployment. Source:
`license.txt` inside the 2.6.93 nupkg from
[nuget.org/packages/Microsoft.Windows.AI.MachineLearning](https://www.nuget.org/packages/Microsoft.Windows.AI.MachineLearning).

**OS and hardware.**
- "Version of Windows that Windows App SDK supports", x64 or ARM64, any CPU/GPU/NPU.
- CPU and DirectML GPU work on all supported versions.
- Hardware-optimized EPs for NPUs and specific GPUs need **Windows 11 24H2 (build 26100)+**
  ([overview](https://learn.microsoft.com/en-us/windows/ai/new-windows-ml/overview)).
- Standalone package: minimum Windows 10 1903 (build 18362). `Microsoft.WindowsAppSDK.ML`:
  minimum 1809 (build 17763) (nuspec description;
  [deploy docs](https://learn.microsoft.com/en-us/windows/ai/new-windows-ml/distributing-your-app),
  ms.date 2026-07-28).

**Execution providers** ([EP page](https://learn.microsoft.com/en-us/windows/ai/new-windows-ml/supported-execution-providers),
ms.date 2026-11-20):
- **Included:** CPU, DirectML ("legacy"), and the experimental Windows ML CG EP (2.9.42-experimental+,
  needs a D3D12 GPU).
- **Downloaded on demand** via the `ExecutionProviderCatalog` API on Win11 24H2+:
  - AMD GPU (`AMDGPUExecutionProvider`, Adrenalin 24.12.1+)
  - NVIDIA `NvTensorRtRtx` (RTX 30xx+)
  - Intel OpenVINO
  - Qualcomm QNN (Snapdragon X)
  - AMD VitisAI (Ryzen AI NPU)
  - WebGPU (experimental)
  - MIGraphX (deprecated; "not supported for GenAI scenarios")
- EPs are serviced through Windows Update optional "D-week" releases (per the Windows blog
  search snippet; not re-verified).

**Packages and versions** (nuget.org API, 2026-12-03). Version and date data come from the
nuget.org registration API (`api.nuget.org/v3/registration5-semver1/<id>/index.json`). Package
contents come from the `.nupkg` downloaded from the flat container
(`api.nuget.org/v3-flatcontainer/<id>/<ver>/`).
- [`Microsoft.WindowsAppSDK.ML`](https://www.nuget.org/packages/Microsoft.WindowsAppSDK.ML) 2.7.0 (2026-11-17); 2.7.1-experimental (2026-12-01).
- `Microsoft.Windows.AI.MachineLearning`: latest stable 2.6.93; 2.9.42-experimental (2026-11-20).
  The 2.6.93 package "Includes ONNX Runtime 1.30.1".
- Inside 2.6.93: `lib/net8.0-windows10.0.17763.0/` contains its own managed
  `Microsoft.ML.OnnxRuntime.dll` plus a CsWinRT projection DLL. `runtimes/win-x64|win-arm64|win-arm64ec/native`
  contains `onnxruntime.dll`, `DirectML.dll` and `Microsoft.Windows.AI.MachineLearning.dll`.

**Unpackaged / self-contained.** The deployment docs list both **self-contained** (bundles about
41 MB: about 20 MB `onnxruntime.dll`, about 20 MB `DirectML.dll`, about 1 MB API DLL) and
**framework-dependent** (needs the Windows App SDK runtime installed). Both support "**Unpackaged
and packaged (MSIX)**". Self-contained is the default when you reference
`Microsoft.Windows.AI.MachineLearning` without the main `Microsoft.WindowsAppSDK` or `.Runtime`
packages. DirectML.dll can be dropped (about 20 MB saved) if unused. The package targets reference a
`WinMLCopyDirectML` property in a target named `_SuppressWindowsMLDirectMLCopyLocal`; I only saw a
fragment, so the exact default behaviour is unverified.
([deploy docs](https://learn.microsoft.com/en-us/windows/ai/new-windows-ml/distributing-your-app))

**.NET requirements.** .NET 8+ and a **Windows-specific TFM** (`net8.0-windows10.0.17763.0`, or
`...18362.0` for the standalone package)
([get started](https://learn.microsoft.com/en-us/windows/ai/new-windows-ml/get-started)). Our
project's plain `net11.0` TFM would need to multi-target (`net11.0;net11.0-windows10.0.xxxxx`), or
the Windows ML backend would need to live in a Windows-only assembly.

**NativeAOT: not documented.** No Windows ML page mentions NativeAOT or trimming. Signals from the
package:
- The CsWinRT projection assembly carries `IsTrimmable` metadata, a good sign.
- The bundled `Microsoft.ML.OnnxRuntime.dll` does not.
- The managed surface is P/Invoke into native DLLs placed next to the app, which is generally
  workable under NativeAOT.

Treat it as **plausible but untested**; a spike is needed.

**LLMs on Windows ML.** "Run LLMs and other generative models using ONNX Runtime and Windows ML
(Preview)" says to use `Microsoft.ML.OnnxRuntimeGenAI.WinML`, and that "ONNX Runtime GenAI
libraries are in 0.x preview releases and are subject to change"
([doc](https://learn.microsoft.com/en-us/windows/ai/new-windows-ml/run-genai-onnx-models), ms.date
2026-03-17). [`Microsoft.ML.OnnxRuntimeGenAI.WinML` 0.20.0](https://www.nuget.org/packages/Microsoft.ML.OnnxRuntimeGenAI.WinML/0.20.0) (2026-11-14) depends on
`Microsoft.Windows.AI.MachineLearning` ≥ 2.1.1 and ships only win-x64 and win-arm64 natives,
including `onnxruntime-genai-cuda.dll`.

**New since October 2026 (experimental).** The Microsoft "Foundry on Windows" blog (2026-10-07)
announces:
- **experimental llama.cpp support in Windows ML** to "run GGUF models locally through new
  task-specific APIs";
- a **Text Generation API** that "accepts GGUF and ONNX language models through one interface",
  picks the engine automatically and "exposes an OpenAI-compatible endpoint";
- an experimental Windows-native **Windows ML Runtime API**.

It ships in the Windows ML 2.7.2021-experimental NuGet
([blog](https://devblogs.microsoft.com/foundry-on-windows/build-on-winml-oct-7-26/)). This means the
owner's "WindowsML-powered Gemma 4 E2B" could use the **same GGUF file** as the cross-platform
llama.cpp backend. It is experimental and I could not verify the API surface or its .NET binding.

### 3. ONNX Runtime GenAI (`Microsoft.ML.OnnxRuntimeGenAI`)

**Versions and packages** (nuget.org, 2026-12-03). Licence MIT (LICENSE file in the nupkg).

| Package | Version | Date |
|---|---|---|
| `Microsoft.ML.OnnxRuntimeGenAI` (CPU) | 0.20.0 | 2026-11-14 |
| `.Cuda` | 0.20.0 | date not fetched |
| `.WinML` | 0.20.0 | 2026-11-14 |
| `.DirectML` | 0.14.1 (last) | **2026-06-02**; appears discontinued in favour of WinML |
| `Microsoft.ML.OnnxRuntime` (dependency) | 1.32.0 | 2026-11-13 |

Package page: [nuget.org/packages/Microsoft.ML.OnnxRuntimeGenAI](https://www.nuget.org/packages/Microsoft.ML.OnnxRuntimeGenAI).
The install docs say "install only one of these packages (CPU, DirectML, CUDA)"
([onnxruntime.ai install](https://onnxruntime.ai/docs/genai/howto/install.html)), so per-platform
package selection is required.

**Platforms (from the 0.20.0 nupkg contents).** `runtimes/` contains **win-x64, win-arm64,
linux-x64, linux-arm64, osx-arm64**, plus iOS xcframework and Android AAR.
**There is no osx-x64** (Intel Macs), and the same is true of `Microsoft.ML.OnnxRuntime` 1.32.0.
Managed TFMs: netstandard2.0, net8.0 and mobile TFMs.

**Accelerators.**
- **Windows:** DirectML (legacy package) or WinML EPs; CUDA via `.Cuda`.
- **Linux:** CUDA via `.Cuda`.
- **macOS:** the ORT native dylib contains the strings `CoreMLExecutionProvider` and
  `WebGpuExecutionProvider`. That is not proof the EPs are built in or usable for GenAI. Foundry
  Local's docs describe "**Metal support via WebGpu (macOS)**", which suggests the macOS GPU path in
  the ORT stack is WebGPU, not CoreML. **macOS GPU acceleration for GenAI is unverified.**
- I did not inspect the `.Cuda` package's RIDs.

**Gemma 4 support.**
- **Primary evidence:** the 0.20.0 `libonnxruntime-genai.so` contains model-type strings `gemma4`,
  `gemma4_text` and `gemma4_unified`, plus Gemma 4 vision/audio pre-processing errors (e.g.
  "Gemma4 audio processing currently supports only 1 audio clip per prompt"). So the runtime knows
  the architecture.
- **Second-hand history:** v0.12.2 could not run Gemma 4 (PLE, mixed head_dim 256/512, shared KV
  across 20 of 35 layers) ([elbruno blog](https://elbruno.com/2026/04/03/%f0%9f%8c%9f-gemma-4-is-here-and-my-c-library-is-almost-ready/);
  [ElBruno.LocalLLMs blocked-models.md](https://github.com/elbruno/ElBruno.LocalLLMs/blob/main/docs/blocked-models.md)).
  The v0.15.0 release notes include "Add per_layer_inputs support for Gemma4" (quoted in a
  [Dependabot PR](https://github.com/beckkenstschaft/Hexacode/pull/20)). I could not read
  GitHub's release notes directly.
- **Models:** no official Microsoft/onnxruntime-published Gemma 4 E2B GenAI model was found
  (HF API search for author `onnxruntime` and `microsoft`, 2026-12-03, returned none).
  - [onnx-community/gemma-4-E2B-it-ONNX](https://huggingface.co/onnx-community/gemma-4-E2B-it-ONNX) is a **Transformers.js-layout** export (no
    `genai_config.json`). Its q4 decoder is 1.86 GB, q4 `embed_tokens` 1.76 GB, plus vision and
    audio encoders; it is not directly loadable by ORT GenAI.
  - GenAI-layout builds exist from a Microsoft engineer's personal account
    (`justinchuby/gemma-4-e2b-it-onnx`: CPU/CUDA/WebGPU/OpenVINO variants, made with the
    `mobius` exporter, mislabelled `license:gemma`).
  - AMD publishes Ryzen AI NPU builds
    ([amd/gemma-4-e2b-it-mobius-int4_rai_1.9.0_npu](https://huggingface.co/amd/gemma-4-e2b-it-mobius-int4_rai_1.9.0_npu),
    with `genai_config.json`, updated 2026-11-05).
  - Conclusion: running Gemma 4 E2B on ORT GenAI today means **converting it ourselves or relying
    on community builds**. Validation is required.

**.NET API.** The `Model` / `Tokenizer` / `GeneratorParams` / `Generator` token loop (package
README). The managed `Microsoft.ML.OnnxRuntimeGenAI.dll` references
`Microsoft.Extensions.AI.IChatClient`, so it appears to ship an `IChatClient` adapter (string
evidence only).

**NativeAOT.** Neither `Microsoft.ML.OnnxRuntimeGenAI.dll` (0.20.0) nor
`Microsoft.ML.OnnxRuntime.dll` (1.32.0) carries `IsTrimmable` assembly metadata. No docs mention
AOT. The binding is P/Invoke-based and it includes a `JsonSerializerContext`. Status: **not declared
trim-safe; untested; a spike is needed.**

### 4. Other .NET options

**LLamaSharp** (llama.cpp / GGUF):
- **Release:** 0.30.0, **2026-10-17**, **MIT**, release note "Updated llama.cpp version to
  c0c7e147…" ([nuget](https://www.nuget.org/packages/LLamaSharp/0.30.0)).
- **Gemma 4:** per a search summary of its GitHub releases, 0.27.0 (2026-04-26) added "Qwen3.5/Gemma4
  support" and Windows arm64 CPU. The Gemma 4 part is confirmed by the version table in the
  `master` README ("v0.27.0 | Qwen3.5 & Gemma4", read 2026-12-03 from
  [raw README](https://raw.githubusercontent.com/SciSharp/LLamaSharp/master/README.md)). The same
  table already lists a `v1.0.0` row pinned to llama.cpp `b1b770d9`, which is not on NuGet yet
  (latest NuGet is 0.30.0). NuGet also skips 0.28.0 and 0.29.0.
- **Backends:** [`LLamaSharp.Backend.Cpu` 0.30.0](https://www.nuget.org/packages/LLamaSharp.Backend.Cpu/0.30.0) contains natives for win-x64 (noavx/avx/avx2/avx512),
  win-arm64, linux-x64 and linux-musl-x64 (all AVX levels), linux-arm64, **osx-arm64 including
  `libggml-metal.dylib`** and osx-x64 (including a rosetta2 variant). GPU backends:
  `.Backend.Cuda12`, `.Backend.Cuda13` (new in 0.30.0) and `.Backend.Vulkan` (plus
  `.Vulkan.Windows` / `.Vulkan.Linux`).
- **API:** targets netstandard2.0 and net10.0. It depends on `Microsoft.Extensions.AI.Abstractions`
  10.11.0 and references `IChatClient` / `IEmbeddingGenerator`. It has multimodal support (`libmtmd`).
- **NativeAOT:** no `IsTrimmable` metadata; no AOT statement found. Untested.
- **Caveat:** LLamaSharp pins a specific llama.cpp commit, so new architectures arrive only with
  LLamaSharp releases (historically every few months).

**Microsoft.Extensions.AI** (MEAI):
- **Release:** `Microsoft.Extensions.AI` / `.Abstractions` 11.0.1 (**2026-11-21**), **MIT**, with
  builds for net8.0, net9.0, net10.0 and **net11.0**. Both assemblies carry `IsTrimmable` metadata
  ([nuget](https://www.nuget.org/packages/Microsoft.Extensions.AI)).
- **Role:** this is the de facto abstraction (`IChatClient`, `IEmbeddingGenerator`, middleware for
  function calling, caching and telemetry) that ORT GenAI, LLamaSharp, OllamaSharp and the OpenAI
  .NET SDK plug into.
- **Avoid** [`Microsoft.Extensions.AI.Ollama`](https://www.nuget.org/packages/Microsoft.Extensions.AI.Ollama); its last version is 9.7.0-preview.1.25356.2 (2025).
  Use OllamaSharp instead.

**Foundry Local** (Microsoft):
- **Release:** C# SDK [`Microsoft.AI.Foundry.Local` 2.5.0](https://www.nuget.org/packages/Microsoft.AI.Foundry.Local/2.5.0)
  (**2026-11-17**), **MIT**. It depends on
  `Microsoft.AI.Foundry.Local.Runtime` 2.5.0, which depends on ORT 1.32.0 and
  `Microsoft.ML.OnnxRuntimeGenAI.Foundry` 0.20.0, and on `Betalgo.Ranul.OpenAI`.
- **Runtime package:** natives for win-x64/arm64 (bundling `Microsoft.Windows.AI.MachineLearning.dll`),
  linux-x64/arm64 and osx-arm64. Its own description: "Windows (x64, ARM64), Linux (x64, ARM64
  CPU-only), and macOS (ARM64)."
- **Windows ML is now built in:** the older Windows-only `Microsoft.AI.Foundry.Local.WinML` stopped
  at 1.2.4 (2026-07-30). The 2.x runtime bundles the Windows ML DLL itself, and the docs say no
  separate WinML package is needed. The docs' sample csproj still uses a Windows TFM
  (`net9.0-windows10.0.19041.0`) on Windows, so the multi-targeting implication is the same as for
  Windows ML directly.
- **Docs** ([SDK reference](https://learn.microsoft.com/en-us/azure/foundry-local/reference/reference-sdk-current),
  ms.date 2026-10-22):
  - It "doesn't require the Foundry Local CLI", so the app is self-contained, adding about 20 MB.
  - Automatic EP download on Windows (CUDA, Vitis, QNN, OpenVINO, TensorRT).
  - "Metal support via WebGpu (macOS)".
  - Catalog download with "automatically hardware-optimized model selection".
  - Optional REST server.
  - Linux GPU through extra `OnnxRuntime.Gpu` / `OnnxRuntimeGenAI.Cuda` references.
- **NativeAOT:** the SDK assembly carries `IsTrimmable` metadata and a `JsonSerializerContext`; this
  is the most AOT-friendly in-process option found, but it is still untested.
- **Catalog:** the April 2026 GA post lists GPT-OSS, Qwen, Whisper, DeepSeek, Mistral and Phi
  ([GA blog](https://devblogs.microsoft.com/foundry/foundry-local-ga/), via search summary).
  **Gemma 4 was not confirmed in the Foundry Local catalog.** A Foundry-Local GitHub issue
  requesting it was seen only via a mirror. Microsoft's Gemma 4 announcement for (cloud) Foundry
  is dated 2026-04-14
  ([techcommunity](https://techcommunity.microsoft.com/blog/azure-ai-foundry-blog/gemma-4-now-available-in-microsoft-foundry/4510984), via search only).
- **Model downloads** come from Microsoft's catalog (a network dependency). Whether you can load
  your own models (BYO) is not verified for v2.

**Ollama (external backend)**:
- **What it is:** a separate local server with an HTTP API and an OpenAI-compatible API. It serves
  `gemma4:e2b` today ([library](https://ollama.com/library/gemma4)).
- **Version:** latest stable is reportedly 0.40.19 (2026-11-26), per Wikipedia's infobox via search;
  not verified on GitHub. The minimum version for `gemma4` is not stated on the page.
- **Client:** **OllamaSharp** 5.5.2 (2026-11-05). It implements `IChatClient` and
  `IEmbeddingGenerator`, and has "Opt-in support for Native AOT" (pass a custom
  `JsonSerializerContext`) ([nuget](https://www.nuget.org/packages/OllamaSharp)). Its assemblies
  carry no `IsTrimmable` metadata. Licence: **MIT** (the `LICENSE` file inside the 5.5.2 nupkg,
  checked 2026-12-03).
- **Pros:** no native inference code in xTerminal; GPU support (CUDA/ROCm/Metal/Vulkan) is Ollama's
  problem; the model is shared with the user's other tools; **NativeAOT-neutral** (HTTP only).
- **Cons:** the user must install and run Ollama; there is a daemon and a port; and it is not
  "Windows ML powered".

### 5. A cross-platform backend abstraction (design sketch, no code)

The layering below keeps the AI optional and cross-platform. It also keeps NativeAOT choices open.

| Layer | Content |
|---|---|
| Contract | `Microsoft.Extensions.AI.IChatClient` (+ `IEmbeddingGenerator` for command-library search). Add a small app-level `IAssistantBackend` only for things MEAI lacks: model discovery, download with progress, load/unload, capability flags (vision/audio/tools), memory estimate. |
| Middleware | MEAI pipeline: function invocation (tools such as "run command", "explain error"), logging, optional caching, and a prompt policy that strips secrets before inference (Q-034). |
| Backends (separate assemblies, loaded by config) | (a) **Windows ML**: ORT GenAI WinML (ONNX) or Foundry Local (which uses Windows ML on Windows), `net11.0-windows10.0.x`, Windows only. (b) **Cross-platform in-process**: LLamaSharp (GGUF; Metal/CUDA/Vulkan) or ORT GenAI CPU/CUDA, or Foundry Local. (c) **Out-of-process**: Ollama, Foundry Local REST, Windows ML's experimental Text Generation endpoint (OpenAI-compatible), or any OpenAI-compatible URL (LM Studio, llama-server). (d) Optional cloud. |
| Model store | One model id (e.g. "gemma-4-e2b-it") maps to per-backend artifacts: GGUF Q4_K_M (+ optional mmproj) for llama.cpp, ONNX GenAI folder for ORT, a catalog alias for Foundry, a tag for Ollama. Download on demand into a user cache with hash check. Don't bundle 3–5 GB in the installer. |

Why separate backend assemblies:
1. The ORT CPU and WinML packages are mutually exclusive.
2. The Windows ML package ships its own `Microsoft.ML.OnnxRuntime.dll`, which conflicts with
   `Microsoft.ML.OnnxRuntime`.
3. Windows ML needs a Windows TFM.
4. Native payloads are significant even for a single platform (RID):
   - ORT GenAI native: about 10–15 MB;
   - ORT native: about 35–48 MB (`libonnxruntime.so` linux-x64 34.8 MB, osx-arm64 47.6 MB);
   - Windows ML self-contained: about 41 MB;
   - Foundry Local: about 20 MB per its docs;
   - llama.cpp CPU set: a few MB per CPU variant.

   This is before the model (3–5 GB). Users who disable AI shouldn't pay for any of it.

If xTerminal is NativeAOT, backends can't be loaded as .NET plugins at runtime (see Q-006). The
choices are then to compile the chosen backends into each platform build, or to run inference in a
**sidecar process**. The sidecar can be a small .NET (JIT or AOT) helper speaking the same OpenAI
HTTP or JSON-RPC protocol, or Ollama/Foundry REST itself. A sidecar also isolates crashes and memory
from the terminal UI process.

## Options compared

| Option | Platforms | NativeAOT compatible? | Licence | Maturity / activity (as of 2026-12-03) | Notes |
|---|---|---|---|---|---|
| **Windows ML** (`Microsoft.Windows.AI.MachineLearning` / `Microsoft.WindowsAppSDK.ML`) + ORT GenAI WinML | Windows 10 1809/1903+ x64/ARM64; vendor EPs need Win11 24H2+ | Undocumented. Projection is `IsTrimmable`; ORT managed is not. Untested. | Microsoft Software License Terms ("solely for use on Windows"); GenAI MIT | GA since 2025-09; WinAppSDK.ML 2.7.0 (2026-11-17); GenAI 0.20.0 "0.x preview" | Best Windows HW coverage (NPU/GPU via auto-downloaded EPs). Unpackaged self-contained supported (+~41 MB). Needs Windows TFM. Gemma 4 E2B ONNX only via community/self-conversion. |
| **Windows ML Text Generation API (llama.cpp/GGUF)** | Windows only | Unknown | Microsoft terms | **Experimental** (2.7.2021-experimental, announced 2026-10-07) | Same GGUF as the cross-platform path; OpenAI-compatible endpoint. Not production-ready. |
| **ONNX Runtime GenAI** (CPU/CUDA) | win-x64/arm64, linux-x64/arm64, osx-arm64 (no osx-x64), iOS, Android | Not declared trimmable; untested | MIT | 0.20.0 (2026-11-14), frequent releases, still 0.x | Runtime has `gemma4*` model types. CPU vs CUDA vs WinML packages are mutually exclusive. macOS GPU path unclear. |
| **LLamaSharp** (llama.cpp) | win-x64/arm64, linux-x64/arm64/musl, osx-arm64 (Metal), osx-x64 | Not declared trimmable; untested | MIT | 0.30.0 (2026-10-17); Gemma 4 since 0.27.0 | Most direct Gemma 4 GGUF route (Google QAT Q4_0 3.35 GB + 0.99 GB mmproj; Unsloth Q4_K_M 3.11 GB). CUDA12/13, Vulkan backends. Lags upstream llama.cpp. |
| **Foundry Local SDK** | Windows x64/ARM64 (via Windows ML), Linux x64/ARM64 (CPU; CUDA via extra pkgs), macOS arm64 (WebGPU/Metal) | SDK assembly is `IsTrimmable`; runtime is native. Untested. | MIT (SDK and runtime nupkgs) | 2.5.0 (2026-11-17); GA April 2026 | In-process; uses Windows ML on Windows (separate `.WinML` package discontinued after 1.2.4). Catalog with automatic hardware-variant selection, optional REST. Gemma 4 not confirmed in catalog. Model source is Microsoft's catalog. |
| **Ollama + OllamaSharp** | Ollama: Windows, macOS, Linux | Yes in effect: out-of-process HTTP; OllamaSharp "opt-in Native AOT" | Ollama MIT; OllamaSharp MIT (both checked 2026-12-03) | Ollama ~0.40.x (Nov 2026, unverified); OllamaSharp 5.5.2 (2026-11-05) | `gemma4:e2b` 4.6 GB ready to pull. Requires user-installed daemon. |
| **Microsoft.Extensions.AI** (abstraction) | All | `IsTrimmable`; net11.0 build | MIT | 11.0.1 (2026-11-21) | The seam all of the above plug into. |

## Implications for the design

- **Q-004 (AI runtime vs. cross-platform):** the research supports the **backend abstraction**
  option. Windows ML cannot run on macOS or Linux; this is both technical and contractual (the
  licence says "solely for use on Windows"). "WindowsML-powered" should become **"Windows ML on
  Windows; an equivalent local runtime elsewhere"**, behind `IChatClient`.
- **Model choice:** recommend **Gemma 4 E2B-it** (Apache 2.0, not gated) as the default, with
  **E4B** as an optional "quality" tier. A "lighter" tier could be E2B text-only (drop the
  vision/audio encoders) or a non-Gemma small model with first-party ONNX builds. Prefer Gemma 4
  over Gemma 3n: newer, simpler licence, wider runtime support.
- **Model distribution:** download on demand, not bundled. Expect 3–5 GB per model and, as an
  estimate (not measured), about 3–4 GB of RAM at Q4 with a modest context. Provide a settings-panel model manager with size/RAM estimates
  and a "disable AI" switch so non-AI users pay nothing.
- **Format strategy: an open decision for the owner.** GGUF is the format with first-class Gemma 4
  support everywhere: Google ships an official QAT Q4_0 GGUF, and it runs on llama.cpp, LLamaSharp,
  Ollama, and now experimentally Windows ML. ONNX for Gemma 4 E2B in ORT GenAI layout requires
  self-conversion or community builds today. Two strategies:
  - **(A) "Windows ML first"**, matching the owner's note. Windows uses ORT GenAI WinML (or Foundry
    Local) with a Gemma 4 E2B ONNX build that we convert or validate ourselves. macOS and Linux use
    ORT GenAI CPU/CUDA with the same ONNX model. One format; best NPU/GPU coverage on Windows.
    Costs: we own the ONNX conversion and validation; the GenAI API is still 0.x; the macOS GPU path
    is unclear; no Intel Mac builds.
  - **(B) "GGUF first"**: LLamaSharp on all platforms with Google's QAT GGUF. Gemma 4 works today,
    with Metal, CUDA and Vulkan. Costs: on Windows this is not "Windows ML" (no NPU); LLamaSharp
    lags llama.cpp. Windows ML can be added later via its GGUF Text Generation API once it leaves
    experimental, reusing the same file.

  In both cases, keep Ollama or an OpenAI-compatible endpoint as an optional backend.
- **Q-006 (R2R vs. NativeAOT):** none of the in-process inference bindings (ORT GenAI, ORT,
  LLamaSharp) declare themselves trim-safe. If the app is NativeAOT, either spike each binding under
  `PublishAot`, or run inference out of process (sidecar or Ollama/Foundry REST). The sidecar
  approach also fits an out-of-process extension model and isolates multi-GB memory from the UI.
- **Project structure:** a Windows ML backend needs a `net11.0-windows10.0.x` TFM. Keep it in a
  separate Windows-only project, or multi-target the app. ORT CPU, ORT WinML and Windows ML's own
  ORT copy must not end up in the same output, so use per-RID/per-OS package references.
- **Q-034 (security/privacy):** all candidates run locally. Foundry Local and Ollama download models
  from vendor catalogs, and Windows ML EPs come via Windows Update. Document these network touch
  points. The Windows ML licence includes a data-collection clause (section 2), worth noting for a
  privacy-sensitive terminal.
- **Q-032 (licence/distribution):** if xTerminal is GPL-licensed, the Windows ML licence's
  distribution clauses 5(b)(ii) and 5(c)(ii) need legal review (quoted in Findings). MIT/Apache
  options (ORT GenAI, LLamaSharp, llama.cpp, Foundry Local SDK, Gemma 4) have no such issue.
  The FSF licence list says Apache-2.0 is "compatible with version 3 of the GNU GPL" but not with
  GPLv2, and that Expat ("MIT") is "compatible with the GNU GPL"
  ([FSF list mirror](https://www.southampton.ac.uk/~qs2g22/mirror/www.gnu.org/licenses/license-list.html),
  page dated 2026-04-22; gnu.org itself was unreachable on 2026-12-03).

## Uncertainties

- **NativeAOT** for Windows ML, ORT GenAI, LLamaSharp and the Foundry Local SDK is untested; there
  was no .NET SDK in this environment. Only `IsTrimmable` metadata was checked; `IsAotCompatible`
  is a build property and is not visible in assemblies.
- **Gemma 4 E2B on ORT GenAI end-to-end.** The runtime contains `gemma4` model types (0.20.0), but I
  could not confirm an official model, or which release first ran E2B correctly. GitHub release
  notes were unreachable; the v0.15.0 note is second-hand.
- **The Windows ML Text Generation API (GGUF)** .NET surface, packaging and stability: experimental,
  known only from one blog post.
- **macOS GPU acceleration** for ORT GenAI (CoreML vs. WebGPU) is unverified, and there are no Intel
  Mac (osx-x64) ORT builds. LLamaSharp has osx-x64.
- **Ollama vs. Unsloth size gap** (4.6 GB vs 3.11 GB Q4_K_M) is unexplained; bundled projector is a
  hypothesis.
- **Whether Gemma 4 is in the Foundry Local catalog**, and whether Foundry Local v2 accepts
  user-supplied (BYO) models.
- **Not verified:** the Ollama latest version (0.40.19, Wikipedia only) and the Windows ML EP
  "D-week" servicing detail. (Ollama's and OllamaSharp's licences and LLamaSharp's 0.27.0 Gemma 4
  support were confirmed in the fact-check pass; see below.)
- **Not re-read:** the Gemma Terms of Use text. Only relevant if Gemma 3n is chosen.
- **Not measured:** RAM and tokens/s for E2B on typical hardware. Google's table is weights-only
  (plus about 20% overhead). KV cache at long contexts can add several GB; E2B's sliding window
  (512) and shared KV (15 of 35 layers own a cache) reduce this, but no number was verified.
- **Not inspected:** the `.Cuda` ORT GenAI package's RIDs.

## Fact-check notes

Fact-check pass on 2026-12-03 (a separate skeptical pass, trying to refute the key claims from
primary sources). Some web pages were read through a summarising fetch tool. Those items are
marked "(page summary)"; everything else was read directly (NuGet API, nupkg contents, raw files).

**Confirmed**
- **Gemma 4 release, licence and sizes.** Dated 2026-04-02, "released under a commercially
  permissive Apache 2.0 license", in E2B, E4B, 26B MoE and 31B Dense
  ([Google blog](https://blog.google/innovation-and-ai/technology/developers-tools/gemma-4/), page
  summary).
- **E2B figures.** 2.3B effective (5.1B with embeddings), 35 layers, 128K context, text/image/audio.
  The card also lists the 12B Unified model
  ([model card](https://gemma.ai/models/gemma-4/model-card/), page summary).
- **Memory table.** 11.4 / 5.7 / 2.9 / 1.1 / 0.84 GB, with about 20% overhead and no KV cache
  ([gemma.ai](https://gemma.ai/models/gemma-4/), page summary).
- **Google's QAT GGUF.** The Hugging Face API file list shows `gemma-4-E2B_q4_0-it.gguf` at
  3,349,516,256 bytes and `gemma-4-E2B-it-mmproj.gguf` at 986,833,664 bytes. The repo is
  `gated: false` and `apache-2.0`, last modified 2026-07-17
  ([HF API](https://huggingface.co/api/models/google/gemma-4-E2B-it-qat-q4_0-gguf/tree/main)).
- **Windows ML scope.** Windows ML is the "Windows-supported and maintained copy of ONNX Runtime".
  It runs on Windows PCs (x64 and ARM64) and Windows Server. CPU and DirectML are supported on all
  supported Windows versions, and hardware-optimised NPU/GPU EPs need 24H2 (build 26100) or later.
  There is **no non-Windows support**
  ([overview](https://learn.microsoft.com/en-us/windows/ai/new-windows-ml/overview), ms.date
  2026-11-13).
- **Windows ML deployment.** Self-contained adds about 41 MB, and both unpackaged and MSIX are
  supported. It needs .NET 8+ and a Windows TFM: 17763 for `Microsoft.WindowsAppSDK.ML`, 18362 for
  the standalone `Microsoft.Windows.AI.MachineLearning`
  ([deploy page](https://learn.microsoft.com/en-us/windows/ai/new-windows-ml/distributing-your-app),
  ms.date 2026-07-28). The file already states both TFMs.
  - **Newer prerelease:** NuGet now also lists `Microsoft.WindowsAppSDK.ML` 2.7.1-experimental
    (2026-12-01).
- **Windows ML licence.** "solely for use on Windows" is confirmed from `license.txt` in the 2.6.93
  nupkg. The earlier paraphrase ("forbids distributing it in a way that would subject it to a
  copyleft licence") has been replaced with the verbatim text of clauses 5(b)(ii) and 5(c)(ii) in
  Findings. How those clauses interact with GPLv3 is a legal question.
- **Windows ML GGUF.** The post says "Windows adds experimental llama.cpp support to Windows ML so
  you can run GGUF models locally". It describes a Text Generation API that accepts GGUF and ONNX
  and an OpenAI-compatible endpoint, under "Windows ML 2.7.2021 Experimental" (post dated
  2026-10-07, [devblog](https://devblogs.microsoft.com/foundry-on-windows/build-on-winml-oct-7-26/),
  page summary). NuGet shows `Microsoft.Windows.AI.MachineLearning` 2.7.2021-experimental
  published 2026-10-07, with a single `net8.0-windows10.0.17763` dependency group.
- **ONNX Runtime GenAI 0.20.0.**
  - Published 2026-11-14. The managed package's LICENSE is MIT.
  - The main nupkg's `runtimes/` holds win-x64, win-arm64, linux-x64, linux-arm64, osx-arm64, ios
    (xcframework) and android (aar). There is no osx-x64.
  - `libonnxruntime-genai.so` (linux-x64) contains the strings `gemma4`, `gemma4_text` and
    `gemma4_unified`.
- **LLamaSharp.** 0.30.0 was published 2026-10-17 under MIT, and Gemma 4 support has been there
  since 0.27.0 (README table). llama.cpp itself is MIT
  ([LICENSE](https://raw.githubusercontent.com/ggml-org/llama.cpp/master/LICENSE)), so the llama.cpp
  route raises no licence conflict with GPLv3. The Gemma 4 weights are Apache-2.0. The FSF lists
  Apache-2.0 as GPLv3-compatible and Expat/MIT as GPL-compatible (mirror of the FSF licence list,
  dated 2026-04-22, linked above).
- **OllamaSharp 5.5.2** (2026-11-05). It is MIT, and its README says "Opt-in support for Native AOT"
  via a custom `JsonSerializerContext`. Ollama itself is MIT
  ([LICENSE](https://raw.githubusercontent.com/ollama/ollama/main/LICENSE)).

**Not re-checked in this pass:** the Ollama tag sizes (4.6 / 4.3 / 6.0 / 6.6 GB), the Foundry Local
SDK claims (in-process, about 20 MB, macOS WebGPU/Metal), the "0.x preview" wording on the GenAI
WinML page, and Unsloth and ONNX community model sizes.
