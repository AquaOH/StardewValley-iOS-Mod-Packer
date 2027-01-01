"""Fetch only the upstream iOS host. Never commit or replace an existing local IPA."""
import os
from pathlib import Path
import tempfile
import requests
from pack import check_host, HOST_SHA
from mods import Problem

url='https://github.com/DeadAKJ/SDViosport/releases/download/latest/StardewValley-iOS.ipa'
def ensure(target):
    target.parent.mkdir(exist_ok=True)
    if not target.exists():
        with tempfile.TemporaryDirectory(dir=target.parent) as tmp:
            temp=Path(tmp)/'host.ipa'
            with requests.get(url,stream=True,timeout=(10,90)) as r,temp.open('xb') as out:
                r.raise_for_status()
                for chunk in r.iter_content(1024*1024):
                    if out.tell()+len(chunk)>64*1024*1024:
                        raise Problem('Upstream host is unexpectedly large.')
                    out.write(chunk)
            check_host(temp)
            os.rename(temp,target)
    return check_host(target)
def main():
    target=Path(__file__).resolve().parents[1]/'runtime/StardewValley-iOS.ipa'
    print('SDViosport verified. Minimum iOS',ensure(target),HOST_SHA)
if __name__=='__main__':
    try:main()
    except Problem as error:
        raise SystemExit(f'{error}\nExpected SHA-256: {HOST_SHA}')
