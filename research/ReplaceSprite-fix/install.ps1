# Install the fixed ReplaceSprite dll (MOD_wD3QSa) into the game.
# Verifies hashes before touching anything, backs up the current file,
# then copies the fixed dll into place. Re-run to check status.
#
# Usage (PowerShell, from this folder):
#   .\install.ps1
#   .\install.ps1 -GameDir "D:\SomeOther\TaleofImmortal"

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

$Target = Join-Path $GameDir "ModExportData\【整合】立绘\ModCode\dll\MOD_wD3QSa.dll"
if (-not (Test-Path $Target)) {
    Write-Host "[FAIL] game file not found: $Target" -ForegroundColor Red
    Write-Host "       Use -GameDir to point at your TaleofImmortal folder."
    exit 1
}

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
