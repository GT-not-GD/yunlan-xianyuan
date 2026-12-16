# Windows PowerShell 5.1+; requires GitHub CLI signed in with repository access.
# Each verified part is kept on the Desktop, so interrupted downloads can resume.
$ErrorActionPreference = 'Stop'
$expectedZip = 'AAA1BC41CC781559CEFE88FB5FB1E3C03897DC0EDE8289B7473CF02AC483F6E8'
$blobs = @(
    '64b9b8eb2fd892fcd1538bcabf8d1e89e3e6e750',
    '08a1aba911b8dda4acc409c3b68b10587bae9cb7',
    'add5ca986b65ece8f44a8e34e5e706e79e6f40bf',
    'd53e0ab2b2bffbf2fd0954c95d0fb17ad4473eef',
    '34ebc72c84c8d0e5c4333f9544f8c0076d2423ec',
    'c82d67ac603e5b182db190a79f27d04acb0ae202',
    'd7cb782f93dd603e13371cc2505169dce3d1a2b5',
    'ccfc40f3277ac40f26e8af1d9635dca0a7222007',
    'f541ae642d3a46f8ba924673bc03b957e06cf706',
    'a06927e87011433e64b78eea4b948d23534fa7bb',
    'b681fa46be48f30b8ecd53732e2ca9c8a3d7913f',
    '02fd7dee029ac0e873196804d2fe0d35cc0cb750',
    'd9491595437e2997461c88de0a719c4410e54d23',
    '6f04363fa35a03b09507f5391ebb3a23e74fd960',
    '46ad17b70a5858325fa3990f61a3dc791b4057ee',
    'd1ce6590c5a2db9df2cff6d59cd177f75d1c2106',
    '91ddeb0b5a16f3f490d811c195d3f85512e50b03',
    'c1d10e3d5909b60f20776a03e27823d19e972095',
    '49ab76c3ff32adfb57037113247223a53d310498',
    '4e188e98b04ccbbf50a94aee242c1f663ce9a7d7',
    '9d158797e9015eaaa25cf074febee0702360665c',
    'e079746f4430c4cd7473ace1976451f14f45c8c1',
    '71d5efbfda99b0b7d5fa9728037100c3bad45bae',
    '7e98b7477f4a38303ade1587e6e4c1ae3b093202',
    '35a55f1dba43b711192d0a61347eabf8563eb9c8',
    '0143898c617e2f09b69d1099e44f67c744ba6d92',
    '429b1eb2c9dc99fcde0fdcd84c3634e0ceb37e0f',
    '3b29603852faf01586e7b9fd3aa2551d1c9b3d02',
    '9f961cecf3fbb9b469d6bf100c3b1ab7f70423f6',
    'fce289d96a5948c0ba402e0fdb2849d667767c5a',
    '63dbe56eae2080464a77cb0b3d727b3a0c5b5bc7',
    '4182bccf884ee4f5274e27ae5891be1e3055697c',
    'cd06c83be394cdf4217275884b61d80624c7aac1',
    '0ab32739fbde8d05b423b894abe0694a2fd00f47'
)
$hashes = @(
    '7c94f6c2a954068e3b2bc4563ac89d12a2d567ce1fbaf64d6cc1d56a6495fb72',
    '8b03639859a07af61fca39ebededb727b792c429ebea4ae5ff57c9492a97a288',
    'b3633bf50d5528f7a84234c5349413c7a607f5933cb59ebfccc0d1a99ea3985f',
    'a985be797dc4f0c78ba608effb935de385c49906c236a9bb46749d31f34b781f',
    '068a15b44f7c5b8ec88223fbac0e5a3b78fb4ac0895f6f5e20b2eedcbc125ecc',
    'd036de736b63eecdc7b98ad706b59affd1d809375fd2958bb07d23ab3c75a0fe',
    '30bdf35662cfe331b649053f92efa2244b6c1522aff609ed79327b0fd9a309b7',
    '955ab81c4ccd3d887068bc12b6c173966c75a2cccce516277adf32a620cb6e3b',
    '03352f86b9c4e150b32bdcc941d3a54f86056c295933ede63bfe29ba56c2bdf9',
    '4a4725369eee9210091320cc6debf2ff2663ac523d8ef7d7243936acfce6b226',
    'e916e82069a7f28fd95e71ad89c8838d73b5ee201462e8f7e3097b2b2a542819',
    'd0487061386857b48d8cb5b4481348d7042878340277f817f8747096d24a94a3',
    '0ec50c75f3f1b070a001729d00b800a13d82b5de765e5d9576885c3b12c5b291',
    '5d8cc97e579cc3008ad56a5acc16ae6405c3596beac56d99a1f2abbe305d7e9e',
    '7e5cbd233f4041c7df4794e16c7f56697eb8199b4cee6684e3ae52dafaba8d16',
    '831b2fa5b7035ddca775f522ee17d323477ca8f148c385b1b8955de242b931c3',
    'adf31204eded4f663ce4533d6fea7e5b249e50a33142737fb2e5ea9e14786003',
    '7d6c4d86770286cde5fe71334a4e319658226cdbc9598faecd1a15c3de9c08f2',
    'e75eaef5f821cb049fc889534e126ede8042f233f98cbe8a2aeef21a3c695d59',
    '21bd70a844973d2fd222076271a3c373416dcf21373d59270db71fb13380f5bb',
    'fcbbf2d4155e9b56ac878bd85f2fef3c304dc3456e3deb63a2b0a8c7dfac3a5d',
    '394e9f6dec3cb3a2c57f8e1404be35d73c3ff29d37062497a3f9cb7845bcb8c6',
    '539edbee92c8c7ca8f757b445363bbaa19d6daf577939fca4d68bc4f39bf09c3',
    '2e5c434c5b903e2c5807822d9e2c8ab0b5369840d5cefe6c92b6a309611eb7d2',
    '903ffbc37192b6106324d8974abddd4339a32ec905c1c38d4fc6adab95a72ad3',
    'f6e28accc777383be1e4ea9813846f6d9970776f58e97c934ac6a0d632ecb0c1',
    '225ac47556aed15fa3063e4b3e0fa75e72c80a70c784ea149984b9036665fb5f',
    'b251aa5c9b35b3443b31475bd33b51d84ba9e769bd110e81ac9b98febad70330',
    '680b6e23e6b7363f89bb7029ef39868e480bfad9e4a593573ddc3d2f0afd1145',
    'b899d5a41f54454f2d74b01ed5892705b40df4dcddbf14ab52605c9e3fdd6c01',
    '7f32d3447315d7dbd19b096cddcf85bd603398658e8de2fc74f4b31bb91fd83c',
    '66d72d47c4fc774f5288c60939867f6d200b9f24eeec2252cabf7a7c736e30f6',
    '09e698fb4e4520ebcc67b8c122f0e05ac9ca338a42c8e2a8b63757d1a69c6c97',
    '18eee01a52a6590fc898e55eae933dfdd07cd14fcd5c0bce42a79a00834457f4'
)
$gh = Get-Command gh -CommandType Application -ErrorAction SilentlyContinue
if (-not $gh) { throw 'GitHub CLI (gh) is required. Install it and sign in to an account with repository access.' }
& $gh.Source auth status --hostname github.com
if ($LASTEXITCODE -ne 0) { throw 'GitHub CLI is not signed in. Run gh auth login on this computer first.' }
$desktop = [Environment]::GetFolderPath('Desktop')
if (-not $desktop -or -not (Test-Path -LiteralPath $desktop -PathType Container)) { throw 'Desktop folder not found.' }
$target = Join-Path $desktop 'portrait-collection.zip'
$cache = Join-Path $desktop 'portrait-collection-download-parts'
if (Test-Path -LiteralPath $target) { throw 'portrait-collection.zip already exists on the Desktop. Move or rename it first.' }
[void][System.IO.Directory]::CreateDirectory($cache)

for ($i = 1; $i -le 34; $i++) {
    $name = 'portrait-collection.zip.part{0:D2}' -f $i
    $part = Join-Path $cache $name
    $expectedHash = $hashes[$i - 1]
    if (Test-Path -LiteralPath $part) {
        if ((Get-FileHash -LiteralPath $part -Algorithm SHA256).Hash -eq $expectedHash) {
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
            $expectedSize = if ($i -lt 34) { 25165824 } else { 4875845 }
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
        for ($i = 1; $i -le 34; $i++) {
            $part = Join-Path $cache ('portrait-collection.zip.part{0:D2}' -f $i)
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
