param([string]$SamplePath)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
$compiler = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$testExe = Join-Path $root 'tests\CoreTests.exe'
$core = @('Workspace.cs','Models.cs','PngCardInspector.cs','SourceScanner.cs','ZipmodPackager.cs','ImportPlanBuilder.cs','Importer.cs','ModProfileManager.cs','CardSearchIndex.cs','ModArchiveIndex.cs') |
    ForEach-Object { Join-Path $root ('src\' + $_) }
& $compiler /nologo /codepage:65001 /target:exe /optimize+ /reference:System.dll /reference:System.Core.dll `
    /reference:System.IO.Compression.dll /reference:System.IO.Compression.FileSystem.dll `
    /out:$testExe $core (Join-Path $root 'tests\CoreTests.cs')
if ($LASTEXITCODE -ne 0) { throw '测试程序编译失败' }
if ([string]::IsNullOrWhiteSpace($SamplePath)) {
    & $testExe
} else {
    & $testExe $SamplePath
}
if ($LASTEXITCODE -ne 0) { throw '核心测试失败' }
