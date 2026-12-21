using System;

namespace FarFutureWeaponry.Core
{
    /// <summary>
    /// The shape and surface of what's left of Kerbin: about a tenth of it, a wedge around the KSC.
    /// <para>The body keeps its centre (its terrain is a height above that centre in each direction).</para>
    /// <para>Within <see cref="Cap"/> radians of the KSC the surface is Kerbin's own, dry, with two exceptions:</para>
    /// <list type="bullet">
    /// <item>small craters, and some big ones;</item>
    /// <item>a network of big cracks (trenches, molten in their depths: <see cref="Sample.Glow"/>) and finer ones.</item>
    /// </list>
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
            public double Glow;       // molten crack, 0-1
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
            double clear = Smooth(KeepClear, KeepClear * 2, th);
            double h = h0, grey, face = 0;
            double fine = Value(x * 400, y * 400, z * 400, 3) - 0.5;
            if (hb >= h0)
            {
                s.OnCap = true;
                grey = 0.31 + 0.10 * (Fbm(x * 40, y * 40, z * 40, 2, 4) - 0.5) + 0.06 * fine;
                // its edge crumbling away: blocks broken off and sunk, more of them nearer the edge
                double m = (hb - h0) / (Radius * 0.05);
                if (m < 1)
                {
                    double k = Math.Pow(1 - m, 1.5);
                    double drop = Block(x * 50, y * 50, z * 50, 22), drop2 = Block(x * 140, y * 140, z * 140, 23);
                    h -= Radius * k * (0.03 * drop + 0.01 * drop2);
                    grey -= 0.1 * k * drop;
                }
            }
            else
            {
                // a broken face: rough and ridged, rising in from the edge (no lip at the edge), down to the blunt end
                double depth = h0 - hb;
                face = Smooth(0, Radius * 0.04, depth);
                double ridge = 1 - Math.Abs(2 * Fbm(x * 9, y * 9, z * 9, 3, 5) - 1);
                double relief = Radius * (0.012 * (ridge - 0.5) + 0.004 * (Fbm(x * 40, y * 40, z * 40, 2, 6) - 0.5));
                h = Math.Max(hb + relief * face, CoreRadius * 0.5);
                grey = 0.19 + 0.08 * (Fbm(x * 30, y * 30, z * 30, 2, 7) - 0.5) + 0.05 * fine + 0.07 * (ridge - 0.5);
                // deep inside, where the core was: still molten, glowing brighter the deeper, fading out to the faces' cracks
                double core = Smooth(0.75, 0.15, h / Radius) * face;
                if (core > 0)
                {
                    double mottle = 0.65 + 0.35 * Fbm(x * 20, y * 20, z * 20, 3, 24);
                    s.Glow = Math.Max(s.Glow, 0.95 * core * mottle);
                    grey *= 1 - 0.5 * core;
                }
            }

            // craters: small ones everywhere, some big ones
            Crater(x * 150, y * 150, z * 150, 0.5, 0.12, 0.25, Radius / 150, 0.30, 300, ref h, ref grey, clear);
            Crater(x * 30, y * 30, z * 30, 0.22, 0.15, 0.22, Radius / 30, 0.22, 400, ref h, ref grey, clear);

            // cracks: long jagged lines (where a noise field crosses its middle value), a few big ones splitting the
            // whole chunk and more, smaller ones in patches (everywhere on the broken faces); molten in their depths, the
            // rock darkened along them
            if (clear > 0)
            {
                double wx = x + 0.02 * (Value(x * 7 + 31, y * 7, z * 7, 8) - 0.5), wy = y + 0.02 * (Value(x * 7, y * 7 + 31, z * 7, 9) - 0.5),
                       wz = z + 0.02 * (Value(x * 7, y * 7, z * 7 + 31, 10) - 0.5);
                Crack(Fbm(wx * 4, wy * 4, wz * 4, 6, 14), 0.009 + 0.006 * face, 650, 1, 1, ref h, ref grey, ref s.Glow, clear);
                double patch = Math.Max(Smooth(0.38, 0.52, Fbm(x * 2.5 + 77, y * 2.5, z * 2.5, 2, 13)), face);
                if (patch > 0) Crack(Fbm(wx * 13, wy * 13, wz * 13, 5, 16), 0.011, 220, 0.75, patch, ref h, ref grey, ref s.Glow, clear);
            }
            s.Height = h; s.Grey = Math.Max(0.03, Math.Min(1, grey));
            return s;
        }

        // A crack where this noise value n is near 0.5: half-width w (in noise value), this deep (m) in the middle.
        static void Crack(double n, double w, double depth, double glow, double mask, ref double h, ref double grey, ref double g, double clear)
        {
            double e = Math.Abs(n - 0.5);
            if (e >= w * 2.5) return;
            double p = Math.Max(0, 1 - e / w), fringe = 1 - e / (w * 2.5);
            double k = mask * clear;
            h -= depth * Math.Sqrt(p) * k;
            g = Math.Max(g, glow * p * p * k);
            grey *= 1 - 0.6 * fringe * k;
        }

        // A crater field: in each cell (of the scaled coordinates) one crater with this chance, radius between rMin and rMin+rSpan
        // cells (cell = cellM metres), depth this share of its radius; a raised rim; floors darker.
        void Crater(double x, double y, double z, double chance, double rMin, double rSpan, double cellM, double depthShare, uint salt,
                    ref double h, ref double grey, double clear)
        {
            if (clear <= 0) return;
            long i0 = (long)Math.Floor(x), j0 = (long)Math.Floor(y), k0 = (long)Math.Floor(z);
            long i1 = x - i0 < 0.5 ? i0 - 1 : i0 + 1, j1 = y - j0 < 0.5 ? j0 - 1 : j0 + 1, k1 = z - k0 < 0.5 ? k0 - 1 : k0 + 1;
            for (int c = 0; c < 8; c++)
            {
                long i = (c & 1) == 0 ? i0 : i1, j = (c & 2) == 0 ? j0 : j1, k = (c & 4) == 0 ? k0 : k1;
                if (Hash(i, j, k, salt + 3) >= chance) continue;
                // (the crater's centre: in the middle half of its cell, so it reaches no further than the next cell)
                double px = i + 0.25 + 0.5 * Hash(i, j, k, salt), py = j + 0.25 + 0.5 * Hash(i, j, k, salt + 1), pz = k + 0.25 + 0.5 * Hash(i, j, k, salt + 2);
                double f1 = Math.Sqrt((px - x) * (px - x) + (py - y) * (py - y) + (pz - z) * (pz - z));
                double rc = rMin + rSpan * Hash(i, j, k, salt + 4), q = f1 / rc;
                if (q > 1.35) continue;
                double depth = depthShare * rc * cellM;
                if (q < 1) { h -= depth * (1 - q * q) * clear; grey -= 0.08 * (1 - q * q) * clear; }
                double rim = Math.Exp(-((q - 1) / 0.15) * ((q - 1) / 0.15));
                h += 0.12 * depth * rim * clear; grey += 0.04 * rim * clear;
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
