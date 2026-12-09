param(
    [Parameter(Mandatory=$true)][string]$GameDir,
    [string]$ManagedDir,
    [string]$HarmonyDir,
    [string]$Dotnet = 'dotnet',
    [string]$GameIcon = '',
    [switch]$Launcher
)
$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$GameDir = [IO.Path]::GetFullPath($GameDir)
if (-not (Test-Path -LiteralPath (Join-Path $GameDir 'thronefall.exe'))) { throw '游戏目录与项目设置不匹配。' }
if (Test-Path -LiteralPath (Join-Path $GameDir 'GameAssembly.dll')) { throw '检测到IL2CPP文件；本模板仅供Unity Mono。' }
if (-not $ManagedDir) { $ManagedDir = Join-Path $GameDir 'thronefall_Data/Managed' }
$ManagedDir = [IO.Path]::GetFullPath($ManagedDir)
if (-not (Test-Path -LiteralPath (Join-Path $ManagedDir 'UnityEngine.CoreModule.dll'))) { throw 'Managed目录不正确，或不是受支持的Unity Mono布局。' }

# 正常构建必须先完成游戏适配，不能只编译出空壳就交付。
$global:LASTEXITCODE = 0
& (Join-Path $PSScriptRoot 'Verify-Profile.ps1')
if ($LASTEXITCODE -ne 0) { throw '游戏适配或模板固定区检查失败，构建停止。' }

$build = @('build', (Join-Path $root 'src/Trainer.csproj'), '-c', 'Release', "-p:ManagedDir=$ManagedDir", '--nologo')
if ($HarmonyDir) { $build += "-p:HarmonyDir=$([IO.Path]::GetFullPath($HarmonyDir))" }
& $Dotnet @build
if ($LASTEXITCODE -ne 0) { throw '插件构建失败。' }

$out = Join-Path $root 'artifacts'
$payload = Join-Path $out 'payload'
if (-not ([IO.Path]::GetFullPath($payload)).StartsWith($root.TrimEnd('\','/') + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase)) { throw 'payload 路径越界。' }
if (Test-Path -LiteralPath $payload) { Remove-Item -LiteralPath $payload -Recurse -Force }
[IO.Directory]::CreateDirectory($payload) | Out-Null
$built = Join-Path $root 'src/bin/Release/netstandard2.1'
Get-ChildItem -LiteralPath $built -Filter '*.dll' | Copy-Item -Destination $payload -Force
if ($HarmonyDir -and -not (Test-Path -LiteralPath (Join-Path $payload '0Harmony.dll'))) {
    Copy-Item -LiteralPath (Join-Path ([IO.Path]::GetFullPath($HarmonyDir)) '0Harmony.dll') -Destination $payload -Force
}
if (-not (Test-Path -LiteralPath (Join-Path $payload '0Harmony.dll'))) {
    throw 'payload 缺少 0Harmony.dll；请检查 Harmony 还原或 -HarmonyDir。'
}

if ($Launcher) {
    if (-not $GameIcon) {
        $GameIcon = Join-Path $out 'game.ico'
        & (Join-Path $PSScriptRoot 'Export-GameIcon.ps1') -GameExecutable (Join-Path $GameDir 'thronefall.exe') -Output $GameIcon
    }
    $GameIcon = [IO.Path]::GetFullPath($GameIcon)
    if (-not (Test-Path -LiteralPath $GameIcon -PathType Leaf)) { throw '缺少启动器图标文件。' }
    $stage = Join-Path $out ('payload-stage-' + [Guid]::NewGuid().ToString('N'))
    [IO.Directory]::CreateDirectory($stage) | Out-Null
    Get-ChildItem -LiteralPath $payload -File | Copy-Item -Destination $stage -Force
    foreach ($file in @('LICENSE','THIRD_PARTY_NOTICES.md','README.md','AI-ENTRY.md')) {
        $source = Join-Path $root $file
        if (Test-Path -LiteralPath $source) { Copy-Item -LiteralPath $source -Destination $stage -Force }
    }
    if (Test-Path -LiteralPath (Join-Path $root 'licenses')) {
        Copy-Item -LiteralPath (Join-Path $root 'licenses') -Destination $stage -Recurse -Force
    }

    $launcherDir = Join-Path $out 'launcher'
    [IO.Directory]::CreateDirectory($launcherDir) | Out-Null
    $zip = Join-Path $launcherDir 'payload.zip'
    if (Test-Path -LiteralPath $zip) { Remove-Item -LiteralPath $zip -Force }
    Compress-Archive -Path (Join-Path $stage '*') -DestinationPath $zip
    if (-not ([IO.Path]::GetFullPath($stage)).StartsWith($root.TrimEnd('\','/') + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase)) { throw '暂存目录越界。' }
    Remove-Item -LiteralPath $stage -Recurse -Force

    $package = Join-Path $out 'package'
    [IO.Directory]::CreateDirectory($package) | Out-Null
    & $Dotnet publish (Join-Path $root 'launcher/TrainerLauncher.csproj') -c Release -r win-x64 --self-contained true "-p:PayloadZip=$zip" "-p:GameIcon=$GameIcon" -o $package --nologo
    if ($LASTEXITCODE -ne 0) { throw '启动器构建失败。' }
}

Write-Host '构建完成；未安装、启动游戏或证明玩法兼容。首次模板默认拒绝增强，须先接入适配器和兼容信息。'
