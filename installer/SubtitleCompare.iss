; Per-user Subtitle Compare installer (Inno Setup 6). Built by Build-Installer.ps1,
; which passes /DAppVersion and /DExePath (and /DSign plus /Ssigntool=... in the
; releasing main-push CI job only).

#ifndef AppVersion
 #error AppVersion must be supplied by Build-Installer.ps1
#endif
#ifndef ExePath
 #error ExePath must be supplied by Build-Installer.ps1
#endif
#ifndef OutputDir
 #define OutputDir "..\dist"
#endif

#define AppTitle "Subtitle Compare"
; Fixed prod AppId: upgrades install in place. Never change it.
#define AppIdGuid "A1D0CD24-BD45-4F25-8858-6575BF341F11"
#define AppIdValue "{{A1D0CD24-BD45-4F25-8858-6575BF341F11}"
#define ExeName "SubtitleCompare.exe"
; Data folder. Also where Install-SubtitleCompare.ps1 (1.1.32 and earlier) put the exe.
#define DataDirName "SubtitleCompare"

[Setup]
AppId={#AppIdValue}
AppName={#AppTitle}
AppVersion={#AppVersion}
AppVerName={#AppTitle} {#AppVersion}
AppPublisher=Andy Rostad
AppPublisherURL=https://github.com/arostad
AppSupportURL=https://github.com/arostad/SubtitleCompare/issues
AppUpdatesURL=https://github.com/arostad/SubtitleCompare/releases/latest
AppComments={#AppTitle} is released under the MIT License.
VersionInfoCompany=Andy Rostad
VersionInfoDescription={#AppTitle} installer
VersionInfoProductName={#AppTitle}
VersionInfoProductVersion={#AppVersion}
VersionInfoVersion={#AppVersion}
VersionInfoCopyright=Copyright (C) 2026 Andy Rostad. MIT License.
DefaultDirName={localappdata}\Programs\SubtitleCompare
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
OutputDir={#OutputDir}
OutputBaseFilename=SubtitleCompare-Installer-v{#AppVersion}
SetupIconFile=..\src\SubtitleCompare.App\Assets\app.ico
UninstallDisplayName={#AppTitle}
UninstallDisplayIcon={app}\{#ExeName}
LicenseFile=..\LICENSE
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
SetupLogging=yes
CloseApplications=yes
RestartApplications=no
#ifdef Sign
; Releasing main-push CI job only: Inno signs Setup and the embedded uninstaller
; (unins000.exe) with Azure Artifact Signing through the "signtool" command.
SignTool=signtool
SignedUninstaller=yes
#endif

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Files]
Source: "{#ExePath}"; DestDir: "{app}"; DestName: "{#ExeName}"; Flags: ignoreversion
Source: "..\LICENSE"; DestDir: "{app}"; DestName: "LICENSE.txt"; Flags: ignoreversion

[Icons]
; Always created, no opt-out task.
Name: "{userprograms}\{#AppTitle}"; Filename: "{app}\{#ExeName}"; WorkingDir: "{app}"
Name: "{userdesktop}\{#AppTitle}"; Filename: "{app}\{#ExeName}"; WorkingDir: "{app}"

[Run]
Filename: "{app}\{#ExeName}"; Description: "Launch {#AppTitle}"; Flags: nowait postinstall skipifsilent

[UninstallDelete]
Type: files; Name: "{app}\update-error.txt"
Type: files; Name: "{app}\.SubtitleCompare-update-helper-*.exe"
Type: files; Name: "{app}\{#ExeName}.*.new"
Type: files; Name: "{app}\SubtitleCompare-Installer-v*.new"

[Code]
var
  RemoveDataRequested: Boolean;
  RemoveDataCheckBox: TNewCheckBox;
  UpdatePrivacyPage: TWizardPage;
  CheckUpdatesCheckBox: TNewCheckBox;
  HadExistingUpdateSetting: Boolean;

function CmdLineParamExists(const Value: String): Boolean;
var
  I: Integer;
begin
  Result := False;
  for I := 1 to ParamCount do
  begin
    if CompareText(ParamStr(I), Value) = 0 then
    begin
      Result := True;
      Exit;
    end;
  end;
end;

function UninstallRegKey: String;
begin
  Result := 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{' + '{#AppIdGuid}' + '}_is1';
end;

procedure DeletePattern(const Pattern: String);
var
  FindRec: TFindRec;
  Dir: String;
begin
  Dir := ExtractFilePath(Pattern);
  if FindFirst(Pattern, FindRec) then
  begin
    try
      repeat
        if FindRec.Attributes and FILE_ATTRIBUTE_DIRECTORY = 0 then
          DeleteFile(Dir + FindRec.Name);
      until not FindNext(FindRec);
    finally
      FindClose(FindRec);
    end;
  end;
end;

procedure DeleteDirPattern(const Pattern: String);
var
  FindRec: TFindRec;
  Dir: String;
begin
  Dir := ExtractFilePath(Pattern);
  if FindFirst(Pattern, FindRec) then
  begin
    try
      repeat
        if (FindRec.Attributes and FILE_ATTRIBUTE_DIRECTORY <> 0) and
           (FindRec.Name <> '.') and (FindRec.Name <> '..') then
          DelTree(Dir + FindRec.Name, True, True, True);
      until not FindNext(FindRec);
    finally
      FindClose(FindRec);
    end;
  end;
end;

{ ---------- Install ---------- }

{ Take over an install made by Install-SubtitleCompare.ps1 (1.1.32 and earlier):
  it put SubtitleCompare.exe in %LOCALAPPDATA%\SubtitleCompare (the same folder
  that holds settings, OCR language files and native libraries) plus Start Menu
  and Desktop shortcuts named "Subtitle Compare". Remove the old exe, its update
  leftovers and those shortcuts; keep every settings and data file. }
function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  OldDir: String;
begin
  Result := '';
  OldDir := ExpandConstant('{localappdata}\{#DataDirName}');
  if CompareText(RemoveBackslashUnlessRoot(ExpandConstant('{app}')), OldDir) = 0 then
    Exit;

  if FileExists(OldDir + '\{#ExeName}') then
  begin
    Log('Taking over the old script install in ' + OldDir);
    if not DeleteFile(OldDir + '\{#ExeName}') then
    begin
      Result := '{#AppTitle} is still running from ' + OldDir + '. Close it, then run Setup again.';
      Exit;
    end;
    DeletePattern(OldDir + '\{#ExeName}.*.new');
    DeletePattern(OldDir + '\.SubtitleCompare-update-*.ps1');
    DeleteFile(OldDir + '\update-error.txt');
  end;

  { Old shortcuts have the same names as ours; [Icons] recreates them pointing at the new install. }
  DeleteFile(ExpandConstant('{userprograms}\{#AppTitle}.lnk'));
  DeleteFile(ExpandConstant('{userdesktop}\{#AppTitle}.lnk'));
  { The script never wrote a Run entry; clear one defensively if present. }
  RegDeleteValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', 'SubtitleCompare');
  RegDeleteValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', '{#AppTitle}');
end;

{ Apps & Features should open our pre-uninstall prompt, not Inno's Yes/No box.
  /SILENT hides ConfirmUninstall and the "successfully removed" message.
  QuietUninstallString is left as Inno writes it so silent uninstalls stay silent. }
procedure PatchUninstallString;
var
  Value: String;
begin
  if not RegQueryStringValue(HKCU, UninstallRegKey, 'UninstallString', Value) then
  begin
    Log('Could not read UninstallString');
    Exit;
  end;
  if Pos('/SCPROMPT', Uppercase(Value)) > 0 then
    Exit;
  Value := Value + ' /SILENT /SCPROMPT';
  if not RegWriteStringValue(HKCU, UninstallRegKey, 'UninstallString', Value) then
    Log('Could not update UninstallString');
end;

function UpdateSettingPath: String;
begin
  Result := ExpandConstant('{localappdata}\{#DataDirName}\check-updates-at-launch.txt');
end;

function LoadSavedCheckUpdates(var Exists: Boolean): Boolean;
var
  Raw: AnsiString;
  Trimmed: String;
begin
  Result := True;
  Exists := FileExists(UpdateSettingPath);
  if not Exists then
    Exit;
  if LoadStringFromFile(UpdateSettingPath, Raw) then
  begin
    Trimmed := Lowercase(Trim(String(Raw)));
    if (Trimmed = 'false') or (Trimmed = '0') or (Trimmed = 'off') then
      Result := False;
  end;
end;

procedure SaveCheckUpdatesChoice(Enabled: Boolean);
var
  Dir, Value: String;
begin
  Dir := ExtractFileDir(UpdateSettingPath);
  ForceDirectories(Dir);
  if Enabled then Value := 'true' else Value := 'false';
  SaveStringToFile(UpdateSettingPath, Value, False);
end;

procedure InitializeWizard;
var
  PrivacyLabel: TNewStaticText;
  InitialChecked: Boolean;
begin
  InitialChecked := LoadSavedCheckUpdates(HadExistingUpdateSetting);

  UpdatePrivacyPage := CreateCustomPage(
    wpLicense,
    'Update checks and privacy',
    'Choose whether {#AppTitle} checks for updates automatically at launch.');

  CheckUpdatesCheckBox := TNewCheckBox.Create(UpdatePrivacyPage);
  CheckUpdatesCheckBox.Parent := UpdatePrivacyPage.Surface;
  CheckUpdatesCheckBox.Left := 0;
  CheckUpdatesCheckBox.Top := 0;
  CheckUpdatesCheckBox.Width := UpdatePrivacyPage.SurfaceWidth;
  CheckUpdatesCheckBox.Caption := 'Check for updates at launch (recommended)';
  CheckUpdatesCheckBox.Checked := InitialChecked;

  PrivacyLabel := TNewStaticText.Create(UpdatePrivacyPage);
  PrivacyLabel.Parent := UpdatePrivacyPage.Surface;
  PrivacyLabel.Left := 0;
  PrivacyLabel.Top := CheckUpdatesCheckBox.Top + CheckUpdatesCheckBox.Height + ScaleY(12);
  PrivacyLabel.Width := UpdatePrivacyPage.SurfaceWidth;
  PrivacyLabel.WordWrap := True;
  PrivacyLabel.AutoSize := True;
  PrivacyLabel.Caption :=
    'Each counted update check adds to a daily count by country and region only. ' +
    'The app asks to be counted at most once per day; later checks that day still look for updates but are not counted. ' +
    'Your IP address and User-Agent are never stored. To limit repeat counting, the server turns the IP address into a ' +
    'one-way scrambled code with a daily key, keeps it for up to one day, then deletes it (at most 20 counted checks per address per day). ' +
    'No identifiers, cookies, or telemetry are used. If the update server cannot be reached, the app asks GitHub for version.txt instead. ' +
    'Cloudflare or GitHub sees your IP address during the connection, as with any web request. ' +
    'Update files download from GitHub only after you choose to update, and you can change this setting anytime in the About window.';
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep = ssPostInstall then
  begin
    PatchUninstallString;
    if not RegWriteStringValue(HKCU, UninstallRegKey, 'DisplayVersion', '{#AppVersion}') then
      Log('Could not set DisplayVersion to {#AppVersion}');

    if WizardSilent then
    begin
      if not HadExistingUpdateSetting then
      begin
        if CmdLineParamExists('/CHECKUPDATES=0') then
          SaveCheckUpdatesChoice(False)
        else
          SaveCheckUpdatesChoice(True);
      end;
    end
    else
    begin
      SaveCheckUpdatesChoice(CheckUpdatesCheckBox.Checked);
    end;
  end;
end;

{ ---------- Uninstall ---------- }

{ Settings, OCR language files and native libraries in %LOCALAPPDATA%\SubtitleCompare,
  compare sessions and update downloads in %TEMP%. }
procedure DeleteAppData;
var
  TempDir, AppDir: String;
begin
  DelTree(ExpandConstant('{localappdata}\{#DataDirName}'), True, True, True);
  TempDir := GetTempDir;
  DelTree(TempDir + '{#DataDirName}', True, True, True);
  DeleteDirPattern(TempDir + 'SubtitleCompare-update-*');
  AppDir := ExpandConstant('{app}');
  if DirExists(AppDir) then
  begin
    DeletePattern(AppDir + '\{#ExeName}.*.new');
    DeletePattern(AppDir + '\SubtitleCompare-Installer-v*.new');
    DeletePattern(AppDir + '\.SubtitleCompare-update-helper-*.exe');
    DeletePattern(AppDir + '\.SubtitleCompare-update-*.ps1');
    DeleteFile(AppDir + '\update-error.txt');
  end;
  Log('Removed {#AppTitle} data from this user profile');
end;

procedure DataLabelClick(Sender: TObject);
begin
  if RemoveDataCheckBox <> nil then
    RemoveDataCheckBox.Checked := not RemoveDataCheckBox.Checked;
end;

function ButtonWidthFor(Owner: TWinControl; const S: String): Integer;
var
  Tmp: TNewStaticText;
begin
  Tmp := TNewStaticText.Create(Owner);
  try
    Tmp.Parent := Owner;
    Tmp.Left := -ScaleX(2000);
    Tmp.AutoSize := True;
    Tmp.Caption := S;
    Result := Tmp.Width + ScaleX(28);
  finally
    Tmp.Free;
  end;
  if Result < ScaleX(90) then
    Result := ScaleX(90);
end;

{ Hidden AutoSize label used only to measure wrapped height, including descent. }
function MeasureWrappedHeight(Owner: TWinControl; const S: String; W: Integer): Integer;
var
  Tmp: TNewStaticText;
begin
  Tmp := TNewStaticText.Create(Owner);
  try
    Tmp.Parent := Owner;
    Tmp.Left := -ScaleX(2000);
    Tmp.Width := W;
    Tmp.WordWrap := True;
    Tmp.AutoSize := True;
    Tmp.Caption := S;
    Result := Tmp.Height;
  finally
    Tmp.Free;
  end;
end;

const
  DataCaption = 'Also remove all {#AppTitle} data (settings, OCR language files, and temporary files)';

{ Builds the prompt on Form and returns the client height it needs. Run once on a
  throw-away form to measure, then on the real form, so the dialog fits its text. }
function BuildUninstallPrompt(Form: TSetupForm; FormH: Integer): Integer;
var
  Title, Body, DataLabel: TNewStaticText;
  UninstallBtn, CancelBtn: TNewButton;
  MarginX, MarginY, InnerW, Y, BoxSize, LabelLeft, LabelW, NeedH, LineH: Integer;
  BtnW1, BtnW2, BtnH, BtnY: Integer;
begin
  MarginX := ScaleX(20);
  MarginY := ScaleY(16);
  InnerW := Form.ClientWidth - (MarginX * 2);
  Y := MarginY;

  Title := TNewStaticText.Create(Form);
  Title.Parent := Form;
  Title.Left := MarginX;
  Title.Top := Y;
  Title.Width := InnerW;
  Title.AutoSize := True;
  Title.WordWrap := True;
  Title.Font.Name := 'Segoe UI';
  Title.Font.Size := 11;
  Title.Font.Style := [fsBold];
  Title.Caption := 'Uninstall {#AppTitle}?';
  Y := Title.Top + Title.Height + ScaleY(10);

  Body := TNewStaticText.Create(Form);
  Body.Parent := Form;
  Body.Left := MarginX;
  Body.Top := Y;
  Body.Width := InnerW;
  Body.AutoSize := True;
  Body.WordWrap := True;
  Body.Caption := 'This removes the app and its shortcuts. Settings stay on this PC unless you also choose to remove them.';
  Y := Body.Top + Body.Height + ScaleY(12);

  BoxSize := ScaleY(18);
  if BoxSize < ScaleX(16) then
    BoxSize := ScaleX(16);
  LabelLeft := MarginX + BoxSize + ScaleX(8);
  LabelW := Form.ClientWidth - MarginX - LabelLeft;
  NeedH := MeasureWrappedHeight(Form, DataCaption, LabelW);
  LineH := MeasureWrappedHeight(Form, 'Ag', LabelW);
  if NeedH < BoxSize then
    NeedH := BoxSize;
  NeedH := NeedH + ScaleY(4);

  { The box is centred on the first line of its caption, with a little padding so
    the themed glyph is not clipped at high scale. }
  RemoveDataCheckBox := TNewCheckBox.Create(Form);
  RemoveDataCheckBox.Parent := Form;
  RemoveDataCheckBox.Caption := '';
  RemoveDataCheckBox.Left := MarginX - ScaleX(4);
  RemoveDataCheckBox.Top := Y + ((LineH - BoxSize) div 2) - ScaleY(4);
  RemoveDataCheckBox.Width := BoxSize + ScaleX(8);
  RemoveDataCheckBox.Height := BoxSize + ScaleY(8);
  RemoveDataCheckBox.Checked := RemoveDataRequested;
  RemoveDataCheckBox.TabOrder := 0;

  DataLabel := TNewStaticText.Create(Form);
  DataLabel.Parent := Form;
  DataLabel.Left := LabelLeft;
  DataLabel.Top := Y;
  DataLabel.Width := LabelW;
  DataLabel.AutoSize := True;
  DataLabel.WordWrap := True;
  DataLabel.Caption := DataCaption;
  DataLabel.OnClick := @DataLabelClick;
  Y := Y + NeedH + ScaleY(20);

  BtnH := ScaleY(28);
  BtnW1 := ButtonWidthFor(Form, 'Uninstall');
  BtnW2 := ButtonWidthFor(Form, 'Cancel');
  BtnY := Y;
  if FormH > 0 then
    BtnY := FormH - MarginY - BtnH;
  if BtnY < Y then
    BtnY := Y;

  CancelBtn := TNewButton.Create(Form);
  CancelBtn.Parent := Form;
  CancelBtn.Caption := 'Cancel';
  CancelBtn.Width := BtnW2;
  CancelBtn.Height := BtnH;
  CancelBtn.Left := Form.ClientWidth - MarginX - BtnW2;
  CancelBtn.Top := BtnY;
  CancelBtn.Cancel := True;
  CancelBtn.ModalResult := mrCancel;
  CancelBtn.TabOrder := 2;

  UninstallBtn := TNewButton.Create(Form);
  UninstallBtn.Parent := Form;
  UninstallBtn.Caption := 'Uninstall';
  UninstallBtn.Width := BtnW1;
  UninstallBtn.Height := BtnH;
  UninstallBtn.Left := CancelBtn.Left - ScaleX(8) - BtnW1;
  UninstallBtn.Top := BtnY;
  UninstallBtn.Default := False;
  UninstallBtn.ModalResult := mrOk;
  UninstallBtn.TabOrder := 1;

  { Focus starts on the checkbox, so a stray Enter does not uninstall. }
  Form.ActiveControl := RemoveDataCheckBox;
  Result := BtnY + BtnH + MarginY;
end;

function NewPromptForm(DesignH: Integer): TSetupForm;
begin
  { Inno 6.6+: size in 96-DPI design pixels, scaled by the function. }
  Result := CreateCustomForm(470, DesignH, True, True);
  Result.Caption := 'Uninstall {#AppTitle}';
  Result.BorderStyle := bsDialog;
  Result.Position := poScreenCenter;
  Result.Font.Name := 'Segoe UI';
  Result.Font.Size := 9;
end;

{ Blocking first step of an interactive uninstall. Nothing has been removed while
  it is up; Cancel returns False and InitializeUninstall aborts. }
function ShowUninstallDataPrompt: Boolean;
var
  Form: TSetupForm;
  NeedPx, DesignH: Integer;
begin
  Form := NewPromptForm(400);
  try
    NeedPx := BuildUninstallPrompt(Form, 0);
  finally
    RemoveDataCheckBox := nil;
    Form.Free;
  end;
  DesignH := (NeedPx * 1000 + ScaleY(1000) - 1) div ScaleY(1000);
  Form := NewPromptForm(DesignH);
  try
    BuildUninstallPrompt(Form, Form.ClientHeight);
    Result := Form.ShowModal = mrOk;
    if Result then
      RemoveDataRequested := RemoveDataCheckBox.Checked;
    Log('Uninstall prompt: ' + IntToStr(Ord(Result)) + ', remove data: ' + IntToStr(Ord(RemoveDataRequested)));
  finally
    RemoveDataCheckBox := nil;
    Form.Free;
  end;
end;

function QuotedParam(const S: String): String;
begin
  if (Pos(' ', S) > 0) or (Pos('"', S) > 0) then
    Result := AddQuotes(S)
  else
    Result := S;
end;

{ An uninstall started without /SCPROMPT (an older UninstallString, or unins000.exe
  run by hand) relaunches as /SILENT /SCPROMPT so Inno skips its Yes/No box. }
function RelaunchWithPrompt: Boolean;
var
  Args, P: String;
  I, ResultCode: Integer;
begin
  Args := '/SILENT /SCPROMPT';
  for I := 1 to ParamCount do
  begin
    P := ParamStr(I);
    if (CompareText(P, '/SILENT') <> 0) and
       (CompareText(P, '/VERYSILENT') <> 0) and
       (CompareText(P, '/SCPROMPT') <> 0) then
      Args := Args + ' ' + QuotedParam(P);
  end;
  if not Exec(ExpandConstant('{uninstallexe}'), Args, '', SW_SHOWNORMAL, ewNoWait, ResultCode) then
  begin
    Log('Could not relaunch the uninstaller with the data prompt');
    Result := ShowUninstallDataPrompt;
    Exit;
  end;
  Result := False;
end;

function InitializeUninstall: Boolean;
begin
  { Silent uninstalls keep data unless /REMOVEDATA=1 is passed. }
  RemoveDataRequested := CmdLineParamExists('/REMOVEDATA=1');

  if CmdLineParamExists('/SCPROMPT') then
  begin
    if CmdLineParamExists('/VERYSILENT') then
    begin
      Result := True;
      Exit;
    end;
    Result := ShowUninstallDataPrompt;
    Exit;
  end;

  if UninstallSilent then
  begin
    Result := True;
    Exit;
  end;

  Result := RelaunchWithPrompt;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if (CurUninstallStep = usPostUninstall) and RemoveDataRequested then
    DeleteAppData;
end;
