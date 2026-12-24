"""Single request worker for the Windows desktop client."""
import os
import re
import json
import time
import uuid
import sys
import traceback
from pathlib import Path
import studio
import library as lib
from library import DATA, GAME, QUEUE, ASSETS, ROOT, resolve, validate, row, numbers


def request(oid, action, lines=()):
    if not QUEUE.is_dir():
        raise RuntimeError('请安装 Studio 桥接插件并重启 Studio')
    key=QUEUE/uuid.uuid4().hex
    req=key.with_suffix('.request.txt')
    res=key.with_suffix('.response.txt')
    try:
        key.write_text('\n'.join([action+'\t'+str(int(oid)),*lines]),encoding='utf-8')
        key.rename(req)
        deadline=time.monotonic()+90
        while not res.exists():
            if time.monotonic()>deadline:
                raise TimeoutError('Studio 插件未响应。请检查 Studio 是否就绪或暂停')
            time.sleep(.07)
        answer=res.read_text(encoding='utf-8-sig').splitlines()
        if not answer or answer[0]!='OK':
            raise RuntimeError('\n'.join(answer[1:]) or '插件返回空响应')
        return answer[1:]
    finally:
        for f in (key,req,res):
            f.unlink(missing_ok=True)


def capture(oid,save_images=True):
    rows=[]
    for line in request(oid,'capture'):
        part,kind,key,value=line.split('\t',3)
        on=kind not in ('info','error') and bool(value)
        note=''
        if kind=='textures' and value:
            if Path(value).name!=value:
                raise ValueError('非法贴图名称')
            if save_images:
                lib.copy_once(QUEUE/'Assets'/value,ASSETS/'Captured'/value)
            value='Assets/Captured/'+value
        if kind in ('scale','offset','textures') and not key.lower().startswith(('normal','detail','metallic','albedo','drawn','occlusion')):
            on=False
            note='原卡贴图保护'
        if key.lower().startswith(('overcolor','alpha','nip','liquid')) or (kind=='level' and value=='0'):
            on=False
            note='保留目标卡设定'
        if kind=='vectors':
            note='仅实时写入，ME 不持久化 Vector'
        rows.append(row(part,kind,key,value,note,on))
    return validate(dict(name=time.strftime('Studio %Y-%m-%d %H.%M.%S'),mode='Live',schema=2,
                         category='Studio',description='同 Shader 快照 · 勾选需要迁移的项目',rows=rows))


def token(r):
    return r['part'],r['kind'],r['key']


def changes(item,oid):
    target={token(r):r['value'] for r in capture(oid,False)['rows']}
    guards=[]
    commands=[[],[]]
    for r in item['rows']:
        p,k,name=token(r)
        if k=='info' and name in ('shader','material'):
            if target.get(token(r))!=r['value']:
                raise ValueError(f'{p} {name} 不匹配，目标 {target.get(token(r))}，预设 {r["value"]}。请切换到相同材质')
            guards.append('\t'.join((*token(r),r['value'])))
            continue
        if not r['on'] or k in ('file','preview','card','zipmod','memo','info'):
            continue
        if token(r) not in target:
            raise ValueError('目标缺少插件或属性 '+' / '.join(token(r)))
        value=r['value']
        if k=='textures':
            value=lib.stage(resolve(value)).name
        elif k in lib.LENGTHS:
            arr=numbers(value)
            value=str(int(arr[0])) if k in ('level','queue') else ','.join(map(str,arr))
        commands[int(k not in ('skin','level'))].append('\t'.join((p,k,name,value)))
    if not any(commands):
        raise ValueError('没有启用任何可写参数')
    request(oid,'check',guards+sum(commands,[]))
    return guards,commands



def persist_and_verify(item,oid):
    # Material Editor can remove overrides that match its Original field.
    # Reconcile only the slots the user enabled, using the live renderer names.
    inventory=studio.raw_rpc('studio_list_chara_materials',dict(objectId=oid))
    props={token(r):r['value'] for r in item['rows']}
    commands=[]
    for part in ('body','face'):
        name=props.get((part,'info','material'),'')
        shader=props.get((part,'info','shader'),'')
        if not name or not re.fullmatch(r'c[fm]_m_(body(_[0-9]+)?|face(_[A-Za-z0-9_]+)?)',name):
            continue
        owners=[r['renderer'] for r in inventory['renderers'] for m in r['materials'] if m['material']==name]
        if len(owners)!=1:
            raise ValueError('材质名不唯一 '+name)
        records=[]
        for r in item['rows']:
            area,kind,key=token(r)
            code={'floats':'F','colors':'C','scale':'S','offset':'O'}.get(kind)
            # The compatibility recorder strips leading underscores. Leave
            # double-underscore properties to the exact-name live bridge.
            if area==part and r['on'] and code and not key.startswith('_'):
                records.append('\t'.join([code,name,key]))
        if records and 'skin' in shader.lower():
            commands.append('\t'.join(['M',name,owners[0],shader]))
            commands.extend(records)
    if commands:
        request(oid,'skin',commands)
    # ME may repack the red channel of tangent-space normals on import.
    # Compare real pixels again after a direct, single-slot correction.
    actual={token(r):r['value'] for r in capture(oid,False)['rows']}
    for r in item['rows']:
        area,kind,key=token(r)
        if not r['on'] or kind!='textures' or not key.startswith('NormalMap'):
            continue
        src=resolve(r['value'])
        if Path(actual[token(r)]).stem==lib.digest(src):
            continue
        material=props.get((area,'info','material'))
        if material and sum(m['material']==material for rr in inventory['renderers'] for m in rr['materials'])==1:
            studio.raw_rpc('studio_set_chara_material_texture',dict(objectId=oid,materialName=material,
                            propertyName=key,path=str(src)))
    return compare(item,oid)

def compare(item,oid):
    actual={token(r):r['value'] for r in capture(oid,False)['rows']}
    diff=[]
    count=0
    for r in item['rows']:
        k=r['kind']
        if not r['on'] or k not in (*lib.LENGTHS,'textures'):
            continue
        count+=1
        a,b=r['value'],actual.get(token(r))
        if k=='textures':
            equal=b and lib.digest(resolve(a))==Path(b).stem
        else:
            equal=b and all(abs(x-y)<1e-5 for x,y in zip(numbers(a),numbers(b)))
        if not equal:
            diff.append(' / '.join(token(r))+' '+str(a)+' → '+str(b))
    return count,diff


def backup(title,reason,item=None,actor_ids=()):
    uid,dest=lib.reserve_history('.png')
    try:
        studio.raw_rpc('studio_save_scene',dict(path=str(dest),updateSavePath=False))
        if not dest.exists() or dest.stat().st_size<32:
            raise RuntimeError('场景备份未生成，已停止')
        record=lib.add_history_record(uid,'scene',dest,title,reason,
                                       preset_name=(item or {}).get('name',''),
                                       actor_ids=actor_ids)
        record['path']=str(dest)
        return record
    except Exception:
        dest.unlink(missing_ok=True)
        raise


def legacy_overlay(item):
    result=dict(native={},skin={},hair_gloss=item.get('hair_gloss',False),light_profile=item.get('light_profile'))
    for r in item['rows']:
        part,k,key=token(r)
        if not r['on'] or k in ('card','zipmod','preview','file','memo','info'):
            continue
        v=r['value']
        if k=='skin':
            result['skin'][key]=float(v)
        else:
            branch,part=part.split('/')
            dst=result if branch=='Az' else result['native']
            value={'floats':float,'colors':numbers,'textures':lambda x:str(resolve(x)),'transforms':json.loads}[k](v)
            dst.setdefault(part,{}).setdefault(k,{})[key]=value
    return result


def legacy_apply(item,oid,q):
    from legacy import main
    path=DATA/(uuid.uuid4().hex+'.json')
    lib.save_json(path,legacy_overlay(item))
    os.environ['KKS_BACKED_UP']='1'
    try:
        sys.argv=['legacy','--id',str(oid),'--no-menu','--texture-mode',q.get('normal','auto'),'--overlay',str(path)]
        if not q.get('force',True):
            sys.argv.append('--preserve-native')
        if not q.get('lights'):
            sys.argv.append('--no-light')
        try:
            main()
        except SystemExit as exc:
            if exc.code:
                raise RuntimeError('部分完成，请查看日志' if exc.code==3 else '套用失败')
    finally:
        path.unlink(missing_ok=True)


def apply(q):
    item=validate(q['item'])
    missing=[r for r in lib.resources(item,q.get('force',True)) if r['status']!='就绪']
    if missing:
        raise ValueError('请在资源页检查以下依赖\n'+'\n'.join(r['status']+' '+r['value'] for r in missing))
    ids=q['ids']
    if not ids:
        raise ValueError('请先选择角色')
    available={c['id']:c['name'] for c in studio.characters()}
    if any(oid not in available or (q.get('names') and available[oid]!=q['names'][i]) for i,oid in enumerate(ids)):
        raise ValueError('场景已改变，请重新刷新并选择角色')
    if item['mode']=='Live':
        for oid in ids:
            changes(item,oid)
    dest=backup('应用前场景','apply',item,ids)
    messages=['备份 '+dest['path']]
    for oid in ids:
        try:
            if not any(c['id']==oid and c['name']==available[oid] for c in studio.characters()):
                raise ValueError('角色已改变，已停止')
            if item['mode']=='Live':
                guards,groups=changes(item,oid)
                for group in groups:
                    if group:
                        request(oid,'write',guards+group)
                        time.sleep(.6)
                count,diff=persist_and_verify(item,oid)
                messages.append(f'[{oid}] 回读 {count} 项，差异 {len(diff)} 项')
                messages.extend(diff)
            else:
                legacy_apply(item,oid,q)
                messages.append(f'[{oid}] 材质流程已完成')
        except Exception as exc:
            messages.append(f'[{oid}] 错误 {exc}')
            traceback.print_exc()
    return dict(message='\n'.join(messages),failed=any('错误 ' in s or '差异 ' in s and '差异 0 项' not in s for s in messages),
                backupId=dest.get('id',''))


def preflight(q):
    item=validate(q['item'])
    checks=[]
    errors=0
    warnings=0
    def add(level,label,detail):
        nonlocal errors,warnings
        checks.append(dict(level=level,label=label,detail=detail))
        if level=='error':
            errors+=1
        elif level=='warn':
            warnings+=1
    rows=item['rows']
    enabled=[r for r in rows if r.get('on')]
    add('info','预设', f'{item["name"]} · {item["mode"]} · 启用 {len(enabled)} / {len(rows)} 项')
    force=bool(q.get('force',True))
    if item['mode']=='Az':
        add('info','处理流程','转换为 Az（强制）' if force else '保留原图/Az 兼容流程')
    resources=lib.resources(item,force)
    ready=[r for r in resources if r['status']=='就绪']
    missing=[r for r in resources if r['status']!='就绪']
    if missing:
        detail='{} / {} 项就绪；未就绪：'.format(len(ready),len(resources))+ '；'.join(
            r['key']+'（'+r['status']+'）' for r in missing[:8])
        if len(missing)>8:
            detail+=' 等 '+str(len(missing))+' 项'
        add('error','依赖检查',detail)
    else:
        add('ok','依赖检查', str(len(ready))+' 项全部就绪')
    unknown=[r for r in resources if not r.get('known')]
    if unknown:
        add('warn','署名/许可',str(len(unknown))+' 项来源或许可未登记，导出时会列出提示')
    else:
        add('ok','署名/许可',str(len(resources))+' 项已登记来源')
    ids=list(q.get('ids') or [])
    names=list(q.get('names') or [])
    if not ids:
        add('error','目标角色','未选择角色')
    else:
        add('info','目标角色','已选择 '+str(len(ids))+' 名角色')
    available=None
    if ids:
        try:
            available={c['id']:c['name'] for c in studio.characters()}
            add('ok','Studio','连接正常，当前场景有 '+str(len(available))+' 名角色')
        except Exception as exc:
            add('error','Studio','无法连接 KKMCP/Studio：'+str(exc))
    usable=False
    if ids and available is not None:
        gone=[oid for oid in ids if oid not in available]
        if gone:
            add('error','目标角色','角色已改变：'+', '.join(str(x) for x in gone))
        elif names and len(names)==len(ids) and any(available.get(oid)!=names[i] for i,oid in enumerate(ids)):
            add('error','目标角色','角色名称已改变，请重新刷新并勾选')
        else:
            usable=True
            add('ok','目标角色','目标可用：'+'、'.join('['+str(oid)+'] '+str(available[oid]) for oid in ids))
    if usable and item['mode']=='Live':
        for oid in ids:
            try:
                guards,groups=changes(item,oid)
                count=sum(len(group) for group in groups)
                add('ok','Live 预检','['+str(oid)+'] 可直接写入 '+str(count)+' 项')
            except Exception as exc:
                add('error','Live 预检','['+str(oid)+'] '+str(exc))
    elif usable and item['mode']=='Az':
        for oid in ids:
            try:
                inventory=studio.raw_rpc('studio_list_chara_materials',dict(objectId=oid))
                shaders=sorted({str(m.get('shader','')) for r in inventory.get('renderers',[])
                                for m in r.get('materials',[]) if m.get('shader')})
                add('info','Az 预检','['+str(oid)+'] 当前材质 '+str(len(shaders))+' 种；'+
                    ('含 Az/StandardSkin' if 'Az/StandardSkin' in shaders else '不含 Az/StandardSkin，将按所选流程转换'))
            except Exception as exc:
                add('warn','Az 预检','['+str(oid)+'] 无法读取材质信息：'+str(exc))
    add('info','备份','确认后会先创建场景备份并写入历史，再开始写入；可在历史中回滚')
    ok=not errors
    marks={'error':'错误','warn':'警告','ok':'通过','info':'信息'}
    message='\n'.join('['+marks.get(c['level'],'信息')+'] '+c['label']+'：'+c['detail'] for c in checks)
    message+='\n\n'+('前置检查通过，可以应用。' if ok else '存在未通过项，请先处理。')
    return dict(ok=ok,checks=checks,errors=errors,warnings=warnings,message=message)


def rollback(q):
    target=lib.history_get(q['id'])
    if target is None or target.get('kind')!='scene':
        raise ValueError('找不到可回滚的场景备份')
    path=Path(target['path'])
    if not path.is_file():
        raise ValueError('场景备份文件不存在')
    with path.open('rb') as source:
        if source.read(8)!=b'\x89PNG\r\n\x1a\n':
            raise ValueError('该历史文件不是有效的场景 PNG')
    safety=backup('回滚前场景','rollback')
    studio.raw_rpc('studio_load_scene',dict(path=str(path),additive=False))
    time.sleep(1.0)
    return dict(message='已回滚到历史场景：'+str(target.get('title',''))+'\n回滚前场景已备份：'+safety['path'],
                backupId=safety.get('id',''),restoredId=target.get('id',''))


def run(q):
    op=q['op']
    if op=='catalog':
        return lib.catalog()
    if op=='history':
        return lib.history_list()
    if op=='historyAuto':
        cleared=lib.prepare_history()
        return dict(message='已自动清理历史：'+str(cleared.get('removed',0))+' 个文件' if cleared else '',
                    cleared=bool(cleared))
    if op=='historySet':
        settings=lib.history_set(bool(q.get('enabled')),q.get('intervalDays'))
        return dict(message='历史清理设置已保存',settings=settings)
    if op=='historyDelete':
        return lib.history_delete(q['id'])
    if op=='historyClear':
        removed=lib.clear_history()
        return dict(message='已清空历史：'+str(removed)+' 个文件',removed=removed)
    if op=='historyRestore':
        return lib.history_restore(q['id'])
    if op=='rollback':
        return rollback(q)
    if op=='preflight':
        return preflight(q)
    if op=='download':
        return lib.download_resource(validate(q['item']),q['value'])
    if op=='diagnose':
        from diagnostics import diagnose
        return diagnose(q.get('version',''),q.get('game',''))
    if op=='diagnosticPack':
        from diagnostics import diagnostic_pack
        return diagnostic_pack(q.get('version',''),q.get('game',''))
    if op=='save':
        return dict(id=lib.store(q['item'],q.get('id'),q.get('revision')))
    if op=='delete':
        if q['id'].startswith('builtin:'):
            return lib.delete_builtin(q['id'])
        hist_id=lib.delete_preset(q['id'],q.get('revision',''))
        return dict(message='已移至 History',historyId=hist_id)
    if op=='import':
        ids=lib.import_file(Path(q['path']))
        return dict(id=ids[0],message='已导入 '+str(len(ids))+' 套')
    if op=='export':
        item=validate(q['item'])
        path=Path(q['path'])
        if path.suffix.lower()!='.json' or path.resolve().is_relative_to(lib.USER):
            raise ValueError('请选择用户库以外的 JSON 文件')
        data,credit_data=lib.export_metadata(item)
        sidecar=lib.credits_path(path)
        text=lib.credits_markdown(credit_data)
        temp=sidecar.with_suffix(sidecar.suffix+'.tmp')
        temp.write_text(text,encoding='utf-8')
        temp.replace(sidecar)
        lib.save_json(path,data)
        unknown=len(credit_data.get('unknown',[]))
        message='已导出配置和 credits 清单（'+sidecar.name+'），不含资源文件'
        if unknown:
            message+='；有 '+str(unknown)+' 项来源/许可未登记'
        return dict(message=message,creditsPath=str(sidecar),unknown=unknown)
    if op=='bind':
        return lib.bind(Path(q['path']),q['kind'])
    if op=='resources':
        return dict(files=lib.resources(validate(q['item']),q['force']))
    if op=='characters':
        return dict(actors=studio.characters())
    if op=='loadCard':
        r=q['card']
        path=resolve(r['value'])
        if r['kind']!='card' or path.suffix.lower()!='.png' or r.get('hash')!=lib.digest(path):
            raise ValueError('角色卡已变化，请重新绑定')
        dest=backup('载入角色卡前场景','loadCard')
        result=studio.raw_rpc('studio_load_chara',dict(path=str(path),sex=q['sex']))
        return dict(message='已加载角色 '+str(result['objectId'])+'。备份 '+dest['path'])
    if op=='capture':
        if q.get('actor') and q['actor'] not in studio.characters():
            raise ValueError('角色已变化，请重新刷新')
        item=capture(q['ids'][0])
        errors=[r['key'] for r in item['rows'] if r['kind']=='error']
        return dict(id=lib.store(item),message=f'已保存 {len(item["rows"])} 项。读取异常 {len(errors)} 项 '+' '.join(errors))
    if op=='apply':
        result=apply(q)
        log=DATA/'LastApply.txt'
        log.write_text(result['message'],encoding='utf-8')
        return result
    if op=='restore':
        dest=backup('还原发丝前场景','restore',actor_ids=q.get('ids',[]))
        for oid in q['ids']:
            request(oid,'restore')
        return dict(message='发丝已还原。备份 '+dest['path'])
    if op=='shot':
        from kk_postfx import grab
        path=DATA/'Shots'/(time.strftime('%Y%m%d-%H%M%S')+'.png')
        grab(path)
        return dict(message=str(path),path=str(path))
    if op=='sources':
        names=set()
        for path in q['paths']:
            names.update(lib.install_sources(Path(path)))
        return dict(message=f'已匹配 {len(names)} 张原图。已有文件保持不变。')
    if op=='prepare':
        from prepare import generate
        return dict(message=generate(ASSETS))
    raise ValueError('未知操作')


if __name__=='__main__':
    inp,out=map(Path,sys.argv[1:3])
    DATA.mkdir(exist_ok=True,parents=True)
    try:
        lib.prepare_history()
    except Exception:
        traceback.print_exc()
    try:
        result=run(lib.read(inp))
    except (Exception,SystemExit) as exc:
        traceback.print_exc()
        result=dict(error=str(exc) or type(exc).__name__)
    lib.save_json(out,result)
