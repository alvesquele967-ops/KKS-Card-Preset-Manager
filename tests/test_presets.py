import copy
import http.server
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
import threading
import time
import unittest
import zipfile


class LibraryTests(unittest.TestCase):
    def setUp(self):
        tmp=tempfile.TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        self.root=Path(tmp.name)
        self.game=self.root/'Game A'
        self.data=self.root/'Data A'
        self.src=Path(__file__).resolve().parents[1]/'engine/manager.py'
        self.data.mkdir()

    def run_op(self,op,expect_error=False,**args):
        input_file=self.root/'request.json'
        output=self.root/'reply.json'
        output.unlink(missing_ok=True)
        input_file.write_text(json.dumps(dict(op=op,**args)),encoding='utf8')
        exe=os.environ.get('TEST_ENGINE')
        cmd=[exe] if exe else [sys.executable,str(self.src)]
        subprocess.run(cmd+[str(input_file),str(output)],env=dict(os.environ,KKS_GAME=str(self.game),KKS_DATA=str(self.data)),capture_output=True,check=True)
        obj=json.loads(output.read_text(encoding='utf8'))
        self.assertEqual(expect_error,'error' in obj,str(obj.get('error','')))
        return obj

    def run_op_env(self,extra,op,expect_error=False,**args):
        input_file=self.root/'request.json'
        output=self.root/'reply.json'
        output.unlink(missing_ok=True)
        input_file.write_text(json.dumps(dict(op=op,**args)),encoding='utf8')
        exe=os.environ.get('TEST_ENGINE')
        cmd=[exe] if exe else [sys.executable,str(self.src)]
        env=dict(os.environ,KKS_GAME=str(self.game),KKS_DATA=str(self.data))
        env.update(extra)
        subprocess.run(cmd+[str(input_file),str(output)],env=env,capture_output=True,check=True)
        obj=json.loads(output.read_text(encoding='utf8'))
        self.assertEqual(expect_error,'error' in obj,str(obj.get('error','')))
        return obj

    def test_roundtrip(self):
        entries=self.run_op('catalog')['entries']
        self.assertEqual(len(entries),1)
        item=entries[0]['item']
        self.assertEqual((item['name'],item['author']),('柔光瓷肌','Ch1Ku'))
        self.assertEqual(len(item['rows']),58)
        self.run_op('save',True,item=item,id=entries[0]['id'])
        item.update(name='材质',category='自定义')
        new=dict(on=True,kind='floats',key='Example',part='Az/body',value='0.125',note='参数备注')
        item['rows'].append(new)
        uid=self.run_op('save',item=item)['id']
        entry=self.run_op('catalog')['entries'][1]
        self.assertEqual(uid,entry['id'])
        self.assertEqual(item,entry['item'])
        new.update(key='Exposure',value='0.2',note='edited')
        self.run_op('save',item=item,id=uid,revision=entry['revision'])
        self.run_op('save',True,item=item,id=uid,revision=entry['revision'])
        path=self.root/'portable.json'
        self.run_op('export',item=item,path=str(path))
        self.assertEqual(json.loads(path.read_text(encoding='utf8'))['author'],'Ch1Ku')
        self.assertNotIn(str(self.root),path.read_text(encoding='utf8'))
        self.data=self.root/'其他位置'
        self.run_op('import',path=str(path))
        e=self.run_op('catalog')['entries'][1]
        self.assertEqual(e['item'],item)
        self.run_op('delete',id=e['id'],revision=e['revision'])
        self.assertEqual(len(self.run_op('catalog')['entries']),1)
        history=self.run_op('history')['entries']
        self.assertTrue(any(x['kind']=='deleted-preset' for x in history))
        self.assertTrue(all(Path(x['path']).is_file() for x in history))
        self.assertFalse(list((self.data/'History').glob('*.json')))

    def test_builtin_delete_and_recovery(self):
        entry=self.run_op('catalog')['entries'][0]
        self.assertEqual(entry['id'],'builtin:porcelain_glow')
        result=self.run_op('delete',id=entry['id'],revision=entry['revision'])
        self.assertIn('无法直接找回',result['message'])
        self.assertIn('engine/builtin.json',result['message'])
        self.assertEqual(self.run_op('catalog')['entries'],[])
        self.assertEqual(self.run_op('history')['entries'],[])
        self.assertEqual([p.stem for p in (self.data/'DeletedBuiltins').glob('*.deleted')],
                         ['porcelain_glow'])
        self.run_op('delete',id=entry['id'])
        self.run_op('import',path=str(self.src.parent/'builtin.json'))
        entries=self.run_op('catalog')['entries']
        self.assertEqual(len(entries),1)
        self.assertNotEqual(entries[0]['id'],entry['id'])
        self.assertEqual(entries[0]['item']['name'],'柔光瓷肌')
        self.assertEqual(entries[0]['item']['author'],'Ch1Ku')
        self.assertEqual(len(entries[0]['item']['rows']),58)

    def test_history_management(self):
        item=copy.deepcopy(self.run_op('catalog')['entries'][0]['item'])
        item['name']='历史测试'
        uid=self.run_op('save',item=item)['id']
        current=next(e for e in self.run_op('catalog')['entries'] if e['id']==uid)
        item['description']='版本二'
        self.run_op('save',item=item,id=uid,revision=current['revision'])
        history=self.run_op('history')['entries']
        versions=[e for e in history if e['kind']=='preset-version']
        self.assertTrue(versions)
        version=versions[0]
        self.assertEqual(version['presetName'],'历史测试')
        self.assertEqual(version['reason'],'save')
        self.assertEqual(version['reasonLabel'],'保存前')
        current=next(e for e in self.run_op('catalog')['entries'] if e['id']==uid)
        self.run_op('delete',id=uid,revision=current['revision'])
        self.assertEqual(len(self.run_op('catalog')['entries']),1)
        history=self.run_op('history')['entries']
        deleted=next(e for e in history if e['kind']=='deleted-preset' and e['originId']==uid)
        restored=self.run_op('historyRestore',id=deleted['id'])
        self.assertEqual(restored['id'],uid)
        self.assertTrue(any(e['id']==uid for e in self.run_op('catalog')['entries']))
        self.assertFalse(any(e['id']==deleted['id'] for e in self.run_op('history')['entries']))
        restored_version=self.run_op('historyRestore',id=version['id'])
        self.assertNotEqual(restored_version['id'],uid)
        entry=next(e for e in self.run_op('catalog')['entries'] if e['id']==restored_version['id'])
        self.assertTrue(entry['item']['name'].endswith('（恢复）'))
        self.run_op('historyDelete',id=version['id'])
        self.assertFalse(any(e['id']==version['id'] for e in self.run_op('history')['entries']))
        self.run_op('historyClear')
        self.assertEqual(self.run_op('history')['entries'],[])
        self.assertEqual(list((self.data/'History'/'records').glob('*.json')),[])

    def test_history_cleanup_and_legacy_migration(self):
        item=copy.deepcopy(self.run_op('catalog')['entries'][0]['item'])
        self.run_op('save',item=item)
        uid='a'*32
        history_dir=self.data/'History'
        (history_dir/(uid+'-123.json')).write_text(json.dumps(item),encoding='utf-8')
        backups=self.data/'Backups'
        backups.mkdir(exist_ok=True)
        (backups/'old-scene.png').write_bytes(b'\x89PNG\r\n\x1a\n'+b'x'*40)
        entries=self.run_op('history')['entries']
        self.assertTrue(any(x['kind']=='scene' for x in entries))
        self.assertTrue(any(x['kind']=='preset-version' and x['originId']==uid for x in entries))
        self.assertFalse(any(backups.glob('*.png')))
        self.assertFalse(list(history_dir.glob('*.json')))
        settings=self.run_op('historySet',enabled=True,intervalDays=1)['settings']
        self.assertTrue(settings['enabled'])
        cfg=self.data/'history.json'
        value=json.loads(cfg.read_text(encoding='utf-8'))
        value['lastCleanup']=time.time()-2*86400
        cfg.write_text(json.dumps(value),encoding='utf-8')
        self.assertEqual(self.run_op('history')['entries'],[])
        self.assertEqual(list((self.data/'History'/'records').glob('*.json')),[])
        self.assertEqual(list((self.data/'History'/'files').glob('*')),[])

    def test_scene_rollback_history(self):
        png=b'\x89PNG\r\n\x1a\n'+b'x'*64
        files=self.data/'History'/'files'
        records=self.data/'History'/'records'
        files.mkdir(parents=True,exist_ok=True)
        records.mkdir(parents=True,exist_ok=True)
        target=files/'target-scene.png'
        target.write_bytes(png)
        uid='h20260101-000000-test'
        record=dict(id=uid,kind='scene',title='测试场景备份',reason='apply',created=time.time(),
                    originId='',presetName='历史测试',actorIds=[1],size=len(png),file='files/target-scene.png')
        (records/(uid+'.json')).write_text(json.dumps(record,ensure_ascii=False),encoding='utf-8')
        calls=[]
        class Handler(http.server.BaseHTTPRequestHandler):
            def log_message(self,fmt,*args):
                pass
            def do_POST(self):
                length=int(self.headers.get('Content-Length','0'))
                request=json.loads(self.rfile.read(length).decode('utf-8'))
                name=request.get('params',{}).get('name','')
                arguments=request.get('params',{}).get('arguments',{}) or {}
                calls.append((name,arguments))
                if name=='studio_save_scene':
                    Path(arguments['path']).write_bytes(png)
                    text=json.dumps({'ok':True})
                elif name=='studio_load_scene':
                    text=json.dumps({'ok':True})
                else:
                    text=json.dumps({'message':'mock'})
                data=json.dumps({'jsonrpc':'2.0','id':request.get('id'),
                                 'result':{'content':[{'type':'text','text':text}]}}).encode('utf-8')
                self.send_response(200)
                self.send_header('Content-Type','application/json')
                self.send_header('Content-Length',str(len(data)))
                self.end_headers()
                self.wfile.write(data)
        server=http.server.ThreadingHTTPServer(('127.0.0.1',0),Handler)
        thread=threading.Thread(target=server.serve_forever,daemon=True)
        thread.start()
        try:
            endpoint='http://127.0.0.1:'+str(server.server_address[1])+'/mcp'
            result=self.run_op_env({'KKS_MCP_ENDPOINT':endpoint},'rollback',id=uid)
            self.assertTrue(result.get('backupId'))
            names=[name for name,arguments in calls]
            self.assertEqual(names,['studio_save_scene','studio_load_scene'])
            self.assertEqual(Path(calls[1][1]['path']).resolve(),target.resolve())
            self.assertTrue(Path(calls[0][1]['path']).is_file())
            entries=self.run_op('history')['entries']
            self.assertTrue(any(e['kind']=='scene' and e['reason']=='rollback' for e in entries))
            self.assertTrue(any(e['kind']=='scene' and e['id']==uid for e in entries))
            self.assertTrue(any(e['id']==result['backupId'] for e in entries))
        finally:
            server.shutdown(); server.server_close(); thread.join(timeout=2)

    def test_preflight_and_diagnostics(self):
        item=self.run_op('catalog')['entries'][0]['item']
        result=self.run_op('preflight',item=item,ids=[],names=[],force=True)
        self.assertFalse(result['ok'])
        self.assertTrue(any(c['label']=='目标角色' and c['level']=='error' for c in result['checks']))
        diag=self.run_op('diagnose',version='2.0.3')
        self.assertTrue(any(c['label']=='管理器版本' for c in diag['checks']))
        pack=self.run_op('diagnosticPack',version='2.0.3')
        path=Path(pack['path'])
        self.assertTrue(path.is_file())
        with zipfile.ZipFile(path) as z:
            names=z.namelist()
            self.assertIn('diagnostics.json',names)
            self.assertIn('summary.txt',names)
            self.assertIn('README.txt',names)

    def test_credits_and_download_metadata(self):
        item=copy.deepcopy(self.run_op('catalog')['entries'][0]['item'])
        item['rows'].append(dict(on=True,kind='textures',part='Az/body',key='UnknownTest',
                                 value='Assets/Unknown.png',note=''))
        files=self.run_op('resources',item=item,force=True)['files']
        api=next(f for f in files if f['key']=='KKSAPI')
        self.assertTrue(api['known'])
        self.assertEqual(api['author'],'IllusionMods')
        self.assertEqual(api['license'],'LGPL-3.0')
        blush=next(f for f in files if f['key']=='body_blush_03_skineffects.png')
        self.assertEqual(blush['license'],'GPL-3.0')
        self.assertIn('raw.githubusercontent.com',blush['download'])
        unknown=next(f for f in files if f['value']=='Assets/Unknown.png')
        self.assertFalse(unknown['known'])
        unknown_export=self.root/'portable.json'
        result=self.run_op('export',item=item,path=str(unknown_export))
        exported=json.loads(unknown_export.read_text(encoding='utf-8'))
        self.assertIn('credits',exported)
        sidecar=Path(result['creditsPath'])
        self.assertTrue(sidecar.is_file())
        text=sidecar.read_text(encoding='utf-8')
        self.assertIn('GPL-3.0',text)
        self.assertIn('来源或许可未登记',text)
        self.assertIn('Unknown.png',text)
        self.assertIn('raw.githubusercontent.com',text)
        self.run_op('download',True,item=item,value='Assets/Unknown.png')
        self.run_op('import',path=str(unknown_export))
        imported=next(e for e in self.run_op('catalog')['entries']
                      if not e['id'].startswith('builtin:'))
        self.assertNotIn('credits',imported['item'])

    def test_migration(self):
        self.run_op('import',path=str(self.src.parent/'builtin.json'))
        items=self.run_op('catalog')['entries']
        self.assertEqual(len(items),2)
        self.assertEqual({e['item']['name'] for e in items[:1]},{e['item']['name'] for e in items[1:]})
        item=items[1]['item']
        item['schema']=99
        self.run_op('save',True,item=item)
        item['schema']=2
        for bad in ('Assets/../outside.png','Game//server/a.png','Local/../other.png'):
            value=copy.deepcopy(item)
            value['rows'].append(dict(kind='textures',part='Az/body',key='a',value=bad,on=True))
            self.run_op('save',True,item=value)
        self.run_op('apply',True,item=item,ids=[0])
        self.assertFalse((self.data/'Backups').exists())

    def test_zipmod(self):
        item=self.run_op('catalog')['entries'][0]['item']
        path=self.game/'mods/demo.zipmod'
        path.parent.mkdir(parents=True)
        def create(version):
            with zipfile.ZipFile(path,'w') as z:
                z.writestr('manifest.xml','<manifest><guid>sample.guid</guid><version>'+version+'</version></manifest>')
        create('1.0')
        r=self.run_op('bind',path=str(path),kind='zipmod')
        item['rows'].append(r)
        def state():
            return next(x['status'] for x in self.run_op('resources',item=item,force=False)['files'] if x['key']=='sample.guid')
        self.assertEqual(state(),'就绪')
        self.game=self.root/'迁移后'
        self.assertEqual(state(),'缺失')
        path.parent.parent.rename(self.game)
        path=self.game/'mods/demo.zipmod'
        self.assertEqual(state(),'就绪')
        create('1.1')
        self.assertIn('版本不符',state())
        path.write_bytes(b'bad')
        self.assertNotEqual(state(),'就绪')


if __name__=='__main__':
    unittest.main()
