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
        public static double Of(double mu, double radius) => Escapes * Math.Sqrt(2 * mu / radius);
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
