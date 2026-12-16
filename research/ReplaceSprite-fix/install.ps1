# Install the fixed ReplaceSprite dll (MOD_wD3QSa) into the game.
# Verifies hashes before touching anything, backs up the current file,
# then copies the fixed dll into place. Re-run to check status.
#
# Pure ASCII on purpose: Windows PowerShell 5.1 reads .ps1 files without a
# BOM as ANSI, which would corrupt any non-ASCII path literals.
# The game target is located by FILE NAME (MOD_wD3QSa.dll), so no
# non-ASCII folder names are needed anywhere.
#
# Usage (PowerShell, from the extracted zip folder):
#   .\install.ps1
#   .\install.ps1 -GameDir "D:\SomeOther\TaleofImmortal"
# If script execution is blocked, run:
#   powershell -NoProfile -ExecutionPolicy Bypass -File .\install.ps1

param(
    [string]$GameDir = "C:\All\Games\Tale-of-Immortal_v1.2.113.259\TaleofImmortal",
    [string]$Source  = (Join-Path $PSScriptRoot "MOD_wD3QSa.dll")
)

$FixedHash    = "63A28BEE84A2A6B6EE6C4F895FF26A756E4ADDBB194F7F76FC6ACE912E960005"
$V1BadHash    = "2669D612D0DA9F49C8F9D2E73C4D4BBB69EC24ABBC7DA06DE54E806A5E1A4A82"
$OriginalHash = "A932ED9475F7F9AA"   # prefix only: pack copy (seven variant)
$OriginalRoot = "A28751387E39F1F9"   # prefix only: root copy (resource-path variant)

$ErrorActionPreference = "Stop"

if (-not (Test-Path $Source)) {
    Write-Host "[FAIL] source dll not found: $Source" -ForegroundColor Red
    exit 1
}

$srcHash = (Get-FileHash $Source -Algorithm SHA256).Hash
if ($srcHash -ne $FixedHash) {
    Write-Host "[FAIL] source dll is NOT the fixed v2 build." -ForegroundColor Red
    Write-Host "       expected $FixedHash"
    Write-Host "       got      $srcHash"
    Write-Host "       The download was corrupted. Re-download MOD_wD3QSa.zip and extract it."
    exit 1
}
Write-Host "[OK] source dll verified: $srcHash" -ForegroundColor Green

$searchRoot = Join-Path $GameDir "ModExportData"
if (-not (Test-Path $searchRoot)) {
    Write-Host "[FAIL] game folder not found: $searchRoot" -ForegroundColor Red
    Write-Host "       Use -GameDir to point at your TaleofImmortal folder."
    exit 1
}

$targets = @(Get-ChildItem -Path $searchRoot -Recurse -File -Filter "MOD_wD3QSa.dll" -ErrorAction SilentlyContinue)
if ($targets.Count -eq 0) {
    Write-Host "[FAIL] MOD_wD3QSa.dll not found under: $searchRoot" -ForegroundColor Red
    Write-Host "       Use -GameDir to point at your TaleofImmortal folder."
    exit 1
}
if ($targets.Count -gt 1) {
    Write-Host "[i] multiple copies found, using the first:" -ForegroundColor Yellow
    $targets | ForEach-Object { Write-Host "      $($_.FullName)" }
}
$Target = $targets[0].FullName
Write-Host "[i] game file: $Target"

$curHash = (Get-FileHash $Target -Algorithm SHA256).Hash
if ($curHash -eq $FixedHash) {
    Write-Host "[OK] game already has the fixed v2 dll. Nothing to do." -ForegroundColor Green
    exit 0
}

if ($curHash -eq $V1BadHash) {
    Write-Host "[i] current game file = OLD v1 build (stack bug, causes InvalidProgramException)" -ForegroundColor Yellow
} elseif ($curHash.StartsWith($OriginalHash)) {
    Write-Host "[i] current game file = original unpatched dll" -ForegroundColor Yellow
} elseif ($curHash.StartsWith($OriginalRoot)) {
    Write-Host "[i] current game file = original unpatched dll (root variant)" -ForegroundColor Yellow
} else {
    Write-Host "[i] current game file = UNKNOWN build (likely a corrupted transfer)" -ForegroundColor Yellow
}
Write-Host "    current: $curHash"

$backup = "$Target.before-fix.bak"
if (-not (Test-Path $backup)) {
    Copy-Item $Target $backup
    Write-Host "[i] backup saved: $backup" -ForegroundColor Yellow
}

Copy-Item $Source $Target -Force
$nowHash = (Get-FileHash $Target -Algorithm SHA256).Hash
if ($nowHash -ne $FixedHash) {
    Write-Host "[FAIL] post-copy hash mismatch: $nowHash" -ForegroundColor Red
    exit 1
}

Write-Host "[DONE] fixed v2 dll installed: $nowHash" -ForegroundColor Green
Write-Host "Fully restart Tale of Immortal (close it, start it again), then test."
