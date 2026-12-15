#!/usr/bin/env bash
# Publishes xTerminal.exe for a release: self-contained, ReadyToRun, untrimmed (architecture 10.8; D-005, D-029).
# The same as build/publish.ps1, for Linux and macOS. A win-x64 ReadyToRun publish cross-compiles here: the SDK
# restores the crossgen2 package for the build machine.
#
# Usage: build/publish.sh [--version <semver>] [--configuration <name>] [--runtime <rid>] [--output <folder>]
#   --version        the version to stamp into the app, without a leading v (default 0.0.0-dev)
#   --configuration  default Release
#   --runtime        default win-x64 (Windows 11 x64 is the only supported platform, D-068)
#   --output         default artifacts/publish/app under the repository root; deleted first
set -euo pipefail

version="0.0.0-dev"
configuration="Release"
runtime="win-x64"
output=""

usage() {
  sed -n '6,10p' "$0" | sed 's/^# \{0,1\}//'
}

while [ $# -gt 0 ]; do
  case "$1" in
    --version) version="${2:?--version needs a value}"; shift 2 ;;
    --configuration) configuration="${2:?--configuration needs a value}"; shift 2 ;;
    --runtime) runtime="${2:?--runtime needs a value}"; shift 2 ;;
    --output) output="${2:?--output needs a value}"; shift 2 ;;
    -h|--help) usage; exit 0 ;;
    *) echo "Unknown option '$1'." >&2; usage >&2; exit 2 ;;
  esac
done

if ! [[ "$version" =~ ^[0-9]+\.[0-9]+\.[0-9]+(-[0-9A-Za-z.-]+)?$ ]]; then
  echo "Version '$version' is not a SemVer version such as 1.2.3 or 0.1.0-preview.1 (no leading v)." >&2
  exit 2
fi

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
if [ -z "$output" ]; then
  output="$root/artifacts/publish/app"
fi
mkdir -p "$(dirname "$output")"
output="$(cd "$(dirname "$output")" && pwd)/$(basename "$output")"

rm -rf "$output"

echo "Publishing xTerminal $version ($runtime, self-contained, ReadyToRun) to $output"
dotnet publish "$root/src/XTerminal.App/XTerminal.App.csproj" \
  --configuration "$configuration" \
  --runtime "$runtime" \
  --self-contained true \
  --output "$output" \
  "-p:Version=$version" \
  -p:PublishReadyToRun=true \
  -p:PublishTrimmed=false \
  -p:PublishSingleFile=false \
  -p:PublishDocumentationFile=false \
  -p:PublishReferencesDocumentationFiles=false

case "$runtime" in
  win-*) exe="$output/xTerminal.exe" ;;
  *) exe="$output/xTerminal" ;;
esac
if [ ! -f "$exe" ]; then
  echo "The publish finished but $exe is missing." >&2
  exit 1
fi
echo "Published $exe"

# xterminal-bridge.exe (build plan 7.4) is published NativeAOT, which can't cross-compile to Windows: build/publish.ps1
# publishes it on Windows. Without it, Stop ends programs at once instead of sending Ctrl+C first.
case "$runtime" in
  win-*) echo "xterminal-bridge.exe is published on Windows only (NativeAOT): run build/publish.ps1 there for a complete app folder." ;;
esac
