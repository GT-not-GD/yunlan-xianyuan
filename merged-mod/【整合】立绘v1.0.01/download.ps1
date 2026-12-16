# Windows PowerShell 5.1+; requires GitHub CLI signed in with repository access.
# Each verified part is kept on the Desktop, so interrupted downloads can resume.
# SHA-256 values are not recorded for this package yet: fill in $expectedZip and
# $hashes (34 entries) later and hash verification turns on automatically.
$ErrorActionPreference = 'Stop'
$expectedZip = ''  # SHA-256 of the merged ZIP; empty = verify total size only (待补)
$partSize = 25165824
$lastPartSize = 15157570
$zipSize = 845629762
$blobs = @(
    'a9b4f34c0a9d8336b8071443f4e6f8d8c8e68cec',
    'e7cb91094648632ff5032f1f19d89edad8c3f5bf',
    'bd8e18fec91bfac943c22b1ed27b20530f09643c',
    '84268ea3ff07eca5965bb7020586a163f2fd76b1',
    'cb5ba0dfec8517811201ca0c0ab7bc56b185f359',
    'cb3535d4b71b1bbf31204740d78f43cf67895cb0',
    'ec1802acce8e2b4fdd281dce2cc8c112b75f6b9d',
    '9fbe34794833eb0307483f63453e4caf5c50fe41',
    '4f0a045d6efadf328bd1819200674bac6b1cda59',
    '329bdc66a22d7e0b810ab1b3bcbb056c897a6ad0',
    '14052625edc4e237e09f79c7aa1f0e7aa9cfe305',
    '710e19ca149605b0f72c44d22ed88d3fa6707d8b',
    '75cea8e1de43af3b0da17359f7b20a73f7b25800',
    'e222d024b81b2a077e712b5b92c23185037a3927',
    '96555bfb4f8c7a7f27733a1b65bd8dbe98f8825c',
    'deb89d5c418ba74b363430383762a45e41c5922a',
    '11adc03b33709a1e9508716acdd99dbd97283051',
    '554c8de89b1472bf5be9418102aaa76b5da5d0f4',
    'e632091ba8a674ebbe05caffe9f6701f31192273',
    'a67c3074d7299a98b4596032281aedf147fc20ed',
    'f109c7a81edc0be729d05cdd29c7d698f29e5071',
    'b08579c12d2daeab6abbf39b131b637233cb9f29',
    'f9a24accb1ac90c34efa72fdf0e1b76251dff2bd',
    'd911f13261026726aa3cbc6ffd4dcb9df03cee21',
    'a592d189cd09f4c13be10353a2255e291420ac5a',
    '9bc0fe34dc95b766a6e5ebbe044eb2dfc66d36a1',
    '0ce2acb4f5892b0f7f39d567c608be9da107474f',
    'e850e4e3a7a8c6d69d5e68c30f9595575aec068d',
    '0d63123b79c952521fa75dad6aa4991e14140b0f',
    '4daf2678efb75ecd53534df482fbcc24d19c2c53',
    '4b7c710a5863f0ff83bc8bff84e2bf53fa6e6c2b',
    '082543cbe78effdf739e06e8f4f83a2dfa066888',
    '43657f405ab66b0ac17775634d874a3fb2176b99',
    'fe773ab6d14717ffb75809668f5076acc8fd07a7'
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
$target = Join-Path $desktop '【整合】立绘v1.0.01.zip'
$cache = Join-Path $desktop '【整合】立绘v1.0.01-download-parts'
if (Test-Path -LiteralPath $target) { throw '【整合】立绘v1.0.01.zip already exists on the Desktop. Move or rename it first.' }
[void][System.IO.Directory]::CreateDirectory($cache)

for ($i = 1; $i -le 34; $i++) {
    $name = '【整合】立绘v1.0.01.zip.part{0}' -f $i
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
            $part = Join-Path $cache ('【整合】立绘v1.0.01.zip.part{0}' -f $i)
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
