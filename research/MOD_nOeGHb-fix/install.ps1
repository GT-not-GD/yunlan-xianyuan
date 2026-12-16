# Null-guard patch for MOD_nOeGHb.dll (martial growth transfer-exp dialog).
# The merged function-pack build crashes with NullReferenceException inside
# ModUITool.CreatePropSelectCountUI when the transfer-exp count dialog is
# opened. This script replaces every stock copy of MOD_nOeGHb.dll under the
# game folder with the patched build (originals are backed up once).
#
# Pure ASCII on purpose: Windows PowerShell 5.1 reads .ps1 files without a
# BOM as ANSI. Verifies the source hash, only replaces files that match the
# known stock hash, backs up, copies, then re-verifies.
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

$DllName    = "MOD_nOeGHb.dll"
$NewHash    = "8D997EB8C7E68467C55A4ABD46584D2521114317DC9F39D5D72C516340BD2ABE"  # patched
$StockHash  = "B4ED93990503218996AA35D7E7894BBD61B9C7D58DB6D6A6090D1DFF178D3FBB"  # stock v1.2.0

# --- verify source -------------------------------------------------------
$src = Join-Path $PSScriptRoot $DllName
if (-not (Test-Path $src)) {
    Write-Host "[FAIL] source missing: $src" -ForegroundColor Red
    exit 1
}
$srcHash = (Get-FileHash $src -Algorithm SHA256).Hash
if ($srcHash -ne $NewHash) {
    Write-Host "[FAIL] source hash mismatch: $DllName" -ForegroundColor Red
    Write-Host "       expected $NewHash"
    Write-Host "       got      $srcHash"
    Write-Host "Re-download MOD_nOeGHb-fix.zip and extract it."
    exit 1
}
Write-Host "[OK] source verified: $DllName" -ForegroundColor Green

# --- locate game folder --------------------------------------------------
if (-not (Test-Path (Join-Path $GameDir "ModExportData"))) {
    Write-Host "[FAIL] game folder not found: $GameDir" -ForegroundColor Red
    Write-Host "       Use -GameDir to point at your TaleofImmortal folder."
    exit 1
}

# --- find every copy under the game tree ---------------------------------
$found = Get-ChildItem -Path $GameDir -Recurse -File -Filter $DllName -ErrorAction SilentlyContinue
if (-not $found) {
    Write-Host "[FAIL] no $DllName found under $GameDir" -ForegroundColor Red
    Write-Host "       Is the function pack (integration folder) installed?"
    exit 1
}

$installed = 0
$skipped = 0
foreach ($tgt in $found) {
    if ($tgt.FullName.StartsWith($PSScriptRoot)) { continue }   # our own zip folder
    $cur = (Get-FileHash $tgt.FullName -Algorithm SHA256).Hash
    if ($cur -eq $NewHash) {
        Write-Host "[OK] already patched: $($tgt.FullName)" -ForegroundColor Green
        continue
    }
    if ($cur -ne $StockHash) {
        Write-Host "[WARN] unknown variant, left untouched: $($tgt.FullName)" -ForegroundColor Yellow
        Write-Host "       hash $cur"
        $skipped = $skipped + 1
        continue
    }
    $backup = "$($tgt.FullName).before-nre-fix.bak"
    if (-not (Test-Path $backup)) {
        Copy-Item $tgt.FullName $backup
        Write-Host "[i] backup: $backup" -ForegroundColor Yellow
    }
    Copy-Item $src $tgt.FullName -Force
    $now = (Get-FileHash $tgt.FullName -Algorithm SHA256).Hash
    if ($now -ne $NewHash) {
        Write-Host "[FAIL] post-copy hash mismatch -> $now" -ForegroundColor Red
        exit 1
    }
    Write-Host "[DONE] patched: $($tgt.FullName)" -ForegroundColor Green
    $installed = $installed + 1
}

if ($installed -eq 0 -and $skipped -eq 0) {
    Write-Host "[OK] nothing to do - copy already patched." -ForegroundColor Green
} else {
    Write-Host "[DONE] patched $installed file(s), skipped $skipped unknown variant(s)." -ForegroundColor Green
}
Write-Host "Fully restart Tale of Immortal, open martial growth -> Transfer Exp,"
Write-Host "change the count and confirm. Expected:"
Write-Host "  gone: NullReferenceException at ModUITool.CreatePropSelectCountUI"
Write-Host "  dialog opens, count changes, confirm submits without errors"
Write-Host "Rollback: delete the patched dll, rename <dll>.before-nre-fix.bak back."
