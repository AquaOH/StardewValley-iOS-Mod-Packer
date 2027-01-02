"""Local-only Web UI and build coordinator."""
from pathlib import Path
from threading import Lock, Thread, Timer, Event
import argparse, json, os, re, secrets, sys, tempfile, time, webbrowser, zipfile
from flask import Flask, request, jsonify, send_file, abort
from waitress import create_server
from werkzeug.exceptions import HTTPException
import mods, nexus, pack, nxm, desktop, product, local_setup
from mods import Problem

SOURCE=Path(__file__).resolve().parent
HOME=Path(sys.executable).parent if getattr(sys,'frozen',False) else SOURCE.parent

def create(home,port,resources=None):
    app=Flask(__name__,static_folder=None)
    app.config.update(MAX_CONTENT_LENGTH=mods.MAX_UPLOAD+8*mods.MIB, MAX_FORM_PARTS=mods.MAX_FILES,
                      MAX_FORM_MEMORY_SIZE=2*mods.MIB)
    token=secrets.token_urlsafe(32)
    local_setup.configure(home)
    host=(home if product.DISTRIBUTED else resources or home)/'runtime/StardewValley-iOS.ipa'
    out=home/'output'
    library=home/'mod_library'
    prefs=home/'settings.json'
    for directory in (out,library):
        directory.mkdir(exist_ok=True,parents=True)
    try:
        cfg=json.loads(prefs.read_text(encoding='utf-8'))
    except (OSError,ValueError):
        cfg={}
    state={'game':Path(cfg['game']) if cfg.get('game') else mods.detect_game(),
           'mods':[],'status':{},'issues':[],'job':{'phase':'idle'},'seen':time.monotonic()}
    app.state=state
    inbox=nxm.Inbox()
    app.inbox=inbox
    guard=Lock()
    def scan_all():
        g=state['game']
        info=mods.game_status(g)
        errors=[]
        if host.is_file() or not product.DISTRIBUTED:
            try: info['ios']=pack.check_host(host)
            except Problem as err: info['error']=str(err)
        pc,err=mods.scan(g/'Mods','电脑')
        imported,err2=mods.scan(library,'导入')
        errors.extend(err+err2)
        info['size']=sum(p.stat().st_size for _,p in pack.game_files(g))+(host.stat().st_size if host.is_file() else 22271504) if not info['error'] else 0
        state.update(mods=imported+pc,status=info,issues=errors)
    scan_all()
    def save_cfg():
        tmp=prefs.with_suffix('.tmp-'+secrets.token_hex(5))
        tmp.write_text(json.dumps(cfg,ensure_ascii=False,indent=2),encoding='utf-8')
        tmp.replace(prefs)

    def listing(batch=None):
        items=state['mods']
        slug=os.environ.get('XLGIOS_NEXUS_SLUG','').strip()
        defaults=[m.key for m in items if m.uid.casefold()==mods.CP and m.source=='电脑'][:1]
        return {**state['status'],'mods':[m.public() for m in items],'protocol':nxm.registration(port),
            'issues':state['issues'],'initial':cfg.get('selected',defaults),
            'added':[m.key for m in items if batch and m.path.is_relative_to(batch)],
            'out':str(out),'job':state['job'],'platform':sys.platform,'versionTag':product.VERSION,
            'distributed':product.DISTRIBUTED,'hasHost':host.is_file(),'hasManager':local_setup.manager_installed(),
            'canCompile':bool(local_setup.dotnet_path()),'slug':slug if re.fullmatch(r'[a-zA-Z0-9_-]{1,80}',slug) else ''}

    @app.before_request
    def check():
        if request.host!=f'127.0.0.1:{port}': abort(403)
        if request.headers.get('Sec-Fetch-Site')=='cross-site': abort(403)
        if request.path.startswith('/api/'):
            if request.method!='POST' or not secrets.compare_digest(request.headers.get('X-Valley',''),token):
                abort(403)
            origin=request.headers.get('Origin')
            if origin and origin!='http://'+request.host: abort(403)
        state['seen']=time.monotonic()

    @app.after_request
    def protect(r):
        r.headers['Cache-Control']='no-store'
        r.headers['Content-Security-Policy']="default-src 'self'; connect-src 'self' wss://sso.nexusmods.com; style-src 'self' 'unsafe-inline'; img-src 'self' data:; frame-ancestors 'none'; object-src 'none'; base-uri 'none'; form-action 'none'"
        r.headers['X-Content-Type-Options']='nosniff'
        r.headers['Referrer-Policy']='no-referrer'
        return r

    @app.errorhandler(Exception)
    def fail(e):
        if isinstance(e,Problem): reason=str(e)
        elif isinstance(e,HTTPException):
            return jsonify(error={413:'文件过大，请分批导入。',403:'页面已失效，请重新打开本地页面。'}.get(e.code,'请求无效。')),e.code
        elif isinstance(e,(zipfile.BadZipFile,NotImplementedError)): reason='压缩包损坏或压缩方式不受支持。'
        elif isinstance(e,OSError): reason='文件读写失败，请检查目录权限、文件占用和剩余空间。'
        else: reason='无法处理此项，请检查文件或链接格式。'
        return jsonify(error=reason),400

    @app.get('/')
    def ui():
        return (SOURCE/'web/index.html').read_text(encoding='utf-8').replace('%%TOKEN%%',token)
    @app.get('/<name>')
    def asset(name):
        if name not in ('app.js','i18n.js','account.js','nxm.js','app.css','farm.svg','leaf.svg'): abort(404)
        return send_file(SOURCE/'web'/name, mimetype={'js':'text/javascript','css':'text/css','svg':'image/svg+xml'}[name.split('.')[-1]])

    def plan(data):
        keys=data.get('keys',[])
        if not isinstance(keys,list) or not all(isinstance(k,str) for k in keys): raise Problem('选择无效。')
        chosen,errors=mods.resolve(state['mods'],keys,state['status']['api'])
        if state['status']['error']: errors.insert(0,state['status']['error'])
        return chosen,errors
    def work(game,chosen,config,only,manager,phone_links):
        def progress(p,msg): state['job']=dict(phase='running',percent=p,message=msg)
        try:
            if product.DISTRIBUTED and (manager or not only):
                progress(1,'正在本机准备 iOS 组件…')
                local_setup.prepare(game,host,manager,phone_links and not only)
            result=pack.build(game,host,out,chosen,config,progress,only,manager,phone_links)
            state['job']=dict(phase='done',percent=100,result=result)
        except Exception as e:
            msg=str(e) if isinstance(e,(Problem,OSError)) else f'打包失败（{type(e).__name__}），请刷新目录后重试。'
            state['job']=dict(phase='error',message=msg)

    @app.post('/api/<action>')
    def api(action):
        if action=='status': return state['job']
        if action=='ping': return {'ok':True}
        data=request.get_json() if request.is_json else {}
        if action=='protocol':
            return {'protocol':nxm.registration(port,data.get('action'))}
        if action=='receive':return inbox.receive(data.get('link',''))
        if action=='inbox':return inbox.poll()
        if action=='dismiss':
            inbox.discard(data.get('id'))
            return inbox.poll()
        if action=='open':
            desktop.file_manager(library if data.get('library') else out)
            return {'ok':True}
        if action=='login':
            return nexus.validate(data.get('key','').strip())
        if action=='lookup':
            return nexus.lookup(data['link'],data.get('key','').strip(),state['mods'])
        with guard:
            if action=='state': return listing()
            if action=='compatibility':
                if state['status']['error']:raise Problem(state['status']['error'])
                with tempfile.TemporaryDirectory() as tmp:
                    return local_setup.port_smapi(state['game'],host,Path(tmp),state['mods'],scan=True)
            if action=='plan':
                chosen,errors=plan(data)
                return {'keys':[m.key for m in chosen],'errors':errors}
            if state['job']['phase']=='running': raise Problem('正在打包，请稍候。')
            if action=='pc-install':
                if state['status']['error']: raise Problem(state['status']['error'])
                return {'count':mods.install_pc(state['game'],library,state['mods'],data['ids'])}
            if action=='shutdown':
                Timer(0.5,app.stop).start()
                return {'ok':True}
            if action=='refresh':
                if data.get('game'):
                    raw=Path(data['game'].strip().strip('"')).expanduser()
                    if not raw.is_absolute() or str(raw).startswith('\\\\'):raise Problem('请选择本机游戏根目录，应包含 Stardew Valley.dll。')
                    path=desktop.game_folder(raw)
                    if not path.is_absolute() or str(path).startswith('\\\\') or not (path/mods.CORE[0]).is_file():
                        raise Problem('请选择本机游戏根目录，应包含 Stardew Valley.dll。')
                    state['game']=path.resolve()
                    cfg['game']=str(state['game'])
                    save_cfg()
                scan_all()
                return listing()
            if action in ('upload','download','folder','accept'):
                with tempfile.TemporaryDirectory(prefix='ValleyIPA-') as tmp:
                    file=Path(tmp)/'archive'
                    if action=='folder':
                        batch=mods.import_mod(library,folder_files=request.files.getlist('files'))
                    else:
                        if action=='upload':
                            request.files['file'].save(file)
                            if file.stat().st_size>mods.MAX_UPLOAD: raise Problem('单个压缩包上限为 1 GiB。')
                        elif action=='accept':
                            record=inbox.get(data['id'])
                            secret=data.get('key','').strip()
                            if record['uid']:
                                account=nexus.validate(secret)
                                if account.get('uid') and account['uid']!=record['uid']:
                                    raise Problem('请在官网和工坊使用同一 N 网账号。')
                            nexus.download(record['link'],record['fid'],secret,file)
                        else: nexus.download(data['link'],data['fid'],data.get('key','').strip(),file)
                        batch=mods.import_mod(library,source=file)
                    if action=='accept':inbox.discard(data['id'])
                    scan_all()
                return listing(batch)
            if action=='build':
                chosen,errors=plan(data)
                if errors: raise Problem(' '.join(errors))
                cfg['selected']=data['keys']
                save_cfg()
                state['job']=dict(phase='running',percent=1,message='准备文件')
                Thread(target=work,args=(state['game'],chosen,bool(data.get('config')),bool(data.get('only')),bool(data.get('manager',True)),data.get('phoneLinks') is True),
                       daemon=False).start()
                return state['job']
            abort(404)
    return app

def main():
    parser=argparse.ArgumentParser()
    parser.add_argument('--no-browser',action='store_true')
    parser.add_argument('--self-test',action='store_true')
    parser.add_argument('--port',type=int,default=17816)
    parser.add_argument('--nxm')
    parser.add_argument('--protocol',choices=['enable','disable','status'])
    args=parser.parse_args()
    if args.self_test:
        import platform
        with tempfile.TemporaryDirectory() as tmp:
            app=create(Path(tmp),args.port,resources=HOME)
            if product.DISTRIBUTED:
                local_setup.validate_sources()
            else:
                pack.check_host(HOME/'runtime/StardewValley-iOS.ipa')
                manager=dict(pack.manager_files())
                assert 'Mods/XLGIOS.Manager/XLGIOS.Manager.dll' in manager
                assert pack.LINK_NAME in pack.native_bytes('SDViOS')
                assert len(pack.native_bytes('XLGIOSLinks'))>0
            assert (Path(tmp)/'output').is_dir() and (Path(tmp)/'mod_library').is_dir()
            client=app.test_client()
            url=f'http://127.0.0.1:{args.port}'
            page=client.get('/',base_url=url)
            assert page.status_code==200 and 'nxm.js' in page.text
            token=re.search('name="valley-ipa" content="([^"]+)"',page.text)[1]
            status=client.post('/api/state',json={},headers={'X-Valley':token},base_url=url)
            assert status.status_code==200 and status.json['out']==str(Path(tmp)/'output')
            assert mods.safe_relative("Test/manifest.json")=="Test/manifest.json"
            result={'system':sys.platform,'machine':platform.machine(),'python':platform.python_version(),
                    'version':product.VERSION,'resources':'ok','web':'ok'}
            if sys.stdout: print(json.dumps(result))
        return
    if args.protocol:
        result=nxm.registration(args.port,args.protocol)
        if sys.stdout:print(result)
        return
    if args.nxm:nxm.decode(args.nxm)
    url=f'http://127.0.0.1:{args.port}/'
    def forwarded():
        show=nxm.deliver(args.port,args.nxm)
        if show and not args.no_browser:webbrowser.open(url)
        return show is not None
    if forwarded():return
    app=create(desktop.data_root(HOME),args.port,resources=HOME)
    try:
        server=create_server(app,host='127.0.0.1',port=args.port,threads=5,
            max_request_body_size=mods.MAX_UPLOAD+9*mods.MIB, expose_tracebacks=False,channel_timeout=300)
    except OSError:
        if forwarded():return
        raise
    if args.nxm:app.inbox.receive(args.nxm)
    stopped=Event()
    app.stop=stopped.set
    def idle():
        while True:
            time.sleep(60)
            if time.monotonic()-app.state['seen']>3600 and app.state['job']['phase']!='running':
                stopped.set()
                return
    Thread(target=idle,daemon=True).start()
    if sys.stdout: print(url,flush=True)
    if not args.no_browser: Timer(0.4,lambda:webbrowser.open(url)).start()
    try:
        while not stopped.is_set():
            server.asyncore.loop(timeout=.5,map=server._map,count=1)
    finally:
        server.task_dispatcher.shutdown()
        server.asyncore.close_all(map=server._map,ignore_all=True)

if __name__=='__main__':
    try:
        main()
    except Exception as error:
        if sys.stderr: raise
        import ctypes
        ctypes.windll.user32.MessageBoxW(0,str(error) if isinstance(error,Problem) else '检查游戏目录、程序目录写入权限和端口 17816。',
                                        '星露谷 IPA 工坊未能启动',16)
