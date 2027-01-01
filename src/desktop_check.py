"""Source-only repository gate. Run before building or publishing."""
import subprocess
from pathlib import Path

def check_repo():
    root=Path(__file__).resolve().parents[1]
    paths=subprocess.check_output(['git','ls-files','-z'],cwd=root).decode('utf-8').rstrip('\0').split('\0')
    allowed={'.py','.ps1','.js','.css','.html','.go','.m','.cs','.csproj','.md','.yml','.svg'}
    fixed={'.gitignore','.gitattributes','LICENSE','desktop/dependencies.json','src/requirements.txt','src/leaf.ico','mobile/manifest.json'}
    blocked={'output','artifacts','mod_library','mods','content','runtime','saves','smapi-internal','bin','obj','dist'}
    for name in paths:
        p=root/name
        if (blocked.intersection(name.casefold().split('/')) or p.is_symlink() or p.stat().st_size>512000
            or (name not in fixed and p.suffix not in allowed)):
            raise ValueError('Not on the public source list: '+name)
        if name!='src/leaf.ico':
            text=p.read_text('utf-8')
            if '\x00' in text:raise ValueError('Binary in source: '+name)
    print('Source-only inventory verified:',len(paths),'files')

if __name__=='__main__':check_repo()
