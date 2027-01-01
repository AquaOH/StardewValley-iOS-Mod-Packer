"""Prepare game-dependent assets on the user's machine, never on a release runner."""
from pathlib import Path
import os,shutil,subprocess,tempfile,zipfile
import build_mobile,ios_links,pack,prepare_runtime,product
from mods import Problem

SOURCE_FILES=('Library.cs','ImportView.cs','ModEntry.cs','Nexus.cs','Receive.cs','Manager.csproj')
BRIDGE=('XLGIOSLinks','Info.plist')

def configure(home):
    if product.DISTRIBUTED:
        local=home/'runtime'/product.VERSION
        pack.MANAGER_DIR=local/'manager'
        pack.NATIVE=local/'native'

def validate_sources():
    root=product.PAYLOAD
    if not all((root/n).is_file() for n in (*SOURCE_FILES,'component.json','version.txt','links.zip')):
        raise Problem('发行包缺少项目源码，请完整解压后再试。')
    with zipfile.ZipFile(root/'links.zip') as z:
        if set(z.namelist())!=set(BRIDGE) or z.testzip():raise Problem('链接组件不完整。')

def installed():
    return all((pack.NATIVE/n).is_file() for n in BRIDGE+('SDViOS',)) and all(
        (pack.MANAGER_DIR/n).is_file() for n in ('XLGIOS.Manager.dll','manifest.json'))

def dotnet_path():
    return shutil.which('dotnet') or next((str(p) for p in (
        Path('/usr/local/share/dotnet/dotnet'),Path('/opt/homebrew/bin/dotnet'),
        Path.home()/'.dotnet/dotnet') if p.is_file()),None)

def prepare(game,host,manager):
    if not product.DISTRIBUTED:raise Problem('源码模式请执行 prepare_runtime.py 和 build_mobile.py。')
    validate_sources()
    try:
        prepare_runtime.ensure(host)
    except Problem:raise
    except Exception as e:raise Problem('无法获取 iOS 运行时，请检查网络或手动放置已校验的运行时。') from e
    if not manager or installed():return
    dotnet=dotnet_path()
    if not dotnet:raise Problem('手机管理器需要 .NET 8 SDK。可先关闭手机管理器，仅使用基础打包。')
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
        native=base/'native'
        native.mkdir()
        with zipfile.ZipFile(product.PAYLOAD/'links.zip') as z:
            for name in BRIDGE:(native/name).write_bytes(z.read(name))
        ios_links.link(host,native)
        for folder,target in [('native',pack.NATIVE),('manager',pack.MANAGER_DIR)]:
            target.mkdir(parents=True,exist_ok=True)
            for file in (base/folder).iterdir():os.replace(file,target/file.name)
