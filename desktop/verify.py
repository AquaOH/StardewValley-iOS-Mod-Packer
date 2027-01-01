"""Verify portable archive contents without executing foreign binaries."""
import io,sys,json,hashlib,plistlib,re,struct,tarfile,zipfile
from pathlib import Path

root=Path(__file__).resolve().parents[1]
dist=root/'dist'
sys.path.insert(0,str(root/'src'))
from product import NAME, TARGETS, VERSION, filename
P=NAME+'/'
def digest(b):return hashlib.sha256(b).digest()

def check_mac(data,arm,info=None,resources=None):
    # Ad-hoc signatures have no certificate chain. Verify CodeDirectory hashes only.
    assert data[:4]==bytes.fromhex('cffaedfe')
    assert struct.unpack_from('<I',data,4)[0]==(0x100000c if arm else 0x1000007)
    offset=32
    for _ in range(struct.unpack_from('<I',data,16)[0]):
        kind,size=struct.unpack_from('<II',data,offset)
        if kind==29:
            sig=struct.unpack_from('<I',data,offset+8)[0]
            cd=sig+struct.unpack_from('>I',data,sig+16)[0]
            header=struct.unpack_from('>9I4B',data,cd)
            magic,_,_,flags,table,_,special,count,limit,hs,ht,_,shift=header
            assert magic==0xfade0c02 and flags&2 and hs==32 and ht==2 and sig==limit
            step=1<<shift
            assert count==(limit+step-1)//step
            off=cd+table
            for pos in range(0,limit,step):
                assert digest(data[pos:min(limit,pos+step)])==data[off:off+hs]
                off+=hs
            if info is not None:
                base=cd+table
                assert special>=3 and digest(info)==data[base-32:base]
                assert digest(resources)==data[base-96:base-64]
            return
        offset+=size
    raise ValueError('No ad-hoc signature')


def reject_private(names):
    deny={'runtime','mod_library','mods','output','saves','errorlogs','content','smapi-internal',
          'settings.json','manifest.json','stardew valley.dll','stardewmoddingapi.dll','sdvios','xlgios.manager.dll'}
    for name in names:
        parts=name.replace('\\','/').casefold().split('/')
        if any(n in deny or n in ('','..','.') for n in parts) or name.lower().endswith((
           '.ipa','.xnb','.xwb','.xsb','.pfx','.mobileprovision','.p12','.key','.7z','.rar')):
            raise ValueError('Forbidden release file: '+name)

def common(names):
    assert names and len(names)==len(set(names))
    assert all(n.startswith(P) and not re.search(r'[\u3400-\u9fff]',n) for n in names)
    reject_private(names)
    assert all(not n.endswith('.dll') for n in names)

def check_docs(read):
    for name in ('README.md','README.zh-CN.md','GUIDE.md','LICENSE'):
        assert read(P+name)==(root/name).read_bytes(),name

def resources(names,read,folder):
    components=folder+'src/components/'
    assert read(components+'version.txt').decode('ascii')==VERSION
    check_docs(read)
    for n in names:
        if n.startswith(folder+'src/'):
            assert not n.endswith(('.ipa','.dll','.exe','.pdb','.xnb'))
        if n.endswith('.zip'):
            assert n==components+'links.zip'
            with zipfile.ZipFile(io.BytesIO(read(n))) as z:
                assert set(z.namelist())=={'Info.plist','XLGIOSLinks'} and z.testzip() is None

def verify(path):
    print('Checking',path.name,flush=True)
    arm='arm64' in path.name
    if 'linux' in path.name:
        with tarfile.open(path,'r:gz') as t:
            common(t.getnames())
            assert all(m.isfile() for m in t)
            resources(t.getnames(),lambda n:t.extractfile(n).read(),P+'lib/')
            for file in [P+NAME,P+'lib/python/bin/python3.13']:
                assert t.getmember(file).mode&0o111
                b=t.extractfile(file).read(20)
                assert b[:4]==b'\x7fELF' and struct.unpack_from('<H',b,18)[0]==(183 if arm else 62)
        return
    with zipfile.ZipFile(path) as z:
        common(z.namelist())
        assert z.testzip() is None
        if 'windows' in path.name:
            check_docs(z.read)
            assert set(z.namelist())=={P+NAME+'.exe',P+'GUIDE.md',P+'README.md',P+'README.zh-CN.md',P+'LICENSE'}
            exe=z.read(P+NAME+'.exe')
            assert struct.unpack_from('<H',exe,struct.unpack_from('<I',exe,0x3c)[0]+4)[0]==0x8664
            return
        base=P+NAME+'.app/Contents/'
        resources(z.namelist(),z.read,base+'Resources/')
        info=z.read(base+'Info.plist')
        signatures=z.read(base+'_CodeSignature/CodeResources')
        meta=plistlib.loads(info)
        assert meta['CFBundleExecutable']==NAME and meta['CFBundleShortVersionString']==VERSION
        for name,val in plistlib.loads(signatures)['files2'].items():
            assert digest(z.read(base+name))==val['hash2']
        for name in ['MacOS/'+NAME,'Resources/python/bin/python3.13']:
            assert z.getinfo(base+name).external_attr>>16&0o111
        check_mac(z.read(base+'MacOS/'+NAME),arm,info,signatures)
        for name in z.namelist():
            if name.endswith(('.so','.dylib','/bin/python3.13')):check_mac(z.read(name),arm)

if __name__=='__main__':
    if not __debug__:raise RuntimeError('Release checks require assertions enabled')
    lines=[]
    targets=sys.argv[1:] or TARGETS
    for target in targets:
        file=dist/filename(target)
        verify(file)
        with file.open('rb') as stream:
            lines.append(hashlib.file_digest(stream,'sha256').hexdigest()+'  '+file.name)
    if not sys.argv[1:]:
        (dist/'SHA256SUMS.txt').write_text('\n'.join(lines)+'\n',encoding='ascii',newline='\n')
