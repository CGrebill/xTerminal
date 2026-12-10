# Spike LIST (S-18) and the GPU/latency parts of S-08 (roadmap M0). Publishes the spike self-contained and
# ReadyToRun (how the app ships, D-005, D-029), then runs every measurement and writes the report to results\.
# Usage (from the repository root): powershell -ExecutionPolicy Bypass -File spikes\LIST-UI\run.ps1
# Extra options go to the tool, e.g.: ... run.ps1 -Note "144 Hz monitor" --keys 2000
param(
    [string]$Out = "",
    [string]$Note = "",
    [Parameter(ValueFromRemainingArguments = $true)][string[]]$Rest = @()
)
$ErrorActionPreference = 'Stop'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_NOLOGO = '1'
$env:AVALONIA_TELEMETRY_OPTOUT = '1'
$here = $PSScriptRoot
$project = Join-Path $here 'LIST.UI\LIST.UI.csproj'
$publish = Join-Path $here 'publish\win-x64'
dotnet publish $project -c Release -r win-x64 --self-contained -p:PublishReadyToRun=true -o $publish
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
if (-not $Out) { $Out = Join-Path $here ("results\LIST-windows-{0}.md" -f (Get-Date -Format 'yyyyMMdd-HHmm')) }
$reportArgs = @('report', '--out', $Out)
if ($Note) { $reportArgs += @('--note', $Note) }
$reportArgs += $Rest
& (Join-Path $publish 'LIST.UI.exe') @reportArgs
exit $LASTEXITCODE
