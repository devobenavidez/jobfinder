#Requires -Version 7
<#
.SYNOPSIS
  Restaura la base local de Selrole desde un respaldo de scripts/backup.ps1.
.DESCRIPTION
  REEMPLAZA todo lo que hay en la base por el contenido del respaldo. Antes de hacerlo respalda el
  estado actual (etiqueta "antes-de-restaurar"), así una restauración equivocada se puede deshacer.
  Pide escribir "restaurar" para confirmar. Detén la API antes (cierra su ventana).
  Exit codes: 0 OK · 1 falló · 2 no pude restaurar (Docker apagado, archivo inexistente, cancelado).
.PARAMETER File
  Ruta del .dump. Sin este parámetro, lista los respaldos disponibles y sale.
#>
param(
    [string] $File = ''
)

$ErrorActionPreference = 'Stop'
Set-Location (Split-Path -Parent $PSScriptRoot)
$folder = Join-Path ([Environment]::GetFolderPath('MyDocuments')) 'Selrole\respaldos'

if (-not $File) {
    Write-Host "Respaldos en ${folder}:"
    if (Test-Path $folder) {
        Get-ChildItem $folder -Filter 'selrole-*.dump' | Sort-Object Name -Descending |
            Format-Table Name, @{ n = 'KB'; e = { [int]($_.Length / 1KB) } }, LastWriteTime -AutoSize | Out-Host
    }
    Write-Host 'Uso: pwsh scripts/restore.ps1 -File <ruta del .dump>'
    exit 2
}
if (-not (Test-Path $File)) { Write-Host "No existe: $File" -ForegroundColor Yellow; exit 2 }
$File = (Resolve-Path $File).Path

if (Get-Process -Name 'JobFinder.Api' -ErrorAction SilentlyContinue) {
    Write-Host 'La API está corriendo: ciérrala antes de restaurar.' -ForegroundColor Yellow
    exit 2
}

Write-Host "Se REEMPLAZARÁ toda la base local (perfiles, búsquedas y postulaciones) por:" -ForegroundColor Yellow
Write-Host "  $File"
$answer = Read-Host 'Escribe "restaurar" para continuar'
if ($answer -ne 'restaurar') { Write-Host 'Cancelado; no se cambió nada.'; exit 2 }

& (Join-Path $PSScriptRoot 'backup.ps1') -Label 'antes-de-restaurar' -Keep 0
if ($LASTEXITCODE -ne 0) {
    Write-Host 'No se pudo respaldar el estado actual; no se restaura nada.' -ForegroundColor Red
    exit $LASTEXITCODE
}

$inContainer = '/tmp/restore.dump'
docker compose cp $File "postgres:$inContainer" *> $null
if ($LASTEXITCODE -ne 0) { Write-Host 'No se pudo copiar el respaldo al contenedor.' -ForegroundColor Red; exit 1 }
docker compose exec -T postgres pg_restore -U jobfinder -d jobfinder --clean --if-exists --no-owner --single-transaction $inContainer
$restored = $LASTEXITCODE
docker compose exec -T postgres rm -f $inContainer *> $null
if ($restored -ne 0) {
    Write-Host 'pg_restore falló; al ser una sola transacción, la base quedó como estaba.' -ForegroundColor Red
    exit 1
}

Write-Host 'Base restaurada. Arranca con scripts/start.ps1.' -ForegroundColor Green
exit 0
