using System;

namespace FarFutureWeaponry.Core
{
    /// <summary>Where a ship taken over by the Living Flesh heads for.</summary>
    public enum FleshGoal { Ocean, Pole, Ground }

    /// <summary>The Living Flesh's plans: where to fly to, and the geometry for finding it.</summary>
    public static class Flesh
    {
        /// <summary>Icy worlds with no sea, whose poles the flesh makes for (stock names).</summary>
        static readonly string[] Icy = { "Duna", "Vall", "Eeloo", "Minmus" };

        /// <summary>The nearest water: the sea where there is one, an icy world's pole, else just the ground.</summary>
        public static FleshGoal GoalFor(string body, bool hasOcean)
        {
            if (hasOcean) return FleshGoal.Ocean;
            foreach (string b in Icy) if (string.Equals(b, body, StringComparison.OrdinalIgnoreCase)) return FleshGoal.Pole;
            return FleshGoal.Ground;
        }

        /// <summary>
        /// The point reached going <paramref name="angle"/> radians round a sphere from (lat, lon) on a bearing (degrees,
        /// clockwise from north). Degrees in and out.
        /// </summary>
        public static void Destination(double latDeg, double lonDeg, double bearingDeg, double angle, out double lat2Deg, out double lon2Deg)
        {
            double d2r = Math.PI / 180;
            double lat = latDeg * d2r, lon = lonDeg * d2r, b = bearingDeg * d2r;
            double lat2 = Math.Asin(Math.Sin(lat) * Math.Cos(angle) + Math.Cos(lat) * Math.Sin(angle) * Math.Cos(b));
            double lon2 = lon + Math.Atan2(Math.Sin(b) * Math.Sin(angle) * Math.Cos(lat), Math.Cos(angle) - Math.Sin(lat) * Math.Sin(lat2));
            lat2Deg = lat2 / d2r;
            lon2Deg = ((lon2 / d2r + 540) % 360) - 180;
        }

        /// <summary>The angle (radians) between two points on a sphere (haversine).</summary>
        public static double Angle(double lat1Deg, double lon1Deg, double lat2Deg, double lon2Deg)
        {
            double d2r = Math.PI / 180;
            double dLat = (lat2Deg - lat1Deg) * d2r, dLon = (lon2Deg - lon1Deg) * d2r;
            double a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) + Math.Cos(lat1Deg * d2r) * Math.Cos(lat2Deg * d2r) * Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
            return 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(Math.Max(0, 1 - a)));
        }

        /// <summary>
        /// The nearest point that passes <paramref name="isWater"/>, searched in rings round (lat, lon): ring radii grow
        /// from <paramref name="firstMetres"/> by half each time out to <paramref name="maxMetres"/>, with
        /// <paramref name="bearings"/> samples each. False if none.
        /// </summary>
        public static bool NearestWater(double lat, double lon, double radius, Func<double, double, bool> isWater,
                                        out double wLat, out double wLon, double firstMetres = 2000, double maxMetres = 2.5e6, int bearings = 32)
        {
            wLat = lat; wLon = lon;
            if (isWater(lat, lon)) return true;
            for (double r = firstMetres; r <= maxMetres; r *= 1.5)
            {
                double best = double.MaxValue; bool found = false;
                for (int i = 0; i < bearings; i++)
                {
                    Destination(lat, lon, i * 360.0 / bearings, r / radius, out double la, out double lo);
                    if (!isWater(la, lo)) continue;
                    double d = Angle(lat, lon, la, lo);
                    if (d < best) { best = d; wLat = la; wLon = lo; found = true; }
                }
                if (found) return true;
            }
            return false;
        }
    }
}
