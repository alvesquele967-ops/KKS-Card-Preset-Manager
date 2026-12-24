"""Interactive Az character setup for KKS Studio (hybrid-material batch fix).

Startup diagnostics are written before importing studio so dependency
errors cannot disappear without leaving a log.
"""
import argparse
from contextvars import ContextVar
from datetime import datetime
import json
import math
import os
import sys
import tempfile
import time
import traceback
import uuid
from pathlib import Path

HERE = Path(__file__).resolve().parent
DATA = Path(os.environ["KKS_DATA"])
WORK = DATA / 'Temp'
ASSETS = DATA / 'Assets'
BRIDGE = Path(os.environ['KKS_GAME']) / 'BepInEx/plugins/KKSCardManager'
LOG_PATH = DATA / 'KKS_Az_运行日志.txt'
FALLBACK_LOG_PATH = Path(tempfile.gettempdir()) / 'KKS_Az_运行日志_启动诊断.txt'
_ACTIVE_LOG_PATH = LOG_PATH
_LOG_WRITE_WARNING_SHOWN = False


def log(message, percent=None, level='INFO'):
    """Always persist logs, including when stdout is redirected by an IDE."""
    global _ACTIVE_LOG_PATH, _LOG_WRITE_WARNING_SHOWN
    stamp = datetime.now().strftime('%Y-%m-%d %H:%M:%S.%f')[:-3]
    mark = f'[{percent:3d}%] ' if percent is not None else ''
    line = f'[{stamp}] [{level}] {mark}{message}'

    try:
        print(line, flush=True)
    except Exception:
        pass

    # Only skip the file write if a launcher explicitly confirms that it is
    # already capturing stdout/stderr into this same log.
    if os.environ.get('KKS_AZ_LOG_HANDLED_BY_LAUNCHER') == '1':
        return

    for candidate in (_ACTIVE_LOG_PATH, FALLBACK_LOG_PATH):
        try:
            candidate.parent.mkdir(parents=True, exist_ok=True)
            with candidate.open('a', encoding='utf-8') as stream:
                stream.write(line + '\n')
            _ACTIVE_LOG_PATH = candidate
            return
        except OSError as exc:
            if not _LOG_WRITE_WARNING_SHOWN:
                _LOG_WRITE_WARNING_SHOWN = True
                try:
                    print(
                        f'[WARN] 无法写入日志 {candidate}: {exc}',
                        file=sys.stderr,
                        flush=True,
                    )
                except Exception:
                    pass


def log_exception(context, exc):
    log(f'{context}: {type(exc).__name__}: {exc}', level='ERROR')
    for line in traceback.format_exc().rstrip().splitlines():
        log(f'  {line}', level='ERROR')


log('========== KKS Az 启动 ==========')
log(f'Python：{sys.version.split()[0]}；解释器：{sys.executable}')
log(f'入口脚本：{Path(__file__).resolve()}')
log(f'当前工作目录：{Path.cwd()}')
log(f'日志文件：{LOG_PATH}')
log(f'备用日志文件：{FALLBACK_LOG_PATH}')

# Import only after the startup logger is ready. studio.py itself loads
# profiles.json at import time, so missing files must be logged here.
try:
    import studio as az_app
    from studio import (
        SETTINGS, characters, rpc, MATERIALS, AX_MAPS,
        set_skin_shader_preserving_albedo,
    )
except Exception as exc:
    log_exception('导入 studio 失败，尚未连接 Studio，也没有修改场景', exc)
    log(
        '请确认 studio.py、profiles.json 和 assets 文件夹'
        '位于依赖模块要求的位置。',
        level='ERROR',
    )
    raise SystemExit(2)

log(f'依赖模块：{Path(az_app.__file__).resolve()}')
log(f'预设文件：{az_app.HERE / "profiles.json"}')
log(f'依赖资源目录：{ASSETS}')
log(f'预设名称：{list(SETTINGS.get("profiles", {}).keys())}')
log('studio 导入成功。')


def _rpc_payload_summary(payload):
    if not isinstance(payload, dict) or not payload:
        return ''
    useful = (
        'objectId', 'materialName', 'propertyName', 'path', 'name',
        'position', 'intensity', 'range', 'lightType', 'floatValue',
        'scale', 'color', 'enable', 'shadow',
    )
    parts = []
    for key in useful:
        if key in payload:
            value = repr(payload[key])
            if len(value) > 180:
                value = value[:177] + '...'
            parts.append(f'{key}={value}')
    return ' (' + ', '.join(parts) + ')' if parts else ''


_skin_writes = ContextVar('skin_writes', default=None)


def rpc_logged(action, payload=None):
    """Log Studio bridge requests, elapsed time, and failures."""
    summary = _rpc_payload_summary(payload)
    started = time.monotonic()
    log(f'RPC -> {action}{summary}', level='DEBUG')
    try:
        if payload is None:
            result = rpc(action)
        else:
            result = rpc(action, payload)
    except Exception as exc:
        elapsed = (time.monotonic() - started) * 1000
        log(
            f'RPC !! {action} ({elapsed:.0f} ms): '
            f'{type(exc).__name__}: {exc}',
            level='ERROR',
        )
        raise
    elapsed = (time.monotonic() - started) * 1000
    writes = _skin_writes.get()
    if writes is not None and payload and action in (
            'studio_set_chara_material', 'studio_set_chara_material_texture',
            'studio_set_chara_material_texture_transform'):
        writes.append(payload)
    log(f'RPC OK {action} ({elapsed:.0f} ms)', level='DEBUG')
    if action in ('studio_list_chara_materials', 'studio_set_chara_material_shader'):
        try:
            detail = json.dumps(result, ensure_ascii=False)
        except (TypeError, ValueError):
            detail = repr(result)
        if len(detail) > 10000:
            detail = detail[:10000] + '... [truncated]'
        log(f'RPC DATA {action}: {detail}', level='DEBUG')
    return result


# Skin helpers and characters() resolve rpc from studio module globals.
# Keep the original transport in this module's imported `rpc` name, then wrap
# the dependency module so all its internal calls are logged.
az_app.rpc = rpc_logged


def nodes():
    result = []
    def walk(items):
        for item in items:
            result.append(item)
            walk(item.get('children') or [])
    walk(rpc_logged('tree')['nodes'])
    return result


CHARACTER_TYPES = {
    'OCICharFemale': '女性',
    'OCICharMale': '男性',
}


def character_gender(character):
    return CHARACTER_TYPES.get(character.get('type'), '其他')


def standard_characters(available):
    return [c for c in available if c.get('type') in CHARACTER_TYPES]


def list_characters(available):
    if not available:
        log('Studio 中没有找到角色。')
        return
    for c in available:
        gender = character_gender(c)
        log(f"角色 [{c['id']}] {c['name'].strip()}（{gender} / {c.get('type', '未知类型')}）")


def latest_character(available, gender=None):
    candidates = standard_characters(available)
    if gender is not None:
        candidates = [c for c in candidates if c.get('type') == gender]
    if not candidates:
        return []
    return [max(candidates, key=lambda c: int(c['id']))]


def choose_by_mode(available, mode):
    female_type = 'OCICharFemale'
    male_type = 'OCICharMale'
    if mode == 'latest':
        return latest_character(available)
    if mode == 'latest_female':
        return latest_character(available, female_type)
    if mode == 'latest_male':
        return latest_character(available, male_type)
    if mode == 'all_female':
        return [c for c in available if c.get('type') == female_type]
    if mode == 'all_male':
        return [c for c in available if c.get('type') == male_type]
    if mode == 'all':
        return standard_characters(available)
    raise ValueError(f'未知角色选择模式：{mode}')


def interactive_choose(args, available):
    print()
    print('=' * 48)
    print('          KKS Az 角色一键套用工具')
    print('=' * 48)
    print('  1. 最近加入的角色（男女不限）')
    print('  2. 最近加入的女性角色')
    print('  3. 最近加入的男性角色')
    print('  4. 全部女性角色')
    print('  5. 全部男性角色')
    print('  6. 全部角色（男女）')
    print('  7. 按角色编号指定')
    print('  8. 按角色名称指定')
    print('  9. 查看当前角色列表')
    print('  0. 退出')
    print('-' * 48)

    modes = {
        '1': 'latest',
        '2': 'latest_female',
        '3': 'latest_male',
        '4': 'all_female',
        '5': 'all_male',
        '6': 'all',
    }

    while True:
        try:
            choice = input('请选择操作 [0-9]：').strip()
        except EOFError:
            log('无法读取控制台输入，取消交互菜单。', level='WARNING')
            return choose_by_mode(available, 'latest')

        if choice == '0':
            log('用户选择退出，未修改场景。')
            return []
        if choice in modes:
            selected = choose_by_mode(available, modes[choice])
            if selected:
                return selected
            print('没有找到符合条件的角色，请先在 Studio 中加载角色。')
            continue
        if choice == '7':
            list_characters(available)
            raw_id = input('请输入角色编号：').strip()
            try:
                object_id = int(raw_id)
            except ValueError:
                print('编号必须是整数。')
                continue
            selected = [
                c for c in standard_characters(available)
                if int(c['id']) == object_id
            ]
            if selected:
                return selected
            print(f'没有找到编号为 {object_id} 的标准男女角色。')
            continue
        if choice == '8':
            name = input('请输入角色名称或名称片段：').strip()
            if not name:
                print('名称不能为空。')
                continue
            selected = [
                c for c in standard_characters(available)
                if name.casefold() in c.get('name', '').casefold()
            ]
            if len(selected) == 1:
                return selected
            if len(selected) > 1:
                print('名称匹配到多个角色，请按编号选择：')
                list_characters(selected)
            else:
                print('没有匹配到角色。')
            continue
        if choice == '9':
            list_characters(available)
            continue
        print('无效选项，请输入 0 到 9。')


def choose(args, available=None):
    if available is None:
        log('正在读取 Studio 角色列表…', level='DEBUG')
        available = characters()
        log(f'Studio 当前返回 {len(available)} 个角色。', level='DEBUG')

    if args.list:
        list_characters(available)
        return []

    if args.id is not None:
        selected = [c for c in available if int(c['id']) == args.id]
    elif args.name:
        selected = [
            c for c in standard_characters(available)
            if args.name.casefold() in c.get('name', '').casefold()
        ]
    elif args.all:
        selected = choose_by_mode(available, 'all')
    elif args.all_female:
        selected = choose_by_mode(available, 'all_female')
    elif args.all_male:
        selected = choose_by_mode(available, 'all_male')
    elif args.latest_female:
        selected = choose_by_mode(available, 'latest_female')
    elif args.latest_male:
        selected = choose_by_mode(available, 'latest_male')
    else:
        selected = choose_by_mode(available, 'latest')

    if not selected:
        raise RuntimeError('没有找到目标角色。先把角色加载进 Studio，或运行 --list。')
    if any(c.get('type') not in CHARACTER_TYPES for c in selected):
        raise RuntimeError('目标包含非标准 KKS 男女角色对象，已停止以避免误改其他物件。')
    if args.name and len(selected) != 1:
        raise RuntimeError('名字匹配到多名角色，请用 --list 查看编号，再用 --id 指定。')
    return selected



def audit_character_materials(character):
    """Inventory all visible renderer/material pairs without changing the scene."""
    oid = character['id']
    log(f"开始盘点角色 [{oid}] {character['name'].strip()} 的 Renderer / Material…")
    result = rpc_logged('studio_list_chara_materials', {'objectId': oid})
    renderers = result.get('renderers') or []

    rows = []
    material_renderers = {}
    for renderer in renderers:
        renderer_name = renderer.get('renderer', '<unknown renderer>')
        for material in renderer.get('materials') or []:
            material_name = material.get('material', '<unknown material>')
            shader = material.get('shader', '<unknown shader>')
            props = material.get('commonProps') or []
            rows.append({
                'renderer': renderer_name,
                'material': material_name,
                'shader': shader,
                'props': props,
            })
            material_renderers.setdefault(material_name, set()).add(renderer_name)

    if not rows:
        raise RuntimeError(
            f"角色 [{oid}] 的材质盘点结果为空；"
            "为避免在无法确认材质分布时继续修改，已停止。"
        )

    expected = MATERIALS.get(character.get('type'), {})
    base_names = set(expected.values())
    skin_like = []
    for row in rows:
        material_name = row['material'].casefold()
        renderer_name = row['renderer'].casefold()
        if (
            row['material'] in base_names
            or 'body' in material_name
            or 'skin' in material_name
            or 'dankon' in material_name
            or 'dan_f' in material_name
            or 'body' in renderer_name
        ):
            skin_like.append(row)

    lines = [
        f"角色：{character['name'].strip()}",
        f"Object ID：{oid}",
        f"角色类型：{character.get('type')}",
        f"API 总 Renderer 数：{result.get('totalRenderers', len(renderers))}",
        f"API 总 Material 数：{result.get('totalMaterials', len(rows))}",
        f"本次返回 Material 数：{result.get('returnedMaterials', len(rows))}",
        "",
        "=== 疑似身体 / 皮肤相关材质（仅盘点，不自动修改）===",
    ]

    for row in skin_like:
        owners = sorted(material_renderers.get(row['material'], set()))
        shared = len(owners) > 1
        marker = "【跨 Renderer 共用，禁止按名称批量修改】" if shared else ""
        lines.append(
            f"Renderer: {row['renderer']} | Material: {row['material']} | "
            f"Shader: {row['shader']} {marker}"
        )
        if shared:
            lines.append("  共用 Renderer: " + ", ".join(owners))

    lines.extend(["", "=== 全部 Renderer / Material 明细 ==="])
    for row in rows:
        lines.append(
            f"Renderer: {row['renderer']}\n"
            f"Material: {row['material']}\n"
            f"Shader: {row['shader']}\n"
            f"Properties: {row['props']}\n"
            + "-" * 64
        )

    # Explain the known ambiguity found in the supplied inventory.
    body_name_rows = {}
    for row in rows:
        if row['material'].casefold() in ('body1', 'body01'):
            body_name_rows.setdefault(row['material'], set()).add(row['renderer'])

    lines.extend(["", "=== 自动处理安全性判断 ==="])
    for material_name, owners in sorted(body_name_rows.items()):
        lines.append(
            f"{material_name}: 出现在 {len(owners)} 个 Renderer："
            + ", ".join(sorted(owners))
        )
        lines.append(
            "  当前 studio.py 的材质修改接口只按 materialName 定位，"
            "没有已验证的 rendererName 参数；因此本脚本不会自动改它。"
        )

    for row in rows:
        if row['material'] in ('cm_m_dankon', 'cm_m_dan_f'):
            lines.append(
                f"{row['material']}: Shader={row['shader']}，"
                "属于额外独立材质；虽然名称/Shader 看似皮肤相关，"
                "但 UV 与用途尚未确认，暂不自动切换。"
            )

    lines.extend([
        "",
        "=== 原始对象类型对应的默认材质（置换后不一定适用）===",
        *[f"{part}: {name}" for part, name in expected.items()],
        "",
        "说明：本报告不会修改任何材质。body1/body01 被多个 Renderer 共用，"
        "盲目按材质名替换可能连衣服、手套或鞋子一起改变。",
    ])

    report_path = DATA / f"KKS_Az_材质诊断_{oid}.txt"
    report_path.write_text("\n".join(lines), encoding="utf-8")
    log(
        f"材质盘点完成：{len(renderers)} 个 Renderer，{len(rows)} 个返回材质；"
        f"报告已保存：{report_path}"
    )

    # Surface the specific body candidates in the console log.
    for material_name in ('body1', 'body01', 'cm_m_dankon', 'cm_m_dan_f'):
        matches = [row for row in rows if row['material'] == material_name]
        if matches:
            owners = sorted({row['renderer'] for row in matches})
            log(
                f"额外身体候选 {material_name}：Renderer={owners}；"
                "当前仅记录，不自动修改。",
                level='WARNING',
            )

    return result



def detect_skin_layout(character, inventory):
    """Detect body and face independently from actual material names."""
    actual_materials = {
        material.get('material')
        for renderer in inventory.get('renderers', [])
        for material in renderer.get('materials', [])
        if material.get('material')
    }

    body_candidates = {'female': 'cf_m_body', 'male': 'cm_m_body'}
    face_candidates = {'female': 'cf_m_face_00', 'male': 'cm_m_face_00'}
    found_bodies = [(kind, name) for kind, name in body_candidates.items()
                    if name in actual_materials]
    found_faces = [(kind, name) for kind, name in face_candidates.items()
                   if name in actual_materials]

    # Only fall back on known skin renderers. Clothes and accessories often
    # contain unrelated materials named body1, Body or body01.
    for matches, renderers, prefix in (
        (found_bodies, {'o_body_a', 'o_body', 'cf_o_body', 'cm_o_body'}, '_m_body'),
        (found_faces, {'cf_o_face', 'cm_o_face', 'o_face'}, '_m_face')):
        if matches:
            continue
        aliases = set()
        for renderer in inventory.get('renderers', []):
            if renderer.get('renderer', '').casefold() not in renderers:
                continue
            for material in renderer.get('materials', []):
                name = material.get('material', '')
                kind = {'cf': 'female', 'cm': 'male'}.get(name[:2].casefold())
                suffix = name[2:].casefold()
                if kind and (suffix == prefix or (suffix.startswith(prefix + '_')
                                                   and suffix[len(prefix) + 1:].isdigit())):
                    aliases.add((kind, name))
        matches.extend(sorted(aliases))
    # Some ported heads split the face, tongue and neck on the same
    # renderer. Only take the face suffix when the material is skin.
    heads, necks = set(), set()
    for renderer in inventory.get('renderers', []):
        if renderer.get('renderer', '').casefold() not in {'cf_o_face', 'cm_o_face', 'o_face'}:
            continue
        for material in renderer.get('materials', []):
            name = material.get('material', '')
            kind = {'cf': 'female', 'cm': 'male'}.get(name[:2].casefold())
            if not kind or not name[2:].casefold().startswith('_m_face_'):
                continue
            if 'skin' not in (material.get('shader') or '').casefold():
                continue
            if name[2:].casefold() == '_m_face_neck':
                necks.add((kind, name))
            else:
                heads.add((kind, name))
    if not found_faces:
        found_faces.extend(sorted(heads))
    if len(found_bodies) != 1 or len(found_faces) != 1:
        related = sorted(
            name for name in actual_materials
            if name in {
                'cf_m_body', 'cm_m_body', 'cf_m_face_00', 'cm_m_face_00',
                'cm_m_dankon', 'cm_m_dan_f',
            }
        )
        raise RuntimeError(
            f"无法唯一识别角色 [{character['id']}] 的身体/面部材质。"
            f"身体候选={found_bodies or '未找到'}；"
            f"面部候选={found_faces or '未找到'}；"
            f"实际相关材质={related or '无'}。"
            "需要分别找到且只找到一个基础身体材质和一个基础面部材质；"
            "为避免误改，该角色已跳过。"
        )

    body_layout, body_material = found_bodies[0]
    face_layout, face_material = found_faces[0]
    body_profile = 'ax_detail' if body_layout == 'female' else 'soft_matte'
    custom_face = face_material.casefold() != face_candidates[face_layout]
    face_profile = 'ax_detail' if face_layout == 'female' and not custom_face else 'soft_matte'
    layout_name = body_layout if body_layout == face_layout else 'hybrid'
    uses_ax_parts = [
        part for part, kind in (('body', body_layout), ('face', face_layout))
        if kind == 'female' and not (part == 'face' and custom_face)
    ]

    owners = {}
    for renderer in inventory.get('renderers', []):
        renderer_name = renderer.get('renderer', '<unknown>')
        for material in renderer.get('materials', []):
            material_name = material.get('material')
            if material_name:
                owners.setdefault(material_name, set()).add(renderer_name)

    materials = {'body': body_material, 'face': face_material}
    if necks:
        if len(necks) != 1 or next(iter(necks))[0] != face_layout:
            raise RuntimeError(f'颈部材质无法唯一匹配面部：{sorted(necks)}')
        materials['neck'] = next(iter(necks))[1]
        log(f"检测到独立颈部 {materials['neck']}，保留原图并匹配皮肤光泽。")
    evidence = {
        'layout': layout_name,
        'body_layout': body_layout,
        'face_layout': face_layout,
        'body_profile': body_profile,
        'face_profile': face_profile,
        'neck_profile': 'soft_matte',
        'custom_face': custom_face,
        'profile': body_profile if body_profile == face_profile else
                   f'body={body_profile}, face={face_profile}',
        'materials': materials,
        'uses_ax_parts': uses_ax_parts,
        'owners': {name: sorted(owners.get(name, set()))
                   for name in materials.values()},
        'effective_character': None,
    }

    # The original dependency only supports one type for both body and face.
    if layout_name in ('female', 'male'):
        effective = dict(character)
        effective['type'] = (
            'OCICharFemale' if layout_name == 'female' else 'OCICharMale'
        )
        evidence['effective_character'] = effective

    original_type = character.get('type')
    log(
        f"实际模型识别：角色 [{character['id']}] {character['name'].strip()}；"
        f"原始对象类型={original_type}；身体={body_material}/{body_layout}"
        f"（{body_profile}）；面部={face_material}/{face_layout}"
        f"（{face_profile}）；整体布局={layout_name}。"
    )
    if layout_name == 'hybrid':
        log(
            "检测到混合材质布局：身体与面部分别应用预设；"
            "不会把女性 AX 身体贴图套到男性身体材质上。",
            level='WARNING',
        )
    elif original_type != evidence['effective_character']['type']:
        log(
            f"检测到角色置换：对象类型 {original_type} 与实际材质布局不一致；"
            "本次按实际材质处理。",
            level='WARNING',
        )

    extras = sorted(name for name in actual_materials
                    if name in ('cm_m_dankon', 'cm_m_dan_f'))
    if extras:
        log(
            f"检测到额外独立材质 {extras}；UV/用途尚未确认，本次保持原样。",
            level='WARNING',
        )

    report_path = DATA / f"KKS_Az_材质诊断_{character['id']}.txt"
    try:
        with report_path.open('a', encoding='utf-8') as stream:
            stream.write("\n\n=== 实际身体/面部材质识别 ===\n")
            stream.write(f"原始 Studio 对象类型：{original_type}\n")
            stream.write(f"整体布局：{layout_name}\n")
            stream.write(
                f"身体：{body_material}；布局={body_layout}；预设={body_profile}；"
                f"Renderer={', '.join(evidence['owners'][body_material])}\n"
            )
            stream.write(
                f"面部：{face_material}；布局={face_layout}；预设={face_profile}；"
                f"Renderer={', '.join(evidence['owners'][face_material])}\n"
            )
            stream.write(f"AX 细节贴图部位：{uses_ax_parts or '无'}\n")
            stream.write(
                f"额外材质：{extras or '无'}；未自动修改，UV/用途尚未确认。\n"
            )
    except OSError as exc:
        log(f"追加模型识别信息到材质报告失败：{exc}", level='WARNING')

    return evidence

AZ = 'Az/StandardSkin'
NATIVE_SKIN = {'Shader Forge/main_skin', 'Koikano/main_skin'}
# Vanilla Plus shares the native detail slots. It is not a stock AX map source.
NATIVE_OVERLAY_SKINS = NATIVE_SKIN | {
    'xukmi/SkinPlus', 'xukmi/SkinPlusReflect',
    'xukmi/SkinPlusTess', 'xukmi/SkinPlusTessReflect',
}


def renderer_state(oid, layout):
    names = {name for group in layout['owners'].values() for name in group}
    result = rpc_logged('studio_list_chara_renderers', {'objectId': oid, 'includeDisabled': True})
    active = set()
    for entry in result['renderers']:
        name = entry['rendererName']
        if name not in names:
            continue
        if entry.get('origin', '').startswith(('accessory:', 'hair:', 'clothes:')):
            raise RuntimeError(f'同名皮肤材质还用于 {entry["origin"]}/{name}，无法单独写入')
        if entry.get('enabled'):
            active.add(name)
    return active


def skin_shaders(inventory, layout):
    result = {}
    for part, name in layout['materials'].items():
        entries = [(r['renderer'], m['shader']) for r in inventory['renderers']
                   for m in r.get('materials', []) if m['material'] == name]
        owners = {owner for owner, _ in entries}
        shaders = {shader for _, shader in entries}
        if owners != set(layout['owners'][name]) or len(shaders) != 1 or not all(shaders):
            raise RuntimeError(f'{part}/{name} 的渲染器缺失、重建或同名冲突：{entries}')
        result[part] = next(iter(shaders))
    return result


def verify_parts(oid, layout, expected, active):
    current = rpc_logged('studio_list_chara_materials', {'objectId': oid})
    try:
        after = skin_shaders(current, layout)
    except RuntimeError as exc:
        raise SkinRebuilt(str(exc)) from exc
    missing = active - renderer_state(oid, layout)
    if missing or after != expected:
        raise SkinRebuilt(f'材质不完整：期望 {expected}，实际 {after}，失效渲染器 {sorted(missing)}')
    log(f'角色 [{oid}] 身体、脸部及原渲染器已核对：{after}')


def apply_ax_part_finish(oid, material, part, report=None, keep_source_maps=False):
    """Apply existing AX micro-gloss and detail tuning to one female-UV part."""
    label = '身体' if part == 'body' else '面部'
    normal_tile = 112 if part == 'body' else 60
    gloss_tile = 32 if part == 'body' else 24
    log(
        f'开始配置{label} AX 细节：{material}，'
        f'Normal tile={normal_tile}，Gloss tile={gloss_tile}'
    )
    if report:
        report(1 if part == 'body' else 2, f'正在设置{label}肤质与光泽…')

    microgloss = ASSETS / f'{part}_microgloss_ax.png'
    if not microgloss.is_file():
        raise FileNotFoundError(microgloss)
    rpc_logged('studio_set_chara_material_texture', {
        'objectId': oid, 'materialName': material,
        'propertyName': 'MetallicGlossMapDetail', 'path': str(microgloss),
    })
    tiles = [('MetallicGlossMapDetail', gloss_tile)]
    if not keep_source_maps:
        tiles.insert(0, ('NormalMapDetail', normal_tile))
    for prop, tile in tiles:
        rpc_logged('studio_set_chara_material_texture_transform', {
            'objectId': oid, 'materialName': material,
            'propertyName': prop, 'scale': [tile, tile],
        })

    values = {
        'Glossiness': .52 if part == 'body' else .48,
        'Metallic': 0,
        'IndirectSpecularIntensity': .25,
        'DetailGlossinessBlend': .55,
        'DetailGlossinessBlendType': 0,
        'NormalMapScale': .15 if part == 'body' else .10,
        'DetailNormalMapScale': .12 if part == 'body' else .15,
        'ShadowIntensity': .10,
        'ShadowDarkControl': 1,
        'ShadowReceiveControl': 1,
        'ShadowTransitionPower': .25,
        'DrawnShadowStrength': .16,
        'OcclusionStrength': .16 if part == 'body' else .14,
        'LiquidAll': 0,
    }
    if part == 'face':
        values.update(DetailNormalMapScale2=.18, DetailSet2=1)
    for prop, value in values.items():
        set_float(oid, material, prop, value)
    rpc_logged('studio_set_chara_material', {
        'objectId': oid, 'materialName': material,
        'propertyName': 'DummyAmbient', 'color': [.10, .07, .07, 1],
    })
    log(f'{label} AX 细节配置完成：{material}')
    if report:
        report(2 if part == 'body' else 3, f'{label}材质已完成')


def set_float(oid, material, name, value):
    rpc_logged('studio_set_chara_material', {'objectId': oid, 'materialName': material,
               'propertyName': name, 'floatValue': float(value)})


def compatible_overlay(overlay, layout, part, shader, native):
    src = 'face' if part == 'neck' else part
    native = native and shader != AZ
    if native:
        settings = (overlay.get('native') or {}).get(src, {})
        if shader not in NATIVE_OVERLAY_SKINS:
            return {}
    else:
        settings = overlay.get(src, {})
    if not settings or part in layout['uses_ax_parts']:
        return settings
    guarded = part == 'neck' or (part == 'face' and layout.get('custom_face'))
    textures, transforms = {}, {}
    floats = dict(settings.get('floats', {}))
    for prop, path in settings.get('textures', {}).items():
        tx = settings.get('transforms', {}).get(prop, {})
        tile = (prop in (('NormalMapDetail',) if native else ('NormalMapDetail', 'NormalMapDetail2', 'AlbedoMapDetail2'))
                and min(tx.get('scale', (1, 1))) >= 4)
        # Retain explicit external maps selected for a male layout. Never
        # project the shipped female atlases onto other UVs.
        if tile or (not guarded and Path(path).resolve().is_relative_to((ASSETS/'Custom').resolve())):
            textures[prop] = path
            if tx:
                transforms[prop] = tx
    if not native:
        if 'AlbedoMapDetail2' not in textures:
            floats.pop('DetailAlbedoBlend2', None)
            floats.pop('DetailAlbedoBlendType', None)
        if 'NormalMapDetail2' in textures:
            # Az's default red mask suppresses the second set. This tiny
            # white mask contains no location-dependent data.
            if 'DetailMask' not in textures:
                textures['DetailMask'] = str(ASSETS / 'face_detailmask_preset.png')
                transforms['DetailMask'] = {'scale':[1.,1.], 'offset':[0.,0.]}
            floats.setdefault('DetailSet2', 1.)
        else:
            floats.pop('DetailSet2', None)
            floats.pop('DetailNormalMapScale2', None)
        if 'MetallicGlossMapDetail' not in textures and 'DetailGlossinessBlend' in floats:
            floats['DetailGlossinessBlend'] = 0.
    elif 'NormalMapDetail' not in textures:
        floats.pop('DetailNormalMapScale', None)
    log(f'{part} 独立 UV，保留底图和妆容，兼容细节 {list(textures)}。')
    return dict(settings, textures=textures, transforms=transforms, floats=floats)


def prefer_card_detail(settings, mode, shader, inputs):
    """Keep unique first-layer normals. Fill placeholder slots and refresh stock tiles."""
    prop = 'NormalMapDetail'
    path = settings.get('textures', {}).get(prop)
    if not path or Path(path).parent != ASSETS or mode == 'ax':
        return settings
    old = inputs.get(prop)
    if mode != 'source':
        if not old or shader in NATIVE_SKIN or az_app.matching_texture(old, Path(path), prop):
            return settings
        from PIL import Image
        with Image.open(old) as tile:
            if max(tile.size) <= 4 or all(hi-lo <= 1 for lo, hi in tile.convert('RGBA').getextrema()):
                return settings
    clean = dict(settings)
    for group in ('textures','transforms'):
        clean[group] = {k:v for k,v in settings.get(group,{}).items() if k != prop}
    return clean


def protect_custom_grain(settings, inputs):
    """The blend mode is shared by both Az detail albedo slots."""
    own = ASSETS / 'skin_grain_ag.png'
    prop = 'AlbedoMapDetail2'
    planned = settings.get('textures', {}).get(prop)
    bound = inputs.get(prop)
    ours = bool(bound and own.is_file() and az_app.matching_texture(bound, own, prop))
    if not planned:
        if ours and 'DetailAlbedoBlend2' not in settings.get('floats', {}):
            return dict(settings, floats=dict(settings.get('floats', {}), DetailAlbedoBlend2=0.))
        return settings
    if Path(planned) != own:
        return settings
    if (not bound or ours) and not inputs.get('AlbedoMapDetail'):
        return settings
    # Do not overwrite an authored detail color or change its blend mode.
    log('保留原卡细节颜色，使用平铺细节法线。')
    result = dict(settings)
    for group, names in [('textures', {prop}), ('transforms', {prop}),
                         ('floats', {'DetailAlbedoBlendType', 'DetailAlbedoBlend2'})]:
        result[group] = {k:v for k,v in settings.get(group, {}).items() if k not in names}
    return result


def plan_ax_maps(part, shader, mode, original, overrides):
    if mode == 'source':
        return {}
    use_ax = mode == 'ax' or shader in NATIVE_SKIN
    # Custom and already-converted parts retain their maps independently.
    # Only fill an absent normal slot. The explicit preset always wins.
    maps = {}
    for prop, filename in AX_MAPS[part].items():
        if prop in overrides:
            continue
        if use_ax or (prop in ('NormalMap', 'NormalMapDetail') and prop not in original):
            maps[prop] = ASSETS / filename
    return maps


def apply_base_part(oid, layout, part, maps, report):
    material = layout['materials'][part]
    for prop, path in maps.items():
        rpc_logged('studio_set_chara_material_texture', {
            'objectId': oid, 'materialName': material, 'propertyName': prop, 'path': str(path)})
    if part == 'face' and 'NormalMap' in maps:
        rpc_logged('studio_set_chara_material_texture_transform', {
            'objectId': oid, 'materialName': material, 'propertyName': 'NormalMap', 'offset': [0, .01]})
    section = 'face' if part == 'neck' else part
    for prop, value in SETTINGS['profiles'][layout[part + '_profile']][section].items():
        set_float(oid, material, prop, value)
    if part in layout['uses_ax_parts']:
        apply_ax_part_finish(oid, material, part, report, keep_source_maps='NormalMapDetail' not in maps)


class SkinRebuilt(RuntimeError):
    pass


def is_sheen(overlay):
    texture = overlay.get('body', {}).get('textures', {}).get('OverTex', '')
    return overlay.get('light_profile') in ('sheen', 'sheen_hdr') or Path(texture).parent.name == 'reflective_doll_wet_sheen_20261213'


def record_skin(oid, layout, shaders, writes):
    # Only verified Studio writes are entered into the card's ME records.
    # Avoid persisting temporary exports of the user's own albedo or makeup.
    headers = []
    records = {}
    root = ASSETS.resolve()
    for part, material in layout['materials'].items():
        owners = layout['owners'][material]
        if len(owners) != 1:
            raise RuntimeError(f'{material} 对应多个渲染器，保留当前画面并跳过场景写入')
        headers.append(('M', material, owners[0], shaders[part]))
    for payload in writes:
        mat, prop = payload['materialName'], payload['propertyName']
        if payload['objectId'] != oid or mat not in layout['materials'].values():
            continue
        for field, tag in (('floatValue','F'), ('color','C'), ('scale','S'), ('offset','O'), ('path','T')):
            if field not in payload:
                continue
            key = tag, mat, prop
            if tag == 'T':
                path = Path(payload[field]).resolve()
                if not path.is_relative_to(root) or path.suffix.casefold() != '.png':
                    records.pop(key, None)
                    continue
                from library import stage
                records[key] = (*key, str(stage(path)))
            else:
                records[key] = key
    entries = headers + list(records.values())
    if any(any(c in s for c in '\t\r\n') for entry in entries for s in entry):
        raise RuntimeError('材质记录包含无法识别的分隔符')
    hair_request(oid, 'skin', entries)


def apply_skin(character, report, skin_layout, keep_source_maps=False, *,
               overlay=None, texture_mode=None, preserve_native=False):
    token = _skin_writes.set([])
    try:
        return _apply_with_retry(character, report, skin_layout, keep_source_maps,
                                 overlay=overlay, texture_mode=texture_mode,
                                 preserve_native=preserve_native)
    finally:
        _skin_writes.reset(token)


def _apply_with_retry(character, report, skin_layout, keep_source_maps=False, *,
                      overlay=None, texture_mode=None, preserve_native=False):
    try:
        return write_skin(character, report, skin_layout, keep_source_maps,
                          overlay=overlay, texture_mode=texture_mode, preserve_native=preserve_native)
    except SkinRebuilt:
        if _skin_writes.get() is not None:
            _skin_writes.get().clear()
        log('Studio 刚刚重建皮肤，按更新后的脸部和身体重新补写一次。', level='WARNING')
        time.sleep(.35)
        current = rpc_logged('studio_list_chara_materials', {'objectId': character['id']})
        updated = detect_skin_layout(character, current)
        return write_skin(character, report, updated, keep_source_maps, overlay=overlay,
                          texture_mode=texture_mode, preserve_native=preserve_native, retry=True)


def write_skin(character, report, skin_layout, keep_source_maps=False, *,
               overlay=None, texture_mode=None, preserve_native=False, retry=False):
    oid = character['id']
    layout = skin_layout
    overlay = overlay or {}
    mode = texture_mode or ('source' if keep_source_maps else 'ax')
    # Saving a scene or setting character gloss can rebuild just one part.
    # Sample the actual pair after these operations, immediately before writing.
    skin = overlay.get('skin') or {}
    if skin and not retry:
        rpc_logged('studio_chara_set_skin', {'objectId': oid, **{k: float(v) for k, v in skin.items()}})
        time.sleep(.12)
    inventory = rpc_logged('studio_list_chara_materials', {'objectId': oid})
    shaders = skin_shaders(inventory, layout)
    enabled = renderer_state(oid, layout)
    # Ported heads commonly supply their final color inside the original
    # shader. A bare Az conversion can turn their face gray despite a valid
    # albedo. Keep that shader for the automatic path, even with an AX body.
    guarded = {part for part in shaders if part == 'neck' or
               (part == 'face' and layout.get('custom_face'))}
    targets = {part: shader if preserve_native or part in guarded else AZ
               for part, shader in shaders.items()}
    overrides = {p: compatible_overlay(overlay, layout, p, s, targets[p] != AZ)
                 for p, s in shaders.items()}
    unsupported = {p for p, target in targets.items()
                   if target != AZ and target not in NATIVE_OVERLAY_SKINS}
    skipped_native = []
    for part in sorted(guarded | unsupported):
        log(f'{part} 沿用原卡着色器 {targets[part]}。')
        if part in unsupported and overlay:
            skipped_native.append(part + '/未知着色器')
    for settings in overrides.values():
        for filename in settings.get('textures', {}).values():
            if not Path(filename).is_file():
                raise FileNotFoundError(filename)
    with tempfile.TemporaryDirectory(prefix='az-parts-', dir=WORK) as folder:
        inputs, plans = {}, {}
        # Capture both parts before the first shader assignment. A bad head
        # must not leave a converted body with the character's old face.
        for part, material in layout['materials'].items():
            if targets[part] != AZ:
                if part in guarded and part not in unsupported:
                    inputs[part] = az_app.capture_inputs(oid, material, Path(folder) / part, ('MainTex',))
                continue
            changing = shaders[part] != AZ
            fields = az_app.ORIGINAL_INPUTS if changing else ('MainTex', 'NormalMap', 'NormalMapDetail')
            if not changing:
                fields += ('AlbedoMapDetail2',)
                if 'AlbedoMapDetail2' in overrides[part].get('textures', {}):
                    fields += ('AlbedoMapDetail',)
            inputs[part] = az_app.capture_inputs(oid, material, Path(folder) / part, fields)
            if not changing:
                overrides[part] = protect_custom_grain(overrides[part], inputs[part])
            if is_sheen(overlay):
                overrides[part] = prefer_card_detail(overrides[part], mode, shaders[part], inputs[part])
            plans[part] = {}
            if part in layout['uses_ax_parts']:
                plans[part] = plan_ax_maps(part, shaders[part], mode, inputs[part],
                                           overrides[part].get('textures', {}))
            log(f'{part}/{material}：{shaders[part]}，策略 {mode}，AX 补图 {list(plans[part])}')
        for part, maps in plans.items():
            material = layout['materials'][part]
            if shaders[part] != AZ:
                restored = set_skin_shader_preserving_albedo(oid, material, inputs[part])
                log(f'{material} 已切换 Az，恢复贴图 {restored}')
            apply_base_part(oid, layout, part, maps, report)
        skipped = skipped_native + apply_overlay(character, layout, overrides)
        time.sleep(.15)
        verify_parts(oid, layout, targets, enabled)
        if _skin_writes.get() is not None:
            try:
                recorded = {p:n for p,n in layout['materials'].items() if p not in unsupported}
                if recorded:
                    record_skin(oid, dict(layout, materials=recorded), shaders, _skin_writes.get())
            except (RuntimeError, OSError) as exc:
                log(f'当前画面已套用，但重开场景可能需要再次套用。原因：{exc}', level='WARNING')
                skipped.append('场景材质记录')
        for part, material in layout['materials'].items():
            expected = {prop: path for prop, path in inputs.get(part, {}).items()
                        if prop in ('MainTex', 'overtex1', 'overtex2', 'overtex3', 'AlphaMask')}
            expected.update(plans.get(part, {}))
            expected.update({prop: Path(filename) for prop, filename in
                             overrides[part].get('textures', {}).items() if f'{part}/{prop}' not in skipped})
            # On already-Az materials, no main texture or makeup has been
            # reassigned. Check preset maps and protect the base color.
            repaired = az_app.ensure_inputs(oid, material, expected, Path(folder))
            log(f'{material} 已核对 {len(expected)} 张贴图，补写 {repaired}')
        return skipped


def hair_request(oid, action, entries=()):
    directory = BRIDGE / 'Requests'
    if not directory.is_dir():
        raise RuntimeError('发丝接口尚未启动，请重启 Studio 后再试。')
    key = uuid.uuid4().hex
    temporary = directory / (key + '.tmp')
    request = directory / (key + '.request.txt')
    response = directory / (key + '.response.txt')
    try:
        body = [f'{action}\t{int(oid)}'] + ['\t'.join(row) for row in entries]
        temporary.write_text('\n'.join(body), encoding='utf-8')
        os.replace(temporary, request)
        deadline = time.monotonic() + (30 if action == 'skin' else 18)
        while not response.is_file():
            if time.monotonic() > deadline:
                raise RuntimeError('材质插件未响应，请确认已重启 Studio。')
            time.sleep(.08)
        lines = response.read_text(encoding='utf-8-sig').splitlines()
        if not lines or lines[0] != 'OK':
            raise RuntimeError(' '.join(lines[1:]) or '材质记录失败')
        for line in lines[1:]:
            log(f'场景材质 [{oid}] {line}' if action == 'skin' else f'发丝 [{oid}] {line}')
        if any('MainTex 处理失败' in line or 'MainTex 已改变' in line for line in lines):
            raise RuntimeError('部分发丝贴图未处理，详见上方各槽位记录。')
    finally:
        for path in (temporary, request, response):
            path.unlink(missing_ok=True)


def light_position(character, offset=None):
    info = next((n['objectInfo'] for n in nodes()
                 if (n.get('objectInfo') or {}).get('id') == character['id']), None)
    if info is None:
        raise RuntimeError('无法读取目标角色位置。')
    pos = info['transform']['pos']
    yaw = math.radians(info['transform']['rot'][1])
    if offset:
        dx, dy, dz = offset
        return [round(pos[0] + dx * math.cos(yaw) + dz * math.sin(yaw), 4),
                round(pos[1] + dy, 4),
                round(pos[2] - dx * math.sin(yaw) + dz * math.cos(yaw), 4)]
    original_yaw = math.radians(24.3315487)
    dx, dz = .77, .7
    lx = dx * math.cos(original_yaw) - dz * math.sin(original_yaw)
    lz = dx * math.sin(original_yaw) + dz * math.cos(original_yaw)
    return [round(pos[0] + lx * math.cos(yaw) + lz * math.sin(yaw), 4),
            round(pos[1] + 1.8, 4),
            round(pos[2] - lx * math.sin(yaw) + lz * math.cos(yaw), 4)]


def light_bridge_folder():
    return BRIDGE


def set_character_light(sheen=False, *, hdr=False):
    folder = light_bridge_folder()
    folder.mkdir(parents=True, exist_ok=True)
    command = folder / 'chara_light_command.txt'
    status = folder / 'chara_light_status.txt'
    payload = '0.89,18,31,1,0.973,0.954' if sheen else '0.88,20,45,1,0.95,0.92'
    if hdr:
        payload = '0.99,15,22,1,0.989,0.965'
    log(f'写入角色主光命令：{command}，参数={payload}', level='DEBUG')
    command.write_text(payload, encoding='ascii')
    deadline = time.monotonic() + 4
    while time.monotonic() < deadline:
        if status.exists() and status.stat().st_mtime >= command.stat().st_mtime:
            response = status.read_text(encoding='utf-8').strip()
            log(f'角色主光接口响应：{response}', level='DEBUG')
            if response.startswith('OK ') and response.endswith(payload):
                if command.read_text(encoding='ascii') == payload:
                    command.unlink(missing_ok=True)
                log('角色主光接口确认完成')
                return
        time.sleep(.25)
    raise RuntimeError(
        f'角色灯接口 4 秒内未响应。命令文件：{command}；状态文件：{status}。'
        '检查 Studio 中的 KKS_CardManager 灯光插件。'
    )


def set_point_light(character, *, offset=None, tag='AzSkinLight', tint=(1, .88, .83), power=.55, radius=2.8):
    oid = character['id']
    name = f'{tag}-{oid}'
    before = nodes()
    existing = [n for n in before if n.get('name') == name and
                (n.get('objectInfo') or {}).get('type') == 'OCILight']
    if existing:
        light_id = existing[0]['objectInfo']['id']
        log(f'复用已有补光灯：{name}，编号 [{light_id}]')
    else:
        log(f'未找到补光灯 {name}，准备创建新的点光源')
        old_ids = {(n.get('objectInfo') or {}).get('id') for n in before}
        rpc_logged('studio_add_light', {'lightType': 1})
        added = [n for n in nodes() if
                 (n.get('objectInfo') or {}).get('type') == 'OCILight' and
                 n['objectInfo']['id'] not in old_ids]
        if len(added) != 1:
            raise RuntimeError('新点光源已添加，但无法唯一识别其编号。')
        light_id = added[0]['objectInfo']['id']
        log(f'新点光源创建成功，编号 [{light_id}]，正在命名为 {name}')
        rpc_logged('studio_rename_node', {'objectId': light_id, 'name': name})
    folder = light_bridge_folder()
    folder.mkdir(parents=True, exist_ok=True)
    command = folder / 'chara_point_layer_command.txt'
    status = folder / 'chara_point_layer_status.txt'
    log(f'写入补光灯角色层命令：{command}，light_id={light_id}', level='DEBUG')
    command.write_text(str(light_id), encoding='ascii')
    deadline = time.monotonic() + 4
    while time.monotonic() < deadline:
        if status.exists() and status.stat().st_mtime >= command.stat().st_mtime:
            response = status.read_text(encoding='utf-8').strip()
            log(f'补光灯角色层接口响应：{response}', level='DEBUG')
            if response.startswith(f'OK id={light_id} '):
                if command.read_text(encoding='ascii') == str(light_id):
                    command.unlink(missing_ok=True)
                log(f'补光灯 [{light_id}] 已确认位于角色层')
                break
        time.sleep(.25)
    else:
        raise RuntimeError(f'点光源 {light_id} 的角色层接口未响应。')
    position = light_position(character, offset)
    log(f'设置补光灯 [{light_id}] 位置：{position}')
    rpc_logged('move_object', {'objectId': light_id, 'position': position})
    log(f'设置补光灯 [{light_id}] 属性：intensity={power}, range={radius}, shadow=False')
    rpc_logged('studio_set_light', {
        'objectId': light_id, 'intensity': power, 'range': radius,
        'color': [*tint, 1], 'enable': True, 'shadow': False})
    return light_id


def sheen_lights(character, *, hdr=False):
    # KKS resets light labels to their localized names on scene load.
    # Match the complete pair of precise offsets before reclaiming either ID.
    offsets = [(-.86, .79, .79), (.79, 1.08, -.69)]
    tags = ['AzSkinLight', 'AzSheenRim']
    lights = [n for n in nodes() if (n.get('objectInfo') or {}).get('type') == 'OCILight']
    expected = [f"{t}-{character['id']}" for t in tags]
    if not any(n.get('name') in expected for n in lights):
        matches = []
        for offset in offsets:
            target = light_position(character, offset)
            found = [n['objectInfo']['id'] for n in lights
                     if n.get('name') in ('ポイントライト', '点光源', 'Point Light')
                     and math.dist(n['objectInfo']['transform']['pos'], target) < .0002]
            if len(found) == 1:
                matches.append(found[0])
        if len(set(matches)) == 2:
            for light, name in zip(matches, expected):
                rpc_logged('studio_rename_node', {'objectId': light, 'name': name})
    # Retain the same light IDs and positions for both versions.
    if hdr:
        fill = set_point_light(character, offset=offsets[0],
                               tint=(1., .941, .89), power=.61, radius=2.65)
        rim = set_point_light(character, tag='AzSheenRim', offset=offsets[1],
                              tint=(.86, .927, 1.), power=.91, radius=2.94)
        return fill, rim
    fill = set_point_light(character, offset=offsets[0],
                           tint=(1., .85, .8), power=.52, radius=2.65)
    rim = set_point_light(character, tag='AzSheenRim', offset=offsets[1],
                          tint=(.68, .82, 1.), power=1.36, radius=2.94)
    return fill, rim




def validate_assets(skin_layouts):
    required = []
    module_assets = ASSETS
    ax_parts = sorted({
        part
        for layout in skin_layouts
        for part in layout.get('uses_ax_parts', [])
    })
    for part in ax_parts:
        required.append(ASSETS / f'{part}_microgloss_ax.png')
        required.extend(module_assets / filename for filename in AX_MAPS[part].values())

    missing = [path for path in required if not path.is_file()]
    if missing:
        missing_text = '\n'.join(f'  - {path}' for path in missing)
        raise FileNotFoundError(f'缺少必要的 AX 细节贴图文件：\n{missing_text}')
    for path in required:
        log(f'贴图资源已找到：{path}', level='DEBUG')


def apply_overlay(character, layout, overlay):
    """Apply optional GUI preset overrides after the original skin pipeline."""
    if not overlay:
        return []
    oid = character['id']
    skipped = []
    def optional_material_call(action, payload, part, prop):
        try:
            return rpc_logged(action, payload)
        except RuntimeError as exc:
            message = str(exc)
            if 'material or property not found' not in message:
                raise
            if action != 'studio_set_chara_material' or prop in ('Glossiness', 'DetailSet2', 'DetailNormalMapScale2'):
                raise
            skipped.append(f'{part}/{prop}')
            log(f'预设属性不受当前材质支持，已跳过：{part}/{prop}', level='WARN')
            return None
    for part in layout['materials']:
        settings = overlay.get(part) or {}
        material = layout['materials'][part]
        for prop, value in (settings.get('floats') or {}).items():
            optional_material_call('studio_set_chara_material', {
                'objectId': oid, 'materialName': material,
                'propertyName': prop, 'floatValue': float(value),
            }, part, prop)
        for prop, value in (settings.get('colors') or {}).items():
            if len(value) != 4:
                raise ValueError(f'{part}/{prop} 颜色必须是 RGBA 四个数值')
            optional_material_call('studio_set_chara_material', {
                'objectId': oid, 'materialName': material,
                'propertyName': prop, 'color': [float(x) for x in value],
            }, part, prop)
        for prop, filename in (settings.get('textures') or {}).items():
            path = Path(filename).expanduser().resolve()
            if not path.is_file():
                raise FileNotFoundError(f'{part}/{prop} 贴图不存在：{path}')
            optional_material_call('studio_set_chara_material_texture', {
                'objectId': oid, 'materialName': material,
                'propertyName': prop, 'path': str(path),
            }, part, prop)
        for prop, transform in (settings.get('transforms') or {}).items():
            args = {'objectId': oid, 'materialName': material,
                    'propertyName': prop}
            for key in ('scale', 'offset'):
                if key in transform:
                    if len(transform[key]) != 2:
                        raise ValueError(f'{part}/{prop} {key} 必须有两个数值')
                    args[key] = [float(x) for x in transform[key]]
            if 'scale' in args or 'offset' in args:
                optional_material_call('studio_set_chara_material_texture_transform', args, part, prop)
    log(f"角色 [{oid}] 图形界面预设覆盖参数已完成；跳过不兼容属性 {len(skipped)} 个：{skipped}")
    return skipped


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    choice = parser.add_mutually_exclusive_group()
    choice.add_argument('--id', type=int, help='Studio 角色编号')
    choice.add_argument('--name', help='角色名称片段')
    choice.add_argument('--all', action='store_true', help='场景中全部标准男女角色')
    choice.add_argument('--all-female', action='store_true', help='场景中全部女性角色')
    choice.add_argument('--all-male', action='store_true', help='场景中全部男性角色')
    choice.add_argument('--latest', action='store_true', help='最近加入的角色（男女不限）')
    choice.add_argument('--latest-female', action='store_true', help='最近加入的女性角色')
    choice.add_argument('--latest-male', action='store_true', help='最近加入的男性角色')
    parser.add_argument('--list', action='store_true', help='列出角色，不改动')
    parser.add_argument('--restore-hair', action='store_true', help='只还原所选角色发丝')
    parser.add_argument('--no-light', action='store_true', help='仅套用皮肤材质')
    parser.add_argument('--audit-only', action='store_true',
                        help='只盘点目标角色全部 Renderer / Material，不修改场景')
    parser.add_argument('--no-menu', action='store_true', help='即使在控制台中也不显示交互菜单')
    parser.add_argument('--preserve-native', action='store_true',
                        help='新角色保留原皮肤 Shader；已使用 Az 的角色仍套用 Az 覆盖参数')
    parser.add_argument('--texture-mode', choices=('auto', 'ax', 'source'), default='auto',
                        help='auto=专用材质保留原法线；ax=完整AX；source=保留原法线')
    parser.add_argument('--overlay', type=Path,
                        help='图形界面导出的单次预设覆盖参数 JSON')
    args = parser.parse_args()

    overlay = {}
    if args.overlay:
        overlay = json.loads(args.overlay.read_text(encoding='utf-8'))
        if not isinstance(overlay, dict) or any(
            key not in ('body', 'face', 'skin', 'native', 'hair_gloss', 'light_profile') for key in overlay
        ):
            raise ValueError('覆盖参数只能包含 body、face、skin、native、hair_gloss、light_profile')
        native_values = overlay.get('native') or {}
        if not isinstance(native_values, dict) or set(native_values) - {'body', 'face'}:
            raise ValueError('native 只能包含 body、face')
        skin_values = overlay.get('skin') or {}
        if not isinstance(skin_values, dict) or set(skin_values) - {'skinGloss', 'wetRate'}:
            raise ValueError('skin 只能包含 skinGloss、wetRate')
        if any(not 0 <= float(value) <= 1 for value in skin_values.values()):
            raise ValueError('skinGloss 和 wetRate 必须在 0 到 1 之间')
        log(f'已载入图形界面预设覆盖参数：{args.overlay}')

    log(f'Python：{sys.version.split()[0]}；解释器：{sys.executable}', level='DEBUG')
    log(f'脚本目录：{HERE}；工作目录：{WORK}；资源目录：{ASSETS}', level='DEBUG')
    log(f'Az 依赖模块：{az_app.__file__}；其资源目录：{ASSETS}', level='DEBUG')
    try:
        WORK.mkdir(parents=True, exist_ok=True)
    except OSError as exc:
        log_exception(f'无法创建工作目录 {WORK}', exc)
        raise
    log('开始运行；正在连接 Studio 并查找角色…', 0)
    log('即将请求本机 KKMCP：127.0.0.1:8765/mcp', level='DEBUG')

    available = characters()
    log(f'Studio 当前返回 {len(available)} 个角色。', level='DEBUG')

    has_explicit_selector = any((
        args.id is not None,
        bool(args.name),
        args.all,
        args.all_female,
        args.all_male,
        args.latest_female,
        args.latest_male,
        args.list,
    ))
    show_menu = (
        not args.no_menu
        and not has_explicit_selector
    )

    if args.list:
        list_characters(available)
        log('角色列表已显示；未修改场景。', 100)
        return

    if show_menu:
        targets = interactive_choose(args, available)
        if not targets:
            log('未选择角色；未修改场景。', 100)
            return
        if not args.no_light:
            try:
                answer = input('是否同时配置主光和每个角色的补光灯？[Y/n]：').strip().casefold()
            except EOFError:
                answer = ''
            if answer in ('n', 'no', '否'):
                args.no_light = True
    else:
        targets = choose(args, available)

    if not targets:
        raise RuntimeError('没有找到符合条件的标准 KKS 男女角色。')
    if any(c.get('type') not in CHARACTER_TYPES for c in targets):
        raise RuntimeError('目标包含非标准 KKS 男女角色对象，已停止以避免误改其他物件。')

    names = ', '.join(
        f"[{c['id']}] {c['name'].strip()}（{character_gender(c)}）"
        for c in targets
    )
    log(f'目标角色数量：{len(targets)}；目标角色：{names}', 5)

    if args.restore_hair:
        for character in targets:
            hair_request(character['id'], 'restore')
        return

    skin_layouts = {}
    detection_failed = []
    for character in targets:
        try:
            inventory = audit_character_materials(character)
            skin_layouts[character['id']] = detect_skin_layout(character, inventory)
        except Exception as exc:
            detection_failed.append((character, exc))
            log_exception(
                f"角色 [{character['id']}] {character['name'].strip()} "
                "材质盘点/识别失败，跳过该角色并继续批次",
                exc,
            )

    if args.audit_only:
        log(
            f'只盘点模式结束：成功识别 {len(skin_layouts)} 个，'
            f'盘点/识别失败 {len(detection_failed)} 个；未修改场景。',
            100,
        )
        return

    if not skin_layouts:
        details = ', '.join(
            f"[{c['id']}] {c['name'].strip()}" for c, _ in detection_failed
        )
        raise RuntimeError(
            f'所有 {len(targets)} 个目标均未通过材质识别，未执行材质修改。'
            f'失败角色：{details or "未知"}。请查看逐角色诊断日志。'
        )

    if not args.preserve_native:
        validate_assets(list(skin_layouts.values()))
    if not os.environ.get("KKS_BACKED_UP"):
        import library as records
        hist_id, backup = records.reserve_history('.png')
        rpc_logged('studio_save_scene', {
            'path': str(backup), 'updateSavePath': False,
        })
        if backup.is_file() and backup.stat().st_size >= 32:
            records.add_history_record(hist_id, 'scene', backup, 'Az 切换前场景', 'legacy')
        log(f'Az 切换前场景已备份：{backup}')
    if not any(layout.get('uses_ax_parts') for layout in skin_layouts.values()):
        log('本次目标没有使用女性 AX UV 布局的身体/面部，跳过 AX 细节贴图。')

    lighting_enabled = not args.no_light
    sheen = is_sheen(overlay)
    hdr = overlay.get('light_profile') == 'sheen_hdr'
    main_light_failed = False
    if lighting_enabled:
        log('正在设置角色主光…', 10)
        try:
            set_character_light(sheen, hdr=hdr)
            log('角色主光已完成', 15)
        except Exception as exc:
            log_exception('角色主光配置失败，将继续套用材质但跳过补光灯', exc)
            lighting_enabled = False
            main_light_failed = True
    else:
        log('已选择仅套材质，跳过角色灯。', 15)

    count = len(targets)
    completed = []
    partial = []
    failed = [
        (character, '盘点/识别', exc)
        for character, exc in detection_failed
    ]
    light_failed = []

    for index, character in enumerate(targets):
        if character['id'] not in skin_layouts:
            continue
        def report(stage, message):
            percent = round(15 + 80 * (index + stage / 4) / count)
            log(
                f"角色 {index + 1}/{count} [{character['id']}] {message}",
                percent,
            )

        try:
            layout = skin_layouts[character['id']]
            skipped = apply_skin(character, report, layout, overlay=overlay,
                                 texture_mode=args.texture_mode, preserve_native=args.preserve_native)
            if overlay.get('hair_gloss') is True:
                try:
                    hair_request(character['id'], 'apply')
                except (OSError, RuntimeError) as exc:
                    log(f'皮肤已完成，发丝未完成：{exc}', level='WARNING')
                    skipped.append('发丝')
            if skipped:
                partial.append(character)
                log(f"角色 [{character['id']}] 部分完成，未套用 {skipped}", level='WARNING')
        except Exception as exc:
            failed.append((character, '材质套用', exc))
            log_exception(
                f"角色 [{character['id']}] {character['name'].strip()} 套用失败；"
                "继续处理下一名角色",
                exc,
            )
            continue

        if lighting_enabled:
            report(3, '正在配置侧上方补光灯…')
            try:
                light_id = sheen_lights(character, hdr=hdr) if sheen else set_point_light(character)
                log(f"角色 [{character['id']}] 补光灯 [{light_id}] 已完成")
            except Exception as exc:
                light_failed.append(character)
                log_exception(
                    f"角色 [{character['id']}] {character['name'].strip()} 补光灯配置失败",
                    exc,
                )

        report(
            4,
            f"材质处理完成：{character['name'].strip()}"
            + ('（补光灯有异常，详见日志）' if character in light_failed else ''),
        )
        if character not in partial:
            completed.append(character)

    log(
        f'批处理结束：完整成功 {len(completed)} 个，部分完成 {len(partial)} 个，'
        f'盘点/识别或材质套用失败 {len(failed)} 个，'
        f'补光灯失败 {len(light_failed)} 个。',
        100,
    )
    if failed:
        failed_names = ', '.join(
            f"[{c['id']}] {c['name'].strip()}（{stage}）"
            for c, stage, _exc in failed
        )
        for character, stage, exc in failed:
            log(
                f"失败摘要：[{character['id']}] {character['name'].strip()} "
                f"阶段={stage}；原因={type(exc).__name__}: {exc}",
                level='ERROR',
            )
        raise RuntimeError(
            f'有 {len(failed)} 个角色未能完成：{failed_names}。'
            '其他可识别角色已继续处理，详情见运行日志。'
        )
    if partial or light_failed or main_light_failed:
        raise SystemExit(3)
    log('已完成全部目标角色。重载场景后可再次运行。', 100)


if __name__ == '__main__':
    run_started = time.monotonic()
    log('========== KKS Az 一键套用开始 ==========')
    try:
        main()
    except KeyboardInterrupt:
        log('用户中断了运行。', level='WARNING')
        raise SystemExit(130)
    except Exception as exc:
        log_exception('运行失败', exc)
        raise SystemExit(1)
    else:
        log('进程正常结束，退出代码：0')
    finally:
        log(f'本次运行耗时：{time.monotonic() - run_started:.2f} 秒')
        log('========== KKS Az 一键套用结束 ==========')
