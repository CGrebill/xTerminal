<#
.SYNOPSIS
    Makes sure Inno Setup 6 is installed (for CI). Uses an existing install when there is one,
    otherwise installs the pinned version with Chocolatey.

.DESCRIPTION
    AQ-49. Pinned so a new major version can't change the build without a commit. Inno Setup 7
    exists; moving to it is a separate change (check the .iss against its docs first).
#>
[CmdletBinding()]
param(
    [string] $ChocolateyVersion = '6.7.1'
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$candidates = foreach ($base in @(${env:ProgramFiles(x86)}, $env:ProgramFiles)) {
    if ($base) { Join-Path $base 'Inno Setup 6\ISCC.exe' }
}
# xTerminal.iss needs 6.3 or later (the x64compatible architecture identifier).
$minimum = [version]'6.3.0'
$found = $candidates | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
$chocoArgs = @('install', 'innosetup', '--version', $ChocolateyVersion, '--yes', '--no-progress')
if ($found) {
    $info = (Get-Item -LiteralPath $found).VersionInfo
    $installed = [version]::new($info.FileMajorPart, $info.FileMinorPart, $info.FileBuildPart)
    if ($installed -ge $minimum) {
        Write-Host "Inno Setup $installed is already installed: $found"
        return
    }
    Write-Host "Inno Setup $installed at $found is older than $minimum; replacing it."
    $chocoArgs += '--force'
}

Write-Host "Installing Inno Setup $ChocolateyVersion with Chocolatey"
& choco @chocoArgs
if ($LASTEXITCODE -ne 0) {
    throw "choco install innosetup failed with exit code $LASTEXITCODE."
}
$found = $candidates | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
if (-not $found) {
    throw 'Inno Setup was installed but ISCC.exe is not in an "Inno Setup 6" folder.'
}
Write-Host "Installed: $found"
