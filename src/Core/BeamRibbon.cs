using System;
using System.Collections.Generic;

namespace FarFutureWeaponry.Core
{
    /// <summary>A straight beam as a flat ribbon facing whoever looks: its corners, from where they look. However long it is and
    /// wherever they are it's one straight strip: its middle line, and the same way sideways all along it.</summary>
    public static class BeamRibbon
    {
        public const int Most = 64;

        /// <summary>How wide it's drawn, this far off: as wide as it is, but never narrower than so much of the view (least: a
        /// share of the distance); thin (1 to 0): the whole of that, thinning away.</summary>
        public static double Width(double wide, double least, double off, double thin) => Math.Max(wide, least * off) * thin;

        /// <summary>Its corners (two at each place, from the eye) from a to b (from the eye too), into at; how many places.
        /// Beyond reach (m) from the eye there's no need of it.</summary>
        public static int Corners(V3 a, V3 b, double wide, double least, double thin, double reach, V3[] at)
        {
            V3 ab = b - a; double len = ab.Length; if (len < 1e-6 || thin <= 0) return 0;
            V3 d = ab * (1 / len); double near = -V3.Dot(a, d); V3 mid = a + d * near; double off = mid.Length;
            double from = Math.Max(0, near - reach), to = Math.Min(len, near + reach); if (to <= from) return 0;
            // (sideways: square to the beam and to the way to it; looking straight along it, any way will do)
            V3 side = V3.Cross(d, mid); double l = side.Length;
            if (l < 1e-9 * Math.Max(1, len)) { side = V3.Cross(d, Math.Abs(d.Y) < 0.9 ? new V3(0, 1, 0) : new V3(1, 0, 0)); l = side.Length; }
            side = side * (1 / l);
            // closest together where it passes nearest, then in ever longer steps both ways
            var ts = new List<double> { from, to }; double first = Math.Max(Math.Max(off, wide) * 0.3, 1e-9);
            if (near > from && near < to) ts.Add(near);
            foreach (int way in new[] { -1, 1 })
            {
                double span = way > 0 ? to - near : near - from; if (span <= first) continue;
                double grow = Math.Max(1.45, Math.Pow(span / first, 1.0 / (Most / 2 - 3)));
                for (double s = first; s < span; s *= grow) { double t = near + way * s; if (t > from && t < to) ts.Add(t); }
            }
            ts.Sort(); int n = 0;
            foreach (double t in ts)
            {
                if (n >= Most) break;
                V3 p = mid + d * (t - near), w = side * (0.5 * Width(wide, least, p.Length, thin)); at[n * 2] = p - w; at[n * 2 + 1] = p + w; n++;
            }
            return n;
        }
    }
}
