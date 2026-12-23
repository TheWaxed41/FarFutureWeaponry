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
        /// <summary>How it leaves (may come later, but well before it does; null: it never does).</summary>
        public volatile KrakenRoute Route;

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

        public KrakenSwim(KrakenModel m, Func<double, V3> way, double start, double along, KrakenRoute route = null)
        {
            Route = route;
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
            KrakenRoute r = Route; double held = r == null ? double.NaN : r.Arms(at); if (!double.IsNaN(held)) return held;
            double c = Part(at), o = c < 0.10 ? 1 - 2 * Smooth(c / 0.10) : -1 + 2 * Smooth((c - 0.10) / 0.86);
            return -1 + (o + 1) * Awake(at);
        }
        static readonly double Before = Math.Exp(-(1.0 - 0.06) * Burst / 1.15);
        /// <summary>How fast it goes (Krakens a second) once awake.</summary>
        public static double Pace(double at) { double c = Part(at); return 0.26 + 1.05 * (c < 0.06 ? c / 0.06 * (1 - Before) + Before : Math.Exp(-(c - 0.06) * Burst / 1.15)); }
        /// <summary>Its speed on the whole.</summary>
        public static readonly double Drift = Mean();
        static double Mean() { double q = 0; for (int i = 0; i < 4000; i++) q += Pace((i + 0.5) / 4000 * Burst); return q / 4000; }
        double Speed(double at) => (Route?.Pace(at) ?? Pace(at)) * (0.35 + 0.65 * Awake(at));
        double Breath(double at) { double o = Opened(at); return o > 0 ? 0.10 * o : 0.085 * o; }

        // ---- Where it is ----

        V3 Way(double at) => Route?.Way(at) ?? way(at);
        V3 ToWay(V3 v) => p + ex * v.X + ey * v.Y + ez * v.Z;
        void Frame(double at, out V3 here, out V3 fx, out V3 fy, out V3 fz)
        {
            here = Way(at); fz = Unit(Way(at + 0.03) - Way(at - 0.03)); V3 o = Unit(new V3(here.X, here.Y, here.Z * 0.4));
            KrakenRoute r = Route; if (r != null && at > r.Turns) o = r.Side(at);     // (going straight away from the middle, out's no side)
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
                V3 k1 = Unit(Way(s + 0.13) - Way(s + 0.07)), k0 = Unit(Way(s - 0.07) - Way(s - 0.13)), turn = (k1 - k0) * (1 / 0.2);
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

    /// <summary>
    /// How the Kraken leaves. At the end of its second loop or so it glides one stroke long, its arms spread wide (it roars), then
    /// swims off, harder and harder, turning till it goes a given way; there it folds up and jumps. Which stroke, and how wide the
    /// turn: whichever bends least and stays clear of the core.
    /// </summary>
    public sealed class KrakenRoute
    {
        const double B = KrakenSwim.Burst, Step = 0.02, Fast = 1.45, Near = 0.8, Loops = 2, Off = 6.1;     // (Off: how far from the core it jumps)
        const int Points = 1500;                    // (the table: 30 Krakens)
        /// <summary>When (its own time) it roars and when it begins to jump; and how far along its way it leaves its loops.</summary>
        public readonly double Roars, Jumps, Turns;
        /// <summary>The way it goes in the end.</summary>
        public readonly V3 Ahead;
        /// <summary>How sharply it turns at most (radians a Kraken), and how near the core that takes it.</summary>
        public readonly double Sharpest, Nearest;
        readonly V3[] at, to, side;

        static double Smooth(double v) { v = Math.Max(0, Math.Min(1, v)); return v * v * (3 - 2 * v); }
        static V3 Unit(V3 v) => v * (1 / (v.Length + 1e-12));
        // (which way its loops go, looked up: there's no time to work it out as Jool bursts)
        static readonly V3[] heads = Heads();
        static V3[] Heads() { var h = new V3[4000]; for (int i = 0; i < h.Length; i++) h[i] = Unit(KrakenShow.Way(i * Step + 0.01) - KrakenShow.Way(i * Step - 0.01)); return h; }
        static V3 Heading(double s) { double x = Math.Max(0, Math.Min(heads.Length - 1.001, s / Step)); int i = (int)x; return Unit(heads[i] + (heads[i + 1] - heads[i]) * (x - i)); }
        /// <summary>Gets that done beforehand, away from the game's own thread.</summary>
        public static void Prepare() { new KrakenRoute(new V3(1, 0, 0)); }

        public KrakenRoute(V3 ahead)
        {
            Ahead = ahead = Unit(ahead); double best = 1e9; at = new V3[Points]; to = new V3[Points]; side = new V3[Points]; var p = new V3[Points]; var d = new V3[Points]; int strokes = 2;
            // (how far it gets from its roar to its jump, with two strokes between them or three: the same whenever it roars)
            var far = new double[4]; Roars = 8 * B;
            for (int k = 2; k <= 3; k++) { Jumps = Roars + B * (1 + k); double end = Jumps + KrakenShow.Snap - Roars; for (int i = 0; i < 600; i++) far[k] += Pace(Roars + end * (i + 0.5) / 600) * end / 600; }
            for (int n = 7; n <= 9; n++)
            {
                double gone = KrakenShow.Gone(n * B, null);
                foreach (double late in new[] { 0, 0.4, 0.8, 1.3, 1.8 })
                    foreach (double wide in new[] { 2.0, 2.6, 3.2, 3.8 })
                    {
                        double from = gone + late, sharp = 0, near = 9; V3 q = KrakenShow.Way(from), was = Heading(from);
                        for (int i = 0; i < Points; i++)
                        {
                            double s = i * Step, k = Smooth(s / wide); V3 h = Unit(k >= 1 ? ahead : Heading(from + s) * (1 - k) + ahead * k);
                            if (i > 0) { q += (h + was) * (Step / 2); sharp = Math.Max(sharp, (h - was).Length / Step); }
                            was = h; p[i] = q; d[i] = h; near = Math.Min(near, q.Length);
                        }
                        double cost = sharp + 12 * Math.Max(0, Near - near) + 0.03 * wide + 0.9 * Math.Abs(from / (1.42 * 2 * Math.PI) - Loops);
                        int took = 2; double miss = 9; for (int k = 2; k <= 3; k++) { double m = Math.Abs(p[(int)((far[k] - late) / Step)].Length - Off); if (m < miss) { miss = m; took = k; } }
                        cost += 0.35 * miss;
                        if (cost >= best) continue;
                        best = cost; strokes = took; Sharpest = sharp; Nearest = near; Roars = n * B; Turns = from; Array.Copy(p, at, Points); Array.Copy(d, to, Points);
                    }
            }
            Jumps = Roars + B * (1 + strokes);
            // (which way is up, carried along it without a twist)
            V3 w = at[0], a = new V3(w.X, w.Y, w.Z * 0.4);
            for (int i = 0; i < Points; i++) { a = Unit(a - to[i] * V3.Dot(a, to[i])); side[i] = a; }
        }

        V3 Read(V3[] v, double s, out double over)
        {
            double x = (s - Turns) / Step; over = Math.Max(0, x - (Points - 1)) * Step; x = Math.Max(0, Math.Min(Points - 1.000001, x)); int i = (int)x; return v[i] + (v[i + 1] - v[i]) * (x - i);
        }
        public V3 Way(double s)
        {
            if (s <= Turns) return KrakenShow.Way(s);
            V3 q = Read(at, s, out double over); return q + Ahead * over;
        }
        public V3 Side(double s) => Read(side, s, out _);

        /// <summary>How fast it goes: as ever, but for the stroke it leaves out; then harder, and it slows to jump.</summary>
        public double Pace(double own)
        {
            if (own < Roars) return KrakenSwim.Pace(own);
            double on = Roars + B;
            if (own < on) return Glide(own);
            if (own >= Jumps) { double v = KrakenSwim.Pace(Jumps - 1e-6) * Fast; return v + (0.12 - v) * Smooth((own - Jumps) / 1.2); }
            double e = (own - on) / (0.06 * B); if (e < 1) return Glide(on) + (0.26 + 1.05 - Glide(on)) * e;
            return KrakenSwim.Pace(own) * (1 + (Fast - 1) * Smooth((own - on - 0.06 * B) / (2 * B)));
        }
        double Glide(double own) => 0.26 + 1.05 * Math.Exp(-(own - Roars + 0.94 * B) / 1.15);
        /// <summary>How far its arms are spread, where that isn't as ever (else not a number).</summary>
        public double Arms(double own) => own < Roars ? double.NaN : own < Roars + B ? 1 : own < Jumps ? double.NaN : 1 - 2 * Smooth((own - Jumps) / 0.8);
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
        /// <summary>How far along its way it has got by then.</summary>
        public static double Gone(double own, KrakenRoute r)
        {
            double whole = r != null ? 0 : Math.Max(0, Math.Floor(own / KrakenSwim.Burst) - 1), upTo = own - whole * KrakenSwim.Burst, sum = whole * KrakenSwim.Burst * KrakenSwim.Drift;
            double from = Own(0), step = (upTo - from) / Math.Max(1, Math.Ceiling(Math.Abs(upTo - from) * 240));
            for (double a = from + step / 2; step > 0 ? a < upTo : step < 0 && a > upTo; a += step) sum += step * (r?.Pace(a) ?? KrakenSwim.Pace(a)) * (0.35 + 0.65 * Smooth((a - Wakes) / 1.4));
            return sum;
        }
        /// <summary>Its swimming, as it is this long (s) after the burst.</summary>
        public static KrakenSwim Start(KrakenModel m, double t, KrakenRoute route = null)
        {
            const double Lead = 5; double from = t - Lead;
            var k = new KrakenSwim(m, Way, Own(from), Gone(Own(from), route), route) { Wakes = Wakes, Within = Within };
            for (int i = 0; i < Lead * KrakenSwim.PerSecond; i++) k.Step();
            return k;
        }
        /// <summary>From the time after the burst to its own (a stroke at every whole number of bursts).</summary>
        public static double Own(double t) => t - First;

        // (It's there, all of it and lit, from the moment Jool bursts: the flash hides it, and it's there as the flash goes.)

        // ---- Its calls, and the rush of its strokes ----

        /// <summary>When it calls (s after the burst): till it roars.</summary>
        public static readonly double[] Calls = { 2.2, 9.4, 16.6 };
        public const double CallSeconds = 7;
        /// <summary>How loud a stroke is (0-1), this near (Krakens): quiet, but not close to.</summary>
        public static double Rush(double near) => 0.30 + 0.70 * Math.Pow(Math.Max(0, Math.Min(1, (4 - near) / 3)), 1.5);

        // ---- Its jump (all of these: s since it began) ----

        /// <summary>When it's gone, and when the last of the flash and the ripple is.</summary>
        public const double Snap = 2.6, Over = 6;
        /// <summary>How long after its burst it's gone from there (s), if nothing held it up.</summary>
        public static double Left(KrakenRoute r) => r.Jumps + Snap + First;
        /// <summary>Its own light as it gathers itself: this much more.</summary>
        public static double Surge(double j) => 0.8 * Smooth(j / 1.2) + 0.9 * Smooth((j - 1.2) / 1.3);
        /// <summary>How many times its length it is drawn out to, and (thin) what's left of its width.</summary>
        public static double Stretch(double j)
        {
            double pull = 1 + 1.1 * Math.Pow(Math.Max(0, Math.Min(1, (j - 1.1) / (Snap - 0.12 - 1.1))), 2.2), off = Math.Max(0, (j - (Snap - 0.12)) / 0.12); return pull + 45 * off * off;
        }
        public static double Thin(double j) => Math.Max(0.12, Math.Pow(Stretch(j), -0.5));
        /// <summary>How much of it is still there.</summary>
        public static double Stays(double j) => 1 - Smooth((j - (Snap - 0.08)) / 0.16);
        /// <summary>How hard space is bent round it (0-1): more and more, then let go.</summary>
        public static double Bend(double j) => j < Snap ? Math.Pow(Smooth(j / Snap), 1.3) : Math.Exp(-(j - Snap) / 0.16);
        /// <summary>How hard the view shakes as space gives way to it, before it goes (0-1).</summary>
        public static double Tremble(double j) => j < 0 || j > Snap ? 0 : 0.7 * Math.Pow(j / Snap, 1.8);
        /// <summary>The green flash as it goes.</summary>
        public static double Flash(double j) => j < Snap - 0.12 ? 0 : j < Snap ? (j - Snap + 0.12) / 0.12 : Math.Exp(-(j - Snap) / 0.42);
        /// <summary>The ripple it leaves: how far out (Krakens), and how strong (0-1).</summary>
        public static double Ripple(double j) => Math.Max(0, j - Snap) * 3.4;
        public static double Rippling(double j) => j < Snap ? 0 : Math.Min(1, (j - Snap) / 0.08) * Math.Pow(1 - Smooth((j - Snap) / (Over - Snap)), 1.5);

        /// <summary>What's heard of it: space drawn in from this long (s) before it begins to gather itself, till it's gone; then the
        /// chime, set off by its going (so much before: a sound takes that long to start).</summary>
        public const double WindUp = 1.2, Soon = 0.05;
        /// <summary>The choir under it all, from soon after the burst till it goes: how loud (0-1), t s after the burst.</summary>
        public static double Hum(double t, double j) => t < 1 || j >= Snap - Soon ? 0 : 1;

        // ---- Its trail (s since it went) ----

        /// <summary>How long it lasts (s), and reaches (Krakens: 4 times as far as Eeloo is from Kerbol at the most).</summary>
        public const double TrailSeconds = 600, TrailLength = 8e4;
        public static double Trail(double age) => age < 0 || age >= TrailSeconds ? 0 : (0.62 + 0.38 * Math.Exp(-age / 4)) * (1 - age / TrailSeconds);
        /// <summary>The white heat of it at first.</summary>
        public static double TrailWhite(double age) => Math.Exp(-Math.Max(0, age) / 2.5);
        /// <summary>How far it has spread (Krakens, from its middle).</summary>
        public static double TrailWide(double age) => 0.09 + 0.05 * (1 - Math.Exp(-Math.Max(0, age) / 6)) + 0.22 * Math.Sqrt(Math.Max(0, Math.Min(1, age / TrailSeconds)));

        // ---- Close to a ship ----

        /// <summary>From how near (Krakens) it's felt, and how hard it can push (m/s²).</summary>
        public const double Reach = 1.0, PushMost = 15;
        /// <summary>How much it's felt, this near to any of it (0-1).</summary>
        public static double Felt(double near) => Math.Pow(Math.Max(0, Math.Min(1, 1.15 * (1 - near / Reach))), 1.3);
        /// <summary>How hard its stroke is just now (0-1): what it pushes with, on top of its passing.</summary>
        public static double Stroke(double own) => Math.Max(0, Math.Min(1, (KrakenSwim.Pace(own) - 0.26) / 1.05));
    }
}
