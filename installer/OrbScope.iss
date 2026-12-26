; Compile with ISCC /DPayloadDir=<absolute folder containing OrbScope.exe> OrbScope.iss
#ifndef PayloadDir
  #error PayloadDir is required
#endif
#define AppExe PayloadDir + "\OrbScope.exe"
#define AppVer GetVersionNumbersString(AppExe)
[Setup]
#ifdef TestInstall
AppId=OrbScope.InstallTest
Uninstallable=yes
CreateUninstallRegKey=no
OutputBaseFilename=InstallTest
#else
AppId=OrbScope.Desktop
OutputBaseFilename=OrbScope-{#AppVer}-Setup-x64
AppMutex=Local\OrbScope.Desktop
#endif
AppName=OrbScope
AppVersion={#AppVer}
AppPublisher=OrbScope
AppPublisherURL=https://github.com/germypan/germypan-Exiled-Exchange-2-GFN
VersionInfoVersion={#AppVer}
DefaultDirName={localappdata}\Programs\OrbScope
DisableDirPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
MinVersion=10.0
WizardStyle=modern
SetupIconFile=..\src\Windows\OrbScope.ico
UninstallDisplayIcon={app}\OrbScope.exe
OutputDir={#PayloadDir}
Compression=zip/1
CloseApplications=no
AllowNoIcons=yes
DisableProgramGroupPage=yes
DefaultGroupName=OrbScope
UsePreviousTasks=no
UsePreviousAppDir=no

[Languages]
Name: "italian"; MessagesFile: "compiler:Languages\Italian.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; Flags: unchecked

[Files]
Source: "{#AppExe}"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#PayloadDir}\OrbScope.sha256"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
#ifdef TestInstall
Name: "{app}\TestShortcut"; Filename: "{app}\OrbScope.exe"; WorkingDir: "{app}"
#else
Name: "{userprograms}\OrbScope"; Filename: "{app}\OrbScope.exe"; WorkingDir: "{app}"
Name: "{userdesktop}\OrbScope"; Filename: "{app}\OrbScope.exe"; WorkingDir: "{app}"; Tasks: desktopicon
#endif

[Run]
Filename: "{app}\OrbScope.exe"; Description: "{cm:LaunchProgram,OrbScope}"; Flags: nowait postinstall skipifsilent

[Code]
function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  Target, Marker: String;
  OldHash: AnsiString;
  OldVersion, NewVersion: Int64;
begin
  Result := '';
  Target := ExpandConstant('{app}\OrbScope.exe');
  Marker := ExpandConstant('{app}\OrbScope.sha256');
  if FileExists(Target) or FileExists(Marker) then begin
    Result := 'Installazione esistente non verificabile. Nessun file sostituito.';
    if not FileExists(Target) or not LoadStringFromFile(Marker, OldHash) then exit;
    if CompareText(Trim(String(OldHash)), GetSHA256OfFile(Target)) <> 0 then exit;
    if not GetPackedVersion(Target, OldVersion) then exit;
    if not StrToVersion('{#AppVer}', NewVersion) then exit;
    if ComparePackedVersion(OldVersion, NewVersion) > 0 then begin
      Result := 'È già installata una versione più recente.';
      exit;
    end;
    Result := '';
  end;
end;
