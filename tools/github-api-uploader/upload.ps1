# Windows PowerShell 5.1+: upload files through GitHub's Git database API.
# Does not clone a repository or download existing file contents.
param(
    [string]$Source,
    [string]$Repository,
    [string]$Destination,
    [string]$Branch
)

$ErrorActionPreference = 'Stop'
$utf8 = New-Object System.Text.UTF8Encoding($false)
[Console]::OutputEncoding = $utf8
$OutputEncoding = $utf8
$env:GH_NO_UPDATE_NOTIFIER = '1'
$batchSize = 10
$maxBytes = 50MB

function Ask([string]$Label, [string]$Default = '') {
    $suffix = if ($Default) { " [$Default]" } else { '' }
    $value = Read-Host ($Label + $suffix)
    if ([string]::IsNullOrWhiteSpace($value)) { return $Default }
    return $value.Trim().Trim('"').Trim("'").Trim()
}

function Invoke-GitHub([string]$Method, [string]$Endpoint, [string]$BodyPath = '') {
    $arguments = @('api', '--hostname', 'github.com', '--method', $Method, $Endpoint)
    if ($BodyPath) { $arguments += @('--input', $BodyPath) }
    # GET and blob creation are safe to retry. Never automatically retry a ref update.
    $attempts = if ($Method -eq 'GET' -or ($Method -eq 'POST' -and $Endpoint.EndsWith('/git/blobs'))) { 3 } else { 1 }
    for ($attempt = 1; $attempt -le $attempts; $attempt++) {
        # Native stderr under Windows PowerShell can otherwise become a terminating error.
        $previous = $ErrorActionPreference
        try {
            $ErrorActionPreference = 'Continue'
            $result = @(& $script:ghExe @arguments 2>&1)
            $code = $LASTEXITCODE
        } finally { $ErrorActionPreference = $previous }
        if ($code -eq 0) { break }
        if ($attempt -lt $attempts) {
            Write-Host ("Request failed; retrying in {0} seconds ({1}/{2})..." -f (5 * $attempt), $attempt, $attempts) -ForegroundColor Yellow
            Start-Sleep -Seconds (5 * $attempt)
        }
    }
    if ($code -ne 0) {
        $message = ($result | ForEach-Object { $_.ToString() }) -join "`n"
        throw "GitHub request failed ($Method $Endpoint):`n$message"
    }
    $json = ($result | ForEach-Object { $_.ToString() }) -join "`n"
    if ([string]::IsNullOrWhiteSpace($json)) { throw "GitHub returned an empty response for $Endpoint" }
    try { return ($json | ConvertFrom-Json) }
    catch { throw "GitHub returned an invalid response for $Endpoint. No further changes were attempted." }
}

function Send-Json([string]$Method, [string]$Endpoint, $Object) {
    $temp = Join-Path ([IO.Path]::GetTempPath()) ('github-upload-' + [guid]::NewGuid().ToString('N') + '.json')
    try {
        $json = ConvertTo-Json -InputObject $Object -Compress -Depth 20
        [IO.File]::WriteAllText($temp, $json, $script:utf8)
        return Invoke-GitHub $Method $Endpoint $temp
    } finally {
        if (Test-Path -LiteralPath $temp) { Remove-Item -LiteralPath $temp -Force -ErrorAction SilentlyContinue }
    }
}

function Normalize-Relative([string]$Value, [bool]$AllowEmpty = $false) {
    $v = $Value.Trim().Replace('\', '/').Trim('/')
    if (-not $v) {
        if ($AllowEmpty) { return '' }
        throw 'Empty relative path is not allowed.'
    }
    foreach ($segment in ($v -split '/')) {
        if (-not $segment -or $segment -eq '.' -or $segment -eq '..' -or
            $segment -ieq '.git' -or $segment.IndexOfAny([char[]]":`0`r`n") -ge 0) {
            throw "Invalid path component in: $Value"
        }
    }
    return $v
}

function Get-BranchState {
    # Only Git metadata and paths are fetched. No GET /git/blobs calls are made.
    $reference = Invoke-GitHub 'GET' "$script:api/git/ref/heads/$script:Branch"
    $head = [string]$reference.object.sha
    if ($head -notmatch '^[0-9a-f]{40}$') { throw 'The branch does not resolve to a valid Git commit.' }
    $commit = Invoke-GitHub 'GET' "$script:api/git/commits/$head"
    $tree = [string]$commit.tree.sha
    if ($tree -notmatch '^[0-9a-f]{40}$') { throw 'Invalid root tree returned by GitHub.' }
    $listing = Invoke-GitHub 'GET' "$script:api/git/trees/${tree}?recursive=1"
    if ($listing.truncated) { throw 'The repository tree is too large for the API listing. Stopping rather than risking an overwrite.' }
    $existing = New-Object 'System.Collections.Generic.Dictionary[string,string]' ([StringComparer]::Ordinal)
    foreach ($entry in $listing.tree) {
        $existing[[string]$entry.path] = [string]$entry.type
    }
    return @{ Head = $head; Tree = $tree; Existing = $existing }
}

try {
    $command = Get-Command gh -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
    if (-not $command) { throw 'GitHub CLI (gh) was not found. Install GitHub CLI and run gh auth login first.' }
    $script:ghExe = $command.Source
    & $script:ghExe auth status --hostname github.com
    if ($LASTEXITCODE -ne 0) { throw 'GitHub CLI is not signed in. Run gh auth login first.' }

    if (-not $Source) { $Source = Ask 'Source folder (Enter to cancel)' }
    if (-not $Source) { Write-Host 'Cancelled.'; exit 0 }
    if (-not (Test-Path -LiteralPath $Source -PathType Container)) { throw "Source folder not found: $Source" }
    $root = (Resolve-Path -LiteralPath $Source).ProviderPath.TrimEnd('\', '/')

    if (-not $Repository) { $Repository = Ask 'GitHub repository (OWNER/REPO or https://github.com/OWNER/REPO)' }
    $Repository = $Repository.Trim().TrimEnd('/')
    if ($Repository -match '^https://github\.com/([^/?#]+)/([^/?#]+)(?:/(?:tree|blob|releases)(?:/[^?#]*)?)?(?:[?#].*)?$') {
        $Repository = $Matches[1] + '/' + $Matches[2]
        Write-Host 'Repository URL recognized; branch and destination are selected separately.'
    }
    $Repository = $Repository -replace '\.git$', ''
    if ($Repository -notmatch '^[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+$') { throw 'Enter OWNER/REPO or a GitHub repository, tree, or blob URL.' }
    $script:api = 'repos/' + $Repository

    if (-not $Destination) { $Destination = Ask 'Destination folder in repo (example: reference-mods/name)' (Split-Path -Leaf $root) }
    $Destination = Normalize-Relative $Destination
    if (-not $Branch) { $Branch = Ask 'Existing target branch' 'main' }
    # Disallow URL metacharacters and invalid or ambiguous Git ref components.
    if ($Branch -notmatch '^[A-Za-z0-9_.\-/]+$' -or $Branch.StartsWith('/') -or $Branch.EndsWith('/') -or
        $Branch.Contains('..') -or $Branch.Contains('//') -or $Branch.EndsWith('.') -or
        $Branch -match '(^|/)\.' -or $Branch -match '(\.lock)(/|$)') { throw 'Invalid or unsupported branch name.' }
    $script:Branch = $Branch

    # Explicit traversal rejects reparse points before entering them.
    $sourceItem = Get-Item -LiteralPath $root -Force
    if (($sourceItem.Attributes -band [IO.FileAttributes]::ReparsePoint) -ne 0) { throw "Source is a junction or symlink: $root" }
    $todo = New-Object 'System.Collections.Generic.Queue[string]'
    $todo.Enqueue($root)
    $paths = New-Object 'System.Collections.Generic.List[object]'
    while ($todo.Count -gt 0) {
        $folder = $todo.Dequeue()
        foreach ($item in @(Get-ChildItem -LiteralPath $folder -Force)) {
            if (($item.Attributes -band [IO.FileAttributes]::ReparsePoint) -ne 0) { throw "Junction or symlink not supported: $($item.FullName)" }
            if ($item.PSIsContainer) { $todo.Enqueue($item.FullName) }
            else { $paths.Add($item) }
        }
    }
    if ($paths.Count -eq 0) { Write-Host 'No files found; nothing to upload.'; exit 0 }
    $files = @()
    foreach ($file in @($paths | Sort-Object FullName)) {
        if ($file.Length -gt $maxBytes) { throw "File exceeds the 50 MiB safety limit; split it into smaller parts first: $($file.FullName)" }
        $relative = Normalize-Relative ($file.FullName.Substring($root.Length).TrimStart('\', '/'))
        $files += [pscustomobject]@{ Source = $file.FullName; Path = ($Destination + '/' + $relative); Size = $file.Length }
    }

    Write-Host "`nRepository: $Repository"
    Write-Host "Branch:     $Branch"
    Write-Host "Destination: $Destination"
    Write-Host ("Local files: {0}; total: {1:N1} MiB" -f $files.Count, (($files | Measure-Object Size -Sum).Sum / 1MB))
    Write-Host 'Existing paths are SKIPPED without comparing content. Nothing is deleted or overwritten.'
    Write-Host 'Remote branch, commit and tree metadata will be read; old file contents are not downloaded.'
    $confirmation = (Read-Host 'Press Enter or type UPLOAD to continue; type anything else to cancel').Trim()
    if ($confirmation -and $confirmation -ine 'UPLOAD' -and $confirmation -ine 'UPLAOD') { Write-Host 'Cancelled.'; exit 0 }

    $uploaded = 0; $skipped = 0
    for ($offset = 0; $offset -lt $files.Count; $offset += $batchSize) {
        $end = [Math]::Min($offset + $batchSize, $files.Count) - 1
        $chunk = @($files[$offset..$end])
        $state = Get-BranchState
        $pending = New-Object 'System.Collections.Generic.List[object]'
        foreach ($f in $chunk) {
            if ($state.Existing.ContainsKey($f.Path)) {
                Write-Host "Skip existing path (content not compared): $($f.Path)" -ForegroundColor Yellow
                $skipped++
                continue
            }
            $segments = $f.Path -split '/'
            for ($i = 1; $i -lt $segments.Length; $i++) {
                $ancestor = ($segments[0..($i - 1)] -join '/')
                if ($state.Existing.ContainsKey($ancestor) -and $state.Existing[$ancestor] -ne 'tree') {
                    throw "Cannot upload: an ancestor is not a directory: $ancestor"
                }
            }
            $pending.Add($f)
        }
        if ($pending.Count -eq 0) { continue }
        $entries = New-Object 'System.Collections.Generic.List[object]'
        foreach ($f in $pending) {
            Write-Host ("Uploading {0} ({1:N1} MiB)..." -f $f.Path, ($f.Size / 1MB))
            $bytes = [IO.File]::ReadAllBytes($f.Source)
            if ($bytes.Length -ne $f.Size) { throw "File size changed while reading: $($f.Source). Retry after the source is stable." }
            $encoded = [Convert]::ToBase64String($bytes)
            $bytes = $null
            try { $blob = Send-Json 'POST' "$api/git/blobs" @{ encoding = 'base64'; content = $encoded } }
            finally { $encoded = $null }
            if ([string]$blob.sha -notmatch '^[0-9a-f]{40}$') { throw 'Invalid blob response from GitHub.' }
            $entries.Add(@{ path = $f.Path; mode = '100644'; type = 'blob'; sha = [string]$blob.sha })
        }
        $newTree = Send-Json 'POST' "$api/git/trees" @{ base_tree = $state.Tree; tree = @($entries.ToArray()) }
        if ([string]$newTree.sha -notmatch '^[0-9a-f]{40}$') { throw 'Invalid tree response from GitHub.' }
        $commit = Send-Json 'POST' "$api/git/commits" @{
            message = ('Upload files: batch ' + ([int][Math]::Floor($offset / $batchSize) + 1))
            tree = [string]$newTree.sha
            parents = @($state.Head)
        }
        if ([string]$commit.sha -notmatch '^[0-9a-f]{40}$') { throw 'Invalid commit response from GitHub.' }
        # force=false prevents overwriting changes made after we read the branch.
        $updated = Send-Json 'PATCH' "$api/git/refs/heads/$Branch" @{ sha = [string]$commit.sha; force = $false }
        if ([string]$updated.object.sha -ne [string]$commit.sha) { throw 'Branch response did not match the new commit.' }
        $uploaded += $pending.Count
        Write-Host ("Batch committed: {0} files; commit {1}" -f $pending.Count, $commit.sha) -ForegroundColor Green
    }
    Write-Host "`nDone. Uploaded: $uploaded; skipped existing paths: $skipped."
    Write-Host 'Skipped paths were not compared with local file contents.'
    exit 0
} catch {
    Write-Host "`nERROR: $($_.Exception.Message)" -ForegroundColor Red
    Write-Host 'Already committed batches remain on GitHub. Rerun to skip their paths and continue.'
    Write-Host 'If the branch changed concurrently or is protected, resolve that first; no force update was used.'
    exit 1
}
