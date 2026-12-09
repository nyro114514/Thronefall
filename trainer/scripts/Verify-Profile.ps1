param()
$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$results = New-Object System.Collections.Generic.List[object]

function Add-Result([string]$id, [bool]$ok, [string]$file, [string]$message) {
    $results.Add([PSCustomObject]@{ id = $id; ok = $ok; file = $file; message = $message })
}
function Read-Text([string]$path) {
    if (Test-Path -LiteralPath $path) { return [IO.File]::ReadAllText($path) }
    return ''
}
function Get-GameFiles([string]$directory, [string]$filter = '*.cs') {
    if (-not (Test-Path -LiteralPath $directory)) { return @() }
    return @(Get-ChildItem -LiteralPath $directory -Recurse -File -Filter $filter)
}

$game = Join-Path $root 'src/Game'
$profilePath = Join-Path $game 'GameProfile.cs'
$adapterPath = Join-Path $game 'GameAdapter.cs'
$profile = Read-Text $profilePath
$adapter = Read-Text $adapterPath

# AI-01 固定区哈希（生成器写入 template.lock.json；源模板没有 lock 时跳过）
$lockPath = Join-Path $root 'template.lock.json'
if (Test-Path -LiteralPath $lockPath) {
    $lock = Get-Content -LiteralPath $lockPath -Raw | ConvertFrom-Json
    $bad = @()
    foreach ($entry in $lock.fixed.PSObject.Properties) {
        $file = Join-Path $root $entry.Name
        if (-not (Test-Path -LiteralPath $file)) { $bad += $entry.Name + '（缺失）'; continue }
        $hash = (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash
        if ($hash -ne $entry.Value) { $bad += $entry.Name }
    }
    Add-Result 'AI-01' ($bad.Count -eq 0) 'template.lock.json' (($bad -join ', ') + ' 固定区文件被修改')
} else {
    Add-Result 'AI-01' $true 'template.lock.json' '源模板未生成 lock，跳过固定区哈希'
}

# AI-02 Game 目录不能残留 TODO
$todos = @(Get-GameFiles $game '*.cs' | Select-String -Pattern 'TODO\(' -SimpleMatch:$false)
Add-Result 'AI-02' ($todos.Count -eq 0) 'src/Game' (($todos | ForEach-Object { $_.Filename } | Select-Object -Unique) -join ', ')

# AI-03 指纹 / 锚点 / 功能清单
$hasHash = $profile -match '\{[^}]*[A-Fa-f0-9]{64}'
Add-Result 'AI-03a' $hasHash 'src/Game/GameProfile.cs' 'AssemblyHashes 为空或没有 64 位十六进制指纹'
$anchorNull = $profile -match 'MainThreadAnchor\s*=>\s*null'
Add-Result 'AI-03b' (-not $anchorNull) 'src/Game/GameProfile.cs' 'MainThreadAnchor 仍为 null'
$featuresEmpty = ($profile -match 'CreateFeatures\(\)\s*=>\s*Array\.Empty') -or ($profile -notmatch 'CreateFeatures\(\)')
Add-Result 'AI-03c' (-not $featuresEmpty) 'src/Game/GameProfile.cs' 'CreateFeatures 为空或未实现'

# AI-04 适配器必填成员
$required = @('Role','LocalPlayer','IsLocalPlayer','IsOtherPlayer','IsLocalUsable','IsHost','IsServer','InstallInputProtection')
$missing = @($required | Where-Object { $adapter -notmatch [regex]::Escape($_) })
Add-Result 'AI-04' ($missing.Count -eq 0) 'src/Game/GameAdapter.cs' ('缺少成员：' + ($missing -join ', '))

# AI-05 / MP-01 / MP-02 / MP-03 / MP-04 功能文件
$localFiles = @(Get-GameFiles (Join-Path $game 'Local') '*.cs')
$hostFiles = @(Get-GameFiles (Join-Path $game 'Host') '*.cs')
$presentationFiles = @(Get-GameFiles (Join-Path $game 'Presentation') '*.cs')
foreach ($file in $localFiles) {
    $text = Read-Text $file.FullName
    Add-Result 'AI-05' ($text -match 'Persistence') $file.Name '缺少 Persistence 声明'
    Add-Result 'MP-01' ($text -match 'TargetGuard\.') $file.Name 'Local 补丁缺少 TargetGuard 检查'
    Add-Result 'MP-03' ($text -notmatch 'ServerRpc|ClientRpc|ObserversRpc|SendServerRpc|ServerManager\.') $file.Name 'Local 出现直接 RPC 调用'
    Add-Result 'MP-04' ($text -match ': LocalFeature') $file.Name 'Local 目录中的类必须继承 LocalFeature'
}
foreach ($file in $hostFiles) {
    $text = Read-Text $file.FullName
    Add-Result 'AI-05' ($text -match 'Persistence') $file.Name '缺少 Persistence 声明'
    Add-Result 'MP-04' ($text -match ': HostFeature') $file.Name 'Host 目录中的类必须继承 HostFeature'
}
foreach ($file in $presentationFiles) {
    $text = Read-Text $file.FullName
    Add-Result 'AI-05' ($text -match 'Persistence' -and $text -match 'OnEnable' -and $text -match 'OnDisable') $file.Name '显示功能需成对启停与 Persistence'
    Add-Result 'MP-04' ($text -match ': PresentationFeature') $file.Name 'Presentation 目录仅允许 PresentationFeature'
}
Add-Result 'MP-02' (@(Get-GameFiles $game '*.cs' | Select-String -Pattern '\.Patch\s*\(').Count -eq 0) 'src/Game' 'Game 目录禁止直接调用 Patch，统一用 FeaturePatch' 

# AI-06 边界块只能在 README
$boundaryFiles = @(Get-ChildItem -LiteralPath $root -Recurse -File -Include *.md,*.cs,*.ps1,*.json,*.csproj -ErrorAction SilentlyContinue |
    Where-Object { $_.FullName -notmatch '[\\/](bin|obj|artifacts)([\\/]|$)' } |
    Where-Object { $_.Name -ne 'README.md' -and $_.FullName -ne $PSCommandPath -and [IO.File]::ReadAllText($_.FullName) -match 'BOUNDARY:BEGIN' })
Add-Result 'AI-06' ($boundaryFiles.Count -eq 0) 'README.md' ('其他文件出现边界块：' + (($boundaryFiles | ForEach-Object { $_.Name }) -join ', '))

$ok = -not ($results | Where-Object { -not $_.ok } | Select-Object -First 1)
$out = Join-Path $root 'artifacts/verify'
[IO.Directory]::CreateDirectory($out) | Out-Null
$report = [ordered]@{ ok = $ok; results = $results }
[IO.File]::WriteAllText((Join-Path $out 'report.json'), ($report | ConvertTo-Json -Depth 6), [Text.UTF8Encoding]::new($false))
$results | ForEach-Object {
    if ($_.ok) { Write-Host ("[PASS] {0} {1}" -f $_.id, $_.file) }
    else { Write-Host ("[FAIL] {0} {1} {2}" -f $_.id, $_.file, $_.message) }
}
if (-not $ok) { exit 1 }
