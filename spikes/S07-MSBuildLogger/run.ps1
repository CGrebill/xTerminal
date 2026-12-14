# Spike S-07 (roadmap M0): MSBuild logger. Builds the logger for each target framework, builds copies of the
# fixture with every installed SDK 10 or later (D-081), each in a clean MSBuild environment, and writes the report to
# results\ and stdout. Exit code 0 unless the harness itself failed (the fixture's Broken project fails on purpose).
# Usage (from the repository root): powershell -ExecutionPolicy Bypass -File spikes\S07-MSBuildLogger\run.ps1
# Options: -Out <file.md> -Note "<text>" -InheritEnv (diagnostic: reproduces the MSBuild environment leak)
param([string]$Out = "", [string]$Note = "", [switch]$InheritEnv)
$ErrorActionPreference = 'Stop'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_NOLOGO = '1'
$runnerArgs = @()
if ($Out) { $runnerArgs += @('--out', $Out) }
if ($Note) { $runnerArgs += @('--note', $Note) }
if ($InheritEnv) { $runnerArgs += '--inherit-env' }
# Progress lines go to stderr; Windows PowerShell can turn a native program's stderr into error records, so don't stop on
# them. The runner's exit code is the result.
$ErrorActionPreference = 'Continue'
dotnet run --project (Join-Path $PSScriptRoot 'S07.Runner\S07.Runner.csproj') -c Release '--' @runnerArgs
exit $LASTEXITCODE
