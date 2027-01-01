"""Build the managed SMAPI plug-in against the exact iOS runtime and local PC references."""
import argparse, shutil, subprocess, zipfile
from pathlib import Path
from mods import detect_game, game_status
from pack import check_host, APP

base=Path(__file__).resolve().parents[1]

def compile_manager(game,host,workspace,output,dotnet='dotnet'):
    check_host(host)
    info=game_status(game)
    if info['error']: raise ValueError(info['error'])
    refs=workspace/'artifacts/ref'
    refs.mkdir(exist_ok=True,parents=True)
    with zipfile.ZipFile(host) as z:
        for name in ['Microsoft.iOS.dll','MonoGame.Framework.dll','0Harmony.dll']:
            (refs/name).write_bytes(z.read(APP+name))
    for name in ('StardewModdingAPI.dll','Stardew Valley.dll','xTile.dll','smapi-internal/SMAPI.Toolkit.CoreInterfaces.dll'):
        shutil.copyfile(game/name,refs/Path(name).name)
    result=subprocess.run([dotnet,'build',str(workspace/'mobile/Manager.csproj'),'-c','Release','--nologo',
                    '-p:NuGetAudit=false','-p:RestoreIgnoreFailedSources=true'],cwd=workspace,
                    capture_output=True,timeout=180,creationflags=getattr(subprocess,'CREATE_NO_WINDOW',0))
    if result.returncode:
        raise RuntimeError('Local manager compilation failed. Check the .NET 8 SDK and SMAPI.')
    output.mkdir(exist_ok=True,parents=True)
    shutil.copyfile(workspace/'mobile/bin/Release/net8.0/XLGIOS.Manager.dll',output/'XLGIOS.Manager.dll')
    shutil.copyfile(workspace/'mobile/manifest.json',output/'manifest.json')

def build(game):
    import ios_links
    ios_links.build()
    compile_manager(game,base/'runtime/StardewValley-iOS.ipa',base,base/'src/manager')
    print('Built',base/'src/manager')

if __name__=='__main__':
    parser=argparse.ArgumentParser()
    parser.add_argument('--game',type=Path,default=detect_game())
    build(parser.parse_args().game)
