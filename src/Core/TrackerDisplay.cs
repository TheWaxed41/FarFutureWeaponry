using System;
using System.Collections.Generic;

namespace FarFutureWeaponry.Core
{
    /// <summary>A signal on the CommNet heatmap: map position (-1..1 each way, heading up) and strength (about 1).</summary>
    public struct HeatBlob
    {
        public double U, V, Strength;
        public HeatBlob(double u, double v, double strength) { U = u; V = v; Strength = strength; }
    }

    /// <summary>A mind on the consciousness readout: bearing (degrees, - left, + right) and strength.</summary>
    public struct EegContact
    {
        public double Bearing, Strength;
        public EegContact(double bearing, double strength) { Bearing = bearing; Strength = strength; }
    }

    /// <summary>
    /// The pure maths behind the two targeting views (1.3.0): the CommNet signal heatmap (top-down, heading up, range
    /// 1 km to 500 km on a logarithmic slider) and the consciousness readout (one EEG-like trace across a 120 degree field
    /// of view, busier where a mind is).
    /// </summary>
    public static class TrackerDisplay
    {
        public const double MinRange = 1000, MaxRange = Tracking.CommNetRange;
        public const double HalfFov = 60;              // consciousness readout: 60 degrees either side of the sensor's axis

        /// <summary>The heatmap's range for a slider position 0..1 (logarithmic: 1 km .. 500 km).</summary>
        public static double RangeAt(double t)
        {
            t = Math.Max(0, Math.Min(1, t));
            return MinRange * Math.Pow(MaxRange / MinRange, t);
        }

        /// <summary>The slider position for a range (the inverse of RangeAt).</summary>
        public static double SliderOf(double range)
        {
            range = Math.Max(MinRange, Math.Min(MaxRange, range));
            return Math.Log(range / MinRange) / Math.Log(MaxRange / MinRange);
        }

        /// <summary>Map position of a craft <paramref name="right"/> and <paramref name="forward"/> metres from us (heading
        /// up: forward is +V), at the given range. False if it's outside the round map.</summary>
        public static bool MapPoint(double right, double forward, double range, out double u, out double v)
        {
            u = right / range; v = forward / range;
            return u * u + v * v <= 1;
        }

        /// <summary>Signal heat at a map point: a faint drifting background and a hot spot round every signal. 0..1.</summary>
        public static double Heat(double u, double v, IList<HeatBlob> blobs, double time)
        {
            double h = 0.06 + 0.07 * Noise(u * 4 + time * 0.15, v * 4 - time * 0.1) + 0.03 * Noise(u * 11 - time * 0.4, v * 11);
            if (blobs != null)
                for (int i = 0; i < blobs.Count; i++)
                {
                    double du = u - blobs[i].U, dv = v - blobs[i].V, d2 = du * du + dv * dv;
                    double s = blobs[i].Strength * (0.97 + 0.03 * Math.Sin(time * 5 + i));
                    h += s * (0.85 * Math.Exp(-d2 / (2 * 0.045 * 0.045)) + 0.3 * Math.Exp(-d2 / (2 * 0.16 * 0.16)));
                }
            return Math.Max(0, Math.Min(1, h));
        }

        static readonly double[] at = { 0, 0.25, 0.55, 0.8, 1 };
        static readonly double[,] c = { { 0.075, 0.08, 0.09 }, { 0.15, 0.21, 0.29 }, { 0.94, 0.64, 0.24 }, { 0.9, 0.22, 0.24 }, { 1, 0.32, 0.27 } };

        /// <summary>Heat colour (r, g, b 0..1) in the mods' palette: near-black panel, blue-grey haze, orange, red (a craft's signal).</summary>
        public static void HeatColour(double h, out double r, out double g, out double b)
        {
            h = Math.Max(0, Math.Min(1, h));
            int i = 0;
            while (i < at.Length - 2 && h > at[i + 1]) i++;
            double k = (h - at[i]) / (at[i + 1] - at[i]);
            r = c[i, 0] + (c[i + 1, 0] - c[i, 0]) * k;
            g = c[i, 1] + (c[i + 1, 1] - c[i, 1]) * k;
            b = c[i, 2] + (c[i + 1, 2] - c[i, 2]) * k;
        }

        /// <summary>How strong a mind reads: more crew a bit stronger, nearer stronger; a Kerbal out on EVA (no hull in the
        /// way) a massive spike.</summary>
        public static double ContactStrength(int crew, double distance, double range, bool eva)
        {
            double near = 1 - 0.65 * Math.Max(0, Math.Min(1, distance / range));
            if (eva) return 4.5 * near;
            return (0.55 + 0.45 * Math.Min(Math.Max(crew, 1), 8) / 8.0) * near;
        }

        /// <summary>The readout at a bearing (degrees) and time: always some fluctuating activity, with a burst of fast, large
        /// swings round each mind (about 5 degrees wide). Roughly -1..1 with nobody there; a spike goes well past.</summary>
        public static double Trace(double bearing, double time, IList<EegContact> contacts)
        {
            double a = bearing;
            double calm = 0.5 * Math.Sin(a * 0.31 + time * 7.1) + 0.3 * Math.Sin(a * 0.83 - time * 11.3) + 0.2 * Math.Sin(a * 2.3 + time * 17.0);
            calm = 0.14 * calm + 0.06 * (Noise(a * 0.9, time * 9) * 2 - 1);
            double burst = 0;
            if (contacts != null)
                for (int i = 0; i < contacts.Count; i++)
                {
                    double d = a - contacts[i].Bearing;
                    double env = contacts[i].Strength * Math.Exp(-d * d / (2 * 5.0 * 5.0));
                    double fast = 0.6 * Math.Sin(a * 1.9 + time * 23 + i * 1.7) + 0.4 * Math.Sin(a * 3.7 - time * 31 + i);
                    burst += env * fast * (0.75 + 0.25 * Noise(time * 3 + i * 5.3, d * 0.2));
                }
            return calm + burst;
        }

        /// <summary>The contact a click at this bearing picks: the strongest within <paramref name="tolerance"/> degrees, else -1.</summary>
        public static int Pick(double bearing, IList<EegContact> contacts, double tolerance = 8)
        {
            int best = -1; double score = 0;
            if (contacts == null) return -1;
            for (int i = 0; i < contacts.Count; i++)
            {
                double d = Math.Abs(bearing - contacts[i].Bearing);
                if (d > tolerance) continue;
                double s = contacts[i].Strength * (1 - d / (tolerance * 2));
                if (s > score) { score = s; best = i; }
            }
            return best;
        }

        /// <summary>Smooth value noise, 0..1.</summary>
        public static double Noise(double x, double y)
        {
            double fx = Math.Floor(x), fy = Math.Floor(y), tx = x - fx, ty = y - fy;
            int ix = (int)fx, iy = (int)fy;
            tx = tx * tx * (3 - 2 * tx); ty = ty * ty * (3 - 2 * ty);
            double a = Hash(ix, iy), b = Hash(ix + 1, iy), c = Hash(ix, iy + 1), d = Hash(ix + 1, iy + 1);
            return a + (b - a) * tx + (c - a) * ty + (a - b - c + d) * tx * ty;
        }

        static double Hash(int x, int y)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263);
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xFFFFFF) / (double)0xFFFFFF;
            }
        }
    }
}
