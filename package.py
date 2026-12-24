"""Build the public Windows ZIP from an explicit set of inputs."""
from pathlib import Path
import hashlib
import json
import re
import subprocess
import sys
import sysconfig
import zipfile

BASE=Path(__file__).resolve().parent
DESKTOP=BASE/'dist/Manager'
ENGINE=DESKTOP/'PresetEngine'
EXE='KKS Card & Preset Manager.exe'
DOCS=['README.md','README.en.md','README.ja.md','RELEASE_NOTES.md','LICENSE','docs/TESTS.md',
      'docs/ui-import.png','docs/ui-library.png','docs/ui-resources.png','docs/ui-history.png',
      'docs/ui-card-search.png','docs/ui-mod-search.png','docs/ui-mod-manager.png','docs/ui-diagnostics.png']
BAD=re.compile(rb'(?i)[a-z]:[\\/]+(?:users|box|codex|desktop|downloads)[\\/]|gh[pousr]_[a-zA-Z0-9]{30,}|-----BEGIN [A-Z ]*PRIVATE KEY')
VERSION='2.0.3'


def inspect(path):
    if BAD.search(path.read_bytes()):
        raise ValueError('Private path or credential in '+path.name)


def audit_sources():
    files=subprocess.check_output(['git','ls-files','-z'],cwd=BASE).decode().split('\0')
    for name in filter(None,files):
        p=BASE/name
        if name not in DOCS and name not in ['engine/builtin.json','engine/profiles.json',
                '.gitignore','.gitattributes','app.manifest','.github/workflows/build.yml']:
            if p.suffix not in ('.cs','.py','.ps1','.md') and name!='requirements.txt':
                raise ValueError('Unexpected tracked file '+name)
        inspect(p)
    presets=json.loads((BASE/'engine/builtin.json').read_text(encoding='utf-8'))['presets']
    preset=next(iter(presets.values()),{})
    if (len(presets)!=1 or preset.get('name')!='柔光瓷肌' or preset.get('author')!='Ch1Ku'
            or len(preset.get('rows',[]))!=58):
        raise ValueError('Expected the single 58-row Porcelain Glow preset by Ch1Ku')
    print('Source audit OK',len(files)-1)


def manifest():
    files={n:BASE/n for n in DOCS}
    files[EXE]=DESKTOP/EXE
    files['StudioPlugin/KKSCardManager/KKS_CardManager.dll']=BASE/'bridge/KKS_CardManager.dll'
    for path in ENGINE.rglob('*'):
        if not path.is_file():
            continue
        key=path.relative_to(ENGINE).as_posix()
        if 'opencv_videoio_ffmpeg' in key:
            continue  # Not needed for image processing.
        if key=='PresetEngine.exe' or key in ('_internal/profiles.json','_internal/builtin.json'):
            pass
        elif not key.startswith('_internal/'):
            raise ValueError(key)
        elif key=='_internal/base_library.zip':
            with zipfile.ZipFile(path) as stdlib:
                if any(not n.endswith('.pyc') for n in stdlib.namelist()):
                    raise ValueError('Unexpected Python archive content')
        elif '.dist-info/' in key:
            if path.name not in ('METADATA','WHEEL','LICENSE.txt'):
                continue
            if not key.startswith('_internal/numpy-'):
                raise ValueError(key)
        elif path.suffix not in ('.dll','.pyd') and not (path.suffix=='.py' and key.startswith('_internal/cv2/')):
            raise ValueError(key)
        files['PresetEngine/'+key]=path
    for name in ['_internal/builtin.json','_internal/profiles.json','PresetEngine.exe']:
        if 'PresetEngine/'+name not in files:
            raise FileNotFoundError(name)
        if name.endswith('.json') and (ENGINE/name).read_bytes()!=(BASE/'engine'/Path(name).name).read_bytes():
            raise ValueError('Rebuild engine first')
    lib=Path(sysconfig.get_path('purelib'))
    files['Notices/Python.txt']=Path(sys.base_prefix)/'LICENSE.txt'
    for name,pattern in {'Pillow':'pillow-*.dist-info/LICENSE','NumPy':'numpy-*.dist-info/LICENSE.txt',
                         'PyInstaller':'pyinstaller-*.dist-info/licenses/COPYING.txt','OpenCV':'cv2/LICENSE.txt',
                         'OpenCV-ThirdParty':'cv2/LICENSE-3RD-PARTY.txt'}.items():
        files['Notices/'+name+'.txt']=next(lib.glob(pattern))
    return files


if __name__=='__main__':
    audit_sources()
    if '--audit' not in sys.argv:
        files=manifest()
        path=BASE/'dist'/('KKS-Card-Preset-Manager-'+VERSION+'-win-x64.zip')
        with zipfile.ZipFile(path.with_suffix('.tmp'),'w',zipfile.ZIP_DEFLATED,compresslevel=6) as z:
            for key,p in sorted(files.items()):
                inspect(p)
                z.write(p,key)
        path.with_suffix('.tmp').replace(path)
        with zipfile.ZipFile(path) as z:
            if set(z.namelist())!=set(files) or z.testzip():
                raise ValueError('Release verification failed')
        print(path,len(files),hashlib.sha256(path.read_bytes()).hexdigest())
