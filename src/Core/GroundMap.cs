using System;

namespace FarFutureWeaponry.Core
{
    /// <summary>
    /// Kerbin's own ground round the KSC, kept as heights above sea level on <see cref="ChunkField"/>'s map: three
    /// grids: over all of what's left, round the KSC, and close in on it. Filled in a point at a time (KSP can only be asked on its main
    /// thread, and slowly), then read back smoothly.
    /// </summary>
    public sealed class GroundMap
    {
        const int Grids = 3;
        static readonly int[] N = { 640, 300, 260 };                           // (points a side: 1.5 km, 220 m and 35 m apart)
        static readonly double[] Reach = { ChunkField.MapReach, 0.055, 0.0075 };  // (radii on the map)
        public const double Edge = 0.74;                                       // (nothing's left past it)
        public static readonly int Count = N[0] * N[0] + N[1] * N[1] + N[2] * N[2];
        public readonly float[] H = new float[Count];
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
        public void Fill(float[] h) { Array.Copy(h, H, Count); Done = Count; }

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
