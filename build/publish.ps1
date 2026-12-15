<#
.SYNOPSIS
    Publishes xTerminal.exe for a release: self-contained, ReadyToRun, untrimmed, with xterminal-bridge.exe next to it.

.DESCRIPTION
    Architecture 10.8; D-005, D-029. The app is published self-contained (the .NET runtime is
    bundled) and ReadyToRun, and never trimmed (plugins need the full framework). The output folder
    is deleted first, so nothing stale ends up in the installer. The installer
    (build/installer/xTerminal.iss) packs this folder into {app}\app.

    xterminal-bridge.exe (src/XTerminal.Helpers, build plan 7.4) is published NativeAOT for the same
    runtime and copied next to xTerminal.exe, where the app looks for it. NativeAOT can't
    cross-compile to Windows, so this script publishes it on Windows only; build/publish.sh says so.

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

# The bridge that sends Ctrl+C to a captured program's console (NativeAOT; build plan 7.4).
if ($Runtime.StartsWith('win')) {
    $onWindows = ($PSVersionTable.PSVersion.Major -lt 6) -or $IsWindows
    if (-not $onWindows) {
        throw 'xterminal-bridge.exe is published NativeAOT, which needs Windows for a win-* runtime.'
    }

    $helpers = Join-Path $root (Join-Path 'src' (Join-Path 'XTerminal.Helpers' 'XTerminal.Helpers.csproj'))
    $helpersOut = Join-Path (Join-Path $root 'artifacts') (Join-Path 'publish' 'helpers')
    if (Test-Path -LiteralPath $helpersOut) {
        Remove-Item -LiteralPath $helpersOut -Recurse -Force
    }

    Write-Host "Publishing xterminal-bridge.exe ($Runtime, NativeAOT)"
    & dotnet publish $helpers --configuration $Configuration --runtime $Runtime --output $helpersOut "-p:Version=$Version"
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet publish of the bridge failed with exit code $LASTEXITCODE."
    }

    $bridge = Join-Path $helpersOut 'xterminal-bridge.exe'
    if (-not (Test-Path -LiteralPath $bridge)) {
        throw "The bridge publish finished but $bridge is missing."
    }
    Copy-Item -LiteralPath $bridge -Destination $Output
    Write-Host "Published $(Join-Path $Output 'xterminal-bridge.exe')"
}
