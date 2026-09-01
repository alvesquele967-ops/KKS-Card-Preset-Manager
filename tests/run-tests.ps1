$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
$compiler = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$testExe = Join-Path $root 'tests\CoreTests.exe'
$core = @('Models.cs','PngCardInspector.cs','SourceScanner.cs','ImportPlanBuilder.cs','Importer.cs') |
    ForEach-Object { Join-Path $root ('src\' + $_) }
& $compiler /nologo /target:exe /optimize+ /reference:System.dll /reference:System.Core.dll `
    /out:$testExe $core (Join-Path $root 'tests\CoreTests.cs')
if ($LASTEXITCODE -ne 0) { throw '测试程序编译失败' }
& $testExe 'E:\box\butter\rk\预备队'
if ($LASTEXITCODE -ne 0) { throw '核心测试失败' }
