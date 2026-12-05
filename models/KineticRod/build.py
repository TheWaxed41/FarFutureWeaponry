"""Orbital Kinetic Rod: the plain rod (see rod.py). Run with tools/model.py KineticRod.
Writes model.mu, KineticRod.png (+_NRM, _Emissive)."""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import rod
rod.build('KineticRod', 'OKR-1', boosted=False)
