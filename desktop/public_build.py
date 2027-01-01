"""Build only the desktop product. Do not use local game references, Mod folders or IPA files."""
import os,shutil,subprocess,sys,tempfile,zipfile
from pathlib import Path

ROOT=Path(__file__).resolve().parents[1]
sys.path.insert(0,str(ROOT/'src'))
import ios_links,local_setup,product

OUT=ROOT/'dist'
WEB=('account.js','app.css','app.js','farm.svg','i18n.js','index.html','leaf.svg','nxm.js')
PYTHON=('server','start','nxm','pack','nexus','mods','desktop','product','local_setup','prepare_runtime','build_mobile','ios_links')
DOCS=('README.md','README.zh-CN.md','GUIDE.md','LICENSE')

def stage(dest):
    web=dest/'web'
    web.mkdir(parents=True)
    for name in WEB:shutil.copyfile(ROOT/'src/web'/name,web/name)
    for name in PYTHON:
        shutil.copyfile(ROOT/'src'/(name+'.py'),dest/(name+'.py'))
    components=dest/'components'
    components.mkdir()
    for name in local_setup.SOURCE_FILES:
        shutil.copyfile(ROOT/'mobile'/name,components/name)
    for name in local_setup.PORT_FILES:
        shutil.copyfile(ROOT/'port'/name,components/name)
    shutil.copyfile(ROOT/'mobile/manifest.json',components/'component.json')
    (components/'version.txt').write_text(product.VERSION,encoding='ascii')
    with tempfile.TemporaryDirectory(dir=ROOT/'artifacts') as tmp:
        ios_links.framework(Path(tmp))
        with zipfile.ZipFile(components/'links.zip','w') as z:
            for n in local_setup.BRIDGE:z.write(Path(tmp)/n,n)

def windows():
    OUT.mkdir(exist_ok=True)
    (ROOT/'artifacts').mkdir(exist_ok=True)
    with tempfile.TemporaryDirectory(dir=ROOT/'artifacts') as tmp:
        base=Path(tmp)
        src=base/'src'
        stage(src)
        subprocess.run([sys.executable,'-m','PyInstaller','--onefile','--windowed','--clean',
            '--name',product.NAME,'--icon',str(ROOT/'src/leaf.ico'),
            '--add-data','web;web','--add-data','components;components',
            '--workpath',str(base/'work'),'--specpath',str(src),'--distpath',str(base/'bin'),
            str(src/'server.py')],cwd=src,check=True)
        exe=base/'bin'/(product.NAME+'.exe')
        from PyInstaller.archive.readers import CArchiveReader
        from verify import reject_private
        archive=CArchiveReader(str(exe))
        reject_private(archive.toc)
        data={n.replace('\\','/'):n for n in archive.toc}
        expected={'components/'+n for n in (*local_setup.SOURCE_FILES,*local_setup.PORT_FILES,'component.json','links.zip','version.txt')}
        if {n for n in data if n.startswith('components/')}!=expected:
            raise ValueError('Unexpected app resources in Windows executable')
        if archive.extract(data['components/links.zip'])!=(src/'components/links.zip').read_bytes():
            raise ValueError('The embedded URL framework does not match the build')
        subprocess.run([str(exe),'--self-test'],cwd=base,check=True,timeout=100)
        target=OUT/product.filename('windows-x64')
        with zipfile.ZipFile(base/target.name,'x',zipfile.ZIP_DEFLATED,compresslevel=3) as z:
            z.write(exe,product.NAME+'/'+exe.name)
            for doc in DOCS:z.write(ROOT/doc,product.NAME+'/'+doc)
        os.replace(base/target.name,target)
        print('Verified',target.name)

if __name__=='__main__':windows()
