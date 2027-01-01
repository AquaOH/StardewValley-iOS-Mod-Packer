"""Cross-build the Linux ELF launchers and native macOS URL handlers."""
from pathlib import Path
import os, subprocess,sys

ROOT=Path(__file__).resolve().parents[1]
STAGE=ROOT/'artifacts'/'launchers'

def darwin(arch,target):
    import lief,ziglang
    platform='arm64-macos' if arch=='arm64' else 'x86_64-macos'
    base=STAGE/platform
    base.mkdir(parents=True,exist_ok=True)
    def tbd(name,path,syms):
        file=base/('lib'+name+'.tbd')
        file.write_text(f"""--- !tapi-tbd
tbd-version: 4
targets: [ {platform} ]
install-name: '{path}'
current-version: 1
exports:
  - targets: [ {platform} ]
    symbols: [ {', '.join(syms.split())} ]
...
""",encoding='ascii')
    tbd('AppKit','/System/Library/Frameworks/AppKit.framework/Versions/C/AppKit',
        '_OBJC_CLASS_$_NSApplication')
    tbd('Foundation','/System/Library/Frameworks/Foundation.framework/Versions/C/Foundation',
        '_OBJC_CLASS_$_NSObject _OBJC_METACLASS_$_NSObject _OBJC_CLASS_$_NSTask _OBJC_CLASS_$_NSBundle _OBJC_CLASS_$_NSArray _OBJC_CLASS_$_NSTimer')
    tbd('CoreFoundation','/System/Library/Frameworks/CoreFoundation.framework/Versions/A/CoreFoundation',
        '___CFConstantStringClassReference')
    tbd('objc','/usr/lib/libobjc.A.dylib',
        '_objc_msgSend _objc_autoreleasePoolPush _objc_autoreleasePoolPop __objc_empty_cache __objc_empty_vtable ___objc_personality_v0')
    ziglib=Path(ziglang.__file__).parent/'lib/libc/darwin'
    triple='aarch64' if arch=='arm64' else 'x86_64'
    subprocess.run([sys.executable,'-m','ziglang','cc','-target',triple+'-macos.11.0','-O2','-g0',
            '-Wl,-headerpad,0x400','-ffreestanding','-nostdlib','-L',str(base),'-L',str(ziglib),'-lAppKit','-lFoundation','-lCoreFoundation',
            '-lobjc','-lSystem',str(ROOT/'desktop/launcher.m'),'-o',str(target)],check=True)
    binary=lief.parse(target.read_bytes())
    assert binary.build_version.platform.name=='MACOS'
    assert binary.header.cpu_type.name==('ARM64' if arch=='arm64' else 'X86_64')
    assert lief.MachO.check_layout(binary)[0]

def compile_one(name):
    STAGE.mkdir(exist_ok=True,parents=True)
    dest=STAGE/name
    system,arch=name.split('-')
    if system=='linux':
        subprocess.run(['go','build','-trimpath','-ldflags=-s -w','-o',str(dest),str(ROOT/'desktop/launcher.go')],
                       env={**os.environ,'CGO_ENABLED':'0','GOOS':'linux','GOARCH':'amd64' if arch=='x64' else 'arm64'},check=True)
    else:darwin(arch,dest)
    print('Built',dest,dest.stat().st_size,flush=True)
    return dest
if __name__=='__main__':
    for n in sys.argv[1:]:compile_one(n)
