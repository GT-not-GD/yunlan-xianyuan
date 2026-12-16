# Windows PowerShell 5.1+; download only this ZIP via an authenticated GitHub CLI.
$ErrorActionPreference = 'Stop'
$expected = 'D9E5758046E96D0A5EA609A0CDD4F03900723410A5CA54B86859B08A99FBD390'
$endpoint = 'repos/GT-not-GD/yunlan-xianyuan/git/blobs/b48d655ca4b860e974d66e776070f47667943e11'
$gh = Get-Command gh -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
if (-not $gh) { throw 'GitHub CLI (gh) is required. Install it and sign in first.' }
& $gh.Source auth status --hostname github.com
if ($LASTEXITCODE -ne 0) { throw 'Run gh auth login using an account with access to the repository.' }
$desktop = [Environment]::GetFolderPath('Desktop')
if (-not $desktop -or -not (Test-Path -LiteralPath $desktop -PathType Container)) { throw 'Desktop folder not found.' }
$target = Join-Path $desktop 'function-collection.zip'
if (Test-Path -LiteralPath $target) { throw 'function-collection.zip already exists on the Desktop. Move or rename it first.' }
$partial = Join-Path $desktop ('function-collection-' + [guid]::NewGuid().ToString('N') + '.tmp')
try {
    $ok = $false
    for ($attempt = 1; $attempt -le 4; $attempt++) {
        $process = $null
        try {
            Write-Host "Downloading ZIP (attempt $attempt of 4)..."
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
            if ($bytes.Length -ne 2801336) { throw 'Unexpected ZIP size.' }
            [IO.File]::WriteAllBytes($partial, $bytes)
            if ((Get-FileHash -LiteralPath $partial -Algorithm SHA256).Hash -ne $expected) { throw 'ZIP checksum mismatch.' }
            $ok = $true
            break
        } catch {
            Write-Warning "Attempt $attempt failed: $($_.Exception.Message)"
            if ($attempt -lt 4) { Start-Sleep -Seconds (3 * [Math]::Pow(2, $attempt - 1)) }
        } finally {
            if ($process) { $process.Dispose() }
            $bytes = $null; $encoded = $null
        }
    }
    if (-not $ok) { throw 'Download failed after four attempts. You can run this script again.' }
    # File.Move fails rather than overwriting if the target appeared meanwhile.
    [IO.File]::Move($partial, $target)
    Write-Host "Download complete and verified: $target"
} finally {
    if (Test-Path -LiteralPath $partial) { Remove-Item -LiteralPath $partial -Force }
}
