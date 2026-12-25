#ifndef ReleaseVersion
  #error ReleaseVersion is required
#endif
#define Payload "..\..\dist\KeySense-" + ReleaseVersion + "-win-x64-layout2"
#define AppExe "KeySense.exe"

[Setup]
AppId={{ACB587FC-72D9-4DCA-A9F5-320F1D30A63B}
AppName=KeySense
AppVersion={#ReleaseVersion}
AppPublisher=KeySense
VersionInfoVersion={#ReleaseVersion}.0
DefaultDirName={code:DefaultInstallDir}
DisableDirPage=no
UsePreviousAppDir=yes
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
SetupIconFile=..\KeySense.App\keysense.ico
UninstallDisplayIcon={app}\{#AppExe}
OutputDir=..\..\dist
OutputBaseFilename=KeySense-{#ReleaseVersion}-Setup-win-x64
Compression=lzma2/fast
SolidCompression=yes
WizardStyle=modern
CloseApplications=no
AppMutex=Local\KeySense-Running,Local\KeySense-Deployment
RestartApplications=no
ChangesAssociations=no
ShowLanguageDialog=yes

[Languages]
#include "..\..\dist\installer-languages.iss"

[Tasks]
Name: "desktopicon"; Description: "{cm:DesktopShortcut}"

[Files]
Source: "{#Payload}\{#AppExe}"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#Payload}\Application\{#ReleaseVersion}\*"; DestDir: "{app}\Application\{#ReleaseVersion}"; Flags: ignoreversion recursesubdirs createallsubdirs; Excludes: "*.pdb"

[INI]
Filename: "{app}\KeySense.install.ini"; Section: "Install"; Key: "Data"; String: "Data"
Filename: "{app}\KeySense.install.ini"; Section: "Install"; Key: "Language"; String: "{cm:AppLanguage}"

[UninstallRun]
Filename: "{app}\{#AppExe}"; Parameters: "--uninstall"; Flags: runhidden waituntilterminated skipifdoesntexist; RunOnceId: "RemoveVersionedApps"

[UninstallDelete]
Type: files; Name: "{app}\KeySense.install.ini"
Type: dirifempty; Name: "{app}\Updates"
Type: dirifempty; Name: "{app}\Application"

[Icons]
Name: "{userprograms}\KeySense"; Filename: "{app}\{#AppExe}"; WorkingDir: "{app}"; AppUserModelID: "KeySense.Desktop"
Name: "{userdesktop}\KeySense"; Filename: "{app}\{#AppExe}"; WorkingDir: "{app}"; AppUserModelID: "KeySense.Desktop"; Tasks: desktopicon

[Run]
Filename: "{app}\{#AppExe}"; Description: "{cm:LaunchApp}"; Flags: nowait postinstall skipifsilent; Check: ActivationSucceeded

[Code]
var
  Activated: Boolean;

function ActivationSucceeded: Boolean;
begin
  Result := Activated;
end;

function GetCustomSetupExitCode: Integer;
begin
  Result := 0;
  if not Activated then Result := 42;
end;

procedure CurPageChanged(CurPageID: Integer);
begin
  if (CurPageID = wpFinished) and (not Activated) then begin
    WizardForm.FinishedHeadingLabel.Caption := CustomMessage('ActivationFailed');
    WizardForm.FinishedLabel.Caption := CustomMessage('ActivationHelp');
  end;
end;

function GetDriveType(Path: String): Integer;
  external 'GetDriveTypeW@kernel32.dll stdcall';

function DefaultInstallDir(Param: String): String;
var
  N: Integer;
  Drive: String;
  FreeMB, TotalMB: Cardinal;
begin
  Result := ExpandConstant('{localappdata}\Programs\KeySense');
  for N := 68 to 90 do begin
    Drive := Chr(N) + ':\';
    if (CompareText(Drive, ExpandConstant('{sd}\')) <> 0) and
       (GetDriveType(Drive) = 3) and GetSpaceOnDisk(Drive, True, FreeMB, TotalMB) and
       (FreeMB >= 1024) then begin
      Result := Drive + 'Programs\KeySense';
      exit;
    end;
  end;
end;
function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  Filename: String;
  Installed, Incoming: Int64;
  ExitCode: Integer;
begin
  Filename := ExpandConstant('{app}');
  while Length(Filename) > 3 do begin
    if DirExists(Filename + '\.git') or FileExists(Filename + '\.git') then begin
      Result := CustomMessage('OutsideGit');
      exit;
    end;
    Filename := ExtractFileDir(Filename);
  end;
  StrToVersion('{#ReleaseVersion}.0', Incoming);
  Filename := ExpandConstant('{app}\KeySense.App.exe');
  if GetPackedVersion(Filename, Installed) and (Installed > Incoming) then begin
    Result := CustomMessage('NewerInstalled');
    exit;
  end;
  Filename := ExpandConstant('{app}\{#AppExe}');
  if FileExists(Filename) then begin
    if GetPackedVersion(Filename, Installed) and (Installed > Incoming) then begin
      Result := CustomMessage('NewerInstalled');
      exit;
    end;
    if FileExists(ExpandConstant('{app}\Updates\current.json')) then begin
      if not Exec(Filename, '--can-install {#ReleaseVersion}', ExpandConstant('{app}'), SW_HIDE, ewWaitUntilTerminated, ExitCode) or (ExitCode <> 0) then
        Result := CustomMessage('VersionUnknown');
    end;
  end;
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  ExitCode: Integer;
begin
  if CurStep = ssPostInstall then begin
    Activated := Exec(ExpandConstant('{app}\{#AppExe}'), '--install {#ReleaseVersion}', ExpandConstant('{app}'), SW_HIDE, ewWaitUntilTerminated, ExitCode) and (ExitCode = 0);
    if not Activated then Log('Activation failed. Check the training directory and close previous versions.');
  end;
end;
