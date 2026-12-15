# Download only the verified four-character ZIP from the private GitHub repository.
# Windows PowerShell 5.1+, GitHub CLI, and a logged-in account with repository access are required.
$ErrorActionPreference = 'Stop'
$expected = 'C92EA0D788336C69B54944F35807BF8DAB87D088332B27DCB44D4D470BE482B8'
$commit = '59074565826ca5136e014a6883b3e3fb18f5c3dc'
$folder = '%E5%9B%9B%E8%A7%92%E8%89%B2%E5%90%88%E5%B9%B6%E5%8C%85'
$gh = Get-Command gh -CommandType Application -ErrorAction SilentlyContinue
if (-not $gh) { throw 'GitHub CLI (gh) is required. Install it and sign in to an account with repository access.' }
& $gh.Source auth status --hostname github.com
if ($LASTEXITCODE -ne 0) { throw 'GitHub CLI is not signed in. Run gh auth login on this computer first.' }

$desktop = [Environment]::GetFolderPath('Desktop')
if (-not $desktop -or -not (Test-Path -LiteralPath $desktop -PathType Container)) { throw 'Desktop folder not found.' }
$target = Join-Path $desktop 'four-characters.zip'
$partial = Join-Path $desktop 'four-characters.zip.downloading'
if ((Test-Path -LiteralPath $target) -or (Test-Path -LiteralPath $partial)) {
    throw 'four-characters.zip or four-characters.zip.downloading already exists on the Desktop. Move or rename it first.'
}
$created = $false
try {
    $output = [System.IO.File]::Open($partial, [System.IO.FileMode]::CreateNew, [System.IO.FileAccess]::Write, [System.IO.FileShare]::None)
    $created = $true
    try {
        for ($i = 1; $i -le 13; $i++) {
            $name = 'four-characters.zip.part{0:D2}' -f $i
            $endpoint = "repos/GT-not-GD/yunlan-xianyuan/contents/merged-mod/$folder/${name}?ref=$commit"
            Write-Host "Downloading part $i of 13..."
            $info = New-Object System.Diagnostics.ProcessStartInfo
            $info.FileName = $gh.Source
            $info.Arguments = 'api "' + $endpoint + '" -H "Accept: application/vnd.github.raw+json"'
            $info.UseShellExecute = $false
            $info.CreateNoWindow = $true
            $info.RedirectStandardOutput = $true
            $info.RedirectStandardError = $true
            $process = New-Object System.Diagnostics.Process
            $process.StartInfo = $info
            try {
                if (-not $process.Start()) { throw "Could not start GitHub CLI for $name" }
                $stderrTask = $process.StandardError.ReadToEndAsync()
                # Copy raw bytes, not PowerShell's text pipeline.
                $process.StandardOutput.BaseStream.CopyTo($output)
                $process.WaitForExit()
                $stderrText = $stderrTask.GetAwaiter().GetResult()
                if ($process.ExitCode -ne 0) { throw "Download failed for $name. $stderrText" }
            } finally {
                $process.Dispose()
            }
        }
    } finally {
        $output.Dispose()
    }
    Write-Host 'Checking SHA-256...'
    $actual = (Get-FileHash -LiteralPath $partial -Algorithm SHA256).Hash
    if ($actual -ne $expected) { throw 'Checksum mismatch. The archive was not installed.' }
    Move-Item -LiteralPath $partial -Destination $target
    $created = $false
    Write-Host "Download complete and verified: $target"
    Write-Host 'Extract the ZIP and put its mod folder in ModExportData.'
} finally {
    if ($created -and (Test-Path -LiteralPath $partial)) { Remove-Item -LiteralPath $partial -Force }
}
