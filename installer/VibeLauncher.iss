#define AppName "VibeLauncher"
#define AppVersion "0.3.0"
#define AppPublisher "VibeLauncher Team"
#define AppExe "VibeLauncher.exe"

[Setup]
AppId={{8F9D7D1B-5C8D-4A2A-9B9D-41B4A3D19E20}
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher={#AppPublisher}
DefaultDirName={localappdata}\Programs\VibeLauncher
DefaultGroupName={#AppName}
UninstallDisplayIcon={app}\{#AppExe}
OutputDir=..\artifacts
OutputBaseFilename=VibeLauncher-Setup
ArchitecturesInstallIn64BitMode=x64
PrivilegesRequired=lowest
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
SetupLogging=yes

[Tasks]
Name: "desktopicon"; Description: "Создать ярлык на рабочем столе"; GroupDescription: "Дополнительные ярлыки:"; Flags: checkedonce

[Files]
Source: "..\VibeLauncher\bin\Release\net8.0-windows\win-x64\publish\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "..\VibeLauncher.Uninstaller\bin\Release\net8.0-windows\win-x64\publish\*"; DestDir: "{app}\Uninstaller"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\VibeLauncher"; Filename: "{app}\{#AppExe}"
Name: "{group}\Удалить VibeLauncher"; Filename: "{app}\Uninstaller\VibeLauncher.Uninstaller.exe"
Name: "{autodesktop}\VibeLauncher"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#AppExe}"; Description: "Запустить VibeLauncher"; Flags: postinstall nowait skipifsilent

[Code]
function InitializeUninstall(): Boolean;
var
  ResultCode: Integer;
begin
  { The custom window launches the real uninstaller with this marker after confirmation. }
  if ExpandConstant('{param:VibeConfirmed|0}') = '1' then
  begin
    Result := True;
    exit;
  end;

  if not Exec(ExpandConstant('{app}\\Uninstaller\\VibeLauncher.Uninstaller.exe'),
    '', '', SW_SHOWNORMAL, ewNoWait, ResultCode) then
  begin
    MsgBox('Не удалось открыть окно удаления VibeLauncher.', mbError, MB_OK);
  end;

  { Cancel the standard uninstall UI. The custom window will relaunch it after confirmation. }
  Result := False;
end;
