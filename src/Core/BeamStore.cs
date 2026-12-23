using System;

namespace FarFutureWeaponry.Core
{
    /// <summary>The numbers a beam accumulator runs on (no Unity, so they can be tested). What it stores is beam power x
    /// seconds: a 1,000,000-power beam into it for 10 s is 10 million.</summary>
    public static class BeamStore
    {
        /// <summary>The most power its beam can come out with.</summary>
        public const double MaxOutput = 50e6;
        /// <summary>What it holds is worth a beam lasting this long (s): how strong its blast is, and whether it can destroy a planet.</summary>
        public const double BlastSeconds = 5;

        /// <summary>ElectricCharge a second to contain this much, at a rate for each million power-seconds: it keeps climbing.</summary>
        public static double Contain(double stored, double ecPerMillion) => Math.Max(0, stored) / 1e6 * ecPerMillion;

        /// <summary>How strong its containment is after dt seconds with this share (0..1) of the ElectricCharge it needs: it fails
        /// over failSeconds with none, and comes back twice as fast once it has it all.</summary>
        public static double Field(double field, double share, double dt, double failSeconds) =>
            share >= 0.999 ? Math.Min(1, field + 2 * dt / failSeconds) : Math.Max(0, field - (1 - Math.Max(0, share)) * dt / failSeconds);

        /// <summary>The power of a beam it could keep up for BlastSeconds.</summary>
        public static double Worth(double stored) => Math.Max(0, stored) / BlastSeconds;

        /// <summary>A slider's place (0..1) to an output, and back: fine steps low down, where most planets' powers are, and
        /// rounded to three figures.</summary>
        public static double FromSlider(double x)
        {
            double v = MaxOutput * Math.Pow(Math.Max(0, Math.Min(1, x)), 3);
            if (v < 1000) return 0;
            double unit = Math.Pow(10, Math.Floor(Math.Log10(v)) - 2);
            return Math.Min(MaxOutput, Math.Round(v / unit) * unit);
        }
        public static double ToSlider(double power) => Math.Pow(Math.Max(0, Math.Min(1, power / MaxOutput)), 1.0 / 3);

        /// <summary>A cracked crystal's multiplier at this time: wandering between least and most all the time, never the same way twice
        /// (seed: each crystal its own).</summary>
        public static double Wander(double least, double most, double t, double seed)
        {
            double w = 0.5 + 0.27 * Math.Sin(t * 1.31 + seed) + 0.2 * Math.Sin(t * 2.93 + seed * 2.7) + 0.13 * Math.Sin(t * 7.57 + seed * 5.1);
            return least + (most - least) * Math.Max(0, Math.Min(1, w));
        }
    }
}
