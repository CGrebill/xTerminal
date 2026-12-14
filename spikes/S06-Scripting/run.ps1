# Spike S-06 (roadmap M0): script commands. Publishes the host twice, self-contained with ReadyToRun (how the
# app ships, D-005, D-029) and self-contained without it, then runs every measurement and writes the report.
# Usage (from the repository root): powershell -ExecutionPolicy Bypass -File spikes\S06-Scripting\run.ps1
param(
    [string]$Out = "",
    [int]$Cold = 5,
    [int]$Warm = 20,
    [int]$Reloads = 100,
    [string]$Note = ""
)
$ErrorActionPreference = 'Stop'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_NOLOGO = '1'
$here = $PSScriptRoot
$project = Join-Path $here 'S06.Host\S06.Host.csproj'
$rid = 'win-x64'
foreach ($variant in @(@{ Name = 'r2r'; R2R = 'true' }, @{ Name = 'jit'; R2R = 'false' })) {
    dotnet publish $project -c Release -r $rid --self-contained "-p:PublishReadyToRun=$($variant.R2R)" -o (Join-Path $here "publish\$($variant.Name)")
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
}
if (-not $Out) { $Out = Join-Path $here ("results\S06-windows-{0}.md" -f (Get-Date -Format 'yyyyMMdd-HHmm')) }
$r2r = Join-Path $here 'publish\r2r\S06.Host.exe'
$jit = Join-Path $here 'publish\jit\S06.Host.exe'
$reportArgs = @('report', '--variant', "r2r=$r2r", '--variant', "jit=$jit", '--out', $Out,
    '--cold', $Cold, '--warm', $Warm, '--reloads', $Reloads)
if ($Note) { $reportArgs += @('--note', $Note) }
& $r2r @reportArgs
exit $LASTEXITCODE
