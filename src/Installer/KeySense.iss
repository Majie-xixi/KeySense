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

[Messages]
SetupWindowTitle=安装 %1
ButtonBack=< 上一步
ButtonNext=下一步 >
ButtonInstall=安装
ButtonCancel=取消
ButtonFinish=完成
ButtonWizardBrowse=浏览…
WizardSelectDir=选择安装位置
SelectDirDesc=将 [name] 安装到哪里？
SelectDirLabel3=默认将训练记录、AI 材料和报告保存在安装位置下的 Data 文件夹。
SelectDirBrowseLabel=首次运行将迁移原有训练库并保留原件。请选择个人专用目录，请勿选择 Git 仓库或共享文件夹。
DiskSpaceMBLabel=程序至少需要 [mb] MB 可用空间，迁移数据另需空间。
WizardSelectTasks=快捷方式
SelectTasksDesc=选择启动方式
SelectTasksLabel2=已包含开始菜单快捷方式。你也可以将 [name] 添加到桌面。
WizardReady=准备安装
ReadyLabel1=即将安装 [name]。
ReadyLabel2a=点击“安装”继续，或返回更改设置。
ReadyMemoDir=安装位置
ReadyMemoTasks=附加任务
WizardPreparing=正在准备
WizardInstalling=正在安装
InstallingLabel=正在安装 [name]，请稍候。
FinishedHeadingLabel=[name] 安装完成
FinishedLabel=可以从开始菜单启动 [name]。训练数据独立于程序版本保存。
ClickFinish=点击“完成”退出。
ConfirmUninstall=卸载 %1？训练记录和 AI 文件会保留。
UninstalledAll=已卸载 %1，数据已保留。

[Tasks]
Name: "desktopicon"; Description: "创建桌面快捷方式"

[Files]
Source: "{#Payload}\{#AppExe}"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#Payload}\Application\{#ReleaseVersion}\*"; DestDir: "{app}\Application\{#ReleaseVersion}"; Flags: ignoreversion recursesubdirs createallsubdirs; Excludes: "*.pdb"

[INI]
Filename: "{app}\KeySense.install.ini"; Section: "Install"; Key: "Data"; String: "Data"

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
Filename: "{app}\{#AppExe}"; Description: "启动 KeySense"; Flags: nowait postinstall skipifsilent; Check: ActivationSucceeded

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
    WizardForm.FinishedHeadingLabel.Caption := '未能启用新版 KeySense';
    WizardForm.FinishedLabel.Caption := '请正常退出旧版，检查训练库和安装目录后重新运行安装程序。';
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
      Result := '请将 KeySense 安装在 Git 仓库之外。';
      exit;
    end;
    Filename := ExtractFileDir(Filename);
  end;
  StrToVersion('{#ReleaseVersion}.0', Incoming);
  Filename := ExpandConstant('{app}\KeySense.App.exe');
  if GetPackedVersion(Filename, Installed) and (Installed > Incoming) then begin
    Result := '已安装更高版本的 KeySense。';
    exit;
  end;
  Filename := ExpandConstant('{app}\{#AppExe}');
  if FileExists(Filename) then begin
    if GetPackedVersion(Filename, Installed) and (Installed > Incoming) then begin
      Result := '已安装更高版本的 KeySense。';
      exit;
    end;
    if FileExists(ExpandConstant('{app}\Updates\current.json')) then begin
      if not Exec(Filename, '--can-install {#ReleaseVersion}', ExpandConstant('{app}'), SW_HIDE, ewWaitUntilTerminated, ExitCode) or (ExitCode <> 0) then
        Result := '无法确认版本或已安装更高版本的 KeySense。';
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
