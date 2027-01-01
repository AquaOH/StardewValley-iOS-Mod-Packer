"""Build standalone POSIX distributions on the Windows build host. No user data."""
from pathlib import Path
import argparse,hashlib,json,os,plistlib,shutil,struct,subprocess,sys,tarfile,tempfile,zipfile
from concurrent.futures import ThreadPoolExecutor
import requests
import build_launchers,public_build
from build_launchers import ROOT,STAGE

CACHE=ROOT/'artifacts/cache'
OUTPUT=ROOT/'dist'
from product import VERSION, NAME, filename
LOCK=json.loads((ROOT/'desktop/dependencies.json').read_text('utf8'))
sys.path.insert(0,str(ROOT/'src'))
import pack

def cached(row):
    name,url,digest=row
    CACHE.mkdir(exist_ok=True,parents=True)
    dest=CACHE/name
    if not dest.exists():
        resp=requests.get(url,timeout=(15,120))
        resp.raise_for_status()
        if hashlib.sha256(resp.content).hexdigest()!=digest:raise ValueError(name)
        dest.write_bytes(resp.content)
    if pack.sha(dest)!=digest:raise ValueError('Incorrect checksum for '+name)
    return dest

def runtime(res,platform):
    table=LOCK[platform]
    # Only ship the interpreter, the standard library, and the required runtime wheels.
    # Copy regular files only. Launchers use the real versioned binary, not symlinks.
    with tarfile.open(cached(table['python']),'r:gz') as t:
        for f in t:
            name=f.name
            if not f.isfile() or not (name=='python/bin/python3.13' or name.startswith('python/lib/python3.13/')
                or name.startswith('python/lib/libpython') and not name.endswith('.in')):continue
            if any(x in name for x in ('/ensurepip/','/test/','/site-packages/','/__pycache__/','/idlelib/','/tkinter/')):continue
            dest=res/name
            if not dest.resolve().is_relative_to(res.resolve()):raise ValueError(name)
            dest.parent.mkdir(exist_ok=True,parents=True)
            with dest.open('wb') as out:shutil.copyfileobj(t.extractfile(f),out)
    packages=res/'python/lib/python3.13/site-packages'
    packages.mkdir(exist_ok=True,parents=True)
    with ThreadPoolExecutor(5) as pool:
        for wheel in pool.map(cached,table['wheels']):
            with zipfile.ZipFile(wheel) as z:
                for info in z.infolist():
                    if info.is_dir():continue
                    if not (packages/info.filename).resolve().is_relative_to(packages.resolve()):raise ValueError(info.filename)
                    z.extract(info,packages)
    for p in ['rapidjson','markupsafe']:
        if not list(packages.rglob(p+'*.so')) and not list((packages/p).glob('*.so')):
            raise ValueError('Missing compiled module '+p)

def app_icon(path):
    icon=(ROOT/'src/leaf.ico').read_bytes()
    image=icon[struct.unpack_from('<I',icon,18)[0]:]
    if image[:4]==b'\x89PNG':
        path.write_bytes(b'icns'+struct.pack('>I',len(image)+16)+b'ic08'+struct.pack('>I',len(image)+8)+image)

def sign_mac(bundle,signer):
    if not signer: raise RuntimeError('rcodesign is required for the macOS bundles')
    logfile=ROOT/'artifacts'/('codesign-'+bundle.parent.parent.name+'.log')
    with logfile.open('wb') as log:
        subprocess.run([signer,'sign',str(bundle)],stdout=log,stderr=subprocess.STDOUT,check=True)
    import lief
    # Validate the Mach-O signature and packaging paths without relying on host file extensions.
    for p in [bundle/'Contents/MacOS'/NAME,bundle/'Contents/Resources/python/bin/python3.13',
              *bundle.rglob('*.so'),*bundle.rglob('*.dylib')]:
        b=lief.parse(p.read_bytes())
        if not b.has_code_signature:
            raise ValueError('Missing ad-hoc signature: '+str(p))
    resources=plistlib.loads((bundle/'Contents/_CodeSignature/CodeResources').read_bytes())
    if not resources['files2'] or any('\\' in f for f in resources['files2']):
        raise ValueError('Invalid macOS resource manifest paths')

def pack_one(name,signer,rebuild=True):
    mac=name.startswith('macos')
    exe=build_launchers.compile_one(name) if rebuild else STAGE/name
    OUTPUT.mkdir(exist_ok=True)
    with tempfile.TemporaryDirectory(dir=ROOT/'artifacts',prefix='stage-') as temp:
        stage=Path(temp)/name
        folder=stage/NAME
        if mac:
            bundle=folder/(NAME+'.app')
            res=bundle/'Contents/Resources'
            binpath=bundle/'Contents/MacOS'/NAME
        else:
            res=folder/'lib'
            binpath=folder/NAME
        res.mkdir(parents=True)
        binpath.parent.mkdir(parents=True,exist_ok=True)
        shutil.copyfile(exe,binpath)
        public_build.stage(res/'src')
        runtime(res,name)
        for doc in ['README.md','GUIDE.md','LICENSE']:
            shutil.copyfile(ROOT/doc,folder/doc)
        if mac:
            app_icon(res/'AppIcon.icns')
            info=dict(CFBundleName=NAME,CFBundleDisplayName=NAME,CFBundleIdentifier='app.xlgios.desktop',
                CFBundleShortVersionString=VERSION,CFBundleVersion=VERSION,CFBundlePackageType='APPL',
                CFBundleExecutable=NAME,CFBundleIconFile='AppIcon.icns',LSMinimumSystemVersion='11.0',
                NSHighResolutionCapable=True,LSUIElement=True,CFBundleInfoDictionaryVersion='6.0',
                CFBundleURLTypes=[dict(CFBundleURLName='app.xlgios.desktop.nxm',CFBundleURLSchemes=['nxm'],CFBundleTypeRole='Viewer')])
            (bundle/'Contents/Info.plist').write_bytes(plistlib.dumps(info))
            sign_mac(bundle,signer)
        def executable(p):
            return p==binpath or p.name=='python3.13' or p.suffix in {'.so','.dylib'}
        files=sorted(p for p in folder.rglob('*') if p.is_file())
        out=OUTPUT/filename(name)
        dest=stage/out.name
        if mac:
            with zipfile.ZipFile(dest,'w',compression=zipfile.ZIP_DEFLATED,compresslevel=4) as archive:
                for file in files:
                    item=zipfile.ZipInfo.from_file(file,file.relative_to(stage).as_posix())
                    item.compress_type=zipfile.ZIP_DEFLATED
                    item.create_system=3
                    item.external_attr=(0o100755 if executable(file) else 0o100644)<<16
                    with file.open('rb') as src,archive.open(item,'w') as dst:shutil.copyfileobj(src,dst)
            with zipfile.ZipFile(dest) as archive:
                assert archive.testzip() is None
                assert archive.getinfo(binpath.relative_to(stage).as_posix()).external_attr>>16 & 0o111
        else:
            with tarfile.open(dest,'w:gz',compresslevel=4) as archive:
                for file in files:
                    item=archive.gettarinfo(str(file),file.relative_to(stage).as_posix())
                    item.mode=0o755 if executable(file) else 0o644
                    item.uid=item.gid=0
                    item.uname=item.gname=''
                    with file.open('rb') as src:archive.addfile(item,src)
            with tarfile.open(dest) as archive:
                assert archive.getmember(NAME+'/'+NAME).mode==0o755
        os.replace(dest,out)
        print('Verified:',out.name,out.stat().st_size,flush=True)

if __name__=='__main__':
    cli=argparse.ArgumentParser()
    cli.add_argument('--signer',default=shutil.which('rcodesign'))
    cli.add_argument('--reuse-launchers',action='store_true')
    cli.add_argument('targets',nargs='*')
    opts=cli.parse_args()
    for target in opts.targets or LOCK:
        if target not in LOCK:raise SystemExit('Unknown platform')
        pack_one(target,opts.signer,not opts.reuse_launchers)
