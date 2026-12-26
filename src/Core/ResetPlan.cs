using System;
using System.Collections.Generic;

namespace FarFutureWeaponry.Core
{
    /// <summary>Putting a destroyed planet back: what becomes of the craft round it and at its pieces (numbers only).</summary>
    public static class ResetPlan
    {
        /// <summary>A save knows bodies by their place in KSP's list, planets' pieces last: this one's place once some of those
        /// are gone; -1 if it's one of them.</summary>
        /// <param name="own">how many bodies there are before the pieces</param>
        /// <param name="gone">for each piece that's out, in order: whether it goes</param>
        public static int Index(int was, int own, IList<bool> gone)
        {
            if (was < own) return was;
            int i = was - own, less = 0;
            if (i >= gone.Count) return -1;
            for (int j = 0; j < i; j++) if (gone[j]) less++;
            return gone[i] ? -1 : was - less;
        }

        /// <summary>An orbit that was round what was left of it misses the whole planet and its air, and stays in its reach.</summary>
        public static bool Clears(double sma, double ecc, double radius, double air, double reach) =>
            ecc >= 0 && ecc < 1 && sma > 0 && sma * (1 - ecc) > radius + air + Margin(radius) && sma * (1 + ecc) < reach * 0.9;

        static double Margin(double radius) => Math.Min(10000, radius * 0.5);

        /// <summary>Else: a round orbit this far from its middle (m), the next craft a little higher.</summary>
        public static double Parking(double radius, double air, double reach, int nth)
        {
            double low = radius + air + Margin(radius) + Math.Max(3000, 0.05 * radius), step = Math.Min(2000, radius * 0.02);
            return Math.Max(radius + air + Margin(radius) * 0.5, Math.Min(low + step * nth, reach * 0.6));
        }
    }
}
