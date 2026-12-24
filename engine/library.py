"""Portable preset schema and non-destructive library operations."""
import hashlib
import json
import math
import os
import re
import shutil
import time
import uuid
import zipfile
import xml.etree.ElementTree as ET
from pathlib import Path

from studio import AX_MAPS

ROOT = Path(__file__).resolve().parent
DATA = Path(os.environ['KKS_DATA']).resolve()
GAME = Path(os.environ['KKS_GAME']).resolve()
USER = DATA / 'Presets'
DELETED_BUILTINS = DATA / 'DeletedBuiltins'
ASSETS = DATA / 'Assets'
BRIDGE = GAME / 'BepInEx/plugins/KKSCardManager'
QUEUE = BRIDGE / 'Requests'
AZ = 'https://www.patreon.com/AcezenMod/posts/mod-az-shader-v5-102947265'
AX = 'https://axmmd.fanbox.cc/posts/12084381'
SKIN = 'https://github.com/ManlyMarco/Illusion_SkinEffects'
MCP = 'https://blog.maguro-alternative.com/files/KKS_KKMCP/'
ME = 'https://github.com/IllusionMods/KK_Plugins/releases'
PATH_TYPES = ('textures', 'card', 'zipmod', 'file', 'preview')
LENGTHS = dict(floats=1, vectors=4, colors=4, scale=2, offset=2, skin=1, level=1, queue=1)
BRANCHES = {'Az':'overlay','Native':'native_overlay'}


def read(path):
    if path.stat().st_size > 16 * 1024**2:
        raise ValueError('JSON 超出 16 MiB')
    def checked(pairs):
        obj={}
        for key,value in pairs:
            if key=='__type' or key in obj:
                raise ValueError('重复或保留的键 '+key)
            obj[key]=value
        return obj
    return json.loads(path.read_text(encoding='utf-8-sig'),object_pairs_hook=checked)


def save_json(path, data):
    path.parent.mkdir(parents=True, exist_ok=True)
    temp = path.with_suffix('.'+uuid.uuid4().hex+'.tmp')
    try:
        temp.write_text(json.dumps(data, ensure_ascii=False, allow_nan=False, indent=2), encoding='utf-8')
        os.replace(temp, path)
    finally:
        temp.unlink(missing_ok=True)


def digest(path):
    h = hashlib.sha256()
    with path.open('rb') as f:
        for chunk in iter(lambda:f.read(1024*1024), b''):
            h.update(chunk)
    return h.hexdigest().upper()


def copy_once(src, dst):
    dst.parent.mkdir(parents=True, exist_ok=True)
    if not dst.exists():
        tmp = dst.with_suffix('.'+uuid.uuid4().hex+'.tmp')
        try:
            shutil.copyfile(src, tmp)
            tmp.rename(dst)
        finally:
            tmp.unlink(missing_ok=True)
    if digest(src) != digest(dst):
        raise ValueError('文件名冲突，请先备份并检查 '+str(dst))
    return dst


def stage(path):
    return copy_once(path, QUEUE/'Assets'/(digest(path)+'.png'))


def resolve(ref):
    if not ref or any(c in ref for c in ('//','\x00')) or ':' in ref or '\\' in ref or '..' in ref.split('/'):
        raise ValueError('无效资源引用 '+ref)
    tag, _, rest = ref.partition('/')
    base = {'Assets':ASSETS, 'Game':GAME, 'Local':DATA/'Local'}.get(tag)
    if not base or not rest:
        raise ValueError('路径须以 Assets/、Game/ 或 Local/ 开头')
    path = (base/rest).resolve()
    if not path.is_relative_to(base):
        raise ValueError('路径超出目录')
    if tag == 'Local':
        mapping = DATA/'paths.json'
        local = read(mapping).get(ref) if mapping.exists() else None
        if local:
            path = Path(local)
    return path


def reference(path, kind):
    path = path.resolve(strict=True)
    if not path.is_file():
        raise ValueError('请选择文件')
    if kind in ('textures','preview'):
        if path.suffix.lower() != '.png':
            raise ValueError('请使用 PNG')
        from PIL import Image
        with Image.open(path) as image:
            image.verify()
        if not path.is_relative_to(ASSETS):
            path = copy_once(path,ASSETS/'Custom'/(digest(path)+'.png'))
    for label,base in [('Assets',ASSETS),('Game',GAME)]:
        if path.is_relative_to(base):
            return label+'/'+path.relative_to(base).as_posix()
    key = 'Local/'+digest(path)[:16]+'/'+path.name
    file = DATA/'paths.json'
    config = read(file) if file.exists() else {}
    config[key] = str(path)
    save_json(file,config)
    return key


def row(part,kind,key,value,note='',on=True):
    if not isinstance(value,str):
        value = json.dumps(value,ensure_ascii=False,separators=(',',':'))
    return dict(part=part,kind=kind,key=key,value=value,note=note,on=on)


def migrate(item):
    if item.get('schema') == 2:
        return item
    if item.get('schema',1)!=1 or 'overlay' not in item:
        raise ValueError('无法识别的预设版本或缺少 overlay')
    rows=[]
    for label,branch in BRANCHES.items():
        for part,groups in item.get(branch,{}).items():
            for kind,props in groups.items():
                for name,v in props.items():
                    if kind=='textures':
                        v=v.replace('\\','/')
                        if not v.startswith(('Assets/','Local/','Game/')):
                            v='Assets/'+re.split('/assets/',v,flags=re.I)[-1] if '/assets/' in v.lower() else 'Assets/'+Path(v).name
                    rows.append(row(label+'/'+part,kind,name,v))
    rows.extend(row('Studio','skin',key,v) for key,v in item.get('skin',{}).items())
    return dict(schema=2,mode='Az',rows=rows,category=item.get('category','材质'),**{k:v for k,v in item.items()
                if k not in ('overlay','native_overlay','skin','category','schema','mode','rows')})


def validate(item):
    if not isinstance(item.get('rows'),list) or len(item['rows'])>8192:
        raise ValueError('参数列表缺失或过长')
    if item['schema']!=2 or item['mode'] not in ('Az','Live') or not item['name'].strip():
        raise ValueError('名称或版本无效')
    seen=set()
    for r in item['rows']:
        part,kind,key,v=(r[k] for k in ('part','kind','key','value'))
        if not all(isinstance(x,str) and x.strip() for x in (part,kind,key)) or re.search(r'[\t\r\n\0]',part+kind+key+v):
            raise ValueError('名称、区域与类型不能为空，值须为单行')
        token=(part,kind,key)
        if token in seen:
            raise ValueError('重复参数 '+str(token))
        seen.add(token)
        if not isinstance(r['on'],bool) or not isinstance(r.get('note',''),str):
            raise ValueError('请检查开关和备注')
        if kind=='info' and r['on']:
            raise ValueError('info 保存材质标识，不能启用写入')
        if kind=='skin' and part!='Studio':
            raise ValueError('皮肤参数区域应为 Studio')
        if kind in PATH_TYPES and v:
            resolve(v)
        if not r['on']:
            continue
        if kind in LENGTHS:
            arr=numbers(v)
            if len(arr)!=LENGTHS[kind] or not all(math.isfinite(x) and abs(x)<=3.4e38 for x in arr):
                raise ValueError('数值或长度无效 '+key)
            if kind=='skin' and (key not in ('skinGloss','wetRate') or not 0<=arr[0]<=1):
                raise ValueError('skinGloss / wetRate 范围 0–1')
            if kind in ('level','queue') and (not arr[0].is_integer() or not 0<=arr[0]<=(3 if kind=='level' else 5000)):
                raise ValueError('等级 0–3，队列 0–5000')
        elif kind=='transforms':
            obj=json.loads(v)
            if not obj or set(obj)-{'scale','offset'} or any(len(a)!=2 or not all(isinstance(x,(int,float)) and math.isfinite(x) for x in a) for a in obj.values()):
                raise ValueError('缩放或偏移应为二维数组')
        elif kind not in PATH_TYPES and kind not in ('info','memo'):
            raise ValueError('不支持写入 '+kind+'，仅存档请取消勾选')
        if kind in PATH_TYPES and not v:
            raise ValueError('路径为空 '+key)
        if kind in ('textures','preview') and not v.lower().endswith('.png'):
            raise ValueError('贴图和预览图须为 PNG')
        if kind not in ('card','zipmod','file','preview','memo','info','skin'):
            if item['mode']=='Az' and (part not in ('Az/body','Az/face','Native/body','Native/face') or kind not in ('floats','colors','textures','transforms')):
                raise ValueError('Az 模式只支持 Az 或 Native 的身体、脸部覆盖参数')
            if item['mode']=='Live' and kind=='transforms':
                raise ValueError('快照请分别使用 scale 与 offset')
    return item


def numbers(v):
    return [float(n) for n in v.strip().strip('[]').split(',')]


def user_path(uid):
    if not re.fullmatch('[a-f0-9]{32}',uid):
        raise ValueError('内置预设不能修改，请复制后编辑')
    return USER/(uid+'.json')


def deleted_builtin_keys():
    if not DELETED_BUILTINS.is_dir():
        return set()
    return {p.stem for p in DELETED_BUILTINS.glob('*.deleted')}


def delete_builtin(uid):
    key=uid.partition(':')[2]
    if not re.fullmatch('[A-Za-z0-9_-]+',key):
        raise ValueError('内置预设名称无效')
    presets=read(ROOT/'builtin.json')['presets']
    if key not in presets:
        raise ValueError('内置预设不存在或已更新')
    marker=DELETED_BUILTINS/(key+'.deleted')
    marker.parent.mkdir(parents=True,exist_ok=True)
    marker.touch()
    return dict(message='已删除内置预设 “'+str(presets[key].get('name',key))+'”。删除后无法直接找回；如需恢复，可从 GitHub 仓库源代码的 engine/builtin.json 获取该预设，再通过“导入”加入。')


def store(item,uid='',revision=''):
    validate(item)
    path=user_path(uid or uuid.uuid4().hex)
    if uid:
        if not path.exists() or digest(path)!=revision:
            raise ValueError('文件已在其他窗口更改，请刷新')
        copy_once(path, DATA/'History'/f'{uid}-{time.time_ns()}.json')
    save_json(path,item)
    return path.stem


def catalog():
    entries=[]
    issues=[]
    deleted=deleted_builtin_keys()
    for k,v in read(ROOT/'builtin.json')['presets'].items():
        if k in deleted:
            continue
        entries.append(dict(id='builtin:'+k,item=validate(migrate(v)),revision=''))
    for p in sorted(USER.glob('*.json'),key=lambda p:p.stat().st_mtime,reverse=True):
        try:
            user_path(p.stem)
            entries.append(dict(id=p.stem,item=validate(migrate(read(p))),revision=digest(p)))
        except Exception as exc:
            issues.append(p.name+' '+str(exc))
    return dict(entries=entries,message='\n'.join(issues))


def import_file(path):
    doc=read(path)
    if 'preset' in doc and isinstance(doc['preset'],dict):
        doc=doc['preset']
    if 'presets' in doc and doc.get('version',1)!=1:
        raise ValueError('不支持此预设库版本')
    items=doc['presets'].values() if 'presets' in doc else [doc]
    return [store(i) for i in [validate(migrate(i)) for i in items]]


def manifest(path):
    with zipfile.ZipFile(path) as z:
        entry=next((x for x in z.infolist() if x.filename.lower()=='manifest.xml'),None)
        if not entry or entry.file_size > 8*1024**2:
            raise ValueError('缺少有效 manifest.xml')
        root=ET.fromstring(z.read(entry))
        guid=(root.findtext('guid') or '').strip()
        if not guid:
            raise ValueError('ZIPMOD 缺少 GUID')
        return guid,(root.findtext('version') or '').strip()


def bind(path,kind):
    r=row('Files',kind,path.name,reference(path,kind))
    if kind=='zipmod':
        r['key'],r['version']=manifest(path)
        r['note']='版本 '+r['version']
    if kind=='card':
        r['hash']=digest(path)
    return r


def resources(item,force=True):
    result=[]
    def add(label,ref,url='',status=None):
        path=resolve(ref)
        if status is None:
            status='就绪' if path.is_file() else '缺失'
        result.append(dict(key=label,value=ref,url=url,status=status,path=str(path)))
    for dll,url in [('KKS_KKMCP.dll',MCP),
                    ('KKSAPI.dll','https://github.com/IllusionMods/IllusionModdingAPI/releases'),
                    ('KKS_ExtensibleSaveFormat.dll','https://github.com/IllusionMods/BepisPlugins/releases'),
                    ('Newtonsoft.Json.dll','https://blog.maguro-alternative.com/files/KK_KKMCP/Newtonsoft.Json/'),('KKS_MaterialEditor.dll',ME),('KKSCardManager/KKS_CardManager.dll','')]:
        plugin=GAME/'BepInEx/plugins'
        p=plugin/dll
        if not p.exists() and plugin.is_dir() and '/' not in dll:
            p=next(plugin.rglob(dll),p)
        add(Path(dll).stem,'Game/'+p.relative_to(GAME).as_posix(),url)
    if any(r['on'] and r['kind']=='level' for r in item['rows']):
        plugin=GAME/'BepInEx/plugins'
        effects=next(plugin.rglob('KKS_SkinEffects.dll'),plugin/'KKS_SkinEffects.dll')
        add('SkinEffects','Game/'+effects.relative_to(GAME).as_posix(),SKIN)
    files=set()
    az_mode=item['mode']=='Az' and force
    if az_mode or any(r['kind']=='info' and r['value']=='Az/StandardSkin' for r in item['rows']):
        mods=GAME/'mods'
        az=next((p for p in mods.rglob('*Az.Shader.Standard*.zipmod') if '[KK]' not in p.name and 'Migration' not in p.name),None)
        state='缺失'
        if az:
            try:
                guid,version=manifest(az)
                state='就绪' if guid=='Az.Shader.Standard' and version.startswith('5.') else '版本不符 '+version
            except Exception as exc:
                state=str(exc)
        add('Acezen · Az Shader Standard 5.x','Game/'+(az.relative_to(GAME).as_posix() if az else 'mods/[Acezen][KKS] Az.Shader.Standard v5.6.0.zipmod'),AZ,state)
    if az_mode:
        files.update('Assets/'+n for values in AX_MAPS.values() for n in values.values())
        files.update('Assets/'+p+'_microgloss_ax.png' for p in ('body','face'))
    for r in item['rows']:
        k,v=r['kind'],r['value']
        if not r['on']:
            continue
        if k=='textures':
            if item['mode']=='Live' or r['part'].startswith('Az/' if force else 'Native/'):
                files.add(v)
        elif k in ('zipmod','card','file','preview'):
            path=resolve(v)
            state=None
            try:
                if path.exists() and k=='zipmod':
                    guid,version=manifest(path)
                    if guid!=r['key']: state='GUID 不符'
                    elif r.get('version') and version!=r['version']: state='版本不符 '+version
                    elif not path.is_relative_to(GAME/'mods') or path.suffix.lower()!='.zipmod': state='未启用 · 请安装至 mods'
                if path.exists() and k=='card' and r.get('hash') and digest(path)!=r['hash']:
                    state='卡片内容已变更'
            except Exception as exc:
                state=str(exc)
            add(r['key'],v,r.get('url',''),state)
    for ref in sorted(files):
        label=Path(ref).name
        url='' if '/' in ref[7:] and 'reflective_doll' not in ref else SKIN if 'blush' in label else AX
        state=None
        source=resolve(ref)
        if source.is_file():
            try:
                from PIL import Image
                with Image.open(source) as image:
                    if image.format!='PNG' or image.width*image.height>16777216:
                        raise ValueError('须为不超过 16777216 像素的 PNG')
                    image.verify()
                if re.fullmatch('Assets/(Captured|Custom)/[A-F0-9]{64}.png',ref) and digest(source)!=source.stem:
                    state='贴图已变更'
            except Exception:
                state='图像异常'
        add(label,ref,url,state)
    if az_mode and any(not resolve(ref).exists() and Path(ref).name not in INPUTS for ref in files):
        for name in sorted(INPUTS):
            if 'Assets/'+name not in files and not (ASSETS/name).is_file():
                add('制作原图 · '+name,'Assets/'+name,SKIN if 'blush' in name else AX)
    return result


# Content identifiers only. Source archives are supplied by the user.
INPUTS = {
    "body_drawnmap_preset.png": "FE9134B54455531EF5210B7B9570A9447E4A5D5F9049B3D04DCBC6A0ABCA947A",
    "face_normalmapdetail2_ax.png": "71754A0C94CD34B2CA199D24295FDAC0AD749F8F88CFE27259C1DE1157377666",
    "body_normalmap_preset.png": "1ACAED162DD411D8E0408713DF25FB2521BC1C6817DAFE6C3096595FDA816749",
    "body_normalmapdetail_preset.png": "F3A03A7CE5265B44002E74B19885FAF1E3DF0C636C1F9707CB9495B3B48826F0",
    "body_occlusionmap_preset.png": "86B7C5882AB6B07CEA4025CC59FB90C0B6A1307F398EE6E6407660A4E1D59AFB",
    "body_detailmask_preset.png": "5A45E3DC08EF34738C3C3AB374E9822CBB8DDBEF1AB46DFE0AB859091D4F19C5",
    "body_blush_03_skineffects.png": "AD2D1BC80EC382C3F98369EB3BEC1B9BE9A1752797541D5564F1547E93BC1DC1",
    "face_normalmap_preset.png": "AB04D467D4819A01BA0FD0E124EA3E4E24D4D21108931AA7C32F26CDE925DD97",
    "face_normalmapdetail_preset.png": "F3A03A7CE5265B44002E74B19885FAF1E3DF0C636C1F9707CB9495B3B48826F0",
    "face_occlusionmap_preset.png": "FE20E257B193DC5A4C7807312BDF7460437ABDCB37193F8DA7603C0EBEE032FC",
    "face_detailmask_preset.png": "328A9FFA0F217F3BF01087FE4B64524B1F4D80E02201A3CD7EFF5E0FA1C47722",
    "face_blush_03_skineffects.png": "0FA21A082F6D85E3D1AEE0E8358A0FDBB669D32DFC79B880DC6727A07A3512FD"
}


def install_sources(path):
    """Accept known local PNG payloads only. Never unpack arbitrary archive paths."""
    found=set()

    def match(blob):
        h=hashlib.sha256(blob).hexdigest().upper()
        for name,expected in INPUTS.items():
            if h!=expected:
                continue
            dest=ASSETS/name
            ASSETS.mkdir(parents=True,exist_ok=True)
            if not dest.exists():
                tmp=ASSETS/(uuid.uuid4().hex+'.tmp')
                try:
                    tmp.write_bytes(blob)
                    tmp.rename(dest)
                finally:
                    tmp.unlink(missing_ok=True)
            if digest(dest)==expected:
                found.add(name)

    def process(filename,data):
        if filename.lower().endswith('.png'):
            match(data)
        elif filename.lower()=='az demo preset.bin':
            pos=0
            while True:
                pos=data.find(b'\x89PNG\r\n\x1a\n',pos)
                if pos<0:
                    break
                end=data.find(b'IEND\xaeB\x60\x82',pos)
                if end<0:
                    break
                match(data[pos:end+8])
                pos=end+8

    if path.suffix.lower()=='.zip':
        with zipfile.ZipFile(path) as z:
            total=0
            for entry in z.infolist():
                name=Path(entry.filename).name
                if name.lower() not in ('az demo preset.bin','blushbody_03.png','blushface_03.png'):
                    continue
                total+=entry.file_size
                if total>96*1024**2:
                    raise ValueError('原包大小异常')
                process(name,z.read(entry))
    elif path.stat().st_size<=64*1024**2:
        process(path.name,path.read_bytes())
    if not found:
        raise ValueError('未匹配当前版本的原图。请核对原包、版本及已有文件，原有资源不会被替换')
    return sorted(found)
