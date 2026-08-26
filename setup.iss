#define MyAppName "站起来 StandUpNow"
#define MyAppVersion "1.0.0"

[Setup]
AppId={{6B8F2A31-4C7D-4E29-9A15-D3F0C8E27B44}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher=StandUpNow
DefaultDirName={localappdata}\Programs\StandUpNow
DefaultGroupName=站起来
DisableProgramGroupPage=yes
OutputDir=dist
OutputBaseFilename=StandUpNow_Setup_{#MyAppVersion}
SetupIconFile=Assets\app.ico
UninstallDisplayIcon={app}\StandUpNow.exe
Compression=lzma2/max
SolidCompression=yes
PrivilegesRequired=lowest
WizardStyle=modern
CloseApplications=no

[Languages]
Name: "chinesesimplified"; MessagesFile: "ChineseSimplified.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"
Name: "autostart"; Description: "开机自动启动站起来"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "bin\Release\net8.0\win-x64\publish\StandUpNow.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "bin\Release\net8.0\win-x64\publish\Assets\*"; DestDir: "{app}\Assets"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\站起来 StandUpNow"; Filename: "{app}\StandUpNow.exe"
Name: "{group}\卸载 站起来"; Filename: "{uninstallexe}"
Name: "{autodesktop}\站起来 StandUpNow"; Filename: "{app}\StandUpNow.exe"; Tasks: desktopicon

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "StandUpNow"; ValueData: """{app}\StandUpNow.exe"""; Flags: uninsdeletevalue; Tasks: autostart

[Run]
Filename: "{app}\StandUpNow.exe"; Description: "{cm:LaunchProgram,站起来 StandUpNow}"; Flags: nowait postinstall skipifsilent

[Code]
function InitializeSetup(): Boolean;
var
  ResultCode: Integer;
begin
  Exec(ExpandConstant('{cmd}'), '/C taskkill /F /IM StandUpNow.exe', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
  Result := True;
end;

function InitializeUninstall(): Boolean;
var
  ResultCode: Integer;
begin
  Exec(ExpandConstant('{cmd}'), '/C taskkill /F /IM StandUpNow.exe', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
  Result := True;
end;
