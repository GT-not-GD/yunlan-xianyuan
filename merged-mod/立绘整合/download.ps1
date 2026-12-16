# Windows PowerShell 5.1+; requires GitHub CLI signed in with repository access.
# Each verified part is kept on the Desktop, so interrupted downloads can resume.
$ErrorActionPreference = 'Stop'
$expectedZip = '1EA76E37404AA440E8BA848D7990658C635000726FB9A6C85D68AEBB9B5A9A19'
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
    '6a4cc095c32923405661333448f340de500ae041',
    'b412cd796c9d111b34322b621c971c646dee9b34',
    '959c1a8762738d4b254ac107b09381080995816d',
    '6e28c94975aed640e2b6fa83a7376494bcf8aa42',
    '8396216146b7846761f7b34ec0f6a3d9b469b9ba',
    '48ad65783d84648699709071af390ca0a7bd0110',
    '80e3ec062aa5b36975c582e553654ec9b01e7f1d',
    'a1280c3d9716190ffa34361b382405c053855b55',
    'e2b6f51f0c0d7b28e95f0b64258abc8871e8135c',
    '9bc8a032e23ec814a68c1e5f32c424bccbdd1eba',
    'ccbf783bfaca836b0064ceed7a407df51a8c0597',
    '4fb19d83b6b37e3c21216c20cc712ca666936fdd',
    '2f791b28f0e1794a0be6e281c3852eac0b8dc648'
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
    '6805c52a819c56173df6c214f24f6fef2c25c27621f61eb4c8124ee353f18b94',
    'c0185b1272130720bbd6c5c48adee8aff2db3ab042eee99bb59cd11101a5dd6c',
    '536724a3828bdedc610478eba98d25c4bf865cf7762b601333f28e6e2f01421b',
    'd4a1aae4db720bb503dd601581b13468f5f81024c9ecab93e8112e605f542964',
    '53d0157f092de55f4f36e1b30a34032d24024835040e506ec7172f373f37f8c2',
    '0f6322daeb69f5da36805b489cf5bb79ea91a5a0572410b5bb5b51be2ba9b33a',
    '7550960ee4402ec7a6bea238b594d7f70cc3ddf3c25273b47bdef5ca97070ce8',
    '3daf7dd2ce7c231d2c15d047144cdd93f51551d4835e4d1153df6c676be076a0',
    '92d022ced05742a5301ccddb9ccc1ad08850db67babae28de0f75eb8e6bf2860',
    '8705348ceacacd4778a35a46cd962b1253a1bb1d9ecada530d176f95f473b1ca',
    '21acc316baeb59d3da8fa5fbb42d06279e0d13005f00bde8cd4028bfc9f45dbd',
    '8f29390934995bd7bc6988856a30db44cbd8c86f19c33f98ce67d36d37f69ce1',
    'b23f95ec224a7965d4a43ed6a92333cf7a082bd9ac0d678f1160a5412c0dec1f'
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

for ($i = 1; $i -le 32; $i++) {
    $name = 'portrait-collection.zip.part{0:D2}' -f $i
    $part = Join-Path $cache $name
    $expectedHash = $hashes[$i - 1]
    if (Test-Path -LiteralPath $part) {
        if ((Get-FileHash -LiteralPath $part -Algorithm SHA256).Hash -eq $expectedHash) {
            Write-Host "Part $i of 32 already verified; skipping."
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
            Write-Host "Downloading part $i of 32 (attempt $attempt of 4)..."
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
            $expectedSize = if ($i -lt 32) { 25165824 } else { 21170334 }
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
        for ($i = 1; $i -le 32; $i++) {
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
