<#
.SYNOPSIS
    Registers or removes the AzzaSystemMonitor scheduled task. Run by the installer
    (installer/AzzaSystemMonitor.iss), always elevated.

.DESCRIPTION
    The task starts AzzaSystemMonitor.exe with RunLevel=Highest, which gives the app the
    administrator rights temperatures need (LibreHardwareMonitor + the PawnIO driver) without a
    UAC prompt on every launch: the shortcuts and the "Start with Windows" Run value start the
    hidden launch.vbs, which runs "schtasks /run", and triggering your own task needs no
    elevation. Only registering the task does.

    Register mirrors Register-Task in deploy/Install.ps1, minus the logon trigger: autostart is
    the HKCU Run value, which the user can switch off in the app or in Task Manager.

    The user is passed in explicitly. When a standard user elevates "over the shoulder" with an
    administrator's credentials, this script runs as that administrator, and
    $env:USERNAME would register the task for the wrong account.

    ASCII-only on purpose: powershell.exe re-reads a BOM-less .ps1 under the ANSI code page and
    corrupts non-ASCII text (see deploy/README.md#note-on-encoding). Must keep working under
    Windows PowerShell 5.1, which is what the installer starts.

.PARAMETER Register
    Create (or replace) the task.

.PARAMETER Unregister
    Remove the task if it exists.

.PARAMETER ExePath
    Full path of AzzaSystemMonitor.exe. Required with -Register.

.PARAMETER User
    DOMAIN\user the task runs as. Defaults to the account running this script.

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File task.ps1 -Register -ExePath "C:\Users\me\AppData\Local\Programs\AzzaSystemMonitor\AzzaSystemMonitor.exe" -User "PC\me"
.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File task.ps1 -Unregister
#>
[CmdletBinding()]
param(
    [switch]$Register,
    [switch]$Unregister,
    [string]$ExePath,
    [string]$User
)

$ErrorActionPreference = 'Stop'

$TaskName = 'AzzaSystemMonitor'

if ($Register.IsPresent -eq $Unregister.IsPresent) {
    throw 'Specify exactly one of -Register or -Unregister.'
}

if ($Unregister) {
    Get-ScheduledTask -TaskName $TaskName -ErrorAction SilentlyContinue |
        Unregister-ScheduledTask -Confirm:$false

    # The FPS tracker's ETW session ("AzzaSystemMonitor FPS <session id>") lives until it is
    # stopped or the PC restarts. The app stops it on exit and on its next start, but one
    # left by a killed app would otherwise run on after the uninstall. Session names are not
    # localized, so this works on any Windows language; no match means nothing to do.
    & logman.exe query -ets 2>$null | Where-Object { $_ -match '^AzzaSystemMonitor FPS' } |
        ForEach-Object {
            $name = ($_ -split '\s{2,}')[0].Trim()
            & logman.exe stop $name -ets 2>$null | Out-Null
        }
    return
}

if ([string]::IsNullOrWhiteSpace($ExePath)) {
    throw '-ExePath is required with -Register.'
}
if ([string]::IsNullOrWhiteSpace($User)) {
    $User = "$env:USERDOMAIN\$env:USERNAME"
}

$action    = New-ScheduledTaskAction -Execute $ExePath
$principal = New-ScheduledTaskPrincipal -UserId $User -LogonType Interactive -RunLevel Highest
# Parallel, not IgnoreNew: a second launch (Start menu while the bar sits in the tray) must
# actually start, so it can ask the running instance to show its bar; it then exits on the
# single-instance mutex. IgnoreNew would silently drop the "schtasks /run".
$settings  = New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries `
                -ExecutionTimeLimit ([TimeSpan]::Zero) -MultipleInstances Parallel -StartWhenAvailable

$params = @{
    TaskName    = $TaskName
    TaskPath    = '\'
    Action      = $action
    Principal   = $principal
    Settings    = $settings
    Description = 'Azza''s System Monitor - run elevated without UAC prompt'
    Force       = $true
}
Register-ScheduledTask @params | Out-Null
