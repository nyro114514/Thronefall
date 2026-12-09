param(
    [Parameter(Mandatory=$true)][string]$GameDir,
    [string]$Output = '',
    [string]$Dotnet = 'dotnet',
    [string]$CecilDir = '',
    [string]$Filter = '',
    [string]$Assemblies = '',
    [switch]$All
)
$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$managed = Join-Path ([IO.Path]::GetFullPath($GameDir)) 'thronefall_Data/Managed'
if (-not (Test-Path -LiteralPath $managed)) { throw '找不到 Managed 目录：' + $managed }
if (-not $Output) { $Output = Join-Path $root 'artifacts/api' }
[IO.Directory]::CreateDirectory($Output) | Out-Null

$run = @('run','--project',(Join-Path $root 'tools/ApiDump/ApiDump.csproj'),'-c','Release')
if ($CecilDir) { $run += "-p:CecilDir=$([IO.Path]::GetFullPath($CecilDir))" }
$run += @('--', $managed, $Output)
if ($All) { $run += '--all' }
if ($Filter) { $run += @('--filter', $Filter) }
if ($Assemblies) { $run += @('--assemblies', $Assemblies) }
& $Dotnet @run
if ($LASTEXITCODE -ne 0) { throw 'API 导出失败。' }
Write-Host "API 清单已输出到：$Output"
