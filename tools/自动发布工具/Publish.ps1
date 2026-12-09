#requires -Version 5.1
param(
    [switch]$SelfTest,
    [switch]$UiTest
)

# EplStudio 一键发布工具
# 目标：使用者不需要懂 git / GitHub Actions，只需填令牌、版本号、更新说明。
# 首次设置：验证令牌 -> 创建仓库 -> 初始化本地 git -> 上传源码。
# 发布：写更新说明/版本号 -> 提交 -> 打 tag -> 推送 -> 等待 GitHub Actions 生成 Release。

$ErrorActionPreference = 'Stop'
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12

Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing
Add-Type -AssemblyName System.Security

$script:RepoRoot  = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$script:ConfigDir = Join-Path $env:LOCALAPPDATA 'EplStudio\Publish'
$script:TokenFile = Join-Path $script:ConfigDir 'token.dat'
$script:UpdateJson = Join-Path $script:RepoRoot 'src\EplStudio.App\update.json'
$script:Csproj    = Join-Path $script:RepoRoot 'src\EplStudio.App\EplStudio.App.csproj'
$script:NotesFile = Join-Path $script:RepoRoot 'tools\release-notes-next.md'
$script:GitIgnore = Join-Path $script:RepoRoot '.gitignore'
$script:TokenUrl  = 'https://github.com/settings/tokens/new?scopes=repo,workflow&description=EplStudio-AutoPublish'
$script:SignupUrl = 'https://github.com/signup'
$script:rtLog     = $null
$script:GitExe    = $null

# ------------------------------- 基础工具 -------------------------------

function Find-GitExe {
    $cmd = Get-Command git -ErrorAction SilentlyContinue
    if ($cmd -and $cmd.Source) { return $cmd.Source }
    $candidates = @(
        (Join-Path $env:ProgramFiles 'Git\cmd\git.exe'),
        (Join-Path ${env:ProgramFiles(x86)} 'Git\cmd\git.exe'),
        (Join-Path $env:LOCALAPPDATA 'Programs\Git\cmd\git.exe')
    )
    foreach ($c in $candidates) { if ($c -and (Test-Path -LiteralPath $c)) { return $c } }
    # WorkBuddy 内置 PortableGit（免安装场景）
    try {
        foreach ($drive in (Get-PSDrive -PSProvider FileSystem)) {
            $versions = Join-Path $drive.Root 'Program Files\WorkBuddy\versions'
            if (-not (Test-Path -LiteralPath $versions)) { continue }
            $dirs = Get-ChildItem -LiteralPath $versions -Directory -ErrorAction SilentlyContinue | Sort-Object Name -Descending
            foreach ($d in $dirs) {
                $p = Join-Path $d.FullName 'resources\vendor\PortableGit\cmd\git.exe'
                if (Test-Path -LiteralPath $p) { return $p }
            }
        }
    } catch { }
    return $null
}

$script:GitExe = Find-GitExe

function Write-Utf8NoBom {
    param([string]$Path, [string]$Content)
    $dir = Split-Path -Parent $Path
    if (-not (Test-Path -LiteralPath $dir)) { New-Item -ItemType Directory -Path $dir -Force | Out-Null }
    [IO.File]::WriteAllText($Path, $Content, (New-Object System.Text.UTF8Encoding -ArgumentList $false))
}

function Write-Log {
    param([string]$Text, [ValidateSet('Info', 'Ok', 'Warn', 'Error', 'Git')][string]$Level = 'Info')
    $line = "[$([DateTime]::Now.ToString('HH:mm:ss'))] $Text"
    if ($script:rtLog) {
        $color = switch ($Level) {
            'Ok'    { [System.Drawing.Color]::DarkGreen }
            'Warn'  { [System.Drawing.Color]::DarkOrange }
            'Error' { [System.Drawing.Color]::Firebrick }
            'Git'   { [System.Drawing.Color]::DimGray }
            default { [System.Drawing.Color]::Black }
        }
        try {
            $script:rtLog.SelectionStart  = $script:rtLog.TextLength
            $script:rtLog.SelectionColor = $color
            $script:rtLog.AppendText($line + "`r`n")
            $script:rtLog.ScrollToCaret()
        } catch { }
    }
    Write-Host $line
    [System.Windows.Forms.Application]::DoEvents()
}

function Wait-WithUi {
    param([int]$Seconds)
    $ticks = $Seconds * 2
    for ($i = 0; $i -lt $ticks; $i++) {
        Start-Sleep -Milliseconds 500
        [System.Windows.Forms.Application]::DoEvents()
    }
}

function Save-Token {
    param([string]$Token)
    if (-not (Test-Path -LiteralPath $script:ConfigDir)) { New-Item -ItemType Directory -Path $script:ConfigDir -Force | Out-Null }
    $bytes = [Text.Encoding]::UTF8.GetBytes($Token)
    $protected = [Security.Cryptography.ProtectedData]::Protect($bytes, $null, [Security.Cryptography.DataProtectionScope]::CurrentUser)
    [IO.File]::WriteAllBytes($script:TokenFile, $protected)
}

function Load-Token {
    if (-not (Test-Path -LiteralPath $script:TokenFile)) { return '' }
    try {
        $bytes = [IO.File]::ReadAllBytes($script:TokenFile)
        $plain = [Security.Cryptography.ProtectedData]::Unprotect($bytes, $null, [Security.Cryptography.DataProtectionScope]::CurrentUser)
        return [Text.Encoding]::UTF8.GetString($plain)
    } catch { return '' }
}

function Invoke-GitHubApi {
    param(
        [string]$Method = 'Get',
        [string]$Path,
        [string]$Token,
        [object]$Body,
        [switch]$IgnoreNotFound
    )
    $uri = 'https://api.github.com' + $Path
    $headers = @{
        'Authorization' = "Bearer $Token"
        'Accept'        = 'application/vnd.github+json'
        'User-Agent'    = 'EplStudio-AutoPublish'
    }
    $params = @{ Method = $Method; Uri = $uri; Headers = $headers; UseBasicParsing = $true }
    if ($null -ne $Body) {
        $params.Body = ($Body | ConvertTo-Json -Depth 8 -Compress)
        $params.ContentType = 'application/json'
    }
    try {
        return Invoke-RestMethod @params
    } catch {
        $status = $null
        if ($_.Exception.Response) {
            try { $status = [int]$_.Exception.Response.StatusCode } catch { }
        }
        if ($status -eq 404 -and $IgnoreNotFound) { return $null }
        $hint = ''
        if ($status -eq 401) { $hint = '（令牌无效或已过期，请重新生成）' }
        elseif ($status -eq 403) { $hint = '（令牌权限不足，需勾选 repo 和 workflow；或 API 达到限流）' }
        throw "GitHub 请求失败 [$Method $Path] HTTP $status $hint : $($_.Exception.Message)"
    }
}

function Invoke-Git {
    param([string[]]$Arguments, [switch]$AllowFailure)
    if (-not $script:GitExe) {
        throw '本机没有找到 Git。请先安装 Git for Windows：https://git-scm.com/download/win （安装后重新打开本工具）。'
    }
    $display = ($Arguments | ForEach-Object {
        if ($_ -match '^https://[^@/]+@github\.com') { $_ -replace '^https://[^@/]+@', 'https://***@' } else { $_ }
    }) -join ' '
    Write-Log "git $display" 'Git'
    $oldPrompt = $env:GIT_TERMINAL_PROMPT
    $oldEap = $ErrorActionPreference
    $env:GIT_TERMINAL_PROMPT = '0'
    $ErrorActionPreference = 'Continue'
    try {
        $out = & $script:GitExe @Arguments 2>&1 | Out-String
        $code = $LASTEXITCODE
    } finally {
        $env:GIT_TERMINAL_PROMPT = $oldPrompt
        $ErrorActionPreference = $oldEap
    }
    if ($out.Trim()) { Write-Log $out.Trim() 'Git' }
    if ($code -ne 0 -and -not $AllowFailure) { throw "git 命令失败（退出码 $code）：git $display" }
    return $out
}

# ------------------------------- 纯逻辑函数（可自测） -------------------------------

function Get-VersionFromProject {
    param([string]$Content)
    $m = [regex]::Match($Content, '<Version>\s*(\d+\.\d+\.\d+)\s*</Version>')
    if (-not $m.Success) { throw 'csproj 中找不到 <Version>x.y.z</Version>' }
    return $m.Groups[1].Value
}

function Get-NextVersion {
    param([string]$Version)
    if ($Version -notmatch '^(\d+)\.(\d+)\.(\d+)$') { throw "版本号格式不正确：$Version" }
    return "$($Matches[1]).$($Matches[2]).$([int]$Matches[3] + 1)"
}

function Set-VersionInProject {
    param([string]$Content, [string]$Version)
    if ($Version -notmatch '^\d+\.\d+\.\d+$') { throw "版本号格式不正确：$Version" }
    return [regex]::Replace($Content, '<Version>\s*\d+\.\d+\.\d+\s*</Version>', "<Version>$Version</Version>")
}

function Set-GitHubConfigInJson {
    param([string]$Json, [string]$Owner, [string]$Repo)
    $obj = $Json | ConvertFrom-Json
    if (-not $obj.github) { $obj | Add-Member -NotePropertyName github -NotePropertyValue ([pscustomobject]@{}) }
    $obj.github.owner = $Owner
    $obj.github.repo  = $Repo
    $obj.updateSource = 'github'
    return ($obj | ConvertTo-Json -Depth 10)
}

function Get-GitIgnoreAdditions {
    return @('/artifacts/', '/bin-verify/', '/.workbuddy/', '/.memsearch/', '/session-state/', '*.log', '*.l0g', '/.git.sha1-backup/')
}

function Add-GitIgnoreRules {
    param([string]$Content)
    $result = $Content
    if (-not $result.EndsWith("`n")) { $result += "`r`n" }
    foreach ($rule in (Get-GitIgnoreAdditions)) {
        if ($result -notmatch "(?m)^\s*" + [regex]::Escape($rule) + "\s*$") {
            $result += $rule + "`r`n"
        }
    }
    return $result
}

function New-ReleaseNotesBody {
    param([string]$Version, [string]$Notes)
    $clean = $Notes.Trim()
    if (-not $clean) { $clean = '常规更新，修复若干问题并改进使用体验。' }
    return @"
本次更新（v$Version）

$clean

安装方法：打开 EplStudio → 帮助 → 检查更新，按提示下载并自动安装。
"@
}

# ------------------------------- 业务流程 -------------------------------

function Get-ContextFromUi {
    $token = $script:txtToken.Text.Trim()
    if (-not $token) { $token = Load-Token }
    if (-not $token) { throw '请先粘贴 GitHub 令牌（第 1 步）。' }
    $owner = $script:txtOwner.Text.Trim()
    $repo  = $script:txtRepo.Text.Trim()
    if (-not $repo) { $repo = 'ElpStudio'; $script:txtRepo.Text = $repo }
    if ($script:chkRemember.Checked -and $script:txtToken.Text.Trim()) { Save-Token $token }
    return @{ Token = $token; Owner = $owner; Repo = $repo }
}

function Resolve-Context {
    $ctx = Get-ContextFromUi
    Write-Log '正在验证 GitHub 令牌…'
    $user = Invoke-GitHubApi -Path '/user' -Token $ctx.Token
    if (-not $user.login) { throw '令牌验证失败：未获取到用户名。' }
    if (-not $ctx.Owner) {
        $ctx.Owner = $user.login
        $script:txtOwner.Text = $ctx.Owner
    }
    Write-Log "令牌有效，GitHub 用户：$($user.login)" 'Ok'
    return $ctx
}

function Ensure-RemoteRepo {
    param([hashtable]$Context)
    $path = "/repos/$($Context.Owner)/$($Context.Repo)"
    $repo = Invoke-GitHubApi -Path $path -Token $Context.Token -IgnoreNotFound
    if ($null -ne $repo) {
        Write-Log "仓库已存在：$($repo.html_url)" 'Ok'
        return $repo
    }
    Write-Log "仓库不存在，正在创建 $($Context.Owner)/$($Context.Repo) …"
    $repo = Invoke-GitHubApi -Method Post -Path '/user/repos' -Token $Context.Token -Body @{
        name          = $Context.Repo
        description   = 'EplStudio - 中文 EPL 工业自动化集成开发环境'
        private       = $false
        auto_init     = $false
    }
    Write-Log "仓库创建成功：$($repo.html_url)" 'Ok'
    return $repo
}

function Ensure-LocalGit {
    param([hashtable]$Context, [string]$Login)
    if (-not (Test-Path -LiteralPath (Join-Path $script:RepoRoot '.git'))) {
        Write-Log '本地尚未初始化 Git，正在初始化…'
        Invoke-Git @('init')
    }
    Invoke-Git @('config', 'user.name', $Login) | Out-Null
    Invoke-Git @('config', 'user.email', "$Login@users.noreply.github.com") | Out-Null
    Invoke-Git @('config', 'core.autocrlf', 'false') | Out-Null
    Invoke-Git @('remote', 'remove', 'origin') -AllowFailure | Out-Null
    $originUrl = "https://github.com/$($Context.Owner)/$($Context.Repo).git"
    Invoke-Git @('remote', 'add', 'origin', $originUrl) | Out-Null

    # GitHub 仓库可能使用 SHA-256 对象格式；本地默认 SHA-1 会报 mismatched algorithms。
    $probe = Invoke-Git @('ls-remote', 'origin', 'HEAD') -AllowFailure
    if ($probe -match 'mismatched algorithms') {
        Write-Log '检测到远程仓库使用 SHA-256 对象格式，正在重建本地仓库…' 'Warn'
        $bak = Join-Path $script:RepoRoot '.git.sha1-backup'
        if (Test-Path -LiteralPath $bak) { Remove-Item -LiteralPath $bak -Recurse -Force }
        Move-Item -LiteralPath (Join-Path $script:RepoRoot '.git') -Destination $bak
        Invoke-Git @('init', '--object-format=sha256') | Out-Null
        Invoke-Git @('config', 'user.name', $Login) | Out-Null
        Invoke-Git @('config', 'user.email', "$Login@users.noreply.github.com") | Out-Null
        Invoke-Git @('config', 'core.autocrlf', 'false') | Out-Null
        Invoke-Git @('remote', 'add', 'origin', $originUrl) | Out-Null
        Write-Log '已切换到 SHA-256；旧仓库备份在 .git.sha1-backup' 'Ok'
    }

    $ignore = Get-Content -LiteralPath $script:GitIgnore -Raw -Encoding UTF8
    $updated = Add-GitIgnoreRules -Content $ignore
    if ($updated -ne $ignore) {
        Write-Utf8NoBom -Path $script:GitIgnore -Content $updated
        Write-Log '已补充 .gitignore，排除构建产物与本地缓存。'
    }
}

function Set-GitHubConfigFile {
    param([hashtable]$Context)
    $json = Get-Content -LiteralPath $script:UpdateJson -Raw -Encoding UTF8
    $updated = Set-GitHubConfigInJson -Json $json -Owner $Context.Owner -Repo $Context.Repo
    if ($updated -ne ($json -replace "`r`n", "`n")) {
        Write-Utf8NoBom -Path $script:UpdateJson -Content $updated
        Write-Log "update.json 已指向 $($Context.Owner)/$($Context.Repo)"
    }
}

function Get-PushUrl {
    param([hashtable]$Context)
    return "https://$($Context.Token)@github.com/$($Context.Owner)/$($Context.Repo).git"
}

function Start-FirstSetup {
    Write-Log '===== 首次设置开始 =====' 'Ok'
    $ctx = Resolve-Context
    $user = Invoke-GitHubApi -Path '/user' -Token $ctx.Token
    Ensure-RemoteRepo -Context $ctx | Out-Null
    Ensure-LocalGit -Context $ctx -Login $user.login
    Set-GitHubConfigFile -Context $ctx

    Invoke-Git @('add', '-A') | Out-Null
    $status = (Invoke-Git @('status', '--porcelain')).Trim()
    if ($status) {
        Invoke-Git @('commit', '-m', '初始提交：EplStudio 源码与自动发布配置') | Out-Null
    } else {
        Write-Log '工作区没有需要提交的新文件。'
    }
    Invoke-Git @('branch', '-M', 'main') | Out-Null
    Invoke-Git @('fetch', 'origin', 'main') -AllowFailure | Out-Null
    $remoteHead = Invoke-Git @('rev-parse', '--verify', 'origin/main') -AllowFailure
    if ($remoteHead -match '^[0-9a-f]{40,64}$') {
        Invoke-Git @('merge', 'origin/main', '--allow-unrelated-histories', '-m', 'Merge remote repository content') | Out-Null
    }
    Invoke-Git @('push', (Get-PushUrl $ctx), 'main') | Out-Null
    Write-Log '===== 首次设置完成！以后只需点【一键发布新版本】 =====' 'Ok'
    [System.Windows.Forms.MessageBox]::Show(
        "首次设置完成。`r`n仓库：https://github.com/$($ctx.Owner)/$($ctx.Repo)`r`n`r`n以后每次发布只需填版本号和说明，然后点【一键发布新版本】。",
        'EplStudio 一键发布', 'OK', 'Information') | Out-Null
}

function Start-Publish {
    Write-Log '===== 开始发布 =====' 'Ok'
    if (-not (Test-Path -LiteralPath (Join-Path $script:RepoRoot '.git'))) {
        throw '还没有初始化本地 Git，请先点【首次设置】。'
    }
    $ctx = Resolve-Context
    $version = $script:txtVersion.Text.Trim()
    if ($version -notmatch '^\d+\.\d+\.\d+$') { throw "版本号必须是三段数字，例如 1.2.3，当前：$version" }
    $tag = "v$version"

    # 远程 tag 已存在则拒绝重复发布
    $existing = Invoke-GitHubApi -Path "/repos/$($ctx.Owner)/$($ctx.Repo)/git/ref/tags/$tag" -Token $ctx.Token -IgnoreNotFound
    if ($null -ne $existing) { throw "版本 $tag 已经发布过，请把版本号改大再试。" }

    Ensure-RemoteRepo -Context $ctx | Out-Null
    Set-GitHubConfigFile -Context $ctx

    $csprojText = Get-Content -LiteralPath $script:Csproj -Raw -Encoding UTF8
    $newCsproj = Set-VersionInProject -Content $csprojText -Version $version
    if ($newCsproj -ne $csprojText) {
        Write-Utf8NoBom -Path $script:Csproj -Content $newCsproj
        Write-Log "程序集版本已更新为 $version"
    }

    $notes = New-ReleaseNotesBody -Version $version -Notes $script:txtNotes.Text
    Write-Utf8NoBom -Path $script:NotesFile -Content $notes
    Write-Log '更新说明已写入 tools/release-notes-next.md（GitHub 构建时会读取）'

    Invoke-Git @('add', '-A') | Out-Null
    $status = (Invoke-Git @('status', '--porcelain')).Trim()
    if ($status) {
        Invoke-Git @('commit', '-m', "发布 $tag") | Out-Null
    } else {
        Write-Log '没有新的源码改动，直接为当前提交打版本标签。'
    }

    $head = (Invoke-Git @('rev-parse', 'HEAD')).Trim()
    $localTag = Invoke-Git @('rev-parse', '-q', '--verify', "refs/tags/$tag") -AllowFailure
    if (-not ($localTag -match '^[0-9a-f]{40}$')) {
        Invoke-Git @('tag', $tag) | Out-Null
    }

    $pushUrl = Get-PushUrl $ctx
    Invoke-Git @('push', $pushUrl, 'main') | Out-Null
    Invoke-Git @('push', $pushUrl, $tag) | Out-Null
    Write-Log '代码与版本标签已推送，GitHub 正在自动构建并发布…' 'Ok'
    Write-Log "可在浏览器查看进度：https://github.com/$($ctx.Owner)/$($ctx.Repo)/actions" 'Info'

    Wait-Release -Context $ctx -Tag $tag -HeadSha $head
}

function Wait-Release {
    param([hashtable]$Context, [string]$Tag, [string]$HeadSha)
    $deadline = [DateTime]::Now.AddMinutes(20)
    $repoUrl = "https://github.com/$($Context.Owner)/$($Context.Repo)"
    while ([DateTime]::Now -lt $deadline) {
        $release = Invoke-GitHubApi -Path "/repos/$($Context.Owner)/$($Context.Repo)/releases/tags/$Tag" -Token $Context.Token -IgnoreNotFound
        if ($null -ne $release) {
            Write-Log "发布成功！版本 $Tag 已上线：$($release.html_url)" 'Ok'
            try { Start-Process $release.html_url } catch { }
            return $release
        }
        $runs = Invoke-GitHubApi -Path "/repos/$($Context.Owner)/$($Context.Repo)/actions/runs?per_page=10" -Token $Context.Token -IgnoreNotFound
        if ($runs -and $runs.workflow_runs) {
            $run = $runs.workflow_runs | Where-Object { $_.head_sha -eq $HeadSha } | Select-Object -First 1
            if ($run) {
                $state = if ($run.conclusion) { $run.conclusion } else { $run.status }
                Write-Log "GitHub Actions 状态：$state"
                if ($run.conclusion -in @('failure', 'cancelled', 'timed_out', 'skipped')) {
                    throw "自动构建失败，请打开日志查看：$($run.html_url)"
                }
            }
        }
        Wait-WithUi -Seconds 10
    }
    throw "等待发布超时（20 分钟）。请到 $repoUrl/actions 查看构建状态。"
}

# ------------------------------- 界面 -------------------------------

function New-Control {
    param([string]$Type, [int]$X, [int]$Y, [int]$W, [int]$H, [string]$Text, [scriptblock]$OnClick)
    $c = New-Object -TypeName $Type
    $c.Location = New-Object System.Drawing.Point -ArgumentList $X, $Y
    $c.Size = New-Object System.Drawing.Size -ArgumentList $W, $H
    if ($null -ne $Text) { $c.Text = $Text }
    if ($OnClick) { $c.add_Click($OnClick) }
    return $c
}

function Show-MainWindow {
    param([switch]$NoRun)
    $form = New-Object System.Windows.Forms.Form
    $form.Text = 'EplStudio 一键发布工具（无需懂 GitHub）'
    $form.Size = New-Object System.Drawing.Size -ArgumentList 980, 780
    $form.StartPosition = 'CenterScreen'
    $form.FormBorderStyle = 'FixedDialog'
    $form.MaximizeBox = $false
    $form.Font = New-Object System.Drawing.Font -ArgumentList 'Microsoft YaHei', 9

    # 第 1 步：令牌
    $g1 = New-Control 'System.Windows.Forms.GroupBox' 16 14 932 112 '第 1 步：GitHub 令牌（只需设置一次）'
    $form.Controls.Add($g1)
    $lblToken = New-Control 'System.Windows.Forms.Label' 20 30 650 40 '打开下面的页面，勾选 repo 和 workflow，生成令牌后复制粘贴到右侧。令牌只保存在本机（加密）。'
    $g1.Controls.Add($lblToken)
    $lnk = New-Control 'System.Windows.Forms.LinkLabel' 20 72 230 24 '打开 GitHub 令牌申请页' { Start-Process $script:TokenUrl }
    $lnk.LinkColor = [System.Drawing.Color]::RoyalBlue
    $g1.Controls.Add($lnk)
    $lnkSignup = New-Control 'System.Windows.Forms.LinkLabel' 20 94 230 20 '还没有 GitHub 账号？点这里注册' { Start-Process $script:SignupUrl }
    $g1.Controls.Add($lnkSignup)
    $lnkGit = New-Control 'System.Windows.Forms.LinkLabel' 260 94 280 20 '没有安装 Git？点这里下载' { Start-Process 'https://git-scm.com/download/win' }
    $g1.Controls.Add($lnkGit)
    $script:txtToken = New-Control 'System.Windows.Forms.TextBox' 260 68 500 26 ''
    $script:txtToken.UseSystemPasswordChar = $true
    $g1.Controls.Add($script:txtToken)
    $script:chkRemember = New-Control 'System.Windows.Forms.CheckBox' 770 70 150 24 '记住令牌'
    $script:chkRemember.Checked = $true
    $g1.Controls.Add($script:chkRemember)
    $saved = Load-Token
    if ($saved) { $script:chkRemember.Checked = $true }

    # 第 2 步：仓库
    $g2 = New-Control 'System.Windows.Forms.GroupBox' 16 136 932 96 '第 2 步：仓库信息（仓库不存在会自动创建）'
    $form.Controls.Add($g2)
    $g2.Controls.Add((New-Control 'System.Windows.Forms.Label' 20 32 70 24 '用户名：'))
    $script:txtOwner = New-Control 'System.Windows.Forms.TextBox' 90 28 240 26 ''
    $g2.Controls.Add($script:txtOwner)
    $g2.Controls.Add((New-Control 'System.Windows.Forms.Label' 350 32 70 24 '仓库名：'))
    $script:txtRepo = New-Control 'System.Windows.Forms.TextBox' 420 28 240 26 'ElpStudio'
    $g2.Controls.Add($script:txtRepo)
    $g2.Controls.Add((New-Control 'System.Windows.Forms.Button' 680 26 230 30 '用令牌自动填用户名' {
        try {
            $token = $script:txtToken.Text.Trim(); if (-not $token) { $token = Load-Token }
            if (-not $token) { throw '请先填令牌。' }
            $u = Invoke-GitHubApi -Path '/user' -Token $token
            $script:txtOwner.Text = $u.login
            Write-Log "已自动填写用户名：$($u.login)" 'Ok'
        } catch { Write-Log $_.Exception.Message 'Error' }
    }))
    $g2.Controls.Add((New-Control 'System.Windows.Forms.Label' 20 62 880 22 '提示：用户名就是 github.com/你的名字 里的“你的名字”，不填也可以自动获取。'))

    # 第 3 步：发布信息
    $g3 = New-Control 'System.Windows.Forms.GroupBox' 16 242 932 180 '第 3 步：发布信息'
    $form.Controls.Add($g3)
    $g3.Controls.Add((New-Control 'System.Windows.Forms.Label' 20 32 80 24 '版本号：'))
    $current = Get-VersionFromProject (Get-Content -LiteralPath $script:Csproj -Raw -Encoding UTF8)
    $script:txtVersion = New-Control 'System.Windows.Forms.TextBox' 100 28 180 30 (Get-NextVersion $current)
    $g3.Controls.Add($script:txtVersion)
    $g3.Controls.Add((New-Control 'System.Windows.Forms.Button' 290 28 130 30 '读取当前版本' {
        try {
            $v = Get-VersionFromProject (Get-Content -LiteralPath $script:Csproj -Raw -Encoding UTF8)
            $script:txtVersion.Text = Get-NextVersion $v
            Write-Log "当前版本 $v，已建议发布 $(Get-NextVersion $v)"
        } catch { Write-Log $_.Exception.Message 'Error' }
    }))
    $g3.Controls.Add((New-Control 'System.Windows.Forms.Label' 20 74 80 24 '更新说明：'))
    $script:txtNotes = New-Control 'System.Windows.Forms.TextBox' 100 70 800 70 ''
    $script:txtNotes.Multiline = $true
    $script:txtNotes.ScrollBars = 'Vertical'
    $g3.Controls.Add($script:txtNotes)
    $g3.Controls.Add((New-Control 'System.Windows.Forms.Label' 20 148 880 22 '版本号必须是三段数字（如 1.2.3）；工具会自动加 v 前缀打标签。'))

    # 操作按钮
    $form.Controls.Add((New-Control 'System.Windows.Forms.Button' 20 438 280 48 '① 首次设置：创建仓库并上传代码' {
        try { Start-FirstSetup } catch { Write-Log $_.Exception.Message 'Error'; [System.Windows.Forms.MessageBox]::Show($_.Exception.Message, '首次设置失败', 'OK', 'Error') | Out-Null }
    }))
    $form.Controls.Add((New-Control 'System.Windows.Forms.Button' 312 438 250 48 '② 一键发布新版本' {
        try { Start-Publish } catch { Write-Log $_.Exception.Message 'Error'; [System.Windows.Forms.MessageBox]::Show($_.Exception.Message, '发布失败', 'OK', 'Error') | Out-Null }
    }))
    $form.Controls.Add((New-Control 'System.Windows.Forms.Button' 574 438 190 48 '打开我的仓库网页' {
        try {
            $owner = $script:txtOwner.Text.Trim(); $repo = $script:txtRepo.Text.Trim()
            if (-not $owner) { throw '请先填写用户名。' }
            Start-Process "https://github.com/$owner/$repo"
        } catch { Write-Log $_.Exception.Message 'Error' }
    }))
    $form.Controls.Add((New-Control 'System.Windows.Forms.Button' 776 438 172 48 '清空日志' { $script:rtLog.Clear() }))

    # 日志
    $g4 = New-Control 'System.Windows.Forms.GroupBox' 16 502 932 248 '运行日志'
    $form.Controls.Add($g4)
    $script:rtLog = New-Object System.Windows.Forms.RichTextBox
    $script:rtLog.Location = New-Object System.Drawing.Point -ArgumentList 12, 26
    $script:rtLog.Size = New-Object System.Drawing.Size -ArgumentList 908, 210
    $script:rtLog.ReadOnly = $true
    $script:rtLog.Multiline = $true
    $script:rtLog.ScrollBars = 'Vertical'
    $script:rtLog.Font = New-Object System.Drawing.Font -ArgumentList 'Consolas', 9
    $g4.Controls.Add($script:rtLog)

    Write-Log "工作目录：$script:RepoRoot"
    Write-Log '使用顺序：先【首次设置】，以后只点【一键发布新版本】。' 'Ok'
    if ($NoRun) {
        $form.Show()
        [System.Windows.Forms.Application]::DoEvents()
        Start-Sleep -Milliseconds 800
        [System.Windows.Forms.Application]::DoEvents()
        Write-Host "UI 构建并显示成功，控件数：$($form.Controls.Count)。"
        $form.Close()
        $form.Dispose()
        return
    }
    [System.Windows.Forms.Application]::Run($form)
}

# ------------------------------- 自测 -------------------------------

function Invoke-SelfTest {
    $script:failed = 0
    function Check([string]$name, [bool]$ok) {
        if ($ok) { Write-Host "PASS  $name" } else { Write-Host "FAIL  $name"; $script:failed++ }
    }
    $v = Get-VersionFromProject (Get-Content -LiteralPath $script:Csproj -Raw -Encoding UTF8)
    Check '读取 csproj 版本' ($v -match '^\d+\.\d+\.\d+$')
    Check '版本号递增' ((Get-NextVersion '1.2.3') -eq '1.2.4')
    Check '写入版本号' ((Get-VersionFromProject (Set-VersionInProject '<Version>0.1.0</Version>' '2.3.4')) -eq '2.3.4')
    $json = Get-Content -LiteralPath $script:UpdateJson -Raw -Encoding UTF8
    $updated = (Set-GitHubConfigInJson -Json $json -Owner 'tester' -Repo 'EplStudio') | ConvertFrom-Json
    Check '更新 update.json 的 owner/repo' ($updated.github.owner -eq 'tester' -and $updated.github.repo -eq 'EplStudio' -and $updated.updateSource -eq 'github')
    $ignore = Add-GitIgnoreRules -Content (Get-Content -LiteralPath $script:GitIgnore -Raw -Encoding UTF8)
    Check 'gitignore 追加规则且不重复' ($ignore -match '/artifacts/' -and (Add-GitIgnoreRules -Content $ignore) -eq $ignore)
    $body = New-ReleaseNotesBody -Version '1.0.1' -Notes '修复问题'
    Check '生成更新说明' ($body.Contains('v1.0.1') -and $body.Contains('修复问题'))
    $bytes = [Text.Encoding]::UTF8.GetBytes('abc123')
    $prot = [Security.Cryptography.ProtectedData]::Protect($bytes, $null, [Security.Cryptography.DataProtectionScope]::CurrentUser)
    $back = [Text.Encoding]::UTF8.GetString([Security.Cryptography.ProtectedData]::Unprotect($prot, $null, [Security.Cryptography.DataProtectionScope]::CurrentUser))
    Check '令牌加密往返' ($back -eq 'abc123')
    Check "git 可用（$script:GitExe）" ([bool]$script:GitExe)
    Check '工作流文件存在' (Test-Path -LiteralPath (Join-Path $script:RepoRoot '.github\workflows\release.yml'))
    Write-Host ""
    if ($script:failed -gt 0) { Write-Host "自测失败：$($script:failed) 项"; exit 1 }
    Write-Host '自测全部通过。'
}

if ($SelfTest) { Invoke-SelfTest }
elseif ($UiTest) { Show-MainWindow -NoRun }
else { Show-MainWindow }
