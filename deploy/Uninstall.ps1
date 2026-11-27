<#
.SYNOPSIS
    Removes the Azza's System Monitor scheduled task, desktop shortcut, launcher and
    "Start with Windows" entry.

.DESCRIPTION
    Stops the running instance, unregisters the scheduled task (self-elevates for that
    step -- one UAC prompt), deletes the desktop shortcut and the launcher, and removes the
    per-user "Start with Windows" entry: the AzzaSystemMonitor value under
    HKCU\Software\Microsoft\Windows\CurrentVersion\Run and the same-named marker Task
    Manager keeps under ...\CurrentVersion\Explorer\StartupApproved\Run. The registry part
    runs unelevated, so it hits the HKCU of the user who ran the script; values that do not
    exist are skipped. The published files under %LOCALAPPDATA%\Programs\AzzaSystemMonitor
    are kept unless -RemoveFiles is given; settings.json and app.log in
    %LOCALAPPDATA%\AzzaSystemMonitor are always kept.

    A copy installed by the setup wizard (installer/) is uninstalled from Windows
    Settings -> Apps -> Installed apps instead.

    ASCII-only on purpose (see the note in Install.ps1).

.PARAMETER RemoveFiles
    Also delete the published install directory.

.PARAMETER Internal
    Internal. Used by the self-elevated child to stop the app and remove the task.

.EXAMPLE
    pwsh -File deploy/Uninstall.ps1
.EXAMPLE
    pwsh -File deploy/Uninstall.ps1 -RemoveFiles
#>
[CmdletBinding()]
param(
    [switch]$RemoveFiles,
    [switch]$Internal
)

$ErrorActionPreference = 'Stop'

$AppName  = 'AzzaSystemMonitor'
$TaskName = 'AzzaSystemMonitor'
$InstallDir = Join-Path $env:LOCALAPPDATA "Programs\$AppName"
$Lnk = Join-Path ([Environment]::GetFolderPath('Desktop')) 'Azza''s System Monitor.lnk'

# "Start with Windows": the app writes the Run value; Task Manager adds a value of the same
# name under StartupApproved when the entry is disabled there. Paths are relative to HKCU.
$StartupValue    = 'AzzaSystemMonitor'
$RunKeyPath      = 'Software\Microsoft\Windows\CurrentVersion\Run'
$ApprovedKeyPath = 'Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run'

function Test-Admin {
    $id = [Security.Principal.WindowsIdentity]::GetCurrent()
    (New-Object Security.Principal.WindowsPrincipal($id)).IsInRole(
        [Security.Principal.WindowsBuiltInRole]::Administrator)
}

function Remove-Task {
    Get-Process $AppName -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
    Get-ScheduledTask -TaskName $TaskName -ErrorAction SilentlyContinue | ForEach-Object {
        Unregister-ScheduledTask -TaskName $_.TaskName -TaskPath $_.TaskPath -Confirm:$false
    }
    # A killed app (Stop-Process above) cannot stop its FPS trace session, which would run on
    # until reboot: stop any left-over "AzzaSystemMonitor FPS ..." session.
    & logman.exe query -ets 2>$null | Where-Object { $_ -match '^AzzaSystemMonitor FPS' } |
        ForEach-Object {
            $name = ($_ -split '\s{2,}')[0].Trim()
            & logman.exe stop $name -ets 2>$null | Out-Null
        }
}

# --- Self-elevated child: stop app + remove task, then exit ---
if ($Internal) {
    Remove-Task
    return
}

# --- Remove the task (needs admin -> self-elevate: one UAC prompt) ---
Write-Host "Removing scheduled task '$TaskName' (a UAC prompt may appear -- click Yes)"
if (Test-Admin) {
    Remove-Task
} else {
    $self = $MyInvocation.MyCommand.Path
    Start-Process -FilePath 'powershell.exe' -Verb RunAs -Wait -ArgumentList @(
        '-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', "`"$self`"", '-Internal')
}

# --- Remove shortcut + launcher (unelevated) ---
if (Test-Path $Lnk) { [System.IO.File]::Delete($Lnk); Write-Host "Removed shortcut $Lnk" }
$vbs = Join-Path $InstallDir 'launch.vbs'
if (Test-Path $vbs) { [System.IO.File]::Delete($vbs); Write-Host "Removed launcher $vbs" }

# --- Remove the "Start with Windows" entry (unelevated: it lives in this user's HKCU) ---
foreach ($path in @($RunKeyPath, $ApprovedKeyPath)) {
    $key = [Microsoft.Win32.Registry]::CurrentUser.OpenSubKey($path, $true)
    if ($null -eq $key) { continue }
    try {
        if ($null -ne $key.GetValue($StartupValue)) {
            $key.DeleteValue($StartupValue)
            Write-Host "Removed startup entry HKCU\$path\$StartupValue"
        }
    } finally {
        $key.Dispose()
    }
}

if ($RemoveFiles -and (Test-Path $InstallDir)) {
    [System.IO.Directory]::Delete($InstallDir, $true)
    Write-Host "Removed install directory $InstallDir"
}

Write-Host "Done."
