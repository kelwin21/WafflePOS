# start_app.ps1 - Inicio automático de Waffles POS
# Espera a que MySQL esté listo y luego inicia la aplicación

param(
    [int]$Port = 3306,
    [int]$TimeoutSeconds = 60,
    [string]$AppPath = ""
)

if (-not $AppPath) {
    $scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
    $possiblePaths = @(
        Join-Path $scriptDir "WafflesPos.exe"
        Join-Path (Join-Path $scriptDir "..") "WafflesPos.exe"
        "C:\SistemaPOS\WafflesPos.exe"
    )
    foreach ($p in $possiblePaths) {
        if (Test-Path $p) { $AppPath = $p; break }
    }
}

Write-Host "[Waffles POS] Esperando MySQL en puerto $Port ..." -ForegroundColor Yellow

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
    Write-Host "[Waffles POS] Tiempo de espera agotado. Intentando iniciar de todas formas..." -ForegroundColor Yellow
}

if (Test-Path $AppPath) {
    Start-Process -FilePath $AppPath
    Write-Host "[Waffles POS] Aplicacion iniciada: $AppPath" -ForegroundColor Green
} else {
    Write-Host "[Waffles POS] ERROR: No se encontro WafflesPos.exe" -ForegroundColor Red
    Write-Host "[Waffles POS] Buscado en: $AppPath" -ForegroundColor Red
}
