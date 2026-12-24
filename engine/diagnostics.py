"""Environment checks and privacy-aware support bundles."""
import json
import os
import socket
import time
import zipfile
from pathlib import Path

import library as lib

LEVELS = {'ok':'通过', 'warn':'警告', 'error':'错误', 'info':'信息'}


def _text(value):
    try:
        return value.read_text(encoding='utf-8-sig')
    except Exception:
        return ''


def _plugin(game, name):
    root = game/'BepInEx/plugins'
    target = root/name
    if target.is_file():
        return target
    if root.is_dir():
        return next((p for p in root.rglob(name) if p.is_file()), None)
    return None


def _kkmcp_config(game):
    defaults = {'BindAddress':'127.0.0.1', 'Port':'8765', 'Enable':'true'}
    path = game/'BepInEx/config/KKMCP.cfg'
    if not path.is_file():
        return path, defaults
    section = ''
    values = dict(defaults)
    for raw in _text(path).splitlines():
        line = raw.strip()
        if line.startswith('[') and line.endswith(']'):
            section = line[1:-1].strip().lower()
            continue
        if section != 'server' or '=' not in line or line.startswith('#'):
            continue
        key, value = line.split('=', 1)
        values[key.strip()] = value.strip()
    return path, values


def diagnose(version='', game=''):
    root = Path(game).resolve() if game and str(game).strip() else None
    checks = []

    def add(level, label, detail, advice=''):
        checks.append(dict(level=level, label=label, detail=detail, advice=advice))

    add('info', '管理器版本', str(version or '未提供') + '（预设引擎 ' + str(getattr(lib, 'ENGINE_VERSION', '2.0.3')) + '）')
    add('info', '数据目录', str(lib.DATA))
    add('info', '游戏根目录', str(root) if root else '未设置')
    writable = False
    try:
        probe = lib.DATA/('diagnostics-'+format(os.getpid())+'.tmp')
        lib.DATA.mkdir(parents=True, exist_ok=True)
        probe.write_text('ok', encoding='utf-8')
        probe.unlink()
        writable = True
    except Exception as exc:
        add('error', 'Data 写入', '数据目录不可写：'+str(exc), '将程序放到有写权限的普通目录，或以普通用户目录运行。')
    if writable:
        add('ok', 'Data 写入', '数据目录可写')
    if root is None:
        add('warn', '游戏目录', '尚未设置游戏目录', '在「卡片与 Mod」页选择包含 CharaStudio.exe 的恋活2根目录。')
    elif not root.is_dir():
        add('error', '游戏目录', '目录不存在：'+str(root), '在卡片与 Mod 页选择包含 CharaStudio.exe 的恋活2根目录。')
    else:
        studio = root/'CharaStudio.exe'
        add('ok' if studio.is_file() else 'warn', 'CharaStudio.exe',
            '已找到' if studio.is_file() else '未找到 CharaStudio.exe',
            '' if studio.is_file() else '请确认选择的是游戏根目录，而不是 UserData 或子目录。')
        for label, rel in [('UserData','UserData'), ('BepInEx','BepInEx'), ('mods','mods')]:
            exists = (root/rel).is_dir()
            add('ok' if exists else 'warn', label, '已找到' if exists else '未找到 '+rel,
                '' if exists else '完整安装通常需要 '+rel+' 目录。')
    if root is not None and root.is_dir():
        checks_needed = [
            ('KKSAPI', 'KKSAPI.dll', 'warn', 'Studio 预设需要 KKSAPI.dll。'),
            ('ExtensibleSaveFormat', 'KKS_ExtensibleSaveFormat.dll', 'warn', '需要 KKS_ExtensibleSaveFormat.dll。'),
            ('KKS_KKMCP', 'KKS_KKMCP.dll', 'warn', 'Studio 连接需要 KKS_KKMCP.dll。'),
            ('Newtonsoft.Json', 'Newtonsoft.Json.dll', 'warn', 'KKMCP 需要对应版本的 Newtonsoft.Json.dll。'),
            ('MaterialEditor', 'KKS_MaterialEditor.dll', 'warn', '预设应用需要 KKS_MaterialEditor.dll。'),
            ('Studio 桥接', 'KKS_CardManager.dll', 'warn', '把 StudioPlugin/KKSCardManager 复制到 BepInEx/plugins 后重启 Studio。'),
        ]
        for label, file, level, advice in checks_needed:
            path = _plugin(root, file)
            add('ok' if path else level, label,
                '已找到：'+str(path.relative_to(root)) if path else '未找到 '+file,
                '' if path else advice)
        skin = _plugin(root, 'KKS_SkinEffects.dll')
        add('ok' if skin else 'info', 'SkinEffects',
            '已找到' if skin else '未安装（仅需要效果等级的预设使用）',
            '' if skin else '播放器/旧版快照可忽略；需要时按资源指南安装。')
        requests = root/'BepInEx/plugins/KKSCardManager/Requests'
        add('ok' if requests.is_dir() else 'info', '桥接请求目录',
            '已创建' if requests.is_dir() else '尚未创建（Studio 里加载桥接插件后生成）')
        config, values = _kkmcp_config(root)
        if not config.is_file():
            add('warn', 'KKMCP 配置', '未找到 '+str(config), '确认 KKMCP 插件已经安装并启动过 Studio。')
        else:
            add('ok', 'KKMCP 配置', 'BindAddress='+values.get('BindAddress','')+
                '，Port='+values.get('Port','')+'，Enable='+values.get('Enable',''))
            if values.get('Enable','true').lower()=='false':
                add('warn', 'KKMCP 服务', '配置中 Enable=false', '把 Enable 改为 true 后重启 Studio。')
            else:
                host=values.get('BindAddress','127.0.0.1')
                if host in ('0.0.0.0','::','[::]'):
                    host='127.0.0.1'
                try:
                    port=int(values.get('Port','8765'))
                    with socket.create_connection((host,port),timeout=.7):
                        pass
                    add('ok', 'KKMCP 服务', '本机端口可连接：'+host+':'+str(port))
                except Exception:
                    add('warn', 'KKMCP 服务', '无法连接 '+host+':'+str(port),
                        '先启动 CharaStudio 并等待加载完成；若已启动，检查 KKMCP 日志和端口占用。')
        try:
            mods = root/'mods'
            az = next((p for p in mods.rglob('*Az.Shader.Standard*.zipmod')
                       if '[KK]' not in p.name and 'Migration' not in p.name), None) if mods.is_dir() else None
            state = '未找到 Az Shader Standard 5.x ZIPMOD'
            level = 'warn'
            if az:
                try:
                    guid, version_name = lib.manifest(az)
                    if guid == 'Az.Shader.Standard' and version_name.startswith('5.'):
                        state = '已找到：'+az.name+'（'+version_name+'）'
                        level = 'ok'
                    else:
                        state = '找到的包版本/标识不符：'+guid+' '+version_name
                except Exception as exc:
                    state = '找到但无法读取清单：'+str(exc)
            add(level, 'Az Shader Standard', state, '' if level=='ok' else '按资源指南取得 KKS 版 Az Shader 5.x 并放到 mods 目录。')
        except Exception as exc:
            add('warn', 'Az Shader Standard', '检查失败：'+str(exc))
        try:
            catalog = lib.catalog()
            builtin = next((e for e in catalog['entries'] if e['id'] == 'builtin:porcelain_glow'), None)
            if builtin:
                files = lib.resources(builtin['item'], True)
                missing = [f for f in files if f['status'] != '就绪']
                if missing:
                    add('warn', '内置预设资源', '缺失/未就绪 '+str(len(missing))+' / '+str(len(files))+' 项',
                        '在预设库的「资源与绑定」里按提示补齐，再点重新检测。')
                else:
                    add('ok', '内置预设资源', str(len(files))+' 项全部就绪')
            else:
                add('info', '内置预设资源', '内置预设当前已删除或不可见，跳过')
        except Exception as exc:
            add('warn', '内置预设资源', '检查失败：'+str(exc))
    settings = lib.history_settings()
    history_count = len(list(lib.HISTORY_RECORDS.glob('*.json'))) if lib.HISTORY_RECORDS.is_dir() else 0
    add('info', '历史条目', str(history_count)+' 条；自动清理'+
        ('每 '+str(settings['intervalDays'])+' 天' if settings['enabled'] else '未启用'),
        '可在「历史与回收站」中设置。')
    for label, name in [('运行日志','LastRun.log'), ('应用结果','LastApply.txt')]:
        path = lib.DATA/name
        add('info', label, str(path) if path.is_file() else '尚未生成')
    errors = sum(1 for c in checks if c['level']=='error')
    warnings = sum(1 for c in checks if c['level']=='warn')
    marks = {'ok':'通过','warn':'警告','error':'错误','info':'信息'}
    message = '\n'.join('['+marks[c['level']]+'] '+c['label']+'：'+c['detail'] for c in checks)
    message += '\n\n'+('未发现阻断性问题。' if not errors else '发现 '+str(errors)+' 个需要处理的错误。')
    return dict(ok=errors==0, errors=errors, warnings=warnings, checks=checks, message=message)


def _append_file(z, path, name, limit=4*1024*1024):
    if not path.is_file():
        return
    with path.open('rb') as source:
        data = source.read(limit)
    z.writestr(name, data)


def _listing(root, patterns, name, z, limit=2000):
    rows = []
    if root.is_dir():
        for pattern in patterns:
            for path in root.rglob(pattern):
                if path.is_file():
                    rows.append(str(path.relative_to(root))+'  '+str(path.stat().st_size))
                    if len(rows) >= limit:
                        break
            if len(rows) >= limit:
                break
    z.writestr(name, '\n'.join(rows))


def diagnostic_pack(version='', game=''):
    result = diagnose(version, game)
    folder = lib.DATA/'Diagnostics'
    folder.mkdir(parents=True, exist_ok=True)
    path = folder/('KKS-Diagnostics-'+time.strftime('%Y%m%d-%H%M%S')+'.zip')
    root = Path(game).resolve() if game and str(game).strip() else None
    with zipfile.ZipFile(path, 'w', zipfile.ZIP_DEFLATED, compresslevel=6) as z:
        z.writestr('diagnostics.json', json.dumps(result, ensure_ascii=False, indent=2))
        z.writestr('summary.txt', result['message'])
        z.writestr('README.txt',
                   'KKS Card & Preset Manager 诊断包\n\n'
                   '此文件包含本机路径、软件版本、插件清单和最近日志，可能包含用户名。\n'
                   '分享前请先打开检查；不需要的文件项可在解压后的副本中删除。\n')
        z.writestr('environment.json', json.dumps({
            'version': version, 'gameRoot': str(root) if root else '', 'dataRoot': str(lib.DATA),
            'generatedAt': time.strftime('%Y-%m-%d %H:%M:%S'),
            'history': lib.history_settings(),
        }, ensure_ascii=False, indent=2))
        for name in ('LastRun.log', 'LastApply.txt', 'KKS_Az_运行日志.txt'):
            _append_file(z, lib.DATA/name, 'logs/'+name)
        for rel, name in [('settings.ini','config/settings.ini')]:
            _append_file(z, lib.DATA/rel, name)
        if root is not None:
            config, values = _kkmcp_config(root)
            _append_file(z, config, 'config/KKMCP.cfg')
            if (root/'BepInEx/plugins').is_dir():
                _listing(root/'BepInEx/plugins', ['*.dll'], 'plugins.txt', z)
            if (root/'mods').is_dir():
                _listing(root/'mods', ['*.zipmod'], 'mods.txt', z)
            if (root/'BepInEx/LogOutput.log').is_file():
                _append_file(z, root/'BepInEx/LogOutput.log', 'logs/BepInEx-LogOutput.log')
    return dict(message='已生成诊断包：'+str(path), path=str(path), size=path.stat().st_size)
