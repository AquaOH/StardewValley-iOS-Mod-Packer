"""Prepare game-dependent assets on the user's machine, never on a release runner."""
from pathlib import Path
import os,shutil,subprocess,tempfile,zipfile
import build_mobile,ios_links,pack,prepare_runtime,product
from mods import Problem

SOURCE_FILES=('HookStatus.cs','LanCodec.cs','LanCompression.cs','LanFields.cs','Library.cs','ModConfig.cs','ConfigView.cs','ImportView.cs','ModEntry.cs','MobileControls.cs','PadInput.cs','MobileToolbar.cs',
              'TouchMap.cs','Shortcuts.cs','ShortcutView.cs','SkipScene.cs','Nexus.cs','Receive.cs','Manager.csproj')
PORT_FILES=('Port.cs','LanPort.cs','Port.csproj','Weave.cs','Dispatch.cs','XlgBridge.csproj')
BRIDGE=('XLGIOSLinks','Info.plist')

def configure(home):
    if product.DISTRIBUTED:
        local=home/'runtime'/product.VERSION
        pack.MANAGER_DIR=local/'manager'
        pack.NATIVE=local/'native'

def validate_sources():
    root=product.PAYLOAD
    if not all((root/n).is_file() for n in (*SOURCE_FILES,*PORT_FILES,'component.json','version.txt','links.zip')):
        raise Problem('发行包缺少项目源码，请完整解压后再试。')
    with zipfile.ZipFile(root/'links.zip') as z:
        if set(z.namelist())!=set(BRIDGE) or z.testzip():raise Problem('链接组件不完整。')

def installed():
    return manager_installed() and all((pack.NATIVE/n).is_file() for n in BRIDGE+('SDViOS',))

def dotnet_path():
    return shutil.which('dotnet') or next((str(p) for p in (
        Path('/usr/local/share/dotnet/dotnet'),Path('/opt/homebrew/bin/dotnet'),
        Path.home()/'.dotnet/dotnet') if p.is_file()),None)

def prepare(game,host,manager,phone_links=False):
    if not product.DISTRIBUTED:raise Problem('源码模式请执行 prepare_runtime.py 和 build_mobile.py。')
    validate_sources()
    try:
        prepare_runtime.ensure(host)
    except Problem:raise
    except Exception as e:raise Problem('无法获取 iOS 运行时，请检查网络或手动放置已校验的运行时。') from e
    if not manager or (installed() if phone_links else manager_installed()):return
    dotnet=dotnet_path()
    if not dotnet:raise Problem('请先安装 .NET 8 SDK，用于在本机适配 SMAPI 和编译手机管理器。')
    with tempfile.TemporaryDirectory(dir=host.parent,prefix='.setup-') as tmp:
        base=Path(tmp)
        mobile=base/'mobile'
        mobile.mkdir()
        for name in SOURCE_FILES:
            shutil.copyfile(product.PAYLOAD/name,mobile/name)
        shutil.copyfile(product.PAYLOAD/'component.json',mobile/'manifest.json')
        try:
            build_mobile.compile_manager(game,host,base,base/'manager',dotnet)
        except (RuntimeError,subprocess.SubprocessError,OSError,ValueError) as error:
            raise Problem('本地编译手机管理器失败，请检查 .NET 8 SDK 和 SMAPI。') from error
        targets=[('manager',pack.MANAGER_DIR)]
        if phone_links:
            native=base/'native'
            native.mkdir()
            with zipfile.ZipFile(product.PAYLOAD/'links.zip') as z:
                for name in BRIDGE:(native/name).write_bytes(z.read(name))
            ios_links.link(host,native)
            targets.append(('native',pack.NATIVE))
        for folder,target in targets:
            target.mkdir(parents=True,exist_ok=True)
            for file in (base/folder).iterdir():os.replace(file,target/file.name)

def manager_installed():
    return all((pack.MANAGER_DIR/n).is_file() for n in ('XLGIOS.Manager.dll','manifest.json'))

def port_smapi(game,host,workspace,mods=(),scan=False):
    dotnet=dotnet_path()
    if not dotnet:raise Problem('请先安装 .NET 8 SDK，用于在本机适配 SMAPI 和编译手机管理器。')
    source=product.PAYLOAD if product.DISTRIBUTED else product.SOURCE.parent/'port'
    work=(workspace/'port').resolve()
    work.mkdir()
    dest=work/'StardewModdingAPI.dll'
    cecil=game/'smapi-internal/Mono.Cecil.dll'
    if pack.linked(cecil) or not cecil.is_file():raise Problem('缺少本体文件：smapi-internal/Mono.Cecil.dll')
    import json
    inputs=[]
    for m in mods:
        files=[str(f.resolve()) for f in pack.iter_files(m.path,mod=True)
               if f.suffix.lower()=='.dll' and f.name.lower()!='0harmony.dll'] if m.entry else []
        inputs.append(dict(key=m.key,files=files))
    (work/'inputs.json').write_text(json.dumps(inputs),encoding='utf8')
    bridge=work/'bridge'
    for name in PORT_FILES:
        if name in ('Dispatch.cs','XlgBridge.csproj'):continue
        shutil.copyfile(source/name,work/name)
    shutil.copyfile(cecil,work/cecil.name)
    if not scan:
        bridge.mkdir()
        for name in ('Dispatch.cs','XlgBridge.csproj'):shutil.copyfile(source/name,bridge/name)
        with zipfile.ZipFile(host) as archive:
            (work/"TouchInput.dll").write_bytes(archive.read(pack.TOUCH_ROOT+"SDViOSTouchControlsMod.dll"))
            for name in ('SDViOS.dll','MonoGame.Framework.dll','0Harmony.dll'):
                (work/name).write_bytes(archive.read(pack.APP+name))
    options=dict(cwd=work,capture_output=True,timeout=180,check=True,
                 creationflags=getattr(subprocess,'CREATE_NO_WINDOW',0))
    try:
        subprocess.run([dotnet,'build','Port.csproj','-c','Release','--nologo',
                        '-p:NuGetAudit=false','-p:RestoreIgnoreFailedSources=true'],**options)
        if scan:
            subprocess.run([dotnet,'bin/Release/net8.0/Port.dll','--scan',str((game/'Stardew Valley.dll').resolve()),str(work)],**options)
            return json.loads((work/'report.json').read_text('utf8'))
        subprocess.run([dotnet,'build','bridge/XlgBridge.csproj','-c','Release','--nologo','-p:NuGetAudit=false'],**options)
        shutil.copyfile(bridge/'bin/Release/net8.0/XlgBridge.dll',work/'XlgBridge.dll')
        subprocess.run([dotnet,'bin/Release/net8.0/Port.dll',str((game/'StardewModdingAPI.dll').resolve()),
                        'SDViOS.dll',str(dest)],**options)
    except (subprocess.SubprocessError,OSError) as e:
        raise Problem('无法适配 SMAPI，请检查 .NET 8 SDK、游戏版本和 SMAPI 安装。') from e
    return dest
