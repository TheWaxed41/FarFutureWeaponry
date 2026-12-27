using System;
using System.Collections.Generic;

namespace FarFutureWeaponry.Core
{
    /// <summary>
    /// The shape and surface of what's left of Kerbin: about a tenth of it, a wedge around the KSC.
    /// <para>Its centre is its own middle, <see cref="Shift"/> out from Kerbin's towards the KSC: its terrain is a height
    /// above that in each direction, and KSP's gravity and spin are about it. Its ground hasn't moved. The KSC is
    /// <see cref="Base"/> from it, and the way up there is the same. Two frames, then, turned alike: directions from the
    /// new centre (<see cref="At"/>), and from Kerbin's (<see cref="Face"/>, and the map).</para>
    /// <para>Its KSC face is Kerbin's own surface (<see cref="Ground"/>), dry, with two exceptions:</para>
    /// <list type="bullet">
    /// <item>craters like the Mun's: a few big ones, more middling, small ones scattered;</item>
    /// <item>big jagged cracks running in from the edge and forking (trenches, molten in their depths).</item>
    /// </list>
    /// <para>Both are laid out once (<see cref="Lay"/>) on the plane touching the KSC, and looked up on a grid. The look
    /// itself is drawn per pixel by the shader from a map of that face (<see cref="Bake"/>), so it's as sharp far off as
    /// close up, whatever the terrain's mesh. None of them come within <see cref="KeepClear"/> of the KSC.</para>
    /// <para>Round it, it broke along <see cref="Planes"/> fracture planes, not quite through Kerbin's centre: chiselled
    /// rock faces tapering in to a blunt end where the core was. A slice of a planet, its edge an uneven polygon
    /// <see cref="Cap"/> radians or so out.</para>
    /// <para>Pure maths (deterministic noise): the same at every vertex of the terrain, the scaled-space mesh and its
    /// map.</para>
    /// <para>The planet's other pieces (<see cref="ChunkPiece"/>) are made the same way, bigger and with no KSC: broken along
    /// the same kind of planes, as far out as gives them their share of the planet, their face up to a whole side of it.</para>
    /// </summary>
    public sealed class ChunkField
    {
        public readonly double Radius, Cap;         // (Kerbin's)
        public readonly double Shift, Base;         // its centre from Kerbin's (m, towards the KSC); the KSC's sea level from it
        public GroundMap Ground;                    // (none: sea level everywhere)
        public readonly bool Wide;                  // its face is too wide for the KSC piece's map: laid out round (stereographic)
        public readonly double MapReach = KscReach; // how far the map of its face reaches from its middle (radii, on the map)
        public readonly double Rim = 0.74;          // and how far its face does
        public readonly double Width;               // rad: about how far round it its face reaches (from the old centre)
        const double Middle = 0.62;                 // (the KSC piece's centre of mass, in Kerbin's radii: checked in the tests)
        readonly double cx, cy, cz;
        readonly uint seed;
        readonly double ux, uy, uz, vx, vy, vz;    // across the KSC's direction: the plane its map is laid out on
        readonly double[] nx, ny, nz, nd;          // the fracture planes: outward normals, distances from the centre (m)
        public const double KeepClear = 0.035;      // rad round the KSC: no craters or cracks (about 21 km on Kerbin)
        const int KscPlanes = 7, WidePlanes = 7;
        readonly int Planes;                       // (round it; then the one across its tip, then those between it and the others)
        readonly double[][] sides;                 // (those between: normals out, and how far out, radii; null: made as Kerbin's are)
        /// <summary>How big its planet is (Kerbin: 1): its cracks and what's drawn on it are as big for it as Kerbin's.</summary>
        public readonly double Unit = 1;
        public bool Dry;                           // it had no sea: low ground's no sea bed

        /// <summary>A sphere of this radius broken down to a piece about <paramref name="cap"/> radians (on average)
        /// round the direction (cx, cy, cz).</summary>
        public ChunkField(double radius, double cx, double cy, double cz, double cap = 0.5, uint seed = 20261221)
            : this(radius, cx, cy, cz, cap, seed, false) { }

        /// <summary>Wide: a piece with this <paramref name="share"/> of the planet's volume, with no KSC on it.</summary>
        internal ChunkField(double radius, double cx, double cy, double cz, double share, uint seed, bool wide)
        {
            double n = Math.Sqrt(cx * cx + cy * cy + cz * cz);
            if (n < 1e-9) { cx = 0; cy = 1; cz = 0; n = 1; }
            Radius = radius; Wide = wide; Planes = wide ? WidePlanes : KscPlanes;
            this.cx = cx / n; this.cy = cy / n; this.cz = cz / n; this.seed = seed;
            // a frame round the KSC's direction
            Across(this.cx, this.cy, this.cz, out ux, out uy, out uz, out vx, out vy, out vz);
            nx = new double[Planes + 1]; ny = new double[Planes + 1]; nz = new double[Planes + 1]; nd = new double[Planes + 1];
            if (!wide)
            {
                Cap = share; Shift = radius * Middle; Base = radius - Shift; Width = 0.65;
                Lay();
                Break(Cap);
                return;
            }
            // as far out as gives it its share
            double lo = 0.2, hi = 1.5;
            for (int i = 0; i < 18; i++) { double mid = (lo + hi) / 2; Break(mid); if (Measure(out _, out _) < share) lo = mid; else hi = mid; }
            Cap = (lo + hi) / 2; Break(Cap);
            Measure(out double middle, out double width);
            Shift = middle; Base = radius - Shift; Width = width;
            Rim = 2 * Math.Tan(width / 2); MapReach = Rim * 1.04;
            craterGrid = new Grid(0.04, MapReach); crackGrid = new Grid(0.012, MapReach);
            Lay();
        }

        /// <summary>One of a planet's pieces as <see cref="ChunkPlan"/> has them: about this way from its middle, this share of its
        /// volume, within these planes (outward normals, distances in radii). Tall: a lump's highest ground (radii; 1: not a lump).</summary>
        internal ChunkField(double radius, double[] way, double share, uint seed, double[][] sides, double tall = 1)
        {
            this.tall = tall;
            Radius = radius; Unit = radius / 600000; Wide = true; Planes = WidePlanes; this.seed = seed; this.sides = sides;
            int all = Planes + 1 + sides.Length;
            nx = new double[all]; ny = new double[all]; nz = new double[all]; nd = new double[all];
            for (int i = 0; i < sides.Length; i++) { int k = Planes + 1 + i; nx[k] = sides[i][0]; ny[k] = sides[i][1]; nz[k] = sides[i][2]; nd[k] = sides[i][3] * radius; }
            cx = way[0]; cy = way[1]; cz = way[2];
            double middle = 0, width = 1;
            // its axis is through its own middle, wherever the planes put that: a few rounds and it settles
            for (int round = 0; round < 6; round++)
            {
                Across(cx, cy, cz, out ux, out uy, out uz, out vx, out vy, out vz);
                double lo = 0.2, hi = 1.5;
                deepen = share > 0.45 ? 0.24 : 0;      // (half a planet: its sides run past the middle)
                for (int i = 0; i < 14; i++) { double mid = (lo + hi) / 2; Break(mid); if (Weigh(out _, out _, out _) < share) lo = mid; else hi = mid; }
                Cap = (lo + hi) / 2; Break(Cap);
                Weigh(out double[] at, out width, out _);
                middle = Math.Sqrt(at[0] * at[0] + at[1] * at[1] + at[2] * at[2]);
                if (round < 5) { cx = at[0] / middle; cy = at[1] / middle; cz = at[2] / middle; }
            }
            Shift = middle * radius; Base = radius - Shift; Width = width;
            // (a lump's: whichever of its high and low ground goes furthest round)
            if (tall > 1) for (double ball = Math.Max(0.4, 1.9 - 0.9 * tall); ball <= tall; ball += 0.1) width = Math.Min(2.3, Math.Max(width, Reaching(ball)));
            Rim = 2 * Math.Tan(width / 2); MapReach = Rim * 1.04;
            craterGrid = new Grid(0.04, MapReach); crackGrid = new Grid(0.012, MapReach);
            Lay();
        }
        readonly double tall = 1;
        public bool Lumpy => tall > 1;

        // How far round (rad) its face would reach on a ball this big (radii).
        double Reaching(double ball)
        {
            const int N = 4000; double far = 0;
            for (int i = 0; i < N; i++)
            {
                double z = 1 - 2 * (i + 0.5) / N, s = Math.Sqrt(1 - z * z), f = i * 2.399963, x = s * Math.Cos(f), y = s * Math.Sin(f), r0 = 0, r1 = ball;
                for (int k = 0; k < nx.Length; k++) Clip(x * nx[k] + y * ny[k] + z * nz[k], nd[k] / Radius, ref r0, ref r1);
                if (r1 >= ball) far = Math.Max(far, Math.Acos(Math.Max(-1, Math.Min(1, x * cx + y * cy + z * cz))));
            }
            return far;
        }

        static void Across(double cx, double cy, double cz, out double ux, out double uy, out double uz, out double vx, out double vy, out double vz)
        {
            double ax = Math.Abs(cy) < 0.9 ? 0 : 1, ay = Math.Abs(cy) < 0.9 ? 1 : 0;
            ux = ay * cz; uy = -ax * cz; uz = ax * cy - ay * cx;
            double ul = Math.Sqrt(ux * ux + uy * uy + uz * uz); ux /= ul; uy /= ul; uz /= ul;
            vx = cy * uz - cz * uy; vy = cz * ux - cx * uz; vz = cx * uy - cy * ux;
        }

        /// <summary>The share of a ball's volume within these planes (outward normals, distances in its radii).</summary>
        internal static double Within(double[][] planes)
        {
            const int N = 3000; double sum = 0;
            for (int i = 0; i < N; i++)
            {
                double z = 1 - 2 * (i + 0.5) / N, s = Math.Sqrt(1 - z * z), f = i * 2.399963, x = s * Math.Cos(f), y = s * Math.Sin(f), r0 = 0, r1 = 1;
                foreach (double[] p in planes) Clip(x * p[0] + y * p[1] + z * p[2], p[3], ref r0, ref r1);
                if (r1 > r0) sum += r1 * r1 * r1 - r0 * r0 * r0;
            }
            return sum / N;
        }
        // (what's left of a line out from the middle, inside a plane)
        static void Clip(double q, double d, ref double r0, ref double r1)
        {
            if (q > 1e-9) r1 = Math.Min(r1, d / q);
            else if (q < -1e-9) r0 = Math.Max(r0, d / q);
            else if (d < 0) r1 = -1;
        }

        // Its share of the sphere's volume; its centre of mass from the planet's (radii); how far round (rad) its face reaches;
        // and how far along its axis its tip is (radii). (Wherever its planes are: the planet's middle needn't be in it.)
        double Weigh(out double[] at, out double width, out double tip)
        {
            const int N = 4000;
            double sum = 0, mx = 0, my = 0, mz = 0; width = 0; tip = 1;
            for (int i = 0; i < N; i++)
            {
                double z = 1 - 2 * (i + 0.5) / N, s = Math.Sqrt(1 - z * z), f = i * 2.399963, x = s * Math.Cos(f), y = s * Math.Sin(f), r0 = 0, r1 = 1;
                for (int k = 0; k < nx.Length; k++) Clip(x * nx[k] + y * ny[k] + z * nz[k], nd[k] / Radius, ref r0, ref r1);
                if (r1 <= r0) continue;
                double c = x * cx + y * cy + z * cz, v = r1 * r1 * r1 - r0 * r0 * r0, m = 0.75 * (r1 * r1 * r1 * r1 - r0 * r0 * r0 * r0);
                sum += v; mx += m * x; my += m * y; mz += m * z; tip = Math.Min(tip, c * (c < 0 ? r1 : r0));
                if (r1 >= 1) width = Math.Max(width, Math.Acos(Math.Max(-1, Math.Min(1, c))));
            }
            at = new[] { mx / sum, my / sum, mz / sum };
            return sum / N;
        }

        // Its share of the sphere's volume (from the planes, not chiselled), and where its centre of mass is along its axis
        // (m), and how far round (rad) its face reaches.
        double Measure(out double middle, out double width)
        {
            const int N = 6000;
            double sum = 0, along = 0; width = 0;
            for (int i = 0; i < N; i++)
            {
                double z = 1 - 2 * (i + 0.5) / N, s = Math.Sqrt(1 - z * z), f = i * 2.399963, x = s * Math.Cos(f), y = s * Math.Sin(f), r = 1;
                for (int k = 0; k <= Planes; k++) { double q = x * nx[k] + y * ny[k] + z * nz[k]; if (q > 1e-6) r = Math.Min(r, nd[k] / (q * Radius)); }
                double c = x * cx + y * cy + z * cz;
                sum += r * r * r; along += r * r * r * r * 0.75 * c;
                if (r >= 1) width = Math.Max(width, Math.Acos(Math.Max(-1, Math.Min(1, c))));
            }
            middle = along / sum * Radius;
            return sum / N;
        }

        readonly double deepen;

        // The planes it broke along: round it, each cutting the surface about cap radians out, not quite through the
        // centre (so the piece tapers to a blunt end where the core was).
        void Break(double cap)
        {
            var rnd = new Random((int)seed);
            for (int i = 0; i < Planes; i++)
            {
                double phi = (i + 0.35 * (rnd.NextDouble() - 0.5)) * 2 * Math.PI / Planes;
                double th = cap * (Wide ? 0.84 + 0.32 * rnd.NextDouble() : 0.8 + 0.4 * rnd.NextDouble());
                double tilt = 0.25 * (rnd.NextDouble() - 0.5);       // (skewed a little round its own line)
                double wx = Math.Cos(phi) * ux + Math.Sin(phi) * vx, wy = Math.Cos(phi) * uy + Math.Sin(phi) * vy, wz = Math.Cos(phi) * uz + Math.Sin(phi) * vz;
                double sx = -Math.Sin(phi) * ux + Math.Cos(phi) * vx, sy = -Math.Sin(phi) * uy + Math.Cos(phi) * vy, sz = -Math.Sin(phi) * uz + Math.Cos(phi) * vz;
                double px = -Math.Sin(th) * this.cx + Math.Cos(th) * wx + tilt * sx, py = -Math.Sin(th) * this.cy + Math.Cos(th) * wy + tilt * sy,
                       pz = -Math.Sin(th) * this.cz + Math.Cos(th) * wz + tilt * sz;
                double pl = Math.Sqrt(px * px + py * py + pz * pz);
                nx[i] = px / pl; ny[i] = py / pl; nz[i] = pz / pl;
                nd[i] = Radius * (Wide ? deepen + 0.02 + 0.24 * rnd.NextDouble() : 0.07 + 0.08 * rnd.NextDouble());
            }
            // the tip where the core was, broken off: a last plane across the back, a little skewed
            // (half a planet has none: its back's a flat break)
            if (sides != null)
            {
                nx[Planes] = -this.cx; ny[Planes] = -this.cy; nz[Planes] = -this.cz; nd[Planes] = Radius * 9;
                Weigh(out _, out _, out double tip);
                nd[Planes] = Radius * (-tip - 0.05);
            }
            else
            {
                double px = -this.cx + 0.2 * ux - 0.1 * vx, py = -this.cy + 0.2 * uy - 0.1 * vy, pz = -this.cz + 0.2 * uz - 0.1 * vz;
                double pl = Math.Sqrt(px * px + py * py + pz * pz);
                nx[Planes] = px / pl; ny[Planes] = py / pl; nz[Planes] = pz / pl; nd[Planes] = Radius * 0.03;
            }
        }

        public struct Sample
        {
            public double Height;     // from the centre (m)
            public double Grey;       // the rock's brightness, 0-1
            public double Glow;       // molten, 0-1
            public bool OnCap;        // on what's left of Kerbin's own surface
            public double Sea;        // on what was a sea bed, 0-1
            public double Ground;     // how high its planet's own ground was there (m)
        }

        /// <summary>The angle (rad) from the KSC's direction to this one (unit).</summary>
        public double Angle(double x, double y, double z) => Math.Acos(Math.Max(-1, Math.Min(1, x * cx + y * cy + z * cz)));

        /// <summary>From the new centre: this direction (unit) and distance (m), as a direction (unit) from Kerbin's; returns
        /// the distance from Kerbin's.</summary>
        public double FromKerbin(double x, double y, double z, double r, out double ox, out double oy, out double oz)
        {
            ox = x * r + cx * Shift; oy = y * r + cy * Shift; oz = z * r + cz * Shift;
            double l = Math.Sqrt(ox * ox + oy * oy + oz * oz);
            if (l < 1) { ox = cx; oy = cy; oz = cz; return l; }
            ox /= l; oy /= l; oz /= l; return l;
        }

        /// <summary>This direction (unit) from Kerbin's centre is on what's left of its surface, well in from the edge.</summary>
        public bool OnCap(double x, double y, double z)
        {
            for (int i = 0; i < nx.Length; i++) if ((x * nx[i] + y * ny[i] + z * nz[i]) * Radius > nd[i] - 0.03 * Radius) return false;
            return true;
        }

        /// <summary>This place (m from the new centre) is over the KSC's face: none of the broken sides can be seen from it.</summary>
        public bool OverFace(double x, double y, double z)
        {
            for (int i = 0; i < nx.Length; i++)
                if (x * nx[i] + y * ny[i] + z * nz[i] > nd[i] - Shift * (nx[i] * cx + ny[i] * cy + nz[i] * cz) - 0.04 * Radius) return false;
            return x * cx + y * cy + z * cz > 0;
        }

        /// <summary>Its lowest and highest ground (m from the new centre), near enough.</summary>
        public void Extent(out double low, out double high)
        {
            Bounds k = bounds;
            if (k != null && k.Of == Ground) { low = k.Low; high = k.High; return; }
            low = double.MaxValue; high = 0; GroundMap of = Ground;
            const int N = 8000;
            for (int i = 0; i < N; i++)
            {
                double z = 1 - 2 * (i + 0.5) / N, s = Math.Sqrt(1 - z * z), f = i * 2.399963;
                double h = At(s * Math.Cos(f), s * Math.Sin(f), z).Height;
                low = Math.Min(low, h); high = Math.Max(high, h);
            }
            low *= 0.97; high *= 1.03;
            bounds = new Bounds { Of = of, Low = low, High = high };
        }
        sealed class Bounds { public GroundMap Of; public double Low, High; }
        volatile Bounds bounds;      // (slow to find: kept, for the ground it was found with)

        /// <summary>How far (radii, on the ground, near enough) this direction (unit) from Kerbin's centre is inside the edge
        /// of this piece's face; below 0: outside it.</summary>
        public double Inside(double x, double y, double z)
        {
            double r = Radius;
            if (tall > 1 && Ground != null && ToMap(x, y, z, out double a, out double b)) r += Ground.Height(a, b);
            double px = x * r - cx * Shift, py = y * r - cy * Shift, pz = z * r - cz * Shift, l = Math.Sqrt(px * px + py * py + pz * pz);
            if (l < 1) return -1;
            At(px / l, py / l, pz / l, out double inside);
            return Math.Max(-1, Math.Min(1, inside));
        }

        /// <summary>That for up to 4 pieces, laid out by longitude and latitude (<paramref name="w"/> x <paramref name="h"/>,
        /// RGBA floats, from the south pole up): u = atan2(z, x) / 2pi + 0.5.</summary>
        public static float[] Edges(ChunkField[] of, int w, int h, int threads)
        {
            var o = new float[w * h * 4];
            var how = new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, threads) };
            System.Threading.Tasks.Parallel.For(0, h, how, j =>
            {
                double lat = ((j + 0.5) / h - 0.5) * Math.PI, y = Math.Sin(lat), r = Math.Cos(lat);
                for (int i = 0; i < w; i++)
                {
                    double lon = ((i + 0.5) / w - 0.5) * 2 * Math.PI, x = r * Math.Cos(lon), z = r * Math.Sin(lon);
                    for (int k = 0; k < 4; k++) o[(j * w + i) * 4 + k] = k < of.Length ? (float)of[k].Inside(x, y, z) : -1;
                }
            });
            return o;
        }

        /// <summary>The surface in this direction (unit) from the new centre.</summary>
        public Sample At(double x, double y, double z) => At(x, y, z, out _);

        Sample At(double x, double y, double z, out double inside)
        {
            var s = new Sample();
            // Kerbin's own ground that way
            double along = (x * cx + y * cy + z * cz) * Shift, ground = 0, cap = 0, ox = 0, oy = 0, oz = 0, a = 0, b = 0;
            bool face = true;
            if (tall > 1 && Ground != null) { face = Lump(x, y, z, along, out cap, out ground); if (face) { FromKerbin(x, y, z, cap, out ox, out oy, out oz); ToMap(ox, oy, oz, out a, out b); } }
            else for (int i = 0, most = Unit < 0.3 ? 12 : 3; i < most && face; i++)      // (a small moon's hills are high for its size)
            {
                double q = Radius + ground;
                cap = -along + Math.Sqrt(Math.Max(0, along * along - Shift * Shift + q * q));
                FromKerbin(x, y, z, cap, out ox, out oy, out oz);
                face = ToMap(ox, oy, oz, out a, out b);
                if (Ground == null) break;
                if (face) ground = Ground.Height(a, b);
            }
            // the nearest plane it broke along
            double wall = double.MaxValue, facing = 1;
            for (int i = 0; i < nx.Length; i++)
            {
                double f = x * nx[i] + y * ny[i] + z * nz[i];
                if (f < 1e-4) continue;
                double r = (nd[i] - Shift * (nx[i] * cx + ny[i] * cy + nz[i] * cz)) / f;
                if (r < wall) { wall = r; facing = f; }
            }
            double grey = 0.3;
            if (!face || wall < cap * 1.12)
            {
                // chiselled: big faces and smaller ones on them, set by where on the rock it is
                double m = wall / Radius, px = x * m, py = y * m, pz = z * m;
                double cut = 0.060 * (Chisel(px * 7, py * 7, pz * 7, 50) - 0.5) + 0.020 * (Chisel(px * 21, py * 21, pz * 21, 54) - 0.5)
                           + 0.012 * (Fbm(px * 20, py * 20, pz * 20, 4, 58) - 0.5);
                wall += cut * Radius / Math.Max(facing, 0.45);
            }
            // (square to the plane, not along the way out)
            inside = wall == double.MaxValue ? 1 : (wall - cap) * facing / Radius;
            if (!face) inside = Math.Min(inside, -0.05);
            if (face && cap <= wall)
            {
                s.OnCap = true;
                Face(ox, oy, oz, out double up, out grey, out double crack);
                s.Ground = ground; s.Height = cap + up; s.Glow = Molten(crack / Unit); s.Sea = Dry ? 0 : Smooth(30, -250, ground);
            }
            else
            {
                s.Height = wall; grey = 0.24;
                // (deep in, where the core was: still molten)
                double core = FromKerbin(x, y, z, wall, out _, out _, out _) / Radius;
                s.Glow = 0.8 * Smooth(0.50, 0.12, core); grey *= 1 - 0.5 * s.Glow;
            }
            if (tall > 1) s.Height = Math.Max(s.Height, 0.1 * Radius);      // (its middle may be all but out of the ground, at a lump's waist)
            s.Grey = Math.Max(0.03, Math.Min(1, grey));
            return s;
        }

        // The same on a lump, whose ground is too steep to be homed in on that way: looked for from the outside in. False: none of it this way.
        bool Lump(double x, double y, double z, double along, out double cap, out double ground)
        {
            Range g = range;
            if (g == null || g.Of != Ground) { Ground.Range(out double lo, out double hi); range = g = new Range { Of = Ground, Low = lo, High = hi }; }
            double Out(double r) => -along + Math.Sqrt(Math.Max(0, along * along - Shift * Shift + r * r));
            // (how high this far out is over the ground there)
            bool Over(double r, out double up)
            {
                up = 1; double l = FromKerbin(x, y, z, r, out double ox, out double oy, out double oz);
                if (!ToMap(ox, oy, oz, out double a, out double b)) return false;
                up = l - Radius - Ground.Height(a, b); return true;
            }
            const int Steps = 24;
            double top = Out(Radius + g.High) + 1, low = Radius + g.Low > Shift ? Math.Max(0, Out(Radius + g.Low) - 1) : 0, last = top;      // (its middle may be nearly out of the ground: right in to it)
            cap = low; ground = 0; bool any = false;
            for (int i = 0; i <= Steps; i++)
            {
                double r = top + (low - top) * i / Steps;
                if (!Over(r, out double up)) { last = r; continue; }
                any = true;
                if (up > 0) { last = r; continue; }
                double under = r;
                for (int k = 0; k < 14; k++) { double mid = (under + last) / 2; if (!Over(mid, out up) || up > 0) last = mid; else under = mid; }
                cap = under; ground = FromKerbin(x, y, z, cap, out _, out _, out _) - Radius;
                return true;
            }
            if (any) ground = FromKerbin(x, y, z, cap, out _, out _, out _) - Radius;
            return any;
        }
        sealed class Range { public GroundMap Of; public double Low, High; }
        volatile Range range;

        // ---- The KSC face: craters and cracks ----

        /// <summary>How far the map of the KSC face reaches from its middle, on the plane touching the KSC (radii).</summary>
        public const double KscReach = 0.78;

        /// <summary>This direction (unit) on the plane touching the KSC (radii); false if it's round the other side.</summary>
        public bool ToMap(double x, double y, double z, out double a, out double b)
        {
            double c = x * cx + y * cy + z * cz;
            if (Wide)
            {
                if (c < -0.7) { a = b = 0; return false; }
                a = 2 * (x * ux + y * uy + z * uz) / (1 + c); b = 2 * (x * vx + y * vy + z * vz) / (1 + c);
                return true;
            }
            if (c < 0.4) { a = b = 0; return false; }
            a = (x * ux + y * uy + z * uz) / c; b = (x * vx + y * vy + z * vz) / c;
            return true;
        }

        /// <summary>The direction (unit) at this place on the map.</summary>
        public void FromMap(double a, double b, out double x, out double y, out double z)
        {
            if (Wide)
            {
                double q = a * a + b * b, k = 4 / (4 + q), c = (4 - q) / (4 + q);
                x = c * cx + k * (a * ux + b * vx); y = c * cy + k * (a * uy + b * vy); z = c * cz + k * (a * uz + b * vz);
                return;
            }
            x = cx + a * ux + b * vx; y = cy + a * uy + b * vy; z = cz + a * uz + b * vz;
            double l = Math.Sqrt(x * x + y * y + z * z); x /= l; y /= l; z /= l;
        }

        // How big a step on the map is on the ground there (radii), for the round map: the same every way.
        double Scale(double a, double b) => Wide ? 4 / (4 + a * a + b * b) : 1;

        /// <summary>The map's axes and middle, for the shader.</summary>
        public void Axes(double[] u, double[] v, double[] c)
        { u[0] = ux; u[1] = uy; u[2] = uz; v[0] = vx; v[1] = vy; v[2] = vz; c[0] = cx; c[1] = cy; c[2] = cz; }

        /// <summary>The KSC face in this direction (unit): how far craters and cracks raise or sink Kerbin's own ground (m),
        /// the rock's brightness, and how far (m) it is outside the nearest crack's edge (below 0: in it).</summary>
        public void Face(double x, double y, double z, out double up, out double grey, out double crack)
        {
            up = 0; crack = 1e6;
            // broad darker and lighter plains
            grey = 0.30 + 0.16 * (Fbm(x * 7, y * 7, z * 7, 3, 4) - 0.5) + 0.05 * (Fbm(x * 60, y * 60, z * 60, 2, 12) - 0.5);
            if (!ToMap(x, y, z, out double a, out double b)) return;
            List<int> near = craterGrid.At(a, b);
            if (near != null)
                foreach (int i in near)
                {
                    Pit p = pits[i];
                    double dx = p.X - x, dy = p.Y - y, dz = p.Z - z, q = Math.Sqrt(dx * dx + dy * dy + dz * dz) / p.R;
                    if (q >= PitReach) continue;
                    // a flat floor, a wall up to a raised rim, falling away outside it; the big ones with a peak in the middle
                    if (q < 1)
                    {
                        up -= p.Depth * (1 - Smooth(p.Floor, 1, q)); grey -= 0.05 * (1 - Smooth(0.5, 0.95, q));
                        if (p.Peak > 0 && q < 0.22) up += p.Peak * Smooth(0.22, 0, q);
                    }
                    double rim = q < 1 ? Smooth(0.72, 1, q) : Smooth(PitReach, 1, q);
                    up += p.Rim * rim * (q < 1 ? rim : rim * rim); grey += p.Fresh * rim * rim;
                }
            near = crackGrid.At(a, b);
            if (near != null)
            {
                double deep = 0, size = Radius * Scale(a, b);
                foreach (int i in near)
                {
                    Split c = splits[i];
                    double ex = c.X1 - c.X0, ey = c.Y1 - c.Y0, k = ((a - c.X0) * ex + (b - c.Y0) * ey) / (ex * ex + ey * ey);
                    k = k < 0 ? 0 : k > 1 ? 1 : k;
                    double dx = a - c.X0 - k * ex, dy = b - c.Y0 - k * ey, w = c.W0 + (c.W1 - c.W0) * k;
                    double e = Math.Sqrt(dx * dx + dy * dy) / w;
                    crack = Math.Min(crack, (e - 1) * w * size);
                    if (e < 1.6) deep = Math.Max(deep, w * size * 0.42 * Smooth(1.6, 0.2, e));
                }
                up -= Math.Min(deep, 600 * Unit);
                if (crack < 1500 * Unit) grey *= 1 - 0.5 * Smooth(1500 * Unit, 0, crack);
            }
        }

        /// <summary>The map of the KSC face for the shader, n x n RGBA: brightness (/0.6), how far outside the nearest crack's
        /// edge (<see cref="CrackSpan"/> m either way, 0.5 on it, more inside), and its slopes along
        /// the map's two axes (-1.4 to 1.4). Rows split over this many threads.</summary>
        public byte[] Bake(int n, int threads)
        {
            var px = new byte[n * n * 4]; var ups = new float[n * n];
            double M(int i) => ((i + 0.5) / n * 2 - 1) * MapReach;
            byte B(double v) => (byte)Math.Max(0, Math.Min(255, v * 255 + 0.5));
            var how = new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, threads) };
            System.Threading.Tasks.Parallel.For(0, n, how, j =>
            {
                for (int i = 0; i < n; i++)
                {
                    FromMap(M(i), M(j), out double x, out double y, out double z);
                    Face(x, y, z, out double up, out double grey, out double crack);
                    int k = j * n + i;
                    ups[k] = (float)up; px[k * 4] = B(grey / 0.6); px[k * 4 + 1] = B(0.5 - 0.5 * crack / (CrackSpan * Unit));
                }
            });
            System.Threading.Tasks.Parallel.For(0, n, how, j =>
            {
                for (int i = 0; i < n; i++)
                {
                    int k = j * n + i, i0 = Math.Max(i - 1, 0), i1 = Math.Min(i + 1, n - 1), j0 = Math.Max(j - 1, 0), j1 = Math.Min(j + 1, n - 1);
                    double a = M(i), b = M(j), step = 2 * MapReach / n * Radius * (Wide ? Scale(a, b) : 1 / Math.Pow(1 + a * a + b * b, 0.75));   // (m a texel)
                    px[k * 4 + 2] = B(0.5 + 0.5 / 1.4 * (ups[j * n + i1] - ups[j * n + i0]) / ((i1 - i0) * step));
                    px[k * 4 + 3] = B(0.5 + 0.5 / 1.4 * (ups[j1 * n + i] - ups[j0 * n + i]) / ((j1 - j0) * step));
                }
            });
            return px;
        }

        public const double CrackSpan = 800;

        /// <summary>How molten (0-1) it is this far (m) outside a crack's edge.</summary>
        public static double Molten(double crack) => Smooth(60, -250, crack);

        const double PitReach = 1.7;            // a crater's rim falls away to nothing this many radii out
        struct Pit { public double X, Y, Z, R, Depth, Floor, Rim, Peak, Fresh; }     // (R in radii; the rest m)
        struct Split { public double X0, Y0, X1, Y1, W0, W1; public int Of; }        // (on the map; half-widths; whose)
        readonly List<Pit> pits = new List<Pit>();
        readonly List<Split> splits = new List<Split>();
        readonly Grid craterGrid = new Grid(0.02, KscReach), crackGrid = new Grid(0.006, KscReach);

        // What's near each place on the map: which craters or cracks touch each square of it.
        sealed class Grid
        {
            readonly double cell, reach; readonly int n; readonly List<int>[] at;
            public Grid(double cell, double reach) { this.cell = cell; this.reach = reach; n = (int)Math.Ceiling(2 * reach / cell); at = new List<int>[n * n]; }
            int I(double v) => (int)Math.Floor((v + reach) / cell);
            public List<int> At(double a, double b) { int i = I(a), j = I(b); return i < 0 || j < 0 || i >= n || j >= n ? null : at[j * n + i]; }
            public void Add(int id, double x0, double y0, double x1, double y1, double wide)
            {
                int i0 = Math.Max(0, I(Math.Min(x0, x1) - wide)), i1 = Math.Min(n - 1, I(Math.Max(x0, x1) + wide));
                int j0 = Math.Max(0, I(Math.Min(y0, y1) - wide)), j1 = Math.Min(n - 1, I(Math.Max(y0, y1) + wide));
                for (int j = j0; j <= j1; j++) for (int i = i0; i <= i1; i++) (at[j * n + i] ?? (at[j * n + i] = new List<int>())).Add(id);
            }
        }

        void Lay()
        {
            var rnd = new Random((int)seed ^ 5381);
            double Rn(double a, double b) => a + (b - a) * rnd.NextDouble();
            // somewhere on the face (its distance out, on the map)
            double Spot(double most)
            {
                double u = rnd.NextDouble();
                if (!Wide) return Math.Sqrt(u) * most;
                double c = 1 - u * (1 - Math.Cos(Width));
                return 2 * Math.Sqrt((1 - c) / (1 + c));
            }
            // craters, the big ones first (not on top of each other, nor near the KSC)
            void Craters(int count, double least, double most, double power, double depth, double floor, double apart, bool peaks)
            {
                for (int i = 0; i < count; i++)
                {
                    double r = Spot(0.72), f = Rn(0, 2 * Math.PI), a = r * Math.Cos(f), b = r * Math.Sin(f);
                    double size = least * Math.Pow(most / least, Math.Pow(rnd.NextDouble(), power)), old = rnd.NextDouble();
                    if (!Wide && Math.Atan(r) - size * PitReach < KeepClear) continue;
                    FromMap(a, b, out double x, out double y, out double z);
                    bool clash = false;
                    if (apart > 0) foreach (Pit o in pits) { double dx = o.X - x, dy = o.Y - y, dz = o.Z - z; if (dx * dx + dy * dy + dz * dz < Math.Pow((o.R + size) * apart, 2)) { clash = true; break; } }
                    if (clash) continue;
                    double deep = size * Radius * depth * (1 - 0.5 * old);
                    pits.Add(new Pit { X = x, Y = y, Z = z, R = size, Depth = deep, Floor = floor, Rim = deep * 0.28, Peak = peaks && size > 0.02 ? deep * 0.5 : 0, Fresh = 0.09 * (1 - old) });
                    craterGrid.Add(pits.Count - 1, a, b, a, b, size * PitReach * (Wide ? (1 + r * r / 4) * 1.15 : (1 + r * r) * 1.05));
                }
            }
            // (as thickly on a wider face; the smallest left a little bigger there: its map is coarser)
            double more = Wide ? (1 - Math.Cos(Width)) / 0.20 : 1;
            Craters((int)(60 * more), 0.018, Wide ? 0.075 : 0.055, 1.6, 0.075, 0.55, 1.15, true);          // 11-33 km
            Craters((int)(420 * more), 0.005, 0.016, 1.5, 0.12, 0.35, 0.95, false);                        // 3-10 km
            Craters((int)(2600 * (Wide ? more * 0.45 : 1)), Wide ? 0.002 : 0.0011, 0.0045, 1.6, 0.16, 0.1, 0, false);          // 0.7-3 km

            // (a wide face's cracks: bigger with it, further apart)
            double grow = Wide ? 1.6 : 1, m = grow * Unit / Radius, span = Wide ? Rim / 0.74 : 1;
            // cracks, all of them big: each runs on until it meets another (so they join up, and don't bunch up side by side)
            double Apart = 0.012 * grow;
            int made = 0;
            double gapX = 0, gapY = 0;      // (where on it)
            double Gap(double a, double b, int but, int orBut)
            {
                double near = 9;
                for (int i = 0; i < splits.Count; i++)
                {
                    Split c = splits[i];
                    if (c.Of == but || c.Of == orBut) continue;
                    double ex = c.X1 - c.X0, ey = c.Y1 - c.Y0, k = Math.Max(0, Math.Min(1, ((a - c.X0) * ex + (b - c.Y0) * ey) / (ex * ex + ey * ey)));
                    double dx = a - c.X0 - k * ex, dy = b - c.Y0 - k * ey, d = Math.Sqrt(dx * dx + dy * dy);
                    if (d < near) { near = d; gapX = c.X0 + k * ex; gapY = c.Y0 + k * ey; }
                }
                return near;
            }
            void Crack(double a, double b, double head, double len, double w0, double w1, int from, int depth)
            {
                int me = ++made; double done = 0;
                var forks = new List<double[]>();
                double since = 0;
                while (done < len)
                {
                    double step = Math.Min(len - done, Rn(0.005, 0.018) * grow);
                    // (jagged: each stretch its own way, the whole heading where it was going)
                    double dir = head + Rn(-0.8, 0.8);
                    double na = a + Math.Cos(dir) * step, nb = b + Math.Sin(dir) * step;
                    double clear = Wide ? 1 : Smooth(KeepClear * 1.1, KeepClear * 2, Math.Sqrt(na * na + nb * nb));
                    if (clear <= 0.02) break;
                    // (met another: into it, and done; the one it forked off counts once it's well away)
                    bool met = Gap(na, nb, me, done < 0.04 * grow ? from : me) < Apart;
                    if (met) { na = gapX; nb = gapY; }
                    double W(double at) => (w0 + (w1 - w0) * at / len) * clear;
                    // (its last stretch narrows to a point)
                    double wa = W(done), wb = !met && done + step >= len - 1e-9 ? 60 * m : W(done + step);
                    if ((na - a) * (na - a) + (nb - b) * (nb - b) > 1e-10 && Math.Abs(na) < MapReach && Math.Abs(nb) < MapReach)
                    {
                        splits.Add(new Split { X0 = a, Y0 = b, X1 = na, Y1 = nb, W0 = Math.Max(wa, 1e-5), W1 = Math.Max(wb, 1e-5), Of = me });
                        crackGrid.Add(splits.Count - 1, a, b, na, nb, Math.Max(wa, wb) + 1500 * Unit / Radius);
                    }
                    a = na; b = nb; done += step; since += step;
                    if (met) break;
                    head += Rn(-0.14, 0.14);
                    if (depth < 2 && since > 0.09 * grow && len - done > 0.06 * grow && rnd.NextDouble() < 0.16)
                    {
                        since = 0;
                        forks.Add(new[] { a, b, head + Rn(0.6, 1.2) * (rnd.NextDouble() < 0.5 ? -1 : 1), (len - done) * Rn(0.4, 0.8), Math.Max(W(done) * Rn(0.6, 0.85), 420 * m) });
                    }
                }
                foreach (double[] f in forks) Crack(f[0], f[1], f[2], f[3], f[4], 330 * m, me, depth + 1);
            }
            // a few right across, then in from the edge all round
            int across = Wide ? 5 : 4;
            for (int i = 0; i < across; i++)
            {
                double f = (i + Rn(0.1, 0.9)) * 2 * Math.PI / across, r = Rim, off = Rn(0.25, 0.6) * (i % 2 == 0 ? 1 : -1);
                Crack(r * Math.Cos(f), r * Math.Sin(f), f + Math.PI + off, 1.4 * span, Rn(1000, 1500) * m, 650 * m, 0, 0);
            }
            int In = Wide ? 17 : 11;
            for (int i = 0; i < In; i++)
            {
                double f = (i + Rn(-0.3, 0.3)) * 2 * Math.PI / In, r = Rim;
                Crack(r * Math.Cos(f), r * Math.Sin(f), f + Math.PI + Rn(-0.5, 0.5), Rn(0.4, 0.75) * span, Rn(800, 1400) * m, 380 * m, 0, 0);
            }
            // then through the widest open ground left, both ways
            for (int i = 0; i < (Wide ? 34 : 14); i++)
            {
                double ba = 0, bb = 0, most = 0;
                for (int k = 0; k < 160; k++)
                {
                    double r = Wide ? Spot(0) * 0.9 : Math.Sqrt(rnd.NextDouble()) * 0.62, f = Rn(0, 2 * Math.PI), a = r * Math.Cos(f), b = r * Math.Sin(f);
                    if (!Wide && r < KeepClear * 2.4) continue;
                    double g = Gap(a, b, -1, -1);
                    if (g > most) { most = g; ba = a; bb = b; }
                }
                if (most < 0.05 * grow) break;
                double way = Rn(0, 2 * Math.PI), wide = Rn(550, 900) * m; int first = made + 1;
                Crack(ba, bb, way, Rn(0.15, 0.4) * grow, wide, 340 * m, 0, 1);
                Crack(ba, bb, way + Math.PI + Rn(-0.4, 0.4), Rn(0.15, 0.4) * grow, wide, 340 * m, first, 1);
            }
        }

        // ---- Noise ----

        double Hash(long i, long j, long k, uint salt)
        {
            unchecked
            {
                uint h = seed ^ (salt * 0x9E3779B9u);
                h ^= (uint)i * 0x85EBCA6Bu; h = (h << 13) | (h >> 19); h *= 5;
                h ^= (uint)j * 0xC2B2AE35u; h = (h << 13) | (h >> 19); h *= 5;
                h ^= (uint)k * 0x27D4EB2Fu; h = (h << 13) | (h >> 19); h *= 5;
                h ^= h >> 16; h *= 0x7FEB352Du; h ^= h >> 15; h *= 0x846CA68Bu; h ^= h >> 16;
                return (h & 0xFFFFFF) / (double)0x1000000;
            }
        }

        double Value(double x, double y, double z, uint salt)
        {
            long i = (long)Math.Floor(x), j = (long)Math.Floor(y), k = (long)Math.Floor(z);
            double fx = x - i, fy = y - j, fz = z - k;
            fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy); fz = fz * fz * (3 - 2 * fz);
            double a = Lerp(Hash(i, j, k, salt), Hash(i + 1, j, k, salt), fx), b = Lerp(Hash(i, j + 1, k, salt), Hash(i + 1, j + 1, k, salt), fx);
            double c = Lerp(Hash(i, j, k + 1, salt), Hash(i + 1, j, k + 1, salt), fx), d = Lerp(Hash(i, j + 1, k + 1, salt), Hash(i + 1, j + 1, k + 1, salt), fx);
            return Lerp(Lerp(a, b, fy), Lerp(c, d, fy), fz);
        }

        /// <summary>Fractal value noise, 0-1.</summary>
        public double Fbm(double x, double y, double z, int octaves, uint salt)
        {
            double sum = 0, amp = 0.5, norm = 0;
            for (int o = 0; o < octaves; o++) { sum += amp * Value(x, y, z, salt + (uint)o * 101); norm += amp; amp *= 0.5; x *= 2.03; y *= 2.03; z *= 2.03; }
            return sum / norm;
        }

        /// <summary>Irregular blocks: each of a set of jittered cells (one per unit cell, in the middle half of it) has its
        /// own random value, 0-1; a point takes its nearest cell's (of the eight cells round it).</summary>
        public double Block(double x, double y, double z, uint salt)
        {
            long i0 = (long)Math.Floor(x), j0 = (long)Math.Floor(y), k0 = (long)Math.Floor(z);
            long i1 = x - i0 < 0.5 ? i0 - 1 : i0 + 1, j1 = y - j0 < 0.5 ? j0 - 1 : j0 + 1, k1 = z - k0 < 0.5 ? k0 - 1 : k0 + 1;
            double best = 9, v = 0;
            for (int c = 0; c < 8; c++)
            {
                long i = (c & 1) == 0 ? i0 : i1, j = (c & 2) == 0 ? j0 : j1, k = (c & 4) == 0 ? k0 : k1;
                double px = i + 0.25 + 0.5 * Hash(i, j, k, salt), py = j + 0.25 + 0.5 * Hash(i, j, k, salt + 1), pz = k + 0.25 + 0.5 * Hash(i, j, k, salt + 2);
                double d = (px - x) * (px - x) + (py - y) * (py - y) + (pz - z) * (pz - z);
                if (d < best) { best = d; v = Hash(i, j, k, salt + 3); }
            }
            return v;
        }

        /// <summary>Rock broken into flat faces, 0-1 or so: the highest of a set of skewed pyramids, one to a cell, so it's flat
        /// faces meeting at edges, with no steps.</summary>
        public double Chisel(double x, double y, double z, uint salt)
        {
            long i0 = (long)Math.Floor(x), j0 = (long)Math.Floor(y), k0 = (long)Math.Floor(z);
            double best = 0;
            for (long i = i0 - 1; i <= i0 + 1; i++) for (long j = j0 - 1; j <= j0 + 1; j++) for (long k = k0 - 1; k <= k0 + 1; k++)
            {
                double dx = x - i - Hash(i, j, k, salt), dy = y - j - Hash(i, j, k, salt + 1), dz = z - k - Hash(i, j, k, salt + 2);
                if (dx * dx + dy * dy + dz * dz > 1.6) continue;
                double a = Hash(i, j, k, salt + 3) * 2 - 1, b = Hash(i + 7, j, k, salt + 3) * 2 - 1, c = Hash(i, j + 7, k, salt + 3) * 2 - 1;
                double far = Math.Max(Math.Abs(dx + a * dy), Math.Max(Math.Abs(dy + b * dz), Math.Abs(dz + c * dx)));
                double v = 0.65 + 0.35 * Hash(i, j, k + 7, salt + 3) - 0.75 * far + 0.25 * (b * dx + c * dy + a * dz);
                if (v > best) best = v;
            }
            return best;
        }

        static double Lerp(double a, double b, double t) => a + (b - a) * t;
        static double Smooth(double e0, double e1, double x) { double t = Math.Max(0, Math.Min(1, (x - e0) / (e1 - e0))); return t * t * (3 - 2 * t); }
    }
}
