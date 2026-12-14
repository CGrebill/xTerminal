<#
.SYNOPSIS
    Builds the xTerminal installer from a publish folder with Inno Setup 6 (ISCC.exe).

.DESCRIPTION
    Architecture 10.8; D-031, D-040, D-042; AQ-49. Run build/publish.ps1 first. Writes
    artifacts/installer/xTerminal-<Version>-win-x64-setup.exe and a .sha256 file next to it, and
    prints the installer's path as the last line of output.

    ISCC.exe is looked up in this order: -Iscc, PATH, then the default "Inno Setup 6" folders.
    The script is written for Inno Setup 6; build/installer/install-inno-setup.ps1 installs the
    pinned version in CI.

.PARAMETER Version
    The app version, in SemVer form without a leading v. Must match the version given to publish.

.EXAMPLE
    ./build/publish.ps1 -Version 0.1.0
    ./build/installer/build-installer.ps1 -Version 0.1.0
#>
[CmdletBinding()]
param(
    [string] $Version = '0.0.0-dev',
    [string] $PublishDir,
    [string] $OutputDir,
    [string] $Iscc
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

if ($Version -notmatch '^(\d+)\.(\d+)\.(\d+)(-[0-9A-Za-z.-]+)?$') {
    throw "Version '$Version' is not a SemVer version such as 1.2.3 or 0.1.0-preview.1 (no leading v)."
}
# The Windows version resource takes numbers only: 1.2.3-preview.1 becomes 1.2.3.0.
$fileVersion = '{0}.{1}.{2}.0' -f $Matches[1], $Matches[2], $Matches[3]

$root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
if (-not $PublishDir) { $PublishDir = Join-Path $root 'artifacts\publish\app' }
if (-not $OutputDir) { $OutputDir = Join-Path $root 'artifacts\installer' }
$PublishDir = [System.IO.Path]::GetFullPath($PublishDir)
$OutputDir = [System.IO.Path]::GetFullPath($OutputDir)
$script = Join-Path $PSScriptRoot 'xTerminal.iss'

if (-not (Test-Path -LiteralPath (Join-Path $PublishDir 'xTerminal.exe'))) {
    throw "xTerminal.exe is not in $PublishDir. Run build/publish.ps1 first."
}

if (-not $Iscc) {
    $onPath = Get-Command 'ISCC.exe' -ErrorAction SilentlyContinue
    $candidates = @()
    if ($onPath) { $candidates += $onPath.Source }
    foreach ($base in @(${env:ProgramFiles(x86)}, $env:ProgramFiles, (Join-Path $env:LOCALAPPDATA 'Programs'))) {
        if ($base) { $candidates += Join-Path $base 'Inno Setup 6\ISCC.exe' }
    }
    $Iscc = $candidates | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
    if (-not $Iscc) {
        throw 'ISCC.exe (Inno Setup 6) was not found. Install Inno Setup 6 or pass -Iscc <path>.'
    }
}

$installer = Join-Path $OutputDir "xTerminal-$Version-win-x64-setup.exe"
if (Test-Path -LiteralPath $installer) { Remove-Item -LiteralPath $installer -Force }

Write-Host "Building the installer for xTerminal $Version ($fileVersion) with $Iscc"
& $Iscc /Qp "/DAppVersion=$Version" "/DFileVersion=$fileVersion" "/DPublishDir=$PublishDir" "/DOutputDir=$OutputDir" $script | Out-Host
if ($LASTEXITCODE -ne 0) {
    throw "ISCC failed with exit code $LASTEXITCODE."
}
if (-not (Test-Path -LiteralPath $installer)) {
    throw "ISCC finished but $installer is missing."
}

$hash = (Get-FileHash -LiteralPath $installer -Algorithm SHA256).Hash.ToLowerInvariant()
$name = Split-Path -Leaf $installer
# The format sha256sum --check reads.
[System.IO.File]::WriteAllText("$installer.sha256", "$hash *$name`n", [System.Text.Encoding]::ASCII)
Write-Host "SHA-256 $hash"
Write-Output $installer
