# start_app.ps1 - Inicio automático de Arcangel POS
# Espera a que MySQL esté listo y luego inicia la aplicación

param(
    [int]$Port = 3306,
    [int]$TimeoutSeconds = 60,
    [string]$AppPath = ""
)

if (-not $AppPath) {
    $scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
    $possiblePaths = @(
        Join-Path $scriptDir "ArcangelPos.exe"
        Join-Path (Join-Path $scriptDir "..") "ArcangelPos.exe"
        "C:\SistemaPOS\ArcangelPos.exe"
    )
    foreach ($p in $possiblePaths) {
        if (Test-Path $p) { $AppPath = $p; break }
    }
}

Write-Host "[Arcangel POS] Esperando MySQL en puerto $Port ..." -ForegroundColor Yellow

$elapsed = 0
$ready = $false
while ($elapsed -lt $TimeoutSeconds) {
    try {
        $client = New-Object System.Net.Sockets.TcpClient("127.0.0.1", $Port)
        $client.Close()
        $ready = $true
        break
    } catch {
        Start-Sleep -Seconds 2
        $elapsed += 2
    }
}

if (-not $ready) {
    Write-Host "[Arcangel POS] Tiempo de espera agotado. Intentando iniciar de todas formas..." -ForegroundColor Yellow
}

if (Test-Path $AppPath) {
    Start-Process -FilePath $AppPath
    Write-Host "[Arcangel POS] Aplicacion iniciada: $AppPath" -ForegroundColor Green
} else {
    Write-Host "[Arcangel POS] ERROR: No se encontro ArcangelPos.exe" -ForegroundColor Red
    Write-Host "[Arcangel POS] Buscado en: $AppPath" -ForegroundColor Red
}
