"""Build the URL-only iOS framework and link it to our pinned, unsigned SDViosport runtime."""
from pathlib import Path
import plistlib,subprocess,sys,zipfile
import lief
from pack import APP,check_host

base=Path(__file__).resolve().parents[1]
lib='XLGIOSLinks'
install_name='@rpath/XLGIOSLinks.framework/XLGIOSLinks'

def stub(folder,name,install,symbols):
    # Minimal public ABI declarations for the iOS libraries on the device.
    text=f"""--- !tapi-tbd
tbd-version: 4
targets: [ arm64-ios ]
install-name: '{install}'
current-version: 1
exports:
  - targets: [ arm64-ios ]
    symbols: [ {', '.join(symbols)} ]
...
"""
    (folder/f'lib{name}.tbd').write_text(text,encoding='ascii')
def framework(native):
    work=base/'artifacts/ios-abi'
    native.mkdir(parents=True,exist_ok=True)
    work.mkdir(parents=True,exist_ok=True)
    stub(work,'System','/usr/lib/libSystem.B.dylib',['dyld_stub_binder','_memcpy','___stack_chk_fail','___stack_chk_guard'])
    stub(work,'objc','/usr/lib/libobjc.A.dylib',['_objc_getClass','_sel_registerName','_class_addMethod','_objc_msgSend'])
    stub(work,'Foundation','/System/Library/Frameworks/Foundation.framework/Foundation',
        ['_OBJC_CLASS_$_NSThread','_OBJC_CLASS_$_NSString'])
    target=native/lib
    subprocess.run([sys.executable,'-m','ziglang','cc','-target','aarch64-ios.14.0','-dynamiclib',
        '-Wl,-install_name,'+install_name,'-Wl,-headerpad,0x400','-nostdlib','-ffreestanding','-fno-stack-protector','-O2','-g0',
        '-L',str(work),'-lSystem','-lobjc','-lFoundation','-o',str(target),
        str(base/'mobile/native/XLGIOSLinks.m')],check=True)
    info=dict(CFBundleName=lib,CFBundleIdentifier='app.xlgios.links',CFBundleVersion='1',
              CFBundleShortVersionString='1.2.0',CFBundleSupportedPlatforms=['iPhoneOS'],
              CFBundlePackageType='FMWK',CFBundleExecutable=lib,MinimumOSVersion='14.0')
    (native/'Info.plist').write_bytes(plistlib.dumps(info))
    bridge=lief.parse(target.read_bytes())
    if not bridge or bridge.build_version.platform.name!='IOS' or bridge.header.cpu_type.name!='ARM64':
        raise ValueError('Not an arm64 iOS framework.')
    if not bridge.has_code_signature and bridge.get_section('__text').offset-bridge.header.sizeof_cmds-32<16:
        raise ValueError('No room for a signing command')
    if not any(d.name==install_name for d in bridge.libraries):
        raise ValueError('Unexpected framework install name')
    if not lief.MachO.check_layout(bridge)[0] or len(bridge.ctor_functions)!=1:
        raise ValueError('Invalid URL framework')
def link(host,native):
    check_host(host)
    with zipfile.ZipFile(host) as z:
        data=z.read(APP+'SDViOS')
    runner=lief.parse(data)
    if runner.has_code_signature or b'AppDelegate\0' not in data or runner.header.cpu_type.name!='ARM64':
        raise ValueError('Unexpected iOS host')
    runner.add_library(install_name)
    config=lief.MachO.Builder.config_t()
    config.linkedit=False
    (native/'SDViOS').write_bytes(bytes(runner.write_to_bytes(config)))
    linked=lief.parse((native/'SDViOS').read_bytes())
    original=lief.parse(data)
    if (not any(n.name==install_name for n in linked.libraries)
        or not lief.MachO.check_layout(linked)[0]
        or [bytes(s.content) for s in linked.sections]!=[bytes(s.content) for s in original.sections]):
        raise ValueError('Host link verification failed')
    print('Checked SDViosport with',install_name)
def build():
    native=base/'src/native'
    framework(native)
    link(base/'runtime/StardewValley-iOS.ipa',native)
if __name__=='__main__':build()
