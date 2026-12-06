"""Antimatter Containment Trap: the rifle's containment cell, larger (see ../AntimatterRifle/antimatter.py).

A radial ammunition store like a miniature Far Future Technologies antimatter tank: a dark 16-sided tank (axis along
+Y, lying along the hull) inside a chunky truss cage (six longerons, six diagonals) between two end rings with glowing
grooves, a glowing window band round its middle, gold and silver foil patches, a status-light module on +X, a valve and
connector at the front end cap, on a cradle (plate, saddles under the rings, a keel). ~0.78 m long, ~0.47 m tall.

Axes (Blender): +Y along the hull, +Z out of it; it attaches by the plate's bottom at the origin (its centre).
Transforms: glow groups "chamberGlow" ("cellGlow": window band and status lights) and "coils" ("coilGlow": the
rings' grooves).

Run with tools/model.py AntimatterTrap. Writes model.mu, AntimatterTrap.png (+_NRM, _Emissive).
"""
import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'AntimatterRifle'))
import antimatter
antimatter.build_trap('AntimatterTrap')
