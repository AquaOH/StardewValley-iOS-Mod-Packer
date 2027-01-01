"""Read-only detection, isolated imports and dependency resolution."""
from dataclasses import dataclass
from pathlib import Path, PurePosixPath
import hashlib, json, os, re, shutil, stat, subprocess, tempfile, uuid, zipfile
import pefile
import rapidjson
import desktop, ntpath

MIB = 1024**2
MAX_UPLOAD, MAX_EXPANDED, MAX_FILES = 1024*MIB, 3*1024*MIB, 40000
TOUCH = 'com.deadakj.sdviostouchcontrols'
MANAGER = 'xlgios.manager'
CP = 'pathoschild.contentpatcher'
CORE = ['Stardew Valley.dll', 'StardewValley.GameData.dll', 'xTile.dll', 'BmFont.dll',
        'CPExtBmFont.dll', 'Lidgren.Network.dll', 'System.Data.HashFunction.Interfaces.dll',
        'System.Data.HashFunction.Core.dll', 'System.Data.HashFunction.xxHash.dll',
        'Steamworks.NET.dll', 'GalaxyCSharp.dll', 'TextCopy.dll',
        'Microsoft.Extensions.DependencyInjection.Abstractions.dll', 'StardewModdingAPI.dll']
class Problem(Exception):
    pass

def detect_game():
    roots = desktop.steam_roots()
    if os.name == 'nt':
        import winreg
        try:
            with winreg.OpenKey(winreg.HKEY_CURRENT_USER, r'Software\Valve\Steam') as key:
                roots.insert(0, Path(winreg.QueryValueEx(key, 'SteamPath')[0]))
        except OSError:
            pass
    for root in roots[:]:
        vdf = root/'steamapps/libraryfolders.vdf'
        if vdf.exists():
            paths = re.findall(r'"path"\s+"([^"]+)"', vdf.read_text(encoding='utf-8', errors='replace'))
            roots.extend(Path(p.replace('\\\\','\\')) for p in paths)
    for root in roots:
        game = desktop.game_folder(root/'steamapps/common/Stardew Valley')
        if (game/CORE[0]).is_file():
            return game.resolve()
    return roots[0]/'steamapps/common/Stardew Valley'

def dll_version(file):
    if not file.is_file():
        return ''
    try:
        with pefile.PE(str(file), fast_load=True) as pe:
            pe.parse_data_directories(directories=[2])
            info = pe.VS_FIXEDFILEINFO[0]
            return f'{info.FileVersionMS>>16}.{info.FileVersionMS&65535}.{info.FileVersionLS>>16}'
    except (OSError, pefile.PEFormatError, AttributeError, IndexError):
        return ''

def game_status(game):
    v, api = dll_version(game/CORE[0]), dll_version(game/CORE[-1])
    required = CORE + ['Content/Data/Objects.xnb', 'Content/XACT/Wave Bank.xwb',
                       'smapi-internal/0Harmony.dll', 'smapi-internal/config.json',
                       'smapi-internal/SMAPI.Toolkit.dll']
    missing = [name for name in required if not (game/name).is_file()]
    error = ''
    if not v:
        error = '选择 Steam 游戏根目录，应包含 Stardew Valley.dll 和 Content 文件夹。'
    elif not api:
        error = '请先在电脑版游戏目录安装 SMAPI。'
    elif version(api)<version('4.5.0'):
        error = '手机管理器需要 SMAPI 4.5.0 或更高版本。'
    elif missing:
        error = '缺少本体文件：' + '、'.join(missing)
    return {'game':str(game), 'version':v, 'api':api, 'error':error}

def linked(path):
    return path.is_symlink() or path.is_junction()

def safe_relative(name):
    parts = name.replace('\\','/').rstrip('/').split('/')
    for part in parts:
        if (not part or part in ('.','..') or part.endswith((' ','.')) or
                re.search(r'[\x00-\x1f<>:"|?*]',part) or ntpath.isreserved(part)
                or len(part)>240):
            raise Problem('压缩包内有不安全的文件名，请改用干净的 Mod 文件夹。')
    return '/'.join(parts)

def check_entry(seen, name, size, link=False, encrypted=False):
    clean = safe_relative(name)
    if link or encrypted:
        raise Problem('不支持加密文件、快捷方式或符号链接。')
    if clean.casefold() in seen:
        raise Problem('压缩包有重名文件：'+clean)
    seen.add(clean.casefold())
    if len(seen)>MAX_FILES or size<0 or size>MAX_EXPANDED:
        raise Problem('单次导入上限为 4 万个文件、解压后 3 GiB。')
    return clean

def extract_zip(source, dest):
    total, seen = 0, set()
    with zipfile.ZipFile(source) as z:
        for item in z.infolist():
            total += item.file_size
            clean = check_entry(seen, item.orig_filename, total,
                                stat.S_ISLNK(item.external_attr >> 16), item.flag_bits & 1)
            if item.is_dir() or '__MACOSX' in clean.split('/'):
                continue
            out = dest/clean
            out.parent.mkdir(parents=True, exist_ok=True)
            with z.open(item) as src, out.open('xb') as dst:
                shutil.copyfileobj(src, dst, MIB)

def extract_other(source, dest):
    exe = desktop.seven_zip()
    if not exe:
        raise Problem('7Z 和 RAR 需要安装 7-Zip，也可以解压后直接添加文件夹。')
    header = source.open('rb')
    with header:
        sig = header.read(8)
    kind = ('7z' if sig.startswith(b'7z\xbc\xaf\x27\x1c') else
            'rar5' if sig.startswith(b'Rar!\x1a\x07\x01') else
            'rar' if sig.startswith(b'Rar!\x1a\x07\x00') else '')
    if not kind:
        raise Problem('请添加 ZIP、7Z、RAR 压缩包，或包含 manifest.json 的文件夹。')
    def run(*args):
        cmd = [str(exe), *args, '-t'+kind, '-sccUTF-8', '-p-', '--', str(source)]
        try:
            result = subprocess.run(cmd, capture_output=True, stdin=subprocess.DEVNULL,
                    creationflags=getattr(subprocess,'CREATE_NO_WINDOW',0), timeout=150)
        except subprocess.TimeoutExpired:
            raise Problem('解压超时，请手动解压后再添加文件夹。')
        if result.returncode:
            raise Problem('7-Zip 无法读取此压缩包，可能已加密或损坏。')
        return result.stdout.decode('utf-8', 'replace').replace('\r','')
    listing = run('l','-slt','-ba')
    total, seen = 0, set()
    for block in listing.strip().split('\n\n'):
        if not block: continue
        fields = dict(line.split(' = ',1) for line in block.splitlines() if ' = ' in line)
        if 'Path' not in fields or 'Size' not in fields:
            raise Problem('无法检查压缩包格式。')
        total += int(fields['Size'])
        link = any(fields.get(k) for k in ('Symbolic Link','Hard Link','Reparse Point','Alternate Stream') if fields.get(k)!='-')
        link |= bool(re.search(r'(^|\s)l[rwx-]{9}',fields.get('Attributes','')))
        check_entry(seen,fields['Path'],total,link,fields.get('Encrypted')=='+')
    run('x','-y','-o'+str(dest),'-snl-','-snh-','-sns-','-bb0')
    for item in dest.rglob('*'):
        if linked(item) or (item.is_file() and item.relative_to(dest).as_posix().casefold() not in seen):
            raise Problem('解压文件与清单不符。')

def version(v):
    nums = re.match(r'^\s*(\d+)(?:\.(\d+))?(?:\.(\d+))?(?:\.(\d+))?',str(v))
    if not nums: return (0,0,0,0)
    return tuple(int(i or 0) for i in nums.groups())

@dataclass
class Mod:
    path: Path
    key: str
    uid: str
    name: str
    ver: str
    author: str
    source: str
    entry: str
    requires: list
    minimum: str
    nexus: list
    size: int

    def public(self):
        return {k:v for k,v in vars(self).items() if k!='path'}

def iter_files(root, mod=False, include_config=False):
    if linked(root):
        raise Problem('跳过链接目录，请使用实际文件夹：'+root.name)
    for base, dirs, files in os.walk(root, onerror=lambda e: (_ for _ in ()).throw(e)):
        folder = Path(base)
        for name in dirs[:]:
            child = folder/name
            if linked(child): raise Problem('请移除文件夹内的链接：'+name)
            if name.startswith('.') or name in ('__MACOSX','__pycache__') or (mod and
                   (name.casefold() in ('saves','save-backups','errorlogs') or (child/'manifest.json').is_file())):
                dirs.remove(name)
        for name in files:
            f = folder/name
            if linked(f): raise Problem('请移除文件链接：'+name)
            if name.startswith('.') or name.lower() in ('desktop.ini','thumbs.db') or f.suffix.lower() in (
                '.exe','.lnk','.cmd','.bat','.ps1','.pdb','.log','.ipa','.url','.msi','.vbs','.key','.pfx','.pem'):
                continue
            if mod and not include_config and folder==root and name.lower()=='config.json': continue
            yield f

def parse_manifest(path, source):
    manifest = path/'manifest.json'
    if linked(manifest) or manifest.stat().st_size > MIB:
        raise Problem('清单异常')
    data = rapidjson.loads(manifest.read_text(encoding='utf-8-sig'),
        parse_mode=rapidjson.PM_COMMENTS | rapidjson.PM_TRAILING_COMMAS)
    d = {k.lower():v for k,v in data.items()}
    uid = str(d.get('uniqueid') or '').strip()
    if not uid or len(uid)>256: raise Problem('缺少有效的 UniqueID')
    needs = []
    for dep in [d.get('contentpackfor'), *(d.get('dependencies') or [])]:
        if not dep: continue
        req = {k.lower():v for k,v in dep.items()}
        if req.get('isrequired') is False: continue
        if not req.get('uniqueid'): raise Problem('前置依赖缺少 UniqueID')
        needs.append([str(req['uniqueid']),str(req.get('minimumversion') or '')])
    entry = str(d.get('entrydll') or '')
    if entry:
        clean = safe_relative(entry)
        if not (path/clean).is_file(): raise Problem('缺少入口 '+entry)
    elif not d.get('contentpackfor'):
        raise Problem('缺少 EntryDll 或 ContentPackFor')
    nex = [int(m[1]) for k in (d.get('updatekeys') or []) if (m:=re.match(r'(?i)^Nexus:(\d+)',str(k)))]
    key = hashlib.sha256(str(path.resolve()).casefold().encode()).hexdigest()[:20]
    size = sum(f.stat().st_size for f in iter_files(path,True))
    return Mod(path,key,uid,str(d.get('name') or uid),str(d.get('version') or '?'),
               str(d.get('author') or ''),source,entry,needs,str(d.get('minimumapiversion') or ''),nex,size)

def scan(root,source):
    mods, errors = [], []
    if not root.is_dir(): return mods,errors
    if linked(root): return [],[f'{root.name} 是链接，请选择真实目录。']
    for parent,dirs,files in os.walk(root):
        path=Path(parent)
        dirs[:]=[d for d in dirs if not d.startswith('.') and d!='__MACOSX' and not linked(path/d)]
        if 'manifest.json' not in {f.casefold() for f in files}: continue
        try:
            mod = parse_manifest(path,source)
            if mod.uid.casefold() not in (TOUCH,MANAGER): mods.append(mod)
        except (OSError,ValueError,TypeError,KeyError,AttributeError,Problem) as e:
            errors.append(f'{path.name} · {str(e)[:150]}')
    return mods,errors

def import_mod(library,source=None,folder_files=None):
    library.mkdir(parents=True,exist_ok=True)
    batch = uuid.uuid4().hex[:12]
    with tempfile.TemporaryDirectory(dir=library, prefix='.import-') as temp:
        root = Path(temp)/'files'
        root.mkdir()
        if folder_files is not None:
            seen,total = set(),0
            for file in folder_files:
                clean = check_entry(seen,file.filename,total)
                path = root/clean
                path.parent.mkdir(exist_ok=True,parents=True)
                file.save(path)
                total += path.stat().st_size
                if total>MAX_UPLOAD: raise Problem('文件夹超过 1 GiB 上限。')
        elif zipfile.is_zipfile(source):
            extract_zip(source,root)
        else:
            extract_other(source,root)
        mods,errors = scan(root,'导入')
        if not mods:
            raise Problem('未识别到 SMAPI Mod。请使用含 manifest.json 的完整 Mod。'+' '.join(errors[:2]))
        if errors: raise Problem('导入未完成。'+' '.join(errors[:3]))
        if any(m.path==root for m in mods):
            folder=re.sub(r'[^\w.-]+','_',next(m for m in mods if m.path==root).uid).strip('.')[:90] or 'Mod'
            safe_relative(folder)
            group=Path(temp)/'group'
            group.mkdir()
            root.rename(group/folder)
            root=group
        dest=library/batch
        root.rename(dest)
    return dest

def resolve(mods,keys,api):
    bykey={m.key:m for m in mods}
    groups,selected,errors = {},{},[]
    for m in mods: groups.setdefault(m.uid.casefold(),[]).append(m)
    for k in keys:
        if k not in bykey: raise Problem('Mod 列表已变化，请刷新后重试。')
        m=bykey[k]
        uid=m.uid.casefold()
        if uid in selected and selected[uid].key!=k: errors.append(m.name+' 有多个版本，请仅选一个。')
        selected[uid]=m
    queue=list(selected.values())
    for m in queue:
        if m.minimum and version(api)<version(m.minimum):
            errors.append(f'{m.name} 需要 SMAPI {m.minimum} 或更高版本。')
        for dep, minimum in m.requires:
            uid=dep.casefold()
            if uid in (TOUCH,MANAGER): continue
            if uid not in selected:
                options=groups.get(uid,[])
                if len(options)!=1:
                    errors.append(f'{m.name} 缺少前置 {dep}' if not options else f'请为 {dep} 手动选择一个版本。')
                    continue
                selected[uid]=options[0]
                queue.append(options[0])
            if minimum and version(selected[uid].ver)<version(minimum):
                errors.append(f'{m.name} 需要 {dep} {minimum} 或更高版本。')
    if 'flashshifter.frontierfarm' in selected and 'flashshifter.grandpasfarm' in selected:
        errors.append('Frontier Farm 和 Grandpa’s Farm 会替换同一张农场地图，请二选一。')
    names={'sdviostouchcontrols',MANAGER}
    for m in queue:
        name=m.path.name.casefold()
        if name in names: errors.append('Mod 目录重名：'+m.path.name)
        names.add(name)
    return queue,list(dict.fromkeys(errors))

def install_pc(game,library,items,ids):
    # One unique, atomic top-level SMAPI folder. Existing mods are never replaced.
    if not isinstance(ids,list) or not ids: raise Problem('选择无效。')
    batch=[m for m in items if m.key in ids and m.path.is_relative_to(library)]
    if len(batch)!=len(ids):raise Problem('选择无效。')
    target=game/'Mods'
    target.mkdir(exist_ok=True)
    if linked(target): raise Problem('请使用真实的 Mods 目录。')
    pc,_=scan(target,'电脑')
    known={m.uid.casefold() for m in pc}
    name='XLGIOS-'+uuid.uuid4().hex[:10]
    with tempfile.TemporaryDirectory(dir=target,prefix='.xlgios-') as tmp:
        stage=Path(tmp)/name
        for m in batch:
            if linked(m.path) or not m.path.resolve().is_relative_to(library.resolve()):
                raise Problem('选择无效。')
            if m.uid.casefold() in known:raise Problem('电脑版中已存在同一模组，不会覆盖。')
            known.add(m.uid.casefold())
            folder=stage/m.path.name
            folder.mkdir(parents=True)
            for f in iter_files(m.path,True,False):
                out=folder/f.relative_to(m.path)
                out.parent.mkdir(parents=True,exist_ok=True)
                shutil.copyfile(f,out)
            if parse_manifest(folder,'电脑').uid!=m.uid:raise Problem('Mod 列表已变化，请刷新后重试。')
        stage.rename(target/name)
    return len(batch)
