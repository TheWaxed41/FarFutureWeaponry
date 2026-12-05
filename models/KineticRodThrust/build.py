"""Orbital Kinetic Rod (Antimatter Boosted): the rod with four antimatter boosters (see ../KineticRod/rod.py).
Run with tools/model.py KineticRodThrust. Writes model.mu, KineticRodThrust.png (+_NRM, _Emissive)."""
import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'KineticRod'))
import rod
rod.build('KineticRodThrust', 'OKR-1A', boosted=True)
