param(
    [Parameter(Mandatory=$true)][string]$GameExecutable,
    [Parameter(Mandatory=$true)][string]$Output
)
$ErrorActionPreference = 'Stop'
if (-not (Test-Path -LiteralPath $GameExecutable -PathType Leaf)) { throw '找不到游戏 EXE。' }
$outputPath = [IO.Path]::GetFullPath($Output)
[IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($outputPath)) | Out-Null
if (-not ('UnityTrainer.Build.GameIcon' -as [type])) {
    Add-Type -Path (Join-Path $PSScriptRoot '../tools/GameIcon.cs')
}
[UnityTrainer.Build.GameIcon]::Export([IO.Path]::GetFullPath($GameExecutable), $outputPath)
Write-Host '已提取游戏原始多尺寸图标。'
