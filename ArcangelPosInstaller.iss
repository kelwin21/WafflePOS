; Arcangel POS - Instalador Completo
; Incluye: MySQL opcional, configuracion de BD, inicio automatico
; Requiere: Inno Setup 6.0+

[Setup]
AppName=Arcangel POS
AppVersion=1.0.0
AppPublisher=Arcangel Shop
; ID fijo: permite actualizar sobre instalaciones previas (no instala en paralelo)
AppId={{8E3F0C41-9C2E-4A3B-B7D1-5F6A2D9C0E18}
DefaultDirName=C:\SistemaPOS
DefaultGroupName=Arcangel POS
OutputDir=.
OutputBaseFilename=ArcangelPosSetup
Compression=lzma2/max
SolidCompression=yes
PrivilegesRequired=admin
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
DisableProgramGroupPage=yes
DisableReadyPage=no
ShowLanguageDialog=no
UninstallDisplayIcon={app}\ArcangelPos.exe

[Languages]
Name: "spanish"; MessagesFile: "compiler:Languages\Spanish.isl"

[Tasks]
Name: "installmysql"; Description: "Instalar MySQL 8.0 (descarga ~500MB, requiere internet)"; GroupDescription: "Base de Datos:"; Flags: unchecked
Name: "autostart"; Description: "Iniciar Arcangel POS automaticamente al encender Windows"; GroupDescription: "Inicio Automatico:"; Flags: unchecked
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
; Aplicacion principal (se excluye app_settings.json para no sobrescribir configuracion existente)
Source: "bin\Release\net8.0-windows\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs; Excludes: "app_settings.json"
; app_settings.json se crea SOLO si no existe (preserva configuracion del usuario en actualizaciones)
Source: "bin\Release\net8.0-windows\app_settings.json"; DestDir: "{app}"; Flags: onlyifdoesntexist
; Scripts de base de datos
Source: "Data\setup_db.sql"; DestDir: "{app}\Data"; Flags: ignoreversion
Source: "Data\migrate_db.sql"; DestDir: "{app}\Data"; Flags: ignoreversion
Source: "Data\migrate_db.ps1"; DestDir: "{app}\Data"; Flags: ignoreversion
Source: "Data\setup_db.ps1"; DestDir: "{app}\Data"; Flags: ignoreversion
; Plantilla de configuracion de referencia
Source: "Data\app_settings.default.json"; DestDir: "{app}\Data"; Flags: ignoreversion
; Script de instalacion de MySQL
Source: "Data\install_mysql.ps1"; DestDir: "{app}\Data"; Flags: ignoreversion
; Scripts de inicio automatico
Source: "Data\start_app.bat"; DestDir: "{app}\Data"; Flags: ignoreversion
Source: "Data\start_app.ps1"; DestDir: "{app}\Data"; Flags: ignoreversion
; Manual
Source: "MANUAL_MYSQL.md"; DestDir: "{app}\Data"; Flags: ignoreversion
; Logo
Source: "logo.jpg"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\Arcangel POS"; Filename: "{app}\ArcangelPos.exe"; WorkingDir: "{app}"
Name: "{commondesktop}\Arcangel POS"; Filename: "{app}\ArcangelPos.exe"; WorkingDir: "{app}"; Tasks: desktopicon

[Run]
; PASO 1: Agregar al inicio de Windows si se selecciono
Filename: "cmd.exe"; \
    Parameters: "/c copy ""{app}\Data\start_app.bat"" ""{userstartup}\ArcangelPOS.bat"" /Y"; \
    WorkingDir: "{app}"; \
    StatusMsg: "Configurando inicio automatico..."; \
    Flags: runhidden; \
    Tasks: autostart

; PASO 2: Iniciar la aplicacion
Filename: "{app}\ArcangelPos.exe"; \
    Description: "Iniciar Arcangel POS ahora"; \
    Flags: nowait postinstall skipifsilent unchecked

[UninstallDelete]
Type: filesandordirs; Name: "{app}\Data"
Type: files; Name: "{userstartup}\ArcangelPOS.bat"
Type: dirifempty; Name: "{app}"

[Code]
var
  DbConfigPage: TInputQueryWizardPage;
  StoreDataPage: TInputQueryWizardPage;

procedure InitializeWizard;
begin
  // Pagina para capturar los datos de conexion a MySQL durante la instalacion
  DbConfigPage := CreateInputQueryPage(
    wpWelcome,
    'Configuración de Base de Datos',
    'Ingrese los datos de conexión a MySQL',
    'Estos datos se guardarán en app_settings.json y se usarán para configurar la base de datos.' +
    Chr(13) + Chr(10) + Chr(13) + Chr(10) +
    'Si marca la opción de instalar MySQL durante la instalación, se usará el puerto, la contraseña y el nombre de la base de datos indicados aquí.');

  DbConfigPage.Add('IP del servidor MySQL:', False);
  DbConfigPage.Add('Puerto:', False);
  DbConfigPage.Add('Usuario:', False);
  DbConfigPage.Add('Contraseña:', True);
  DbConfigPage.Add('Nombre de la base de datos:', False);

  // Valores por defecto (deben coincidir con el MySQL auto-instalado)
  DbConfigPage.Values[0] := '127.0.0.1';
  DbConfigPage.Values[1] := '3306';
  DbConfigPage.Values[2] := 'root';
  DbConfigPage.Values[3] := '';
  DbConfigPage.Values[4] := 'arcangelv2';

  // Pagina para capturar los datos de la tienda
  StoreDataPage := CreateInputQueryPage(
    DbConfigPage.ID,
    'Datos de la Tienda',
    'Ingrese los datos de su tienda',
    'Estos datos identifican su negocio. Se guardarán en la configuración y en la base de datos.');

  StoreDataPage.Add('Nombre de la tienda / negocio:', False);
  StoreDataPage.Add('NIT / RUC:', False);
  StoreDataPage.Add('Dirección:', False);
  StoreDataPage.Add('Teléfonos:', False);

  StoreDataPage.Values[0] := 'ARCANGEL SHOP';
  StoreDataPage.Values[1] := '';
  StoreDataPage.Values[2] := '';
  StoreDataPage.Values[3] := '';
end;

// Escribe los datos de BD y de la tienda en app_settings.json SOLO si es una instalacion nueva
// (si el archivo ya existia, se conserva la configuracion del usuario).
procedure UpdateSettingsFile;
var
  FilePath: string;
  Lines: TArrayOfString;
  i: Integer;
begin
  FilePath := ExpandConstant('{app}\app_settings.json');
  if not FileExists(FilePath) then Exit;
  if not LoadStringsFromFile(FilePath, Lines) then Exit;

  for i := 0 to GetArrayLength(Lines) - 1 do
  begin
    StringChange(Lines[i], '"DbIp": "127.0.0.1"', '"DbIp": "' + DbConfigPage.Values[0] + '"');
    StringChange(Lines[i], '"DbPort": 3306', '"DbPort": ' + DbConfigPage.Values[1]);
    StringChange(Lines[i], '"DbUser": "root"', '"DbUser": "' + DbConfigPage.Values[2] + '"');
    StringChange(Lines[i], '"DbPassword": ""', '"DbPassword": "' + DbConfigPage.Values[3] + '"');
    StringChange(Lines[i], '"DbName": "arcangelv2"', '"DbName": "' + DbConfigPage.Values[4] + '"');
    StringChange(Lines[i], '"BusinessName": ""', '"BusinessName": "' + StoreDataPage.Values[0] + '"');
  end;

  SaveStringsToFile(FilePath, Lines, False);
end;

// Instala/Configura MySQL y crea el esquema usando los datos ingresados.
// En actualizaciones (config ya existente) NO se toca app_settings.json,
// solo se asegura que MySQL este corriendo.
procedure ConfigureDatabase;
var
  ResultCode: Integer;
  Params: string;
  IsNewInstall: Boolean;
begin
  IsNewInstall := not FileExists(ExpandConstant('{app}\app_settings.json'));

  // 1. Escribir configuracion SOLO en instalacion nueva
  if IsNewInstall then
    UpdateSettingsFile;

  // 2. Instalar MySQL solo si el usuario selecciono la tarea
  if WizardIsTaskSelected('installmysql') then
  begin
    Params := '-ExecutionPolicy Bypass -File "' + ExpandConstant('{app}\Data\install_mysql.ps1') +
              '" -Port ' + DbConfigPage.Values[1] +
              ' -RootPassword "' + DbConfigPage.Values[3] + '"';
    Exec('powershell.exe', Params, ExpandConstant('{app}'), SW_HIDE, ewWaitUntilTerminated, ResultCode);
  end
  else if not IsNewInstall then
  begin
    // En actualizaciones sin tarea de MySQL: solo verificar/iniciar el servicio existente
    Params := '-ExecutionPolicy Bypass -Command "if (Get-Service MySQL_Arcangel -ErrorAction SilentlyContinue) { if ((Get-Service MySQL_Arcangel).Status -ne ''Running'') { net start MySQL_Arcangel } }"';
    Exec('powershell.exe', Params, ExpandConstant('{app}'), SW_HIDE, ewWaitUntilTerminated, ResultCode);
  end;

  // 3. Crear/actualizar la base de datos (migrate_db.sql es seguro e idempotente)
  Params := '-ExecutionPolicy Bypass -File "' + ExpandConstant('{app}\Data\setup_db.ps1') +
            '" -Server ' + DbConfigPage.Values[0] +
            ' -Port ' + DbConfigPage.Values[1] +
            ' -User ' + DbConfigPage.Values[2] +
            ' -Password "' + DbConfigPage.Values[3] +
            '" -DatabaseName "' + DbConfigPage.Values[4] +
            '" -SqlFile "Data\migrate_db.sql"';
  Exec('powershell.exe', Params, ExpandConstant('{app}'), SW_HIDE, ewWaitUntilTerminated, ResultCode);
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep = ssPostInstall then
  begin
    // Configurar la BD y app_settings.json (solo se toca en instalacion nueva)
    ConfigureDatabase;

    // Verificar que el archivo de configuracion exista
    if not FileExists(ExpandConstant('{app}\app_settings.json')) then
    begin
      MsgBox('IMPORTANTE: Revise el archivo app_settings.json en la carpeta de instalacion para personalizar la configuracion.', mbInformation, MB_OK);
    end;
  end;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  ResultCode: Integer;
begin
  if CurUninstallStep = usPostUninstall then
  begin
    // Preguntar si desea desinstalar MySQL
    if MsgBox('Desea desinstalar tambien el servicio MySQL_Arcangel?', mbConfirmation, MB_YESNO) = IDYES then
    begin
      Exec('cmd.exe', '/c net stop MySQL_Arcangel && sc delete MySQL_Arcangel', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
    end;
  end;
end;
