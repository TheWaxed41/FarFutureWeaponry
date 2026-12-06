"""Antimatter Containment Trap: a "magnetic bottle" matching the rifle's chamber (see ../AntimatterRifle/antimatter.py).

A radial ammunition store: a capsule lying along the hull (axis along +Y, 0.72 m long, 0.36 m across, domed ends),
with two field coils near its ends and a windowed collar of the same size between them (three magenta glass windows
onto a glowing cavity and the floating antimatter speck), hazard bands between, on a base plate with two saddles.

Axes (Blender): +Y along the hull, +Z out of it; it attaches by the plate's bottom at the origin (its centre).
Transforms: glow groups "chamberGlow" ("chamberLiner" + "speck") and "coils" ("coilGlow"), as on the rifle.

Run with tools/model.py AntimatterTrap. Writes model.mu, AntimatterTrap.png (+_NRM, _Emissive, _Glass).
"""
import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'AntimatterRifle'))
import antimatter
antimatter.build_trap('AntimatterTrap')
