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
# installed root = <...>\ModAssets\Fatury  (located by ASCII names)
$assetRoots = @(Get-ChildItem $modRoot -Recurse -Directory -ErrorAction SilentlyContinue |
    Where-Object { $_.Name -eq "Fatury" -and $_.Parent -ne $null -and $_.Parent.Name -eq "ModAssets" })
if ($assetRoots.Count -eq 0) { Write-Host "[FAIL] ModAssets\Fatury folder not found" -ForegroundColor Red; exit 1 }
$assetRoot = $assetRoots[0].FullName
Write-Host "[i] asset root: $assetRoot"

$mirror = Join-Path $SourceDir "yml-fix\Fatury"
if (-not (Test-Path $mirror)) { Write-Host "[FAIL] yml-fix\Fatury folder not found next to install.ps1" -ForegroundColor Red; exit 1 }

$fixed = 0; $skipped = 0; $missing = 0
Get-ChildItem $mirror -Recurse -File | ForEach-Object {
    $rel = $_.FullName.Substring($mirror.Length)
    $dest = Join-Path $assetRoot $rel
    if (-not (Test-Path $dest)) { Write-Host "[i] target missing, skipped: $rel" -ForegroundColor Yellow; $script:missing++; return }
    $destHash = (Get-FileHash $dest -Algorithm SHA256).Hash
    $srcHash2 = (Get-FileHash $_.FullName -Algorithm SHA256).Hash
    if ($destHash -eq $srcHash2) { $script:skipped++; return }
    $bak = "$dest.before-fix.bak"
    if (-not (Test-Path $bak)) { Copy-Item $dest $bak }
    Copy-Item $_.FullName $dest -Force
    $script:fixed++
}
Write-Host "[DONE] yml fixed: $fixed, already ok: $skipped, target missing: $missing" -ForegroundColor Green
Write-Host "Fully restart Tale of Immortal (close it, start it again), then test."
