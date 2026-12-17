[Setup]
AppId=NMRduino.WindowsLauncher
AppName=NMRduino Launcher
AppVersion=1.0
DefaultDirName={localappdata}\Programs\NMRduino\Launcher
PrivilegesRequired=lowest
DisableDirPage=yes
DisableProgramGroupPage=yes
DisableReadyPage=no
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.22000
SetupIconFile=icon.ico
WizardStyle=modern dark
WizardSmallImageFile=logo.png
WizardSmallImageBackColor=#2b2b2b
UninstallDisplayIcon={app}\NMRduinoLauncher.exe
OutputBaseFilename=NMRduino-Windows-Installer-v1
OutputDir=Output
Compression=lzma2
[Tasks]
Name: desktopicon; Description: "Create a desktop shortcut"
[Files]
Source: "logo.png"; Flags: dontcopy
Source: "NMRduinoLauncher.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "nmrduino-3.41-win64.zip"; DestDir: "{app}"; Flags: ignoreversion
Source: "LICENCE"; DestDir: "{app}"; Flags: ignoreversion
[Icons]
Name: "{userprograms}\NMRduino"; Filename: "{app}\NMRduinoLauncher.exe"
Name: "{userdesktop}\NMRduino"; Filename: "{app}\NMRduinoLauncher.exe"; Tasks: desktopicon
Name: "{userprograms}\NMRduino versions"; Filename: "{app}\NMRduinoLauncher.exe"; Parameters: "--manage"
[Run]
Filename: "{app}\NMRduinoLauncher.exe"; Description: "Open NMRduino"; Flags: postinstall nowait skipifsilent

[Messages]
SetupWindowTitle=Install NMRduino
ReadyLabel1=Setup will install the NMRduino launcher for your Windows account.

[Code]
procedure InitializeWizard;
var
  Mark: TBitmapImage;
  Src: TPngImage;
  X, Y, Shade, Edge, Delta, Padding: Integer;
begin
  WizardForm.Caption := 'Install NMRduino';
  WizardForm.SelectGroupBitmapImage.Visible := False;
  WizardForm.WizardSmallBitmapImage.Visible := False;
  Edge := ScaleX(84);
  Padding := ScaleX(8);
  Delta := Edge + 2 * Padding - WizardForm.MainPanel.Height;
  if Delta > 0 then
  begin
    WizardForm.MainPanel.Height := WizardForm.MainPanel.Height + Delta;
    WizardForm.Bevel1.Top := WizardForm.Bevel1.Top + Delta;
    WizardForm.InnerNotebook.SetBounds(WizardForm.InnerNotebook.Left,
      WizardForm.InnerNotebook.Top + Delta, WizardForm.InnerNotebook.Width,
      WizardForm.InnerNotebook.Height - Delta);
    WizardForm.PageNameLabel.Top := WizardForm.PageNameLabel.Top + Delta div 2;
    WizardForm.PageDescriptionLabel.Top := WizardForm.PageDescriptionLabel.Top + Delta div 2;
  end;

  Mark := TBitmapImage.Create(WizardForm);
  Mark.Parent := WizardForm.MainPanel;
  Mark.AutoSize := False;
  Mark.Stretch := True;
  Mark.Anchors := [akTop, akRight];
  Mark.SetBounds(WizardForm.MainPanel.Width - Edge - Padding,
    (WizardForm.MainPanel.Height - Edge) div 2, Edge, Edge);
  WizardForm.PageNameLabel.Width := Mark.Left - Padding - WizardForm.PageNameLabel.Left;
  WizardForm.PageDescriptionLabel.Width := Mark.Left - Padding - WizardForm.PageDescriptionLabel.Left;

  { Render the original grayscale logo as white on the dark wizard surface.
    Preserve the smooth edges and leave the launcher asset untouched. }
  ExtractTemporaryFile('logo.png');
  Src := TPngImage.Create;
  try
    Src.LoadFromFile(ExpandConstant('{tmp}\logo.png'));
    Mark.Bitmap.Width := Src.Width;
    Mark.Bitmap.Height := Src.Height;
    for Y := 0 to Src.Height - 1 do
      for X := 0 to Src.Width - 1 do
      begin
        Shade := Src.Canvas.Pixels[X, Y] and 255;
        Shade := 43 + (212 * Shade + 127) div 255;
        Mark.Bitmap.Canvas.Pixels[X, Y] := Shade * $010101;
      end;
  finally
    Src.Free;
  end;
end;

function UpdateReadyMemo(Space, NewLine, MemoUserInfoInfo, MemoDirInfo,
  MemoTypeInfo, MemoComponentsInfo, MemoGroupInfo, MemoTasksInfo: String): String;
begin
  Result := 'Launcher folder' + NewLine + Space + ExpandConstant('{app}') +
    NewLine + NewLine + 'Start menu shortcuts' + NewLine + Space +
    'NMRduino and NMRduino versions' + NewLine + Space + ExpandConstant('{userprograms}');
  if WizardIsTaskSelected('desktopicon') then
    Result := Result + NewLine + NewLine + 'Desktop shortcut' + NewLine +
      Space + ExpandConstant('{userdesktop}\NMRduino.lnk');
end;
