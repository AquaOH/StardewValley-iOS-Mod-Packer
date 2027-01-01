import os
from contextlib import nullcontext
from pathlib import Path
from tempfile import TemporaryDirectory
from unittest import TestCase
from unittest.mock import patch
import desktop,mods,server

class DesktopTests(TestCase):
    def test_english_paths_and_write_root(self):
        with TemporaryDirectory() as tmp:
            data=Path(tmp)/'Data'
            with patch('mods.detect_game',return_value=Path(tmp)/'Fake Game'):
                app=server.create(data,17882,server.HOME)
            self.assertEqual({p.name for p in data.iterdir()},{'mod_library','output'})
            self.assertEqual(app.state['mods'],[])

    def test_steam_layouts(self):
        with TemporaryDirectory() as tmp:
            steam=Path(tmp)/'Steam'
            library=Path(tmp)/'Secondary Library'
            (steam/'steamapps').mkdir(parents=True)
            (steam/'steamapps/libraryfolders.vdf').write_text('"path" "'+library.as_posix()+'"',encoding='utf8')
            game=library/'steamapps/common/Stardew Valley'
            nested=game/'Contents/MacOS'
            nested.mkdir(parents=True)
            (nested/'Stardew Valley.dll').touch()
            registry=patch('winreg.OpenKey',side_effect=FileNotFoundError) if os.name=='nt' else nullcontext()
            with patch('desktop.steam_roots',return_value=[steam]),registry:
                self.assertEqual(mods.detect_game(),nested.resolve())
            (game/'Stardew Valley.dll').touch()
            self.assertEqual(desktop.game_folder(game),game.resolve())

    def test_resource_and_data_separation(self):
        with TemporaryDirectory() as tmp,patch.dict(os.environ,{'XLGIOS_PACKAGED':'1','XDG_DATA_HOME':tmp}):
            base=Path(tmp)
            with patch('desktop.sys.platform','linux'):
                self.assertEqual(desktop.data_root(base),base/'XLGIOS')
            with patch('desktop.sys.platform','darwin'),patch('desktop.Path.home',return_value=base):
                self.assertEqual(desktop.data_root(base),base/'Library/Application Support/XLGIOS')
            with patch('desktop.sys.platform','win32'):
                self.assertEqual(desktop.data_root(base),base)
