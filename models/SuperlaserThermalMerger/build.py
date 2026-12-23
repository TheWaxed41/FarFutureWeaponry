"""TB-HY Thermal Conduit Merger: see models/SuperlaserPowerMerger/build.py. Run with tools/model.py SuperlaserThermalMerger."""
import importlib.util, os

_s = importlib.util.spec_from_file_location('merger_build', os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'SuperlaserPowerMerger', 'build.py'))
M = importlib.util.module_from_spec(_s); _s.loader.exec_module(M)

if __name__ == '__main__':
    M.build('SuperlaserThermalMerger', True)
