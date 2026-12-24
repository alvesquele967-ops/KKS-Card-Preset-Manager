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


def backup():
    dest=DATA/'Backups'/(time.strftime('%Y%m%d-%H%M%S')+'-'+uuid.uuid4().hex[:8]+'.png')
    dest.parent.mkdir(exist_ok=True,parents=True)
    studio.raw_rpc('studio_save_scene',dict(path=str(dest),updateSavePath=False))
    if not dest.exists() or dest.stat().st_size<32:
        raise RuntimeError('场景备份未生成，已停止')
    return dest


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
    dest=backup()
    messages=['备份 '+str(dest)]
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
    return dict(message='\n'.join(messages),failed=any('错误 ' in s or '差异 ' in s and '差异 0 项' not in s for s in messages))


def run(q):
    op=q['op']
    if op=='catalog':
        return lib.catalog()
    if op=='save':
        return dict(id=lib.store(q['item'],q.get('id'),q.get('revision')))
    if op=='delete':
        if q['id'].startswith('builtin:'):
            return lib.delete_builtin(q['id'])
        p=lib.user_path(q['id'])
        if lib.digest(p)!=q['revision']:
            raise ValueError('文件已更改，请刷新')
        dest=DATA/'History'/f'deleted-{p.stem}-{time.time_ns()}.json'
        dest.parent.mkdir(exist_ok=True)
        p.rename(dest)
        return dict(message='已移至 History')
    if op=='import':
        ids=lib.import_file(Path(q['path']))
        return dict(id=ids[0],message='已导入 '+str(len(ids))+' 套')
    if op=='export':
        item=validate(q['item'])
        path=Path(q['path'])
        if path.suffix.lower()!='.json' or path.resolve().is_relative_to(lib.USER):
            raise ValueError('请选择用户库以外的 JSON 文件')
        lib.save_json(path,item)
        return dict(message='已导出配置，不含资源文件')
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
        dest=backup()
        result=studio.raw_rpc('studio_load_chara',dict(path=str(path),sex=q['sex']))
        return dict(message='已加载角色 '+str(result['objectId'])+'。备份 '+str(dest))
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
        dest=backup()
        for oid in q['ids']:
            request(oid,'restore')
        return dict(message='发丝已还原。备份 '+str(dest))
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
        result=run(lib.read(inp))
    except (Exception,SystemExit) as exc:
        traceback.print_exc()
        result=dict(error=str(exc) or type(exc).__name__)
    lib.save_json(out,result)
