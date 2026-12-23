using System;

namespace FarFutureWeaponry.Core
{
    /// <summary>A planet destroyed by a bomb (a beam accumulator going off on it), not by the beam: when it is, and how its look
    /// goes from the bomb to the moment the planet blows.</summary>
    public static class BombBurst
    {
        /// <summary>How near the ground (m) it must go off; on a gas giant, how far up (m, over its sea level).</summary>
        public const double GroundWithin = 1000, GasBelow = 10000;

        /// <summary>What an accumulator must hold (power x seconds) to destroy a body that takes this much power.</summary>
        public static double Needs(double power) => power * BeamStore.BlastSeconds;

        /// <summary>Whether it goes off where it can: over the ground (or the sea), or in a gas giant's air.</summary>
        public static bool Placed(bool gas, double altitude, double ground) => gas ? altitude < GasBelow : altitude - ground <= GroundWithin;

        static double Clamp(double x) => Math.Max(0, Math.Min(1, x));

        /// <summary>The flash where it went off, life s after (1, then gone in two seconds or so).</summary>
        public static double Flash(double life) => life < 0 ? 0 : Math.Exp(-Math.Max(0, life - 0.15) / 0.55);

        // ---- A rocky body ----

        /// <summary>The crater's radius (rad, round the body): thrown out in the first few seconds, then creeping.</summary>
        public static double Crater(double life) => life <= 0 ? 0 : 0.21 * (1 - Math.Exp(-life / 1.5)) + 0.004 * life;
        /// <summary>And its depth (body radii).</summary>
        public static double CraterDepth(double life) => 0.30 * Crater(life);
        /// <summary>The blast's front running over the ground: how far round (rad), and how bright.</summary>
        public static double Front(double life) => Math.Max(0, life) * 0.62;
        public static double FrontBright(double life) => life <= 0 ? 0 : Math.Exp(-life / 1.7) * Clamp(life / 0.1);

        // ---- A gas giant ----

        /// <summary>How far out from where it went off (body radii) the air it threw out has come.</summary>
        public static double Plume(double life) => life <= 0 ? 0 : 0.05 + 1.0 * (1 - Math.Exp(-life / 6));
        /// <summary>How hot that is still (0-1).</summary>
        public static double PlumeHeat(double life) => Math.Exp(-Math.Max(0, life) / 7);
        /// <summary>The ragged place it was torn out of: how wide (rad).</summary>
        public static double Wound(double life) => life <= 0 ? 0 : 0.34 * (1 - Math.Exp(-life / 2.5));
    }
}
