using System;

namespace FarFutureWeaponry.Core
{
    /// <summary>The hole a blast makes in a planet's air when it doesn't destroy it: how wide, and how it fills again.</summary>
    public static class AirGap
    {
        /// <summary>How far from its middle to its edge (rad): by the beam's strength (0-1), but no wider than 60 of its fireballs
        /// (m; 0: not known). Kerbin's at full strength: about 110 km.</summary>
        public static float Widest(float strength, float fireball, double radius)
        {
            double w = 0.05 + 0.13 * Math.Max(0, Math.Min(1, strength));
            if (fireball > 0) w = Math.Min(w, Math.Max(0.003, 60 * fireball / radius));
            return (float)w;
        }

        // (shut: from 0, open, to 1, all of the air back)
        static double Smooth(double x) { x = Math.Max(0, Math.Min(1, x)); return x * x * (3 - 2 * x); }
        /// <summary>How wide it still is.</summary>
        public static float Width(float shut) => (float)(1 - 0.45 * Smooth(shut));
        /// <summary>How much of the air in it is still missing: slowly at first, as it closes in, and it's all back without a jump.</summary>
        public static float Empty(float shut) => (float)(1 - Smooth(shut));
        /// <summary>How soft its edge is (of its radius).</summary>
        public static float Soft(float shut) => (float)(0.22 + 0.9 * Smooth(1.6 * shut));
    }
}
