#Requires -Version 7
<#
.SYNOPSIS
  Respalda la base local de Selrole (perfiles, búsquedas y postulaciones) con pg_dump.
.DESCRIPTION
  El respaldo usa el formato custom de pg_dump (se restaura con scripts/restore.ps1) y queda FUERA del
  repo, porque contiene datos personales y un `git clean` no debe poder borrarlo.
  Conserva los últimos -Keep respaldos de la carpeta; los más viejos se borran.
  Exit codes: 0 OK · 1 falló · 2 no pude respaldar (Docker o Postgres apagados).
.PARAMETER Destination
  Carpeta de respaldos. Por defecto: Documentos\Selrole\respaldos.
.PARAMETER Keep
  Cuántos respaldos conservar (por defecto 30). 0 = no borrar ninguno.
.PARAMETER Label
  Texto opcional que se agrega al nombre del archivo (por ejemplo, "antes-de-migrar").
#>
param(
    [string] $Destination = (Join-Path ([Environment]::GetFolderPath('MyDocuments')) 'Selrole\respaldos'),
    [ValidateRange(0, 10000)] [int] $Keep = 30,
    [ValidatePattern('^[a-z0-9-]*$')] [string] $Label = ''
)

$ErrorActionPreference = 'Stop'
Set-Location (Split-Path -Parent $PSScriptRoot)

docker info *> $null
if ($LASTEXITCODE -ne 0) {
    Write-Host 'Docker no está corriendo: abre Docker Desktop y vuelve a intentar.' -ForegroundColor Yellow
    exit 2
}
docker compose exec -T postgres pg_isready -U jobfinder -d jobfinder *> $null
if ($LASTEXITCODE -ne 0) {
    Write-Host 'Postgres no está arriba: corre `docker compose up -d --wait` (o scripts/start.ps1).' -ForegroundColor Yellow
    exit 2
}

New-Item -ItemType Directory -Force $Destination | Out-Null
$stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$name = if ($Label) { "selrole-$stamp-$Label.dump" } else { "selrole-$stamp.dump" }
$file = Join-Path $Destination $name
$inContainer = "/tmp/$name"

# pg_dump escribe dentro del contenedor y luego se copia: redirigir la salida binaria por la tubería
# de PowerShell la corrompería.
docker compose exec -T postgres pg_dump -U jobfinder -d jobfinder --format=custom --file=$inContainer
if ($LASTEXITCODE -ne 0) { Write-Host 'pg_dump falló.' -ForegroundColor Red; exit 1 }
docker compose cp "postgres:$inContainer" $file *> $null
$copied = $LASTEXITCODE
docker compose exec -T postgres rm -f $inContainer *> $null
if ($copied -ne 0 -or -not (Test-Path $file) -or (Get-Item $file).Length -eq 0) {
    Write-Host 'No se pudo copiar el respaldo fuera del contenedor.' -ForegroundColor Red
    exit 1
}

if ($Keep -gt 0) {
    Get-ChildItem $Destination -Filter 'selrole-*.dump' |
        Sort-Object Name -Descending |
        Select-Object -Skip $Keep |
        Remove-Item -Force
}

$size = '{0:N0} KB' -f ((Get-Item $file).Length / 1KB)
Write-Host "Respaldo listo: $file ($size)" -ForegroundColor Green
exit 0
