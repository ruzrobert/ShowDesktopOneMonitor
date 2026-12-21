; Show Desktop on One Monitor - Inno Setup installer script
; Build with build.ps1 (which passes /DAppVersion=<version>), or open
; this file in Inno Setup and compile manually. Requires the
; self-contained single-file publish in ..\publish\ShowDesktopOneMonitor.exe

#ifndef AppVersion
  #define AppVersion "2.0.0"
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

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep = ssInstall then
    StopRunningApp;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usUninstall then
    StopRunningApp;
end;
