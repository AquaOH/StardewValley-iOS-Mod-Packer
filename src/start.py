"""Isolated POSIX distribution entry point, executed with python -I -B."""
import sys, os
from pathlib import Path

root=Path(__file__).resolve().parent
sys.path.insert(0,str(root))
os.environ['XLGIOS_PACKAGED']='1'
import server

if __name__=='__main__':
    server.main()
