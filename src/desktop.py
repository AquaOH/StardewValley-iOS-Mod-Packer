"""Platform paths, file manager and desktop protocol association."""
import os
from pathlib import Path
import re
import shutil
import subprocess
import sys


def data_root(base):
    if not os.environ.get('XLGIOS_PACKAGED'):
        return base
    if sys.platform == 'darwin':
        return Path.home()/'Library/Application Support/XLGIOS'
    if sys.platform.startswith('linux'):
        return Path(os.environ.get('XDG_DATA_HOME') or Path.home()/'.local/share')/'XLGIOS'
    return base


def game_folder(folder):
    path=Path(folder).expanduser()
    for sub in ('','Contents/MacOS','Stardew Valley.app/Contents/MacOS','StardewValley.app/Contents/MacOS'):
        if (path/sub/'Stardew Valley.dll').is_file():
            return (path/sub).resolve()
    return path


def steam_roots():
    home=Path.home()
    if sys.platform=='darwin':
        return [home/'Library/Application Support/Steam']
    if sys.platform.startswith('linux'):
        return [home/'.local/share/Steam',home/'.steam/steam',home/'.steam/root',
                home/'.var/app/com.valvesoftware.Steam/.local/share/Steam']
    return [Path(os.environ.get('ProgramFiles(x86)',r'C:\Program Files (x86)'))/'Steam']


def file_manager(path):
    if os.name=='nt':
        os.startfile(str(path))
    else:
        cmd='/usr/bin/open' if sys.platform=='darwin' else 'xdg-open'
        subprocess.Popen([cmd,str(path)],stdin=subprocess.DEVNULL,stdout=subprocess.DEVNULL,
                         stderr=subprocess.DEVNULL,start_new_session=True)


def seven_zip():
    paths=[]
    if os.name=='nt':
        paths.append(Path(os.environ.get('ProgramFiles',r'C:\Program Files'))/'7-Zip/7z.exe')
    if sys.platform=='darwin':
        paths.extend([Path('/opt/homebrew/bin/7zz'),Path('/usr/local/bin/7zz')])
    paths.extend(Path(p) for name in ('7zz','7z') if (p:=shutil.which(name)))
    return next((p for p in paths if p.is_file() and p.is_absolute()),None)


def linux_registration(port,action):
    launcher=os.environ.get('XLGIOS_LAUNCHER','')
    tool=shutil.which('xdg-mime')
    if not tool or not launcher or not Path(launcher).is_file():
        return 'unavailable'
    apps=Path(os.environ.get('XDG_DATA_HOME') or Path.home()/'.local/share')/'applications'
    handler=apps/'app.xlgios.desktop'
    mime='x-scheme-handler/nxm'
    def run(*args):
        return subprocess.run([tool,*args],capture_output=True,text=True,timeout=8)
    current=run('query','default',mime).stdout.strip()
    if current and current!=handler.name:
        return 'other'
    if '\n' in launcher or '\r' in launcher:
        return 'unavailable'
    escaped=re.sub(r'(["$\x60\\])',r'\\\1',launcher).replace('\\','\\\\').replace('%','%%')
    entry=('[Desktop Entry]\nType=Application\nName=XLGIOS\nNoDisplay=true\nTerminal=false\n'
           f'Exec="{escaped}" --port {int(port)} --nxm %u\nMimeType={mime};\n')
    if action=='enable':
        apps.mkdir(parents=True,exist_ok=True)
        handler.write_text(entry,encoding='utf-8')
        if tools:=shutil.which('update-desktop-database'):
            subprocess.run([tools,str(apps)],timeout=10,capture_output=True)
        if run('default',handler.name,mime).returncode: return 'unavailable'
        current=run('query','default',mime).stdout.strip()
    elif action=='disable' and handler.is_file() and handler.read_text('utf-8')==entry:
        handler.unlink()
        if tools:=shutil.which('update-desktop-database'):
            subprocess.run([tools,str(apps)],timeout=10,capture_output=True)
        return 'off'
    return 'enabled' if current==handler.name and handler.is_file() and handler.read_text('utf-8')==entry else 'off'


def mac_registration():
    # Launch Services owns associations for .app bundles. Never change another app's default.
    if not os.environ.get('XLGIOS_PACKAGED'):return 'unavailable'
    import ctypes as c
    core=c.CDLL('/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation')
    ls=c.CDLL('/System/Library/Frameworks/CoreServices.framework/CoreServices')
    core.CFStringCreateWithCString.restype=c.c_void_p
    core.CFStringCreateWithCString.argtypes=[c.c_void_p,c.c_char_p,c.c_uint32]
    core.CFRelease.argtypes=[c.c_void_p]
    ls.LSCopyDefaultHandlerForURLScheme.argtypes=[c.c_void_p]
    ls.LSCopyDefaultHandlerForURLScheme.restype=c.c_void_p
    core.CFStringGetCString.argtypes=[c.c_void_p,c.c_void_p,c.c_long,c.c_uint32]
    core.CFStringGetCString.restype=c.c_bool
    utf8=0x08000100
    scheme=core.CFStringCreateWithCString(None,b'nxm',utf8)
    if not scheme:return 'unavailable'
    try:
        owner=ls.LSCopyDefaultHandlerForURLScheme(scheme)
        if not owner:return 'unavailable'
        try:
            value=c.create_string_buffer(512)
            if not core.CFStringGetCString(owner,value,len(value),utf8):return 'unavailable'
            return 'enabled' if value.value.lower()==b'app.xlgios.desktop' else 'other'
        finally:core.CFRelease(owner)
    finally:core.CFRelease(scheme)
