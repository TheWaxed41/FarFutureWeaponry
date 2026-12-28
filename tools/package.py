#!/usr/bin/env python3
"""Assemble GameData/FarFutureWeaponry from the built plugin, the borrowed assets and the configs, check it, zip it.

Usage:
    python3 tools/package.py              build/GameData/FarFutureWeaponry + release/FarFutureWeaponry-<version>.zip
    python3 tools/package.py --deploy     ...and copy it into the KSP install from config.local.json ("kspRoot")

Layout of the package:
    Plugins/FarFutureWeaponry.dll      the plugin (tools/build.py)
    Plugins/FarFutureWeaponry.BDArmory.dll   its weapon-manager bridge (loaded only with BDArmory)
    Shaders/farfutureweaponry-windows.bundle   its shaders (tools/shaders.py, Windows; without them the plugin
                                       falls back on plainer effects)
    Parts/<Part>/                      part.cfg (configs/) + model, textures, sounds (assets/)
    FX/, Sounds/                       borrowed explosion models, textures, sounds (assets/)
    Bullets.cfg, Resources.cfg, Effects.cfg
    Licences/                          licences of the borrowed models
    README.md, CHANGELOG.md, LICENSE
and beside it in the zip, for KSP's own folder:
    Ships/SPH/*.craft                  the example craft (ships/)
"""
import argparse, re, shutil, subprocess, sys, zipfile
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import localconfig

ROOT = Path(__file__).resolve().parents[1]
NAME = 'FarFutureWeaponry'


def version():
    m = re.search(r'AssemblyInformationalVersion\("([^"]+)"\)', (ROOT / 'src' / 'AssemblyInfo.cs').read_text())
    return m.group(1) if m else '0.0.0'


def copy(src, dst):
    dst.parent.mkdir(parents=True, exist_ok=True)
    shutil.copy2(src, dst)


def assemble(out):
    shutil.rmtree(out, ignore_errors=True)
    dll = ROOT / 'build' / (NAME + '.dll')
    if not dll.exists():
        sys.exit(f'build/{NAME}.dll not found: run tools/build.py first.')
    copy(dll, out / 'Plugins' / dll.name)
    bridge = ROOT / 'build' / (NAME + '.BDArmory.dll')
    if not bridge.exists():
        sys.exit(f'build/{bridge.name} not found: run tools/build.py first.')
    copy(bridge, out / 'Plugins' / bridge.name)
    bundle = ROOT / 'build' / 'shader-bundle' / 'farfutureweaponry-windows.bundle'
    if bundle.exists() and bundle.read_bytes()[:7] == b'UnityFS':
        copy(bundle, out / 'Shaders' / bundle.name)
    else:
        print('WARNING: no shader bundle (build/shader-bundle/farfutureweaponry-windows.bundle): run tools/make.py on Windows. '
              'Packaging without it: rust, the Kraken wave and the phase lens fall back on plainer effects.')
    for folder in ('assets', 'configs', 'package'):
        for f in sorted((ROOT / folder).rglob('*')):
            if f.is_file():
                dst = out / f.relative_to(ROOT / folder)
                if dst.exists():
                    sys.exit(f'{folder}/{f.relative_to(ROOT / folder)} would overwrite a file from another folder.')
                copy(f, dst)
    copy(ROOT / 'LICENSE', out / 'LICENSE')


def stock_build():
    """Whether the plugin was compiled against a stock KSP (tools/build.py), so that it works for everyone."""
    marker = ROOT / 'build' / 'built-against.txt'
    dll = (ROOT / 'build' / (NAME + '.dll')).read_bytes()
    return marker.exists() and marker.read_text() == 'stock' and b'UnityEngine.UICommonModule' not in dll


def make_zip(out, ver):
    release = ROOT / 'release'
    release.mkdir(exist_ok=True)
    z = release / f'{NAME}-{ver}.zip'
    if z.exists():
        z.unlink()
    with zipfile.ZipFile(z, 'w', zipfile.ZIP_DEFLATED) as zf:
        for f in sorted(out.rglob('*')):
            if f.is_file():
                zf.write(f, (Path(NAME) / f.relative_to(out)).as_posix())
        for f in sorted((ROOT / 'ships').rglob('*.craft')):
            zf.write(f, (Path('Ships') / f.relative_to(ROOT / 'ships')).as_posix())
    return z


def deploy(out):
    cfg = localconfig.load(required=False)
    ksp = cfg.get('kspRoot')
    if not ksp or not (Path(ksp) / 'GameData').is_dir():
        sys.exit('Set "kspRoot" in config.local.json to your KSP folder (the one containing GameData) to deploy.')
    gamedata = Path(ksp) / 'GameData'
    if not ((gamedata / 'BDArmory').is_dir() or (gamedata / 'BDArmoryLite').is_dir()):
        print('WARNING: neither GameData/BDArmory nor GameData/BDArmoryLite found: this mod needs one of them.')
    if not (gamedata / 'VolumetricFXReconfigured').is_dir():
        print('WARNING: GameData/VolumetricFXReconfigured not found: this mod needs VFX Reconfigured.')
    if not (gamedata / 'PhysicsRangeExtender').is_dir():
        print('WARNING: GameData/PhysicsRangeExtender not found: this mod needs Physics Range Extender.')
    if not any(gamedata.glob('ModuleManager*.dll')):
        print('WARNING: no ModuleManager DLL in GameData: this mod needs ModuleManager.')
    target = gamedata / NAME
    try:
        if target.exists():
            # (all but PluginData: the settings, and maps the mod made and keeps)
            for old in target.iterdir():
                if old.name == 'PluginData':
                    continue
                shutil.rmtree(old) if old.is_dir() else old.unlink()
        target.mkdir(exist_ok=True)
        for new in out.iterdir():
            shutil.copytree(new, target / new.name) if new.is_dir() else shutil.copy2(new, target / new.name)
        # (the example craft go with KSP's own; the player's are in their saves)
        for f in sorted((ROOT / 'ships').rglob('*.craft')):
            copy(f, Path(ksp) / 'Ships' / f.relative_to(ROOT / 'ships'))
    except OSError as e:
        sys.exit(f'Could not replace {target} ({e}). Is KSP running? Close it and deploy again.')
    print(f'Deployed to {target}')


def main():
    p = argparse.ArgumentParser()
    p.add_argument('--deploy', action='store_true', help='copy the package into the KSP install (config.local.json kspRoot)')
    a = p.parse_args()
    out = ROOT / 'build' / 'GameData' / NAME
    assemble(out)
    r = subprocess.run([sys.executable, '-I', str(ROOT / 'tools' / 'validate.py'), str(out)])
    if r.returncode != 0:
        sys.exit('The package has problems (above): not zipped.')
    ver = version()
    files = sum(1 for f in out.rglob('*') if f.is_file())
    if stock_build():
        z = make_zip(out, ver)
        print(f'Packaged {NAME} {ver}: {files} files; {z.relative_to(ROOT)}')
    else:
        print(f'WARNING: {NAME} {ver} ({files} files) was not compiled against a stock KSP 1.12.5, so NO release zip was made: '
              'it would be broken for other players. Set "releaseKspRoot" in config.local.json and build again.')
    if a.deploy:
        deploy(out)


if __name__ == '__main__':
    main()
