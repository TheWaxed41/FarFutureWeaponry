"""The Red Amplification Crystal: the green one's model (models/SuperlaserCrystal/build.py) in its own colour, for a
wider, more violent beam. Run with tools/model.py SuperlaserCrystalRed."""
import importlib.util, os

_p = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'SuperlaserCrystal', 'build.py')
_s = importlib.util.spec_from_file_location('crystal_build', _p)
C = importlib.util.module_from_spec(_s); _s.loader.exec_module(C)

if __name__ == '__main__':
    C.recolour('SuperlaserCrystalRed', (1.0, 0.28, 0.24), (1.0, 0.16, 0.12))
    C.main()
