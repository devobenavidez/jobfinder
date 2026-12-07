#Requires -Version 7
<#
.SYNOPSIS
  Arranca Selrole para usarlo: Postgres, migraciones, API y web, y abre el navegador.
.DESCRIPTION
  1. Levanta Postgres (docker compose) y espera a que esté sano.
  2. Si hay migraciones pendientes, respalda la base (scripts/backup.ps1) y luego las aplica.
  3. Abre la API (http://localhost:5080) y la web (http://localhost:4200) en ventanas propias;
     para detener Selrole, cierra esas dos ventanas. Lo que ya esté corriendo no se arranca otra vez.
  4. Espera a que ambas respondan y abre el navegador.
  Exit codes: 0 OK · 1 falló un paso · 2 falta algo para arrancar (Docker apagado, herramienta ausente).
.PARAMETER NoBrowser
  No abre el navegador al final.
#>
param(
    [switch] $NoBrowser
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root
$apiUrl = 'http://localhost:5080'
$webUrl = 'http://localhost:4200'

function Step([string] $Text) { Write-Host "`n==> $Text" -ForegroundColor Cyan }
function Fail([string] $Text, [int] $Code = 1) { Write-Host $Text -ForegroundColor Red; exit $Code }
function Test-Up([string] $Url) {
    try { (Invoke-WebRequest $Url -TimeoutSec 2 -SkipHttpErrorCheck).StatusCode -lt 500 } catch { $false }
}
function Wait-Up([string] $Url, [string] $Name, [int] $Seconds = 180) {
    $deadline = (Get-Date).AddSeconds($Seconds)
    while ((Get-Date) -lt $deadline) {
        if (Test-Up $Url) { Write-Host "$Name lista: $Url" -ForegroundColor Green; return }
        Start-Sleep -Seconds 2
    }
    Fail "$Name no respondió en $Seconds s; revisa su ventana."
}

foreach ($tool in 'docker', 'dotnet', 'npm') {
    if (-not (Get-Command $tool -ErrorAction SilentlyContinue)) { Fail "Falta '$tool' en el PATH (ver README, Requisitos)." 2 }
}
docker info *> $null
if ($LASTEXITCODE -ne 0) { Fail 'Docker no está corriendo: abre Docker Desktop y vuelve a intentar.' 2 }

Step 'Postgres'
docker compose up -d --wait
if ($LASTEXITCODE -ne 0) { Fail 'No arrancó Postgres (docker compose up).' }

Step 'Migraciones'
dotnet tool restore | Out-Null
$migrations = dotnet ef migrations list --project src/JobFinder.Persistence 2>&1
if ($LASTEXITCODE -ne 0) { $migrations | Out-Host; Fail 'No se pudieron leer las migraciones (¿compila la solución?).' }
$pending = @($migrations | Where-Object { $_ -match '\(Pending\)' })
if ($pending.Count -eq 0) {
    Write-Host 'La base está al día.'
}
else {
    Write-Host "Pendientes: $($pending.Count). Respaldo antes de aplicarlas."
    & (Join-Path $PSScriptRoot 'backup.ps1') -Label 'antes-de-migrar' -Keep 0
    if ($LASTEXITCODE -ne 0) { Fail 'No se pudo respaldar; no se aplican las migraciones.' }
    dotnet ef database update --project src/JobFinder.Persistence
    if ($LASTEXITCODE -ne 0) { Fail 'Falló la migración; el respaldo previo está en Documentos\Selrole\respaldos.' }
}

Step 'API'
if (Test-Up "$apiUrl/health") {
    Write-Host "Ya estaba corriendo: $apiUrl"
}
else {
    Start-Process pwsh -WorkingDirectory $root -ArgumentList @(
        '-NoExit', '-Command',
        "`$Host.UI.RawUI.WindowTitle = 'Selrole API'; dotnet run --project src/JobFinder.Api --launch-profile http"
    )
}

Step 'Web'
$web = Join-Path $root 'src/JobFinder.Web'
if (Test-Up $webUrl) {
    Write-Host "Ya estaba corriendo: $webUrl"
}
else {
    if (-not (Test-Path (Join-Path $web 'node_modules'))) {
        Write-Host 'Instalando dependencias de la web (npm ci, solo la primera vez)…'
        Push-Location $web
        npm ci
        $code = $LASTEXITCODE
        Pop-Location
        if ($code -ne 0) { Fail 'Falló npm ci.' }
    }
    Start-Process pwsh -WorkingDirectory $web -ArgumentList @(
        '-NoExit', '-Command',
        "`$Host.UI.RawUI.WindowTitle = 'Selrole web'; npm start"
    )
}

Step 'Esperando'
Wait-Up "$apiUrl/health" 'API'
Wait-Up $webUrl 'Web'

if (-not $NoBrowser) { Start-Process $webUrl }
Write-Host "`nSelrole está corriendo en $webUrl. Para detenerlo, cierra las ventanas 'Selrole API' y 'Selrole web'." -ForegroundColor Green
exit 0
