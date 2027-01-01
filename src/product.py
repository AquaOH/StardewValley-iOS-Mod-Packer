"""One public release name; tags are data, never shell input."""
import os,re
from pathlib import Path

NAME='StardewValley-iOS-Mod-Packer'
SOURCE=Path(__file__).resolve().parent
PAYLOAD=SOURCE/'components'
DISTRIBUTED=(PAYLOAD/'version.txt').is_file()

def version(raw):
    if not re.fullmatch(r'v?(?:0|[1-9]\d*)\.(?:0|[1-9]\d*)\.(?:0|[1-9]\d*)',raw):
        raise ValueError('Expected vMAJOR.MINOR.PATCH')
    return raw.removeprefix('v')

VERSION=version((PAYLOAD/'version.txt').read_text('ascii').strip() if DISTRIBUTED else os.environ.get('RELEASE_TAG','v1.3.4'))
PREFIX=f'{NAME}-v{VERSION}'
TARGETS=('windows-x64','macos-arm64','macos-x64','linux-x64','linux-arm64')
def filename(platform):
    if platform not in TARGETS:raise ValueError('Unknown platform')
    return f'{PREFIX}-{platform}'+('.tar.gz' if platform.startswith('linux') else '.zip')
