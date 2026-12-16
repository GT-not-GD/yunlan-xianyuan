# Install the round-21 "quiet" YBY dll (MOD_Y83Nsc.dll) into the game.
# Same behaviour as the pack seven build (no Find fix - abandoned), but58
# debug Msg log sites are silenced. Warnings/Errors and the8 milestone
# lines (WORKSHOP_READY etc.) still log.
# Verifies hashes before touching anything, backs up the current file,
# then copies the quiet dll into place. Re-run to check status.
#
# Pure ASCII on purpose: Windows PowerShell 5.1 reads .ps1 files without a
# BOM as ANSI. Target located by FILE NAME (MOD_Y83Nsc.dll).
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

$QuietHash    = "40AE851B9E1CCBD6BBA76CF4303601AE3FBF1AF61648AF3CF6FC179442330482"
$SevenHash    = "BB50232DB78745EC5F8A5D3FBDC312FEDFAE0655C4B770DFEB41890AC15F81D4"
$R19bHash     = "A0B2704A62F1FD0DFAAD87D64278C640E8A03899196EE907BC955BFE18A64BC8"
$R19Hash      = "078F2AB9B6B33D5A5E67A3E2415E2D901DF0D86223F6A84EE55C23E034BA6306"
$R18bHash     = "BC8CAD4E9FBC2C0712CD37BC573F3ED1124CD28E58A67287D973E2629BB3C6CF"
$OriginalHash = "3E9B501360FE8C88E03EC999F229085EC21B7C6EDDE27D2477D1B809DE7FA9E5"

$ErrorActionPreference = "Stop"

if (-not (Test-Path $Source)) {
    Write-Host "[FAIL] source dll not found: $Source" -ForegroundColor Red
    exit 1
}
$srcHash = (Get-FileHash $Source -Algorithm SHA256).Hash
if ($srcHash -ne $QuietHash) {
    Write-Host "[FAIL] source dll is NOT the round-21 quiet build." -ForegroundColor Red
    Write-Host "       expected $QuietHash"
    Write-Host "       got      $srcHash"
    Write-Host "       Re-download MOD_Y83Nsc_quiet.zip and extract it."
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
    exit 1
}
Write-Host "[i] $($targets.Count) copy(s) found:" -ForegroundColor Yellow
$targets | ForEach-Object { Write-Host "      $($_.FullName)" }

$changed = 0
foreach ($t in $targets) {
    $Target = $t.FullName
    $curHash = (Get-FileHash $Target -Algorithm SHA256).Hash
    if ($curHash -eq $QuietHash) {
        Write-Host "[OK] already the quiet build, skipped: $Target" -ForegroundColor Green
        continue
    }
    if ($curHash -eq $SevenHash) {
        Write-Host "[i] current = pack seven build (verbose)" -ForegroundColor Yellow
    } elseif ($curHash -eq $R19bHash) {
        Write-Host "[i] current = round-19b (Find fix build)" -ForegroundColor Yellow
    } elseif ($curHash -eq $R19Hash) {
        Write-Host "[i] current = round-19 wrong base (caused WORKSHOP_INIT_FAILED)" -ForegroundColor Yellow
    } elseif ($curHash -eq $R18bHash) {
        Write-Host "[i] current = round-18b build" -ForegroundColor Yellow
    } elseif ($curHash -eq $OriginalHash) {
        Write-Host "[i] current = original unpatched dll" -ForegroundColor Yellow
    } else {
        Write-Host "[i] current = UNKNOWN build (will still back up)" -ForegroundColor Yellow
    }
    Write-Host "    current: $curHash"

    $backup = "$Target.before-quiet.bak"
    if (-not (Test-Path $backup)) {
        Copy-Item $Target $backup
        Write-Host "[i] backup: $backup" -ForegroundColor Yellow
    } else {
        Write-Host "[i] backup already exists, kept: $backup" -ForegroundColor Yellow
    }

    Copy-Item $Source $Target -Force
    $now = (Get-FileHash $Target -Algorithm SHA256).Hash
    if ($now -ne $QuietHash) {
        Write-Host "[FAIL] post-copy hash mismatch: $now" -ForegroundColor Red
        exit 1
    }
    Write-Host "[DONE] installed: $Target" -ForegroundColor Green
    $changed = $changed + 1
}
if ($changed -eq 0) {
    Write-Host "[OK] nothing to do - all copies already quiet." -ForegroundColor Green
} else {
    Write-Host "[DONE] $changed file(s) -> $QuietHash" -ForegroundColor Green
}
Write-Host "Fully restart Tale of Immortal, then check Player.log:"
Write-Host "  expected: [YBY] WORKSHOP_READY ... (milestones only, no debug spam)"
Write-Host "  warnings/errors still log when they occur."
