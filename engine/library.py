"""Portable preset schema and non-destructive library operations."""
import hashlib
import json
import math
import os
import re
import shutil
import time
import urllib.request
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
HISTORY = DATA / 'History'
HISTORY_FILES = HISTORY / 'files'
HISTORY_RECORDS = HISTORY / 'records'
HISTORY_SETTINGS = DATA / 'history.json'
BACKUPS = DATA / 'Backups'
BRIDGE = GAME / 'BepInEx/plugins/KKSCardManager'
QUEUE = BRIDGE / 'Requests'
PROJECT = 'https://github.com/alvesquele967-ops/KKS-Card-Preset-Manager'
ENGINE_VERSION = '2.0.3'
AZ = 'https://www.patreon.com/AcezenMod/posts/mod-az-shader-v5-102947265'
AX = 'https://axmmd.fanbox.cc/posts/12084381'
SKIN = 'https://github.com/ManlyMarco/Illusion_SkinEffects'
SKIN_RAW = 'https://raw.githubusercontent.com/ManlyMarco/Illusion_SkinEffects/master/Core_SkinEffects/Resources/'
MCP = 'https://blog.maguro-alternative.com/files/KKS_KKMCP/'
ME = 'https://github.com/IllusionMods/KK_Plugins/releases'
PATH_TYPES = ('textures', 'card', 'zipmod', 'file', 'preview')
LENGTHS = dict(floats=1, vectors=4, colors=4, scale=2, offset=2, skin=1, level=1, queue=1)
BRANCHES = {'Az':'overlay','Native':'native_overlay'}
UNKNOWN_CREDIT = {
    'author': '未登记',
    'license': '未知',
    'source': '来源未登记',
    'url': '',
    'download': '',
    'known': False,
}
PLUGIN_CREDITS = {
    'KKS_KKMCP': {'author': 'maguro alternative', 'license': '未注明（作者发布页）',
                  'source': 'KKS_KKMCP 发布页', 'url': MCP, 'download': '', 'known': True},
    'KKSAPI': {'author': 'IllusionMods', 'license': 'LGPL-3.0',
               'source': 'IllusionModdingAPI', 'url': 'https://github.com/IllusionMods/IllusionModdingAPI/releases',
               'download': '', 'known': True},
    'KKS_ExtensibleSaveFormat': {'author': 'IllusionMods', 'license': 'LGPL-3.0',
               'source': 'BepisPlugins', 'url': 'https://github.com/IllusionMods/BepisPlugins/releases',
               'download': '', 'known': True},
    'Newtonsoft.Json': {'author': 'James Newton-King', 'license': 'MIT',
               'source': 'Newtonsoft.Json', 'url': 'https://blog.maguro-alternative.com/files/KK_KKMCP/Newtonsoft.Json/',
               'download': '', 'known': True},
    'KKS_MaterialEditor': {'author': 'DeathWeasel / IllusionMods', 'license': 'GPL-3.0',
               'source': 'KK_Plugins', 'url': ME, 'download': '', 'known': True},
    'KKS_CardManager': {'author': 'ChiKu', 'license': 'MIT',
               'source': 'KKS Card & Preset Manager', 'url': PROJECT, 'download': '', 'known': True},
    'SkinEffects': {'author': 'ManlyMarco', 'license': 'GPL-3.0',
               'source': 'Illusion_SkinEffects', 'url': SKIN, 'download': '', 'known': True},
    'Acezen · Az Shader Standard 5.x': {'author': 'Acezen',
               'license': '未注明（Patreon 发布页）', 'source': 'Az Shader Standard',
               'url': AZ, 'download': '', 'known': True},
}
_KNOWN_SOURCES = {
    'body_normalmap_preset.png': ('AX_MMD（按原包说明）', 'AX_MMD 原包条款（需自行取得）', 'AX_MMD 原包', AX),
    'body_normalmapdetail_preset.png': ('AX_MMD（按原包说明）', 'AX_MMD 原包条款（需自行取得）', 'AX_MMD 原包', AX),
    'body_detailmask_preset.png': ('AX_MMD（按原包说明）', 'AX_MMD 原包条款（需自行取得）', 'AX_MMD 原包', AX),
    'body_occlusionmap_preset.png': ('Acezen', 'AX_MMD 原包条款（需自行取得）', 'AX_MMD 原包', AX),
    'body_drawnmap_preset.png': ('AX_MMD（按原包说明）', 'AX_MMD 原包条款（需自行取得）', 'AX_MMD 原包', AX),
    'face_normalmap_preset.png': ('未满赤澄', 'AX_MMD 原包条款（需自行取得）', 'AX_MMD 原包', AX),
    'face_normalmapdetail_preset.png': ('AX_MMD（按原包说明）', 'AX_MMD 原包条款（需自行取得）', 'AX_MMD 原包', AX),
    'face_normalmapdetail2_ax.png': ('UTerli', 'AX_MMD 原包条款（需自行取得）', 'AX_MMD 原包', AX),
    'face_detailmask_preset.png': ('AX_MMD（按原包说明）', 'AX_MMD 原包条款（需自行取得）', 'AX_MMD 原包', AX),
    'face_occlusionmap_preset.png': ('Acezen', 'AX_MMD 原包条款（需自行取得）', 'AX_MMD 原包', AX),
    'body_blush_03_skineffects.png': ('ManlyMarco（原画作者未确认）', 'GPL-3.0', 'Illusion_SkinEffects', SKIN),
    'face_blush_03_skineffects.png': ('ManlyMarco（原画作者未确认）', 'GPL-3.0', 'Illusion_SkinEffects', SKIN),
}
for _name in ('body_microgloss_ax.png', 'face_microgloss_ax.png',
              'body_microgloss_wet.png', 'face_microgloss_wet.png',
              'skin_grain_ag.png', 'body_tint_neck.png', 'body_smoothness_neck.png',
              'face_tint.png', 'face_smoothness_neck.png'):
    _KNOWN_SOURCES[_name] = ('KKS Card & Preset Manager（本地生成）',
                             '本地衍生（受来源素材许可约束）', '本地生成', PROJECT)
DIRECT_DOWNLOADS = {
    'body_blush_03_skineffects.png': SKIN_RAW+'BlushBody_03.png',
    'face_blush_03_skineffects.png': SKIN_RAW+'BlushFace_03.png',
}

def credit_metadata(name, fallback_url=''):
    known = _KNOWN_SOURCES.get(name.lower())
    if known:
        author, license_name, source, url = known
        return {'author': author, 'license': license_name, 'source': source,
                'url': url, 'download': DIRECT_DOWNLOADS.get(name.lower(), ''), 'known': True}
    if re.fullmatch('[A-F0-9]{64}', Path(name).stem.upper()):
        wanted = Path(name).stem.upper()
        for input_name, expected in INPUTS.items():
            if expected == wanted:
                return credit_metadata(input_name, fallback_url)
    result = dict(UNKNOWN_CREDIT)
    if fallback_url:
        result['url'] = fallback_url
        result['source'] = '预设内记录的来源页'
    return result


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


HISTORY_KIND_LABELS = {
    'scene': '场景备份',
    'preset-version': '编辑前版本',
    'deleted-preset': '已删除预设',
    'unknown': '历史文件',
}
HISTORY_REASON_LABELS = {
    'apply': '应用前',
    'rollback': '回滚前',
    'loadCard': '载入角色卡前',
    'restore': '还原发丝前',
    'save': '保存前',
    'delete': '删除前',
    'legacy': '旧版备份',
    'other': '其他',
}


def _history_time(value):
    if not value:
        return ''
    try:
        return time.strftime('%Y-%m-%d %H:%M:%S', time.localtime(float(value)))
    except (TypeError, ValueError, OverflowError):
        return ''


def _history_dirs():
    for path in (HISTORY, HISTORY_FILES, HISTORY_RECORDS):
        path.mkdir(parents=True, exist_ok=True)


def new_history_id():
    return 'h'+time.strftime('%Y%m%d-%H%M%S')+'-'+uuid.uuid4().hex[:10]


def history_settings():
    result = {'enabled': False, 'intervalDays': 1, 'lastCleanup': 0.0}
    if HISTORY_SETTINGS.exists():
        try:
            stored = read(HISTORY_SETTINGS)
            if isinstance(stored.get('enabled'), bool):
                result['enabled'] = stored['enabled']
            try:
                days = int(stored.get('intervalDays', result['intervalDays']))
                if 1 <= days <= 365:
                    result['intervalDays'] = days
            except (TypeError, ValueError):
                pass
            try:
                result['lastCleanup'] = max(0.0, float(stored.get('lastCleanup', 0)))
            except (TypeError, ValueError):
                pass
        except Exception:
            pass
    return result


def _history_info(settings=None):
    value = dict(settings or history_settings())
    now = time.time()
    value['lastCleanupText'] = _history_time(value['lastCleanup'])
    value['nextCleanup'] = (value['lastCleanup'] + value['intervalDays'] * 86400
                            if value['enabled'] and value['lastCleanup'] else 0)
    value['nextCleanupText'] = _history_time(value['nextCleanup'])
    value['due'] = bool(value['enabled'] and value['lastCleanup'] and
                        now >= value['lastCleanup'] + value['intervalDays'] * 86400)
    return value


def clear_history():
    removed = 0
    for path in (HISTORY, BACKUPS):
        if not path.is_dir():
            continue
        for child in list(path.iterdir()):
            if child.is_dir():
                removed += sum(1 for p in child.rglob('*') if p.is_file())
                shutil.rmtree(child)
            else:
                removed += 1
                child.unlink()
    _history_dirs()
    settings = history_settings()
    settings['lastCleanup'] = time.time()
    save_json(HISTORY_SETTINGS, settings)
    return removed


def maybe_cleanup_history():
    settings = history_settings()
    if not settings['enabled'] or settings['intervalDays'] <= 0:
        return None
    now = time.time()
    if not settings['lastCleanup']:
        settings['lastCleanup'] = now
        save_json(HISTORY_SETTINGS, settings)
        return None
    if now < settings['lastCleanup'] + settings['intervalDays'] * 86400:
        return None
    removed = clear_history()
    return dict(removed=removed)


def ensure_history():
    _history_dirs()
    for path in sorted(HISTORY.glob('*.json')):
        if not path.is_file():
            continue
        deleted = re.fullmatch(r'deleted-([a-f0-9]{32})-\d+\.json', path.name)
        version = re.fullmatch(r'([a-f0-9]{32})-\d+\.json', path.name)
        kind = 'deleted-preset' if deleted else 'preset-version' if version else 'unknown'
        origin = (deleted or version).group(1) if (deleted or version) else ''
        try:
            item = read(path)
            name = str(item.get('name', '')).strip()
        except Exception:
            item = None
            name = ''
        base = {'deleted-preset':'已删除预设', 'preset-version':'编辑前版本', 'unknown':'历史文件'}[kind]
        title = base + (' · '+name if name else '')
        stamp = path.stat().st_mtime
        uid = new_history_id()
        dest = HISTORY_FILES/(uid+'.json')
        shutil.move(str(path), str(dest))
        try:
            _write_history_record(uid, kind, dest, title,
                                  'delete' if kind=='deleted-preset' else 'save',
                                  origin_id=origin, preset_name=name, created=stamp)
        except Exception:
            shutil.move(str(dest), str(path))
            raise
    if BACKUPS.is_dir():
        for path in sorted(BACKUPS.rglob('*.png')):
            if not path.is_file():
                continue
            stamp = path.stat().st_mtime
            uid = new_history_id()
            dest = HISTORY_FILES/(uid+'.png')
            shutil.move(str(path), str(dest))
            try:
                _write_history_record(uid, 'scene', dest, '场景备份', 'legacy', created=stamp)
            except Exception:
                shutil.move(str(dest), str(path))
                raise


def prepare_history():
    ensure_history()
    return maybe_cleanup_history()


def reserve_history(suffix):
    prepare_history()
    uid = new_history_id()
    _history_dirs()
    return uid, HISTORY_FILES/(uid+suffix.lower())


def _write_history_record(uid, kind, path, title, reason, origin_id='', preset_name='',
                          actor_ids=(), created=None):
    _history_dirs()
    try:
        relative = path.resolve().relative_to(HISTORY.resolve()).as_posix()
    except ValueError:
        raise ValueError('历史文件必须位于 History 目录')
    record = {
        'id': uid,
        'kind': kind,
        'title': title,
        'reason': reason,
        'created': float(created) if created is not None else time.time(),
        'originId': origin_id or '',
        'presetName': preset_name or '',
        'actorIds': list(actor_ids or []),
        'size': path.stat().st_size,
        'file': relative,
    }
    save_json(HISTORY_RECORDS/(uid+'.json'), record)
    return record


def add_history_record(uid, kind, path, title, reason, origin_id='', preset_name='',
                       actor_ids=(), created=None):
    return _write_history_record(uid, kind, path, title, reason, origin_id, preset_name,
                                 actor_ids, created)


def _history_files():
    if not HISTORY_RECORDS.is_dir():
        return []
    result = []
    for path in HISTORY_RECORDS.glob('*.json'):
        try:
            record = read(path)
            record['id'] = record.get('id') or path.stem
            file = record.get('file') or ''
            if not re.fullmatch(r'(files/[A-Za-z0-9_.-]+)', file):
                continue
            absolute = (HISTORY/file).resolve()
            if not absolute.is_relative_to(HISTORY.resolve()) or not absolute.is_file():
                continue
            record['path'] = str(absolute)
            result.append(record)
        except Exception:
            continue
    return result


def history_entries():
    entries = []
    for record in _history_files():
        item = dict(record)
        item['kindLabel'] = HISTORY_KIND_LABELS.get(item.get('kind'), '历史文件')
        item['reasonLabel'] = HISTORY_REASON_LABELS.get(item.get('reason'), '其他')
        item['time'] = _history_time(item.get('created', 0))
        entries.append(item)
    entries.sort(key=lambda x: x.get('created', 0), reverse=True)
    return entries


def history_list():
    prepare_history()
    entries = history_entries()
    return dict(entries=entries, settings=_history_info())


def history_get(uid):
    if not re.fullmatch('[A-Za-z0-9_-]+', uid):
        raise ValueError('历史条目名称无效')
    prepare_history()
    return next((r for r in _history_files() if r.get('id') == uid), None)


def history_delete(uid):
    prepare_history()
    record = next((r for r in _history_files() if r.get('id') == uid), None)
    if record is None:
        raise ValueError('历史条目不存在')
    path = Path(record['path'])
    if path.exists():
        path.unlink()
    (HISTORY_RECORDS/(uid+'.json')).unlink(missing_ok=True)
    return dict(message='已永久删除历史条目：'+str(record.get('title', '')))


def history_restore(uid):
    prepare_history()
    record = next((r for r in _history_files() if r.get('id') == uid), None)
    if record is None:
        raise ValueError('历史条目不存在')
    if record.get('kind') not in ('deleted-preset', 'preset-version', 'unknown'):
        raise ValueError('只有预设版本才能恢复到预设库')
    path = Path(record['path'])
    item = validate(migrate(read(path)))
    origin = record.get('originId', '')
    target = USER/(origin+'.json') if re.fullmatch('[a-f0-9]{32}', origin) else None
    if record.get('kind') == 'deleted-preset' and target is not None and not target.exists():
        save_json(target, item)
        path.unlink(missing_ok=True)
        (HISTORY_RECORDS/(uid+'.json')).unlink(missing_ok=True)
        return dict(id=target.stem, message='已恢复到原预设库位置')
    restored = dict(item)
    restored['name'] = str(restored.get('name', '')).rstrip()+'（恢复）'
    new_id = store(restored)
    return dict(id=new_id, message='已恢复为新的个人预设')


def history_set(enabled, interval_days, settings=None):
    if not isinstance(enabled, bool):
        raise ValueError('自动清理开关无效')
    try:
        days = int(interval_days)
    except (TypeError, ValueError):
        raise ValueError('清理周期须为 1–365 天')
    if not 1 <= days <= 365:
        raise ValueError('清理周期须为 1–365 天')
    value = dict(settings or history_settings())
    if enabled and not value.get('enabled'):
        value['lastCleanup'] = time.time()
    value['enabled'] = enabled
    value['intervalDays'] = days
    save_json(HISTORY_SETTINGS, value)
    return _history_info(value)


def record_preset_version(path, origin_id, item=None):
    if item is None:
        item = read(path)
    uid, dest = reserve_history('.json')
    shutil.copy2(path, dest)
    name = str(item.get('name', '')).strip()
    title = '编辑前版本' + (' · '+name if name else '')
    return add_history_record(uid, 'preset-version', dest, title, 'save',
                              origin_id=origin_id, preset_name=name)


def delete_preset(uid, revision=''):
    path = user_path(uid)
    if not path.exists():
        raise ValueError('预设不存在')
    if revision and digest(path) != revision:
        raise ValueError('文件已在其他窗口更改，请刷新')
    try:
        item = read(path)
    except Exception:
        item = None
    name = str(item.get('name', '')).strip() if item else ''
    hist_id, dest = reserve_history('.json')
    shutil.move(str(path), str(dest))
    try:
        add_history_record(hist_id, 'deleted-preset', dest,
                           '已删除预设'+(' · '+name if name else ''), 'delete',
                           origin_id=uid, preset_name=name)
    except Exception:
        shutil.move(str(dest), str(path))
        raise
    return hist_id


def store(item,uid='',revision=''):
    validate(item)
    path=user_path(uid or uuid.uuid4().hex)
    if uid:
        if not path.exists() or digest(path)!=revision:
            raise ValueError('文件已在其他窗口更改，请刷新')
        record_preset_version(path, uid)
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
    prepared=[]
    for raw in items:
        item=validate(migrate(raw))
        item=dict(item)
        item.pop('credits',None)
        prepared.append(item)
    return [store(i) for i in prepared]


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
    def add(label,ref,url='',status=None,meta=None):
        path=resolve(ref)
        if status is None:
            status='就绪' if path.is_file() else '缺失'
        if meta is None:
            meta=credit_metadata(Path(ref).name,url)
        else:
            meta=dict(meta)
            if not meta.get('url'):
                meta['url']=url
        result.append(dict(key=label,value=ref,url=meta.get('url',''),status=status,path=str(path),
                           author=meta.get('author',''),license=meta.get('license',''),
                           source=meta.get('source',''),download=meta.get('download',''),
                           known=bool(meta.get('known'))))
    for dll,url in [('KKS_KKMCP.dll',MCP),
                    ('KKSAPI.dll','https://github.com/IllusionMods/IllusionModdingAPI/releases'),
                    ('KKS_ExtensibleSaveFormat.dll','https://github.com/IllusionMods/BepisPlugins/releases'),
                    ('Newtonsoft.Json.dll','https://blog.maguro-alternative.com/files/KK_KKMCP/Newtonsoft.Json/'),('KKS_MaterialEditor.dll',ME),('KKSCardManager/KKS_CardManager.dll','')]:
        plugin=GAME/'BepInEx/plugins'
        p=plugin/dll
        if not p.exists() and plugin.is_dir() and '/' not in dll:
            p=next(plugin.rglob(dll),p)
        label=Path(dll).stem
        add(label,'Game/'+p.relative_to(GAME).as_posix(),url,meta=PLUGIN_CREDITS.get(label))
    if any(r['on'] and r['kind']=='level' for r in item['rows']):
        plugin=GAME/'BepInEx/plugins'
        effects=next(plugin.rglob('KKS_SkinEffects.dll'),plugin/'KKS_SkinEffects.dll')
        add('SkinEffects','Game/'+effects.relative_to(GAME).as_posix(),SKIN,meta=PLUGIN_CREDITS['SkinEffects'])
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
        add('Acezen · Az Shader Standard 5.x','Game/'+(az.relative_to(GAME).as_posix() if az else 'mods/[Acezen][KKS] Az.Shader.Standard v5.6.0.zipmod'),AZ,state,
            meta=PLUGIN_CREDITS['Acezen · Az Shader Standard 5.x'])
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
        add(label,ref,'',state)
    if az_mode and any(not resolve(ref).exists() and Path(ref).name not in INPUTS for ref in files):
        for name in sorted(INPUTS):
            if 'Assets/'+name not in files and not (ASSETS/name).is_file():
                add('制作原图 · '+name,'Assets/'+name,'')
    return result


def credits(item, force=True):
    item=validate(item)
    entries=[]
    seen=set()
    def add_entry(entry,status=None):
        token=entry.get('value') or entry.get('key')
        if token in seen:
            return
        seen.add(token)
        record={key:entry.get(key,'') for key in
                ('key','value','author','license','source','url','download','known','status')}
        if status is not None:
            record['status']=status
        entries.append(record)
    for entry in resources(item,force):
        add_entry(entry)
    for r in item['rows']:
        if r['kind'] not in PATH_TYPES or not r['value']:
            continue
        fallback=r.get('url','')
        meta=credit_metadata(Path(r['value']).name,fallback)
        record=dict(key=Path(r['value']).name,value=r['value'],status='未启用' if not r.get('on') else '就绪',**meta)
        for field in ('author','license','source','url','download','known'):
            record[field]=meta.get(field,'')
        add_entry(record)
    for entry in entries:
        entry['known']=bool(entry.get('known'))
        if not entry.get('known') and not entry.get('url'):
            entry['warning']='来源与许可未登记，无法校验授权或提供可靠下载链接'
    unknown=[entry for entry in entries if not entry.get('known')]
    return dict(generatedBy='KKS Card & Preset Manager',
                preset=dict(name=item.get('name',''),author=item.get('author') or item.get('sourceAuthor') or ''),
                generatedAt=time.strftime('%Y-%m-%d %H:%M:%S'),
                resources=entries,unknown=[e.get('value') for e in unknown])


def credits_markdown(value):
    rows=[]
    unknown=[]
    def cell(text):
        return str(text or '').replace('|','\\|').replace('\r',' ').replace('\n',' ')
    for entry in value.get('resources',[]):
        links=[]
        if entry.get('download'):
            links.append('[直接下载]('+entry['download']+')')
        if entry.get('url'):
            links.append('[来源页]('+entry['url']+')')
        rows.append('| '+cell(entry.get('key'))+' | '+cell(entry.get('value'))+' | '+
                    cell(entry.get('author'))+' | '+cell(entry.get('license'))+' | '+
                    cell(entry.get('source'))+' | '+(' '.join(links) or '无')+' |')
        if not entry.get('known'):
            unknown.append(entry)
    lines=['# 资源署名与许可清单','',
           '- 预设：'+cell(value.get('preset',{}).get('name') or '未命名'),
           '- 预设作者：'+cell(value.get('preset',{}).get('author') or '未登记'),
           '- 生成时间：'+cell(value.get('generatedAt')),
           '- 生成程序：'+cell(value.get('generatedBy')),'',
           '| 资源 | 引用 | 作者 | 许可 | 来源 | 链接 |',
           '|---|---|---|---|---|---|']
    lines.extend(rows)
    if unknown:
        lines.extend(['','## 来源或许可未登记的条目','',
                      '以下条目未登记作者、来源或许可，无法自动验证授权，也未提供可靠下载链接：',''])
        lines.extend('- '+cell(x.get('value') or x.get('key')) for x in unknown)
    lines.extend(['','资源许可以各来源页和作者条款为准。本清单不替代原始授权文本。',''])
    return '\n'.join(lines)


def export_metadata(item):
    value=credits(item,True)
    data=dict(item)
    data['credits']=value
    return data,value


def credits_path(path):
    return path.with_name(path.stem+'.credits.md')


def download_resource(item,ref):
    item=validate(item)
    entry=next((e for e in resources(item,True) if e.get('value')==ref),None)
    if entry is None:
        raise ValueError('资源不在当前依赖列表中')
    direct=entry.get('download','')
    if not direct:
        raise ValueError('该资源没有可直接下载的公开文件；请点击“打开来源”按作者说明取得')
    if direct not in DIRECT_DOWNLOADS.values():
        raise ValueError('未登记的下载地址')
    name=Path(ref).name
    expected=INPUTS.get(name)
    if not expected:
        raise ValueError('该资源没有已登记的内容摘要，已拒绝自动下载')
    dest=ASSETS/name
    if dest.exists():
        if digest(dest)==expected:
            return dict(message='资源已存在：'+name)
        raise ValueError('目标位置已有不同内容的文件，未覆盖')
    request=urllib.request.Request(direct,headers={'User-Agent':'KKS-Card-Preset-Manager'})
    with urllib.request.urlopen(request,timeout=60) as response:
        data=response.read(64*1024*1024+1)
    if len(data)>64*1024*1024:
        raise ValueError('下载内容过大')
    if hashlib.sha256(data).hexdigest().upper()!=expected:
        raise ValueError('下载内容摘要不匹配，未写入')
    ASSETS.mkdir(parents=True,exist_ok=True)
    temp=ASSETS/(uuid.uuid4().hex+'.tmp')
    try:
        temp.write_bytes(data)
        temp.rename(dest)
    finally:
        temp.unlink(missing_ok=True)
    return dict(message='已下载 '+name+'；请点击“生成衍生图”继续')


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
