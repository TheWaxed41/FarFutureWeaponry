namespace FarFutureWeaponry.Core
{
    /// <summary>The Orbital Kinetic Rods' blast: the kinetic energy of their virtual mass, in kg of TNT.</summary>
    public static class Kinetics
    {
        public const double JoulesPerKgTnt = 4.184e6;

        /// <summary>
        /// kg of TNT for a rod of virtualTons hitting at speed (m/s, relative to what it hits); none below minSpeed
        /// (a hard cut-off: it buries itself as a dud).
        /// </summary>
        public static double RodTntKg(double virtualTons, double speed, double minSpeed)
        {
            if (speed < minSpeed || virtualTons <= 0) return 0;
            return 0.5 * virtualTons * 1000 * speed * speed / JoulesPerKgTnt;
        }
    }
}
