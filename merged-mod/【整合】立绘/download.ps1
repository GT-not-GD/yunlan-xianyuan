# Windows PowerShell 5.1+; requires GitHub CLI signed in with repository access.
# Each verified part is kept on the Desktop, so interrupted downloads can resume.
# SHA-256 values are not recorded for this package yet: fill in $expectedZip and
# $hashes (34 entries) later and hash verification turns on automatically.
$ErrorActionPreference = 'Stop'
$expectedZip = ''  # SHA-256 of the merged ZIP; empty = verify total size only (待补)
$partSize = 25165824
$lastPartSize = 15021879
$zipSize = 845494071
$blobs = @(
    'b308026df1f6f9d7ee038a39d68ec1a473e60303',
    'b091f598dac23a870f49fc7c1f8980e312a3660a',
    'fcf18c65f8eead5dfe6147dffcf43d7eb0ce39c3',
    '63eeb7560122251a53d96910937b3a5ba18ba15c',
    '9e28befddab39ed7f3db59cd69b415856c640d53',
    'f5f6f92d3757af613d8cef77db958e863affd458',
    '37b8919bb2ecf0d5e9bcc3a83703767d5f1cc357',
    '149c1fb49e3c6455301765e73deb6564794c4d63',
    'f6c9a36ace33b7f6176da5fe94922dd312a32357',
    'da0c3689a7ed267bc0aab4b619dd58b6326ccf07',
    'f434e2d505f57def9f8d83f0cbf5c92e27bc7e37',
    'eac116a9e6173c870fc715f370cdbf6b33ff5ace',
    '4d115ab18b59aff83242e49e4bc6faaf1ec9b11b',
    '0911636ebb183aff68dab23829b40bf98b18b997',
    '1746124a9fda5b6d5d65e8aa1e2cdf81d658d521',
    '54227fae2aa5b240b0efe79dc6f813bf37b57f64',
    'b05f63d56ecb9ee9212f70b0ac4e058034458cc7',
    'd2d5cbaf49c170e0bc513712e0ffe530c0205b01',
    '79e782b04ae4423dbb8ed4f82d9dfc1bfa823905',
    '29fee1104236c3b6262474852c2a151dd0e8ff39',
    'ca05071a0dbfb592ab0bee4a7e7588c3f64f4454',
    '412393731d6490b1861eab0d6c3287c8d9f3231d',
    '76f97a2ea7e3a78c1349093041e12ca090c94c8c',
    '7ff9a287ad11d736781d19871647115a70f9a2bc',
    'b8c1dbf22db205a2de08d0a1ac7a0fab6eb430d5',
    '01abeef7787cb62b5fb1d821e9de76bdd7c26d60',
    '5966440018c181e0053808cca56c24293bf560f9',
    '975a295d03756bff197568f2270405d60896f934',
    '41a77429451130598e216043a733136177f185ef',
    'df76b70a6420e94bd4b99d9238136a40fba8c87d',
    '7d23592a1f54190c4af18a1adb050539e64f9862',
    'd7f7b35c4a7dee3f53c7bf7d04b641eeb4d84c97',
    '69146b15490e9ef9dbfdd7d49eb31a8438464434',
    '6853efbe7c390c0a8fbc7d47686a28767cbf586b'
)
$hashes = @(
    # Per-part SHA-256 (34 entries); leave empty to verify sizes only (待补)
)
$gh = Get-Command gh -CommandType Application -ErrorAction SilentlyContinue
if (-not $gh) { throw 'GitHub CLI (gh) is required. Install it and sign in to an account with repository access.' }
& $gh.Source auth status --hostname github.com
if ($LASTEXITCODE -ne 0) { throw 'GitHub CLI is not signed in. Run gh auth login on this computer first.' }
$desktop = [Environment]::GetFolderPath('Desktop')
if (-not $desktop -or -not (Test-Path -LiteralPath $desktop -PathType Container)) { throw 'Desktop folder not found.' }
$target = Join-Path $desktop '【整合】立绘.zip'
$cache = Join-Path $desktop '【整合】立绘-download-parts'
if (Test-Path -LiteralPath $target) { throw '【整合】立绘.zip already exists on the Desktop. Move or rename it first.' }
[void][System.IO.Directory]::CreateDirectory($cache)

for ($i = 1; $i -le 34; $i++) {
    $name = '【整合】立绘.zip.part{0}' -f $i
    $part = Join-Path $cache $name
    $expectedSize = if ($i -lt 34) { $partSize } else { $lastPartSize }
    $expectedHash = if ($hashes.Count -ge $i) { $hashes[$i - 1] } else { $null }
    if (Test-Path -LiteralPath $part) {
        $verified = if ($expectedHash) {
            (Get-FileHash -LiteralPath $part -Algorithm SHA256).Hash -eq $expectedHash
        } else {
            (Get-Item -LiteralPath $part).Length -eq $expectedSize
        }
        if ($verified) {
            Write-Host "Part $i of 34 already verified; skipping."
            continue
        }
        # Preserve unexpected files instead of silently overwriting them.
        $invalid = $part + '.invalid-' + [guid]::NewGuid().ToString('N')
        Move-Item -LiteralPath $part -Destination $invalid
        Write-Warning "Existing part failed verification and was moved to $invalid"
    }
    $success = $false
    for ($attempt = 1; $attempt -le 4; $attempt++) {
        $temp = $part + '.tmp-' + [guid]::NewGuid().ToString('N')
        $process = $null
        try {
            Write-Host "Downloading part $i of 34 (attempt $attempt of 4)..."
            $endpoint = 'repos/GT-not-GD/yunlan-xianyuan/git/blobs/' + $blobs[$i - 1]
            $info = New-Object System.Diagnostics.ProcessStartInfo
            $info.FileName = $gh.Source
            $info.Arguments = 'api "' + $endpoint + '" --jq .content'
            $info.UseShellExecute = $false
            $info.CreateNoWindow = $true
            $info.RedirectStandardOutput = $true
            $info.RedirectStandardError = $true
            $process = New-Object System.Diagnostics.Process
            $process.StartInfo = $info
            if (-not $process.Start()) { throw 'Could not start GitHub CLI.' }
            $stderrTask = $process.StandardError.ReadToEndAsync()
            $encoded = $process.StandardOutput.ReadToEnd()
            $process.WaitForExit()
            $stderrText = $stderrTask.GetAwaiter().GetResult()
            if ($process.ExitCode -ne 0) { throw "GitHub CLI failed: $stderrText" }
            $bytes = [Convert]::FromBase64String($encoded)
            if ($bytes.Length -ne $expectedSize) { throw "Unexpected part size: got $($bytes.Length), expected $expectedSize." }
            [System.IO.File]::WriteAllBytes($temp, $bytes)
            if ($expectedHash -and (Get-FileHash -LiteralPath $temp -Algorithm SHA256).Hash -ne $expectedHash) { throw 'Part checksum mismatch.' }
            Move-Item -LiteralPath $temp -Destination $part
            $success = $true
            break
        } catch {
            Write-Warning "Part $i attempt $attempt failed: $($_.Exception.Message)"
            if ($attempt -lt 4) { Start-Sleep -Seconds (3 * [Math]::Pow(2, $attempt - 1)) }
        } finally {
            if ($process) { $process.Dispose() }
            if (Test-Path -LiteralPath $temp) { Remove-Item -LiteralPath $temp -Force }
            $encoded = $null
            $bytes = $null
        }
    }
    if (-not $success) { throw "Part $i failed after four attempts. Run this script again to resume; verified parts were kept in $cache" }
}

# Merge only after every part has passed verification. Never overwrite an existing ZIP.
$partial = Join-Path $cache ('join-' + [guid]::NewGuid().ToString('N') + '.tmp')
try {
    $output = [System.IO.File]::Open($partial, [System.IO.FileMode]::CreateNew, [System.IO.FileAccess]::Write, [System.IO.FileShare]::None)
    try {
        for ($i = 1; $i -le 34; $i++) {
            $part = Join-Path $cache ('【整合】立绘.zip.part{0}' -f $i)
            $inputFile = [System.IO.File]::OpenRead($part)
            try { $inputFile.CopyTo($output) } finally { $inputFile.Dispose() }
        }
    } finally { $output.Dispose() }
    $actualSize = (Get-Item -LiteralPath $partial).Length
    if ($actualSize -ne $zipSize) { throw "Final size mismatch: got $actualSize, expected $zipSize." }
    if ($expectedZip) {
        Write-Host 'Checking final SHA-256...'
        if ((Get-FileHash -LiteralPath $partial -Algorithm SHA256).Hash -ne $expectedZip) { throw 'Final checksum mismatch. Verified parts were kept for inspection.' }
    } else {
        Write-Warning 'SHA-256 not recorded yet (待补); verified final size only.'
    }
    Move-Item -LiteralPath $partial -Destination $target
    Write-Host "Download complete and verified: $target"
    Write-Host "Cached parts remain in $cache; you can delete that folder after confirming the ZIP."
} finally {
    if (Test-Path -LiteralPath $partial) { Remove-Item -LiteralPath $partial -Force }
}
