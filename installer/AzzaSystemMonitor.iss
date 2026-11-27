; Azza's System Monitor - Inno Setup 6 script.
;
; Build it with installer/build.ps1, which publishes the app and passes the version and the
; publish folder on the command line:
;   ISCC /DAppVersion=1.2.0 /DPublishDir=<abs>\installer\out\publish /O<abs>\installer\out AzzaSystemMonitor.iss
;
; Keep this file ASCII-only, like the .ps1 scripts next to it.
;
; Design notes
; ------------
; * Installed into Program Files (PrivilegesRequired=admin, {autopf} = C:\Program Files): Setup
;   asks for administrator rights once, at the start, and then registers the scheduled task
;   itself without a second prompt. The uninstall entry is machine-wide (HKLM). The app has no
;   self-updater: a newer version is installed by running a newer Setup over this one.
;   Per-user parts stay per-user: the Run value (HKCU) and settings.json / app.log in
;   %LOCALAPPDATA%\AzzaSystemMonitor. deploy/Install.ps1 still installs per-user into
;   %LOCALAPPDATA%\Programs; Setup does not upgrade such a copy in place (different folder and
;   uninstall registry root) - run deploy/Uninstall.ps1 first.
; * Temperatures need administrator rights (LibreHardwareMonitor + the PawnIO driver), but the
;   app manifest is asInvoker, and a "run as administrator" shortcut would ask for UAC on every
;   launch. So, as in Install.ps1, a scheduled task "AzzaSystemMonitor" (RunLevel=Highest) starts
;   the exe, and the shortcuts and the Run value start the hidden launcher launch.vbs
;   (wscript -> schtasks /run). Triggering your own task needs no elevation; only registering it
;   does - one UAC prompt during Setup, none on later launches.
; * The task is registered for the user running Setup, passed to task.ps1 explicitly: when a
;   standard user elevates "over the shoulder" with an administrator's credentials, the elevated
;   PowerShell runs as that administrator, and its $env:USERNAME would name the wrong account.
; * launch.vbs sits next to the exe only while the task is registered: without the task it would
;   start nothing. Shortcuts, the Run value and the post-install launch follow the same rule
;   (Check: UseTask), so a declined UAC prompt degrades to an unelevated app instead of a dead one.
;   The Run value has exactly the shape StartupCommand.Build (Core/Configuration) produces, so the
;   app's own "Start with Windows" checkbox and Setup read and write the same entry.

#ifndef AppVersion
#define AppVersion "0.0.0"
#endif
#ifndef PublishDir
#define PublishDir "out\publish"
#endif
#define AppExeName "AzzaSystemMonitor.exe"

[Setup]
; A new AppId with the new name (1.0.0): Setup must not "upgrade" an old SystemBar Indicator
; install in place - that would leave the old exe, task and folder name behind. The old version
; is uninstalled on its own (Settings > Apps); its settings are carried over by the app.
AppId={{3D7A5E2C-91B4-4F6A-8C0D-5E2B7A94C1F3}
AppName=Azza's System Monitor
AppVersion={#AppVersion}
AppPublisher=coldneuro
AppPublisherURL=https://github.com/coldneuro/SystemBarIndicator
AppSupportURL=https://github.com/coldneuro/SystemBarIndicator
VersionInfoVersion={#AppVersion}
; Program Files, one UAC prompt at the start: see the design notes at the top.
#ifdef PreviewOnly
; /DPreviewOnly: a Setup that starts without the UAC prompt, only for looking at (and
; capturing) the wizard pages - cancel it, never install with it.
PrivilegesRequired=lowest
#else
PrivilegesRequired=admin
#endif
DefaultDirName={autopf}\AzzaSystemMonitor
; The Run value lives in the installing user's HKCU on purpose ("Start with Windows" is a
; per-user choice); Setup elevates as that same user.
UsedUserAreasWarning=no
DirExistsWarning=no
DisableProgramGroupPage=yes
UninstallDisplayName=Azza's System Monitor
UninstallDisplayIcon={app}\{#AppExeName}
SetupIconFile=..\src\SystemBarIndicator.App\appicon.ico
; The look of the app's settings window: dark, deep navy, the title bar included, no bevel
; lines. (Inno Setup 6.7 or newer: older compilers do not know these modifiers.)
WizardStyle=modern dark includetitlebar hidebevels
WizardBackColor=#11162B
WizardImageBackColor=#11162B
; Drawn by docs/make-icon.ps1 (the app's icon, on the same navy).
WizardImageFile=art\wizard.png
WizardSmallImageFile=art\wizard-small.png
Compression=lzma2
SolidCompression=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
; build.ps1 overrides this with /O; the default keeps IDE builds in the git-ignored folder too.
OutputDir=out
OutputBaseFilename=AzzaSystemMonitor-Setup-{#AppVersion}
; A running instance is stopped in [Code] instead (PrepareToInstall), which also covers the
; elevated instance the scheduled task starts.
CloseApplications=no

[Tasks]
Name: "desktopicon"; Description: "Create a &desktop shortcut"; GroupDescription: "Additional shortcuts:"; Flags: unchecked
Name: "autostart"; Description: "&Start with Windows"; GroupDescription: "Options:"
Name: "temps"; Description: "Show CPU/GPU &temperatures and FPS (runs with administrator rights through a scheduled task, without a prompt on each start)"; GroupDescription: "Options:"

[Files]
Source: "{#PublishDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
; Always installed: the uninstaller runs it to remove a task registered by this or any earlier
; install, whatever was chosen this time.
Source: "task.ps1"; DestDir: "{app}"; Flags: ignoreversion
; The hidden launcher, only while the task exists (decided in CurStepChanged(ssInstall)).
Source: "launch.vbs"; DestDir: "{app}"; Flags: ignoreversion; Check: UseTask
; MIT requires the notice to travel with the binaries (the release zip carries it too).
Source: "..\LICENSE"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
; With the task: wscript -> launch.vbs -> schtasks /run (elevated, no UAC prompt), with the app's
; icon. Without it: the exe itself (unelevated; everything but temperatures works).
Name: "{autoprograms}\Azza's System Monitor"; Filename: "{sys}\wscript.exe"; Parameters: """{app}\launch.vbs"""; WorkingDir: "{app}"; IconFilename: "{app}\{#AppExeName}"; Comment: "Always-on-top system monitor bar"; Check: UseTask
Name: "{autoprograms}\Azza's System Monitor"; Filename: "{app}\{#AppExeName}"; WorkingDir: "{app}"; Comment: "Always-on-top system monitor bar"; Check: not UseTask
Name: "{autodesktop}\Azza's System Monitor"; Filename: "{sys}\wscript.exe"; Parameters: """{app}\launch.vbs"""; WorkingDir: "{app}"; IconFilename: "{app}\{#AppExeName}"; Comment: "Always-on-top system monitor bar"; Tasks: desktopicon; Check: UseTask
Name: "{autodesktop}\Azza's System Monitor"; Filename: "{app}\{#AppExeName}"; WorkingDir: "{app}"; Comment: "Always-on-top system monitor bar"; Tasks: desktopicon; Check: not UseTask

[Registry]
; "Start with Windows": the per-user Run value, in exactly the shape StartupCommand.Build produces
; ("<sys>\wscript.exe" "<app>\launch.vbs" with the task, "<app>\AzzaSystemMonitor.exe" without).
; When autostart is not chosen, CurStepChanged(ssPostInstall) removes an existing value instead.
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "AzzaSystemMonitor"; ValueData: """{app}\{#AppExeName}"" --autostart"; Flags: uninsdeletevalue; Tasks: autostart; Check: UseTask
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "AzzaSystemMonitor"; ValueData: """{app}\{#AppExeName}"""; Flags: uninsdeletevalue; Tasks: autostart; Check: not UseTask
; Task Manager records "disabled" here; choosing autostart in the wizard clears that marker.
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run"; ValueType: none; ValueName: "AzzaSystemMonitor"; Flags: deletevalue; Tasks: autostart

[Run]
; The scheduled task itself is registered (or removed) in [Code], CurStepChanged(ssInstall): it
; has to be settled before [Files], [Icons] and [Registry] pick the launcher or the plain exe.
Filename: "{sys}\wscript.exe"; Parameters: """{app}\launch.vbs"""; Description: "Launch Azza's System Monitor"; Flags: nowait postinstall skipifsilent; Check: UseTask
Filename: "{app}\{#AppExeName}"; Description: "Launch Azza's System Monitor"; Flags: nowait postinstall skipifsilent; Check: not UseTask

[UninstallDelete]
; The self-updater of older versions copied whole releases over {app}; files that only arrived
; that way (README.txt from the release zip) are not in the uninstall log. An Install.ps1 copy
; also leaves {app} without Setup having created it, so remove the folder explicitly once empty.
Type: files; Name: "{app}\README.txt"
Type: dirifempty; Name: "{app}"

[Code]
// Setup and the uninstaller run elevated (PrivilegesRequired=admin: the one UAC prompt, at the
// start), as the user who started them. Registering and removing the scheduled task still go
// through ShellExec('runas') - from an already elevated process that asks nothing more.
//
// The uninstaller deliberately leaves %LOCALAPPDATA%\AzzaSystemMonitor (settings.json, app.log,
// the update staging folder) in place: it is the user's data, and a reinstall picks it up again.

const
  ExeFileName = '{#AppExeName}';
  TaskName = 'AzzaSystemMonitor';
  StartupValueName = 'AzzaSystemMonitor';
  RunKey = 'Software\Microsoft\Windows\CurrentVersion\Run';
  ApprovedKey = 'Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run';
  DotNetDownloadUrl = 'https://dotnet.microsoft.com/download/dotnet/10.0';

var
  // True when the scheduled task exists and the launcher route is used. Decided once in
  // CurStepChanged(ssInstall), before [Files], [Icons] and [Registry] are processed; read by
  // their Check: UseTask parameters. False until then.
  TaskReady: Boolean;

function InQuotes(const S: String): String;
begin
  Result := '"' + S + '"';
end;

// Check function for the [Files], [Icons], [Registry] and [Run] entries.
function UseTask: Boolean;
begin
  Result := TaskReady;
end;

// DOMAIN\user of the person running Setup (see the design notes at the top of the script).
function SetupUser: String;
var
  Domain: String;
begin
  Domain := GetEnv('USERDOMAIN');
  if Domain = '' then
    Domain := GetComputerNameString;
  Result := Domain + '\' + GetUserNameString;
end;

// Querying the task works without administrator rights.
function ScheduledTaskExists: Boolean;
var
  ResultCode: Integer;
begin
  Result := False;
  if Exec(ExpandConstant('{sys}\schtasks.exe'), '/query /tn ' + TaskName, '', SW_HIDE,
          ewWaitUntilTerminated, ResultCode) then
    Result := (ResultCode = 0);
end;

// Runs task.ps1 in an elevated, hidden Windows PowerShell and waits for it to finish. Returns
// False when it did not start at all, e.g. because the UAC prompt was declined. ShellExec does
// not report the script's exit code, so callers check the outcome with ScheduledTaskExists.
function RunTaskScriptElevated(const ScriptPath, Args: String): Boolean;
var
  Params: String;
  ErrorCode: Integer;
begin
  Params := '-NoProfile -ExecutionPolicy Bypass -File ' + InQuotes(ScriptPath) + ' ' + Args;
  Log('Starting elevated PowerShell: ' + Params);
  Result := ShellExec('runas', ExpandConstant('{sys}\WindowsPowerShell\v1.0\powershell.exe'),
                      Params, '', SW_HIDE, ewWaitUntilTerminated, ErrorCode);
  if not Result then
    Log('Elevated PowerShell did not run: ' + SysErrorMessage(ErrorCode));
end;

// WMI lists elevated processes too, which this unelevated process could not open. Any failure
// counts as "not running": Setup then just goes on, and a file that is still locked surfaces
// through Setup's own retry dialog.
function IsAppRunning: Boolean;
var
  Locator, Service, Processes: Variant;
begin
  Result := False;
  try
    Locator := CreateOleObject('WbemScripting.SWbemLocator');
    Service := Locator.ConnectServer('', 'root\CIMV2', '', '');
    Processes := Service.ExecQuery('SELECT ProcessId FROM Win32_Process WHERE Name=''' + ExeFileName + '''');
    Result := (Processes.Count > 0);
  except
    Log('Could not check for a running instance: ' + GetExceptionMessage);
  end;
end;

// Errors are ignored on purpose: either command fails harmlessly when there is nothing to stop.
procedure RequestAppExit;
var
  ResultCode: Integer;
begin
  // The elevated instance started through the task. Ending your own task needs no elevation.
  Exec(ExpandConstant('{sys}\schtasks.exe'), '/end /tn ' + TaskName, '', SW_HIDE,
       ewWaitUntilTerminated, ResultCode);
  // An unelevated instance started from the exe directly. (It cannot touch an elevated one.)
  Exec(ExpandConstant('{sys}\taskkill.exe'), '/f /im ' + ExeFileName, '', SW_HIDE,
       ewWaitUntilTerminated, ResultCode);
end;

function WaitForAppExit(const TimeoutMs: Integer): Boolean;
var
  Waited: Integer;
begin
  Result := not IsAppRunning;
  Waited := 0;
  while (not Result) and (Waited < TimeoutMs) do begin
    Sleep(250);
    Waited := Waited + 250;
    Result := not IsAppRunning;
  end;
end;

// Stops a running instance so its files can be replaced or removed. Returns False when it is
// still running and the user chose Cancel (also the answer when message boxes are suppressed).
// Still running after both commands means it was started elevated some other way (e.g. "Run as
// administrator"), which only the user can close from here.
function StopRunningApp: Boolean;
begin
  RequestAppExit;
  Result := WaitForAppExit(1000);
  while not Result do begin
    if SuppressibleMsgBox('Azza''s System Monitor is still running. Right-click its icon by the clock and choose Exit, then click Retry.',
                          mbError, MB_RETRYCANCEL, IDCANCEL) <> IDRETRY then
      Exit;
    RequestAppExit;
    Result := WaitForAppExit(1000);
  end;
end;

// Any Microsoft.WindowsDesktop.App 10.x folder. On Arm64 Windows the x64 runtime, which this
// x64 app needs, is installed into the x64 subfolder of the dotnet folder.
function HasDesktopRuntime10: Boolean;
var
  FindRec: TFindRec;
  Root: String;
begin
  Result := False;
  Root := ExpandConstant('{commonpf64}\dotnet');
  if IsArm64 then
    Root := Root + '\x64';
  if FindFirst(Root + '\shared\Microsoft.WindowsDesktop.App\10.*', FindRec) then begin
    try
      repeat
        if FindRec.Attributes and FILE_ATTRIBUTE_DIRECTORY <> 0 then
          Result := True;
      until Result or not FindNext(FindRec);
    finally
      FindClose(FindRec);
    end;
  end;
end;

// Registers the task when temperatures are chosen, removes one left by an earlier install when
// they are not (so the choice in the wizard wins), and sets TaskReady from what actually exists
// afterwards. Runs before any file is copied, so task.ps1 comes from Setup's temporary folder.
procedure ConfigureScheduledTask;
var
  Script: String;
begin
  TaskReady := False;
  try
    if WizardIsTaskSelected('temps') then begin
      WizardForm.StatusLabel.Caption := 'Registering the scheduled task for temperatures...';
      ExtractTemporaryFile('task.ps1');
      Script := ExpandConstant('{tmp}\task.ps1');
      RunTaskScriptElevated(Script, '-Register -ExePath ' + InQuotes(ExpandConstant('{app}\{#AppExeName}')) +
                                    ' -User ' + InQuotes(SetupUser));
    end else if ScheduledTaskExists then begin
      WizardForm.StatusLabel.Caption := 'Removing the scheduled task...';
      ExtractTemporaryFile('task.ps1');
      Script := ExpandConstant('{tmp}\task.ps1');
      RunTaskScriptElevated(Script, '-Unregister');
    end;
  except
    Log('Configuring the scheduled task failed: ' + GetExceptionMessage);
  end;

  if WizardIsTaskSelected('temps') then begin
    TaskReady := ScheduledTaskExists;
    if TaskReady then
      Log('The scheduled task is registered')
    else
      SuppressibleMsgBox('The scheduled task that starts Azza''s System Monitor with administrator rights was not registered (permission was not given, or the registration failed).' + #13#10#13#10 +
                         'Azza''s System Monitor will start without administrator rights, so CPU and GPU temperatures may be missing; everything else works. Run Setup again to retry.',
                         mbInformation, MB_OK, IDOK);
  end;
end;

function InitializeSetup: Boolean;
var
  ErrorCode: Integer;
begin
  // Never blocks Setup: the runtime can just as well be installed afterwards.
  Result := True;
  if not HasDesktopRuntime10 then begin
    if SuppressibleMsgBox('Azza''s System Monitor needs the free .NET 10 Desktop Runtime (x64), which was not found on this computer.' + #13#10#13#10 +
                          'Open the download page now? Setup continues either way; install the runtime before you start Azza''s System Monitor.',
                          mbConfirmation, MB_YESNO, IDNO) = IDYES then
      ShellExec('open', DotNetDownloadUrl, '', '', SW_SHOWNORMAL, ewNoWait, ErrorCode);
  end;
end;

// "SystemBar Indicator" - this app up to 2.3.0, under its old name and AppId - is a separate
// install as far as Setup is concerned (see AppId). Its own uninstaller removes it properly:
// it stops the old exe, unregisters the old task and deletes the old Run value. Setup is
// already elevated, so that asks for nothing. The settings in %LOCALAPPDATA% are not touched;
// the app copies them to its new folder on first start.
procedure RemoveLegacyInstall;
var
  Uninstaller: String;
  ResultCode: Integer;
begin
  if not RegQueryStringValue(HKLM,
       'Software\Microsoft\Windows\CurrentVersion\Uninstall\{8F3C2A71-5B6E-4D29-9A14-C7E0B3D58F42}_is1',
       'UninstallString', Uninstaller) then
    Exit;
  Uninstaller := RemoveQuotes(Uninstaller);
  if not FileExists(Uninstaller) then
    Exit;
  Log('Removing the older install: ' + Uninstaller);
  if not Exec(Uninstaller, '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART', '', SW_HIDE,
              ewWaitUntilTerminated, ResultCode) then
    Log('The older uninstaller did not start: ' + SysErrorMessage(ResultCode))
  else
    Log('The older uninstaller finished with code ' + IntToStr(ResultCode));
end;

// Runs after the user clicked Install, before any file is replaced.
function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  RemoveLegacyInstall;
  if StopRunningApp then
    Result := ''
  else
    Result := 'Azza''s System Monitor is still running. Exit it (right-click its icon by the clock, then Exit) and run Setup again.';
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  case CurStep of
    ssInstall:
      ConfigureScheduledTask;
    ssPostInstall:
      begin
        // launch.vbs must not outlive the task: an upgrade that drops temperatures, or whose
        // registration failed, removes the copy an earlier install (or Install.ps1) left.
        if not TaskReady then
          DeleteFile(ExpandConstant('{app}\launch.vbs'));
        // [Registry] writes the Run value only when autostart is chosen. When it is not, remove
        // a value from an earlier install or from the app's own checkbox: the wizard's choice wins.
        if not WizardIsTaskSelected('autostart') then begin
          RegDeleteValue(HKCU, RunKey, StartupValueName);
          RegDeleteValue(HKCU, ApprovedKey, StartupValueName);
        end;
      end;
  end;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  Script: String;
begin
  case CurUninstallStep of
    // After the user confirmed the uninstall, before anything is removed. (InitializeUninstall
    // would run before that confirmation and close the app even if the user then said No.)
    usAppMutexCheck:
      if not StopRunningApp then
        Abort;
    usUninstall:
      begin
        // Only an existing task costs a UAC prompt: a user who never chose temperatures sees none.
        if ScheduledTaskExists then begin
          Script := ExpandConstant('{app}\task.ps1');
          if FileExists(Script) then
            RunTaskScriptElevated(Script, '-Unregister')
          else
            Log('Cannot remove the scheduled task: ' + Script + ' is missing');
        end;
        // Always: the app's own "Start with Windows" checkbox may have created these values
        // even when Setup did not.
        RegDeleteValue(HKCU, RunKey, StartupValueName);
        RegDeleteValue(HKCU, ApprovedKey, StartupValueName);
      end;
  end;
end;
