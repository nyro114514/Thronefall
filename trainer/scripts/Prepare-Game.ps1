param(
    [Parameter(Mandatory=$true)][string]$GameDir,
    [string]$Dotnet = 'dotnet',
    [string]$Assemblies = '^Assembly-CSharp(?:-firstpass)?$',
    [string]$Filter = '^(?!(?:Epic|Rewired|MoreMountains|I2|NGS)[.+]).*(?:Player|King|Attack|Weapon|Damage|Health|Hp$|Coin|Gold|Money|Currency|Inventory|Input|Cooldown|Skill|Tag|GameState|GameManager|Network)'
)
$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$GameDir = [IO.Path]::GetFullPath($GameDir)
$exe = Join-Path $GameDir 'thronefall.exe'
$managed = Join-Path $GameDir 'thronefall_Data/Managed'
if (-not (Test-Path -LiteralPath $exe)) { throw '游戏目录不匹配。' }
if (Test-Path -LiteralPath (Join-Path $GameDir 'GameAssembly.dll')) { throw '目标为 IL2CPP，不适用此 Mono 模板。' }
if (-not (Test-Path -LiteralPath $managed)) { throw '缺少 Managed 程序集目录。' }
$stream = [IO.File]::OpenRead($exe)
try {
    $reader = [IO.BinaryReader]::new($stream)
    $stream.Position = 0x3c; $header = $reader.ReadInt32()
    $stream.Position = $header
    if ($reader.ReadUInt32() -ne 0x4550 -or $reader.ReadUInt16() -ne 0x8664) { throw '需要 Windows x64 游戏 EXE。' }
} finally { $stream.Dispose() }
$sdk = @(& $Dotnet --list-sdks)
if ($LASTEXITCODE -ne 0 -or -not ($sdk -match '^10\.')) { throw '未找到 .NET 10 SDK；请用 -Dotnet 指定 SDK 的 dotnet.exe。' }
& (Join-Path $PSScriptRoot 'Dump-GameApi.ps1') -GameDir $GameDir -Dotnet $Dotnet -Filter $Filter -Assemblies $Assemblies
$facts = [ordered]@{
    project = 'Thronefall.Trainer'; gameDirectory = $GameDir; executable = 'thronefall.exe'
    architecture = 'Windows x64 Unity Mono'; sdk = $sdk
    assemblyHashes = [ordered]@{}
    apiAssemblies = $Assemblies; apiFilter = $Filter
    availableAssemblies = @(Get-ChildItem -LiteralPath $managed -Filter '*.dll' | Select-Object -ExpandProperty Name)
    note = '指纹来自本机实际文件；功能、玩家身份和输入保护仍需核实实现。'
}
foreach ($assembly in Get-ChildItem -LiteralPath $managed -Filter 'Assembly-CSharp*.dll') {
    $facts.assemblyHashes[$assembly.Name] = (Get-FileHash -LiteralPath $assembly.FullName -Algorithm SHA256).Hash
}
$out = Join-Path $root 'artifacts/api'
[IO.Directory]::CreateDirectory($out) | Out-Null
[IO.File]::WriteAllText((Join-Path $out 'game-facts.json'), ($facts | ConvertTo-Json -Depth 5), [Text.UTF8Encoding]::new($false))
Write-Host '准备完成。读取 AI-ENTRY.md、artifacts/api/game-facts.json 与 artifacts/api/index.md。'
