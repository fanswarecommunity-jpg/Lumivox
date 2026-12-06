param(
    [string]$ServerUrl = "http://localhost:5080"
)

$ErrorActionPreference = "Stop"
Write-Host "Starting Lumivox.Server on $ServerUrl ..." -ForegroundColor Cyan

$serverProc = Start-Process -FilePath "dotnet" `
    -ArgumentList "run --project Lumivox.Server/Lumivox.Server.csproj --urls $ServerUrl" `
    -PassThru -NoNewWindow

try {
    Start-Sleep -Seconds 3
    Write-Host "Launching Lumivox WPF Desktop Client..." -ForegroundColor Green
    dotnet run --project Lumivox/Lumivox.csproj
}
finally {
    if ($serverProc -and !$serverProc.HasExited) {
        Write-Host "Stopping Lumivox.Server..." -ForegroundColor Yellow
        Stop-Process -Id $serverProc.Id -Force
    }
}
