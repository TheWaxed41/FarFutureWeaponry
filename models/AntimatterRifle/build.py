"""Antimatter-ial Rifle: a "caged-cell rifle" (see antimatter.py, shared with the Antimatter Containment Trap).

A fixed forward gun, ~2.95 m long along +Y: an angular anti-materiel rifle (octagonal barrel with four glowing
accelerator collars, a four-baffle muzzle brake, a chamfered receiver with layered side plates, a chunky octagonal
breech, an angular scope) fed by an FFT-style containment cell behind the breech: a dark 16-sided tank in a chunky
truss cage between two end rings, a glowing window band, foil patches, a status-light module, a conduit into the breech.

Axes (Blender): +Y forward, +Z out of the hull; it attaches by the base plate's bottom at the origin (under the
receiver, roughly the centre of mass); the bore axis is at z = 0.34. Transforms: "fireTransform" (identity, 4 cm in
front of the muzzle brake); glow groups "chamberGlow" ("cellGlow": window band, status lights, ring grooves) and
"coils" ("coilGlow": barrel collars and the receiver's nose strips).

Run with tools/model.py AntimatterRifle. Writes model.mu, AntimatterRifle.png (+_NRM, _Emissive).
"""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import antimatter
antimatter.build_rifle('AntimatterRifle')
