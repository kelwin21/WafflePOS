# migrate_db.ps1 - Aplica migraciones seguras a una BD existente
# Crea tablas que falten y agrega columnas que falten, SIN borrar datos.
# Requiere: mysql.exe en el sistema (CLI de MySQL)
#
# Uso:
#   .\migrate_db.ps1                        # usa 127.0.0.1:3306 root sin password
#   .\migrate_db.ps1 -Server 127.0.0.1 -Port 3306 -User root -Password "mipass"
param(
    [string]$Server = "127.0.0.1",
    [int]$Port = 3306,
    [string]$User = "root",
    [string]$Password = ""
)

$ErrorActionPreference = "Stop"

# Localizar mysql.exe
$mysqlExe = $null
$paths = @(
    "$env:ProgramFiles\MySQL\MySQL Server 8.0\bin\mysql.exe",
    "${env:ProgramFiles(x86)}\MySQL\MySQL Server 8.0\bin\mysql.exe",
    "C:\MySQL\mysql-8.0.40-winx64\bin\mysql.exe",
    "C:\MySQL\mysql-8.0.39-winx64\bin\mysql.exe"
)
$which = Get-Command "mysql.exe" -ErrorAction SilentlyContinue
if ($which) { $paths = @($which.Source) + $paths }
foreach ($p in $paths) {
    if (Test-Path $p) { $mysqlExe = $p; break }
}

if (-not $mysqlExe) {
    Write-Host "ERROR: No se encontro mysql.exe. Instale MySQL o agreguelo al PATH." -ForegroundColor Red
    exit 1
}

# Ubicar el script SQL (junto a este script)
$sqlFile = Join-Path (Split-Path -Parent $MyInvocation.MyCommand.Path) "migrate_db.sql"
if (-not (Test-Path $sqlFile)) {
    Write-Host "ERROR: No se encontro migrate_db.sql junto a este script." -ForegroundColor Red
    exit 1
}

Write-Host "=== Arcangel POS - Migracion de Base de Datos ===" -ForegroundColor Cyan
Write-Host "Servidor: $Server`:$Port" -ForegroundColor Cyan
Write-Host "Archivo: $sqlFile" -ForegroundColor Cyan
Write-Host "Aplicando (crea tablas/columnas faltantes, NO borra datos)..." -ForegroundColor Yellow

$env:MYSQL_PWD = $Password
& $mysqlExe -h $Server -P $Port -u $User --force < $sqlFile 2>&1

if ($LASTEXITCODE -eq 0) {
    Write-Host "Migracion completada correctamente!" -ForegroundColor Green
} else {
    Write-Host "La migracion finalizo con advertencias (revise arriba). Los errores tipo 'already exists' son normales y seguros." -ForegroundColor Yellow
}
Remove-Item Env:MYSQL_PWD -ErrorAction SilentlyContinue