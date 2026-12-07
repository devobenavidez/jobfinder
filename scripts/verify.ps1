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
  Excluye tests de integración (Category=Integration, necesitan Docker) para iterar rápido.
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
function Invoke-Step([string]$Step, [scriptblock]$Command, [int[]]$OkCodes = @(0)) {
    Write-Host "`n==> $Step" -ForegroundColor Cyan
    # Out-Host: la salida del comando no debe mezclarse con el valor de retorno ($true/$false).
    & $Command | Out-Host
    $code = $LASTEXITCODE
    if ($OkCodes -notcontains $code) { Add-Result $Step 'FALLA' "exit $code"; return $false }
    Add-Result $Step 'OK'; return $true
}
function Test-DockerRunning {
    if (-not (Test-Tool 'docker')) { return $false }
    docker info *> $null
    return $LASTEXITCODE -eq 0
}

# ---------- Backend ----------
if ($Scope -in 'all', 'backend') {
    $sln = Join-Path $root 'JobFinder.slnx'
    if (-not (Test-Path $sln)) {
        Add-Result 'backend' 'OMITIDO' 'no existe JobFinder.slnx'
    }
    elseif (-not (Test-Tool 'dotnet')) {
        Add-Result 'backend' 'NO VERIFICADO' 'dotnet no está instalado'
    }
    else {
        $restored = Invoke-Step 'dotnet restore (locked, NuGetAudit)' { dotnet restore $sln --locked-mode -v quiet }
        # El build también exporta openapi/jobfinder-api.json, que el frontend compara después.
        if ($restored -and (Invoke-Step 'dotnet build' { dotnet build $sln --no-restore --nologo -v quiet })) {
            $testArgs = @('--solution', $sln, '--no-build', '--no-progress')
            $runIntegration = -not $Fast
            if ($runIntegration -and -not (Test-DockerRunning)) {
                Add-Result 'tests de integración' 'NO VERIFICADO' 'Docker no está corriendo (inícialo o usa -Fast)'
                $runIntegration = $false
            }
            elseif ($Fast) {
                Add-Result 'tests de integración' 'OMITIDO' '-Fast'
            }
            if (-not $runIntegration) { $testArgs += @('--filter-not-trait', 'Category=Integration') }

            # Exit 8 de Microsoft.Testing.Platform = algún ensamblado sin tests (por ejemplo, un proyecto de
            # tests recién creado). Se acepta pero se reporta: nunca como verde silencioso.
            Write-Host "`n==> dotnet test" -ForegroundColor Cyan
            dotnet test @testArgs
            switch ($LASTEXITCODE) {
                0 { Add-Result 'dotnet test' 'OK' }
                8 { Add-Result 'dotnet test' 'OK' 'algún proyecto de tests no tiene tests todavía (exit 8)' }
                default { Add-Result 'dotnet test' 'FALLA' "exit $LASTEXITCODE" }
            }
        }
    }
}

# ---------- Frontend ----------
if ($Scope -in 'all', 'frontend') {
    $web = Join-Path $root 'src/JobFinder.Web'
    if (-not (Test-Path (Join-Path $web 'package.json'))) {
        Add-Result 'frontend' 'OMITIDO' 'no existe src/JobFinder.Web'
    }
    elseif (-not (Test-Tool 'npm')) {
        Add-Result 'frontend' 'NO VERIFICADO' 'npm no está instalado'
    }
    else {
        Push-Location $web
        try {
            if (-not (Test-Path 'node_modules')) { Invoke-Step 'npm ci' { npm ci --no-audit } | Out-Null }
            Invoke-Step 'eslint' { npm run lint --silent } | Out-Null
            Invoke-Step 'prettier' { npm run format:check --silent } | Out-Null
            # 2 = no existe openapi/jobfinder-api.json (falta compilar la API): no es un pase.
            Write-Host "`n==> cliente OpenAPI al día" -ForegroundColor Cyan
            node scripts/api-check.mjs
            switch ($LASTEXITCODE) {
                0 { Add-Result 'cliente OpenAPI' 'OK' }
                2 { Add-Result 'cliente OpenAPI' 'NO VERIFICADO' 'falta openapi/jobfinder-api.json (compila la API)' }
                default { Add-Result 'cliente OpenAPI' 'FALLA' 'desactualizado: npm run generate' }
            }
            # Contraste AA de la paleta Selrole en claro y oscuro, y reemplazos del tema de Material.
            Invoke-Step 'paleta (contraste)' { node scripts/theme-check.mjs } | Out-Null
            Invoke-Step 'ng build' { npx ng build } | Out-Null
            Invoke-Step 'ng test' { npm test --silent } | Out-Null
        }
        finally { Pop-Location }
    }
}

# ---------- Secretos (barato, siempre) ----------
$patterns = 'Password=(?!\$|\{)[^;"\s]+', 'api[_-]?key\s*[:=]\s*"[A-Za-z0-9]{16,}"'
$tracked = Get-ChildItem -Path $root -Recurse -File -Include *.json, *.cs, *.ts, *.yml, *.yaml, *.md -ErrorAction SilentlyContinue |
    Where-Object { $_.FullName -notmatch '[\\/](node_modules|bin|obj|dist|\.angular|\.git|agent[\\/](inbox|outbox)|Fixtures)[\\/]' }
$hits = $tracked | Select-String -Pattern $patterns -AllMatches -ErrorAction SilentlyContinue
if ($hits) {
    Add-Result 'secretos' 'FALLA' (($hits | ForEach-Object { "$($_.Path | Resolve-Path -Relative):$($_.LineNumber)" }) -join ', ')
}
else { Add-Result 'secretos' 'OK' }

# ---------- Veredicto ----------
Write-Host ''
$results | Format-Table -AutoSize -Wrap | Out-String -Width 200 | Write-Host
$code = 0
if ($results.Estado -contains 'NO VERIFICADO') { $code = 2 }
if ($results.Estado -contains 'FALLA') { $code = 1 }
$label = @{ 0 = 'OK'; 1 = 'VIOLACIÓN'; 2 = 'NO PUDE VERIFICAR' }[$code]
Write-Host "verify: $label (exit $code)" -ForegroundColor ($(if ($code -eq 0) { 'Green' } else { 'Red' }))
exit $code
