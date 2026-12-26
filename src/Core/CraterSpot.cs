using System;

namespace FarFutureWeaponry.Core
{
    /// <summary>
    /// Where a crater is on a planet's piece, whose ground isn't round: its middle on the ground there, and which way that ground
    /// faces (over about the crater's width). It's dug into the ground as that lies, so one on a broken side goes into the side.
    /// The terrain's points only move out and in from the piece's centre: so far that they come as deep under the slope.
    /// </summary>
    public sealed class CraterSpot
    {
        public readonly double X, Y, Z, High;          // its middle (m from the piece's centre), and how far that is
        public readonly double[] N, U, V;              // out of the ground, and along it

        /// <param name="high">how high (m from the centre) the ground is that way (unit)</param>
        public CraterSpot(double dx, double dy, double dz, Func<double, double, double, double> high, double radius)
        {
            double[] d = { dx, dy, dz }, a = Math.Abs(dy) < 0.9 ? new[] { 0.0, 1, 0 } : new[] { 1.0, 0, 0 };
            High = high(dx, dy, dz); X = dx * High; Y = dy * High; Z = dz * High;
            double[] p = Unit(Cross(d, a)), q = Cross(d, p);
            double e = Math.Min(0.3, 0.4 * radius / High);
            double[] At(double[] way, double by) { double[] w = Unit(new[] { dx + way[0] * by, dy + way[1] * by, dz + way[2] * by }); double h = high(w[0], w[1], w[2]); return new[] { w[0] * h, w[1] * h, w[2] * h }; }
            double[] s = Less(At(p, e), At(p, -e)), t = Less(At(q, e), At(q, -e)), n = Unit(Cross(s, t));
            if (Dot(n, d) < 0) n = new[] { -n[0], -n[1], -n[2] };
            // (never quite a cliff: its points could hardly be moved into that)
            double up = Dot(n, d); const double Least = 0.45;
            if (up < Least)
            {
                double[] flat = { n[0] - d[0] * up, n[1] - d[1] * up, n[2] - d[2] * up }; flat = Unit(flat); double c = Math.Sqrt(1 - Least * Least);
                n = new[] { flat[0] * c + d[0] * Least, flat[1] * c + d[1] * Least, flat[2] * c + d[2] * Least };
            }
            N = n; U = Unit(Cross(n, Math.Abs(n[1]) < 0.9 ? new[] { 0.0, 1, 0 } : new[] { 1.0, 0, 0 })); V = Cross(n, U);
        }

        /// <summary>Where the point this way (unit) and this high is from its middle, along the ground (as far off as it really is,
        /// so nothing far down past an edge counts as near); and how far out it goes for each metre the ground there goes up.</summary>
        public void Where(double dx, double dy, double dz, double high, out double x, out double y, out double each)
        {
            double[] r = { dx * high - X, dy * high - Y, dz * high - Z };
            double u = Dot(r, U), v = Dot(r, V), s = Math.Sqrt(u * u + v * v), far = Math.Sqrt(Dot(r, r)), k = s > 1e-9 ? far / s : 1;
            x = u * k; y = v * k; if (s <= 1e-9) x = far;
            each = 1 / Math.Max(0.45, dx * N[0] + dy * N[1] + dz * N[2]);
        }

        /// <summary>The widest angle (rad, from the piece's centre) a point this near (m) can be off.</summary>
        public double Angle(double near) => near >= High ? Math.PI : Math.Asin(near / High);

        static double Dot(double[] a, double[] b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2];
        static double[] Cross(double[] a, double[] b) => new[] { a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0] };
        static double[] Less(double[] a, double[] b) => new[] { a[0] - b[0], a[1] - b[1], a[2] - b[2] };
        static double[] Unit(double[] a) { double l = Math.Max(1e-12, Math.Sqrt(Dot(a, a))); return new[] { a[0] / l, a[1] / l, a[2] / l }; }
    }
}
