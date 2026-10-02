@echo off
title Arcangel POS - Builder
echo ============================================
echo  Construyendo Arcangel POS Installer
echo ============================================
echo.

:: 1. Restaurar paquetes NuGet
echo [1/4] Restaurando paquetes...
dotnet restore
if %errorlevel% neq 0 (
    echo ERROR: Fallo la restauracion de paquetes.
    pause
    exit /b 1
)

:: 2. Publicar en Release (self-contained)
echo [2/4] Publicando aplicacion (Release x64)...
dotnet publish -c Release -r win-x64 --self-contained true -o bin\Release\net8.0-windows
if %errorlevel% neq 0 (
    echo ERROR: Fallo la publicacion.
    pause
    exit /b 1
)

:: 3. Copiar MySqlConnector.dll para setup_db.ps1
echo [3/4] Preparando scripts...
if exist "bin\Release\net8.0-windows\MySqlConnector.dll" (
    copy /Y "bin\Release\net8.0-windows\MySqlConnector.dll" "Data\" >nul
)

:: 3b. Garantizar claves de configuracion de BD en app_settings.json
set "CFG=bin\Release\net8.0-windows\app_settings.json"
if exist "%CFG%" (
    findstr /C:"\"DbPort\"" "%CFG%" >nul 2>&1 || (
        echo [*] app_settings.json sin claves de BD. Reemplazando por plantilla base...
        copy /Y "Data\app_settings.default.json" "%CFG%" >nul
    )
) else (
    echo [*] Creando app_settings.json desde plantilla base...
    copy /Y "Data\app_settings.default.json" "%CFG%" >nul
)

:: 4. Compilar installer con Inno Setup
echo [4/4] Compilando instalador...
set "ISCC="
if exist "C:\Program Files (x86)\Inno Setup 6\ISCC.exe" (
    set "ISCC=C:\Program Files (x86)\Inno Setup 6\ISCC.exe"
) else if exist "C:\Program Files\Inno Setup 6\ISCC.exe" (
    set "ISCC=C:\Program Files\Inno Setup 6\ISCC.exe"
) else if exist "C:\Program Files (x86)\Inno Setup 5\ISCC.exe" (
    set "ISCC=C:\Program Files (x86)\Inno Setup 5\ISCC.exe"
)

if "%ISCC%"=="" (
    echo.
    echo ============================================
    echo  IMPORTANTE: No se encontro Inno Setup.
    echo  Descarguelo e instalelo desde:
    echo  https://jrsoftware.org/isdl.php
    echo.
    echo  Luego ejecute manualmente:
    echo  ISCC.exe ArcangelPosInstaller.iss
    echo ============================================
) else (
    "%ISCC%" ArcangelPosInstaller.iss
    if %errorlevel% equ 0 (
        echo.
        echo ============================================
        echo  INSTALADOR CREADO EXITOSAMENTE!
        echo  Archivo: ArcangelPosSetup.exe
        echo ============================================
    ) else (
        echo ERROR: Fallo al compilar instalador.
    )
)

echo.
pause
