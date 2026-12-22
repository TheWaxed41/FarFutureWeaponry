using System;

namespace FarFutureWeaponry.Core
{
    /// <summary>
    /// The pieces a planet breaks into, besides the one KSP's own body becomes. Every piece is named (planet)x0(number):
    /// on the map, in the save and for its files. Kerbin's: x01 round the KSC (Kerbin's own body), and these.
    /// </summary>
    public sealed class ChunkPiece
    {
        public string Planet; public int Number;
        public double Mass;              // of the planet's (and of its volume: the same rock)
        public double From, Round;       // rad: how far its middle is from the first piece's, and which way round
        public double Leaves, Kick;      // m/s: how fast it's flung out, and what's left of that on the orbit it ends on
        public double Day;               // s, once broken off
        public string Name => NameOf(Planet, Number);

        public static string NameOf(string planet, int number) => planet + "x" + number.ToString("00");

        /// <summary>Kerbin's other two: with the KSC's tenth, 70% of it; the rest is the debris. Set apart so that none
        /// overlaps another.</summary>
        public static readonly ChunkPiece[] Kerbin =
        {
            new ChunkPiece { Planet = "Kerbin", Number = 2, Mass = 0.40, From = 2.02, Round = 0.45, Leaves = 20000, Kick = 1500, Day = 31000 },
            new ChunkPiece { Planet = "Kerbin", Number = 3, Mass = 0.20, From = 1.70, Round = 0.45 + Math.PI, Leaves = 25000, Kick = 2200, Day = 17500 },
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

    /// <summary>How a piece is flung out: at full speed until it's clear of the debris, then slowing to its kick.</summary>
    public static class ChunkLaunch
    {
        public const double Fast = 100, Slow = 200;      // s at full speed, then slowing

        /// <summary>How far ahead (m) of the orbit its kick gives it from where the planet blew it is, this long (s) after.</summary>
        public static double Lead(double t, double leaves, double kick)
        {
            if (t <= 0) return 0;
            double extra = leaves - kick;
            if (t < Fast) return extra * t;
            double u = Math.Min(1, (t - Fast) / Slow);
            return extra * (Fast + Slow * (u - u * u * u + u * u * u * u / 2));     // (speed: 1 - 3u² + 2u³)
        }
    }

    /// <summary>Asteroids left round a destroyed body.</summary>
    public static class DebrisAsteroids
    {
        public const int Most = 50;
        /// <summary>How many: a few for a small moon, 15 for Kerbin, up to 50.</summary>
        public static int Count(double radius) => Math.Min(Most, 3 + (int)Math.Round(12 * Math.Max(0, radius) / 600000));
    }
}
