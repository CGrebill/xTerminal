#!/usr/bin/env bash
# Spike S-12 (roadmap M0): git status cost, Linux version of run.ps1 (used for container runs).
# Usage: spikes/S12-GitStatus/run.sh [--runs 20] [--dir /path] [--note "..."]
set -euo pipefail
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
here="$(cd "$(dirname "$0")" && pwd)"
dotnet run --project "$here/S12.GitStatus/S12.GitStatus.csproj" -c Release -- "$@"
