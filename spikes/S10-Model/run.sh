#!/usr/bin/env bash
# Spike S-10 (roadmap M0): local model, Linux version of run.ps1 (used for container runs; CPU mode only by default).
# Usage: spikes/S10-Model/run.sh --model /path/to/gemma-4-E2B_q4_0-it.gguf [--modes cpu] [--note "..."]
set -euo pipefail
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
here="$(cd "$(dirname "$0")" && pwd)"
dotnet run --project "$here/S10.Model/S10.Model.csproj" -c Release -- "$@"
