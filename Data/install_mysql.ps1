# install_mysql.ps1 - Instalación silenciosa de MySQL para Arcangel POS
# Requiere: Windows 10/11 x64, permisos de Administrador
param(
    [string]$MySqlVersion = "8.0.40",
    [string]$InstallDir = "C:\MySQL",
    [int]$Port = 3306,
    [string]$RootPassword = "",
    [string]$ServiceName = "MySQL_Arcangel"
)

$ErrorActionPreference = "Stop"
$MySqlZip = "mysql-$MySqlVersion-winx64.zip"
$MySqlUrl = "https://dev.mysql.com/get/Downloads/MySQL-8.0/$MySqlZip"
$MySqlDir = "$InstallDir\mysql-$MySqlVersion-winx64"
$MySqlBin = "$MySqlDir\bin"
$MySqlExe = "$MySqlBin\mysqld.exe"
$MySqlClient = "$MySqlBin\mysql.exe"

# Verificar si ya está instalado
if (Get-Service "$ServiceName" -ErrorAction SilentlyContinue) {
    $svc = Get-Service "$ServiceName"
    if ($svc.Status -eq "Running") { Write-Host "MySQL ya está instalado y corriendo." -ForegroundColor Green; exit 0 }
    Write-Host "MySQL ya está instalado como servicio. Iniciando..." -ForegroundColor Yellow
    net start $ServiceName 2>&1 | Out-Null
    exit 0
}

Write-Host "========================================" -ForegroundColor Cyan
Write-Host "  Instalador de MySQL para Arcangel POS" -ForegroundColor Cyan
Write-Host "========================================" -ForegroundColor Cyan
Write-Host ""
Write-Host "Puerto: $Port"
Write-Host "Contraseña root: $RootPassword"
Write-Host "Directorio: $InstallDir"
Write-Host "Nombre servicio: $ServiceName"
Write-Host ""

# 1. Crear directorio de instalación
if (-not (Test-Path $InstallDir)) {
    New-Item -ItemType Directory -Path $InstallDir -Force | Out-Null
}

# 2. Descargar MySQL si no existe
if (-not (Test-Path "$InstallDir\$MySqlZip")) {
    Write-Host "[1/5] Descargando MySQL $MySqlVersion ..." -ForegroundColor Yellow
    try {
        Invoke-WebRequest -Uri $MySqlUrl -OutFile "$InstallDir\$MySqlZip" -UseBasicParsing
    } catch {
        Write-Host "Error al descargar. Usando mirror alternativo..." -ForegroundColor Yellow
        $MySqlUrl = "https://cdn.mysql.com/Downloads/MySQL-8.0/$MySqlZip"
        Invoke-WebRequest -Uri $MySqlUrl -OutFile "$InstallDir\$MySqlZip" -UseBasicParsing
    }
} else {
    Write-Host "[1/5] ZIP ya descargado." -ForegroundColor Green
}

# 3. Extraer archivos
if (-not (Test-Path $MySqlDir)) {
    Write-Host "[2/5] Extrayendo archivos..." -ForegroundColor Yellow
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [System.IO.Compression.ZipFile]::ExtractToDirectory("$InstallDir\$MySqlZip", $InstallDir)
} else {
    Write-Host "[2/5] Archivos ya extraídos." -ForegroundColor Green
}

# 4. Crear my.ini
Write-Host "[3/5] Creando archivo de configuración (my.ini)..." -ForegroundColor Yellow
$myIni = @"
[client]
port=$Port
default-character-set=utf8mb4

[mysql]
default-character-set=utf8mb4

[mysqld]
port=$Port
basedir="$($MySqlDir.Replace('\','/'))"
datadir="$($MySqlDir.Replace('\','/'))/data"
character-set-server=utf8mb4
default-storage-engine=INNODB
max_allowed_packet=64M
bind-address=127.0.0.1
skip-name-resolve
"@
$myIni | Out-File -FilePath "$MySqlDir\my.ini" -Encoding ASCII

# 5. Inicializar directorio de datos
if (-not (Test-Path "$MySqlDir\data")) {
    Write-Host "[4/5] Inicializando base de datos..." -ForegroundColor Yellow
    $proc = Start-Process -FilePath $MySqlExe -ArgumentList "--initialize-insecure --console --defaults-file=$MySqlDir\my.ini" -Wait -PassThru -NoNewWindow
    if ($proc.ExitCode -ne 0 -and $proc.ExitCode -ne 1) {
        Write-Host "Error al inicializar (código $($proc.ExitCode)). Si ya existe data, continuamos..." -ForegroundColor Yellow
    }
} else {
    Write-Host "[4/5] Datos ya inicializados." -ForegroundColor Green
}

# 6. Instalar y arrancar servicio
Write-Host "[5/5] Instalando servicio de Windows..." -ForegroundColor Yellow
$serviceCheck = Get-Service "$ServiceName" -ErrorAction SilentlyContinue
if (-not $serviceCheck) {
    $proc = Start-Process -FilePath $MySqlExe -ArgumentList "--install $ServiceName --defaults-file=$MySqlDir\my.ini" -Wait -PassThru -NoNewWindow
}

# Configurar inicio automático
sc config $ServiceName start=auto 2>&1 | Out-Null

# Iniciar servicio
Write-Host "Iniciando servicio MySQL..." -ForegroundColor Yellow
net start $ServiceName 2>&1 | Out-Null

# Esperar a que MySQL esté listo
Write-Host "Esperando que MySQL esté listo..." -ForegroundColor Yellow
$maxWait = 30
$waited = 0
while ($waited -lt $maxWait) {
    try {
        $testConn = New-Object System.Net.Sockets.TcpClient("127.0.0.1", $Port)
        $testConn.Close()
        break
    } catch {
        Start-Sleep -Seconds 1
        $waited++
    }
}

if ($waited -ge $maxWait) {
    Write-Host "ERROR: MySQL no respondió después de $maxWait segundos." -ForegroundColor Red
    exit 1
}

# 7. Configurar contraseña de root
Write-Host "Configurando contraseña de root..." -ForegroundColor Yellow
try {
    $proc = Start-Process -FilePath "$MySqlBin\mysqladmin" -ArgumentList "-u root -P $Port password $RootPassword" -Wait -PassThru -NoNewWindow
} catch {
    Write-Host "Contraseña ya configurada o no se pudo cambiar." -ForegroundColor Yellow
}

Write-Host ""
Write-Host "========================================" -ForegroundColor Green
Write-Host "  MySQL instalado correctamente!" -ForegroundColor Green
Write-Host "  Puerto: $Port" -ForegroundColor Green
Write-Host "  Usuario: root" -ForegroundColor Green
Write-Host "  Contraseña: $RootPassword" -ForegroundColor Green
Write-Host "  Servicio: $ServiceName (inicio automático)" -ForegroundColor Green
Write-Host "========================================" -ForegroundColor Green
