# Download only the verified four-character ZIP from the private GitHub repository.
# Windows PowerShell 5.1+, GitHub CLI, and a logged-in account with repository access are required.
$ErrorActionPreference = 'Stop'
$expected = 'C92EA0D788336C69B54944F35807BF8DAB87D088332B27DCB44D4D470BE482B8'
# Git blob IDs pin the exact published parts. The blob API returns base64 text,
# avoiding GitHub CLI's Windows text-transform errors on arbitrary binary data.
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
            $endpoint = 'repos/GT-not-GD/yunlan-xianyuan/git/blobs/' + $blobs[$i - 1]
            Write-Host "Downloading part $i of 13..."
            $info = New-Object System.Diagnostics.ProcessStartInfo
            $info.FileName = $gh.Source
            $info.Arguments = 'api "' + $endpoint + '" --jq .content'
            $info.UseShellExecute = $false
            $info.CreateNoWindow = $true
            $info.RedirectStandardOutput = $true
            $info.RedirectStandardError = $true
            $process = New-Object System.Diagnostics.Process
            $process.StartInfo = $info
            try {
                if (-not $process.Start()) { throw "Could not start GitHub CLI for $name" }
                $stderrTask = $process.StandardError.ReadToEndAsync()
                # The API's base64 response is ASCII, so it is safe to read as
                # text on Windows. FromBase64String accepts embedded newlines.
                $encoded = $process.StandardOutput.ReadToEnd()
                $process.WaitForExit()
                $stderrText = $stderrTask.GetAwaiter().GetResult()
                if ($process.ExitCode -ne 0) { throw "Download failed for $name. $stderrText" }
                $bytes = [Convert]::FromBase64String($encoded)
                $expectedPartSize = if ($i -lt 13) { 25165824 } else { 3492064 }
                if ($bytes.Length -ne $expectedPartSize) { throw "Unexpected size for $name." }
                $output.Write($bytes, 0, $bytes.Length)
                $encoded = $null
                $bytes = $null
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
