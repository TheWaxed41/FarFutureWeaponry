#!/usr/bin/env python3
"""Copy the borrowed placeholder models, textures and sounds into assets/ (committed), tinting some textures.

Parts with their own models (models/<Part>/build.py) are left alone: tools/model.py builds those.

The placeholder parts reuse models from BDArmory 1.13.1 (CC-BY-SA 2.0), BDArmory Extended 1.5.3 (CC-BY-SA 4.0) and
North Kerbin Dynamics Renewed 0.1.1 (CC-BY-SA 4.0). They are copied, not referenced, because BDArmory keeps them under
GameData/BDArmory/ and BDArmory Lite under GameData/BDArmoryLite/: a copy works with both.

assets/ mirrors the packaged mod folder (GameData/FarFutureWeaponry/...). Re-run this script only to change what is
borrowed (edit MANIFEST); the results are committed so the package builds anywhere without the upstream folders.

Usage: python3 -I tools/import_assets.py [--inputs "<folder holding BDArmory-1.13.1, BDArmory-Extended-1.5.3 and
       North_Kerbin_Dynamic_Renewed-0.1.1>"]   (default: ../../BDArmory Lite, next to this repository's parent)
"""
import argparse, shutil, sys, wave
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import png

ROOT = Path(__file__).resolve().parents[1]
ASSETS = ROOT / 'assets'

SOURCES = {
    'BDA': Path('BDArmory-1.13.1/BDArmory/Distribution/GameData/BDArmory'),
    'BDAX': Path('BDArmory-Extended-1.5.3/BDArmoryExtended'),
    'NKDR': Path('North_Kerbin_Dynamic_Renewed-0.1.1/gameData/NKDR'),
}

# Tints (placeholder look): each weapon's paint pulled towards its beam colour.
MAGENTA, BLUE, CYAN, VIOLET = '#c8408e', '#3f6fd8', '#3a9cff', '#7a46d8'
GREEN, PERIWINKLE, NAVY = '#3fbf5a', '#6c6ee0', '#2a3a70'
OLIVE, RED, ORANGE, TEAL, DARKVIOLET = '#7f8a3a', '#c83a3a', '#d8782a', '#2aa6b8', '#4a2a8a'
ELECTRIC, STEEL = '#2f8cff', '#5a7a9a'

# (source, path in source, path in assets/, tint or None)
MANIFEST = [
    # Gun sounds and beam textures (the guns' models are their own, 0.31.0; these live in FX/Guns/<Part>/ because
    # tools/model.py replaces a part's whole folder). Antimatter-ial rifle: BDArmory Extended's QF 6-pounder's.
    ('BDAX', 'Parts/FixedGuns/AntitankGun/57mmShot.ogg', 'FX/Guns/AntimatterRifle/shot.ogg', None),
    ('BDAX', 'Parts/FixedGuns/AntitankGun/reload.ogg', 'FX/Guns/AntimatterRifle/reload.ogg', None),
    # Neutron gun: BDArmory Extended's medium combat laser.
    ('BDAX', 'Parts/Lasers/medLaser/laserPulse.wav', 'FX/Guns/NeutronGun/pulse.wav', None),
    # Gauss cannon: BDArmory Extended's railgun's.
    ('BDAX', 'Parts/FixedGuns/Railgun/bullet.png', 'FX/Guns/GaussCannon/bullet.png', None),
    ('BDAX', 'Parts/FixedGuns/Railgun/railfire.ogg', 'FX/Guns/GaussCannon/fire.ogg', None),
    # Point-defense laser array: BDArmory's airborne laser's.
    ('BDA', 'Parts/ABL/sounds/laser.ogg', 'FX/Guns/PointDefenseLaser/laser.ogg', None),
    ('BDA', 'Parts/ABL/sounds/charge.ogg', 'FX/Guns/PointDefenseLaser/charge.ogg', None),
    ('BDA', 'Parts/ABL/sounds/drain.ogg', 'FX/Guns/PointDefenseLaser/drain.ogg', None),
    # Tachyon gun: the pulse laser's; Repulsor: the torsion cannon's.
    ('BDAX', 'Parts/Lasers/PulseLaser/pulse.ogg', 'FX/Guns/TachyonGun/pulse.ogg', None),
    ('BDAX', 'Parts/Lasers/TorsionCannon/Beam1.png', 'FX/Guns/RepulsorBeam/Beam1.png', None),
    ('BDAX', 'Parts/Lasers/TorsionCannon/Beam2.png', 'FX/Guns/RepulsorBeam/Beam2.png', None),
    ('BDAX', 'Parts/Lasers/TorsionCannon/Beam3.png', 'FX/Guns/RepulsorBeam/Beam3.png', None),
    ('BDAX', 'Parts/Lasers/TorsionCannon/Beam4.png', 'FX/Guns/RepulsorBeam/Beam4.png', None),
    ('BDAX', 'Parts/Lasers/TorsionCannon/TorsionFire.ogg', 'FX/Guns/RepulsorBeam/fire.ogg', None),
    ('BDAX', 'Parts/Lasers/TorsionCannon/BeamEnd.ogg', 'FX/Guns/RepulsorBeam/end.ogg', None),
    # Bobleft guns (1.4.0+). Shieldbreaker: the scatter laser's shot, the plasma beam's vent when it overheats.
    ('BDAX', 'Parts/Lasers/Scatterlaser/scatterLas.wav', 'FX/Guns/Shieldbreaker/fire.wav', None),
    ('BDAX', 'Parts/Lasers/PlasmaBeam/Plasmavent.ogg', 'FX/Guns/Shieldbreaker/overheat.ogg', None),
    # Eviscerator: the shrapnel cannon's shot. Plasma Cannon: the large laser's shot, the flak laser's burst.
    ('BDAX', 'Parts/FixedGuns/flakCannon/ShrapnelCannon.ogg', 'FX/Guns/Eviscerator/fire.ogg', None),
    ('BDAX', 'Parts/Lasers/largeLaser/LaserLarge.ogg', 'FX/Guns/PlasmaCannon/fire.ogg', None),
    ('BDAX', 'Parts/Lasers/FlakLaser/laserExplo.ogg', 'FX/Guns/PlasmaCannon/blast.ogg', None),
    # Cloaking Device: BDArmory Extended's cloaking device, as it was (0.32.0: it replaces that part, which BDArmory Lite
    # 2.3.0 dropped).
    ('BDAX', 'Parts/CloakingDevice/model.mu', 'Parts/CloakingDevice/model.mu', None),
    ('BDAX', 'Parts/CloakingDevice/cloakmodule.png', 'Parts/CloakingDevice/cloakmodule.png', None),
    ('BDAX', 'Parts/CloakingDevice/cloakmodule_E.png', 'Parts/CloakingDevice/cloakmodule_E.png', None),
    # Heavy Laser Cannon: the plasma beam's textures, the beam laser's sound.
    ('BDAX', 'Parts/Lasers/PlasmaBeam/pBeam0.png', 'FX/Guns/HeavyLaser/pBeam0.png', ORANGE),
    ('BDAX', 'Parts/Lasers/PlasmaBeam/pBeam1.png', 'FX/Guns/HeavyLaser/pBeam1.png', ORANGE),
    ('BDAX', 'Parts/Lasers/PlasmaBeam/pBeam2.png', 'FX/Guns/HeavyLaser/pBeam2.png', ORANGE),
    ('BDAX', 'Parts/Lasers/PlasmaBeam/pBeam3.png', 'FX/Guns/HeavyLaser/pBeam3.png', ORANGE),
    ('BDAX', 'Parts/Lasers/PlasmaBeam/pBeam4.png', 'FX/Guns/HeavyLaser/pBeam4.png', ORANGE),
    ('BDAX', 'Parts/Lasers/beamLaser/BeamLaser.ogg', 'FX/Guns/HeavyLaser/beam.ogg', None),
    # Missile exhaust and engine sounds (BDArmory's: their paths differ between BDArmory and BDArmory Lite).
    ('BDA', 'Models/exhaust/smallExhaust.mu', 'FX/Exhaust/smallExhaust.mu', None),
    ('BDA', 'Models/exhaust/mediumExhaust.mu', 'FX/Exhaust/mediumExhaust.mu', None),
    ('BDA', 'Models/exhaust/jetExhaustPrefab.mu', 'FX/Exhaust/jetExhaustPrefab.mu', None),
    ('BDA', 'Models/exhaust/tex_smokeExhaust.dds', 'FX/Exhaust/tex_smokeExhaust.dds', None),
    ('BDA', 'Models/exhaust/tex_sphere.dds', 'FX/Exhaust/tex_sphere.dds', None),
    ('BDA', 'Sounds/rocketLoop.ogg', 'Sounds/rocketLoop.ogg', None),
    ('BDA', 'Sounds/jet.ogg', 'Sounds/jet.ogg', None),
    # Impact explosions. Each weapon's explModelPath is its own copy, so its explosions land in their own BDArmory
    # pool, which the plugin watches to add the weapon's flash. The copies share one folder (and its textures).
    ('BDA', 'Models/explosion/explosion.mu', 'FX/Hits/antimatterHit.mu', None),
    ('BDA', 'Models/explosion/30mmExplosion.mu', 'FX/Hits/neutronHit.mu', None),
    # (Explosions FFW draws itself, as VFX Reconfigured's "none" look: their model paths name EMP, so Ishiaki's Volumetric
    # Explosions leaves them to BDArmory, as it does its EMPs' flashes; QuietBlasts then hides BDArmory's picture of them.)
    ('BDA', 'Models/explosion/explosion.mu', 'FX/Hits/gravityPulseEMP.mu', None),
    ('BDA', 'Models/explosion/30mmExplosion.mu', 'FX/Hits/triggerEMP.mu', None),
    ('BDA', 'Models/explosion/30mmExplosion.mu', 'FX/Hits/tachyonHit.mu', None),
    ('BDA', 'Models/explosion/explosionLarge.mu', 'FX/Hits/rodBlast.mu', None),
    # Plasma Cannon (1.6.0): its own pool, whose picture QuietBlasts always hides (FFW draws the smokeless blast).
    ('BDA', 'Models/explosion/30mmExplosion.mu', 'FX/Hits/plasmaBlastEMP.mu', None),
    ('BDA', 'Models/explosion/30mmExplosion.mu', 'FX/Hits/droneBlast.mu', None),   # (1.7.0: the drones' small blast)
    ('BDA', 'Models/explosion/ExpTex2.png', 'FX/Hits/ExpTex2.png', None),
    ('BDA', 'Models/explosion/ExpTex4.png', 'FX/Hits/ExpTex4.png', None),
    ('BDA', 'Models/explosion/smokeCm.png', 'FX/Hits/smokeCm.png', None),
    ('BDA', 'Models/explosion/spark.png', 'FX/Hits/spark.png', None),
    ('BDA', 'Models/explosion/bulletHit.png', 'FX/Hits/bulletHit.png', None),
    ('BDA', 'Models/explosion/smokeTex.png', 'FX/Hits/smokeTex.png', None),
    # Beam and tracer textures, the laser cone, shared sounds.
    ('BDA', 'Textures/laser.png', 'FX/laser.png', None),
    ('BDA', 'Textures/bullet.png', 'FX/bullet.png', None),
    ('BDA', 'Models/laser/laserCone.mu', 'FX/LaserCone/laserCone.mu', None),
    ('BDA', 'Models/laser/laserTex.png', 'FX/LaserCone/laserTex.png', None),
    ('BDA', 'Sounds/explode1.ogg', 'Sounds/explode1.ogg', None),
    ('BDA', 'Sounds/subExplode.ogg', 'Sounds/subExplode.ogg', None),
    # Licences of everything borrowed.
    ('BDA', 'License.txt', 'Licences/BDArmory-License.txt', None),
    ('BDA', 'Credits.txt', 'Licences/BDArmory-Credits.txt', None),
    ('BDAX', 'License.txt', 'Licences/BDArmoryExtended-License.txt', None),
    ('NKDR', 'Licences.txt', 'Licences/NKDR-Licence.txt', None),
]


def main():
    p = argparse.ArgumentParser()
    p.add_argument('--inputs', default=str(ROOT.parents[1] / 'BDArmory Lite'))
    a = p.parse_args()
    inputs = Path(a.inputs)
    missing = [f'{s}/{src}' for s, src, _, _ in MANIFEST if not (inputs / SOURCES[s] / src).is_file()]
    if missing:
        sys.exit('Missing inputs (under ' + str(inputs) + '):\n  ' + '\n  '.join(missing))
    # Everything borrowed is replaced; the folders of parts with their own models (models/<Part>/build.py, built
    # into assets/ by tools/model.py) are kept.
    own = {d.name for d in (ROOT / 'models').iterdir() if (d / 'build.py').is_file()} if (ROOT / 'models').is_dir() else set()
    if ASSETS.is_dir():
        for item in ASSETS.iterdir():
            if item.name != 'Parts':
                shutil.rmtree(item) if item.is_dir() else item.unlink()
        for part in (ASSETS / 'Parts').iterdir() if (ASSETS / 'Parts').is_dir() else []:
            if part.name not in own:
                shutil.rmtree(part)
    for s, src, dst, colour in MANIFEST:
        data = (inputs / SOURCES[s] / src).read_bytes()
        if colour:
            data = png.tint(data, colour)
        out = ASSETS / dst
        out.parent.mkdir(parents=True, exist_ok=True)
        out.write_bytes(data)
        print(f'{s}/{src} -> assets/{dst}{" (tinted " + colour + ")" if colour else ""}', flush=True)
    # A silent clip for BDArmory's chargeSoundPath on weapons whose charge sound the plugin makes (ModuleFFWChargeSparks):
    # BDArmory plays its clip once, and an empty path logs an error.
    with wave.open(str(ASSETS / 'Sounds' / 'silence.wav'), 'wb') as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(44100)
        w.writeframes(b'\x00\x00' * 2205)
    print(f'Imported {len(MANIFEST)} files; wrote Sounds/silence.wav.')


if __name__ == '__main__':
    main()
