[Code]
// KAN-386: de .NET Desktop Runtime van Modelbouwer (.NET {#DotNetDesktopRuntimeMajor}); de versie staat in Product.iss.
// [Code] staat bovenaan: Database.iss komt ervoor, en daarin is een regel met ; al Pascal.
var
  DownloadPage: TDownloadWizardPage;
  RuntimeNeedsRestart: Boolean;

function IsDotNetDesktopRuntimeInstalled(): Boolean;
var
  BaseDir: String;
  FindRec: TFindRec;
begin
  Result := False;
  // Modelbouwer is een x64-app. Op Windows ARM64 staat de x64-runtime in dotnet\x64; dotnet zelf is daar de ARM64-runtime.
  if IsArm64 then
    BaseDir := ExpandConstant('{commonpf64}\dotnet\x64\shared\Microsoft.WindowsDesktop.App')
  else
    BaseDir := ExpandConstant('{commonpf64}\dotnet\shared\Microsoft.WindowsDesktop.App');
  if not DirExists(BaseDir) then
    Exit;

  if FindFirst(BaseDir + '\{#DotNetDesktopRuntimeMajor}.*', FindRec) then
  begin
    try
      repeat
        // Een previewversie (10.0.0-preview...) gebruikt een release-app niet: alleen mappen zonder achtervoegsel tellen
        if ((FindRec.Attributes and FILE_ATTRIBUTE_DIRECTORY) <> 0) and (Pos('-', FindRec.Name) = 0) then
        begin
          Result := True;
          Exit;
        end;
      until not FindNext(FindRec);
    finally
      FindClose(FindRec);
    end;
  end;
end;

function OnDownloadProgress(const Url, FileName: String; const Progress, ProgressMax: Int64): Boolean;
begin
  Result := True;
end;

procedure InitializeWizard;
begin
  DownloadPage := CreateDownloadPage(
    CustomMessage('RuntimeCaption'),
    FmtMessage(CustomMessage('RuntimeDescription'), ['{#DotNetDesktopRuntimeVersion}']),
    @OnDownloadProgress);
  DownloadPage.ShowBaseNameInsteadOfUrl := True;
end;

function NextButtonClick(CurPageID: Integer): Boolean;
var
  ResultCode: Integer;
begin
  Result := True;

  if (CurPageID = wpReady) and (not IsDotNetDesktopRuntimeInstalled()) then
  begin
    DownloadPage.Clear;
    DownloadPage.Add(
      '{#DotNetDesktopRuntimeUrl}',
      '{#DotNetDesktopRuntimeFileName}',
      '{#DotNetDesktopRuntimeSha256}');
    DownloadPage.Show;
    try
      try
        DownloadPage.Download;
      except
        SuppressibleMsgBox(FmtMessage(CustomMessage('RuntimeDownloadFailed'), [AddPeriod(GetExceptionMessage)]),
          mbError, MB_OK, IDOK);
        Result := False;
        Exit;
      end;

      if not Exec(
        ExpandConstant('{tmp}\{#DotNetDesktopRuntimeFileName}'),
        '/install /quiet /norestart', '', SW_HIDE, ewWaitUntilTerminated, ResultCode) then
      begin
        SuppressibleMsgBox(CustomMessage('RuntimeStartFailed'), mbError, MB_OK, IDOK);
        Result := False;
      end
      else if ResultCode = 3010 then
        // Gelukt, maar Windows moet herstarten; NeedRestart laat Setup dat aan het einde melden
        RuntimeNeedsRestart := True
      else if ResultCode <> 0 then
      begin
        SuppressibleMsgBox(FmtMessage(CustomMessage('RuntimeInstallFailed'), [IntToStr(ResultCode)]),
          mbError, MB_OK, IDOK);
        Result := False;
      end;
    finally
      DownloadPage.Hide;
    end;
  end;

  // KAN-406: after the runtime, the database server when this pc has none yet
  if Result and (CurPageID = wpReady) then
    Result := InstallDatabaseServerIfNeeded();
end;

function NeedRestart(): Boolean;
begin
  Result := RuntimeNeedsRestart or DatabaseNeedsRestart;
end;
