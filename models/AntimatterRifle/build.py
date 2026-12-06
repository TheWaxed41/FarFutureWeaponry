"""Antimatter-ial Rifle: a "Penning-trap cannon" (see antimatter.py, shared with the Antimatter Containment Trap).

A fixed forward gun, 2.6 m long along +Y: a squat containment chamber at the back (0.7 m across, axis along Y) with
yellow-and-black hazard bands either side of a window band (three magenta glass windows onto a glowing cavity and the
antimatter speck), a short thick barrel (0.3 m across) with three field coils (0.52 m across, glowing magenta bands)
and an octagonal flared muzzle, on a saddle mount (plate, cradle with the BOBRIGH stencil, two posts).

Axes (Blender): +Y forward, +Z out of the hull; it attaches by the plate's bottom at the origin (under roughly the
centre of mass); the barrel's axis is at z = 0.45. Transforms: "fireTransform" (identity, 4 cm in front of the
muzzle); glow groups "chamberGlow" ("chamberLiner" + "speck") and "coils" ("coilGlow").

Run with tools/model.py AntimatterRifle. Writes model.mu, AntimatterRifle.png (+_NRM, _Emissive, _Glass).
"""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import antimatter
antimatter.build_rifle('AntimatterRifle')
