import copy
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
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

    def test_roundtrip(self):
        entries=self.run_op('catalog')['entries']
        self.assertEqual(len(entries),5)
        item=entries[2]['item']
        self.run_op('save',True,item=item,id=entries[2]['id'])
        item.update(name='材质',category='自定义')
        new=dict(on=True,kind='floats',key='Example',part='Az/body',value='0.125',note='参数备注')
        item['rows'].append(new)
        uid=self.run_op('save',item=item)['id']
        entry=self.run_op('catalog')['entries'][5]
        self.assertEqual(uid,entry['id'])
        self.assertEqual(item,entry['item'])
        new.update(key='Exposure',value='0.2',note='edited')
        self.run_op('save',item=item,id=uid,revision=entry['revision'])
        self.run_op('save',True,item=item,id=uid,revision=entry['revision'])
        path=self.root/'portable.json'
        self.run_op('export',item=item,path=str(path))
        self.assertNotIn(str(self.root),path.read_text(encoding='utf8'))
        self.data=self.root/'其他位置'
        self.run_op('import',path=str(path))
        e=self.run_op('catalog')['entries'][5]
        self.assertEqual(e['item'],item)
        self.run_op('delete',id=e['id'],revision=e['revision'])
        self.assertEqual(len(self.run_op('catalog')['entries']),5)
        self.assertTrue(list((self.data/'History').glob('*.json')))

    def test_migration(self):
        self.run_op('import',path=str(self.src.parent/'builtin.json'))
        items=self.run_op('catalog')['entries']
        self.assertEqual(len(items),10)
        self.assertEqual({e['item']['name'] for e in items[:5]},{e['item']['name'] for e in items[5:]})
        item=items[6]['item']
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
