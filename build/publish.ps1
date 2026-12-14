<#
.SYNOPSIS
    Publishes xTerminal.exe for a release: self-contained, ReadyToRun, untrimmed.

.DESCRIPTION
    Architecture 10.8; D-005, D-029. The app is published self-contained (the .NET runtime is
    bundled) and ReadyToRun, and never trimmed (plugins need the full framework). The output folder
    is deleted first, so nothing stale ends up in the installer. The installer
    (build/installer/xTerminal.iss) packs this folder into {app}\app.

    Written for Windows PowerShell 5.1 and PowerShell 7. build/publish.sh does the same on Linux and
    macOS (a win-x64 ReadyToRun publish cross-compiles there).

.PARAMETER Version
    The version to stamp into the app, in SemVer form without a leading v (1.2.3, 0.1.0-preview.1).

.PARAMETER Runtime
    The runtime identifier. Windows 11 x64 is the only supported platform (D-068).

.PARAMETER Output
    The output folder. Defaults to artifacts/publish/app under the repository root.

.EXAMPLE
    ./build/publish.ps1 -Version 0.1.0
#>
[CmdletBinding()]
param(
    [string] $Version = '0.0.0-dev',
    [string] $Configuration = 'Release',
    [string] $Runtime = 'win-x64',
    [string] $Output
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

if ($Version -notmatch '^\d+\.\d+\.\d+(-[0-9A-Za-z.-]+)?$') {
    throw "Version '$Version' is not a SemVer version such as 1.2.3 or 0.1.0-preview.1 (no leading v)."
}

$root = Split-Path -Parent $PSScriptRoot
if (-not $Output) {
    $Output = Join-Path (Join-Path $root 'artifacts') (Join-Path 'publish' 'app')
}
$Output = [System.IO.Path]::GetFullPath($Output)
$project = Join-Path $root (Join-Path 'src' (Join-Path 'XTerminal.App' 'XTerminal.App.csproj'))

if (Test-Path -LiteralPath $Output) {
    Remove-Item -LiteralPath $Output -Recurse -Force
}

Write-Host "Publishing xTerminal $Version ($Runtime, self-contained, ReadyToRun) to $Output"
& dotnet publish $project `
    --configuration $Configuration `
    --runtime $Runtime `
    --self-contained true `
    --output $Output `
    "-p:Version=$Version" `
    -p:PublishReadyToRun=true `
    -p:PublishTrimmed=false `
    -p:PublishSingleFile=false `
    -p:PublishDocumentationFile=false `
    -p:PublishReferencesDocumentationFiles=false
if ($LASTEXITCODE -ne 0) {
    throw "dotnet publish failed with exit code $LASTEXITCODE."
}

$exeName = if ($Runtime.StartsWith('win')) { 'xTerminal.exe' } else { 'xTerminal' }
$exe = Join-Path $Output $exeName
if (-not (Test-Path -LiteralPath $exe)) {
    throw "The publish finished but $exe is missing."
}
Write-Host "Published $exe"
