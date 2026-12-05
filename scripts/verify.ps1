#Requires -Version 7
<#
.SYNOPSIS
  Gate único de verificación de JobFinder (ver docs/architecture.md §8).
.DESCRIPTION
  Exit codes: 0 OK · 1 violación · 2 no pude verificar.
  Lo que todavía no existe se reporta como OMITIDO con motivo; nunca como verde.
.PARAMETER Scope
  all | backend | frontend
.PARAMETER Fast
  Excluye tests de integración (Category=Integration) para iterar rápido.
#>
param(
    [ValidateSet('all', 'backend', 'frontend')] [string] $Scope = 'all',
    [switch] $Fast
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root

$results = [System.Collections.Generic.List[object]]::new()
function Add-Result([string]$Step, [string]$Status, [string]$Note = '') {
    $results.Add([pscustomobject]@{ Paso = $Step; Estado = $Status; Nota = $Note })
}
function Test-Tool([string]$Name) { [bool](Get-Command $Name -ErrorAction SilentlyContinue) }
function Invoke-Step([string]$Step, [scriptblock]$Command) {
    Write-Host "`n==> $Step" -ForegroundColor Cyan
    & $Command
    if ($LASTEXITCODE -ne 0) { Add-Result $Step 'FALLA' "exit $LASTEXITCODE"; return $false }
    Add-Result $Step 'OK'; return $true
}

# ---------- Backend ----------
if ($Scope -in 'all', 'backend') {
    $sln = Get-ChildItem -Path $root -Filter '*.sln*' -File | Select-Object -First 1
    if (-not $sln) {
        Add-Result 'backend' 'OMITIDO' 'no existe la solución todavía (JF-001)'
    }
    elseif (-not (Test-Tool 'dotnet')) {
        Add-Result 'backend' 'NO VERIFICADO' 'dotnet no está instalado'
    }
    else {
        if (Invoke-Step 'dotnet build' { dotnet build $sln.FullName --nologo -v quiet }) {
            $filter = if ($Fast) { @('--filter', 'Category!=Integration') } else { @() }
            if (-not $Fast) {
                $dockerOk = (Test-Tool 'docker') -and ((docker info 2>$null) -ne $null)
                if (-not $dockerOk) {
                    Add-Result 'docker (Testcontainers)' 'NO VERIFICADO' 'Docker no está corriendo; usa -Fast o inícialo'
                    $filter = @('--filter', 'Category!=Integration')
                }
            }
            Invoke-Step "dotnet test $($filter -join ' ')" { dotnet test $sln.FullName --no-build --nologo -v quiet @filter } | Out-Null
            if ($Fast) { Add-Result 'tests de integración' 'OMITIDO' '-Fast' }
        }
    }
}

# ---------- Frontend ----------
if ($Scope -in 'all', 'frontend') {
    $web = Join-Path $root 'src/JobFinder.Web'
    if (-not (Test-Path (Join-Path $web 'package.json'))) {
        Add-Result 'frontend' 'OMITIDO' 'no existe src/JobFinder.Web todavía'
    }
    elseif (-not (Test-Tool 'npm')) {
        Add-Result 'frontend' 'NO VERIFICADO' 'npm no está instalado'
    }
    else {
        Push-Location $web
        try {
            if (-not (Test-Path 'node_modules')) { Invoke-Step 'npm ci' { npm ci --no-audit --no-fund } | Out-Null }
            $pkg = Get-Content 'package.json' -Raw | ConvertFrom-Json
            if ($pkg.scripts.PSObject.Properties.Name -contains 'api:check') {
                Invoke-Step 'cliente OpenAPI actualizado' { npm run api:check --silent } | Out-Null
            }
            else { Add-Result 'cliente OpenAPI' 'OMITIDO' 'sin script api:check todavía' }
            Invoke-Step 'ng build' { npx ng build --configuration development } | Out-Null
            Invoke-Step 'ng test' { npx ng test --watch=false } | Out-Null
        }
        finally { Pop-Location }
    }
}

# ---------- Secretos (barato, siempre) ----------
$patterns = 'Password=(?!\$|\{)[^;"\s]+', 'api[_-]?key\s*[:=]\s*"[A-Za-z0-9]{16,}"'
$tracked = Get-ChildItem -Path $root -Recurse -File -Include *.json, *.cs, *.ts, *.yml, *.yaml, *.md -ErrorAction SilentlyContinue |
    Where-Object { $_.FullName -notmatch '[\\/](node_modules|bin|obj|\.git|agent[\\/](inbox|outbox)|Fixtures)[\\/]' }
$hits = $tracked | Select-String -Pattern $patterns -AllMatches -ErrorAction SilentlyContinue
if ($hits) {
    Add-Result 'secretos' 'FALLA' (($hits | ForEach-Object { "$($_.Path | Resolve-Path -Relative):$($_.LineNumber)" }) -join ', ')
}
else { Add-Result 'secretos' 'OK' }

# ---------- Veredicto ----------
Write-Host ''
$results | Format-Table -AutoSize | Out-String | Write-Host
$code = 0
if ($results.Estado -contains 'NO VERIFICADO') { $code = 2 }
if ($results.Estado -contains 'FALLA') { $code = 1 }
$label = @{ 0 = 'OK'; 1 = 'VIOLACIÓN'; 2 = 'NO PUDE VERIFICAR' }[$code]
Write-Host "verify: $label (exit $code)" -ForegroundColor ($(if ($code -eq 0) { 'Green' } else { 'Red' }))
exit $code
