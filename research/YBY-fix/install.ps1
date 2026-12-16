# Install the round-19 fixed YBY dll (MOD_Y83Nsc.dll) into the game.
# Verifies hashes before touching anything, backs up the current file,
# then copies the fixed dll into place. Re-run to check status.
#
# Pure ASCII on purpose: Windows PowerShell 5.1 reads .ps1 files without a
# BOM as ANSI, which would corrupt any non-ASCII path literals.
# The game target is located by FILE NAME (MOD_Y83Nsc.dll), so no
# non-ASCII folder names are needed anywhere.
#
# Usage (PowerShell, from the extracted zip folder):
#   .\install.ps1
#   .\install.ps1 -GameDir "D:\SomeOther\TaleofImmortal"
# If script execution is blocked, run:
#   powershell -NoProfile -ExecutionPolicy Bypass -File .\install.ps1

param(
    [string]$GameDir = "C:\All\Games\Tale-of-Immortal_v1.2.113.259\TaleofImmortal",
    [string]$Source  = (Join-Path $PSScriptRoot "MOD_Y83Nsc.dll")
)

$FixedHash    = "A0B2704A62F1FD0DFAAD87D64278C640E8A03899196EE907BC955BFE18A64BC8"
$WrongBaseHash = "078F2AB9B6B33D5A5E67A3E2415E2D901DF0D86223F6A84EE55C23E034BA6306"
$SevenHash    = "BB50232DB78745EC5F8A5D3FBDC312FEDFAE0655C4B770DFEB41890AC15F81D4"
$R18bHash     = "BC8CAD4E9FBC2C0712CD37BC573F3ED1124CD28E58A67287D973E2629BB3C6CF"
$OriginalHash = "3E9B501360FE8C88E03EC999F229085EC21B7C6EDDE27D2477D1B809DE7FA9E5"

$ErrorActionPreference = "Stop"

if (-not (Test-Path $Source)) {
    Write-Host "[FAIL] source dll not found: $Source" -ForegroundColor Red
    exit 1
}

$srcHash = (Get-FileHash $Source -Algorithm SHA256).Hash
if ($srcHash -ne $FixedHash) {
    Write-Host "[FAIL] source dll is NOT the round-19 fixed build." -ForegroundColor Red
    Write-Host "       expected $FixedHash"
    Write-Host "       got      $srcHash"
    Write-Host "       The download was corrupted. Re-download MOD_Y83Nsc.zip and extract it."
    exit 1
}
Write-Host "[OK] source dll verified: $srcHash" -ForegroundColor Green

$searchRoot = Join-Path $GameDir "ModExportData"
if (-not (Test-Path $searchRoot)) {
    Write-Host "[FAIL] game folder not found: $searchRoot" -ForegroundColor Red
    Write-Host "       Use -GameDir to point at your TaleofImmortal folder."
    exit 1
}

$targets = @(Get-ChildItem -Path $searchRoot -Recurse -File -Filter "MOD_Y83Nsc.dll" -ErrorAction SilentlyContinue)
if ($targets.Count -eq 0) {
    Write-Host "[FAIL] MOD_Y83Nsc.dll not found under: $searchRoot" -ForegroundColor Red
    Write-Host "       Is the YBY mod (workshop id Y83Nsc) installed?"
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
    Write-Host "[OK] game already has the round-19 fixed dll. Nothing to do." -ForegroundColor Green
    exit 0
}

if ($curHash -eq $SevenHash) {
    Write-Host "[i] current game file = pack build (seven, soleID Yc6DCu)" -ForegroundColor Yellow
} elseif ($curHash -eq $WrongBaseHash) {
    Write-Host "[i] current game file = WRONG-BASE round-19 (id Y83Nsc, causes WORKSHOP_INIT_FAILED)" -ForegroundColor Yellow
} elseif ($curHash -eq $R18bHash) {
    Write-Host "[i] current game file = round-18b build (portrait fix, no Find race guard)" -ForegroundColor Yellow
} elseif ($curHash -eq $OriginalHash) {
    Write-Host "[i] current game file = original unpatched dll" -ForegroundColor Yellow
} else {
    Write-Host "[i] current game file = UNKNOWN build (will still back up)" -ForegroundColor Yellow
}
Write-Host "    current: $curHash"

$backup = "$Target.before-fix.bak"
if (-not (Test-Path $backup)) {
    Copy-Item $Target $backup
    Write-Host "[i] backup: $backup" -ForegroundColor Yellow
}

Copy-Item $Source $Target -Force
$now = (Get-FileHash $Target -Algorithm SHA256).Hash
if ($now -ne $FixedHash) {
    Write-Host "[FAIL] post-copy hash mismatch: $now" -ForegroundColor Red
    exit 1
}
Write-Host "[DONE] MOD_Y83Nsc.dll installed: $now" -ForegroundColor Green
Write-Host "Fully restart Tale of Immortal (close it, start it again), then test."
