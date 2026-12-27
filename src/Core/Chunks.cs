using System;

namespace FarFutureWeaponry.Core
{
    /// <summary>
    /// The pieces a planet breaks into, besides the one KSP's own body becomes. Every piece is named (planet)-0(number):
    /// on the map, in the save and for its files. Kerbin's: 01 round the KSC (Kerbin's own body), and these.
    /// </summary>
    public sealed class ChunkPiece
    {
        public string Planet; public int Number;
        public double Mass;              // of the planet's (and of its volume: the same rock)
        public double From, Round;       // rad: how far its middle is from the first piece's, and which way round
        public double Leaves, Kick;      // m/s: how fast it's flung out, and what's left of that on the orbit it ends on
        public double Out;               // rad: the way it's flung, from the first piece's way, in the plane of its middle's
        public double Day;               // s, once broken off
        public string Name => NameOf(Planet, Number);

        /// <summary>The planet a piece is of ("Mun-01": Mun).</summary>
        public static string PlanetOf(string piece) { int i = piece.LastIndexOf("-0", StringComparison.Ordinal); return i > 0 ? piece.Substring(0, i) : piece; }
        public static string NameOf(string planet, int number) => planet + "-" + number.ToString("00");

        /// <summary>Kerbin's other two: with the KSC's tenth, 70% of it; the rest is the debris. Set apart so that none
        /// overlaps another.</summary>
        public static readonly ChunkPiece[] Kerbin =
        {
            new ChunkPiece { Planet = "Kerbin", Number = 2, Mass = 0.40, From = 2.02, Round = 0.45, Out = 2 * Math.PI / 3, Leaves = 30000, Kick = 3000, Day = 31000 },
            new ChunkPiece { Planet = "Kerbin", Number = 3, Mass = 0.20, From = 1.70, Round = 0.45 + Math.PI, Out = 2 * Math.PI / 3, Leaves = 30000, Kick = 3000, Day = 17500 },
        };

        /// <summary>Its shape, given the first piece's and the planet's radius (m).</summary>
        public ChunkField Field(ChunkField first)
        {
            var u = new double[3]; var v = new double[3]; var c = new double[3];
            first.Axes(u, v, c);
            double s = Math.Sin(From), k = Math.Cos(From), cr = Math.Cos(Round), sr = Math.Sin(Round);
            return new ChunkField(first.Radius, k * c[0] + s * (cr * u[0] + sr * v[0]), k * c[1] + s * (cr * u[1] + sr * v[1]), k * c[2] + s * (cr * u[2] + sr * v[2]),
                                  Mass, (uint)(20261221 + 977 * Number), true);
        }
    }

    /// <summary>How a piece is flung out: from its kick up to full speed in <see cref="Ease"/> seconds, at that until it's clear of the debris, then slowing to its kick.</summary>
    public static class ChunkLaunch
    {
        public const double Fast = 100, Slow = 200, Ease = 3;      // s till it starts slowing, then slowing; and getting going, at first

        /// <summary>How far ahead (m) of the orbit its kick gives it from where the planet blew it is, this long (s) after.</summary>
        public static double Lead(double t, double leaves, double kick)
        {
            if (t <= 0) return 0;
            double extra = leaves - kick;
            // (speed: 3u² - 2u³ of it)
            if (t < Ease) { double e = t / Ease; return extra * Ease * (e * e * e - e * e * e * e / 2); }
            if (t < Fast) return extra * (t - Ease / 2);
            double u = Math.Min(1, (t - Fast) / Slow);
            return extra * (Fast - Ease / 2 + Slow * (u - u * u * u + u * u * u * u / 2));     // (speed: 1 - 3u² + 2u³)
        }
    }

    /// <summary>How fast a planet's pieces are flung, and where to: as fast as its debris (Kerbin's 30 km/s: a big planet's faster,
    /// a small moon's slower), slowing to a drift onto orbits of their own. A moon's stay round its planet.</summary>
    public static class ChunkOrbits
    {
        /// <summary>The fastest, and the drift it slows to (m/s); <paramref name="orbiting"/>: how fast the body goes round its parent.</summary>
        public static void Speeds(double mu, double radius, double orbiting, bool moon, out double leaves, out double kick)
        {
            leaves = 0.97 * DebrisSpeed.Of(mu, radius);
            kick = Math.Min(0.1 * leaves, (moon ? 0.12 : 0.3) * orbiting);
        }

        /// <summary>Slows them till the orbit one ends on never goes nearer its parent than <paramref name="least"/> (m), nor further than
        /// <paramref name="most"/>, and it doesn't fly closer than that on the way.</summary>
        public static bool Fit(V3 pos, V3 vel, V3 way, double muParent, double least, double most, ref double leaves, ref double kick)
        {
            for (int i = 0; i < 60; i++)
            {
                double lead = ChunkLaunch.Lead(1e9, leaves, kick);
                V3 p = pos + way * lead, v = vel + way * kick;
                double along = Math.Max(0, Math.Min(lead, -V3.Dot(pos, way))), near = (pos + way * along).Length;
                Ends(p, v, muParent, out double low, out double high);
                if (near >= least && low >= least && high > 0 && high <= most) return true;
                leaves *= 0.85; kick *= 0.75;
            }
            return false;
        }

        /// <summary>An orbit's nearest and furthest (m) from what it's round; furthest below 0 if it never comes back.</summary>
        public static void Ends(V3 p, V3 v, double mu, out double low, out double high)
        {
            double r = p.Length, e = V3.Dot(v, v) / 2 - mu / r, h = V3.Cross(p, v).Length;
            double ecc = Math.Sqrt(Math.Max(0, 1 + 2 * e * h * h / (mu * mu))), l = h * h / mu;
            low = l / (1 + ecc); high = ecc < 1 ? l / (1 - ecc) : -1;
        }
    }

    /// <summary>Asteroids left round a destroyed body.</summary>
    public static class DebrisAsteroids
    {
        public const int Most = 50;
        /// <summary>How many: a few for a small moon, 15 for Kerbin, up to 50.</summary>
        public static int Count(double radius) => Math.Min(Most, 3 + (int)Math.Round(12 * Math.Max(0, radius) / 600000));
    }

    /// <summary>How fast a destroyed planet's debris flies: straight out and never slowing (there's no air to slow it), each
    /// bit at its own speed. The beam gives it far more than it takes to pull the planet apart, the same share of that
    /// for every body: so its speed goes with the speed it takes to escape it, whatever its size.</summary>
    public static class DebrisSpeed
    {
        /// <summary>Of its escape speed: 80 times the energy to escape. Kerbin: 31 km/s.</summary>
        public const double Escapes = 9;
        public static double Of(double mu, double radius) => Math.Max(Escapes * Math.Sqrt(2 * mu / radius), radius / 90);     // (a comet has next to no gravity: it'd take minutes)
        /// <summary>How long (s) it takes to go the body's own radius: Kerbin 19 s.</summary>
        public static double Time(double mu, double radius) => radius / Of(mu, radius);
        /// <summary>How far the haze is out (m): with the debris at first, then drifting on out to <paramref name="soi"/>.</summary>
        public static double Haze(double mu, double radius, double soi, double t, double whole)
        {
            double u = Math.Max(0, Math.Min(1, t / whole));
            return Math.Min(radius + Of(mu, radius) * Math.Max(0, t), radius * 3.5 + Math.Max(0, soi - radius * 3.5) * Math.Sqrt(u));
        }
    }

    /// <summary>How far the gravity of bodies set loose near each other reaches.</summary>
    public static class LooseReach
    {
        /// <summary>One's share of the way to another: never more than all of it between the two, more for the heavier.</summary>
        public static double Share(double mass, double other, double apart)
        {
            double a = Math.Pow(mass, 0.4), b = Math.Pow(other, 0.4);
            return apart * a / (a + b) * 0.98;
        }
    }
}
