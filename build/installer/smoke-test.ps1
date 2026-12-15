<#
.SYNOPSIS
    Installs, starts, upgrades and uninstalls the xTerminal installer silently, and checks each step.

.DESCRIPTION
    Roadmap M0 exit criterion 4 and spike S-16's install path; architecture 10.8; D-031, D-040.
    The install folder has spaces and non-ASCII characters in its name. Steps:

    1. Install (per-user, no elevation). Check app\xTerminal.exe, data\, the uninstaller, both
       Start menu entries and the per-user uninstall entry.
    2. Start the installed app: --version, --startup-probe, and --safe-mode --startup-probe must
       exit 0.
    3. Install again over it (an upgrade): data\ is kept, app\ is replaced wholesale.
    4. Uninstall silently without /DELETEDATA: app\ is gone, data\ is kept.
    5. Install again, then uninstall silently with /DELETEDATA: the whole folder is gone.

    For CI. It installs for the current user, so it refuses to run when xTerminal is already
    installed for this user (it would take over that install's uninstall entry).
    Install and uninstall logs, and the app's output, go to -LogDir.

.EXAMPLE
    ./build/installer/smoke-test.ps1 -Installer artifacts/installer/xTerminal-0.1.0-win-x64-setup.exe -Version 0.1.0
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)] [string] $Installer,
    [Parameter(Mandatory = $true)] [string] $Version,
    [string] $LogDir = (Join-Path ([System.IO.Path]::GetTempPath()) 'xterminal-installer-smoke'),
    [string] $InstallRoot = (Join-Path ([System.IO.Path]::GetTempPath()) 'xterminal-installer-smoke-root'),
    [int] $TimeoutSeconds = 180
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$Installer = [System.IO.Path]::GetFullPath($Installer)
$LogDir = [System.IO.Path]::GetFullPath($LogDir)
$InstallRoot = [System.IO.Path]::GetFullPath($InstallRoot)
New-Item -ItemType Directory -Force -Path $LogDir, $InstallRoot | Out-Null

# "xT smoke <A-ring><e-acute><sharp-s> <two CJK characters>", built from code points so this file stays ASCII.
$nonAscii = -join [char[]](0x00C5, 0x00E9, 0x00DF, 0x0020, 0x65E5, 0x672C)
$dir = Join-Path $InstallRoot "xT smoke $nonAscii"
$exe = Join-Path $dir 'app\xTerminal.exe'
$dataDir = Join-Path $dir 'data'
$uninstaller = Join-Path $dir 'unins000.exe'
$programs = [Environment]::GetFolderPath('Programs')
$shortcut = Join-Path $programs 'xTerminal.lnk'
$safeShortcut = Join-Path $programs 'xTerminal (safe mode).lnk'
$uninstallKeys = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall'

function Step([string] $Text) { Write-Host "== $Text" }

function Assert([bool] $Condition, [string] $Message) {
    if (-not $Condition) { throw "Smoke test failed: $Message" }
    Write-Host "   ok: $Message"
}

# Starts a program and waits for it with a timeout. Setup, the uninstaller and xTerminal.exe are all GUI programs,
# so they are started with Start-Process and their exit code is read from the process.
function Invoke-Program([string] $File, [string] $Arguments, [string] $OutputName) {
    $startArgs = @{ FilePath = $File; ArgumentList = $Arguments; PassThru = $true }
    if ($OutputName) {
        $startArgs.RedirectStandardOutput = Join-Path $LogDir "$OutputName.out.txt"
        $startArgs.RedirectStandardError = Join-Path $LogDir "$OutputName.err.txt"
    }
    Write-Host "   run: `"$File`" $Arguments"
    $process = Start-Process @startArgs
    $null = $process.Handle # keeps the exit code readable after the process has exited
    if (-not $process.WaitForExit($TimeoutSeconds * 1000)) {
        Stop-Process -Id $process.Id -Force -ErrorAction SilentlyContinue
        throw "Smoke test failed: $File $Arguments did not finish in $TimeoutSeconds s."
    }
    $process.WaitForExit()
    return $process.ExitCode
}

function Read-Output([string] $OutputName) {
    $path = Join-Path $LogDir "$OutputName.out.txt"
    if (Test-Path -LiteralPath $path) { return [string](Get-Content -LiteralPath $path -Raw) }
    return ''
}

function Wait-Until([scriptblock] $Condition, [string] $What) {
    $deadline = [DateTime]::UtcNow.AddSeconds($TimeoutSeconds)
    while (-not (& $Condition)) {
        if ([DateTime]::UtcNow -gt $deadline) { throw "Smoke test failed: timed out waiting until $What." }
        Start-Sleep -Milliseconds 500
    }
    Write-Host "   ok: $What"
}

function Test-SamePath([string] $A, [string] $B) {
    return [string]::Equals($A.TrimEnd('\'), $B.TrimEnd('\'), [StringComparison]::OrdinalIgnoreCase)
}

# The per-user uninstall entries Inno Setup wrote for xTerminal (any folder).
function Get-UninstallEntries {
    if (-not (Test-Path $uninstallKeys)) { return @() }
    return @(Get-ChildItem $uninstallKeys | ForEach-Object { Get-ItemProperty $_.PSPath } | Where-Object {
            $_.PSObject.Properties['DisplayName'] -and $_.DisplayName -eq 'xTerminal' -and
            $_.PSObject.Properties['Inno Setup: App Path']
        })
}

function Get-OurUninstallEntry {
    return @(Get-UninstallEntries | Where-Object { Test-SamePath $_.'Inno Setup: App Path' $dir })
}

function Invoke-Install([string] $LogName) {
    $code = Invoke-Program $Installer "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /DIR=`"$dir`" /LOG=`"$(Join-Path $LogDir "$LogName.log")`""
    Assert ($code -eq 0) "setup exited with 0 (got $code)"
}

function Invoke-Uninstall([string] $LogName, [string] $Extra) {
    Assert (Test-Path -LiteralPath $uninstaller) "the uninstaller is at $uninstaller"
    $code = Invoke-Program $uninstaller "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART $Extra /LOG=`"$(Join-Path $LogDir "$LogName.log")`""
    Assert ($code -eq 0) "the uninstaller exited with 0 (got $code)"
    # The uninstaller finishes in a second process that runs from a temporary copy, so wait for its results.
    Wait-Until { -not (Test-Path -LiteralPath $uninstaller) } 'the uninstaller has removed itself'
    Wait-Until { @(Get-OurUninstallEntry).Count -eq 0 } 'the uninstall entry is gone'
}

function Get-Shortcut([string] $Path) {
    $shell = New-Object -ComObject WScript.Shell
    return $shell.CreateShortcut($Path)
}

function Assert-Installed {
    Assert (Test-Path -LiteralPath $exe -PathType Leaf) "app\xTerminal.exe is installed in $dir"
    Assert (Test-Path -LiteralPath (Join-Path $dir 'app\xterminal-bridge.exe') -PathType Leaf) "app\xterminal-bridge.exe is installed in $dir"
    Assert (Test-Path -LiteralPath $dataDir -PathType Container) 'data\ exists next to app\'
    Assert (Test-Path -LiteralPath $uninstaller -PathType Leaf) 'the uninstaller is in the install folder'
    Assert (Test-Path -LiteralPath $shortcut) "the Start menu entry 'xTerminal' exists"
    Assert (Test-Path -LiteralPath $safeShortcut) "the Start menu entry 'xTerminal (safe mode)' exists"
    # WScript.Shell may return the target through the ANSI code page, so the non-ASCII folder name can come back
    # mangled: check the end of the target only.
    $link = Get-Shortcut $shortcut
    Assert ($link.TargetPath -like '*\app\xTerminal.exe' -and $link.Arguments -eq '') "'xTerminal' starts app\xTerminal.exe with no arguments (got '$($link.TargetPath)' '$($link.Arguments)')"
    $safeLink = Get-Shortcut $safeShortcut
    Assert ($safeLink.TargetPath -like '*\app\xTerminal.exe' -and $safeLink.Arguments -eq '--safe-mode') "'xTerminal (safe mode)' starts app\xTerminal.exe --safe-mode (got '$($safeLink.TargetPath)' '$($safeLink.Arguments)')"
    Assert (@(Get-OurUninstallEntry).Count -eq 1) 'there is one per-user uninstall entry (HKCU) for this folder'
}

function Assert-AppStarts {
    $code = Invoke-Program $exe '--version' 'version'
    $output = Read-Output 'version'
    Assert ($code -eq 0) "xTerminal.exe --version exited with 0 (got $code)"
    $pattern = '^xTerminal ' + [regex]::Escape($Version) + '(\+\S+)?\s*$'
    Assert ($output -match $pattern) "--version printed version $Version (got '$($output.Trim())')"

    $code = Invoke-Program $exe '--startup-probe' 'startup-probe'
    $output = Read-Output 'startup-probe'
    Assert ($code -eq 0) "xTerminal.exe --startup-probe exited with 0 (got $code; output '$($output.Trim())')"
    Assert ($output -match 'startup-ms=\d+') "the probe printed its result: $($output.Trim())"

    $code = Invoke-Program $exe '--safe-mode --startup-probe' 'safe-mode-probe'
    $output = Read-Output 'safe-mode-probe'
    Assert ($code -eq 0) "xTerminal.exe --safe-mode --startup-probe exited with 0 (got $code; output '$($output.Trim())')"
}

Step "Installer $Installer, version $Version"
Assert (Test-Path -LiteralPath $Installer -PathType Leaf) 'the installer exists'
$existing = @(Get-UninstallEntries)
if ($existing.Count -gt 0) {
    throw "xTerminal is already installed for this user ($($existing[0].'Inno Setup: App Path')). Run the smoke test on a clean machine or account."
}
if (Test-Path -LiteralPath $dir) { Remove-Item -LiteralPath $dir -Recurse -Force }

Step "1. Install to '$dir'"
Invoke-Install 'install-1'
Assert-Installed

Step '2. Start the installed app'
Assert-AppStarts

Step '3. Install again over it (upgrade)'
$marker = Join-Path $dataDir 'smoke-marker.txt'
$stale = Join-Path $dir 'app\stale-file-from-an-older-version.txt'
Set-Content -LiteralPath $marker -Value 'kept' -Encoding ascii
Set-Content -LiteralPath $stale -Value 'stale' -Encoding ascii
Invoke-Install 'install-2-upgrade'
Assert-Installed
Assert (Test-Path -LiteralPath $marker) 'data\ was kept by the upgrade'
Assert (-not (Test-Path -LiteralPath $stale)) 'app\ was replaced wholesale (a stale file is gone)'

Step '4. Uninstall silently, keeping data\'
Invoke-Uninstall 'uninstall-1-keep' ''
Wait-Until { -not (Test-Path -LiteralPath (Join-Path $dir 'app')) } 'app\ is gone'
Wait-Until { -not (Test-Path -LiteralPath $shortcut) } "the Start menu entry 'xTerminal' is gone"
Wait-Until { -not (Test-Path -LiteralPath $safeShortcut) } "the Start menu entry 'xTerminal (safe mode)' is gone"
Assert (Test-Path -LiteralPath $marker) 'data\ and its files were kept'

Step '5. Install again over the kept data\, then uninstall with /DELETEDATA'
Invoke-Install 'install-3'
Assert-Installed
Assert (Test-Path -LiteralPath $marker) 'the kept data\ is still there after installing again'
Invoke-Uninstall 'uninstall-2-delete' '/DELETEDATA'
Wait-Until { -not (Test-Path -LiteralPath $dir) } 'the install folder is gone'
Wait-Until { -not (Test-Path -LiteralPath $shortcut) } "the Start menu entry 'xTerminal' is gone"

Step 'Installer smoke test passed'
