# Spike S-10 (roadmap M0): local model. Runs the full GPU (Vulkan), partial offload and CPU modes, each in its own
# process, and writes the report to results\.
# Usage (from the repository root):
#   powershell -ExecutionPolicy Bypass -File spikes\S10-Model\run.ps1 --model C:\Models\gemma-4-E2B_q4_0-it.gguf
# Extra options go to the tool, e.g.: ... run.ps1 --model <file> --modes full,cpu --partial-layers 24
$ErrorActionPreference = 'Stop'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_NOLOGO = '1'
dotnet run --project (Join-Path $PSScriptRoot 'S10.Model\S10.Model.csproj') -c Release '--' @args
exit $LASTEXITCODE
