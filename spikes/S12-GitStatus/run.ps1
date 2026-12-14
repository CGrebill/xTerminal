# Spike S-12 (roadmap M0): git status cost on a generated 10k-file repository. Writes the report to results\.
# Usage (from the repository root): powershell -ExecutionPolicy Bypass -File spikes\S12-GitStatus\run.ps1
# Extra options go to the tool, e.g.: ... run.ps1 --dir D:\dev --runs 20
$ErrorActionPreference = 'Stop'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_NOLOGO = '1'
dotnet run --project (Join-Path $PSScriptRoot 'S12.GitStatus\S12.GitStatus.csproj') -c Release '--' @args
exit $LASTEXITCODE
