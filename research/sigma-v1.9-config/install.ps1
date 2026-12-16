# sigma v1.9 config merge: update the game-root ModAssets BasisGrowthExp.json
# to the version shipped with the sigma growth-mod v1.9 reference zip.
# The only content change of v1.9 vs the old reference is this file (65 of 70
# rows: exp 1000/3000/6000/10000/30000 -> 0). The MOD_nOeGHb.dll inside v1.9
# is byte-identical to the function pack's copy, so no dll is touched here.
#
# Pure ASCII on purpose: Windows PowerShell 5.1 reads .ps1 files without a
# BOM as ANSI. Verifies the source hash; replaces only when the current file
# is the known old version (backed up once); skips when already current or
# when an unknown/user-edited variant is found.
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

$FileName  = "BasisGrowthExp.json"
$NewHash   = "E7C17CFDADC023D9873AD712BB57A5CD32093FD888C0E5A22E69E868E94DF0AC"  # sigma v1.9
$OldHash   = "F1253A4804CB403EE7FB08C7089F9A72C88DCD23E52D1A8DE3F40B95081564DE"  # old reference / pack

# --- verify source -------------------------------------------------------
$src = Join-Path $PSScriptRoot $FileName
if (-not (Test-Path $src)) {
    Write-Host "[FAIL] source missing: $src" -ForegroundColor Red
    exit 1
}
$srcHash = (Get-FileHash $src -Algorithm SHA256).Hash
if ($srcHash -ne $NewHash) {
    Write-Host "[FAIL] source hash mismatch: $FileName" -ForegroundColor Red
    Write-Host "       expected $NewHash"
    Write-Host "       got      $srcHash"
    Write-Host "Re-download sigma-v1.9-config.zip and extract it."
    exit 1
}
Write-Host "[OK] source verified: $FileName (sigma v1.9)" -ForegroundColor Green

# --- locate game folder --------------------------------------------------
if (-not (Test-Path (Join-Path $GameDir "ModExportData"))) {
    Write-Host "[FAIL] game folder not found: $GameDir" -ForegroundColor Red
    Write-Host "       Use -GameDir to point at your TaleofImmortal folder."
    exit 1
}

$dest = Join-Path $GameDir "ModAssets"
if (-not (Test-Path $dest)) {
    New-Item -ItemType Directory -Path $dest | Out-Null
    Write-Host "[i] created: $dest" -ForegroundColor Yellow
}

# --- update the single target file --------------------------------------
$tgt = Join-Path $dest $FileName
if (Test-Path $tgt) {
    $cur = (Get-FileHash $tgt -Algorithm SHA256).Hash
    if ($cur -eq $NewHash) {
        Write-Host "[OK] already sigma v1.9: $tgt" -ForegroundColor Green
        Write-Host "Done - nothing to install."
        exit 0
    }
    if ($cur -ne $OldHash) {
        Write-Host "[WARN] unknown variant, left untouched: $tgt" -ForegroundColor Yellow
        Write-Host "       hash $cur"
        Write-Host "       expected old $OldHash"
        Write-Host "       or v1.9     $NewHash"
        Write-Host "Merge manually if this file is yours."
        exit 1
    }
    $backup = "$tgt.before-v1.9.bak"
    if (-not (Test-Path $backup)) {
        Copy-Item $tgt $backup
        Write-Host "[i] backup: $backup" -ForegroundColor Yellow
    }
}
Copy-Item $src $tgt -Force
$now = (Get-FileHash $tgt -Algorithm SHA256).Hash
if ($now -ne $NewHash) {
    Write-Host "[FAIL] post-copy hash mismatch -> $now" -ForegroundColor Red
    exit 1
}
Write-Host "[DONE] installed sigma v1.9 $FileName -> $tgt" -ForegroundColor Green
Write-Host "Fully restart Tale of Immortal. Basis (foundation) technique levels"
Write-Host "now cost 0 exp per row (v1.9 balance change)."
Write-Host "NOTE: do NOT re-run the old ModAssets-fix install.ps1 afterwards -"
Write-Host "it would copy the old BasisGrowthExp.json back (revert to pre-v1.9)."
Write-Host "Rollback: delete the json, rename $FileName.before-v1.9.bak back."
