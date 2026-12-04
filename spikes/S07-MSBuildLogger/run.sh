#!/usr/bin/env bash
# Spike S-07 (roadmap M0): MSBuild logger, Linux version of run.ps1 (used for container runs).
# Usage: spikes/S07-MSBuildLogger/run.sh [--out file.md] [--note "..."]
set -euo pipefail
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
here="$(cd "$(dirname "$0")" && pwd)"
dotnet run --project "$here/S07.Runner/S07.Runner.csproj" -c Release -- "$@"
