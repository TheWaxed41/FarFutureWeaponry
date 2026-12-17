using System;

namespace FarFutureWeaponry.Core
{
    /// <summary>
    /// The PA-35 Stone Burner's column of light (1.6.0): its shape, how it grows and fades, and who is inside it.
    /// Heights are along the column's axis (the local vertical where it went off), from -H below to +H above.
    /// </summary>
    public static class StoneBurner
    {
        public const double GrowSeconds = 1.2, HoldUntil = 25, FadeUntil = 45;     // (1.9.1: fading 10 s sooner than 1.6.2's)
        /// <summary>The flash sphere outlasts the column a little; the faint halo lingers on after it.</summary>
        public const double FlashHold = 25, FlashGone = 48, HaloHold = 48, HaloGone = 64;

        /// <summary>(1.9.3) How much of the screen glare reaches a camera d metres from the light: falling off fast, gone at
        /// GlareRange (about 73% at 2 km, 42% at 5 km, 13% at 10 km).</summary>
        public const double GlareRange = 20000;
        public static double Glare(double d) { double k = Math.Max(0, 1 - Math.Max(0, d) / GlareRange); return k * k * k; }

        /// <summary>The flash sphere's strength t s after it went off (holds, then fades to nothing at FlashGone).</summary>
        public static double Flash(double t) => t < 0 ? 0 : t <= FlashHold ? 1 : Math.Max(0, 1 - (t - FlashHold) / (FlashGone - FlashHold));

        /// <summary>The halo's strength: up over 1.5 s, held until HaloHold, gone by HaloGone.</summary>
        public static double Halo(double t) => t <= 0 ? 0 : Math.Min(1, t / 1.5) * (t <= HaloHold ? 1 : Math.Max(0, 1 - (t - HaloHold) / (HaloGone - HaloHold)));

        /// <summary>How far up (and down) the column reaches t seconds after it went off: out to full height in GrowSeconds, easing in.</summary>
        public static double Reach(double t, double height)
        {
            if (t <= 0) return 0;
            double k = Math.Min(1, t / GrowSeconds);
            return height * (1 - (1 - k) * (1 - k));
        }

        /// <summary>Its strength over time: full until HoldUntil, then fading to nothing at FadeUntil.</summary>
        public static double Strength(double t)
        {
            if (t < 0 || t >= FadeUntil) return 0;
            if (t <= HoldUntil) return 1;
            double k = (t - HoldUntil) / (FadeUntil - HoldUntil);
            return (1 - k) * (1 - k);
        }

        /// <summary>The column's radius at fraction f (0 at the blast, 1 at either end) of its full height: tapering to
        /// 30% at the ends, and narrowing a little more as it fades.</summary>
        public static double RadiusAt(double f, double radius, double strength)
        {
            f = Math.Min(1, Math.Abs(f));
            return radius * (1 - 0.7 * f * f) * (0.6 + 0.4 * strength);
        }

        /// <summary>Its brightness at fraction f of its height: full near the blast, fading out towards the ends.</summary>
        public static double FadeAt(double f)
        {
            f = Math.Min(1, Math.Abs(f));
            return Math.Pow(1 - f, 1.5);
        }

        /// <summary>Whether a point h metres along the axis and r metres off it is inside the column t seconds after it
        /// went off (it destroys what it holds only while it's at full strength or still fading).</summary>
        public static bool Inside(double h, double r, double t, double height, double radius)
        {
            double s = Strength(t);
            if (s <= 0.05) return false;
            double reach = Reach(t, height);
            if (Math.Abs(h) > reach) return false;
            return r <= RadiusAt(h / height, radius, s);
        }

        /// <summary>Should it go off at this height above the ground? (Set to 0: only on impact.)</summary>
        public static bool AtAltitude(double radarAltitude, double setAltitude, double verticalSpeed) =>
            setAltitude > 0 && radarAltitude <= setAltitude && verticalSpeed <= 0;

        /// <summary>Acceleration (m/s², along -velocity) from the drogue for a speed, terminal speed at sea level, gravity
        /// and air density ratio (rho / rho at sea level); capped so the opening doesn't snap it.</summary>
        public static double ChuteDecel(double speed, double terminalSeaLevel, double g, double densityRatio, double cap)
        {
            if (speed <= 0 || densityRatio <= 0 || terminalSeaLevel <= 0) return 0;
            double a = g * densityRatio * (speed / terminalSeaLevel) * (speed / terminalSeaLevel);
            return Math.Min(cap, a);
        }
    }
}
