using System;
using System.Collections.Generic;

namespace FarFutureWeaponry.Core
{
    /// <summary>
    /// How each stock planet and moon, and each of Outer Planets Mod's and Minor Planets Expansion's, but Kerbin (<see cref="ChunkPiece.Kerbin"/>) and the gas giants breaks: how many pieces, their
    /// share of it, and what it's made of.
    /// <para>By size: large (Eve) into four, 30%, 20%, 20% and 15%; medium into three, 40%, 20% and 10%; small into two, 50%
    /// and 30%. The rest is the debris.</para>
    /// <para>The pieces' middles are evenly spaced round the planet (<see cref="Ways"/>), and that's the way each is flung. The
    /// planet is split between them by flat planes, each piece's side as big as its share, a thin gap left along them: so none
    /// overlaps another and they fit together. Then each is broken round its own edge till it's its share.</para>
    /// </summary>
    public sealed class ChunkPlan
    {
        public readonly string Planet;
        public readonly double[] Shares;
        public readonly bool Ice, Sea;          // ice in its layers, over rock; it had a sea (its beds a little darker)
        public readonly double[] Rock;          // its bare rock's colour (r, g, b; white: the grey it's drawn with)
        public readonly bool Stock;             // (else another mod's: there only with that)
        /// <summary>For the lumps (Minor Planets Expansion's smallest are mostly hills): how big it is on average, and its highest ground, in
        /// what KSP has as its radius. Its pieces, and all that's drawn as it goes, are as big for it as this.</summary>
        public readonly double Girth, Tall;
        readonly uint seed;
        ChunkPlan(string planet, uint number, double[] shares, double r, double g, double b, bool ice = false, bool sea = false, double girth = 1, double tall = 1)
        { Girth = girth; Tall = tall; Planet = planet; Shares = shares; Rock = new[] { r, g, b }; Ice = ice; Sea = sea; Stock = number < 15; seed = 20261222 + 7919 * number; }

        static readonly double[] Large = { 0.30, 0.20, 0.20, 0.15 }, Medium = { 0.40, 0.20, 0.10 }, Small = { 0.50, 0.30 };

        /// <summary>(In an order that mustn't change: new ones go at the end.)</summary>
        public static readonly ChunkPlan[] All =
        {
            new ChunkPlan("Moho", 1, Small, 1.00, 0.76, 0.60),
            new ChunkPlan("Eve", 2, Large, 0.86, 0.68, 1.00, sea: true),
            new ChunkPlan("Gilly", 3, Small, 1.00, 0.86, 0.72),
            new ChunkPlan("Mun", 4, Small, 1.00, 0.99, 0.97),
            new ChunkPlan("Minmus", 5, Small, 0.84, 1.00, 0.92, ice: true),
            new ChunkPlan("Duna", 6, Medium, 1.00, 0.66, 0.50),
            new ChunkPlan("Ike", 7, Small, 1.00, 0.98, 0.96),
            new ChunkPlan("Dres", 8, Small, 1.00, 0.95, 0.89),
            new ChunkPlan("Laythe", 9, Medium, 1.00, 0.93, 0.80, sea: true),
            new ChunkPlan("Vall", 10, Medium, 0.84, 0.94, 1.00, ice: true),
            new ChunkPlan("Tylo", 11, Medium, 1.00, 0.95, 0.88),
            new ChunkPlan("Bop", 12, Small, 1.00, 0.87, 0.76),
            new ChunkPlan("Pol", 13, Small, 1.00, 0.94, 0.70),
            new ChunkPlan("Eeloo", 14, Small, 0.93, 0.96, 1.00, ice: true),
            // Outer Planets Mod's
            new ChunkPlan("Plock", 15, Small, 1.00, 0.86, 0.72, ice: true),
            new ChunkPlan("Karen", 27, Small, 1.00, 0.84, 0.66),
            new ChunkPlan("Hale", 17, Small, 1.00, 0.93, 0.86, ice: true),
            new ChunkPlan("Ovok", 18, Small, 0.93, 0.94, 1.00, ice: true),
            new ChunkPlan("Slate", 19, Medium, 1.00, 0.86, 0.72),
            new ChunkPlan("Tekto", 20, Small, 0.90, 0.84, 0.62, ice: true, sea: true),
            new ChunkPlan("Polta", 21, Small, 0.84, 0.95, 0.86, ice: true),
            new ChunkPlan("Priax", 22, Small, 0.98, 0.96, 0.90),
            new ChunkPlan("Wal", 23, Medium, 1.00, 0.86, 0.66),
            new ChunkPlan("Tal", 24, Small, 1.00, 0.92, 0.80),
            new ChunkPlan("Thatmo", 25, Small, 0.82, 0.98, 0.95, ice: true),
            new ChunkPlan("Nissee", 26, Small, 1.00, 0.90, 0.74),
            // Minor Planets Expansion's (sizes measured from its height maps)
            new ChunkPlan("Vant", 28, Small, 1.00, 0.98, 0.86, girth: 1.19, tall: 1.32),
            new ChunkPlan("Zore", 29, Small, 1.00, 0.80, 0.68, girth: 1.30, tall: 1.55),
            new ChunkPlan("Edas", 30, Small, 1.00, 0.97, 0.91, girth: 2.06, tall: 3.65),
            new ChunkPlan("Soden", 31, Small, 0.98, 0.94, 1.00, ice: true, tall: 1.10),
            new ChunkPlan("Lon", 32, Small, 1.00, 0.97, 0.84, ice: true, girth: 1.14, tall: 1.58),
            new ChunkPlan("Havous", 33, Small, 0.87, 1.00, 0.98, ice: true, girth: 1.36, tall: 1.62),
            new ChunkPlan("Kal", 34, Small, 0.94, 0.98, 1.00, ice: true, tall: 1.22),
            new ChunkPlan("KiKi", 35, Small, 1.00, 0.84, 0.82, girth: 2.24, tall: 4.10),
            new ChunkPlan("Mracksis", 36, Small, 1.00, 0.72, 0.54, ice: true, tall: 1.10),
            new ChunkPlan("Flake", 37, Small, 0.87, 0.98, 1.00, ice: true, tall: 1.20),
            new ChunkPlan("Ervo", 38, Small, 1.00, 0.96, 0.91, ice: true, sea: true, tall: 1.05),
            new ChunkPlan("Archae", 39, Small, 1.00, 0.96, 1.00, ice: true, tall: 1.09),
            new ChunkPlan("LintMikey", 40, Small, 1.00, 0.86, 0.76, ice: true, girth: 2.75, tall: 4.50),
            new ChunkPlan("Geito", 41, Small, 0.97, 0.97, 1.00, ice: true, girth: 1.35, tall: 1.75),
            new ChunkPlan("Crokslev", 42, Small, 1.00, 0.78, 0.74, tall: 1.14),
        };
        static readonly Dictionary<string, ChunkPlan> byName = Index();
        static Dictionary<string, ChunkPlan> Index() { var d = new Dictionary<string, ChunkPlan>(); foreach (ChunkPlan p in All) d[p.Planet] = p; return d; }
        public static ChunkPlan Of(string planet) => planet != null && byName.TryGetValue(planet, out ChunkPlan p) ? p : null;

        /// <summary>A body's size on average (m), from its radius as KSP has it: the same, but for a lump.</summary>
        public static double Size(string planet, double radius) => radius * (Of(planet)?.Girth ?? 1);
        /// <summary>How far from its middle (m) its highest ground is, as far as that's known (at least its radius).</summary>
        public static double Top(string planet, double radius) => radius * (Of(planet)?.Tall ?? 1);

        /// <summary>Its pieces, 01 the biggest.</summary>
        public ChunkPiece[] Pieces()
        {
            var o = new ChunkPiece[Shares.Length];
            for (int i = 0; i < o.Length; i++) o[i] = new ChunkPiece { Planet = Planet, Number = i + 1, Mass = Shares[i], Day = 14000 + 40000 * Shares[i] };
            return o;
        }

        /// <summary>The way each piece's middle is from the planet's (unit; its terrain's frame): evenly spaced all round.</summary>
        public double[][] Ways()
        {
            var rnd = new Random((int)seed);
            // any way up: three axes square to each other
            double z = 1.6 * rnd.NextDouble() - 0.8, a = 2 * Math.PI * rnd.NextDouble(), s = Math.Sqrt(1 - z * z), t = 2 * Math.PI * rnd.NextDouble();
            double[] c = { s * Math.Cos(a), z, s * Math.Sin(a) }, u = { -Math.Sin(a), 0, Math.Cos(a) };
            double[] v = { c[1] * u[2] - c[2] * u[1], c[2] * u[0] - c[0] * u[2], c[0] * u[1] - c[1] * u[0] };
            int n = Shares.Length;
            double[] Way(double off, double round)
            {
                double k = Math.Cos(off), x = Math.Sin(off) * Math.Cos(t + round), y = Math.Sin(off) * Math.Sin(t + round);
                return new[] { c[0] * k + u[0] * x + v[0] * y, c[1] * k + u[1] * x + v[1] * y, c[2] * k + u[2] * x + v[2] * y };
            }
            var o = new double[n][];
            o[0] = c;
            for (int i = 1; i < n; i++) o[i] = n == 2 ? Way(Math.PI, 0) : n == 3 ? Way(2 * Math.PI / 3, Math.PI * (i - 1)) : Way(Math.Acos(-1.0 / 3), 2 * Math.PI / 3 * (i - 1));
            return o;
        }

        const double Gap = 0.022;       // (radii: either side of the planes between them, so that their broken faces don't touch)

        /// <summary>Their shapes, given its radius as KSP has it. (Slow, a tenth of a second or so: in the background.)</summary>
        public ChunkField[] Fields(double radius)
        {
            radius *= Girth;
            int n = Shares.Length; double[][] ways = Ways();
            double all = 0; foreach (double s in Shares) all += s;
            // where the planes between them are: moved till each has its share of the whole planet
            var push = new double[n];
            double[][] Sides(int i, double gap)
            {
                var o = new double[n - 1][];
                for (int j = 0, k = 0; j < n; j++)
                {
                    if (j == i) continue;
                    double x = ways[j][0] - ways[i][0], y = ways[j][1] - ways[i][1], z = ways[j][2] - ways[i][2], l = Math.Sqrt(x * x + y * y + z * z);
                    o[k++] = new[] { x / l, y / l, z / l, push[i] - push[j] - gap };
                }
                return o;
            }
            for (int step = 0; step < 60; step++)
            {
                var more = new double[n];
                for (int i = 0; i < n; i++) more[i] = 0.35 * (Shares[i] / all - ChunkField.Within(Sides(i, 0)));
                for (int i = 0; i < n; i++) push[i] += more[i];
            }
            var f = new ChunkField[n];
            for (int i = 0; i < n; i++) f[i] = new ChunkField(radius, ways[i], Shares[i], seed + 977 * (uint)(i + 1), Sides(i, Gap), Girth > 1 ? Tall / Girth : 1) { Dry = !Sea };
            return f;
        }
    }
}
