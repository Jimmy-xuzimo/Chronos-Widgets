#define AppVersion "1.1.0"
[Setup]
AppId={{52C709D9-2672-4B11-8BE5-59AD854D309A}
AppName=Chronos Widgets
AppVersion={#AppVersion}
AppPublisher=Jimmy-xuzimo
AppPublisherURL=https://github.com/Jimmy-xuzimo/Chronos-Widgets
AppSupportURL=https://github.com/Jimmy-xuzimo/Chronos-Widgets/issues
DefaultDirName={localappdata}\Programs\ChronosWidgets
DefaultGroupName=Chronos Widgets
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.22000
OutputDir=..\artifacts
OutputBaseFilename=ChronosWidgets-{#AppVersion}-win-x64-setup
SetupIconFile=..\src\ChronosWidgets\Assets\app.ico
UninstallDisplayIcon={app}\ChronosWidgets.exe
LicenseFile=..\LICENSE
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes
RestartApplications=no
DisableProgramGroupPage=yes
VersionInfoVersion={#AppVersion}.0
[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; Flags: unchecked
Name: "startup"; Description: "Start when I sign in to Windows"; Flags: unchecked
[Files]
Source: "..\artifacts\publish\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
[Icons]
Name: "{group}\Chronos Widgets"; Filename: "{app}\ChronosWidgets.exe"
Name: "{group}\Uninstall Chronos Widgets"; Filename: "{uninstallexe}"
Name: "{autodesktop}\Chronos Widgets"; Filename: "{app}\ChronosWidgets.exe"; Tasks: desktopicon
[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "ChronosWidgets"; ValueData: """{app}\ChronosWidgets.exe"" --background"; Flags: uninsdeletevalue; Tasks: startup
[Run]
Filename: "{app}\ChronosWidgets.exe"; Description: "Open Chronos Widgets"; Flags: nowait postinstall skipifsilent
[UninstallRun]
Filename: "{app}\ChronosWidgets.exe"; Parameters: "--shutdown"; Flags: runhidden waituntilterminated; RunOnceId: "CloseWidgets"
[Code]
function PrepareToInstall(var NeedsRestart: Boolean): String;
var Code: Integer;
begin
  Result := '';
  if FileExists(ExpandConstant('{app}\ChronosWidgets.exe')) then
    Exec(ExpandConstant('{app}\ChronosWidgets.exe'), '--shutdown', '', SW_HIDE, ewWaitUntilTerminated, Code);
end;
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var Base: String; KeepLayout: Boolean;
begin
  if CurUninstallStep = usPostUninstall then begin
    Base := ExpandConstant('{localappdata}\ChronosWidgets');
    DeleteFile(Base + '\credentials.dat');
    DeleteFile(Base + '\credentials.dat.tmp');
    DeleteFile(Base + '\error.log');
    KeepLayout := True;
    if not UninstallSilent then
      KeepLayout := MsgBox('Keep your widget layout and appearance for a future installation? Login credentials are always removed.', mbConfirmation, MB_YESNO) = IDYES;
    if not KeepLayout then begin
      DeleteFile(Base + '\settings.json');
      DeleteFile(Base + '\settings.json.tmp');
      RemoveDir(Base);
    end;
  end;
end;
