param([string]$Python='python',[string]$Build='build')
$ErrorActionPreference='Stop'
Push-Location $PSScriptRoot
try {
    & $Python -m PyInstaller --noconfirm --onedir --noupx --clean --name PresetEngine --distpath dist\Manager --workpath $Build --specpath $Build --add-data "$PSScriptRoot\engine\builtin.json;." --add-data "$PSScriptRoot\engine\profiles.json;." engine\manager.py
    if ($LASTEXITCODE -ne 0) { throw 'Preset engine build failed' }
} finally { Pop-Location }
