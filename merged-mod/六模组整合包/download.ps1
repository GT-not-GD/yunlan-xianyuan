# Windows PowerShell 5.1+; requires GitHub CLI signed in with repository access.
# Each verified part is kept on the Desktop, so interrupted downloads can resume.
$ErrorActionPreference = 'Stop'
$expectedZip = 'A0FFB44611C6081E09463FC5DB84692F8636B9A048724434C62C57668CF51760'
$blobs = @(
    'b250a01f34eb5435e0b8c6b683f682d50c738ec6',
    'fdaaac1976fb62387a9b0fa272de86ecdb0677d7',
    'adaaac41f50ae8d14f596f4b63e01411f04a29fe',
    'd031d7a2f5a5698c610c358c1318ad034e695fca',
    '749939203575bc0c942bbc548d02a1fc5d52f7a6',
    'ab1beafa28981c33a1c67b3e0e55dda68e50d110',
    '88f4cb68693d00000a3cdf494ba4dee54e337fe2',
    '2f751c14d06836ca0f8fc15fe37b7a6bd05f02f1',
    '900648021977672202c6040796976e0aaa704e4b',
    '35c7a1f7314e7f096526bb40a0771dfa2ff9e927',
    '5a527f232b7e0d891a1c5feaee08df19ea925af7',
    'c3ed6550d54db61a4cc686dc17cfc688c8727700',
    '35298fb2f24d7240e88b83ce788f30a3d9572b72',
    '08073a3c967d6323947c9c32d918ec43c3be7652',
    '4c2e1188cda9ac6c7dfbdc2488464b475e2d4abd',
    '87b95b0cf7b5b61c4973d8d53024cb64f53749fc',
    'b70ee8238b19503dcc7c928e7bd49b500e76c620',
    'a58213a4a0bb0c374be148d71912a24c0a56ac73',
    'f99210898d903c2ef5b467eeffe99bd18c186d90',
    '5fe01161b2cb23caf85c38b9c1fa1ffb691afbfe',
    '3f49a719546ba9ee44e8df379791f4c83ad0fb72',
    '3676f7e1ab38e63304613702151c0b12542121ba',
    '08277f6461465d360d4cf437821a25ae1456d983',
    '25c6b9a19df2570e6a6cadfab1433959f27c96c8',
    '086bedfdbd6d147f7fba0870d03b8f2db3f771e0',
    '3caa33f9be4b3e393107c3275645027b7b1edc51',
    '7ccf1a04356af79b37815165b8557ae1b87e1259',
    '9d39b726812aaf3f9f329ba560c98d5f9a204132',
    'afd0b907274219bba2f396b56a59a7da10e7560b'
)
$hashes = @(
    'da4122b845e2b5c46cb50373e0c932005ff1037d4dfa6be2a524cb58823d5fc3',
    'ccb7b53eb915cd566db2621472d9f97da686ea4a12cf637c2b6d69d6ab798058',
    '028b596c62852a91933d028dfc2c539496e5c7e9fe01b40440246b3cbd963d4a',
    '2f95eda6a7754b9e519488110be02122ca914d98929c519f0b81693d9e6de763',
    '99e3bf6daf363c072bf7fe41ffabed838717e9a372003abbd81a22413f31995d',
    '1866a495a36241b3f4b10138f6c5591cec296d22e3a27ed1833dedeace7b2419',
    'bff1a471f65e8d0d43b9b91d7994d2e1997b721458f0ccb160cb415085e48d77',
    '9d8c382eb75fe5c67fb6698befc4a4488836997786624be2cf5a3eaa2b17a6c8',
    '694bad22c875af52c809f9244c1156dfd6135a56e1d04834102d3fe9bd280c82',
    '8ad303e3a7d2cae241c033d70231cb448966deb6e6f018510b487629aff35642',
    '77061692123aa9740e24144d362c933b544bcfe0312c98761306d3ac1cf1287c',
    '943f5cfceea1bff4cd26586b989962e04f38632af7f1be4b8e0e8656747488db',
    '8acc0c709c8f60436cd61f4b8293b5622c3e10331b7c4f402687e6cf32331c9e',
    '28018b95d90524cb93cea2d30785a797a3d5daded48d4b5cd19a2bd05737bf88',
    '1eee94419ac9a1e07f8f4273994565cbf9d41c3445b331056ee0fe417ab3903e',
    'b1a10be4d2e0b23cecd76fdbe575ca29ca893cbbabb7f626579aad1d765ae654',
    'fdec69a05f41bd70eeb93493f1106c2e0df129d5ff96a3c0faf3a18e6616025d',
    'db5e055feb5e67ea65db54635072ef600608a5ad2041712a5ed7846a343ed861',
    '52404796062963abc3f072d97a17981ddc8da4fb112c9a3de9d3bde62145cc91',
    'af0e81d435cbe9c2a3d80514e1f226f44a657256018f81c7ec3bd90c2d5f9f6d',
    'bbb20981655ccfe3e5d07dacc3b3d434df16a1b3e2f1bd0fc6a0c7d7a1657f23',
    'f64e050ebd5630fb1b4e2436efe1429683daa2d50669129b7d61ab3fc761baaa',
    'a4b106bd451ae492b16c008a810f1382eea0976391ca2d6f5c7b036095003b72',
    '9da9745ae408b15d8ceca593079529969675da96def4e484e75420289fdf3a4b',
    'dad09e5798b6e3866235a89704bd94e72a649603d84b12e5f5c4108e24ed3a6d',
    '89a992b62326163356c501e6f92447fbf7d71d99ae5b6dcac78dd00eed63a710',
    'd80444fc86377727dcc3b3774234f5b776e0a61853bc4cfebf2923640f1b81c5',
    'fcaa34f7aba6221027043c1e8f7c61ebfbc81d2315b5ff819edff1b52994c70e',
    'c32272483d88aa896afcf64b1801706a91761e4499e8a1ae68e8f033b1192d7f'
)
$gh = Get-Command gh -CommandType Application -ErrorAction SilentlyContinue
if (-not $gh) { throw 'GitHub CLI (gh) is required. Install it and sign in to an account with repository access.' }
& $gh.Source auth status --hostname github.com
if ($LASTEXITCODE -ne 0) { throw 'GitHub CLI is not signed in. Run gh auth login on this computer first.' }
$desktop = [Environment]::GetFolderPath('Desktop')
if (-not $desktop -or -not (Test-Path -LiteralPath $desktop -PathType Container)) { throw 'Desktop folder not found.' }
$target = Join-Path $desktop 'six-mods.zip'
$cache = Join-Path $desktop 'six-mods-download-parts'
if (Test-Path -LiteralPath $target) { throw 'six-mods.zip already exists on the Desktop. Move or rename it first.' }
[void][System.IO.Directory]::CreateDirectory($cache)

for ($i = 1; $i -le 29; $i++) {
    $name = 'six-mods.zip.part{0:D2}' -f $i
    $part = Join-Path $cache $name
    $expectedHash = $hashes[$i - 1]
    if (Test-Path -LiteralPath $part) {
        if ((Get-FileHash -LiteralPath $part -Algorithm SHA256).Hash -eq $expectedHash) {
            Write-Host "Part $i of 29 already verified; skipping."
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
            Write-Host "Downloading part $i of 29 (attempt $attempt of 4)..."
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
            $expectedSize = if ($i -lt 29) { 25165824 } else { 15802860 }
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
        for ($i = 1; $i -le 29; $i++) {
            $part = Join-Path $cache ('six-mods.zip.part{0:D2}' -f $i)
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
