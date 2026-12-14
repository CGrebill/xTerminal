; xTerminal installer (Inno Setup 6). Architecture 10.8; D-031 (installer, manual updates), D-040 (per-user, app\ and
; data\ side by side), D-042 (unsigned), AQ-49 (Inno Setup, per-user, keeps data\, close-applications backstop).
;
; Layout of an install:
;   %LOCALAPPDATA%\Programs\xTerminal\app\    the self-contained ReadyToRun publish (build/publish.ps1); replaced
;                                            wholesale on upgrade
;   %LOCALAPPDATA%\Programs\xTerminal\data\   settings, library, sessions, plugins (D-040); never touched by an
;                                            upgrade; the uninstaller asks before deleting it
;
; Build: build/installer/build-installer.ps1, or by hand:
;   ISCC.exe /DAppVersion=1.2.3 /DFileVersion=1.2.3.0 build\installer\xTerminal.iss
;
; Defines (all optional):
;   AppVersion   SemVer, no leading v (default 0.0.0-dev)
;   FileVersion  numeric a.b.c.d for the Windows version resource (default 0.0.0.0)
;   PublishDir   the publish output (default artifacts\publish\app)
;   OutputDir    where the installer is written (default artifacts\installer)
;
; Silent uninstall: unins000.exe /VERYSILENT /SUPPRESSMSGBOXES keeps data\. Add /DELETEDATA to delete it.
;
; Not here yet: the optional "Open xTerminal here" entry (needs --here and the instance channel, roadmap M1), and
; asking a running instance to exit over the instance channel (Inno's CloseApplications is the backstop meanwhile).
;
; Keep this file ASCII-only.

#ifndef AppVersion
#define AppVersion "0.0.0-dev"
#endif
#ifndef FileVersion
#define FileVersion "0.0.0.0"
#endif
#define RepoRoot AddBackslash(SourcePath) + "..\.."
#ifndef PublishDir
#define PublishDir RepoRoot + "\artifacts\publish\app"
#endif
#ifndef OutputDir
#define OutputDir RepoRoot + "\artifacts\installer"
#endif

#if !FileExists(PublishDir + "\xTerminal.exe")
#error xTerminal.exe is not in PublishDir. Run build/publish.ps1 first, or pass /DPublishDir=<folder>.
#endif

#define AppName "xTerminal"
#define AppExe "xTerminal.exe"
#define RepoUrl "https://github.com/CGrebill/xTerminal"

[Setup]
; Never change AppId: upgrades and the uninstall entry are found by it.
AppId={{653C0AEF-C0D0-444F-AA7A-8F9E42E72B89}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher=xTerminal contributors
AppPublisherURL={#RepoUrl}
AppSupportURL={#RepoUrl}/issues
AppUpdatesURL={#RepoUrl}/releases
AppCopyright=Copyright (c) xTerminal contributors
VersionInfoVersion={#FileVersion}
VersionInfoProductTextVersion={#AppVersion}
VersionInfoDescription={#AppName} Setup

; Per-user, no elevation (D-040): data\ next to the app must be writable by the user.
PrivilegesRequired=lowest
DefaultDirName={localappdata}\Programs\{#AppName}
DisableProgramGroupPage=yes
UsePreviousAppDir=yes

; Windows 11 x64 only (D-068). 10.0.22000 is Windows 11 21H2.
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.22000

; GPL-3.0 (D-011), shown before the destination page.
LicenseFile={#RepoRoot}\LICENSE

OutputDir={#OutputDir}
OutputBaseFilename={#AppName}-{#AppVersion}-win-x64-setup
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
SetupLogging=yes

; The backstop for a running xTerminal (architecture 10.8): Restart Manager closes it before app\ is replaced. Not restarted
; afterwards; the finish page offers to start it.
CloseApplications=yes
RestartApplications=no

UninstallDisplayName={#AppName}
UninstallDisplayIcon={app}\app\{#AppExe}

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[CustomMessages]
english.SafeModeName={#AppName} (safe mode)
english.DeleteDataQuestion=Also delete your xTerminal data?%n%n%1%n%nIt holds your settings, command library, history, sessions and plugins. Choose No to keep it for a later install.
english.DeleteDataFailed=Some files in %1 could not be deleted. Delete the folder yourself when xTerminal is closed.

[InstallDelete]
; Upgrades replace app\ wholesale (D-040, architecture 10.8), so no file of an older version is left behind. data\ is untouched.
Type: filesandordirs; Name: "{app}\app"

[Dirs]
; Created on install, kept on upgrade. Removed only by the code below, after asking.
Name: "{app}\data"; Flags: uninsneveruninstall

[Files]
Source: "{#PublishDir}\*"; DestDir: "{app}\app"; Flags: ignoreversion recursesubdirs createallsubdirs

[UninstallDelete]
; app\ holds binaries only (D-040); remove anything left in it.
Type: filesandordirs; Name: "{app}\app"

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\app\{#AppExe}"
; --safe-mode: start without plugins, the saved layout or the assistant (architecture 10.9).
Name: "{autoprograms}\{cm:SafeModeName}"; Filename: "{app}\app\{#AppExe}"; Parameters: "--safe-mode"

[Run]
Filename: "{app}\app\{#AppExe}"; Description: "{cm:LaunchProgram,{#AppName}}"; Flags: nowait postinstall skipifsilent

[Code]
// The uninstaller asks before deleting data\ (D-040, architecture 10.8). The default is to keep it: No is the default button,
// and a silent uninstall keeps it unless /DELETEDATA is passed. An empty data\ is removed without asking.

function HasParam(const Name: String): Boolean;
var
  I: Integer;
begin
  Result := False;
  for I := 1 to ParamCount do
  begin
    if CompareText(ParamStr(I), Name) = 0 then
    begin
      Result := True;
      Exit;
    end;
  end;
end;

function IsDirEmpty(const Dir: String): Boolean;
var
  Rec: TFindRec;
begin
  Result := True;
  if FindFirst(AddBackslash(Dir) + '*', Rec) then
  begin
    try
      repeat
        if (Rec.Name <> '.') and (Rec.Name <> '..') then
        begin
          Result := False;
          Break;
        end;
      until not FindNext(Rec);
    finally
      FindClose(Rec);
    end;
  end;
end;

function ShouldDeleteData(const DataDir: String): Boolean;
begin
  if IsDirEmpty(DataDir) then
  begin
    Log('xTerminal: data folder is empty; removing it.');
    Result := True;
  end
  else if HasParam('/DELETEDATA') then
  begin
    Log('xTerminal: /DELETEDATA given; deleting the data folder.');
    Result := True;
  end
  else if UninstallSilent then
  begin
    Log('xTerminal: silent uninstall without /DELETEDATA; keeping the data folder.');
    Result := False;
  end
  else
  begin
    Result := MsgBox(FmtMessage(CustomMessage('DeleteDataQuestion'), [DataDir]),
      mbConfirmation, MB_YESNO or MB_DEFBUTTON2) = IDYES;
    if Result then
      Log('xTerminal: the user chose to delete the data folder.')
    else
      Log('xTerminal: the user chose to keep the data folder.');
  end;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  DataDir: String;
begin
  // usUninstall comes after the user confirmed the uninstall and before any file is removed. Deleting data\ here
  // leaves {app} empty once the uninstaller has removed its own files, so the uninstaller removes {app} too.
  if CurUninstallStep = usUninstall then
  begin
    DataDir := ExpandConstant('{app}\data');
    if DirExists(DataDir) then
    begin
      if ShouldDeleteData(DataDir) then
      begin
        if not DelTree(DataDir, True, True, True) then
        begin
          Log('xTerminal: could not delete everything in ' + DataDir + '.');
          if not UninstallSilent then
            MsgBox(FmtMessage(CustomMessage('DeleteDataFailed'), [DataDir]), mbError, MB_OK);
        end;
      end;
    end;
  end;

  // A backstop: if data\ is gone, {app} should not be left behind empty.
  if CurUninstallStep = usPostUninstall then
  begin
    if not DirExists(ExpandConstant('{app}\data')) then
      RemoveDir(ExpandConstant('{app}'));
  end;
end;
