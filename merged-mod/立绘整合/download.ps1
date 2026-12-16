# Windows PowerShell 5.1+; requires GitHub CLI signed in with repository access.
# Each verified part is kept on the Desktop, so interrupted downloads can resume.
$ErrorActionPreference = 'Stop'
$expectedZip = 'DA8E365388501D999986D9E6AB8E67699D442EE44803BED60F6E6357A97D47CC'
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
    '3e54eb3e7714a83665f5a2a1982782601777711f',
    '4c35c9df3cb035940e24e8b62888295fb4efd52b',
    '4b0421b3d90aba9b713a8fcd4183dfbe24cd5220',
    'd440cec83be14d96300002c8a5580aab34592070',
    'ca5c58e13d62369a5a1370e02e3d57ac4932d178',
    'b61af6d928fbf9251d554fb4acfec9e29836fda7',
    'e9dd3b5c3b55ead49cd775f5b7a278ca54b6a6a8',
    '3e9ada733f5f9d2156ed8ed9fb6a7e7e5d0d196b',
    '0da509fb882d1336719b92e435d7b23b93cb6c3c',
    'cb6319b0b41b5c570120425042fa642d66254adc',
    'a4a4982cfb1d43d364010eae1527373287c36b49',
    'd6be6235b7a24ea272ad4fca6ede070219bcb916',
    '87ac3460a1a7e016be17f17e63a47749a846399e',
    'f0cf70858bb280e35a8e625f5460338cc2832bc1'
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
    '0bf7d227b89ad9e22ab016deb78a8d46bf3769b64a285c49fc249591bc58eed4',
    '87d5e779fe0a7613658a4483d49d89567d282a5b0ae5f52ab76f460fc6f47922',
    'e94b52859f6a7671d7acbbe35af8d1caa50961fcf127ed2a02751a7e0e2afdd7',
    '03d9079db6252e6c8b4060200f0fdf46b95b6153b5e7b59bd42f87ac463baa5e',
    'c3f42c081935f25a7047be7c90614561e842701e1d8aecf5e61f17ef34a19b7b',
    '5bf4bb21f0a4bdb2d1cd6ac44c0ef39dc98b5c35dec1e71cbdc758c4c8182769',
    'c93c61c6496320b97ef1713d0227097d2a3377b8403022bfc0dc4e2a625f4f39',
    'edaa412af6e7e3b0f87fc933d212c545c0ea72cc2ca96a563303aff4d6bb5f78',
    '270d22a4688d23d5a42c269e05f4777cb04b31c025b5ea2fcc46d76c15a8bf48',
    '927b2af30d36b883f1269b94a718f4629c5985ec57d6d5cc651ca6283f96b7e1',
    '6427232a917749f505d3fc705af5266e0312ed077d59faea9af495f3009f08e6',
    'bafad5bab5d13be694df7adf853b40afa604a7c0896f99b9f103d9b71d90c23f',
    'cabe04ade905dfbfd1f285673d2a6f4177d443a99d0b61409777174ea1f5438a',
    '60a880a5b5b9129db0c525f97ac8a2e746b2d7235d9a806e78dca48de96daa7f'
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
            $expectedSize = if ($i -lt 29) { 25165824 } else { 15652053 }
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
