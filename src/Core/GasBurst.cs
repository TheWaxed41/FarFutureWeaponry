using System;

namespace FarFutureWeaponry.Core
{
    /// <summary>A gas giant (Jool) struck by the superlaser: how its look goes, from the hit to the burst, and what's left.</summary>
    public static class GasBurst
    {
        // ---- The strike: k from 0 (the hit) to 1 (it bursts) ----

        /// <summary>From when (of the way) it swells.</summary>
        public const double SwellFrom = 0.78;
        /// <summary>How much bigger it is at the end.</summary>
        public const double SwellMost = 0.10;
        const double HoleMost = 0.42;       // rad
        const double DepthMost = 0.5;       // of its radius

        static double Clamp(double x) => Math.Max(0, Math.Min(1, x));
        static double Smooth(double x) { x = Clamp(x); return x * x * (3 - 2 * x); }

        /// <summary>The hole bored in its clouds: how wide (rad, from its middle), quickly at first.</summary>
        public static double Hole(double k) => 0.012 + (HoleMost - 0.012) * (1 - Math.Exp(-2.2 * Clamp(k))) / (1 - Math.Exp(-2.2));
        /// <summary>And how deep (of its radius).</summary>
        public static double Depth(double k) => DepthMost * Smooth(0.08 + k * 1.6);
        /// <summary>How far round (rad) its glow from beneath has spread: all of it just before it swells its most.</summary>
        public static double Glow(double k) => Math.PI * 1.2 * Math.Pow(Clamp((k - 0.10) / 0.80), 1.25);
        /// <summary>How much it has swollen (of its radius).</summary>
        public static double Swell(double k) => SwellMost * Smooth((k - SwellFrom) / (1 - SwellFrom));
        /// <summary>How far on it is to being all light (0-1).</summary>
        public static double Flare(double k) => Math.Pow(Clamp((k - SwellFrom) / (1 - SwellFrom)), 1.6);

        // The rings running out through its bands, one after another.
        public const int Waves = 4;
        const double WaveSpeed = 0.55;      // rad/s: right round in under 6 s
        public static double WaveStart(int i) => 0.3 + 1.7 * i;     // s after the hit
        /// <summary>Ring <paramref name="i"/>, <paramref name="life"/> s after the hit: how far round it is (rad), how far (rad)
        /// it moves the clouds as it passes, how wide it is (rad).</summary>
        public static void Wave(int i, double life, out double at, out double push, out double width)
        {
            double t = life - WaveStart(i);
            at = Math.Max(0, t) * WaveSpeed; width = 0.09 + 0.03 * Math.Max(0, t);
            push = t <= 0 || at > Math.PI + 3 * width ? 0 : 0.07 * Clamp(t / 0.3) * Math.Exp(-at / 2.4);
        }

        // ---- The burst ----

        /// <summary>How long (s) its gas takes to go its own radius: Kerbin's debris takes 19.</summary>
        public const double Pace = 22;
        /// <summary>How long (s) its nebula lasts: a Kerbin year.</summary>
        public const double NebulaSeconds = 426 * 21600.0;
        /// <summary>Its cloud tops (of its radius).</summary>
        public const double Top = 1.012;
        /// <summary>How far out its clouds are as it bursts, swollen as it is (of its radius): the burst starts from there.</summary>
        public const double Swollen = Top * (1 + SwellMost);
        const double First = Swollen * 1.08;      // (its cloud's own edge, a little further out)
        const double Spread = 25, Drift = 15;     // (radii: out to this in the first hour, and this much further over the year)

        /// <summary>How big its cloud is (m), this long (s) after.</summary>
        public static double CloudRadius(double radius, double t)
        {
            t = Math.Max(0, t);
            return radius * (First + (Spread - First) * (1 - Math.Exp(-t / (Pace * (Spread - 1) / 1.25))) + Drift * Math.Sqrt(Clamp(t / NebulaSeconds)));
        }
        /// <summary>Its gas reaches at least this far all round (of its cloud): where its clouds were. So it never draws in.</summary>
        public static double Least(double t) => Swollen / CloudRadius(1, t);
        /// <summary>How much it's still one ball of gas, with an edge (1), not streamers (0).</summary>
        public static double Fresh(double t) => 1 - Smooth(t / 7);
        /// <summary>How bright its nebula is (0-1): all of it for most of the year, then fading.</summary>
        public static double Nebula(double t) => 1 - Smooth((t / NebulaSeconds - 0.6) / 0.4);
        /// <summary>How much of it is still streamers and rings (1), not yet the nebula (0).</summary>
        public static double Burst(double t) => 1 - Smooth((t - 240) / 1500);
        /// <summary>How hot its gas still is (1: just blown, orange; 0: green).</summary>
        public static double Heat(double t) => Math.Exp(-Math.Max(0, t) / 260);

        /// <summary>How far its orange has gone from all but its hottest gas (1: about a fifth's left): by the time the Kraken leaves.</summary>
        public static double Green(double t) => Smooth((t - 3) / 25);
        /// <summary>The white of the burst itself (1: just gone; under a second of it).</summary>
        public static double Flash(double t) => Math.Exp(-Math.Max(0, t) / 0.45);

        // ---- What's left: its core ----

        /// <summary>Of its mass (Jool's: 4 times Kerbin's), and its radius (Jool's: Kerbin's size).</summary>
        /// <summary>The colour its gas is as it's blown off (r, g, b; the brightest of them 1); null for Jool's green.</summary>
        public static float[] Tone(string body) =>
            body == "Sarnus" ? new[] { 1f, 0.74f, 0.44f } : body == "Urlum" ? new[] { 0.20f, 1f, 0.95f } : body == "Neidon" ? new[] { 0.40f, 0.30f, 1f } : null;

        public const double CoreMass = 0.05, CoreRadius = 0.1;
        /// <summary>Its pull at its surface (m/s²).</summary>
        public static double CorePull(double mu, double radius) => mu * CoreMass / (radius * CoreRadius * radius * CoreRadius);
    }
}
