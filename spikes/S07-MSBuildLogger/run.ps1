# Spike S-07 (roadmap M0): MSBuild logger. Builds the logger for each target framework, builds copies of the
# fixture with every installed SDK and writes the report to results\.
# Usage (from the repository root): powershell -ExecutionPolicy Bypass -File spikes\S07-MSBuildLogger\run.ps1
param([string]$Out = "", [string]$Note = "")
$ErrorActionPreference = 'Stop'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_NOLOGO = '1'
$runnerArgs = @()
if ($Out) { $runnerArgs += @('--out', $Out) }
if ($Note) { $runnerArgs += @('--note', $Note) }
dotnet run --project (Join-Path $PSScriptRoot 'S07.Runner\S07.Runner.csproj') -c Release '--' @runnerArgs
exit $LASTEXITCODE
