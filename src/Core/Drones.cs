using System;

namespace FarFutureWeaponry.Core
{
    /// <summary>
    /// The G-50 / G-60 drones' maths (1.7.0): where to fly to meet a moving target, turning at a limited rate, and how
    /// fast they beep. Vectors are (x, y, z) doubles so it can be tested without Unity.
    /// </summary>
    public static class Drones
    {
        /// <summary>
        /// Time for a drone at the origin flying at <paramref name="speed"/> to meet a target at relative position
        /// <paramref name="p"/> moving at relative velocity <paramref name="v"/>; -1 if it can't catch it.
        /// </summary>
        public static double InterceptTime(double[] p, double[] v, double speed)
        {
            double a = Dot(v, v) - speed * speed, b = 2 * Dot(p, v), c = Dot(p, p);
            if (c < 1e-9) return 0;
            if (Math.Abs(a) < 1e-9) return b < 0 ? -c / b : -1;
            double d = b * b - 4 * a * c;
            if (d < 0) return -1;
            double s = Math.Sqrt(d);
            double t1 = (-b - s) / (2 * a), t2 = (-b + s) / (2 * a);
            double t = double.MaxValue;
            if (t1 > 0) t = t1;
            if (t2 > 0 && t2 < t) t = t2;
            return t == double.MaxValue ? -1 : t;
        }

        /// <summary>The point to aim at: the target's position after the intercept time (capped, so a target it can't catch
        /// is chased directly), as a position relative to the drone.</summary>
        public static double[] AimPoint(double[] p, double[] v, double speed, double maxLead = 20)
        {
            double t = InterceptTime(p, v, Math.Max(1, speed));
            if (t < 0) t = 0;
            t = Math.Min(t, maxLead);
            return new[] { p[0] + v[0] * t, p[1] + v[1] * t, p[2] + v[2] * t };
        }

        /// <summary>
        /// The drone's new velocity: its heading turned towards <paramref name="want"/> by at most
        /// <paramref name="turnDeg"/> degrees, and its speed moved towards <paramref name="topSpeed"/> by at most
        /// accel x dt.
        /// </summary>
        public static double[] Steer(double[] vel, double[] want, double topSpeed, double turnDeg, double accel, double dt)
        {
            double speed = Len(vel);
            double[] h = speed > 1e-6 ? Scale(vel, 1 / speed) : Norm(want);
            double[] w = Norm(want);
            double cos = Math.Max(-1, Math.Min(1, Dot(h, w)));
            double ang = Math.Acos(cos), max = turnDeg * Math.PI / 180 * dt;
            double[] dir;
            if (ang <= max || ang < 1e-9) dir = w;
            else
            {
                // rotate h towards w by max, in their common plane
                double[] perp = Sub(w, Scale(h, cos));
                double pl = Len(perp);
                if (pl < 1e-9) perp = Perpendicular(h); else perp = Scale(perp, 1 / pl);
                dir = Add(Scale(h, Math.Cos(max)), Scale(perp, Math.Sin(max)));
            }
            double ns = speed + Math.Max(-accel * dt, Math.Min(accel * dt, topSpeed - speed));
            return Scale(dir, ns);
        }

        /// <summary>Seconds between beeps at a distance from the target: slow far off, a near-continuous chirp close in.</summary>
        public static double BeepInterval(double distance) => Math.Max(0.07, Math.Min(1.2, distance / 1200.0));

        // ---- vector bits ----
        public static double Dot(double[] a, double[] b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2];
        public static double Len(double[] a) => Math.Sqrt(Dot(a, a));
        public static double[] Scale(double[] a, double k) => new[] { a[0] * k, a[1] * k, a[2] * k };
        public static double[] Add(double[] a, double[] b) => new[] { a[0] + b[0], a[1] + b[1], a[2] + b[2] };
        public static double[] Sub(double[] a, double[] b) => new[] { a[0] - b[0], a[1] - b[1], a[2] - b[2] };
        public static double[] Norm(double[] a) { double l = Len(a); return l > 1e-12 ? Scale(a, 1 / l) : new double[] { 0, 1, 0 }; }
        static double[] Perpendicular(double[] a) => Norm(Math.Abs(a[0]) < 0.9 ? new[] { 0, -a[2], a[1] } : new[] { a[2], 0, -a[0] });
    }
}
