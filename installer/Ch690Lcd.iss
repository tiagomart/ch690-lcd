; Built by build.ps1, which defines Version, ProgramDir, SensorsDir and PawnIoSetup.

#define ServiceName "Ch690LcdSensors"

[Setup]
AppId={{6C0B7C5E-3C0F-4B57-9E0B-6D1C2B7F0A69}
AppName=CH690 LCD
AppVersion={#Version}
AppVerName=CH690 LCD {#Version}
VersionInfoVersion={#Version}
; The service runs with all the rights of the computer, so its files must stay where only administrators can write.
DefaultDirName={autopf}\CH690 LCD
DisableDirPage=yes
UsePreviousAppDir=no
PrivilegesRequired=admin
ArchitecturesAllowed=x64os
ArchitecturesInstallIn64BitMode=x64os
MinVersion=10.0.19041
; Created by the program while it is open.
AppMutex=Ch690Lcd.Running
CloseApplications=no
DisableProgramGroupPage=yes
InfoBeforeFile=antes-de-instalar.txt
SetupIconFile=..\src\Ch690.App\icon.ico
UninstallDisplayIcon={app}\Ch690.App.exe
OutputBaseFilename=CH690-LCD-{#Version}
WizardStyle=modern
Compression=lzma2/max
SolidCompression=yes
; The startup entry belongs to the user of the program.
UsedUserAreasWarning=no

[Languages]
Name: "ptbr"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; Flags: unchecked

[Files]
Source: "{#ProgramDir}\*"; DestDir: "{app}"; Excludes: "*.pdb"; Flags: ignoreversion recursesubdirs
Source: "{#SensorsDir}\*"; DestDir: "{app}\sensores"; Flags: ignoreversion recursesubdirs
Source: "licencas\*"; DestDir: "{app}\licencas"; Flags: ignoreversion
Source: "..\LICENSE"; DestDir: "{app}\licencas"; DestName: "CH690-LCD.txt"; Flags: ignoreversion
Source: "{#PawnIoSetup}"; DestDir: "{tmp}"; DestName: "PawnIO_setup.exe"; Check: NeedsPawnIo

[Icons]
Name: "{autoprograms}\CH690 LCD"; Filename: "{app}\Ch690.App.exe"
Name: "{autodesktop}\CH690 LCD"; Filename: "{app}\Ch690.App.exe"; Tasks: desktopicon

[Registry]
; Written by the program when the user asks it to start with Windows.
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: none; ValueName: "CH690 LCD"; Flags: dontcreatekey uninsdeletevalue

[Run]
Filename: "{app}\Ch690.App.exe"; Description: "{cm:LaunchProgram,CH690 LCD}"; Flags: nowait postinstall skipifsilent runasoriginaluser

[UninstallRun]
Filename: "{sys}\net.exe"; Parameters: "stop {#ServiceName}"; Flags: runhidden; RunOnceId: "StopService"
Filename: "{sys}\sc.exe"; Parameters: "delete {#ServiceName}"; Flags: runhidden; RunOnceId: "DeleteService"

[Code]
const
  RestartRequired = 3010;

var
  PawnIoNeedsRestart: Boolean;

function NeedsPawnIo: Boolean;
var
  Text: String;
  Installed: Int64;
begin
  Result := not RegQueryStringValue(HKLM, 'SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\PawnIO', 'DisplayVersion', Text)
    or not StrToVersion(Text, Installed)
    or (ComparePackedVersion(Installed, PackVersionComponents(2, 2, 0, 0)) < 0);
end;

function ServiceExists: Boolean;
begin
  Result := RegKeyExists(HKLM, 'SYSTEM\CurrentControlSet\Services\{#ServiceName}');
end;

{ Returns -1 if it could not even be started. }
function RunHidden(FileName, Parameters: String): Integer;
begin
  if not Exec(FileName, Parameters, '', SW_HIDE, ewWaitUntilTerminated, Result) then
    Result := -1;
  Log(Format('%s %s: %d', [FileName, Parameters, Result]));
end;

procedure ConfigureService(Parameters: String);
var
  Code: Integer;
begin
  Code := RunHidden(ExpandConstant('{sys}\sc.exe'), Parameters);
  if Code <> 0 then
    RaiseException(Format('O serviço dos sensores não pôde ser instalado (erro %d).', [Code]));
end;

procedure InstallPawnIo;
var
  Code: Integer;
begin
  Code := RunHidden(ExpandConstant('{tmp}\PawnIO_setup.exe'), '-install -silent');
  PawnIoNeedsRestart := Code = RestartRequired;
  if (Code <> 0) and (Code <> RestartRequired) then
    SuppressibleMsgBox(Format('O PawnIO não pôde ser instalado (erro %d). O programa funciona, mas sem a temperatura, a frequência e o consumo da CPU.', [Code]), mbError, MB_OK, IDOK);
end;

procedure InstallService;
begin
  if not ServiceExists then
    ConfigureService('create {#ServiceName} start= auto binPath= "\"' + ExpandConstant('{app}\sensores\Ch690.SensorReader.exe') + '\"" DisplayName= "Sensores do CH690 LCD"');
  ConfigureService('description {#ServiceName} "Lê a temperatura, o uso, a frequência e o consumo da CPU e da placa de vídeo para o programa CH690 LCD."');
  ConfigureService('failure {#ServiceName} reset= 86400 actions= restart/5000/restart/5000/restart/60000');
  ConfigureService('start {#ServiceName}');
end;

{ The files of a running service cannot be replaced. }
function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  if ServiceExists then
    RunHidden(ExpandConstant('{sys}\net.exe'), 'stop {#ServiceName}');
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep = ssPostInstall then
  begin
    if NeedsPawnIo then
      InstallPawnIo;
    InstallService;
  end;
end;

function NeedRestart: Boolean;
begin
  Result := PawnIoNeedsRestart;
end;
