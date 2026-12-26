using System;

namespace FarFutureWeaponry.Core
{
    /// <summary>
    /// The crater a blast that doesn't destroy its planet leaves in the ground: a bowl with a flat floor (and a peak in the middle
    /// of a big one), a raised rim, and burnt ground round it, breaking up into rays. The same every time from the same numbers, so
    /// only where it is and how big need keeping. Places are in metres along the ground from its middle.
    /// <para>By the sea it can't be dug below it: water would fill it (KSP's sea is everywhere the ground's lower). On land its
    /// floor stops just over sea level, its rim standing round it; on the sea floor it's dug the deeper the deeper the water.</para>
    /// </summary>
    public sealed class CraterShape
    {
        public readonly double Radius, Depth, Rim, Reach, Burnt;    // m: to its rim; its depth and rim; how far any of it goes, and how far it's burnt
        readonly bool sea; readonly double off, peak;

        public const double Floor = 5;          // m over the sea: a crater on land goes no lower

        /// <param name="mark">how far its mark reaches (m: 8 fireballs)</param>
        /// <param name="body">its planet's radius (m)</param>
        public CraterShape(double mark, double body, bool sea, uint seed)
        {
            this.sea = sea; off = seed % 9973 * 0.731;
            Radius = Math.Min(0.145 * mark, 0.30 * body);
            double d = 0.4 * Radius;            // (small ones a fifth as deep as they're wide; big ones much flatter)
            Depth = Math.Min(d / (1 + d / 2600), 0.08 * body) * Smooth(60, 160, Radius);
            Rim = 0.22 * Depth; peak = Radius > 3000 && body > 100000 ? 0.28 * Depth : 0;
            Burnt = Math.Min(0.95 * mark, 1.1 * body); Reach = Math.Max(Burnt, 2.6 * Radius);
        }

        /// <summary>How far it moves ground this high (m over the sea, or the planet's level) here (m; up).</summary>
        public double Up(double x, double y, double ground)
        {
            double r = Math.Sqrt(x * x + y * y), ux = r > 1e-6 ? x / r : 1, uy = r > 1e-6 ? y / r : 0;
            double way = Noise(ux * 2.3 + off, uy * 2.3) - 0.5, small = Noise(ux * 9 + off, uy * 9 + 31) - 0.5;
            double q = r / (Radius * (1 + 0.14 * way + 0.05 * small));
            if (q >= 2.6) return 0;
            double lumps = Noise(x / Radius * 6 + off, y / Radius * 6) - 0.5;
            double dig = q < 1 ? Depth * (1 - Smooth(0.42, 1, q)) * (1 - 0.10 * lumps) - peak * Smooth(0.20, 0, q + 0.10 * lumps) : 0;
            double rim = q < 1 ? Smooth(0.74, 1, q) : Smooth(2.6, 1, q); if (q >= 1) rim *= rim * rim;
            double k = 1;
            // (all of the bowl shallower, by how far down it may go here: it keeps its shape)
            if (sea) k = Math.Min(1, (ground >= 0 ? Math.Max(0, ground - Floor) : Depth * Math.Min(1, -ground / 400)) / (1.1 * Depth + 1e-9));
            // (on low ground most of what's to be seen is its rim: all of that; in shallow water less, not to stand out of it)
            double wet = sea ? Smooth(0, -80, ground) : 0;
            return Rim * (1 - 0.5 * wet * (1 - k)) * rim * (1 + 0.5 * small + 0.5 * lumps * Smooth(1, 1.35, q)) - dig * k;
        }

        /// <summary>How burnt the ground is here (0-1), and how light it is where it is (0-1).</summary>
        public double Scorch(double x, double y, out double grey)
        {
            double r = Math.Sqrt(x * x + y * y), k = r / Burnt; grey = 0.08;
            if (k >= 1) return 0;
            double ux = r > 1e-6 ? x / r : 1, uy = r > 1e-6 ? y / r : 0;
            double lump = Fbm(x / Burnt * 7 + off, y / Burnt * 7) - 0.5, grain = Fbm(x / Burnt * 60, y / Burnt * 60 + off) - 0.5;
            double ray = 0.6 * Noise(ux * 7 + off, uy * 7 + r / Burnt) + 0.4 * Noise(ux * 23, uy * 23 + off + 2 * r / Burnt);
            double rays = Math.Max(0, (ray - 0.52) * 4) * (1 - k) * 1.4, all = Smooth(0.62 + 0.5 * lump, 0.26 + 0.4 * lump, k + 0.12 * grain);
            double q = r / Radius, rim = Smooth(0.75, 1, q) * Smooth(1.6, 1.05, q);
            grey = Math.Max(0.03, 0.075 + 0.06 * (1 - all) + 0.06 * lump + 0.07 * grain + 0.12 * rim - 0.02 * Smooth(0.8, 0.4, q));
            return Math.Min(1, all + rays * (0.8 + grain)) * Smooth(1, 0.8, k) * 0.96;
        }

        static double Smooth(double from, double to, double v) { double k = Math.Max(0, Math.Min(1, (v - from) / (to - from))); return k * k * (3 - 2 * k); }
        static double Hash(int x, int y) { unchecked { uint h = (uint)x * 374761393u + (uint)y * 668265263u; h = (h ^ (h >> 13)) * 1274126177u; return ((h ^ (h >> 16)) & 0xffffff) / 16777216.0; } }
        static double Noise(double x, double y)
        {
            int i = (int)Math.Floor(x), j = (int)Math.Floor(y); double u = x - i, v = y - j; u = u * u * (3 - 2 * u); v = v * v * (3 - 2 * v);
            double a = Hash(i, j), b = Hash(i + 1, j), c = Hash(i, j + 1), d = Hash(i + 1, j + 1);
            return a + (b - a) * u + (c - a) * v + (a - b - c + d) * u * v;
        }
        static double Fbm(double x, double y) => (Noise(x, y) + 0.5 * Noise(x * 2.03 + 17, y * 2.03) + 0.25 * Noise(x * 4.1, y * 4.1 + 9)) / 1.75;
    }

    /// <summary>What lies about on a planet's piece: how much of each kind, how big, and where it doesn't.</summary>
    public sealed class ScatterKind
    {
        public string Name; public string[] Models;            // (near to far)
        public double PerKm2, Least, Most;                     // (its scale)
        public float Range; public float[] To;                 // m: how far off it's drawn, and each model but the last
        public bool Tree, Fallen; public double Clear;         // m round it with nothing built

        const string M = "Parallax_StockScatterTextures/Models/";
        static string[] Mun(string n) => new[] { M + "Mun/" + n, M + "Mun/" + n + "2", M + "Mun/" + n + "3" };
        static string[] Lods(string n) => new[] { M + n + "lod0", M + n + "lod1", M + n + "lod2" };
        static readonly string[] oak = { M + "Kerbin/oakTrunkLOD0", M + "Kerbin/oakTrunkLOD1" }, pine = { M + "Kerbin/pinetrunk0", M + "Kerbin/pinetrunk1" };

        // (the Mun's are patches of rock some 150 m across at a scale of 1; its big ones and the trunks are one each)
        public static readonly ScatterKind[] All =
        {
            new ScatterKind { Name = "pebbles", Models = Mun("clusterofsmalls"), PerKm2 = 2200, Least = 0.03, Most = 0.065, Range = 240, To = new[] { 30f, 80f }, Clear = 7 },
            new ScatterKind { Name = "stones", Models = Mun("clustermed"), PerKm2 = 380, Least = 0.06, Most = 0.15, Range = 800, To = new[] { 60f, 200f }, Clear = 11 },
            new ScatterKind { Name = "boulders", Models = Lods("Mun/large5"), PerKm2 = 110, Least = 0.12, Most = 0.6, Range = 2200, To = new[] { 90f, 350f }, Clear = 6 },
            new ScatterKind { Name = "slabs", Models = Lods("Mun/large1"), PerKm2 = 14, Least = 0.25, Most = 0.9, Range = 2800, To = new[] { 120f, 450f }, Clear = 12 },
            new ScatterKind { Name = "burnt oaks", Models = oak, PerKm2 = 90, Least = 0.55, Most = 1.3, Range = 2800, To = new[] { 160f }, Tree = true, Clear = 6 },
            new ScatterKind { Name = "burnt pines", Models = pine, PerKm2 = 120, Least = 1.2, Most = 3.2, Range = 2800, To = new[] { 160f }, Tree = true, Clear = 4 },
            new ScatterKind { Name = "fallen trunks", Models = pine, PerKm2 = 60, Least = 1.0, Most = 2.4, Range = 1200, To = new[] { 160f }, Tree = true, Fallen = true, Clear = 14 },
        };

        /// <summary>How many of it on this much ground (m²), a share of one now and then.</summary>
        public int Count(double area, double thick, double chance) => (int)Math.Floor(PerKm2 * area / 1e6 * Math.Max(0, thick) + chance);

        /// <summary>How thick the trees stand, from the noise there (0-1): woods with open ground between.</summary>
        public static double Woods(double noise) { double k = Math.Max(0, Math.Min(1, (noise - 0.44) / 0.18)); return 0.06 + 1.5 * k * k * (3 - 2 * k); }

        /// <summary>How big it's drawn this far off (of its range): it shrinks away at the end of it, so none pops.</summary>
        public static float Shows(float far) => far <= 0.85f ? 1 : far >= 1 ? 0 : (1 - far) / 0.15f;
    }
}
