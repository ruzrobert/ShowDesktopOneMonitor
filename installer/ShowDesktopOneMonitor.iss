; Show Desktop on One Monitor - Inno Setup installer script
; Build with build.ps1 (which passes /DAppVersion=<version>), or open
; this file in Inno Setup and compile manually. Requires the
; self-contained single-file publish in ..\publish\ShowDesktopOneMonitor.exe

#ifndef AppVersion
  #define AppVersion "2.1.0"
#endif

#define AppName "Show Desktop on One Monitor"
#define AppExeName "ShowDesktopOneMonitor.exe"

[Setup]
AppId={{7E3D8B2A-4C6F-4D2E-9A15-8B0F5C6D7E8F}
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher=DetectiveLon
AppPublisherURL=https://github.com/DetectiveLon/ShowDesktopOneMonitor
AppSupportURL=https://github.com/DetectiveLon/ShowDesktopOneMonitor/issues
AppUpdatesURL=https://github.com/DetectiveLon/ShowDesktopOneMonitor/releases
; Per-user install: no administrator rights needed (upstream issue #2).
PrivilegesRequired=lowest
DefaultDirName={localappdata}\Programs\ShowDesktopOneMonitor
; The directory page stays enabled: the user can choose a different
; install folder during setup. The default is per-user (no admin
; needed to install into it).
DisableDirPage=no
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
LicenseFile=..\LICENSE
SetupIconFile=..\ShowDesktopOneMonitor\sde.ico
UninstallDisplayIcon={app}\{#AppExeName}
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
OutputDir=..\Output
OutputBaseFilename=ShowDesktopOneMonitor-Setup-v{#AppVersion}
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; GroupDescription: "Additional shortcuts:"; Flags: unchecked
Name: "startup"; Description: "Start with Windows at logon"; GroupDescription: "Startup:"; Flags: unchecked
Name: "admintask"; Description: "Always run as administrator (creates a scheduled task at logon; asks once with UAC during setup)"; GroupDescription: "Startup:"; Flags: unchecked

[Files]
Source: "..\publish\{#AppExeName}"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\LICENSE"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\{#AppName}"; Filename: "{app}\{#AppExeName}"
Name: "{group}\Uninstall {#AppName}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExeName}"; Tasks: desktopicon

[Registry]
; Optional "start with Windows": per-user Run key, the same mechanism
; the in-app setting uses (upstream issue #19).
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "ShowDesktopOneMonitor"; ValueData: """{app}\{#AppExeName}"""; Flags: uninsdeletevalue; Tasks: startup

[Run]
Filename: "{app}\{#AppExeName}"; Description: "Start {#AppName} now"; Flags: nowait postinstall skipifsilent

[Code]
procedure StopRunningApp;
var
  ResultCode: Integer;
begin
  Exec('taskkill.exe', '/IM "{#AppExeName}" /F', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
end;

function AdminTaskExists: Boolean;
var
  ResultCode: Integer;
begin
  Result := Exec('schtasks.exe', '/Query /TN "ShowDesktopOneMonitor"', '',
    SW_HIDE, ewWaitUntilTerminated, ResultCode) and (ResultCode = 0);
end;

procedure CreateAdminTask;
var
  Params: String;
  ResultCode: Integer;
begin
  Params := '/Create /TN "ShowDesktopOneMonitor" ' +
    '/TR "\"' + ExpandConstant('{app}\{#AppExeName}') + '\"" ' +
    '/SC ONLOGON /RL HIGHEST /IT /F';
  ShellExec('runas', 'schtasks.exe', Params, '', SW_HIDE,
    ewWaitUntilTerminated, ResultCode);
end;

procedure DeleteAdminTask;
var
  ResultCode: Integer;
begin
  if AdminTaskExists then
    ShellExec('runas', 'schtasks.exe',
      '/Delete /TN "ShowDesktopOneMonitor" /F', '', SW_HIDE,
      ewWaitUntilTerminated, ResultCode);
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep = ssInstall then
    StopRunningApp;

  if (CurStep = ssPostInstall) and WizardIsTaskSelected('admintask') then
  begin
    { One UAC consent during setup creates the highest-privileges
      logon task. The per-user Run key must stay off in this mode so
      only the elevated instance starts (see the app Settings). }
    CreateAdminTask;
    RegDeleteValue(HKEY_CURRENT_USER,
      'Software\Microsoft\Windows\CurrentVersion\Run',
      'ShowDesktopOneMonitor');
  end;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usUninstall then
  begin
    StopRunningApp;
    DeleteAdminTask;
  end;

  if (CurUninstallStep = usPostUninstall) and (not UninstallSilent) then
  begin
    if MsgBox('Remove the app data too (settings and error log in ' +
        ExpandConstant('{localappdata}\ShowDesktopOneMonitor') + ')?',
        mbConfirmation, MB_YESNO) = IDYES then
      DelTree(ExpandConstant('{localappdata}\ShowDesktopOneMonitor'),
        True, True, True);
  end;
end;
