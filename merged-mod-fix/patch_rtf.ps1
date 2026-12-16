param(
    [Parameter(Mandatory = $true)]
    [string]$DllPath
)

$ErrorActionPreference = "Stop"
$offset = 0x48D

if (-not (Test-Path -LiteralPath $DllPath)) {
    Write-Error "File not found: $DllPath"
    exit 1
}

$bytes = [System.IO.File]::ReadAllBytes($DllPath)
if ($bytes.Length -ne 22528) {
    Write-Error "Unexpected size $($bytes.Length) (expected 22528). Wrong file?"
    exit 1
}

$b0 = $bytes[$offset]
$b1 = $bytes[$offset + 1]
$b2 = $bytes[$offset + 2]

if ($b0 -eq 0x26 -and $b1 -eq 0x16 -and $b2 -eq 0x2A) {
    Write-Host "Already patched: $DllPath"
    exit 0
}

if ($b0 -eq 0x26 -and $b1 -eq 0xFE -and $b2 -eq 0x1A) {
    $bak = "$DllPath.orig"
    if (-not (Test-Path -LiteralPath $bak)) {
        Copy-Item -LiteralPath $DllPath -Destination $bak
        Write-Host "Backup created: $bak"
    }
    $bytes[$offset + 1] = 0x16
    $bytes[$offset + 2] = 0x2A
    [System.IO.File]::WriteAllBytes($DllPath, $bytes)
    Write-Host "Patched OK: $DllPath"
    exit 0
}

Write-Error ("Unexpected bytes at 0x48D: {0:X2} {1:X2} {2:X2} (expected 26 FE 1A or 26 16 2A). Wrong file?" -f $b0, $b1, $b2)
exit 1
