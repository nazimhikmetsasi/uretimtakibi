#Requires -Version 7.0
<#
.SYNOPSIS
  Validates the Power BI PBIP project structure and JSON integrity (CI gate).
.EXAMPLE
  pwsh scripts/Validate-PowerBiProject.ps1
#>
[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'

$repoRoot = Resolve-Path (Join-Path $PSScriptRoot '..')
$project  = Join-Path $repoRoot 'reporting/power-bi'
$report   = Join-Path $project 'VardiyaOee.Report/definition'
$bimPath  = Join-Path $project 'VardiyaOee.SemanticModel/model.bim'

$script:total  = 0
$script:failed = 0

function Test-Check {
    param([string]$Name, [scriptblock]$Test)
    $script:total++
    try {
        $detail = & $Test
        if ($detail -is [array]) { $detail = $detail -join '; ' }
        if ($detail -is [string] -and $detail) {
            $script:failed++
            Write-Host "✗ $Name - $detail" -ForegroundColor Red
        } else {
            Write-Host "✓ $Name" -ForegroundColor Green
        }
    } catch {
        $script:failed++
        Write-Host "✗ $Name - $($_.Exception.Message)" -ForegroundColor Red
    }
}

function Get-Rel([string]$Path) { [IO.Path]::GetRelativePath($repoRoot, $Path) -replace '\\', '/' }

# Returns '' on success, or the failure reason (string) otherwise.
function Read-JsonFile([string]$Path) {
    if (-not (Test-Path -LiteralPath $Path -PathType Leaf)) { return "missing file: $(Get-Rel $Path)" }
    try { Get-Content -LiteralPath $Path -Raw -Encoding utf8 | ConvertFrom-Json -Depth 100 -AsHashtable | Out-Null; '' }
    catch { "invalid JSON in $(Get-Rel $Path): $($_.Exception.Message)" }
}

# 1. JSON integrity
Test-Check 'JSON integrity (*.json, *.pbip, *.pbir, *.pbism, *.bim)' {
    if (-not (Test-Path $project)) { throw "project folder not found: $(Get-Rel $project)" }
    $files = Get-ChildItem $project -Recurse -File -Include *.json, *.pbip, *.pbir, *.pbism, *.bim
    if (-not $files) { throw 'no JSON files found' }
    $files | ForEach-Object { Read-JsonFile $_.FullName } | Where-Object { $_ }
}

# 2. model.bim structure
$bim = $null
try { $bim = (Get-Content -LiteralPath $bimPath -Raw -Encoding utf8 | ConvertFrom-Json -Depth 100).model } catch {}

Test-Check 'model.bim: required tables (>= 3, incl. Vardiya, Durus, Lot Kalitesi)' {
    if (-not $bim) { throw 'model.bim not readable' }
    $names = @($bim.tables.name)
    $missing = 'Vardiya', "Duruş", 'Lot Kalitesi' | Where-Object { $_ -notin $names }
    if ($names.Count -lt 3) { "only $($names.Count) tables" }
    elseif ($missing) { "missing tables: $($missing -join ', ')" }
}
Test-Check 'model.bim: relationships (>= 2)' {
    if (-not $bim) { throw 'model.bim not readable' }
    $n = @($bim.relationships).Count
    if ($n -lt 2) { "found $n" }
}
Test-Check 'model.bim: measures (>= 20 total)' {
    if (-not $bim) { throw 'model.bim not readable' }
    $n = ($bim.tables | ForEach-Object { @($_.measures).Where({ $_ }).Count } | Measure-Object -Sum).Sum
    if ($n -lt 20) { "found $n" }
}
Test-Check 'model.bim: every table defines columns' {
    if (-not $bim) { throw 'model.bim not readable' }
    $bad = $bim.tables | Where-Object { -not @($_.columns).Where({ $_ }).Count } | ForEach-Object name
    if ($bad) { "tables without columns: $($bad -join ', ')" }
}

# 3. Page completeness
$pagesDir = Join-Path $report 'pages'
$pageNames = @()
try { $pageNames = @((Get-Content (Join-Path $pagesDir 'pages.json') -Raw -Encoding utf8 | ConvertFrom-Json).pageOrder) } catch {}
Test-Check 'pages.json: lists >= 1 page, each with page.json' {
    if (-not $pageNames) { throw 'pages.json missing, invalid, or pageOrder empty' }
    $pageNames | Where-Object { -not (Test-Path (Join-Path $pagesDir $_ 'page.json')) } |
        ForEach-Object { "page '$_' has no page.json" }
}

# 4. Visual completeness (desktop + mobile layout)
Test-Check 'visuals: each has visual.json and mobile.json' {
    $n = 0
    $errs = foreach ($p in $pageNames) {
        $vdir = Join-Path $pagesDir $p 'visuals'
        if (-not (Test-Path $vdir)) { "page '$p' has no visuals folder"; continue }
        foreach ($v in Get-ChildItem $vdir -Directory) {
            $n++
            foreach ($f in 'visual.json', 'mobile.json') {
                if (-not (Test-Path (Join-Path $v.FullName $f))) { "$p/$($v.Name) missing $f" }
            }
        }
    }
    if (-not $errs -and $n -eq 0) { 'no visuals found' } else { $errs }
}

# 5. Report metadata
Test-Check 'report.json exists and parses' { Read-JsonFile (Join-Path $report 'report.json') }

Write-Host ''
if ($script:failed -eq 0) {
    Write-Host "$($script:total)/$($script:total) checks passed" -ForegroundColor Green
    exit 0
}
Write-Host "$($script:failed) checks FAILED out of $($script:total)" -ForegroundColor Red
exit 1
