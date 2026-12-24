param([Parameter(Mandatory)][string]$GameRoot)
$ErrorActionPreference = 'Stop'

$managed = Join-Path $GameRoot 'CharaStudio_Data\Managed'
$plugins = Join-Path $GameRoot 'BepInEx\plugins'
$refs = @(
    (Join-Path $GameRoot 'BepInEx\core\BepInEx.dll')
    (Join-Path $plugins 'KKSAPI.dll')
    (Join-Path $plugins 'KKS_Plugins\KKS_MaterialEditor.dll')
    (Join-Path $plugins 'KKS_BepisPlugins\KKS_ExtensibleSaveFormat.dll')
    (Join-Path $managed 'UnityEngine.dll')
    (Join-Path $managed 'UnityEngine.CoreModule.dll')
    (Join-Path $managed 'UnityEngine.ImageConversionModule.dll')
    (Join-Path $managed 'Assembly-CSharp.dll')
    (Join-Path $managed 'Assembly-CSharp-firstpass.dll')
    (Join-Path $managed 'netstandard.dll')
)
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$arguments = @(foreach ($item in $refs) { '/reference:' + $item })
$arguments += '/out:' + (Join-Path $PSScriptRoot 'KKS_CardManager.dll')
$arguments += (Get-ChildItem -LiteralPath $PSScriptRoot -Filter '*.cs').FullName
& $csc /nologo /target:library /platform:anycpu /optimize+ /codepage:65001 @arguments
if ($LASTEXITCODE -ne 0) { throw "C# build failed ($LASTEXITCODE)" }
