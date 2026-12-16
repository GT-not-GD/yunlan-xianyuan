# Place the three function-pack config files into the GAME ROOT ModAssets
# folder, where MOD_nOeGHb (martial growth) and MOD_V8F5sl (shen tong)
# actually read them when g.mod.GetModPathRoot(<original mod id>) fails
# inside the merged pack (path degrades to <game>\ModAssets\...).
#
# Pure ASCII on purpose: Windows PowerShell 5.1 reads .ps1 files without a
# BOM as ANSI. Verifies source hashes, backs up any existing different
# target files, copies, then re-verifies. Re-run to check status.
#
# Usage (PowerShell, from the extracted zip folder):
#   .\install.ps1
#   .\install.ps1 -GameDir "D:\SomeOther\TaleofImmortal"
# If script execution is blocked, run:
#   powershell -NoProfile -ExecutionPolicy Bypass -File .\install.ps1

param(
    [string]$GameDir = "C:\All\Games\Tale-of-Immortal_v1.2.113.259\TaleofImmortal"
)

$ErrorActionPreference = "Stop"

$Files = @(
    @{ Name = "MartialGrowthExp.json"; Hash = "BBABB9483ED7DB03DFA94717727F99ED5270E4F3067A4B7519A3B6091F3FC538" },
    @{ Name = "BasisGrowthExp.json";   Hash = "F1253A4804CB403EE7FB08C7089F9A72C88DCD23E52D1A8DE3F40B95081564DE" },
    @{ Name = "ModConfig.json";        Hash = "01C468DF46A46CCA8F1CA42BC1F104A9E3982FFD942636B9214ED3F6AD60AE87" }
)

$srcOk = $true
foreach ($f in $Files) {
    $src = Join-Path $PSScriptRoot $f.Name
    if (-not (Test-Path $src)) { Write-Host "[FAIL] source missing: $src" -ForegroundColor Red; $srcOk = $false; continue }
    $h = (Get-FileHash $src -Algorithm SHA256).Hash
    if ($h -ne $f.Hash) {
        Write-Host "[FAIL] source hash mismatch: $($f.Name)" -ForegroundColor Red
        Write-Host "       expected $($f.Hash)"; Write-Host "       got      $h"
        $srcOk = $false
    } else {
        Write-Host "[OK] source verified: $($f.Name)" -ForegroundColor Green
    }
}
if (-not $srcOk) { Write-Host "Re-download ModAssets-fix.zip and extract it." -ForegroundColor Red; exit 1 }

$dest = Join-Path $GameDir "ModAssets"
if (-not (Test-Path (Join-Path $GameDir "ModExportData"))) {
    Write-Host "[FAIL] game folder not found: $GameDir" -ForegroundColor Red
    Write-Host "       Use -GameDir to point at your TaleofImmortal folder."
    exit 1
}
if (-not (Test-Path $dest)) {
    New-Item -ItemType Directory -Path $dest | Out-Null
    Write-Host "[i] created: $dest" -ForegroundColor Yellow
}

$changed = 0
foreach ($f in $Files) {
    $src = Join-Path $PSScriptRoot $f.Name
    $tgt = Join-Path $dest $f.Name
    if (Test-Path $tgt) {
        $cur = (Get-FileHash $tgt -Algorithm SHA256).Hash
        if ($cur -eq $f.Hash) {
            Write-Host "[OK] already in place: $tgt" -ForegroundColor Green
            continue
        }
        $backup = "$tgt.before-fix.bak"
        if (-not (Test-Path $backup)) { Copy-Item $tgt $backup; Write-Host "[i] backup: $backup" -ForegroundColor Yellow }
    }
    Copy-Item $src $tgt -Force
    $now = (Get-FileHash $tgt -Algorithm SHA256).Hash
    if ($now -ne $f.Hash) { Write-Host "[FAIL] post-copy hash mismatch: $($f.Name) -> $now" -ForegroundColor Red; exit 1 }
    Write-Host "[DONE] installed: $tgt" -ForegroundColor Green
    $changed = $changed + 1
}
if ($changed -eq 0) { Write-Host "[OK] nothing to do - all three files already in place." -ForegroundColor Green }
else { Write-Host "[DONE] $changed file(s) installed into $dest" -ForegroundColor Green }
Write-Host "Fully restart Tale of Immortal, then check the log:"
Write-Host "  gone: DirectoryNotFoundException ModAssets\MartialGrowthExp.json / ModConfig.json"
Write-Host "  gone: NullReference in MartialGrowthDataMgr/ModShenTongDataMgr SaveData and ShenTong UI"
