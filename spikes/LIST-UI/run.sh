#!/usr/bin/env bash
# Spike LIST (S-18) and S-08 GPU/latency parts: Linux version of run.ps1 (used for container runs).
# Publishes self-contained ReadyToRun for linux-x64 and runs the report. Without a display it uses xvfb-run.
# Usage: spikes/LIST-UI/run.sh [--container] [--note "..."] [--keys 1000] ...
set -euo pipefail
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 AVALONIA_TELEMETRY_OPTOUT=1
here="$(cd "$(dirname "$0")" && pwd)"
publish="$here/publish/linux-x64"
dotnet publish "$here/LIST.UI/LIST.UI.csproj" -c Release -r linux-x64 --self-contained -p:PublishReadyToRun=true -o "$publish"
out="$here/results/LIST-linux-$(date +%Y%m%d-%H%M).md"
if [ -z "${DISPLAY:-}" ] && command -v xvfb-run >/dev/null; then
  exec xvfb-run -a -s "-screen 0 1920x1080x24" "$publish/LIST.UI" report --out "$out" "$@"
fi
exec "$publish/LIST.UI" report --out "$out" "$@"
