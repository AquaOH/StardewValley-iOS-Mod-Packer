"""Headless UI integration on a disposable local library. Run with pytest-free Playwright."""
import argparse, hashlib, json, sys, tempfile, threading, zipfile
from pathlib import Path
from waitress import create_server
import server
from mods import CP

def run(testdir, url, build, screenshots, full=True):
    from playwright.sync_api import sync_playwright, expect
    with sync_playwright() as pw:
        browser=pw.chromium.launch(channel='msedge',headless=True)
        page=browser.new_page(viewport={'width':1400,'height':940})
        failures=[]
        page.on('pageerror',lambda err: failures.append(str(err)))
        page.on('console',lambda m:print(m.type,m.text[:120]) if m.type=='error' else None)
        page.goto(url)
        page.wait_for_selector('.row',timeout=15000)
        def el(css):return page.locator(css)
        def snap(name):
            if screenshots: page.screenshot(path=str(screenshots/(name+'.png')))
        snap('desktop')
        print('Scanned',el('.row').count(),el('#chosen').inner_text(),flush=True)
        page.set_viewport_size({'width':390,'height':850})
        assert page.evaluate("document.body.scrollWidth <= window.innerWidth")
        snap('phone')
        page.set_viewport_size({'width':1280,'height':810})
        el('#language').click()
        expect(el('#build')).to_contain_text('Build IPA')
        expect(el('#chosen')).to_contain_text('Selected')
        expect(el('aside')).to_contain_text('In-game mod manager')
        expect(el('#phoneLinks')).not_to_be_checked()
        el('#phoneLinks').check()
        el('#includeManager').uncheck()
        expect(el('#phoneLinks')).to_be_disabled()
        expect(el('#phoneLinks')).not_to_be_checked()
        el('#includeManager').check()
        expect(el('#phoneLinks')).to_be_enabled()
        expect(el('.row').first).not_to_contain_text('代码 Mod')
        snap('english')
        el('#compatCheck').click()
        expect(el('#compatRows section').first).to_be_visible(timeout=30000)
        expect(el('#compat h2')).to_contain_text('Harmony compatibility')
        el('#compat .close').click()
        el('#keyBtn').click()
        expect(el('#login')).to_contain_text('Verify and sign in')
        snap('account')
        def mock_login(route):
            if route.request.post_data_json['key']=='mocked-key':
                route.fulfill(json={'name':'Test user','premium':True})
            else:
                route.fulfill(status=400,json={'error':'Invalid key'})
        page.route('**/api/login',mock_login)
        el('#key').fill('bad-key')
        el('#login').click()
        expect(el('#loginMsg')).to_contain_text('Invalid key')
        el('#key').fill('mocked-key')
        el('#login').click()
        expect(el('#keyLabel')).to_have_text('Test user')
        assert page.evaluate("!JSON.stringify([localStorage,sessionStorage]).includes('mocked-key')")
        el('#keyBtn').click()
        expect(el('#tier')).to_have_text('Premium')
        el('#logout').click()
        expect(el('#keyLabel')).to_have_text('Sign in to Nexus')
        page.unroute('**/api/login',mock_login)
        el('#language').click()
        expect(el('#build')).to_contain_text('生成 IPA')
        print('Locale switch and mock browser sign-in/logout OK',flush=True)
        el('#openSettings').click()
        expect(el('#gamePath')).not_to_have_value('')
        el('#settings .close').first.click()
        el('#clear').click()
        expect(el('#chosen')).to_contain_text('已选 0')
        el('#nexus').fill('https://www.nexusmods.com/stardewvalley/mods/1915?tab=files')
        el('#lookup').click()
        el('#found button').filter(has_text='使用本机版本').first.click(timeout=9000)
        expect(el('#selected')).to_contain_text('Content Patcher')
        if build:
            el('#build').click()
            expect(el('#result')).to_be_visible(timeout=120000)
            print(el('#result').inner_text(),flush=True)
            expect(el('#result')).to_contain_text('待签名')
            if full:
                import pack,mods
                ipa=next((testdir/'output').glob('*-unsigned.ipa'))
                report=json.loads(ipa.with_suffix('.json').read_text('utf-8'))
                assert report['compatibilityMode'] and not report['nxmProtocol']
                with zipfile.ZipFile(ipa) as z,zipfile.ZipFile(testdir/'runtime/StardewValley-iOS.ipa') as host:
                    for name in ('Info.plist','SDViOS'):
                        assert z.read(pack.APP+name)==host.read(pack.APP+name)
                    assert not any(n.startswith(pack.APP+pack.BRIDGE) for n in z.namelist())
                    assert pack.APP+pack.MANAGER_ROOT+'XLGIOS.Manager.dll' in z.namelist()
                    manager=z.read(pack.APP+pack.MANAGER_ROOT+'XLGIOS.Manager.dll')
                    assert b'OpenConfig' in manager and b'SaveConfig' in manager
                    expected=json.loads((Path(__file__).resolve().parents[1]/'mobile/manifest.json').read_text('utf8'))
                    assert json.loads(z.read(pack.APP+pack.MANAGER_ROOT+'manifest.json'))['Version']==expected['Version']
                    assert all(pack.APP+n in z.namelist() for n in mods.CORE)
                    port=z.read(pack.APP+'StardewModdingAPI.dll')
                    assert hashlib.sha256(port).hexdigest()==report['smapiPortSHA256']
                    assert b'get_BundleDir' in port and b'XlgBridge' in port
                    assert b'Dispatch' in z.read(pack.APP+'XlgBridge.dll')
            snap('success')
        if not full:
            assert not failures,failures
            browser.close()
            return
        dummy=testdir/'demo.zip'
        demo={'Name':'示例内容包','UniqueID':'Test.Demo','Version':'1.0.0','ContentPackFor':{'UniqueID':'Pathoschild.ContentPatcher'}}
        with zipfile.ZipFile(dummy,'w') as z:
            z.writestr('[CP] Demo/manifest.json',json.dumps(demo))
            z.writestr('[CP] Demo/content.json','{"Format":"2.0.0","Changes":[]}')
        el('#clear').click()
        expect(el('#chosen')).to_contain_text('已选 0')
        el('#file').set_input_files(dummy)
        expect(el('#chosen')).to_contain_text('1 个前置',timeout=18000)
        expect(el('#selected')).to_contain_text('示例内容包')
        el('#modsZip').click()
        expect(el('#result')).to_contain_text('已导出',timeout=25000)
        archive=next((testdir/'output').glob('*.zip'))
        with zipfile.ZipFile(archive) as z:
            assert 'Mods/[CP] Demo/content.json' in z.namelist() and 'Mods/ContentPatcher/ContentPatcher.dll' in z.namelist()
            assert 'Mods/XLGIOS.Manager/XLGIOS.Manager.dll' in z.namelist()
        local=testdir/'new folder'
        local.mkdir()
        demo.update(Name='缺前置的包',UniqueID='Test.Missing',ContentPackFor={'UniqueID':'Unknown.Dependency'})
        (local/'manifest.json').write_text(json.dumps(demo),encoding='utf-8')
        el('#folder').set_input_files(local)
        expect(el('#problems')).to_contain_text('Unknown.Dependency',timeout=18000)
        expect(el('#build')).to_be_disabled()
        print('Zip input, dependencies, folder upload, missing dependency OK',flush=True)
        el('#clear').click()
        expect(el('#chosen')).to_contain_text('已选 0')
        el('#search').fill('FlashShifter.StardewValleyExpandedCP')
        if el('.row').count():
            el('.row input').first.check()
            expect(el('#chosen')).to_contain_text('4 个前置')
            print('SVE dependency chain OK',flush=True)
        assert not failures,failures
        browser.close()

if __name__=='__main__':
    parser=argparse.ArgumentParser()
    parser.add_argument('--screens',type=Path)
    parser.add_argument('--build',action='store_true')
    parser.add_argument('--url')
    opt=parser.parse_args()
    if opt.url:
        run(None,opt.url,opt.build,opt.screens,False)
    else:
        with tempfile.TemporaryDirectory() as tmp:
            root=Path(tmp)
            import shutil
            shutil.copytree(server.HOME/'runtime',root/'runtime')
            app=server.create(root,17817)
            srv=create_server(app,host='127.0.0.1',port=17817)
            threading.Thread(target=srv.run,daemon=True).start()
            try: run(root,'http://127.0.0.1:17817/',opt.build,opt.screens)
            finally: srv.close()
