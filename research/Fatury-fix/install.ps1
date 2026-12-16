# Install the Fatury fixes into the game:
#   1) replace Fatury.dll with the 4-byte dictionary-fix build
#   2) overwrite the 12 broken asset.yml files (declared file name did not
#      exist next to them, which made portrait/effect loading throw)
#
# Pure ASCII on purpose (Windows PowerShell 5.1 reads BOM-less .ps1 as ANSI).
# Everything is located by ASCII directory/file names, never hardcoded
# non-ASCII paths.
#
# Usage (from the extracted Fatury-fix folder):
#   .\install.ps1
#   .\install.ps1 -GameDir "D:\SomeOther\TaleofImmortal"
# If script execution is blocked:
#   powershell -NoProfile -ExecutionPolicy Bypass -File .\install.ps1

param(
    [string]$GameDir   = "C:\All\Games\Tale-of-Immortal_v1.2.113.259\TaleofImmortal",
    [string]$SourceDir = $PSScriptRoot
)

$DllOrigHash   = "35947F542EDB3A5D194F9CFDEC75EE74D863634233CFAEA2F6B42153142DCA85"
$DllFixedHash  = "9A6556BFD1C2D4746C2F3E5D973C9E7BA49B0B2B832448DE05470CAA3AB6E9E0"

$ErrorActionPreference = "Stop"

# ---------- part 1: Fatury.dll ----------
$srcDll = Join-Path $SourceDir "Fatury.dll"
if (-not (Test-Path $srcDll)) { Write-Host "[FAIL] Fatury.dll not found next to install.ps1" -ForegroundColor Red; exit 1 }
$srcHash = (Get-FileHash $srcDll -Algorithm SHA256).Hash
if ($srcHash -ne $DllFixedHash) {
    Write-Host "[FAIL] source Fatury.dll is not the fixed build." -ForegroundColor Red
    Write-Host "       expected $DllFixedHash"
    Write-Host "       got      $srcHash"
    exit 1
}
Write-Host "[OK] source Fatury.dll verified" -ForegroundColor Green

$modRoot = Join-Path $GameDir "ModExportData"
if (-not (Test-Path $modRoot)) { Write-Host "[FAIL] ModExportData not found under $GameDir" -ForegroundColor Red; exit 1 }

$dllTargets = @(Get-ChildItem $modRoot -Recurse -File -Filter "Fatury.dll" -ErrorAction SilentlyContinue)
if ($dllTargets.Count -eq 0) { Write-Host "[FAIL] installed Fatury.dll not found under $modRoot" -ForegroundColor Red; exit 1 }
if ($dllTargets.Count -gt 1) {
    Write-Host "[i] multiple Fatury.dll found, using the first:" -ForegroundColor Yellow
    $dllTargets | ForEach-Object { Write-Host "      $($_.FullName)" }
}
$tgt = $dllTargets[0].FullName
$cur = (Get-FileHash $tgt -Algorithm SHA256).Hash
if ($cur -eq $DllFixedHash) {
    Write-Host "[OK] game Fatury.dll already patched" -ForegroundColor Green
} else {
    if ($cur -ne $DllOrigHash) { Write-Host "[i] current Fatury.dll = UNKNOWN build (will still back up)" -ForegroundColor Yellow }
    Write-Host "    current: $cur"
    $bak = "$tgt.before-fix.bak"
    if (-not (Test-Path $bak)) { Copy-Item $tgt $bak; Write-Host "[i] backup: $bak" -ForegroundColor Yellow }
    Copy-Item $srcDll $tgt -Force
    $now = (Get-FileHash $tgt -Algorithm SHA256).Hash
    if ($now -ne $DllFixedHash) { Write-Host "[FAIL] post-copy hash mismatch: $now" -ForegroundColor Red; exit 1 }
    Write-Host "[DONE] Fatury.dll patched: $now" -ForegroundColor Green
}

# ---------- part 2: yml fixes ----------
# Locate every broken yml by a distinctive path suffix, anywhere under
# ModExportData (the game can have SEVERAL ModAssets\Fatury roots owned by
# different mods; the previous single-root pick grabbed the wrong one).
$markerMap = @(
    @("yml-fix\Fatury\Game\Portrait\Woman\Body\101\_child\sprite\asset.yml",      "*\Game\Portrait\Woman\Body\101\_child\sprite\asset.yml"),
    @("yml-fix\Fatury\Game\Portrait\Woman\Body\161\_child\sprite\asset.yml",      "*\Game\Portrait\Woman\Body\161\_child\sprite\asset.yml"),
    @("yml-fix\Fatury\Effect\Battle\Unit\ql_chiyu\asset.yml",        "*\Effect\Battle\Unit\ql_chiyu\asset.yml"),
    @("yml-fix\Fatury\Effect\Battle\Unit\ql_duhunzhe\asset.yml",     "*\Effect\Battle\Unit\ql_duhunzhe\asset.yml"),
    @("yml-fix\Fatury\Effect\Battle\Unit\ql_feiming\asset.yml",      "*\Effect\Battle\Unit\ql_feiming\asset.yml"),
    @("yml-fix\Fatury\Effect\Battle\Unit\ql_huofazhe\asset.yml",     "*\Effect\Battle\Unit\ql_huofazhe\asset.yml"),
    @("yml-fix\Fatury\Effect\Battle\Unit\ql_mandaoshou\asset.yml",   "*\Effect\Battle\Unit\ql_mandaoshou\asset.yml"),
    @("yml-fix\Fatury\Effect\Battle\Unit\ql_ruizhua\asset.yml",      "*\Effect\Battle\Unit\ql_ruizhua\asset.yml"),
    @("yml-fix\Fatury\Effect\Battle\Unit\ql_youling\asset.yml",      "*\Effect\Battle\Unit\ql_youling\asset.yml"),
    @("yml-fix\Fatury\Effect\Battle\Unit\ql_zhangushou\asset.yml",   "*\Effect\Battle\Unit\ql_zhangushou\asset.yml"),
    @("yml-fix\Fatury\Effect\Battle\Unit\ql_zhiqishou\asset.yml",    "*\Effect\Battle\Unit\ql_zhiqishou\asset.yml"),
    @("yml-fix\Fatury\UI\IntoGameDrama\asset.yml",                     "*\UI\IntoGameDrama\asset.yml")
)

$allYml = @(Get-ChildItem $modRoot -Recurse -File -Filter "asset.yml" -ErrorAction SilentlyContinue)
Write-Host "[i] scanned $($allYml.Count) asset.yml under ModExportData"

$fixed = 0; $skipped = 0; $missing = 0
foreach ($pair in $markerMap) {
    $srcFile = Join-Path $SourceDir $pair[0]
    if (-not (Test-Path $srcFile)) { Write-Host "[FAIL] source yml missing: $($pair[0])" -ForegroundColor Red; exit 1 }
    # file name our fixed yml points at (must exist next to the target)
    $srcText = Get-Content $srcFile -Raw
    $srcM = [regex]::Match($srcText, "(?m)^\s*file:\s*(\S+)\s*$")
    if (-not $srcM.Success) { Write-Host "[FAIL] no file: line in $($pair[0])" -ForegroundColor Red; exit 1 }
    $ourName = $srcM.Groups[1].Value
    $hits = @($allYml | Where-Object { $_.FullName -like $pair[1] })
    if ($hits.Count -eq 0) { Write-Host "[i] not installed, skipped: $($pair[1])" -ForegroundColor Yellow; $missing++; continue }
    foreach ($h in $hits) {
        # safety: only touch a directory that really contains the file we point at
        $sib = Join-Path $h.DirectoryName $ourName
        if (-not (Test-Path $sib)) { Write-Host "[i] $($ourName) not beside $($h.FullName), left alone" -ForegroundColor Yellow; $skipped++; continue }
        $destHash = (Get-FileHash $h.FullName -Algorithm SHA256).Hash
        $srcHash2 = (Get-FileHash $srcFile -Algorithm SHA256).Hash
        if ($destHash -eq $srcHash2) { $skipped++; continue }
        $bak = "$($h.FullName).before-fix.bak"
        if (-not (Test-Path $bak)) { Copy-Item $h.FullName $bak }
        Copy-Item $srcFile $h.FullName -Force
        $fixed++
        Write-Host "[i] fixed: $($h.FullName)"
    }
}
Write-Host "[DONE] yml fixed: $fixed, already ok: $skipped, target missing: $missing" -ForegroundColor Green
Write-Host "Fully restart Tale of Immortal (close it, start it again), then test."
