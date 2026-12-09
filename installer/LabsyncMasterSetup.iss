; LabsyncMaster - Inno Setup script
; Per-user install (no admin). Preserves an existing labsync-master.env and
; App.config on reinstall so deployments keep their server URL.
; Build: & "C:\Program Files (x86)\Inno Setup 6\ISCC.exe" installer\LabsyncMasterSetup.iss

#define AppName "Labsync Master"
#define AppVersion "1.1.3"
#define AppExeName "LabsyncMaster.exe"
#define SourceDir "..\LabsyncMaster\bin\Release"

[Setup]
AppId={{9C1F42D8-6B3A-4E77-9D51-2A8E0C74B913}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher=Labsync
DefaultDirName={localappdata}\Programs\LabsyncMaster
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
OutputDir=Output
OutputBaseFilename=LabsyncMasterSetup-{#AppVersion}
SetupIconFile=..\LabsyncMaster\Resources\icon.ico
UninstallDisplayIcon={app}\{#AppExeName}
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
RestartIfNeededByRun=no
CloseApplications=no

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "{#SourceDir}\{#AppExeName}"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#SourceDir}\labsync-lan.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#SourceDir}\Newtonsoft.Json.dll"; DestDir: "{app}"; Flags: ignoreversion
; Runtime configuration (server URL, update channel). Keep an existing file.
Source: "{#SourceDir}\labsync-master.env"; DestDir: "{app}"; Flags: ignoreversion onlyifdoesntexist
; Fallback configuration. Keep an existing file.
Source: "{#SourceDir}\LabsyncMaster.exe.config"; DestDir: "{app}"; Flags: ignoreversion onlyifdoesntexist

[Icons]
Name: "{autoprograms}\Labsync Master"; Filename: "{app}\{#AppExeName}"
Name: "{autodesktop}\Labsync Master"; Filename: "{app}\{#AppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#AppExeName}"; Description: "{cm:LaunchProgram,{#AppName}}"; Flags: nowait postinstall skipifsilent

[UninstallRun]
Filename: "taskkill.exe"; Parameters: "/F /IM {#AppExeName} /T"; Flags: runhidden; RunOnceId: "StopLabsyncMaster"

[Code]
procedure KillMasterProcesses();
var
  ResultCode: Integer;
begin
  Exec('taskkill.exe', '/F /IM {#AppExeName} /T', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usUninstall then
  begin
    KillMasterProcesses();
  end;
end;
