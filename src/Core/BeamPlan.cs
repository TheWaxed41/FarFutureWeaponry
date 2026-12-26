using System;
using System.Collections.Generic;

namespace FarFutureWeaponry.Core
{
    /// <summary>What's wrong with a beam as it's built.</summary>
    public enum BeamFault { None, NoFocus, EmptyChamber, Overloaded, Shaft, GuideWeak, Reflector, Returned, Struck, OpenAir, NoCrystal, NoLens, NoArray }

    /// <summary>What a traced beam is like along its way: as strong as its source makes it to begin with, and as each part
    /// it goes through makes it from there on; and the first thing wrong on it.</summary>
    public static class BeamPlan
    {
        /// <summary>From here on (m from the muzzle) it has this power; Crystal: the chamber that changed it here (-1: something else).</summary>
        public struct Change { public double At, Power; public int Crystal; }

        /// <summary>One beam's changes along it, the first where it starts. (Not a beam split off's, or a merger's, own past: see its Parent.)</summary>
        public static List<Change> Changes(BeamTrace t, BeamTuning tu)
        {
            var list = new List<Change>();
            double At(int i) => i < t.Through.Count && t.PowerAt.TryGetValue(t.Through[i], out double p) ? p : t.Power;
            bool own = t.Parent == null && t.FocusCoils > 0;
            double bare = own ? At(0) / Math.Max(t.FocusFactor, 1e-9) : At(0);
            list.Add(new Change { At = t.StartAt, Power = bare, Crystal = -1 });
            int coils = 0;
            for (int i = 0; i < t.Through.Count; i++)
            {
                BeamPart p = t.Parts?.Find(q => q.Id == t.Through[i]);
                if (p == null) continue;
                if (own && p.Kind == BeamPartKind.FocusCoil && coils < t.FocusCoils)
                    list.Add(new Change { At = t.ThroughAt[i], Power = bare * Superlaser.FocusFactor(++coils, tu), Crystal = -1 });
                else if (p.Kind == BeamPartKind.Chamber && p.CrystalMultiplier > 0)
                    list.Add(new Change { At = t.ThroughAt[i], Power = At(i + 1), Crystal = p.Id });
            }
            return list;
        }

        /// <summary>
        /// The first thing wrong along a source's beams, how far along (m) and at which part (-1: none in particular).
        /// meets: the ship's beams are to meet (it has a dish or tributary arrays), so they need aligning. mirror: whether a
        /// reflector can't take this power. needsLens: whether an accumulator gives back what goes in with no lens after it.
        /// </summary>
        public static BeamFault First(BeamTrace root, BeamTuning tu, bool meets, out double at, out int part, Func<int, double, bool> mirror = null, Func<int, bool> needsLens = null)
        {
            at = 0; part = -1;
            if (root.Unfocused) return BeamFault.NoFocus;
            BeamFault worst = BeamFault.None; double best = double.MaxValue; int where = -1;
            void Is(BeamFault f, double d, int id) { if (d < best - 1e-9) { worst = f; best = d; where = id; } }
            foreach (BeamTrace t in root.All())
            {
                for (int i = 0; i < t.Through.Count; i++)
                {
                    int id = t.Through[i]; double d = t.ThroughAt[i];
                    BeamPart p = t.Parts?.Find(q => q.Id == id);
                    if (p == null) continue;
                    if (p.Kind == BeamPartKind.Chamber && p.CrystalMultiplier <= 0) Is(BeamFault.EmptyChamber, d, id);
                    if (t.CrystalOver.ContainsKey(id)) Is(BeamFault.Overloaded, d, id);
                    if (p.Kind == BeamPartKind.Shaft && t.Containment(id, tu) < 0.999) Is(BeamFault.Shaft, d, id);
                    if (t.TooStrong.Contains(id)) Is(BeamFault.GuideWeak, d, id);
                    if (p.Kind == BeamPartKind.Reflector && mirror != null && t.PowerAt.TryGetValue(id, out double onto) && mirror(id, onto)) Is(BeamFault.Reflector, d, id);
                }
                if (t.Branches.Count > 0) continue;
                switch (t.End)
                {
                    case BeamEnd.Struck: Is(BeamFault.Struck, t.EndAt, t.EndPart); break;
                    case BeamEnd.Returned: Is(BeamFault.Returned, t.EndAt, t.EndPart); break;
                    case BeamEnd.Cone: Is(BeamFault.OpenAir, t.EndAt, -1); break;
                    // (what's missing before it gets out comes before the way out)
                    case BeamEnd.Open: Is(!t.Crystal ? BeamFault.NoCrystal : meets && !t.Aligned ? BeamFault.NoLens : BeamFault.NoArray, t.EndAt, -1); break;
                    case BeamEnd.TributaryArray: if (!t.Aligned) Is(t.Crystal ? BeamFault.NoLens : BeamFault.NoCrystal, t.EndAt, -1); break;
                    case BeamEnd.Stored: if (!t.Aligned && needsLens != null && needsLens(t.EndPart)) Is(t.Crystal ? BeamFault.NoLens : BeamFault.NoCrystal, t.EndAt, -1); break;
                }
            }
            if (worst != BeamFault.None) { at = best; part = where; }
            return worst;
        }
    }
}
