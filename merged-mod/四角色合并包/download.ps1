# Windows PowerShell 5.1+; requires GitHub CLI signed in with repository access.
# Each verified part is kept on the Desktop, so interrupted downloads can resume.
$ErrorActionPreference = 'Stop'
$expectedZip = 'C92EA0D788336C69B54944F35807BF8DAB87D088332B27DCB44D4D470BE482B8'
$blobs = @(
    '7852133787fc551c5df789bdc076d924a35a295f',
    'fcff0572ce6edfe8000c9fcb35a2d4f8b37adbdd',
    '33c909b5d7c5e7fcffaf8344c26ced084c357f15',
    'd8d175dd8f48eea0345c6bd1dfa99c9027d456de',
    '8bb7dbf0f80b7725ca1ce2c64fe938b2d3cde320',
    '764c153102200ae5cabd0949e696b0c4ca9b899a',
    'c1a8ad1b3b8d3aa063453aba6f8426c764064ed9',
    '728d0629eba194dcff4bb22b02fb75648609dd00',
    'ae139a172b64a2c8a223edc5fd4cbfc5c393a226',
    'af0ed2ac028cbb21120b7cf5f6f35578f26a6731',
    'f97cb9ced4f11145ba5f0ed9c6753e5a014dada5',
    '73b9e4c8a5217b67cd380edc0b94f0b5038d9fa5',
    '3dda0daae8e68970d314cf68d8066593a6746d98'
)
$hashes = @(
    'b2e3860a1eee58f756dd56cef4cb1b2d943ef5f7ffad6221d23ee815cc6033a3',
    '17ad5bfd8129af9e5a627e37e13c5e984d7843f01987e38559fc12d994b8a965',
    '02ca36ecad390e980e3ea2a5c7be4095c1b6bf9f6e4c25de72d10756ae25e812',
    'c448bfea39571c5cb4027f958a6a3308ca7190e58ed7c8947b369ebdf7a6814b',
    '09d6cafb69a0b292876f13b2a4f3b16186b458f569a32579490aa8f0a7fc4867',
    'f1c4c26c03fd29106c556f2caa55e9a67211df418c3c79c784a643493117a0e2',
    '41e138074da74af4f35f8cc7ca83bc52e91ef9b3636429e64e087496040e2d55',
    '604f1529c2e2b2af254741a2f7c823ef9191076948f070d23ace28353396ccaf',
    'e895a77d2d0875605d0a678e7990a976f2c99696dadfb4bdbd7beee3443fd3f7',
    'ec52eaace5b6ff7ebc55f2035783cd5e5348706a34d30572852cdfd4b7fd8cd5',
    '59072dcd69a18761ce1b5ece45be395f5a166a523dcd4973a66027d33ca4bfe1',
    'ad59795be873699930aab301978eb474f023f5965d041d29775b25418e8a3fe4',
    'b11f3f86b39d1ee3d6a26ad3c052a58ea050a9850e58b7b72de87714e7b2e259'
)
$gh = Get-Command gh -CommandType Application -ErrorAction SilentlyContinue
if (-not $gh) { throw 'GitHub CLI (gh) is required. Install it and sign in to an account with repository access.' }
& $gh.Source auth status --hostname github.com
if ($LASTEXITCODE -ne 0) { throw 'GitHub CLI is not signed in. Run gh auth login on this computer first.' }
$desktop = [Environment]::GetFolderPath('Desktop')
if (-not $desktop -or -not (Test-Path -LiteralPath $desktop -PathType Container)) { throw 'Desktop folder not found.' }
$target = Join-Path $desktop 'four-characters.zip'
$cache = Join-Path $desktop 'four-characters-download-parts'
if (Test-Path -LiteralPath $target) { throw 'four-characters.zip already exists on the Desktop. Move or rename it first.' }
[void][System.IO.Directory]::CreateDirectory($cache)

for ($i = 1; $i -le 13; $i++) {
    $name = 'four-characters.zip.part{0:D2}' -f $i
    $part = Join-Path $cache $name
    $expectedHash = $hashes[$i - 1]
    if (Test-Path -LiteralPath $part) {
        if ((Get-FileHash -LiteralPath $part -Algorithm SHA256).Hash -eq $expectedHash) {
            Write-Host "Part $i of 13 already verified; skipping."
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
            Write-Host "Downloading part $i of 13 (attempt $attempt of 4)..."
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
            $expectedSize = if ($i -lt 13) { 25165824 } else { 3492064 }
            if ($bytes.Length -ne $expectedSize) { throw 'Unexpected part size.' }
            [System.IO.File]::WriteAllBytes($temp, $bytes)
            if ((Get-FileHash -LiteralPath $temp -Algorithm SHA256).Hash -ne $expectedHash) { throw 'Part checksum mismatch.' }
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

# Merge only after every part has passed its checksum. Never overwrite an existing ZIP.
$partial = Join-Path $cache ('join-' + [guid]::NewGuid().ToString('N') + '.tmp')
try {
    $output = [System.IO.File]::Open($partial, [System.IO.FileMode]::CreateNew, [System.IO.FileAccess]::Write, [System.IO.FileShare]::None)
    try {
        for ($i = 1; $i -le 13; $i++) {
            $part = Join-Path $cache ('four-characters.zip.part{0:D2}' -f $i)
            $inputFile = [System.IO.File]::OpenRead($part)
            try { $inputFile.CopyTo($output) } finally { $inputFile.Dispose() }
        }
    } finally { $output.Dispose() }
    Write-Host 'Checking final SHA-256...'
    if ((Get-FileHash -LiteralPath $partial -Algorithm SHA256).Hash -ne $expectedZip) { throw 'Final checksum mismatch. Verified parts were kept for inspection.' }
    Move-Item -LiteralPath $partial -Destination $target
    Write-Host "Download complete and verified: $target"
    Write-Host "Cached parts remain in $cache; you can delete that folder after confirming the ZIP."
} finally {
    if (Test-Path -LiteralPath $partial) { Remove-Item -LiteralPath $partial -Force }
}
