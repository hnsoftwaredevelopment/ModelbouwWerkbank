; KAN-406: de database voor een nieuwe gebruiker.
; - Draait er op deze pc nog geen databaseserver op poort {#MariaDbPort}: MariaDB {#MariaDbVersion} downloaden, de SHA-256
;   controleren en stil installeren als Windows-service. De installer kiest het wachtwoord zelf; niemand hoeft het te
;   onthouden, want de app bewaart het versleuteld voor deze pc.
; - Draait er al een server: een pagina vraagt het wachtwoord van root.
; - Daarna richt Modelbouwer zelf de database in (--provision): aanmaken als hij ontbreekt, in de taal van de installer.
; - Al ingericht (instellingen in ProgramData) of een ontwikkel-pc met MODELBOUWER_DB_PASSWORD: niets van dit alles.
; Bij verwijderen van Modelbouwer blijven MariaDB en de database staan.
[Code]
var
  DatabaseSetupNeeded: Boolean;
  DatabaseServerRunning: Boolean;
  DatabasePasswordPage: TInputQueryWizardPage;
  DatabaseSecret: String;
  MariaDbDownloadPage: TDownloadWizardPage;

function DatabaseServerIsRunning(): Boolean;
var
  ResultCode: Integer;
begin
  // A short TCP probe; exit code 0 means something answers on the port
  Result := Exec(ExpandConstant('{sys}\WindowsPowerShell\v1.0\powershell.exe'),
    '-NoProfile -NonInteractive -Command "$c = New-Object Net.Sockets.TcpClient; ' +
    'try { if ($c.ConnectAsync(''127.0.0.1'', {#MariaDbPort}).Wait(1500) -and $c.Connected) { exit 0 } else { exit 1 } } ' +
    'catch { exit 1 } finally { $c.Dispose() }"',
    '', SW_HIDE, ewWaitUntilTerminated, ResultCode) and (ResultCode = 0);
end;

{ 32 hexadecimal characters from the cryptographic random generator of Windows (Random of Pascal Script is not
  meant for secrets). Hex needs no quoting on the msiexec command line. Empty when it fails. }
function NewDatabaseSecret(): String;
var
  SecretFile: String;
  ResultCode: Integer;
  Value: AnsiString;
begin
  Result := '';
  SecretFile := ExpandConstant('{tmp}\modelbouwer-secret.txt');
  if Exec(ExpandConstant('{sys}\WindowsPowerShell\v1.0\powershell.exe'),
    '-NoProfile -NonInteractive -Command "$b = New-Object byte[] 16; ' +
    '[Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($b); ' +
    '[IO.File]::WriteAllText(''' + SecretFile + ''', (($b | ForEach-Object { $_.ToString(''x2'') }) -join ''''))"',
    '', SW_HIDE, ewWaitUntilTerminated, ResultCode) and (ResultCode = 0) and LoadStringFromFile(SecretFile, Value) then
    Result := Trim(String(Value));
  DeleteFile(SecretFile);
  if Length(Result) <> 32 then
    Result := '';
end;

function AppLanguageCode(): String;
begin
  if ActiveLanguage = 'english' then
    Result := 'EN'
  else if ActiveLanguage = 'german' then
    Result := 'DE'
  else
    Result := 'NL';
end;

<event('InitializeWizard')>
procedure DatabaseInitializeWizard;
begin
  DatabaseSetupNeeded :=
    (not FileExists(ExpandConstant('{commonappdata}\Modelbouwer\database.dat'))) and
    (GetEnv('MODELBOUWER_DB_PASSWORD') = '');
  DatabaseServerRunning := DatabaseSetupNeeded and DatabaseServerIsRunning();

  DatabasePasswordPage := CreateInputQueryPage(wpSelectProgramGroup,
    CustomMessage('DbPageCaption'), CustomMessage('DbPageDescription'), CustomMessage('DbPageText'));
  DatabasePasswordPage.Add(CustomMessage('DbPasswordLabel'), True);

  MariaDbDownloadPage := CreateDownloadPage(CustomMessage('DbDownloadCaption'),
    FmtMessage(CustomMessage('DbDownloadDescription'), ['{#MariaDbVersion}']), nil);
  MariaDbDownloadPage.ShowBaseNameInsteadOfUrl := True;
end;

<event('ShouldSkipPage')>
function DatabaseShouldSkipPage(PageID: Integer): Boolean;
begin
  Result := (PageID = DatabasePasswordPage.ID) and not (DatabaseSetupNeeded and DatabaseServerRunning);
end;

<event('NextButtonClick')>
function DatabaseNextButtonClick(CurPageID: Integer): Boolean;
begin
  Result := True;
  if (CurPageID = DatabasePasswordPage.ID) and (DatabasePasswordPage.Values[0] = '') then
  begin
    MsgBox(CustomMessage('DbPasswordRequired'), mbError, MB_OK);
    Result := False;
  end;
end;

{ Called by the prerequisites after the .NET runtime, on the Ready page: installs MariaDB when no server runs yet. }
function InstallDatabaseServerIfNeeded(): Boolean;
var
  ResultCode: Integer;
begin
  Result := True;
  if not DatabaseSetupNeeded then
    Exit;

  if DatabaseServerRunning then
  begin
    DatabaseSecret := DatabasePasswordPage.Values[0];
    Exit;
  end;

  DatabaseSecret := NewDatabaseSecret();
  if DatabaseSecret = '' then
  begin
    SuppressibleMsgBox(CustomMessage('DbSecretFailed'), mbError, MB_OK, IDOK);
    Result := False;
    Exit;
  end;

  MariaDbDownloadPage.Clear;
  MariaDbDownloadPage.Add('{#MariaDbUrl}', '{#MariaDbFileName}', '{#MariaDbSha256}');
  MariaDbDownloadPage.Show;
  try
    try
      MariaDbDownloadPage.Download;
    except
      SuppressibleMsgBox(FmtMessage(CustomMessage('DbDownloadFailed'), [AddPeriod(GetExceptionMessage)]), mbError, MB_OK, IDOK);
      Result := False;
      Exit;
    end;

    MariaDbDownloadPage.SetText(CustomMessage('DbInstalling'), '');
    if not Exec(ExpandConstant('{sys}\msiexec.exe'),
      '/i "' + ExpandConstant('{tmp}\{#MariaDbFileName}') + '" /qn /norestart SERVICENAME={#MariaDbServiceName} ' +
      'PORT={#MariaDbPort} PASSWORD=' + DatabaseSecret + ' UTF8=1 REMOVE=HeidiSQL',
      '', SW_HIDE, ewWaitUntilTerminated, ResultCode) then
    begin
      SuppressibleMsgBox(CustomMessage('DbInstallStartFailed'), mbError, MB_OK, IDOK);
      Result := False;
    end
    else if (ResultCode <> 0) and (ResultCode <> 3010) then
    begin
      SuppressibleMsgBox(FmtMessage(CustomMessage('DbInstallFailed'), [IntToStr(ResultCode)]), mbError, MB_OK, IDOK);
      Result := False;
    end;
  finally
    MariaDbDownloadPage.Hide;
  end;
end;

{ After the files are installed: Modelbouwer sets up the database itself. A failure is not fatal: the app then asks at
  its first start, in the setup window. }
procedure ProvisionDatabase();
var
  RequestFile: String;
  Lines: TArrayOfString;
  ResultCode: Integer;
  Message: String;
begin
  RequestFile := ExpandConstant('{tmp}\modelbouwer-provision.txt');
  SetArrayLength(Lines, 5);
  Lines[0] := 'server=localhost';
  Lines[1] := 'port={#MariaDbPort}';
  Lines[2] := 'user=root';
  Lines[3] := 'password=' + DatabaseSecret;
  Lines[4] := 'language=' + AppLanguageCode();
  SaveStringsToUTF8FileWithoutBOM(RequestFile, Lines, False);
  Lines[3] := '';
  DatabaseSecret := '';

  WizardForm.StatusLabel.Caption := CustomMessage('DbProvisioning');
  if not Exec(ExpandConstant('{app}\{#MainExecutable}'), '--provision "' + RequestFile + '"',
    ExpandConstant('{app}'), SW_HIDE, ewWaitUntilTerminated, ResultCode) then
    ResultCode := -1;
  DeleteFile(RequestFile);

  if ResultCode = 0 then
    Exit;

  case ResultCode of
    2: Message := CustomMessage('DbProvisionAccessDenied');
    3: Message := CustomMessage('DbProvisionUnreachable');
    5: Message := CustomMessage('DbProvisionIncomplete');
  else
    Message := FmtMessage(CustomMessage('DbProvisionFailed'), [IntToStr(ResultCode)]);
  end;
  SuppressibleMsgBox(Message + #13#10#13#10 + CustomMessage('DbProvisionLater'), mbInformation, MB_OK, IDOK);
end;

<event('CurStepChanged')>
procedure DatabaseCurStepChanged(CurStep: TSetupStep);
begin
  if (CurStep = ssPostInstall) and DatabaseSetupNeeded then
    ProvisionDatabase();
end;
