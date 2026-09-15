param([switch]$Clean)

$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
$outputDir = Join-Path $projectRoot 'dist'
$compiler = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'

if (-not (Test-Path -LiteralPath $compiler)) {
    throw "未找到 C# 编译器：$compiler"
}
if ($Clean -and (Test-Path -LiteralPath $outputDir)) {
    Remove-Item -LiteralPath $outputDir -Recurse -Force
}
New-Item -ItemType Directory -Path $outputDir -Force | Out-Null

$sources = Get-ChildItem -LiteralPath (Join-Path $projectRoot 'src') -Filter '*.cs' |
    Sort-Object Name | ForEach-Object FullName
$output = Join-Path $outputDir '幽夜角色卡与Mod管理器_v1.8.exe'
$manifest = Join-Path $projectRoot 'app.manifest'

& $compiler /nologo /target:winexe /optimize+ /platform:anycpu /win32manifest:$manifest `
    /reference:System.dll /reference:System.Core.dll /reference:System.Drawing.dll `
    /reference:System.IO.Compression.dll /reference:System.IO.Compression.FileSystem.dll `
    /reference:System.Windows.Forms.dll /out:$output $sources
if ($LASTEXITCODE -ne 0) { throw "编译失败，退出码：$LASTEXITCODE" }

Get-Item -LiteralPath $output | Select-Object FullName, Length, LastWriteTime
