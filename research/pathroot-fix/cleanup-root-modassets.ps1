# Remove the legacy GAME ROOT ModAssets config copies after installing the
# self-contained function package (v1.2.00). The package now reads every
# config from its own ModAssets folder (sole-id remap), so the old copies in
# <game>\ModAssets are dead weight and the goal is "all files in one folder".
#
# Safety:
#   1. Refuses to run until the v1.2.00 package is installed (hash gate on
#      the package's MOD_nOeGHb.dll and BasisGrowthExp.json).
#   2. Only removes game-root files whose CONTENT matches the known hashes
#      (plus the .bak backups created by the old install scripts).
#   3. Any other file found in <game>\ModAssets is listed and left untouched.
#
# Pure ASCII on purpose: Windows PowerShell 5.1 reads .ps1 files without a
# BOM as ANSI. CRLF line endings.
#
# Usage (PowerShell, from the extracted zip folder):
#   .\cleanup-root-modassets.ps1
#   .\cleanup-root-modassets.ps1 -GameDir "D:\SomeOther\TaleofImmortal"
# If script execution is blocked, run:
#   powershell -NoProfile -ExecutionPolicy Bypass -File .\cleanup-root-modassets.ps1

param(
    [string]$GameDir = "C:\All\Games\Tale-of-Immortal_v1.2.113.259\TaleofImmortal"
)

$ErrorActionPreference = "Stop"

# --- 1) locate the installed package folder by its version suffix (ASCII) ---
$exportDir = Join-Path $GameDir "ModExportData"
if (-not (Test-Path $exportDir)) {
    Write-Host "[FAIL] game folder not found: $GameDir" -ForegroundColor Red
    Write-Host "       Use -GameDir to point at your TaleofImmortal folder."
    exit 1
}
$candidates = @(Get-ChildItem -LiteralPath $exportDir -Directory |
    Where-Object { $_.Name -like "*v1.2.00*" })
if ($candidates.Count -eq 0) {
    Write-Host "[FAIL] no package folder ending in v1.2.00 under $exportDir" -ForegroundColor Red
    Write-Host "       Install function-collection v1.2.00 first, then re-run this script."
    exit 1
}
if ($candidates.Count -gt 1) {
    Write-Host "[FAIL] multiple v1.2.00 package folders found:" -ForegroundColor Red
    $candidates | ForEach-Object { Write-Host "       $($_.FullName)" }
    exit 1
}
$pkg = $candidates[0].FullName
Write-Host "[i] package: $pkg" -ForegroundColor Yellow

# --- 2) hash gate: the new package must be in place before cleanup ---
function Check-Hash([string]$Path, [string]$Expected) {
    if (-not (Test-Path -LiteralPath $Path)) { return $false }
    $h = (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash
    return ($h -eq $Expected)
}
$noeOk = Check-Hash (Join-Path $pkg "ModCode\dll\MOD_nOeGHb.dll") `
    "304360AE4762F53C7862294CD7EB6A6C1B33D0E37B747980D723C6AADC541239"
$v8fOk = Check-Hash (Join-Path $pkg "ModCode\dll\MOD_V8F5sl.dll") `
    "EBE7AECC1C141229CCE3069B587AEB0C9AB86CA985C967C3B62400C6C8FC9115"
$basisOk = Check-Hash (Join-Path $pkg "ModAssets\BasisGrowthExp.json") `
    "E7C17CFDADC023D9873AD712BB57A5CD32093FD888C0E5A22E69E868E94DF0AC"
if (-not ($noeOk -and $v8fOk -and $basisOk)) {
    Write-Host "[FAIL] package does not match v1.2.00 content:" -ForegroundColor Red
    Write-Host "       MOD_nOeGHb.dll ok=$noeOk, MOD_V8F5sl.dll ok=$v8fOk, BasisGrowthExp.json ok=$basisOk"
    Write-Host "       Install function-collection v1.2.00 (overwrite the folder) first."
    exit 1
}
Write-Host "[OK] v1.2.00 package verified" -ForegroundColor Green

# --- 3) remove only known-content files from the game root ModAssets ---
$dest = Join-Path $GameDir "ModAssets"
$files = @(
    @{ Name = "MartialGrowthExp.json"; Hashes = @(
        "BBABB9483ED7DB03DFA94717727F99ED5270E4F3067A4B7519A3B6091F3FC538") },
    @{ Name = "ModConfig.json"; Hashes = @(
        "01C468DF46A46CCA8F1CA42BC1F104A9E3982FFD942636B9214ED3F6AD60AE87") },
    @{ Name = "BasisGrowthExp.json"; Hashes = @(
        "F1253A4804CB403EE7FB08C7089F9A72C88DCD23E52D1A8DE3F40B95081564DE",
        "E7C17CFDADC023D9873AD712BB57A5CD32093FD888C0E5A22E69E868E94DF0AC") }
)
$backups = @(
    "MartialGrowthExp.json.before-fix.bak",
    "BasisGrowthExp.json.before-fix.bak",
    "ModConfig.json.before-fix.bak",
    "BasisGrowthExp.json.before-v1.9.bak"
)

if (-not (Test-Path -LiteralPath $dest)) {
    Write-Host "[OK] game-root ModAssets does not exist - nothing to clean."
    exit 0
}

$removed = 0
foreach ($f in $files) {
    $p = Join-Path $dest $f.Name
    if (-not (Test-Path -LiteralPath $p)) {
        Write-Host "[OK] absent: $($f.Name)" -ForegroundColor Green
        continue
    }
    $h = (Get-FileHash -LiteralPath $p -Algorithm SHA256).Hash
    if ($f.Hashes -contains $h) {
        Remove-Item -LiteralPath $p -Force
        Write-Host "[DONE] removed: $p" -ForegroundColor Green
        $removed = $removed + 1
    } else {
        Write-Host "[SKIP] unknown content, left in place: $p" -ForegroundColor Yellow
        Write-Host "       sha256=$h"
    }
}
foreach ($name in $backups) {
    $p = Join-Path $dest $name
    if (Test-Path -LiteralPath $p) {
        Remove-Item -LiteralPath $p -Force
        Write-Host "[DONE] removed backup: $p" -ForegroundColor Green
        $removed = $removed + 1
    }
}

# --- 4) report what remains (other mods may own files here) ---
$left = @(Get-ChildItem -LiteralPath $dest -Force)
if ($left.Count -eq 0) {
    Remove-Item -LiteralPath $dest -Force
    Write-Host "[DONE] game-root ModAssets was empty and has been removed." -ForegroundColor Green
} else {
    Write-Host "[i] $($left.Count) item(s) left untouched in $dest :" -ForegroundColor Yellow
    $left | ForEach-Object { Write-Host "       $($_.Name)" }
}
Write-Host "[DONE] $removed file(s) removed. Fully restart Tale of Immortal:"
Write-Host "  - no DirectoryNotFoundException for ModAssets configs"
Write-Host "  - mod list shows version v1.2.00"
