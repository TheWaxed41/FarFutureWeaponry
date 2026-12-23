using System;
using System.IO;
using System.IO.Compression;

namespace FarFutureWeaponry.Core
{
    /// <summary>
    /// The Kraken's model as models/Kraken/game.py wrote it: its limbs (which <see cref="KrakenSwim"/> moves) and its one mesh.
    /// Lengths are in Krakens: 1 is 6,000 km, the tip of its body to the ends of its arms.
    /// </summary>
    public sealed class KrakenModel
    {
        public sealed class Limb
        {
            public int Kind;                    // 0 arm, 1 tentacle, 2 tendril
            public V3 Base, Out, Side;
            public double Length, Spread, Curl, Hug, Opens, Stir;
            public readonly double[] Wave = new double[8];      // two waves: how big, how many, where they start, which way
        }
        public const int Arm = 0, Tentacle = 1, Tendril = 2;
        public Limb[] Limbs; public int Nodes, Corners, Numbers;
        public float[] Data;                    // each corner's numbers: all the firsts, all the seconds ...
        public int[][] Parts;                   // the triangles: its flesh, what's inside it, its eyes, the glow round them

        public static KrakenModel Read(byte[] file)
        {
            const string Head = "FFWKRAK1";
            if (file.Length < 16) throw new InvalidDataException("not the Kraken");
            for (int i = 0; i < Head.Length; i++) if (file[i] != Head[i]) throw new InvalidDataException("not the Kraken");
            byte[] raw;
            using (var z = new DeflateStream(new MemoryStream(file, Head.Length, file.Length - Head.Length), CompressionMode.Decompress))
            using (var all = new MemoryStream()) { z.CopyTo(all); raw = all.ToArray(); }
            var m = new KrakenModel();
            using (var r = new BinaryReader(new MemoryStream(raw)))
            {
                int limbs = r.ReadInt32(); m.Nodes = r.ReadInt32(); m.Corners = r.ReadInt32(); m.Numbers = r.ReadInt32();
                m.Parts = new int[4][]; for (int i = 0; i < 4; i++) m.Parts[i] = new int[r.ReadInt32()];
                m.Limbs = new Limb[limbs];
                for (int i = 0; i < limbs; i++)
                {
                    var l = new Limb { Kind = r.ReadInt32() };
                    l.Base = new V3(r.ReadDouble(), r.ReadDouble(), r.ReadDouble()); l.Out = new V3(r.ReadDouble(), r.ReadDouble(), r.ReadDouble());
                    l.Side = V3.Cross(new V3(0, 0, 1), l.Out);
                    l.Length = r.ReadDouble(); l.Spread = r.ReadDouble(); l.Curl = r.ReadDouble(); l.Hug = r.ReadDouble();
                    for (int k = 0; k < 8; k++) l.Wave[k] = r.ReadDouble();
                    l.Opens = l.Kind == Arm ? 1.05 : l.Kind == Tentacle ? 0.35 : 0.30; l.Stir = l.Kind == Arm ? 0.45 : 1;
                    m.Limbs[i] = l;
                }
                m.Data = new float[m.Corners * m.Numbers];
                Buffer.BlockCopy(raw, (int)r.BaseStream.Position, m.Data, 0, m.Data.Length * 4); r.BaseStream.Position += m.Data.Length * 4L;
                foreach (int[] p in m.Parts) { Buffer.BlockCopy(raw, (int)r.BaseStream.Position, p, 0, p.Length * 4); r.BaseStream.Position += p.Length * 4L; }
            }
            return m;
        }
    }

    /// <summary>
    /// How the Kraken swims: the same sums as models/Kraken/swim.py, whose clip the user approved (keep the two alike: the tests
    /// compare them). It goes in bursts: its arms spread and its mantle fills; they snap shut, it empties and shoots ahead; it
    /// glides, everything streaming behind. Its tentacles and tendrils are ropes in still water, held by muscle near the root.
    /// Its arms are all muscle: each stretch turns towards where it should be, and what happens further up runs on down to the
    /// tip a moment later. Worked out 30 times a second, away from the game's own thread.
    /// </summary>
    public sealed class KrakenSwim
    {
        public const int PerSecond = 30, Sub = 4, Fine = 8;
        public const double Burst = 2.8;            // s from stroke to stroke
        const double Tip = 0.46, Collar = 0.075, Neck = 0.055, Loose = 7, Most = 0.45, Sharp = 0.42, Pass = 17;
        const int Mid = 15;

        /// <summary>One moment, ready to draw. The limbs' points and sides are in its own frame (it swims towards +Z).</summary>
        public sealed class Shape
        {
            public double Time; public V3 At, X, Y, Z;          // (where it is, and its three axes, in its path's frame)
            public float[] Points, Sides;                       // (x, y, z of each limb's points in turn)
            public float Breath, BendX, BendY, Beat, Heart, Pulse;
        }

        readonly KrakenModel model; readonly int L, N;
        readonly Func<double, V3> way;
        /// <summary>When (its own time) it begins to wake: before, it's folded up and drifting. Then it takes this long.</summary>
        public double Wakes = double.NegativeInfinity, Waking = 1.4;

        /// <summary>How far from the middle of its way any of it may be, at a moment of its own time (null: anywhere).</summary>
        public Func<double, double> Within;

        double t, s, bx, by; V3 p, ex, ey, ez;
        readonly V3[] x, old, next, want, mine;             // (limb by limb)
        readonly double[] seg, hold; readonly V3[] d, go;   // (d, go: the arms' only)
        readonly int[] arms;
        // what never changes along each limb: worked out once
        readonly double[][] lean0, curl, amp0, amp1, arg0, arg1, open; readonly double[] quick, swept, end, more;
        readonly V3[] fine;

        public double Time => t;
        /// <summary>How far along its way it is.</summary>
        public double Along => s;

        static double Clamp(double v) => v < 0 ? 0 : v > 1 ? 1 : v;
        static double Smooth(double v) { v = Clamp(v); return v * v * (3 - 2 * v); }
        static V3 Unit(V3 v) { double l = v.Length + 1e-12; return new V3(v.X / l, v.Y / l, v.Z / l); }

        public KrakenSwim(KrakenModel m, Func<double, V3> way, double start, double along)
        {
            model = m; this.way = way; L = m.Limbs.Length; N = m.Nodes;
            x = new V3[L * N]; old = new V3[L * N]; next = new V3[L * N]; want = new V3[L * N]; mine = new V3[L * N]; seg = new double[L * N]; hold = new double[L * N];
            arms = Array.FindAll(System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Range(0, L)), i => m.Limbs[i].Kind == KrakenModel.Arm);
            d = new V3[arms.Length * (N - 1)]; go = new V3[arms.Length * (N - 1 - Mid)];
            int n = (N - 1) * Fine + 1; fine = new V3[n];
            lean0 = new double[L][]; curl = new double[L][]; amp0 = new double[L][]; amp1 = new double[L][]; arg0 = new double[L][]; arg1 = new double[L][]; open = new double[L][];
            for (int i = 0; i < L; i++)
            {
                KrakenModel.Limb l = m.Limbs[i]; lean0[i] = new double[n]; curl[i] = new double[n]; amp0[i] = new double[n]; amp1[i] = new double[n]; arg0[i] = new double[n]; arg1[i] = new double[n]; open[i] = new double[n];
                for (int k = 0; k < n; k++)
                {
                    double u = (double)k / (n - 1), h = (u - 0.42) / 0.22, c = Clamp((u - 0.72) / 0.28), up = Math.Pow(u, 0.7);
                    lean0[i][k] = l.Spread * Math.Exp(-u / 0.16) - l.Hug * Math.Exp(-h * h); curl[i][k] = c * c;
                    amp0[i][k] = l.Wave[0] * up; amp1[i][k] = l.Wave[4] * up; arg0[i][k] = l.Wave[1] * u * 2 * Math.PI + l.Wave[2]; arg1[i][k] = l.Wave[5] * u * 2 * Math.PI + l.Wave[6];
                    open[i][k] = l.Opens * Math.Exp(-(u / 0.52) * (u / 0.52));
                }
                double root = l.Kind == 0 ? 0.30 : l.Kind == 1 ? 0.20 : 0.16, tip = l.Kind == 0 ? 0.020 : l.Kind == 1 ? 0.006 : 0.0022;
                for (int k = 0; k < N; k++) hold[i * N + k] = tip + (root - tip) * Math.Exp(-(double)k / (N - 1) / (l.Kind == 0 ? 0.26 : 0.09));
            }
            quick = new double[N - 1]; swept = new double[N - 1]; end = new double[N - 1]; more = new double[N - 1];
            for (int k = 0; k < N - 1; k++)
            {
                double u = (k + 1.0) / (N - 1);
                quick[k] = 6 + 23 * Math.Exp(-u / 0.28) + 10 * Smooth((u - 0.5) / 0.3); swept[k] = 0.55 * Smooth(u / 0.9); end[k] = Smooth((u - 0.52) / 0.26);
            }
            int g = N - 2 - Mid; for (int k = 0; k < g; k++) more[k] = 0.6 + 0.9 * k / (g - 1);
            for (int i = 0; i < L; i++)         // (how long each stretch is: from its shape at rest)
            {
                Pose(i, false, new V3(0, 0, 0));
                for (int k = 1; k < N; k++) seg[i * N + k - 1] = (mine[i * N + k] - mine[i * N + k - 1]).Length;
            }
            t = start; s = along; Frame(s, out p, out ex, out ey, out ez); Poses();
            for (int i = 0; i < x.Length; i++) old[i] = x[i] = ToWay(mine[i]);
            for (int a = 0; a < arms.Length; a++)
            {
                for (int k = 0; k < N - 1; k++) d[a * (N - 1) + k] = Unit(x[arms[a] * N + k + 1] - x[arms[a] * N + k]);
                for (int k = 0; k < N - 1 - Mid; k++) go[a * (N - 1 - Mid) + k] = d[a * (N - 1) + Mid];
            }
        }

        // ---- Its bursts ----

        double Awake(double at) => double.IsNegativeInfinity(Wakes) ? 1 : Smooth((at - Wakes) / Waking);
        static double Part(double at) { double c = at / Burst % 1.0; return c < 0 ? c + 1 : c; }
        /// <summary>How far its arms are spread: 1 wide, -1 shut. They open slowly and shut in about a quarter of a second.</summary>
        public double Opened(double at)
        {
            double c = Part(at), o = c < 0.10 ? 1 - 2 * Smooth(c / 0.10) : -1 + 2 * Smooth((c - 0.10) / 0.86);
            return -1 + (o + 1) * Awake(at);
        }
        static readonly double Before = Math.Exp(-(1.0 - 0.06) * Burst / 1.15);
        /// <summary>How fast it goes (Krakens a second) once awake.</summary>
        public static double Pace(double at) { double c = Part(at); return 0.26 + 1.05 * (c < 0.06 ? c / 0.06 * (1 - Before) + Before : Math.Exp(-(c - 0.06) * Burst / 1.15)); }
        /// <summary>Its speed on the whole.</summary>
        public static readonly double Drift = Mean();
        static double Mean() { double q = 0; for (int i = 0; i < 4000; i++) q += Pace((i + 0.5) / 4000 * Burst); return q / 4000; }
        double Speed(double at) => Pace(at) * (0.35 + 0.65 * Awake(at));
        double Breath(double at) { double o = Opened(at); return o > 0 ? 0.10 * o : 0.085 * o; }

        // ---- Where it is ----

        V3 ToWay(V3 v) => p + ex * v.X + ey * v.Y + ez * v.Z;
        void Frame(double at, out V3 here, out V3 fx, out V3 fy, out V3 fz)
        {
            here = way(at); fz = Unit(way(at + 0.03) - way(at - 0.03)); V3 o = Unit(new V3(here.X, here.Y, here.Z * 0.4));
            fx = Unit(o - fz * V3.Dot(o, fz)); fy = V3.Cross(fz, fx);
        }

        // ---- The shape its muscles hold it to ----

        void Pose(int i, bool moving, V3 shift)
        {
            KrakenModel.Limb l = model.Limbs[i]; int n = fine.Length; double du = 1.0 / (n - 1), step = l.Length / (n - 1) / 2;
            double r0 = moving ? t * (0.7 + 0.35 * l.Wave[1]) * l.Stir : 0, r1 = moving ? t * (0.7 + 0.35 * l.Wave[5]) * l.Stir : 0;
            double c0 = Math.Cos(l.Wave[3]), s0 = Math.Sin(l.Wave[3]), c1 = Math.Cos(l.Wave[7]), s1 = Math.Sin(l.Wave[7]);
            double curls = moving ? l.Curl + (l.Curl < 0 ? -0.36 : 0.36) * Opened(t - 0.42 * 0.9) : l.Curl;
            V3 at = l.Base + shift, was = default;
            for (int k = 0; k < n; k++)
            {
                double w0 = amp0[i][k] * Math.Sin(arg0[i][k] - r0), w1 = amp1[i][k] * Math.Sin(arg1[i][k] - r1);
                double lean = lean0[i][k] + curls * curl[i][k] + w0 * c0 + w1 * c1, turn = w0 * s0 + w1 * s1;
                if (moving) { double o = Opened(t - 0.42 * k * du); lean += (0.775 * o + 0.225 * o * o) * open[i][k]; }
                double cl = Math.Cos(lean); V3 v = new V3(0, 0, -cl * Math.Cos(turn)) + l.Out * Math.Sin(lean) + l.Side * (cl * Math.Sin(turn));
                if (k > 0) at += (v + was) * step;
                was = v;
                if (k % Fine == 0) mine[i * N + k / Fine] = at;
            }
        }
        void Poses()
        {
            double breath = Breath(t);
            for (int i = 0; i < L; i++)
            {
                V3 b = model.Limbs[i].Base; double on = Smooth((b.Z - Collar + 0.02) / 0.10) * Smooth((Tip + 0.02 - b.Z) / 0.16), k = breath * on, far = Math.Max(b.Z - Neck, 0); far *= far;
                Pose(i, true, new V3(b.X * k + bx * 0.35 * far, b.Y * k + by * 0.35 * far, 0));
            }
        }

        // ---- One thirtieth of a second ----

        static V3 Turned(V3 v, V3 a, V3 b)      // v, turned as a would be to point along b
        {
            V3 w = V3.Cross(a, b), q = V3.Cross(w, v); return v + q + V3.Cross(w, q) * (1 / Math.Max(1 + V3.Dot(a, b), 0.05));
        }
        static V3 About(V3 v, V3 w)             // v, turned by w
        {
            double n = w.Length; V3 k = w * (1 / (n + 1e-9)); double c = Math.Cos(n);
            return v * c + V3.Cross(k, v) * Math.Sin(n) + k * (V3.Dot(k, v) * (1 - c));
        }

        public void Step()
        {
            const double dt = 1.0 / PerSecond / Sub; double pass = 1 - Math.Exp(-Pass * dt);
            Frame(s, out p, out ex, out ey, out ez); Poses();
            int M = N - 1; var m = new V3[M]; var to = new V3[M]; var tmp = new V3[M];
            for (int sub = 0; sub < Sub; sub++)
            {
                t += dt; double v = Speed(t); s += v * dt; Frame(s, out p, out ex, out ey, out ez);
                V3 k1 = Unit(way(s + 0.13) - way(s + 0.07)), k0 = Unit(way(s - 0.07) - way(s - 0.13)), turn = (k1 - k0) * (1 / 0.2);
                double ease = Math.Min(1, dt * 3); bx += (V3.Dot(turn, ex) - bx) * ease; by += (V3.Dot(turn, ey) - by) * ease;
                double most = Within == null ? 1e9 : Within(t);
                // the ropes
                for (int i = 0; i < x.Length; i++) { want[i] = ToWay(mine[i]); V3 q = x[i] + (x[i] - old[i]) * 0.905; old[i] = x[i]; next[i] = q + (want[i] - q) * hold[i]; }
                for (int i = 0; i < L; i++)
                {
                    if (model.Limbs[i].Kind == KrakenModel.Arm) continue;
                    int o = i * N; V3 before = next[o];
                    for (int k = 1; k < M; k++) { V3 q = next[o + k]; next[o + k] = q + ((before + next[o + k + 1]) * 0.5 - q) * 0.10; before = q; }
                    x[o] = want[o];
                    for (int k = 1; k < N; k++) { V3 q = next[o + k] - x[o + k - 1]; x[o + k] = Held(x[o + k - 1], q, seg[o + k - 1], most); }
                }
                // the arms
                for (int a = 0; a < arms.Length; a++)
                {
                    int o = arms[a] * N, D = a * M, G = N - 1 - Mid, g = a * G;
                    for (int k = 0; k < M; k++) m[k] = Unit(want[o + k + 1] - want[o + k]);
                    go[g] = d[D + Mid];
                    for (int k = 1; k < G; k++) go[g + k] = Unit(go[g + k] + (go[g + k - 1] - go[g + k]) * pass);
                    V3 lag = default;
                    for (int k = 0; k < M; k++)
                    {
                        V3 q = Unit(m[k] - ez * (v * swept[k]));
                        if (k > Mid)            // (how far this stretch lags the one before, many times over, eased off towards the most)
                        {
                            V3 g0 = go[g + k - Mid - 1], g1 = go[g + k - Mid], w = V3.Cross(g0, g1); double n = w.Length;
                            lag += w * (Most * more[k - Mid - 1] * Math.Tanh(Loose * Math.Atan2(n, V3.Dot(g0, g1)) / Most) / (n + 1e-9));
                        }
                        to[k] = Unit(q + (About(Turned(m[k], m[Mid], d[D + Mid]), lag) - q) * end[k]);
                    }
                    Ease(to, tmp);
                    for (int k = 0; k < M; k++) tmp[k] = Unit(d[D + k] + (to[k] - d[D + k]) * (1 - Math.Exp(-quick[k] * dt)));
                    x[o] = want[o];
                    for (int k = 0; k < M; k++) { x[o + k + 1] = Held(x[o + k], tmp[k], seg[o + k], most); d[D + k] = most > 1e8 ? tmp[k] : Unit(x[o + k + 1] - x[o + k]); }
                }
            }
        }

        // The next point of a limb, so far on that way; no further from the middle than it may be: turned along the edge instead.
        static V3 Held(V3 a, V3 way, double far, double most)
        {
            V3 q = a + way * (far / (way.Length + 1e-12));
            for (int i = 0; i < 6; i++)
            {
                double r = q.Length; if (r <= most) break;
                V3 w = q * (most / r * 0.999) - a; q = a + w * (far / (w.Length + 1e-12));
            }
            return q;
        }

        // The same arm, its bends spread along it, and none too sharp.
        static void Ease(V3[] q, V3[] tmp)
        {
            int M = q.Length;
            for (int r = 0; r < 6; r++)
            {
                tmp[0] = Unit(q[0]);
                for (int k = 1; k < M - 1; k++) tmp[k] = Unit(q[k] + (q[k - 1] + q[k + 1]) * 0.5);
                tmp[M - 1] = Unit(q[M - 1] * 1.5 + q[M - 2] * 0.5);
                Array.Copy(tmp, q, M);
            }
            V3 last = q[0];
            for (int k = 1; k < M; k++)
            {
                V3 w = V3.Cross(tmp[k - 1], tmp[k]); double n = w.Length, a = Math.Atan2(n, V3.Dot(tmp[k - 1], tmp[k])); w = w * (1 / (n + 1e-9));
                if (k > 1) w = Turned(w, tmp[k - 1], last);
                last = Unit(About(last, w * (Sharp * Math.Tanh(a / Sharp)))); q[k] = last;
            }
        }

        // ---- To draw ----

        /// <summary>This moment, put into <paramref name="into"/>.</summary>
        public Shape Now(Shape into = null)
        {
            Shape h = into ?? new Shape(); if (h.Points == null) { h.Points = new float[L * N * 3]; h.Sides = new float[L * N * 3]; }
            h.Time = t; h.At = p; h.X = ex; h.Y = ey; h.Z = ez; h.Breath = (float)Breath(t); h.BendX = (float)(bx * 0.35); h.BendY = (float)(by * 0.35);
            h.Beat = (float)(t * 3 % (2 * Math.PI * 10)); double c = Part(t), awake = Awake(t); h.Pulse = (float)(c * 2.6 - 0.15); c = (c - 0.05) / 0.07; h.Heart = (float)(0.22 * Math.Exp(-c * c) * awake);
            var q = new V3[N];
            for (int i = 0; i < L; i++)
            {
                for (int k = 0; k < N; k++) { V3 v = x[i * N + k] - p; q[k] = new V3(V3.Dot(v, ex), V3.Dot(v, ey), V3.Dot(v, ez)); Put(h.Points, i * N + k, q[k]); }
                // (a side, carried along it without twist)
                V3 a = default, was = default, across = -model.Limbs[i].Side;
                for (int k = 0; k < N; k++)
                {
                    V3 dir = Unit(k == 0 ? q[1] - q[0] : k == N - 1 ? q[k] - q[k - 1] : q[k + 1] - q[k - 1]);
                    a = k == 0 ? Unit(V3.Cross(Unit(across - dir * V3.Dot(across, dir)), dir)) : Turned(a, was, dir);
                    a = Unit(a - dir * V3.Dot(a, dir)); was = dir; Put(h.Sides, i * N + k, a);
                }
            }
            return h;
        }
        static void Put(float[] f, int i, V3 v) { f[i * 3] = (float)v.X; f[i * 3 + 1] = (float)v.Y; f[i * 3 + 2] = (float)v.Z; }
    }

    /// <summary>What the Kraken does once Jool has burst. Its own time runs from the burst (s); lengths in Krakens.</summary>
    public static class KrakenShow
    {
        /// <summary>How long it is (m), against Jool's radius: the same.</summary>
        public const double Length = 6e6;
        static double Smooth(double x) { x = Math.Max(0, Math.Min(1, x)); return x * x * (3 - 2 * x); }

        /// <summary>The way it swam in the clip.</summary>
        public static V3 ClipWay(double s)
        {
            double a = s / 1.42, r = 1.42 + 0.16 * Math.Sin(1.7 * a + 0.4), z = 0.34 * Math.Sin(a + 0.6) + 0.12 * Math.Sin(2.3 * a);
            return new V3(r * Math.Cos(a), r * Math.Sin(a), z);
        }
        /// <summary>Round the core: close in at first, curled round it; then out into wide loops, no two alike.</summary>
        public static V3 Way(double s)
        {
            V3 c = ClipWay(s); double a = s / 1.42, k = (0.27 + 0.73 * Smooth(s / 4.6)) * (1 + 0.07 * Math.Sin(0.61 * a) * Smooth(s / 8)), tilt = 0.42 * Math.Sin(0.43 * a) * Smooth(s / 8);
            double y = c.Y * k, z = c.Z * k; return new V3(c.X * k, y * Math.Cos(tilt) - z * Math.Sin(tilt), y * Math.Sin(tilt) + z * Math.Cos(tilt));
        }

        const double First = 4.2;                   // s: its first stroke
        const double Wakes = -KrakenSwim.Burst / 2;
        /// <summary>Curled up inside where Jool's air was (its edge: 1.033) till it strikes off; then free.</summary>
        public const double Curled = 0.97;
        static double Within(double own) => own < 0 ? Curled : own > 4 ? 1e9 : Curled + 0.75 * own * own;
        // How far it has gone by then: as KrakenSwim adds it up.
        static double Gone(double t)
        {
            double own = Own(t), whole = Math.Max(0, Math.Floor(own / KrakenSwim.Burst) - 1), upTo = own - whole * KrakenSwim.Burst, sum = whole * KrakenSwim.Burst * KrakenSwim.Drift;
            double from = Own(0), step = (upTo - from) / Math.Max(1, Math.Ceiling(Math.Abs(upTo - from) * 240));
            for (double a = from + step / 2; step > 0 ? a < upTo : step < 0 && a > upTo; a += step) sum += step * KrakenSwim.Pace(a) * (0.35 + 0.65 * Smooth((a - Wakes) / 1.4));
            return sum;
        }
        /// <summary>Its swimming, as it is this long (s) after the burst.</summary>
        public static KrakenSwim Start(KrakenModel m, double t)
        {
            const double Lead = 5; double from = t - Lead;
            var k = new KrakenSwim(m, Way, Own(from), Gone(from)) { Wakes = Wakes, Within = Within };
            for (int i = 0; i < Lead * KrakenSwim.PerSecond; i++) k.Step();
            return k;
        }
        /// <summary>From the time after the burst to its own (a stroke at every whole number of bursts).</summary>
        public static double Own(double t) => t - First;

        /// <summary>How much of its light shows (0: a dark shape in the gas).</summary>
        public static double Light(double t) => Smooth((t - 1.6) / 3.0);
        /// <summary>How much of it is there at all: it comes out of the flash.</summary>
        public static double There(double t) => Smooth((t - 0.5) / 1.2);
        /// <summary>Its eyes: first of all.</summary>
        public static double Eyes(double t) => Smooth((t - 0.9) / 0.9);

        // ---- Close to a ship ----

        /// <summary>From how near (Krakens) it's felt, and how hard it can push (m/s²).</summary>
        public const double Reach = 1.0, PushMost = 15;
        /// <summary>How much it's felt, this near to any of it (0-1).</summary>
        public static double Felt(double near) => Math.Pow(Math.Max(0, Math.Min(1, 1.15 * (1 - near / Reach))), 1.3);
        /// <summary>How hard its stroke is just now (0-1): what it pushes with, on top of its passing.</summary>
        public static double Stroke(double own) => Math.Max(0, Math.Min(1, (KrakenSwim.Pace(own) - 0.26) / 1.05));
    }
}
