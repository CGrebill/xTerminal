#!/usr/bin/env bash
# Spike S-06 (roadmap M0): script commands, Linux version of run.ps1 (used for container runs).
# Usage: spikes/S06-Scripting/run.sh [extra report options, e.g. --note "..."]
set -euo pipefail
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
here="$(cd "$(dirname "$0")" && pwd)"
project="$here/S06.Host/S06.Host.csproj"
rid="linux-x64"
dotnet publish "$project" -c Release -r "$rid" --self-contained -p:PublishReadyToRun=true -o "$here/publish/r2r"
dotnet publish "$project" -c Release -r "$rid" --self-contained -p:PublishReadyToRun=false -o "$here/publish/jit"
out="$here/results/S06-linux-$(date -u +%Y%m%d-%H%M).md"
"$here/publish/r2r/S06.Host" report --variant "r2r=$here/publish/r2r/S06.Host" --variant "jit=$here/publish/jit/S06.Host" --out "$out" "$@"
