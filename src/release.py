"""Build a named public release from source-only staging, with no game or mods."""
import argparse,hashlib,os,subprocess,sys,zipfile
from pathlib import Path
import product

root=Path(__file__).resolve().parents[1]
sys.path.insert(0,str(root/'desktop'))

def rcodesign():
    import requests
    base='https://github.com/indygreg/apple-platform-rs/releases/download/apple-codesign%2F0.29.0/'
    name='apple-codesign-0.29.0-x86_64-pc-windows-msvc.zip'
    cache=root/'artifacts/cache'
    cache.mkdir(exist_ok=True,parents=True)
    archive=cache/name
    if not archive.exists():
        r=requests.get(base+name,timeout=(10,120))
        r.raise_for_status()
        archive.write_bytes(r.content)
    if hashlib.sha256(archive.read_bytes()).hexdigest()!='54bb500e2da7a8de02fcae0f331d1cac6e6d7173b4281042ff9c528ba3159aaa':
        raise ValueError('rcodesign checksum mismatch')
    with zipfile.ZipFile(archive) as z:
        exe=cache/'rcodesign.exe'
        exe.write_bytes(z.read(next(n for n in z.namelist() if n.endswith('rcodesign.exe'))))
    return str(exe)

def main():
    if not __debug__:raise RuntimeError('Assertions are required')
    parser=argparse.ArgumentParser()
    parser.add_argument('os',choices=['all','windows','macos','linux'],nargs='?',default='all')
    args=parser.parse_args()
    import public_build,package,verify
    targets=[n for n in product.TARGETS if args.os=='all' or n.startswith(args.os+'-')]
    for target in targets:
        if target=='windows-x64':public_build.windows()
        else:package.pack_one(target,rcodesign() if target.startswith('macos') else None)
        verify.verify(root/'dist'/product.filename(target))
    if args.os=='all':subprocess.run([sys.executable,str(root/'desktop/verify.py')],check=True)

if __name__=='__main__':main()
