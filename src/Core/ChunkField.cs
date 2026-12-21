using System;
using System.Collections.Generic;

namespace FarFutureWeaponry.Core
{
    /// <summary>
    /// The shape and surface of what's left of Kerbin: about a tenth of it, a wedge around the KSC.
    /// <para>The body keeps its centre (its terrain is a height above that centre in each direction).</para>
    /// <para>Within <see cref="Cap"/> radians of the KSC the surface is Kerbin's own, dry, with two exceptions:</para>
    /// <list type="bullet">
    /// <item>craters like the Mun's: a few big ones, more middling, small ones scattered;</item>
    /// <item>long jagged cracks running in from the edge and forking (trenches, molten in their depths:
    /// <see cref="Sample.Glow"/>), and short fine ones between them.</item>
    /// </list>
    /// <para>Both are laid out once (<see cref="Lay"/>) on the plane touching the KSC, and looked up on a grid. The look
    /// itself is drawn per pixel by the shader from a map of <see cref="Cap"/>'s surface (<see cref="Face"/>), so it's
    /// as sharp far off as close up, whatever the terrain's mesh.</para>
    /// <para>None of these come within <see cref="KeepClear"/> of the KSC.</para>
    /// <para>Past that, it broke along <see cref="Planes"/> fracture planes round it, not quite through the centre: rough,
    /// ridged, cracked faces taper in to a blunt end where the core was. A slice of a planet, its edge an uneven polygon
    /// <see cref="Cap"/> radians or so out.</para>
    /// <para>Pure maths (deterministic noise): the same at every vertex of the terrain, the scaled-space mesh and its
    /// textures.</para>
    /// </summary>
    public sealed class ChunkField
    {
        public readonly double Radius, Cap, CoreRadius;
        readonly double cx, cy, cz;
        readonly uint seed;
        readonly double ux, uy, uz, vx, vy, vz;    // across the KSC's direction: the plane its map is laid out on
        readonly double[] nx, ny, nz, nd;          // the fracture planes: outward normals, distances from the centre (m)
        public const double KeepClear = 0.035;      // rad round the KSC: no craters or cracks (about 21 km on Kerbin)
        public const int Planes = 7;

        /// <summary>A sphere of this radius broken down to a piece about <paramref name="cap"/> radians (on average)
        /// round the direction (cx, cy, cz).</summary>
        public ChunkField(double radius, double cx, double cy, double cz, double cap = 0.5, uint seed = 20261221)
        {
            double n = Math.Sqrt(cx * cx + cy * cy + cz * cz);
            if (n < 1e-9) { cx = 0; cy = 1; cz = 0; n = 1; }
            Radius = radius; Cap = cap; CoreRadius = radius * 0.04;
            this.cx = cx / n; this.cy = cy / n; this.cz = cz / n; this.seed = seed;
            // a frame round the KSC's direction
            double ax = Math.Abs(this.cy) < 0.9 ? 0 : 1, ay = Math.Abs(this.cy) < 0.9 ? 1 : 0;
            double ux = ay * this.cz, uy = -ax * this.cz, uz = ax * this.cy - ay * this.cx;
            double ul = Math.Sqrt(ux * ux + uy * uy + uz * uz); ux /= ul; uy /= ul; uz /= ul;
            double vx = this.cy * uz - this.cz * uy, vy = this.cz * ux - this.cx * uz, vz = this.cx * uy - this.cy * ux;
            this.ux = ux; this.uy = uy; this.uz = uz; this.vx = vx; this.vy = vy; this.vz = vz;
            Lay();
            // the planes it broke along: round it, each cutting the surface about cap radians out, not quite through the
            // centre (so the piece tapers to a blunt end where the core was)
            nx = new double[Planes + 1]; ny = new double[Planes + 1]; nz = new double[Planes + 1]; nd = new double[Planes + 1];
            var rnd = new Random((int)seed);
            for (int i = 0; i < Planes; i++)
            {
                double phi = (i + 0.35 * (rnd.NextDouble() - 0.5)) * 2 * Math.PI / Planes;
                double th = cap * (0.8 + 0.4 * rnd.NextDouble());
                double tilt = 0.25 * (rnd.NextDouble() - 0.5);       // (skewed a little round its own line)
                double wx = Math.Cos(phi) * ux + Math.Sin(phi) * vx, wy = Math.Cos(phi) * uy + Math.Sin(phi) * vy, wz = Math.Cos(phi) * uz + Math.Sin(phi) * vz;
                double sx = -Math.Sin(phi) * ux + Math.Cos(phi) * vx, sy = -Math.Sin(phi) * uy + Math.Cos(phi) * vy, sz = -Math.Sin(phi) * uz + Math.Cos(phi) * vz;
                double px = -Math.Sin(th) * this.cx + Math.Cos(th) * wx + tilt * sx, py = -Math.Sin(th) * this.cy + Math.Cos(th) * wy + tilt * sy,
                       pz = -Math.Sin(th) * this.cz + Math.Cos(th) * wz + tilt * sz;
                double pl = Math.Sqrt(px * px + py * py + pz * pz);
                nx[i] = px / pl; ny[i] = py / pl; nz[i] = pz / pl;
                nd[i] = radius * (0.07 + 0.08 * rnd.NextDouble());
            }
            // the tip where the core was, broken off: a last plane across the back, a little skewed
            {
                double px = -this.cx + 0.2 * ux - 0.1 * vx, py = -this.cy + 0.2 * uy - 0.1 * vy, pz = -this.cz + 0.2 * uz - 0.1 * vz;
                double pl = Math.Sqrt(px * px + py * py + pz * pz);
                nx[Planes] = px / pl; ny[Planes] = py / pl; nz[Planes] = pz / pl; nd[Planes] = radius * 0.03;
            }
        }

        public struct Sample
        {
            public double Height;     // from the centre (m)
            public double Grey;       // the rock's brightness, 0-1
            public double Glow;       // molten, 0-1
            public double Crumble;    // how far its crumbling edge is broken down here, 0-1
            public double Face;       // a broken face (1), not the KSC's (0)
            public bool OnCap;        // on what's left of Kerbin's own surface
        }

        /// <summary>The angle (rad) from the KSC's direction to this one (unit).</summary>
        public double Angle(double x, double y, double z) => Math.Acos(Math.Max(-1, Math.Min(1, x * cx + y * cy + z * cz)));

        /// <summary>How far (m) from the centre this direction (unit) meets the nearest fracture plane (the broken faces),
        /// a little uneven (so the edge isn't a ruled line); very far if it meets none.</summary>
        public double Broken(double x, double y, double z)
        {
            double h = double.MaxValue;
            // (quickly: if no plane can come within reach even after the wobble below, it's on the KSC's face)
            bool near = false;
            for (int i = 0; i <= Planes && !near; i++)
                if (x * nx[i] + y * ny[i] + z * nz[i] + 0.1 > nd[i] / (Radius * 1.12)) near = true;
            if (!near) return h;
            double ox = x, oy = y, oz = z;
            // (the planes' lines on the surface jagged: the direction wobbled, and shifted block by block, so chunks look
            // bitten out of the edge)
            x += 0.035 * (Fbm(ox * 6, oy * 6, oz * 6, 2, 26) - 0.5) + 0.05 * (Block(ox * 11, oy * 11, oz * 11, 27) - 0.5) + 0.02 * (Block(ox * 30, oy * 30, oz * 30, 30) - 0.5);
            y += 0.035 * (Fbm(ox * 6 + 17, oy * 6, oz * 6, 2, 28) - 0.5) + 0.05 * (Block(ox * 11, oy * 11, oz * 11, 29) - 0.5) + 0.02 * (Block(ox * 30, oy * 30, oz * 30, 31) - 0.5);
            z += 0.035 * (Fbm(ox * 6, oy * 6 + 17, oz * 6, 2, 32) - 0.5) + 0.05 * (Block(ox * 11, oy * 11, oz * 11, 33) - 0.5) + 0.02 * (Block(ox * 30, oy * 30, oz * 30, 34) - 0.5);
            for (int i = 0; i <= Planes; i++)
            {
                double dn = x * nx[i] + y * ny[i] + z * nz[i];
                if (dn <= 1e-6) continue;
                double r = nd[i] / dn;
                if (r < h) h = r;
            }
            if (h > Radius * 1.3) return h;
            // uneven, and crumbled into blocks: big slabs, and smaller ones on them
            x = ox; y = oy; z = oz;
            return h * (1 + 0.05 * (Fbm(x * 3, y * 3, z * 3, 3, 1) - 0.5) + 0.008 * (Fbm(x * 16, y * 16, z * 16, 2, 2) - 0.5)
                          + 0.07 * (Block(x * 7, y * 7, z * 7, 25) - 0.5) + 0.035 * (Block(x * 18, y * 18, z * 18, 20) - 0.5)
                          + 0.014 * (Block(x * 45, y * 45, z * 45, 21) - 0.5));
        }

        /// <summary>This direction (unit) is on the chunk's KSC face (not its broken sides).</summary>
        public bool OnCap(double x, double y, double z) => Broken(x, y, z) >= Radius;

        /// <summary>The surface in this direction (unit), given the height Kerbin's own terrain would have there.</summary>
        public Sample At(double x, double y, double z, double h0)
        {
            var s = new Sample();
            double th = Angle(x, y, z);
            double hb = th < Cap * 0.6 ? double.MaxValue : Broken(x, y, z);     // (well inside: no plane comes that near)
            double h = h0, grey;
            if (hb >= h0)
            {
                s.OnCap = true;
                Face(x, y, z, out double up, out grey, out double crack);
                h += up; s.Glow = Molten(crack);
                // its edge crumbling away: blocks broken off and sunk, more of them nearer the edge
                double m = (hb - h0) / (Radius * 0.03);
                if (m < 1)
                {
                    double k = Math.Pow(1 - m, 1.5);
                    double drop = Block(x * 50, y * 50, z * 50, 22), drop2 = Block(x * 140, y * 140, z * 140, 23);
                    h -= Radius * k * (0.022 * drop + 0.006 * drop2);
                    s.Crumble = k * drop; grey -= 0.13 * s.Crumble;
                }
            }
            else
            {
                // a broken face: rough and ridged, rising in from the edge (no lip at the edge), down to the blunt end
                double depth = h0 - hb;
                s.Face = Smooth(0, Radius * 0.02, depth);
                double ridge = 1 - Math.Abs(2 * Fbm(x * 9, y * 9, z * 9, 3, 5) - 1);
                double relief = Radius * (0.012 * (ridge - 0.5) + 0.004 * (Fbm(x * 40, y * 40, z * 40, 2, 6) - 0.5));
                h = Math.Max(hb + relief * Smooth(0, Radius * 0.04, depth), CoreRadius * 0.5);
                grey = 0.21 + 0.07 * (ridge - 0.5);
                // deep inside, where the core was: still molten, glowing brighter the deeper, fading out up the faces
                double core = Smooth(0.75, 0.15, h / Radius) * s.Face;
                if (core > 0) { s.Glow = 0.8 * core; grey *= 1 - 0.5 * core; }
            }
            s.Height = h; s.Grey = Math.Max(0.03, Math.Min(1, grey));
            return s;
        }

        // ---- The KSC face: craters and cracks ----

        /// <summary>How far the map of the KSC face reaches from its middle, on the plane touching the KSC (radii).</summary>
        public const double MapReach = 0.78;

        /// <summary>This direction (unit) on the plane touching the KSC (radii); false if it's round the other side.</summary>
        public bool ToMap(double x, double y, double z, out double a, out double b)
        {
            double c = x * cx + y * cy + z * cz;
            if (c < 0.4) { a = b = 0; return false; }
            a = (x * ux + y * uy + z * uz) / c; b = (x * vx + y * vy + z * vz) / c;
            return true;
        }

        /// <summary>The direction (unit) at this place on the map.</summary>
        public void FromMap(double a, double b, out double x, out double y, out double z)
        {
            x = cx + a * ux + b * vx; y = cy + a * uy + b * vy; z = cz + a * uz + b * vz;
            double l = Math.Sqrt(x * x + y * y + z * z); x /= l; y /= l; z /= l;
        }

        /// <summary>The map's axes and middle, for the shader.</summary>
        public void Axes(double[] u, double[] v, double[] c)
        { u[0] = ux; u[1] = uy; u[2] = uz; v[0] = vx; v[1] = vy; v[2] = vz; c[0] = cx; c[1] = cy; c[2] = cz; }

        /// <summary>The KSC face in this direction (unit): how far craters and cracks raise or sink Kerbin's own ground (m),
        /// the rock's brightness, and how near a crack's middle it is in the crack's half-widths (0: in the middle; 9: none
        /// near).</summary>
        public void Face(double x, double y, double z, out double up, out double grey, out double crack)
        {
            up = 0; crack = 9;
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
                double deep = 0;
                foreach (int i in near)
                {
                    Split c = splits[i];
                    double ex = c.X1 - c.X0, ey = c.Y1 - c.Y0, k = ((a - c.X0) * ex + (b - c.Y0) * ey) / (ex * ex + ey * ey);
                    k = k < 0 ? 0 : k > 1 ? 1 : k;
                    double dx = a - c.X0 - k * ex, dy = b - c.Y0 - k * ey, w = c.W0 + (c.W1 - c.W0) * k;
                    double e = Math.Sqrt(dx * dx + dy * dy) / w;
                    if (e < crack) crack = e;
                    if (e < 1.6) deep = Math.Max(deep, w * Radius * 0.42 * Smooth(1.6, 0.2, e));
                }
                up -= Math.Min(deep, 600);
                if (crack < 3.5) grey *= 1 - 0.5 * Smooth(3.5, 0.8, crack);
            }
        }

        /// <summary>The map of the KSC face for the shader, n x n RGBA: brightness (/0.6), how molten, and its slopes along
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
                    ups[k] = (float)up; px[k * 4] = B(grey / 0.6); px[k * 4 + 1] = B(Molten(crack));
                }
            });
            System.Threading.Tasks.Parallel.For(0, n, how, j =>
            {
                for (int i = 0; i < n; i++)
                {
                    int k = j * n + i, i0 = Math.Max(i - 1, 0), i1 = Math.Min(i + 1, n - 1), j0 = Math.Max(j - 1, 0), j1 = Math.Min(j + 1, n - 1);
                    double a = M(i), b = M(j), step = 2 * MapReach / n * Radius / Math.Pow(1 + a * a + b * b, 0.75);   // (m a texel)
                    px[k * 4 + 2] = B(0.5 + 0.5 / 1.4 * (ups[j * n + i1] - ups[j * n + i0]) / ((i1 - i0) * step));
                    px[k * 4 + 3] = B(0.5 + 0.5 / 1.4 * (ups[j1 * n + i] - ups[j0 * n + i]) / ((j1 - j0) * step));
                }
            });
            return px;
        }

        /// <summary>How molten (0-1) it is this many half-widths from a crack's middle.</summary>
        public static double Molten(double crack) { double p = Math.Max(0, 1 - crack); return Math.Min(1, 1.6 * p); }

        const double PitReach = 1.7;            // a crater's rim falls away to nothing this many radii out
        struct Pit { public double X, Y, Z, R, Depth, Floor, Rim, Peak, Fresh; }     // (R in radii; the rest m)
        struct Split { public double X0, Y0, X1, Y1, W0, W1; }                       // (on the map; half-widths)
        readonly List<Pit> pits = new List<Pit>();
        readonly List<Split> splits = new List<Split>();
        readonly Grid craterGrid = new Grid(0.02), crackGrid = new Grid(0.006);

        // What's near each place on the map: which craters or cracks touch each square of it.
        sealed class Grid
        {
            readonly double cell; readonly int n; readonly List<int>[] at;
            public Grid(double cell) { this.cell = cell; n = (int)Math.Ceiling(2 * MapReach / cell); at = new List<int>[n * n]; }
            int I(double v) => (int)Math.Floor((v + MapReach) / cell);
            public List<int> At(double a, double b) { int i = I(a), j = I(b); return i < 0 || j < 0 || i >= n || j >= n ? null : at[j * n + i]; }
            public void Add(int id, double x0, double y0, double x1, double y1, double reach)
            {
                int i0 = Math.Max(0, I(Math.Min(x0, x1) - reach)), i1 = Math.Min(n - 1, I(Math.Max(x0, x1) + reach));
                int j0 = Math.Max(0, I(Math.Min(y0, y1) - reach)), j1 = Math.Min(n - 1, I(Math.Max(y0, y1) + reach));
                for (int j = j0; j <= j1; j++) for (int i = i0; i <= i1; i++) (at[j * n + i] ?? (at[j * n + i] = new List<int>())).Add(id);
            }
        }

        void Lay()
        {
            var rnd = new Random((int)seed ^ 5381);
            double Rn(double a, double b) => a + (b - a) * rnd.NextDouble();
            // craters, the big ones first (not on top of each other, nor near the KSC)
            void Craters(int count, double least, double most, double power, double depth, double floor, double apart, bool peaks)
            {
                for (int i = 0; i < count; i++)
                {
                    double r = Math.Sqrt(rnd.NextDouble()) * 0.72, f = Rn(0, 2 * Math.PI), a = r * Math.Cos(f), b = r * Math.Sin(f);
                    double size = least * Math.Pow(most / least, Math.Pow(rnd.NextDouble(), power)), old = rnd.NextDouble();
                    if (Math.Atan(r) - size * PitReach < KeepClear) continue;
                    FromMap(a, b, out double x, out double y, out double z);
                    bool clash = false;
                    if (apart > 0) foreach (Pit o in pits) { double dx = o.X - x, dy = o.Y - y, dz = o.Z - z; if (dx * dx + dy * dy + dz * dz < Math.Pow((o.R + size) * apart, 2)) { clash = true; break; } }
                    if (clash) continue;
                    double deep = size * Radius * depth * (1 - 0.5 * old);
                    pits.Add(new Pit { X = x, Y = y, Z = z, R = size, Depth = deep, Floor = floor, Rim = deep * 0.28, Peak = peaks && size > 0.02 ? deep * 0.5 : 0, Fresh = 0.09 * (1 - old) });
                    craterGrid.Add(pits.Count - 1, a, b, a, b, size * PitReach * (1 + r * r) * 1.05);
                }
            }
            Craters(60, 0.018, 0.055, 1.6, 0.075, 0.55, 1.15, true);          // 11-33 km
            Craters(420, 0.005, 0.016, 1.5, 0.12, 0.35, 0.95, false);         // 3-10 km
            Craters(2600, 0.0011, 0.0045, 1.6, 0.16, 0.1, 0, false);          // 0.7-3 km

            double m = 1 / Radius;
            // cracks: long ones in from the edge towards the middle, forking; a few right across; short fine ones between
            void Crack(double a, double b, double head, double len, double w0, double w1, double aim, int depth)
            {
                double done = 0, dir = head;
                while (done < len)
                {
                    double step = Math.Min(len - done, Rn(0.004, 0.017) * (depth == 0 ? 1.2 : 0.8));
                    // (jagged: each stretch its own way, the whole heading where it was going)
                    dir = head + Rn(-0.85, 0.85);
                    double na = a + Math.Cos(dir) * step, nb = b + Math.Sin(dir) * step;
                    double clear = Smooth(KeepClear * 1.1, KeepClear * 2, Math.Sqrt(na * na + nb * nb));
                    if (clear <= 0.02) return;
                    double wa = (w0 + (w1 - w0) * done / len) * clear * Rn(0.8, 1.2), wb = (w0 + (w1 - w0) * (done + step) / len) * clear;
                    if (Math.Abs(na) < MapReach && Math.Abs(nb) < MapReach)
                    {
                        splits.Add(new Split { X0 = a, Y0 = b, X1 = na, Y1 = nb, W0 = Math.Max(wa, 1e-5), W1 = Math.Max(wb, 1e-5) });
                        crackGrid.Add(splits.Count - 1, a, b, na, nb, 4 * Math.Max(wa, wb));
                    }
                    a = na; b = nb; done += step;
                    head += Rn(-0.16, 0.16) + aim * 0.05;
                    if (depth < 3 && len - done > 0.03 && rnd.NextDouble() < (depth == 0 ? 0.16 : 0.10))
                    {
                        double w = (w0 + (w1 - w0) * done / len) * Rn(0.4, 0.75);
                        Crack(a, b, head + Rn(0.4, 1.1) * (rnd.NextDouble() < 0.5 ? -1 : 1), (len - done) * Rn(0.25, 0.7), w, Math.Max(w * 0.15, 110 * m), 0, depth + 1);
                    }
                }
            }
            for (int i = 0; i < 9; i++)
            {
                double f = (i + Rn(-0.3, 0.3)) * 2 * Math.PI / 9, r = 0.74;
                Crack(r * Math.Cos(f), r * Math.Sin(f), f + Math.PI + Rn(-0.45, 0.45), Rn(0.4, 0.72), Rn(900, 1500) * m, 180 * m, 0, 0);
            }
            for (int i = 0; i < 3; i++)
            {
                double f = Rn(0, 2 * Math.PI), r = 0.74, off = Rn(0.3, 0.55) * (i % 2 == 0 ? 1 : -1);
                Crack(r * Math.Cos(f), r * Math.Sin(f), f + Math.PI + off, 1.4, Rn(700, 1100) * m, 500 * m, 0, 0);
            }
            for (int i = 0; i < 150; i++)
            {
                double r = Math.Sqrt(Rn(0.01, 1)) * 0.7, f = Rn(0, 2 * Math.PI);
                Crack(r * Math.Cos(f), r * Math.Sin(f), Rn(0, 2 * Math.PI), Rn(0.02, 0.09), Rn(170, 380) * m, 110 * m, 0, 2);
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

        static double Lerp(double a, double b, double t) => a + (b - a) * t;
        static double Smooth(double e0, double e1, double x) { double t = Math.Max(0, Math.Min(1, (x - e0) / (e1 - e0))); return t * t * (3 - 2 * t); }
    }
}
