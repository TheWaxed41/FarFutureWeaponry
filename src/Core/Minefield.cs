using System;
using System.Collections.Generic;

namespace FarFutureWeaponry.Core
{
    /// <summary>
    /// The pure maths of the MD-81/82/83 minefields (1.5.0): the climb, where the mines come to rest, their flight out,
    /// the Mirrorball's laser chains, and whether a craft passing in one physics step came near a mine.
    /// Vectors are plain (x, y, z) doubles so it can be tested without Unity.
    /// </summary>
    public static class Minefield
    {
        /// <summary>The climb's vertical speed with <paramref name="remaining"/> metres to go (negative: overshot):
        /// as fast as it can and still stop at the top with <paramref name="accel"/>, at most <paramref name="vmax"/>.</summary>
        public static double ClimbSpeed(double remaining, double vmax, double accel)
        {
            double v = Math.Sqrt(2 * accel * Math.Abs(remaining));
            return Math.Sign(remaining) * Math.Min(vmax, v);
        }

        /// <summary>How far out a mine comes to rest, for a uniform 0..1 draw: anywhere from <paramref name="min"/> to
        /// <paramref name="max"/>, evenly by distance (evenly through the volume would put most of them near the outside,
        /// a shell that looks like a sphere).</summary>
        public static double RestDistance(double u, double min, double max)
        {
            u = Math.Max(0, Math.Min(1, u));
            return min + (max - min) * u;
        }

        /// <summary>Distance flown after <paramref name="t"/> s by a mine thrown to stop at <paramref name="d"/> m in
        /// <paramref name="T"/> s (constant braking): starts at 2d/T, stops exactly at d.</summary>
        public static double Flown(double d, double T, double t)
        {
            if (t >= T) return d;
            if (t <= 0) return 0;
            double v0 = 2 * d / T, a = v0 / T;
            return v0 * t - 0.5 * a * t * t;
        }

        /// <summary>
        /// The Mirrorball's laser chains: from each mine's hole, a beam to that mine, then reflected to the nearest other
        /// mine, then to the nearest mine to that one not yet in the chain, where it ends. Returns, per mine, the indices
        /// [i, j, k]; j or k is -1 when there aren't enough mines.
        /// </summary>
        public static int[][] Chains(IList<double[]> positions)
        {
            int n = positions.Count;
            var chains = new int[n][];
            for (int i = 0; i < n; i++)
            {
                int j = Nearest(positions, i, i, -1);
                int k = j < 0 ? -1 : Nearest(positions, j, i, j);
                chains[i] = new[] { i, j, k };
            }
            return chains;
        }

        static int Nearest(IList<double[]> p, int from, int skipA, int skipB)
        {
            int best = -1; double bestD = double.MaxValue;
            for (int m = 0; m < p.Count; m++)
            {
                if (m == from || m == skipA || m == skipB) continue;
                double d = Dist2(p[from], p[m]);
                if (d < bestD) { bestD = d; best = m; }
            }
            return best;
        }

        /// <summary>Squared distance from point <paramref name="p"/> to the segment a-b (a craft's path over one step,
        /// in the mine's frame), and where along it (0..1) it's closest.</summary>
        public static double SegmentDist2(double[] p, double[] a, double[] b, out double t)
        {
            double abx = b[0] - a[0], aby = b[1] - a[1], abz = b[2] - a[2];
            double len2 = abx * abx + aby * aby + abz * abz;
            t = len2 < 1e-12 ? 0 : ((p[0] - a[0]) * abx + (p[1] - a[1]) * aby + (p[2] - a[2]) * abz) / len2;
            t = Math.Max(0, Math.Min(1, t));
            double cx = a[0] + abx * t - p[0], cy = a[1] + aby * t - p[1], cz = a[2] + abz * t - p[2];
            return cx * cx + cy * cy + cz * cz;
        }

        public static double Dist2(double[] a, double[] b)
        {
            double x = a[0] - b[0], y = a[1] - b[1], z = a[2] - b[2];
            return x * x + y * y + z * z;
        }

        /// <summary>Packs rest points (latitude, longitude, altitude) and whether each mine is still there into a save string.</summary>
        public static string Pack(IList<double[]> latLonAlt, IList<bool> alive)
        {
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < latLonAlt.Count; i++)
            {
                if (i > 0) sb.Append(';');
                var p = latLonAlt[i];
                sb.Append(p[0].ToString("R", System.Globalization.CultureInfo.InvariantCulture)).Append(',')
                  .Append(p[1].ToString("R", System.Globalization.CultureInfo.InvariantCulture)).Append(',')
                  .Append(p[2].ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)).Append(',')
                  .Append(alive[i] ? '1' : '0');
            }
            return sb.ToString();
        }

        /// <summary>The inverse of <see cref="Pack"/>; false (and empty lists) if the string is damaged.</summary>
        public static bool Unpack(string s, List<double[]> latLonAlt, List<bool> alive)
        {
            latLonAlt.Clear(); alive.Clear();
            if (string.IsNullOrEmpty(s)) return false;
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            foreach (string item in s.Split(';'))
            {
                string[] f = item.Split(',');
                if (f.Length != 4 ||
                    !double.TryParse(f[0], System.Globalization.NumberStyles.Float, inv, out double la) ||
                    !double.TryParse(f[1], System.Globalization.NumberStyles.Float, inv, out double lo) ||
                    !double.TryParse(f[2], System.Globalization.NumberStyles.Float, inv, out double al))
                { latLonAlt.Clear(); alive.Clear(); return false; }
                latLonAlt.Add(new[] { la, lo, al });
                alive.Add(f[3] == "1");
            }
            return true;
        }
    }
}
