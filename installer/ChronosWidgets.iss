#define AppVersion "1.1.1"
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
type TProcessHandles = array of THandle;
function OpenProcess(Access: LongWord; Inherit: Boolean; ProcessId: LongWord): THandle;
  external 'OpenProcess@kernel32.dll stdcall';
function WaitForSingleObject(Handle: THandle; Milliseconds: LongWord): LongWord;
  external 'WaitForSingleObject@kernel32.dll stdcall';
function CloseProcessHandle(Handle: THandle): Boolean;
  external 'CloseHandle@kernel32.dll stdcall';

function CaptureAppProcesses(var Handles: TProcessHandles): Boolean;
var Locator, Services, Rows, Row: Variant; I: Integer; H: THandle; Target: String;
begin
  Result := False;
  try
    Target := ExpandConstant('{app}\ChronosWidgets.exe');
    StringChangeEx(Target, '\', '\\', True);
    StringChangeEx(Target, '''', '\''', True);
    Locator := CreateOleObject('WbemScripting.SWbemLocator');
    Services := Locator.ConnectServer('', 'root\CIMV2');
    Rows := Services.ExecQuery('SELECT ProcessId FROM Win32_Process WHERE Name=''ChronosWidgets.exe'' AND ExecutablePath=''' + Target + '''');
    for I := 0 to Rows.Count - 1 do begin
      Row := Rows.ItemIndex(I);
      H := OpenProcess($00100000, False, Row.ProcessId);
      if H = 0 then begin
        if DLLGetLastError <> 87 then Exit;
      end else begin
        SetArrayLength(Handles, GetArrayLength(Handles) + 1);
        Handles[GetArrayLength(Handles) - 1] := H;
      end;
    end;
    Result := True;
  except
    Log('Could not verify running application processes.');
  end;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var Code, I, Attempt: Integer; Handles: TProcessHandles; Running: Boolean;
begin
  Result := '';
  if not FileExists(ExpandConstant('{app}\ChronosWidgets.exe')) then Exit;
  if not CaptureAppProcesses(Handles) then begin
    Result := 'Cannot verify whether Chronos Widgets has exited. Close the application and retry installation.';
    for I := 0 to GetArrayLength(Handles) - 1 do CloseProcessHandle(Handles[I]);
    Exit;
  end;
  try
    if not Exec(ExpandConstant('{app}\ChronosWidgets.exe'), '--shutdown', '', SW_HIDE, ewWaitUntilTerminated, Code) then begin
      if GetArrayLength(Handles) > 0 then begin
        Result := 'Unable to request application shutdown. Close Chronos Widgets and retry.';
        Exit;
      end;
    end;
    { The old helper can exit before the real process does. Wait on actual process handles. }
    for Attempt := 0 to 150 do begin
      Running := False;
      for I := 0 to GetArrayLength(Handles) - 1 do
        if WaitForSingleObject(Handles[I], 0) = $00000102 then Running := True;
      if not Running then Exit;
      Sleep(100);
    end;
    Result := 'Chronos Widgets is still using application files. Exit it from the tray or Task Manager, then retry. Your login and layout are preserved.';
  finally
    for I := 0 to GetArrayLength(Handles) - 1 do CloseProcessHandle(Handles[I]);
  end;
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
