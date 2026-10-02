# setup_db.ps1 - Inicializador de Base de Datos para Arcangel POS
param(
    [string]$Server = "127.0.0.1",
    [int]$Port = 3306,
    [string]$User = "root",
    [string]$Password = "",
    [string]$DatabaseName = "arcangelv2",
    [string]$SqlFile = "Data\migrate_db.sql"
)

$ErrorActionPreference = "Stop"

function Write-Color($text, $color) { Write-Host $text -ForegroundColor $color }

Write-Color "--- Arcangel POS - Configuracion de Base de Datos ---" Cyan
Write-Color "Servidor: $Server`:$Port" Cyan

# Esperar a que MySQL este listo
Write-Color "Esperando conexion a MySQL..." Yellow
$maxWait = 30
for ($i = 0; $i -lt $maxWait; $i++) {
    try {
        $client = New-Object System.Net.Sockets.TcpClient($Server, $Port)
        $client.Close()
        break
    } catch {
        Start-Sleep -Seconds 1
    }
}
if ($i -ge $maxWait) {
    Write-Color "ERROR: No se pudo conectar a MySQL en $Server`:$Port" Red
    Write-Color "Asegurese de que MySQL este instalado y corriendo." Red
    Write-Color "Puede instalar MySQL manualmente siguiendo el manual en Data\MANUAL_MYSQL.md" Yellow
    exit 1
}

# Buscar mysql.exe (cliente de linea de comandos de MySQL)
$mysqlExePaths = @(
    "$env:ProgramFiles\MySQL\MySQL Server 8.0\bin\mysql.exe",
    "${env:ProgramFiles(x86)}\MySQL\MySQL Server 8.0\bin\mysql.exe",
    "C:\MySQL\mysql-8.0.40-winx64\bin\mysql.exe",
    "C:\MySQL\mysql-8.0.39-winx64\bin\mysql.exe",
    "C:\MySQL\mysql-8.0.38-winx64\bin\mysql.exe",
    "C:\MySQL\mysql-8.0.37-winx64\bin\mysql.exe",
    "C:\MySQL\mysql-8.0.36-winx64\bin\mysql.exe"
)

# Buscar en PATH
$whichMysql = Get-Command "mysql.exe" -ErrorAction SilentlyContinue
if ($whichMysql) { $mysqlExePaths = @($whichMysql.Source) + $mysqlExePaths }

$mysqlExe = $null
foreach ($p in $mysqlExePaths) {
    if (Test-Path $p) { $mysqlExe = $p; break }
}

if (-not $mysqlExe) {
    Write-Color "No se encontro mysql.exe. Intentando con MySqlConnector.dll..." Yellow

    # migra_db.sql usa DELIMITER (procedimientos), solo funciona con mysql.exe CLI
    $requiresCli = (Get-Content $SqlFile -Raw -ErrorAction SilentlyContinue) -match 'DELIMITER'
    if ($requiresCli) {
        Write-Color "CRITICO: El archivo $SqlFile requiere mysql.exe (usa DELIMITER)." Red
        Write-Color "Ejecute el script manualmente con: mysql -u root -p < migrate_db.sql" Red
        exit 1
    }

    # Fallback: usar MySqlConnector.dll
    $currentDir = Split-Path -Parent $MyInvocation.MyCommand.Definition
    $dllPath = Join-Path $currentDir "MySqlConnector.dll"
    if (-not (Test-Path $dllPath)) { $dllPath = Join-Path (Get-Location) "MySqlConnector.dll" }

    if (-not (Test-Path $dllPath)) {
        Write-Color "CRITICO: No se encontro mysql.exe ni MySqlConnector.dll" Red
        Write-Color "Instale MySQL o copie MySqlConnector.dll en la carpeta." Red
        exit 1
    }

    Add-Type -Path $dllPath
    $connString = "Server=$Server;Port=$Port;Uid=$User;Pwd=$Password;SslMode=None;AllowUserVariables=True"
    $connection = New-Object MySqlConnector.MySqlConnection($connString)

    try {
        $connection.Open()
        $fullSqlPath = Join-Path (Get-Location) $SqlFile
        if (-not (Test-Path $fullSqlPath)) { $fullSqlPath = Join-Path $currentDir $SqlFile }

        Write-Color "Ejecutando $fullSqlPath ..." Yellow
        $sqlContent = Get-Content $fullSqlPath -Raw -Encoding UTF8
        $script = New-Object MySqlConnector.MySqlScript($connection, $sqlContent)
        $script.Execute()
        Write-Color "Base de datos configurada correctamente!" Green
    } finally {
        if ($connection.State -eq "Open") { $connection.Close() }
    }
} else {
    Write-Color "Usando mysql.exe: $mysqlExe" Green

    $fullSqlPath = Join-Path (Get-Location) $SqlFile
    if (-not (Test-Path $fullSqlPath)) {
        $fullSqlPath = Join-Path (Split-Path -Parent $MyInvocation.MyCommand.Definition) $SqlFile
    }

    $env:MYSQL_PWD = $Password
    # Sustituir el nombre de la base de datos elegido en el script SQL
    $sqlContent = Get-Content $fullSqlPath -Raw -Encoding UTF8
    $sqlContent = $sqlContent -replace 'arcangelv2', $DatabaseName
    $tempSql = Join-Path $env:TEMP "arcangel_setup_$PID.sql"
    Set-Content -Path $tempSql -Value $sqlContent -Encoding UTF8

    & $mysqlExe -h $Server -P $Port -u $User --database mysql < $tempSql 2>&1

    Remove-Item $tempSql -ErrorAction SilentlyContinue

    if ($LASTEXITCODE -eq 0) {
        Write-Color "Base de datos configurada correctamente!" Green
    } else {
        Write-Color "ERROR ejecutando el script SQL. Codigo: $LASTEXITCODE" Red
        exit 1
    }
}
