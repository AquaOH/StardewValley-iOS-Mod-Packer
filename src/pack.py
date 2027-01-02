"""Assemble SDViosport using files from the user's PC installation."""
import copy, hashlib, json, os, plistlib, shutil, tempfile, time, uuid, zipfile
from pathlib import Path
from product import NAME, VERSION
from mods import CORE, MIB, Problem, game_status, iter_files, linked, parse_manifest, safe_relative

HOST_SHA = '5fa6b31b38e51f8d83d58252127a5197f52d71cd204125ec941d75d602b4fe27'
APP = 'Payload/SDViOS.app/'
TOUCH_ROOT = APP+'Mods/SDViOSTouchControls/'
MANAGER_DIR=Path(__file__).resolve().parent/'manager'
NATIVE=Path(__file__).resolve().parent/'native'
BRIDGE='Frameworks/XLGIOSLinks.framework/'
LINK_NAME=b'@rpath/XLGIOSLinks.framework/XLGIOSLinks'

def native_bytes(name):
    # macOS signs all native code in an app. Ship iOS payloads as a data archive there.
    if NATIVE.is_dir():
        return (NATIVE/name).read_bytes()
    with zipfile.ZipFile(NATIVE.with_suffix('.zip')) as payload:
        return payload.read(name)

def with_protocol(raw):
    info=plistlib.loads(raw)
    urls=info.setdefault('CFBundleURLTypes',[])
    if not any('nxm' in item.get('CFBundleURLSchemes',[]) for item in urls):
        urls.append({'CFBundleURLName':'app.xlgios.nxm','CFBundleURLSchemes':['nxm'],'CFBundleTypeRole':'Viewer'})
    return plistlib.dumps(info,fmt=plistlib.FMT_BINARY,sort_keys=False)

def link_components(z,seen):
    for name in ('Info.plist','XLGIOSLinks'):
        item=zipfile.ZipInfo(APP+BRIDGE+name)
        item.create_system=3
        item.compress_type=zipfile.ZIP_DEFLATED
        item.external_attr=(0o100755 if name=='XLGIOSLinks' else 0o100644)<<16
        z.writestr(item,native_bytes(name))
        seen.add(item.filename.casefold())
MANAGER_ROOT='Mods/XLGIOS.Manager/'

def manager_files():
    manifest=MANAGER_DIR/'manifest.json'
    dll=MANAGER_DIR/'XLGIOS.Manager.dll'
    if not manifest.is_file() or not dll.is_file():
        raise Problem('缺少手机管理器，请使用完整发行包或执行 build_mobile.py。')
    info=json.loads(manifest.read_text(encoding='utf-8'))
    if info.get('UniqueID')!='XLGIOS.Manager' or info.get('EntryDll')!=dll.name:
        raise Problem('手机管理器清单无效。')
    return [(MANAGER_ROOT+f.name,f) for f in (manifest,dll)]
HOST_FILES = ['SDViOS','SDViOS.dll','0Harmony.dll','MonoGame.Framework.dll','Info.plist',
              'Mods/SDViOSTouchControls/manifest.json','Mods/SDViOSTouchControls/SDViOSTouchControlsMod.dll']

def sha(path):
    with path.open('rb') as stream: return hashlib.file_digest(stream,'sha256').hexdigest()

def check_host(host):
    if not host.is_file() or sha(host)!=HOST_SHA:
        raise Problem('SDViosport 运行时缺失或 SHA-256 不匹配，请还原随附的运行时。')
    with zipfile.ZipFile(host) as z:
        info=plistlib.loads(z.read(APP+'Info.plist'))
        if info.get('CFBundleIdentifier')!='com.deadakj.sdvios' or any(APP+n not in z.namelist() for n in HOST_FILES):
            raise Problem('运行时结构不正确。')
        return info['MinimumOSVersion']

def game_files(game):
    for name in CORE:
        if linked(game/name): raise Problem('游戏核心文件不可为链接。')
        yield name,game/name
    for folder in ('Content','smapi-internal'):
        for path in iter_files(game/folder):
            yield path.relative_to(game).as_posix(),path

def mod_files(mods,config):
    for m in mods:
        now=parse_manifest(m.path,m.source)
        if now!=m: raise Problem(m.name+' 刚刚发生变化，请刷新列表。')
        for file in iter_files(m.path,True,config):
            yield 'Mods/'+m.path.name+'/'+file.relative_to(m.path).as_posix(),file

def write_file(z,name,file):
    info=zipfile.ZipInfo(name,time.localtime(max(file.stat().st_mtime,315619200))[:6])
    info.create_system=3
    info.external_attr=0o100644<<16
    info.file_size=file.stat().st_size
    info.compress_type=zipfile.ZIP_STORED if file.suffix.lower()=='.xwb' else zipfile.ZIP_DEFLATED
    with file.open('rb') as src,z.open(info,'w') as dst: shutil.copyfileobj(src,dst,MIB)

def build(game,host,out,mods,config,progress,mods_only=False,manager=True,phone_links=False):
    phone_links=bool(phone_links and manager and not mods_only)
    status=game_status(game)
    if status['error']: raise Problem(status['error'])
    ios=check_host(host) if not mods_only else None
    progress(2,'检查游戏和 Mod 文件')
    files=[] if mods_only else list(game_files(game))
    components=manager_files() if manager else []
    files.extend(components)
    files.extend(mod_files(mods,config))
    if not files:raise Problem('请先选择要导出的 Mod。')
    total=sum(f.stat().st_size for _,f in files)
    out.mkdir(exist_ok=True,parents=True)
    if shutil.disk_usage(out).free<total+120*MIB: raise Problem('输出磁盘空间不足。')
    name=NAME+time.strftime('-%Y%m%d-%H%M%S-')+uuid.uuid4().hex[:5]
    filename=name+('-Mods.zip' if mods_only else '-unsigned.ipa')
    with tempfile.TemporaryDirectory(prefix='.work-',dir=out) as tmp:
        dest=Path(tmp)/filename
        if not mods_only:
            from local_setup import port_smapi
            progress(4,'适配 iOS 资源目录与 SMAPI 日志')
            smapi=port_smapi(game,host,Path(tmp),mods)
            files.append(('XlgBridge.dll',smapi.with_name('XlgBridge.dll')))
            ports={'StardewModdingAPI.dll':smapi}
            lan_game=smapi.with_name('Stardew Valley.dll')
            if lan_game.is_file():ports[lan_game.name]=lan_game
            files=[(name,ports.get(name,path)) for name,path in files]
        seen=set()
        with zipfile.ZipFile(dest,'x',compression=zipfile.ZIP_DEFLATED,compresslevel=2) as z:
            if not mods_only:
                progress(5,'写入 iOS 运行时与屏幕触控')
                with zipfile.ZipFile(host) as base:
                    for entry in base.infolist():
                        data=base.read(entry)
                        if entry.filename==TOUCH_ROOT+'SDViOSTouchControlsMod.dll' and lan_game.is_file():
                            data=smapi.with_name('SDViOSTouchControlsMod.dll').read_bytes()
                        if phone_links and entry.filename==APP+'Info.plist':data=with_protocol(data)
                        if phone_links and entry.filename==APP+'SDViOS':
                            data=native_bytes('SDViOS')
                            if LINK_NAME not in data:raise Problem('iOS 链接接收组件未编译。')
                        seen.add(entry.filename.casefold())
                        z.writestr(copy.copy(entry),data)
                    if phone_links:link_components(z,seen)
                    # Use the host's iOS-specific Harmony binary also in SMAPI's internal directory.
                    harmony=base.read(APP+'0Harmony.dll')
            done=0
            for i,(rel,src) in enumerate(files):
                arc=('' if mods_only else APP)+safe_relative(rel)
                if arc.casefold() in seen: raise Problem('目标文件重名：'+rel)
                seen.add(arc.casefold())
                if i%40==0 or src.stat().st_size>5*MIB:
                    progress(12+int(61*done/max(1,total)),f'写入 {rel.split("/")[0]} · {i+1} / {len(files)}')
                if rel=='smapi-internal/0Harmony.dll':
                    z.writestr(arc,harmony)
                else: write_file(z,arc,src)
                done+=src.stat().st_size
        progress(76,'逐项校验压缩包')
        with zipfile.ZipFile(dest) as z:
            bad=z.testzip()
            names=z.namelist()
            if bad or len(names)!=len(seen) or {n.casefold() for n in names}!=seen:
                raise Problem('压缩包校验失败。')
            if not mods_only:
                if not (z.getinfo(APP+'SDViOS').external_attr>>16)&0o111: raise Problem('iOS 入口权限异常。')
                schemes=plistlib.loads(z.read(APP+'Info.plist')).get('CFBundleURLTypes',[])
                if phone_links and (not any('nxm' in item['CFBundleURLSchemes'] for item in schemes)
                    or LINK_NAME not in z.read(APP+'SDViOS')
                    or not (z.getinfo(APP+BRIDGE+'XLGIOSLinks').external_attr>>16)&0o111):
                    raise Problem('NXM 注册检查失败。')
                if not phone_links:
                    with zipfile.ZipFile(host) as upstream:
                        if any(z.read(APP+n)!=upstream.read(APP+n) for n in ('SDViOS','Info.plist')) or any(n.startswith(APP+BRIDGE) for n in names):
                            raise Problem('兼容模式的启动文件校验失败。')
                if any(APP+n not in names for n in HOST_FILES+CORE): raise Problem('缺少核心文件。')
                if z.read(APP+'StardewModdingAPI.dll')!=smapi.read_bytes():
                    raise Problem('SMAPI 校验失败。')
            for rel,f in components:
                if z.read(('' if mods_only else APP)+rel)!=f.read_bytes():
                    raise Problem('手机管理器校验失败。')
            for m in mods:
                prefix=('' if mods_only else APP)+'Mods/'+m.path.name+'/'
                if (prefix+'manifest.json').casefold() not in seen: raise Problem('缺少 Mod 清单。')
                if m.entry and (prefix+safe_relative(m.entry)).casefold() not in seen:
                    raise Problem(m.name+' 缺少入口文件。')
        progress(93,'计算 SHA-256')
        info={'file':filename,'bytes':dest.stat().st_size,'sha256':sha(dest),'entries':len(seen),
              'game':status['version'],'smapi':status['api'],'iosMinimum':ios,'hostSHA256':HOST_SHA,
              'mods':[{'name':m.name,'id':m.uid,'version':m.ver} for m in mods],
              'includesConfig':config,'kind':'mods' if mods_only else 'unsigned',
              'manager':'XLGIOS.Manager' if manager else None,
              'managerSHA256':sha(MANAGER_DIR/'XLGIOS.Manager.dll') if manager else None,
              'nxmProtocol':phone_links,'compatibilityMode':not phone_links and not mods_only,'builderVersion':VERSION,
              'smapiPortSHA256':None if mods_only else sha(smapi),
              'verified':'ZIP CRC and file structure only. No device test.'}
        report=dest.with_suffix('.json')
        report.write_text(json.dumps(info,ensure_ascii=False,indent=2),encoding='utf-8')
        os.rename(dest,out/filename)
        os.rename(report,out/report.name)
    return info
