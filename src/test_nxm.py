"""No real Nexus requests, registry writes, PC mod installs, credentials or game files."""
import json, re, tempfile, threading, time, unittest, zipfile
from pathlib import Path
from unittest.mock import patch
from waitress import create_server
from mods import Problem
import nxm, nexus, server

def link(mid=1915,file=42,uid=10):
    return f'nxm://stardewvalley/mods/{mid}/files/{file}?key=fixture&expires={int(time.time())+600}&user_id={uid}'

class TestNxm(unittest.TestCase):
    def test_queue(self):
        q=nxm.Inbox()
        raw=link()
        q.receive(raw)
        q.receive(raw)
        rows=q.poll()['items']
        self.assertEqual(len(rows),1)
        self.assertNotIn('fixture',str(rows))
        self.assertTrue(rows[0]['authorized'])
        ident=rows[0]['id']
        self.assertEqual(q.get(ident)['link'],raw)
        q.discard(ident)
        q.receive(raw)
        self.assertEqual(q.poll()['items'],[])
        for bad in [link().replace('stardewvalley','skyrim'),link()+'&key=second',
                link()+'" --port 999',link().replace('key=fixture','key='),'https://www.nexusmods.com/stardewvalley/mods/1915',
                'nxm://stardewvalley/mods/1/files/2?key=test&expires=123']:
            with self.assertRaises(Problem):q.receive(bad)
    def test_command(self):
        self.assertTrue(nxm.command(17816).endswith(' --port 17816 --nxm "%1"'))
    @patch('nxm.registration',return_value='enabled')
    @patch('nexus.validate',return_value={'uid':'10','name':'Test','premium':False})
    @patch('nexus.download')
    def test_account_and_pc(self,download,*unused):
        with tempfile.TemporaryDirectory() as tmp:
            root=Path(tmp)
            (root/'PC').mkdir()
            with patch('mods.detect_game',return_value=root/'PC'):
                app=server.create(root,17818)
            client=app.test_client()
            url='http://127.0.0.1:17818'
            token=re.search('name="valley-ipa" content="([^"]+)"',client.get('/',base_url=url).text)[1]
            def post(action,**data):return client.post('/api/'+action,base_url=url,headers={'X-Valley':token},json=data)
            post('receive',link=link(uid=11))
            ident=post('inbox').json['items'][0]['id']
            self.assertEqual(post('accept',id=ident,key='fake-key').status_code,400)
            self.assertFalse(download.called)
            post('dismiss',id=ident)
            post('receive',link=link())
            ident=post('inbox').json['items'][0]['id']
            download.side_effect=mock_download
            response=post('accept',id=ident,key='fake-key')
            self.assertEqual(response.status_code,200)
            self.assertEqual(post('inbox').json['items'],[])
            ids=response.json['added']
            self.assertEqual(len(ids),1)
            app.state['status']['error']=''
            self.assertEqual(post('pc-install',ids=ids).json['count'],1)
            self.assertEqual(post('pc-install',ids=ids).status_code,400)
            self.assertEqual(len(list((root/'PC/Mods').rglob('manifest.json'))),1)

def mock_download(url,fid,secret,target):
    assert fid==42 and secret=='fake-key' and nexus.parse(url)[2]['key']=='fixture'
    with zipfile.ZipFile(target,'w') as z:
        z.writestr('Test/manifest.json',json.dumps({'Name':'Inbox demo','Version':'1.0','UniqueID':'XLGIOS.Test',
            'ContentPackFor':{'UniqueID':'Pathoschild.ContentPatcher'}}))
        z.writestr('Test/content.json','{"Format":"2.0.0","Changes":[]}')

def browser_check():
    from playwright.sync_api import sync_playwright,expect
    with tempfile.TemporaryDirectory() as tmp,patch('nxm.registration',return_value='enabled'),\
        patch('nexus.validate',return_value={'uid':'10','name':'Example','premium':False}),\
        patch('nexus.download',side_effect=mock_download) as mock,patch('nexus.api',return_value={
            'files':[{'file_id':42,'category_id':1,'category_name':'MAIN','version':'1.0','name':'Example'}]}):
        app=server.create(Path(tmp),17819)
        srv=create_server(app,host='127.0.0.1',port=17819,threads=8)
        threading.Thread(target=srv.run,daemon=True).start()
        try:
            with sync_playwright() as pw:
                browser=pw.chromium.launch(channel='msedge',headless=True)
                ctx=browser.new_context()
                ctx.route('https://**/*',lambda r:r.fulfill(status=200,body='Fake sign-in page'))
                page=ctx.new_page()
                page.goto('http://127.0.0.1:17819/')
                page.wait_for_selector('.row')
                page.locator('#keyBtn').click()
                page.locator('#key').fill('fake-key')
                page.locator('#login').click()
                expect(page.locator('#keyLabel')).to_have_text('Example')
                page.locator('#nexus').fill('https://www.nexusmods.com/stardewvalley/mods/1915')
                page.locator('#lookup').click()
                with page.expect_popup() as popup:page.locator('#websiteAuth').click()
                popup.value.wait_for_url('**/1915?tab=files&file_id=42&nmm=1')
                popup.value.close()
                app.inbox.receive(link(file=43))
                expect(page.locator('#nxmQueue')).to_contain_text('43',timeout=10000)
                assert not mock.called
                app.inbox.receive(link())
                expect(page.locator('#selected')).to_contain_text('Inbox demo',timeout=20000)
                expect(page.locator('#nxmQueue')).to_contain_text('43')
                assert mock.call_count==1
                assert 'fixture' not in page.content()
                browser.close()
                print('PASS: standard account, official link, unrelated callback held, exact match auto-import.')
        finally:srv.close()

if __name__=='__main__':browser_check()
