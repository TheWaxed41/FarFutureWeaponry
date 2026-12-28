#!/usr/bin/env python3
"""Build the Far Future Weaponry plugin.

Usage: python3 tools/build.py
Output: build/FarFutureWeaponry.dll

It's compiled against a stock KSP 1.12.5, whichever KSP it's installed into: a DLL compiled against KSP Retooled (Unity 6)
names assemblies and methods stock KSP doesn't have, and half the mod fails there (3.52.1's release did); one compiled
against stock runs in both. The first stock KSP found is used: "releaseKspRoot" in config.local.json, KSP_ROOT, "kspRoot",
then Steam's usual folder. With none, it's compiled against what there is, for that install only: package.py makes no zip.
"""
import os, subprocess, sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import localconfig

ROOT = Path(__file__).resolve().parents[1]
NAME = 'FarFutureWeaponry'


STEAM = 'C:/Program Files (x86)/Steam/steamapps/common/Kerbal Space Program'


def is_stock(managed):
    """Stock KSP 1.12.5's assemblies, not a newer Unity's (KSP Retooled)."""
    return not any((managed / f'{n}.dll').exists() for n in ('netstandard', 'UnityEngine.UICommonModule'))


def ksp_managed():
    """The Managed folder to compile against, and whether it's a stock KSP's."""
    cfg = localconfig.load(required=False)
    roots = [r for r in (cfg.get('releaseKspRoot'), os.environ.get('KSP_ROOT'), cfg.get('kspRoot')) if r]
    if not roots:
        sys.exit('Set KSP_ROOT or "kspRoot" in config.local.json (a KSP 1.12.5 folder containing KSP_x64_Data/Managed).')
    found = [m for m in (Path(r).expanduser() / 'KSP_x64_Data' / 'Managed' for r in roots + [STEAM]) if (m / 'Assembly-CSharp.dll').exists()]
    if not found:
        sys.exit(f'KSP assemblies not found in {Path(roots[0]).expanduser() / "KSP_x64_Data" / "Managed"}')
    for m in found:
        if is_stock(m):
            return m, True
    return found[0], False


def compiler():
    home = Path.home() / '.dotnet' / ('dotnet.exe' if os.name == 'nt' else 'dotnet')
    dotnet = os.environ.get('DOTNET') or (str(home) if home.exists() else 'dotnet')
    sdks = subprocess.check_output([dotnet, '--list-sdks'], text=True).strip().splitlines()
    version, base = sdks[-1].split(' ', 1)
    return dotnet, Path(base.strip('[]')) / version / 'Roslyn' / 'bincore' / 'csc.dll'


def sources():
    return [p for p in sorted((ROOT / 'src').rglob('*.cs')) if '/obj/' not in p.as_posix() and '/bin/' not in p.as_posix()]


BRIDGE = NAME + '.BDArmory'
# The bridge is built against a stand-in for BDArmory holding only what it uses (the weapon manager's Modules-tab
# interface), so no BDArmory build is needed here; in game it binds to whichever BDArmory (Lite or Continued) is
# installed, both being assembly "BDArmory" 1.13.1.0. KSP doesn't load it without BDArmory (KSPAssemblyDependency).
BDA_STUB = """using System.Reflection;
[assembly: AssemblyVersion("1.13.1.0")]
namespace BDArmory.UI
{
    public interface IBDWMModule { string Name { get; } bool Enabled { get; } void Toggle(); }
}
"""


def compile_dll(dotnet, csc, out, name, refs, files):
    args = ['/nostdlib+', '/nologo', '/langversion:9.0', '/target:library', '/optimize+',
            '/deterministic+', '/warnaserror-', '/nowarn:1591', f'/out:{out / (name + ".dll")}']
    args += [f'/reference:{r}' for r in refs]
    args += [str(s) for s in files]
    rsp = out / f'{name}.rsp'
    rsp.write_text('\n'.join(f'"{a}"' for a in args) + '\n')
    result = subprocess.run([dotnet, str(csc), '/noconfig', f'@{rsp}'], cwd=ROOT, text=True, capture_output=True)
    lines = [l for l in (result.stdout + result.stderr).splitlines() if l.strip()]
    for l in lines:
        print(l.replace(str(ROOT) + os.sep, ''))
    if result.returncode != 0:
        sys.exit(f'Build of {name} failed: {sum(1 for l in lines if ": error " in l)} error(s).')


def main():
    managed, stock = ksp_managed()
    print(f'Compiling against {managed}')
    dotnet, csc = compiler()
    out = ROOT / 'build'
    out.mkdir(exist_ok=True)
    refs = [managed / f'{n}.dll' for n in ['mscorlib', 'System', 'System.Core', 'Assembly-CSharp', 'Assembly-CSharp-firstpass']]
    refs += sorted(managed.glob('UnityEngine*.dll'))
    # some installs (KSP Retooled, for one) replace the game's assemblies with ones built against .NET Standard 2.1:
    # the compiler then needs its facade to see their base types (Object, Enum, ValueType). Stock KSP has none.
    if (managed / 'netstandard.dll').exists():
        refs.append(managed / 'netstandard.dll')
    if not stock:
        print('WARNING: that is not a stock KSP 1.12.5, and none was found: this build is for that install only and no release zip '
              'will be made. Set "releaseKspRoot" in config.local.json to a stock KSP 1.12.5 folder.')
    (out / 'built-against.txt').write_text('stock' if stock else str(managed))
    compile_dll(dotnet, csc, out, NAME, refs, sources())
    print(f'Built build/{NAME}.dll ({len(sources())} source files).')

    stub_dir = out / 'stub'
    stub_dir.mkdir(exist_ok=True)
    (stub_dir / 'BDArmory.cs').write_text(BDA_STUB)
    compile_dll(dotnet, csc, stub_dir, 'BDArmory', refs[:3], [stub_dir / 'BDArmory.cs'])
    bridge = sorted((ROOT / 'bridge').glob('*.cs'))
    compile_dll(dotnet, csc, out, BRIDGE, refs + [stub_dir / 'BDArmory.dll', out / (NAME + '.dll')], bridge)
    print(f'Built build/{BRIDGE}.dll ({len(bridge)} source files).')


if __name__ == '__main__':
    main()
