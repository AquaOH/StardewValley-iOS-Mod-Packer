import unittest, json, time, tempfile, shutil, io, re, zipfile
from pathlib import Path
from unittest.mock import patch, MagicMock
from unittest import TestCase
import mods, nexus, server, pack

class Cases(TestCase):
    def setUp(self):
        temp=tempfile.TemporaryDirectory()
        self.root=Path(temp.name)
        self.addCleanup(temp.cleanup)
        self.library=self.root/'mod_library'
        self.sample=self.root/'test.zip'
        with zipfile.ZipFile(self.sample,'w') as z:
            z.writestr('manifest.json','''{"UniqueID":"Demo.Mod","Version":"1.2.0",
                // test relaxed JSON
                "ContentPackFor":{"UniqueID":"Test.Loader"},"Dependencies":[{"UniqueID":"Optional","IsRequired":false}],}''')
            z.writestr('config.json','{}')
            z.writestr('content.json','{}')
    def test_flat(self):
        batch=mods.import_mod(self.library,self.sample)
        ms,errors=mods.scan(self.library,'导入')
        self.assertFalse(errors)
        self.assertEqual(len(ms),1)
        self.assertEqual(ms[0].path,batch/'Demo.Mod')
        self.assertEqual(ms[0].requires,[['Test.Loader','']])
        self.assertEqual(len(list(pack.mod_files(ms,False))),2)
        self.assertEqual(len(list(pack.mod_files(ms,True))),3)
        self.assertIn('Test.Loader',mods.resolve(ms,[ms[0].key],'4.5.2')[1][0])
    def test_duplicate(self):
        for i in range(2):mods.import_mod(self.library,self.sample)
        ms,_=mods.scan(self.library,'导入')
        self.assertIn('多个版本',mods.resolve(ms,[m.key for m in ms],'4.5.2')[1][0])
    @patch('nexus.requests.get')
    def test_login(self,get):
        answer=get.return_value.__enter__.return_value
        answer.status_code=200
        answer.json.return_value={'name':'Example','is_premium':True,'email':'hidden','key':'ignored'}
        self.assertEqual(nexus.validate('mocked-key'),{'name':'Example','premium':True})
        self.assertEqual(get.call_args.args[0],'https://api.nexusmods.com/v1/users/validate.json')
        self.assertFalse(get.call_args.kwargs['allow_redirects'])
        answer.status_code=401
        with self.assertRaises(mods.Problem):nexus.validate('invalid')
    @unittest.skipUnless((pack.MANAGER_DIR/'XLGIOS.Manager.dll').exists(),'local manager test')
    def test_manager(self):
        package=dict(pack.manager_files())
        meta=json.loads(package['Mods/XLGIOS.Manager/manifest.json'].read_text('utf8'))
        self.assertEqual(meta['UniqueID'].lower(),mods.MANAGER)
        self.assertEqual(package[pack.MANAGER_ROOT+meta['EntryDll']].read_bytes()[:2],b'MZ')
    def test_unsafe(self):
        for name in ['../escape','Mods/..\\bad','D:\\outside','/etc/file','file:side','COM1','folder./x']:
            with self.assertRaises(mods.Problem):mods.safe_relative(name)
        with zipfile.ZipFile(self.sample,'a') as z:z.writestr('../escape','invalid')
        with self.assertRaises(mods.Problem):mods.import_mod(self.library,self.sample)
        self.assertFalse(list(self.library.iterdir()))
    def test_links(self):
        link='https://www.nexusmods.com/stardewvalley/mods/1915?tab=files&file_id=123'
        self.assertEqual(nexus.parse(link),(1915,123,{}))
        for link in ['https://nexusmods.com.invalid/stardewvalley/mods/123',
            'https://www.nexusmods.com/other/mods/1','nxm://stardewvalley/mods/1/files/1?key=k&expires=1']:
            with self.assertRaises(mods.Problem):nexus.parse(link)
    @patch('nexus.requests.get')
    def test_api(self,get):
        def response(value):
            resp=MagicMock(status_code=200,is_redirect=False)
            resp.__enter__.return_value=resp
            resp.json.return_value=value
            return resp
        a=response({'files':[{'file_id':42,'category_name':'MAIN','name':'Test'}]})
        b=response([{'URI':'https://files.nexus-cdn.com/test.zip'}])
        c=response(None)
        c.iter_content.return_value=[self.sample.read_bytes()]
        get.side_effect=[a,b,c]
        raw='nxm://stardewvalley/mods/123/files/42?key=sample&expires='+str(int(time.time())+900)
        link=nexus.lookup(raw,'mocked_key',[])
        self.assertEqual(link['files'][0]['id'],42)
        path=self.root/'received'
        nexus.download(raw,42,'mocked_key',path)
        self.assertEqual(path.read_bytes(),self.sample.read_bytes())
        self.assertEqual(get.call_args_list[1].kwargs['params']['key'],'sample')
        self.assertNotIn('apikey',get.call_args_list[2].kwargs['headers'])
        self.assertEqual(get.call_args_list[0].kwargs['headers']['apikey'],'mocked_key')
        self.assertTrue(mods.import_mod(self.library,path).is_dir())
    @patch('nexus.api')
    def test_bad_cdn(self,api):
        api.return_value=[{'URI':'https://example.org/file.zip'}]
        with self.assertRaises(mods.Problem):
            nexus.download('https://www.nexusmods.com/stardewvalley/mods/1',42,'testkey',self.root/'d')
    @unittest.skipUnless((server.HOME/'runtime/StardewValley-iOS.ipa').exists(),'local host test')
    def test_host(self):
        self.assertEqual(pack.check_host(server.HOME/'runtime/StardewValley-iOS.ipa'),'14.0')
        with self.assertRaises(mods.Problem):pack.check_host(self.sample)
    def test_origin(self):
        app=server.create(self.root,17816)
        with app.test_client() as c:
            local='http://127.0.0.1:17816'
            self.assertEqual(c.get('/',base_url='http://other.com').status_code,403)
            html=c.get('/',base_url=local).text
            token=re.search('name="valley-ipa" content="([^"]+)"',html)[1]
            self.assertEqual(c.post('/api/state',base_url=local).status_code,403)
            self.assertEqual(c.post('/api/state',base_url=local,headers={'X-Valley':token,'Origin':'https://other.com'}).status_code,403)
            self.assertEqual(c.post('/api/state',base_url=local,headers={'X-Valley':token}).status_code,200)

if __name__=='__main__':unittest.main()
