using System;
using System.Collections.Generic;

namespace FarFutureWeaponry.Core
{
    /// <summary>
    /// Kerbin's own ground, round the KSC or on another piece's face, kept as heights above sea level on <see cref="ChunkField"/>'s map: round the KSC three
    /// grids: over all of what's left, round the KSC, and close in on it. Filled in a point at a time (KSP can only be asked on its main
    /// thread, and slowly), then read back smoothly.
    /// </summary>
    public sealed class GroundMap
    {
        readonly int Grids; readonly int[] N; readonly double[] Reach;         // (points a side; radii on the map)
        readonly double Edge;                                                  // (nothing's left past it)
        public readonly int Count;
        public readonly float[] H;

        /// <summary>Round the KSC: points 1.5 km, 220 m and 35 m apart.</summary>
        public GroundMap() : this(new[] { 640, 300, 260 }, new[] { ChunkField.KscReach, 0.055, 0.0075 }, 0.74) { }
        /// <summary>For one of the other pieces: one grid over its face.</summary>
        public GroundMap(ChunkField piece) : this(new[] { Side(piece) }, new[] { piece.MapReach }, piece.Rim * 1.02) { }
        // (points 2.5 km apart or so, as Kerbin's are, but enough of them for a small moon's shape)
        static int Side(ChunkField f) => f.Unit == 1 ? 640 : Math.Max(f.Lumpy ? 400 : 280, Math.Min(640, (int)(2 * f.MapReach * f.Radius / 2500)));
        GroundMap(int[] n, double[] reach, double edge)
        {
            N = n; Reach = reach; Edge = edge; Grids = n.Length;
            foreach (int k in n) Count += k * k;
            H = new float[Count];
        }

        public int Done { get; private set; }
        public bool Ready => Done >= Count;

        /// <summary>The next point to fill, on the map; false for one that isn't needed (it's passed over).</summary>
        public bool Next(out double a, out double b)
        {
            int g = 0, i = Done;
            while (i >= N[g] * N[g]) { i -= N[g] * N[g]; g++; }
            a = At(i % N[g], N[g], Reach[g]); b = At(i / N[g], N[g], Reach[g]);
            if (g > 0 || a * a + b * b < Edge * Edge) return true;
            H[Done++] = 0; return false;
        }
        public void Put(double h) => H[Done++] = (float)h;
        /// <summary>The rest of them, in a hurry: only every <paramref name="step"/>th is asked for, those between worked out from them.</summary>
        public void Hurry(Func<double, double, double> ask, int step)
        {
            int from = 0;
            for (int g = 0; g < Grids; g++)
            {
                int n = N[g]; double reach = Reach[g];
                if (Done >= from + n * n) { from += n * n; continue; }
                var rows = new Dictionary<int, double[]>();
                double[] Row(int j)
                {
                    if (rows.TryGetValue(j, out double[] r)) return r;
                    r = new double[(n - 1) / step + 2];
                    for (int i = 0; i < r.Length; i++)
                    {
                        double a = At(Math.Min(i * step, n - 1), n, reach), b = At(Math.Min(j * step, n - 1), n, reach);
                        r[i] = g > 0 || a * a + b * b < Edge * Edge * 1.1 ? ask(a, b) : 0;
                    }
                    return rows[j] = r;
                }
                while (Done < from + n * n)
                {
                    int i = (Done - from) % n, j = (Done - from) / n; double[] r = Row(j / step), s = Row(j / step + 1);
                    double x = (i % step) / (double)step, y = (j % step) / (double)step;
                    Put((r[i / step] * (1 - x) + r[i / step + 1] * x) * (1 - y) + (s[i / step] * (1 - x) + s[i / step + 1] * x) * y);
                }
                from += n * n;
            }
        }
        public void Fill(float[] h) { Array.Copy(h, H, Count); Done = Count; }

        /// <summary>Its lowest and highest ground (m).</summary>
        public void Range(out double low, out double high)
        {
            low = high = 0; foreach (float h in H) { if (h < low) low = h; if (h > high) high = h; }
        }

        static double At(int i, int n, double reach) => (i / (n - 1.0) * 2 - 1) * reach;

        public double Height(double a, double b)
        {
            double m = Math.Max(Math.Abs(a), Math.Abs(b)), h = 0, left = 1;
            // (the finest there is here, going over to the next near its edge)
            for (int g = Grids - 1, from = Count; g >= 0; g--)
            {
                from -= N[g] * N[g];
                double k = g == 0 ? 0 : (m - Reach[g] * 0.75) / (Reach[g] * 0.2);
                if (k >= 1) continue;
                k = k <= 0 ? 0 : k * k * (3 - 2 * k);
                h += left * (1 - k) * Read(from, N[g], Reach[g], a, b); left *= k;
                if (left <= 0) break;
            }
            return h;
        }

        // (a smooth curve through the points: Catmull-Rom)
        double Read(int from, int n, double reach, double a, double b)
        {
            double x = (a / reach + 1) * 0.5 * (n - 1), y = (b / reach + 1) * 0.5 * (n - 1);
            x = Math.Max(0, Math.Min(n - 1.001, x)); y = Math.Max(0, Math.Min(n - 1.001, y));
            int i = (int)x, j = (int)y; double u = x - i, v = y - j;
            double R(int row)
            {
                int q = from + Math.Max(0, Math.Min(n - 1, row)) * n;
                return Curve(H[q + Math.Max(0, i - 1)], H[q + i], H[q + Math.Min(n - 1, i + 1)], H[q + Math.Min(n - 1, i + 2)], u);
            }
            return Curve(R(j - 1), R(j), R(j + 1), R(j + 2), v);
        }
        static double Curve(double p, double q, double r, double s, double t) =>
            q + 0.5 * t * (r - p + t * (2 * p - 5 * q + 4 * r - s + t * (3 * (q - r) + s - p)));
    }
}
