@echo off
title Waffles POS - Inicio Automatico
setlocal enabledelayedexpansion

:: ============================================
:: Script de inicio automatico para Waffles POS
:: Espera a que MySQL esté listo y luego inicia la app
:: ============================================

set "MYSQL_PORT=3306"
set "APP_PATH=%~dp0WafflesPos.exe"
set "TIMEOUT_SECS=60"

:: Si el script está en Data\, subimos un nivel
if not exist "%APP_PATH%" set "APP_PATH=%~dp0..\WafflesPos.exe"
if not exist "%APP_PATH%" set "APP_PATH=C:\SistemaPOS\WafflesPos.exe"

echo [Waffles POS] Esperando MySQL en puerto %MYSQL_PORT% ...

:: Esperar a que MySQL esté disponible
set "elapsed=0"
:waitloop
>nul 2>&1 ping -n 2 127.0.0.1
netstat -an | findstr ":%MYSQL_PORT% " >nul 2>&1
if !errorlevel! equ 0 (
    echo [Waffles POS] MySQL detectado! Iniciando aplicacion...
    goto :launch
)

set /a elapsed=elapsed+2
if !elapsed! geq %TIMEOUT_SECS% (
    echo [Waffles POS] Tiempo de espera agotado (%TIMEOUT_SECS%s). Intentando iniciar de todas formas...
    goto :launch
)

goto :waitloop

:launch
if exist "%APP_PATH%" (
    start "" "%APP_PATH%"
    echo [Waffles POS] Aplicacion iniciada correctamente.
) else (
    echo [Waffles POS] ERROR: No se encontro WafflesPos.exe en:
    echo [Waffles POS]   %APP_PATH%
    echo [Waffles POS] Revise la instalacion.
    pause
)

endlocal
