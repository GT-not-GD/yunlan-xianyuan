# upload-parts.ps1 - 批量把分卷文件自动推进 GitHub 仓库 (增量/分批/断点续传)
# 用法: 双击 run-upload.bat 按提示输入
#   或命令行: powershell -NoProfile -ExecutionPolicy Bypass -File upload-parts.ps1 "源文件夹" "仓库地址"
# 重要: 请从 GitHub 页面用 Raw 按钮下载本文件, 不要复制粘贴文本(会损坏文件)

$Source = ""
$RepoUrl = ""
$Repo = ""
$Batch = 10
$DestDir = "parts"
if ($args.Count -ge 1 -and $args[0]) { $Source = $args[0] }
if ($args.Count -ge 2 -and $args[1]) { $RepoUrl = $args[1] }
if ($args.Count -ge 3 -and $args[2]) { $Repo = $args[2] }

$ErrorActionPreference = "Stop"

function Ask($prompt, $default) {
    $hint = if ($default) { " [$default]" } else { "" }
    $v = Read-Host "$prompt$hint"
    if ([string]::IsNullOrWhiteSpace($v)) { return $default }
    $v = $v.Trim().Trim('"').Trim("'").Trim()
    if (-not $v) { return $default }
    return $v
}

# ---------- 交互补齐参数 ----------
if (-not $Source) { $Source = Ask "分卷文件所在文件夹(直接回车取消)" "" }
if (-not $Source) { Write-Host "未提供源文件夹, 已取消。" -ForegroundColor Yellow; exit 0 }
$Source = $Source.Trim().Trim('"').Trim("'").Trim()
if (-not (Test-Path $Source)) { Write-Host "源文件夹不存在: [$Source]" -ForegroundColor Red; exit 1 }
$Source = (Resolve-Path $Source).Path
if (-not $RepoUrl) { $RepoUrl = Ask "GitHub 仓库地址(如 https://github.com/GT-not-GD/CardCultivation-Backup)" "" }
$RepoUrl = $RepoUrl.Trim().Trim('"').Trim("'").Trim().TrimEnd('/')
if (-not $RepoUrl) { Write-Host "未提供仓库地址, 已取消。" -ForegroundColor Yellow; exit 0 }
if (-not $Repo) {
    $name = ($RepoUrl -replace '\.git$', '') -split '/' | Select-Object -Last 1
    if (-not $name) { $name = "repo" }
    $Repo = ".\$name"
}
$Repo = $Repo.Trim().Trim('"').Trim("'").Trim()
Write-Host "目标仓库: $RepoUrl"
Write-Host "本地文件夹: $Repo"

# ---------- git 检查: PATH 优先, 再扫常见安装位置(含自定义 C:\All\Other\Git) ----------
$GitExe = $null
$g = Get-Command git -ErrorAction SilentlyContinue
if ($g) { $GitExe = $g.Source }
if (-not $GitExe) {
    foreach ($c in @("C:\All\Other\Git\cmd\git.exe",
                     "C:\All\Other\Git\bin\git.exe",
                     "$env:ProgramFiles\Git\cmd\git.exe",
                     "${env:ProgramFiles(x86)}\Git\cmd\git.exe",
                     "$env:LOCALAPPDATA\Programs\Git\cmd\git.exe")) {
        if ($c -and (Test-Path $c)) { $GitExe = $c; break }
    }
}
if (-not $GitExe) {
    $hit = Get-ChildItem "C:\All\Other\Git" -Recurse -Depth 3 -Filter git.exe -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($hit) { $GitExe = $hit.FullName }
}
if (-not $GitExe) {
    Write-Host "未检测到 git.exe (已扫 PATH / C:\All\Other\Git / Program Files)。" -ForegroundColor Red
    Write-Host "请确认安装路径, 或重装 Git for Windows 时勾选 Add to PATH。" -ForegroundColor Red
    exit 1
}
$gitDir = Split-Path $GitExe
if ($env:PATH -notlike "*$gitDir*") { $env:PATH = "$gitDir;$env:PATH" }
Write-Host "git: $GitExe"

# ---------- 仓库: 存在则用, 不存在则自动克隆 ----------
if (-not (Test-Path (Join-Path $Repo ".git"))) {
    Write-Host "本地没有仓库, 自动克隆 -> $Repo ..."
    git clone "$RepoUrl" "$Repo"
    if ($LASTEXITCODE -ne 0) {
        Write-Host "克隆失败。若仓库还没创建: 先去 GitHub 网页新建仓库 $RepoUrl (空仓即可), 再重跑本脚本。" -ForegroundColor Red
        exit 1
    }
}
$Repo = (Resolve-Path $Repo).Path
Set-Location $Repo
Write-Host "仓库: $Repo"
# 清理旧版 bug 产生的嵌套同名目录(仓库根\仓库名\parts), 只在含 parts 时才删
$nested = Join-Path $Repo (Split-Path $Repo -Leaf)
if (Test-Path (Join-Path $nested $DestDir)) {
    Write-Host "清理嵌套残留: $nested"
    Remove-Item -Recurse -Force $nested
}

# 首次 push 会弹出 Git Credential Manager 登录窗, 输一次 GitHub 账号 + PAT 即可记住
if (-not (git config user.name))  { git config user.name  "parts-uploader" }
if (-not (git config user.email)) { git config user.email "parts-uploader@localhost" }
# 与远端同步: 空仓/离线直接跳过; 同步失败不影响上传(增量靠 ls-tree 比对)
$remoteRefs = (git ls-remote origin) -join "`n"
if ($LASTEXITCODE -eq 0 -and $remoteRefs.Trim()) {
    $eapBak = $ErrorActionPreference
    $ErrorActionPreference = "Continue"
    git pull --ff-only 2>&1 | Out-Null
    $ErrorActionPreference = $eapBak
}

# ---------- 收集待传文件(增量: 同路径同大小 = 已传过) ----------
$srcRoot = $Source.TrimEnd('\')
$files = Get-ChildItem -Path $srcRoot -File -Recurse | Sort-Object FullName
if ($files.Count -eq 0) { Write-Host "源文件夹里没有文件。"; exit 0 }

$tracked = @{}
$hasHead = git rev-parse --verify --quiet HEAD
if ($LASTEXITCODE -eq 0) {
    git ls-tree -r -l HEAD | ForEach-Object {
        if ($_ -match '^\S+ blob [0-9a-f]+ +(\d+)\t(.+)$') {
            $tracked[$Matches[2]] = [long]$Matches[1]
        }
    }
}

$pending = @()
foreach ($f in $files) {
    $rel = $f.FullName.Substring($srcRoot.Length).TrimStart('\') -replace '\\', '/'
    $dest = "$DestDir/$rel"
    $have = $tracked[$dest]
    if ($null -ne $have -and $have -eq $f.Length) { continue }
    $pending += [pscustomobject]@{ Src = $f.FullName; Dest = $dest; Size = $f.Length }
}

$total = $pending.Count
if ($total -eq 0) { Write-Host "全部文件都已在仓库中, 无需上传。" -ForegroundColor Green; exit 0 }
$gbs = ($pending | Measure-Object -Property Size -Sum).Sum / 1GB
Write-Host ("待上传 {0} 个文件, 合计 {1:N2} GB, 每批 {2} 个" -f $total, $gbs, $Batch) -ForegroundColor Cyan
if ($gbs -gt 4.5) {
    Write-Host "警告: 总量接近 GitHub 单仓库 5GB 硬限, 可能推到一半被拒。建议分仓或只传部分。" -ForegroundColor Yellow
}

# ---------- 分批: 复制 -> 提交 -> 推送(带重试) ----------
$i = 0
while ($i -lt $total) {
    $end = [Math]::Min($i + $Batch, $total) - 1
    $chunk = $pending[$i..$end]
    foreach ($f in $chunk) {
        $target = Join-Path $Repo ($f.Dest -replace '/', [IO.Path]::DirectorySeparatorChar)
        $dir = Split-Path $target -Parent
        if (-not (Test-Path $dir)) { New-Item -ItemType Directory -Force -Path $dir | Out-Null }
        Copy-Item $f.Src $target -Force
        $script:i++
        Write-Host ("  [{0}/{1}] {2}  ({3:N1} MB)" -f $script:i, $total, $f.Dest, ($f.Size / 1MB))
    }

    git add -A -- "$DestDir"
    if ($LASTEXITCODE -ne 0) { Write-Host "git add 失败" -ForegroundColor Red; exit 1 }
    git commit -q -m "upload parts: batch $([int][Math]::Ceiling($i / $Batch))"
    if ($LASTEXITCODE -ne 0) {
        Write-Host "git commit 失败(通常是身份未配置或无变更)" -ForegroundColor Red
        exit 1
    }

    $ok = $false
    for ($r = 1; $r -le 5; $r++) {
        git push origin HEAD
        if ($LASTEXITCODE -eq 0) { $ok = $true; break }
        Write-Host ("  push 失败, {0} 秒后重试 ({1}/5)..." -f (10 * $r), $r) -ForegroundColor Yellow
        Start-Sleep -Seconds (10 * $r)
    }
    if (-not $ok) {
        Write-Host "连续 5 次推送失败。进度已保存在本地仓库, 网络恢复后重跑本脚本即可从断点续传。" -ForegroundColor Red
        exit 1
    }
    Write-Host ("  已推送第 {0} 批" -f [int][Math]::Ceiling($i / $Batch)) -ForegroundColor Green
}

Write-Host "全部完成: $total 个文件已推送到 GitHub 仓库。" -ForegroundColor Green
