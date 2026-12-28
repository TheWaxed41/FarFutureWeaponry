"""TC-13 Anti-Tachyon Stasis Cell: the TC-12 Tachyon Stasis Cell (models/TachyonCell/build.py) in steel and magenta, with its own
stencils and its dial running the other way. Run with tools/model.py AntiTachyonCell."""
import os, runpy

os.environ['FFW_ANTI'] = '1'
runpy.run_path(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'TachyonCell', 'build.py'), run_name='__main__')
