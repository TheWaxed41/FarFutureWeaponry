using System;
using System.Collections.Generic;

namespace FarFutureWeaponry.Core
{
    public enum TubeBody { Plain, Ribbed, Armoured, Canister }
    public enum TubeHatch { Lid, Shutter, Iris, Cap }

    /// <summary>A mesh being built: positions, normals, UVs and triangles (Unity's axes: +Y up the tube).</summary>
    public sealed class MeshData
    {
        public readonly List<float> V = new List<float>(), N = new List<float>(), UV = new List<float>();
        public readonly List<int> T = new List<int>();
        public int Count => V.Count / 3;

        public int Vert(double[] p, double[] n, double u, double v)
        {
            V.Add((float)p[0]); V.Add((float)p[1]); V.Add((float)p[2]);
            double l = Math.Sqrt(n[0] * n[0] + n[1] * n[1] + n[2] * n[2]);
            if (l < 1e-12) { n = new double[] { 0, 1, 0 }; l = 1; }
            N.Add((float)(n[0] / l)); N.Add((float)(n[1] / l)); N.Add((float)(n[2] / l));
            UV.Add((float)u); UV.Add((float)v);
            return Count - 1;
        }

        double[] P(int i) => new double[] { V[3 * i], V[3 * i + 1], V[3 * i + 2] };
        double[] Nm(int i) => new double[] { N[3 * i], N[3 * i + 1], N[3 * i + 2] };

        /// <summary>A triangle facing the way its vertices' normals point (Unity: front where cross(b-a, c-a) points).</summary>
        public void Tri(int a, int b, int c)
        {
            double[] pa = P(a), pb = P(b), pc = P(c);
            double[] cr = Geo.Cross(Geo.Sub(pb, pa), Geo.Sub(pc, pa));
            double[] n = Geo.Add(Geo.Add(Nm(a), Nm(b)), Nm(c));
            if (Geo.Dot(cr, n) < 0) { int t = b; b = c; c = t; }
            T.Add(a); T.Add(b); T.Add(c);
        }

        public void Quad(int a, int b, int c, int d) { Tri(a, b, c); Tri(a, c, d); }

        /// <summary>A flat polygon (convex, vertices in order) with one normal, UVs from a function of the position.</summary>
        public void Polygon(IList<double[]> pts, double[] normal, Func<double[], double[]> uv)
        {
            var idx = new int[pts.Count];
            for (int i = 0; i < pts.Count; i++) { double[] t = uv(pts[i]); idx[i] = Vert(pts[i], normal, t[0], t[1]); }
            for (int i = 1; i + 1 < pts.Count; i++) Tri(idx[0], idx[i], idx[i + 1]);
        }

        public void Append(MeshData o)
        {
            int b = Count;
            V.AddRange(o.V); N.AddRange(o.N); UV.AddRange(o.UV);
            foreach (int t in o.T) T.Add(t + b);
        }
    }

    /// <summary>A moving part of the hatch: its mesh is built in place (closed); it turns about Axis through Pivot by Angle
    /// degrees, or slides by Slide, to open. A Cap blows off instead.</summary>
    public sealed class TubePiece
    {
        public string Name;
        public MeshData Mesh = new MeshData();
        public double[] Pivot = { 0, 0, 0 }, Axis = { 1, 0, 0 }, Slide = { 0, 0, 0 };
        public double Angle;
        public bool BlowsOff;
    }

    /// <summary>A box collider: centre, full size (x across, y along the tube, z outwards), turned Yaw degrees about +Y.</summary>
    public struct TubeBox { public double[] Centre, Size; public double Yaw; }

    public sealed class TubeModel
    {
        public MeshData Body = new MeshData();
        public readonly List<TubePiece> Hatch = new List<TubePiece>();
        public readonly List<TubeBox> Colliders = new List<TubeBox>();
        public double Bore, Outer, Floor, Length, OpenSeconds;
    }

    static class Geo
    {
        public static double Dot(double[] a, double[] b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2];
        public static double[] Cross(double[] a, double[] b) => new[] { a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0] };
        public static double[] Sub(double[] a, double[] b) => new[] { a[0] - b[0], a[1] - b[1], a[2] - b[2] };
        public static double[] Add(double[] a, double[] b) => new[] { a[0] + b[0], a[1] + b[1], a[2] + b[2] };
        public static double[] Mul(double[] a, double k) => new[] { a[0] * k, a[1] * k, a[2] * k };
        public static double[] Lerp(double[] a, double[] b, double t) => new[] { a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t, a[2] + (b[2] - a[2]) * t };
        public static double Len(double[] a) => Math.Sqrt(Dot(a, a));
        public static double[] Norm(double[] a) { double l = Len(a); return l > 1e-12 ? Mul(a, 1 / l) : new double[] { 0, 1, 0 }; }
        public static double[] V(double x, double y, double z) => new[] { x, y, z };
    }

    /// <summary>
    /// The LT-12 Adjustable Missile Tube (1.8.0): its procedural mesh. The tube stands on its base (y = 0) and opens at
    /// y = Length; the bore is round, or square with chamfered corners. One texture atlas (models/MissileTube/build.py
    /// paints it to the regions below) for every style. All sizes follow the bore radius, so a small tube and a large one
    /// look alike.
    /// </summary>
    public static class MissileTube
    {
        public const double MinRadius = 0.1, MaxRadius = 5, MinLength = 0.5, MaxLength = 30;

        // Atlas regions (u0, v0, u1, v1); the same table is in models/MissileTube/build.py.
        public static readonly double[] RegWall = { 0.00, 0.50, 0.50, 1.00 };     // outer wall panel (seams at its top/bottom)
        public static readonly double[] RegRib = { 0.50, 0.875, 1.00, 1.00 };     // rib band (across v: bevel, face, bevel)
        public static readonly double[] RegHazard = { 0.50, 0.75, 1.00, 0.875 };  // yellow/black stripes
        public static readonly double[] RegArmour = { 0.50, 0.50, 0.75, 0.75 };   // one armour plate, bolted at the corners
        public static readonly double[] RegPanel = { 0.75, 0.50, 1.00, 0.75 };    // canister stencil panel (BOBLEFT / LT-12)
        public static readonly double[] RegBore = { 0.00, 0.25, 0.25, 0.50 };     // the bore's sooty inside
        public static readonly double[] RegHatch = { 0.25, 0.25, 0.50, 0.50 };    // hatch top (round design in the square)
        public static readonly double[] RegPetal = { 0.50, 0.25, 0.75, 0.50 };    // an iris petal (u across, v centre -> rim)
        public static readonly double[] RegMetal = { 0.75, 0.25, 1.00, 0.50 };    // plain steel: rails, hinges, bars
        public static readonly double[] RegDark = { 0.00, 0.00, 0.25, 0.25 };     // dark undersides, the base
        public static readonly double[] RegCap = { 0.25, 0.00, 0.50, 0.25 };      // the blow-out cap (round design)
        public static readonly double[] RegFloor = { 0.50, 0.00, 0.75, 0.25 };    // the ejector pad on the floor
        public static readonly double[] RegTrim = { 0.75, 0.00, 1.00, 0.25 };     // collars and the lip

        const double Inset = 2.0 / 1024;    // keep two texels off a region's edge (no bleeding from the next one)

        static double U(double[] reg, double s) => reg[0] + Inset + (reg[2] - reg[0] - 2 * Inset) * Math.Max(0, Math.Min(1, s));
        static double Vv(double[] reg, double t) => reg[1] + Inset + (reg[3] - reg[1] - 2 * Inset) * Math.Max(0, Math.Min(1, t));
        static double[] UV(double[] reg, double s, double t) => new[] { U(reg, s), Vv(reg, t) };

        public static double Wall(double r) => Clamp(0.012 + 0.06 * r, 0.015, 0.35);
        public static double FloorHeight(double r, double length) => Math.Min(Clamp(0.03 + 0.06 * r, 0.03, 0.3), 0.2 * length);
        public static double LipOut(double r) => Clamp(0.06 * (r + Wall(r)), 0.008, 0.2);
        public static double HatchThick(double r) => Clamp(0.07 * (r + Wall(r)), 0.012, 0.25);

        /// <summary>Seconds for the hatch to open (or close); the cap goes at once.</summary>
        public static double OpenSeconds(double r, TubeHatch h) => h == TubeHatch.Cap ? 0.1 : 0.35 + 0.15 * Math.Sqrt(r + Wall(r));

        public static double Mass(double r, double length, bool square, TubeBody body)
        {
            double area = Perimeter(square, r + Wall(r)) * length + 2 * Area(square, r + Wall(r));
            double k = body == TubeBody.Ribbed ? 1.15 : body == TubeBody.Armoured ? 1.8 : body == TubeBody.Canister ? 1.25 : 1;
            return 0.012 * area * k;        // t (about 1.5 mm of steel, plus fittings)
        }

        public static double Cost(double r, double length, bool square, TubeBody body) => 150 + 35 * Mass(r, length, square, body) / 0.012;

        /// <summary>Seconds a missile pushed out at speed takes to clear the mouth from the floor.</summary>
        public static double ClearTime(double r, double length, double speed) => (length - FloorHeight(r, length) + 0.3) / Math.Max(0.5, speed);

        /// <summary>The tube that fits a missile (its radius about its axis and its length), with a little room.</summary>
        public static double[] FitTo(double missileRadius, double missileLength)
        {
            double r = Clamp(Math.Ceiling((missileRadius + Math.Max(0.02, 0.05 * missileRadius)) * 100) / 100, MinRadius, MaxRadius);
            double l = Clamp(Math.Ceiling((FloorHeight(r, 30) + missileLength + Math.Max(0.05, 0.03 * missileLength)) * 100) / 100, MinLength, MaxLength);
            return new[] { r, l };
        }

        public static double Perimeter(bool square, double half)
        {
            if (!square) return 2 * Math.PI * half;
            double c = Chamfer(half);
            return 4 * 2 * (half - c) + 4 * c * Math.Sqrt(2);
        }

        static double Area(bool square, double half) => square ? 4 * half * half - 2 * Chamfer(half) * Chamfer(half) : Math.PI * half * half;
        static double Chamfer(double half) => 0.18 * half;
        static double Clamp(double x, double a, double b) => Math.Max(a, Math.Min(b, x));

        // ---- sections: closed loops round the axis, as edges with a normal at each end ----

        struct Pt { public double X, Z, Nx, Nz; }

        /// <summary>The loop at a given half-size (radius, or half-width for square), as points; a square repeats each corner
        /// point so its faces are flat.</summary>
        static List<Pt[]> Section(bool square, double half, int segs)
        {
            var edges = new List<Pt[]>();
            if (!square)
            {
                for (int i = 0; i < segs; i++)
                {
                    double a0 = 2 * Math.PI * i / segs, a1 = 2 * Math.PI * (i + 1) / segs;
                    edges.Add(new[]
                    {
                        new Pt { X = half * Math.Cos(a0), Z = half * Math.Sin(a0), Nx = Math.Cos(a0), Nz = Math.Sin(a0) },
                        new Pt { X = half * Math.Cos(a1), Z = half * Math.Sin(a1), Nx = Math.Cos(a1), Nz = Math.Sin(a1) },
                    });
                }
                return edges;
            }
            double c = Chamfer(half);
            var corners = new List<double[]>();
            // anticlockwise from +X, the same way round as the circle (angle from +X towards +Z)
            double[][] cs =
            {
                new[] { half, -half + c }, new[] { half, half - c }, new[] { half - c, half }, new[] { -half + c, half },
                new[] { -half, half - c }, new[] { -half, -half + c }, new[] { -half + c, -half }, new[] { half - c, -half },
            };
            for (int i = 0; i < 8; i++)
            {
                double[] a = cs[i], b = cs[(i + 1) % 8];
                double dx = b[0] - a[0], dz = b[1] - a[1], l = Math.Sqrt(dx * dx + dz * dz);
                double nx = dz / l, nz = -dx / l;                  // the outward normal (the loop runs anticlockwise)
                if (nx * (a[0] + b[0]) + nz * (a[1] + b[1]) < 0) { nx = -nx; nz = -nz; }
                edges.Add(new[] { new Pt { X = a[0], Z = a[1], Nx = nx, Nz = nz }, new Pt { X = b[0], Z = b[1], Nx = nx, Nz = nz } });
            }
            return edges;
        }

        static int Segs(double half) => (int)Clamp(Math.Round(24 + 8 * half), 24, 64);

        /// <summary>
        /// A band of the loop between two heights, its texture tiled: across the loop every tileU metres, up it in rows of
        /// about tileV metres (each row is the whole region, top to bottom). inward: faces the axis (the bore).
        /// </summary>
        static void Band(MeshData m, List<Pt[]> loop, double y0, double y1, double[] reg, double tileU, double tileV, bool inward = false, double grow = 0)
        {
            double h = y1 - y0;
            if (h <= 1e-6) return;
            int rows = Math.Max(1, (int)Math.Round(h / Math.Max(1e-3, tileV)));
            double s = 0;
            foreach (Pt[] e in loop)
            {
                double ex = e[1].X - e[0].X, ez = e[1].Z - e[0].Z, len = Math.Sqrt(ex * ex + ez * ez);
                if (len < 1e-9) continue;
                // split the edge where the tiles change
                var cuts = new List<double> { 0 };
                double next = (Math.Floor(s / tileU + 1e-9) + 1) * tileU;
                while (next < s + len - 1e-9) { cuts.Add((next - s) / len); next += tileU; }
                cuts.Add(1);
                for (int k = 0; k + 1 < cuts.Count; k++)
                {
                    double ta = cuts[k], tb = cuts[k + 1];
                    double sa = s + ta * len, sb = s + tb * len;
                    double tile = Math.Floor((sa + sb) / 2 / tileU);
                    double ua = sa / tileU - tile, ub = sb / tileU - tile;
                    double[] pa = { e[0].X + ex * ta, 0, e[0].Z + ez * ta }, pb = { e[0].X + ex * tb, 0, e[0].Z + ez * tb };
                    double[] na = Geo.Norm(Geo.V(e[0].Nx + (e[1].Nx - e[0].Nx) * ta, 0, e[0].Nz + (e[1].Nz - e[0].Nz) * ta));
                    double[] nb = Geo.Norm(Geo.V(e[0].Nx + (e[1].Nx - e[0].Nx) * tb, 0, e[0].Nz + (e[1].Nz - e[0].Nz) * tb));
                    if (grow != 0) { pa = Geo.Add(pa, Geo.Mul(na, grow)); pb = Geo.Add(pb, Geo.Mul(nb, grow)); }
                    if (inward) { na = Geo.Mul(na, -1); nb = Geo.Mul(nb, -1); }
                    for (int r = 0; r < rows; r++)
                    {
                        double ya = y0 + h * r / rows, yb = y0 + h * (r + 1) / rows;
                        double uA = inward ? 1 - ua : ua, uB = inward ? 1 - ub : ub;
                        int a = m.Vert(Geo.V(pa[0], ya, pa[2]), na, U(reg, uA), Vv(reg, 0));
                        int b = m.Vert(Geo.V(pb[0], ya, pb[2]), nb, U(reg, uB), Vv(reg, 0));
                        int c = m.Vert(Geo.V(pb[0], yb, pb[2]), nb, U(reg, uB), Vv(reg, 1));
                        int d = m.Vert(Geo.V(pa[0], yb, pa[2]), na, U(reg, uA), Vv(reg, 1));
                        m.Quad(a, b, c, d);
                    }
                }
                s += len;
            }
        }

        /// <summary>A sloped band between two loops of the same shape (a bevel, a cone), one row, texture v from 0 to 1 at the
        /// given fraction.</summary>
        static void Slope(MeshData m, List<Pt[]> lo, double ylo, List<Pt[]> hi, double yhi, double[] reg, double tileU, double v0, double v1)
        {
            double s = 0;
            for (int i = 0; i < lo.Count; i++)
            {
                Pt[] a = lo[i], b = hi[i];
                double len = Math.Sqrt(Math.Pow(a[1].X - a[0].X, 2) + Math.Pow(a[1].Z - a[0].Z, 2));
                double tile = Math.Floor((s + len / 2) / tileU);
                double ua = s / tileU - tile, ub = (s + len) / tileU - tile;
                double[] p0 = Geo.V(a[0].X, ylo, a[0].Z), p1 = Geo.V(a[1].X, ylo, a[1].Z), p2 = Geo.V(b[1].X, yhi, b[1].Z), p3 = Geo.V(b[0].X, yhi, b[0].Z);
                // the slope's normal: outward and tipped by the rise
                double[] side = Geo.Sub(p1, p0), up0 = Geo.Sub(p3, p0), up1 = Geo.Sub(p2, p1);
                double[] n0 = Geo.Norm(Geo.Cross(up0, side)), n1 = Geo.Norm(Geo.Cross(up1, side));
                double[] out0 = Geo.V(a[0].Nx, 0, a[0].Nz), out1 = Geo.V(a[1].Nx, 0, a[1].Nz);
                if (Geo.Dot(n0, out0) < 0) n0 = Geo.Mul(n0, -1);
                if (Geo.Dot(n1, out1) < 0) n1 = Geo.Mul(n1, -1);
                // smooth round a circle (blend with the radial normal), flat on a square's faces
                int ia = m.Vert(p0, n0, U(reg, ua), Vv(reg, v0)), ib = m.Vert(p1, n1, U(reg, ub), Vv(reg, v0));
                int ic = m.Vert(p2, n1, U(reg, ub), Vv(reg, v1)), id = m.Vert(p3, n0, U(reg, ua), Vv(reg, v1));
                m.Quad(ia, ib, ic, id);
                s += len;
            }
        }

        /// <summary>A flat ring between two loops of the same shape at one height (up or down), mapped from above.</summary>
        static void Ring(MeshData m, List<Pt[]> inner, List<Pt[]> outer, double y, bool up, double[] reg, double span)
        {
            double[] n = up ? Geo.V(0, 1, 0) : Geo.V(0, -1, 0);
            for (int i = 0; i < inner.Count; i++)
            {
                Pt[] a = inner[i], b = outer[i];
                var pts = new[] { Geo.V(a[0].X, y, a[0].Z), Geo.V(a[1].X, y, a[1].Z), Geo.V(b[1].X, y, b[1].Z), Geo.V(b[0].X, y, b[0].Z) };
                int[] ix = new int[4];
                for (int k = 0; k < 4; k++) ix[k] = m.Vert(pts[k], n, U(reg, pts[k][0] / (2 * span) + 0.5), Vv(reg, pts[k][2] / (2 * span) + 0.5));
                m.Quad(ix[0], ix[1], ix[2], ix[3]);
            }
        }

        /// <summary>A flat disc (the loop filled) at one height, mapped from above onto a region.</summary>
        static void Disc(MeshData m, List<Pt[]> loop, double y, bool up, double[] reg, double span)
        {
            var pts = new List<double[]>();
            foreach (Pt[] e in loop) pts.Add(Geo.V(e[0].X, y, e[0].Z));
            m.Polygon(pts, up ? Geo.V(0, 1, 0) : Geo.V(0, -1, 0), p => UV(reg, p[0] / (2 * span) + 0.5, p[2] / (2 * span) + 0.5));
        }

        /// <summary>A box on three axes (unit vectors), each face the whole region.</summary>
        static void Box(MeshData m, double[] c, double[] ax, double[] ay, double[] az, double hx, double hy, double hz, double[] reg)
        {
            double[][] dirs = { ax, Geo.Mul(ax, -1), ay, Geo.Mul(ay, -1), az, Geo.Mul(az, -1) };
            double[] hs = { hx, hx, hy, hy, hz, hz };
            for (int f = 0; f < 6; f++)
            {
                double[] n = dirs[f];
                double[] u = f < 2 ? ay : f < 4 ? az : ax, v = f < 2 ? az : f < 4 ? ax : ay;
                double hu = f < 2 ? hy : f < 4 ? hz : hx, hv = f < 2 ? hz : f < 4 ? hx : hy;
                double[] fc = Geo.Add(c, Geo.Mul(n, hs[f]));
                var pts = new[]
                {
                    Geo.Add(fc, Geo.Add(Geo.Mul(u, -hu), Geo.Mul(v, -hv))), Geo.Add(fc, Geo.Add(Geo.Mul(u, hu), Geo.Mul(v, -hv))),
                    Geo.Add(fc, Geo.Add(Geo.Mul(u, hu), Geo.Mul(v, hv))), Geo.Add(fc, Geo.Add(Geo.Mul(u, -hu), Geo.Mul(v, hv))),
                };
                int a = m.Vert(pts[0], n, U(reg, 0), Vv(reg, 0)), b = m.Vert(pts[1], n, U(reg, 1), Vv(reg, 0));
                int cc = m.Vert(pts[2], n, U(reg, 1), Vv(reg, 1)), d = m.Vert(pts[3], n, U(reg, 0), Vv(reg, 1));
                m.Quad(a, b, cc, d);
            }
        }

        static readonly double[] X = { 1, 0, 0 }, Y = { 0, 1, 0 }, Z = { 0, 0, 1 };

        /// <summary>A flat plate standing off a face: front quad (the whole region) and four sides back to depth.</summary>
        static void Plate(MeshData m, double[] centre, double[] across, double[] up, double[] outN, double hw, double hh, double depth, double[] reg, double[] sideReg)
        {
            double[] f0 = Geo.Add(centre, Geo.Add(Geo.Mul(across, -hw), Geo.Mul(up, -hh))), f1 = Geo.Add(centre, Geo.Add(Geo.Mul(across, hw), Geo.Mul(up, -hh)));
            double[] f2 = Geo.Add(centre, Geo.Add(Geo.Mul(across, hw), Geo.Mul(up, hh))), f3 = Geo.Add(centre, Geo.Add(Geo.Mul(across, -hw), Geo.Mul(up, hh)));
            int a = m.Vert(f0, outN, U(reg, 0), Vv(reg, 0)), b = m.Vert(f1, outN, U(reg, 1), Vv(reg, 0));
            int c = m.Vert(f2, outN, U(reg, 1), Vv(reg, 1)), d = m.Vert(f3, outN, U(reg, 0), Vv(reg, 1));
            m.Quad(a, b, c, d);
            double[] back = Geo.Mul(outN, -depth);
            double[][] fr = { f0, f1, f2, f3 };
            double[][] sideN = { Geo.Mul(up, -1), across, up, Geo.Mul(across, -1) };
            for (int i = 0; i < 4; i++)
            {
                double[] p = fr[i], q = fr[(i + 1) % 4];
                int i0 = m.Vert(p, sideN[i], U(sideReg, 0), Vv(sideReg, 0)), i1 = m.Vert(q, sideN[i], U(sideReg, 1), Vv(sideReg, 0));
                int i2 = m.Vert(Geo.Add(q, back), sideN[i], U(sideReg, 1), Vv(sideReg, 1)), i3 = m.Vert(Geo.Add(p, back), sideN[i], U(sideReg, 0), Vv(sideReg, 1));
                m.Quad(i0, i1, i2, i3);
            }
        }

        // ---------------------------------------------------------------- the tube

        public static TubeModel Build(double r, double length, bool square, TubeBody body, TubeHatch hatch)
        {
            r = Clamp(r, MinRadius, MaxRadius); length = Clamp(length, MinLength, MaxLength);
            double t = Wall(r), R = r + t, f = FloorHeight(r, length), dl = LipOut(r);
            if (body == TubeBody.Armoured)
            {
                // the collars stand proud of the plates' outer corners
                double pt0 = Clamp(0.05 * (r + t), 0.01, 0.2), reach = r + t + pt0;
                if (!square) reach /= Math.Cos(Math.PI / ArmourFacets(r + t));
                dl = Math.Max(dl * 1.5, reach - (r + t) + 0.3 * pt0);
            }
            double hl = Math.Min(Clamp(0.25 * R, 0.03, 0.6), 0.15 * length), hb = hl;
            int segs = Segs(R);
            var M = new TubeModel { Bore = r, Outer = R + dl, Floor = f, Length = length, OpenSeconds = OpenSeconds(r, hatch) };
            MeshData m = M.Body;
            var bore = Section(square, r, segs);
            var outer = Section(square, R, segs);
            var collar = Section(square, R + dl, segs);
            double span = R + dl;
            double perim = Perimeter(square, R);
            double t0 = Clamp(2.2 * R, 0.4, 4);
            double tileU = perim / Math.Max(1, Math.Round(perim / t0));

            // the bore, its floor and the base
            double boreTile = Perimeter(square, r) / Math.Max(1, Math.Round(Perimeter(square, r) / Clamp(2.2 * r, 0.3, 4)));
            Band(m, bore, f, length, RegBore, boreTile, boreTile, inward: true);
            Disc(m, bore, f, true, RegFloor, r);
            Disc(m, collar, 0, false, RegDark, span);
            // the collars top and bottom, and the lip
            Band(m, collar, 0, hb, RegTrim, tileU, hb * 4);
            Band(m, collar, length - hl, length, RegTrim, tileU, hl * 4);
            Ring(m, outer, collar, hb, true, RegTrim, span);
            Ring(m, outer, collar, length - hl, false, RegTrim, span);
            Ring(m, bore, collar, length, true, RegTrim, span);
            double y0 = hb, y1 = length - hl, hw = y1 - y0;
            // the wall
            Band(m, outer, y0, y1, body == TubeBody.Armoured ? RegDark : RegWall, tileU, tileU);

            if (body == TubeBody.Ribbed && hw > 0)
            {
                double sp = Clamp(1.4 * R, 0.2, 4), hr = Clamp(0.12 * R, 0.02, 0.5), dr = Clamp(0.07 * R, 0.008, 0.3);
                int n = Math.Max(1, (int)Math.Floor(hw / sp));
                if (hw < hr * 2) n = 0;
                var ribOut = Section(square, R + dr, segs);
                double bev = hr * 0.25, ribTile = hr * 4;
                for (int k = 0; k < n; k++)
                {
                    double yc = y0 + hw * (k + 0.5) / n;
                    Slope(m, outer, yc - hr / 2, ribOut, yc - hr / 2 + bev, RegRib, ribTile, 0, 0.2);
                    Band(m, ribOut, yc - hr / 2 + bev, yc + hr / 2 - bev, RegRib, ribTile, 1e9);
                    Slope(m, ribOut, yc + hr / 2 - bev, outer, yc + hr / 2, RegRib, ribTile, 0.8, 1);
                }
            }
            if (body == TubeBody.Armoured && hw > 0) ArmourPlates(m, square, R, y0, y1, t0);
            if (body == TubeBody.Canister && hw > 0) Canister(m, square, R, y0, y1, segs);

            Hatch(M, square, r, R, dl, length, hatch, segs);
            Colliders(M, square, r, R + dl, f, length);
            return M;
        }

        static int ArmourFacets(double R)
        {
            int k = (int)Clamp(Math.Round(2 * Math.PI * R / (Clamp(2.2 * R, 0.4, 4) * 0.8)), 6, 24);
            return k % 2 == 1 ? k + 1 : k;
        }

        static void ArmourPlates(MeshData m, bool square, double R, double y0, double y1, double t0)
        {
            double pt = Clamp(0.05 * R, 0.01, 0.2), gap = Clamp(0.03 * R, 0.005, 0.06);
            if (!square)
            {
                int k = ArmourFacets(R);
                double ap = R + pt, half = ap * Math.Tan(Math.PI / k);
                int rows = Math.Max(1, (int)Math.Round((y1 - y0) / (2 * half)));
                double ph = (y1 - y0) / rows;
                double depth = pt + R * (1 / Math.Cos(Math.PI / k) - 1) + 0.002;
                for (int i = 0; i < k; i++)
                {
                    double a = 2 * Math.PI * (i + 0.5) / k;
                    double[] outN = Geo.V(Math.Cos(a), 0, Math.Sin(a)), across = Geo.V(-Math.Sin(a), 0, Math.Cos(a));
                    for (int j = 0; j < rows; j++)
                    {
                        double yc = y0 + ph * (j + 0.5);
                        Plate(m, Geo.Add(Geo.Mul(outN, ap), Geo.V(0, yc, 0)), across, Y, outN, half - gap / 2, ph / 2 - gap / 2, depth, RegArmour, RegDark);
                    }
                }
                return;
            }
            double c = Chamfer(R), face = 2 * (R - c);
            int na = Math.Max(1, (int)Math.Round(face / (t0 * 0.8)));
            double pw = face / na;
            int nr = Math.Max(1, (int)Math.Round((y1 - y0) / pw));
            double ph2 = (y1 - y0) / nr;
            for (int sd = 0; sd < 4; sd++)
            {
                double a = Math.PI / 2 * sd;
                double[] outN = Geo.V(Math.Round(Math.Cos(a)), 0, Math.Round(Math.Sin(a))), across = Geo.V(-outN[2], 0, outN[0]);
                for (int i = 0; i < na; i++)
                    for (int j = 0; j < nr; j++)
                    {
                        double[] cpos = Geo.Add(Geo.Add(Geo.Mul(outN, R + pt), Geo.Mul(across, -face / 2 + pw * (i + 0.5))), Geo.V(0, y0 + ph2 * (j + 0.5), 0));
                        Plate(m, cpos, across, Y, outN, pw / 2 - gap / 2, ph2 / 2 - gap / 2, pt + 0.002, RegArmour, RegDark);
                    }
            }
        }

        static void Canister(MeshData m, bool square, double R, double y0, double y1, int segs)
        {
            double hw = y1 - y0;
            // a hazard band under the top collar
            double hh = Math.Min(0.12 * hw, 0.35 * R + 0.05);
            var band = Section(square, R + 0.002, segs);
            Band(m, band, y1 - hh * 1.6, y1 - hh * 0.6, RegHazard, hh * 4, 1e9);
            // the stencil panels, front and back
            double pw = Math.Min(square ? 2 * (R - Chamfer(R)) * 0.8 : 1.2 * R, 0.55 * hw);
            double pt = Clamp(0.02 * R, 0.004, 0.05);
            double yc = y0 + hw * 0.55;
            if (pw > 0.05)
                foreach (double sg in new[] { 1.0, -1.0 })
                {
                    double[] outN = Geo.V(0, 0, sg), across = Geo.V(-sg, 0, 0);
                    double ap = R + pt;
                    double depth = pt + (square ? 0.002 : R - Math.Sqrt(Math.Max(0, R * R - pw * pw / 4)) + 0.002);
                    Plate(m, Geo.Add(Geo.Mul(outN, ap), Geo.V(0, yc, 0)), across, Y, outN, pw / 2, pw / 2, depth, RegPanel, RegTrim);
                }
            // four corner rails the length of the wall, with handling lugs top and bottom
            double rs = Clamp(0.08 * R, 0.012, 0.25);
            for (int i = 0; i < 4; i++)
            {
                double a = Math.PI / 4 + Math.PI / 2 * i;
                double[] outN = Geo.V(Math.Cos(a), 0, Math.Sin(a)), across = Geo.V(-Math.Sin(a), 0, Math.Cos(a));
                double rad = square ? (R - Chamfer(R) / 2) * Math.Sqrt(2) : R;
                double[] c = Geo.Add(Geo.Mul(outN, rad + rs * 0.6), Geo.V(0, (y0 + y1) / 2, 0));
                Box(m, c, across, Y, outN, rs / 2, hw / 2, rs * 0.8, RegMetal);
                foreach (double yl in new[] { y0 + rs * 2.5, y1 - rs * 2.5 })
                    if (hw > rs * 8)
                        Box(m, Geo.Add(Geo.Mul(outN, rad + rs * 1.5), Geo.V(0, yl, 0)), across, Y, outN, rs * 1.1, rs * 1.2, rs * 0.6, RegDark);
            }
        }

        // ---------------------------------------------------------------- the hatch

        static void Hatch(TubeModel M, bool square, double r, double R, double dl, double L, TubeHatch kind, int segs)
        {
            double t = R - r, ht = HatchThick(r), rh = r + 0.6 * t;
            double span = rh;
            var loop = Section(square, rh, segs);
            switch (kind)
            {
                case TubeHatch.Lid:
                {
                    double pz = R + dl + ht * 0.6;                      // the hinge line, beyond the collar at +Z
                    var p = new TubePiece { Name = "lid", Pivot = Geo.V(0, L + ht / 2, pz), Axis = Geo.Cross(Y, Z), Angle = 115 };
                    Slab(p.Mesh, loop, L + 0.001, L + ht, RegHatch, span);
                    // the arms out to the hinge, and the knuckles on the tube
                    double ax = Math.Max(0.35 * rh, ht);
                    foreach (double sx in new[] { -1.0, 1.0 })
                    {
                        double z0 = rh * 0.6, z1 = pz;
                        Box(p.Mesh, Geo.V(sx * ax, L + ht * 0.5, (z0 + z1) / 2), X, Y, Z, ht * 0.6, ht * 0.5, (z1 - z0) / 2, RegMetal);
                        Box(M.Body, Geo.V(sx * (ax + ht * 1.3), L + ht * 0.4, pz - ht * 0.2), X, Y, Z, ht * 0.6, ht * 0.9, ht * 0.9, RegMetal);
                    }
                    M.Hatch.Add(p);
                    break;
                }
                case TubeHatch.Shutter:
                {
                    double rw = Math.Max(0.12 * rh, ht * 0.8), travel = 2 * rh + rw;
                    var p = new TubePiece { Name = "shutter", Slide = Geo.V(travel, 0, 0) };
                    Slab(p.Mesh, loop, L + 0.001, L + ht, RegHatch, span);
                    Box(p.Mesh, Geo.V(0, L + ht * 1.25, 0), X, Y, Z, rh * 0.7, ht * 0.25, ht * 0.6, RegMetal);    // a stiffener
                    // two rails along X either side, carrying it off the bore; a bracket under their far ends
                    double x0 = -(R + dl), x1 = R + dl + travel;
                    foreach (double sz in new[] { -1.0, 1.0 })
                    {
                        double zc = sz * (rh + rw / 2 + 0.002);
                        Box(M.Body, Geo.V((x0 + x1) / 2, L + ht * 0.6, zc), X, Y, Z, (x1 - x0) / 2, ht * 0.6, rw / 2, RegMetal);
                        double bx = x1 - rw;
                        double drop = Math.Min(L * 0.5, 2.5 * rh);
                        Box(M.Body, Geo.V(bx, L - drop / 2, zc), X, Y, Z, rw / 2, drop / 2, rw / 2, RegMetal);
                        Box(M.Body, Geo.V((R + bx) / 2, L - drop + rw / 2, zc), X, Y, Z, Math.Max(rw / 2, (bx - R) / 2), rw / 2, rw / 2, RegMetal);
                    }
                    M.Hatch.Add(p);
                    break;
                }
                case TubeHatch.Iris:
                {
                    int n = square ? 4 : 6;
                    double off = square ? Math.PI / 4 : 0;
                    double gap = Clamp(0.02 * rh, 0.003, 0.03);
                    for (int i = 0; i < n; i++)
                    {
                        double a0 = off + 2 * Math.PI * i / n, a1 = off + 2 * Math.PI * (i + 1) / n, am = (a0 + a1) / 2;
                        var rim = new List<double[]> { RimPoint(loop, a0) };
                        foreach (Pt[] e in loop)
                        {
                            double a = Math.Atan2(e[0].Z, e[0].X);
                            if (Between(a, a0, a1)) rim.Add(Geo.V(e[0].X, 0, e[0].Z));
                        }
                        rim.Add(RimPoint(loop, a1));
                        rim.Sort((p1, p2) => Angle(p1, a0).CompareTo(Angle(p2, a0)));
                        double[] dir = Geo.V(Math.Cos(am), 0, Math.Sin(am)), tan = Geo.V(-Math.Sin(am), 0, Math.Cos(am));
                        var poly = new List<double[]> { Geo.V(0, 0, 0) };
                        poly.AddRange(rim);
                        // pull the petal in from its neighbours (a gap along both cut edges)
                        double[] e0 = Geo.V(Math.Cos(a0), 0, Math.Sin(a0)), e1 = Geo.V(Math.Cos(a1), 0, Math.Sin(a1));
                        double[] in0 = Geo.V(-e0[2], 0, e0[0]), in1 = Geo.V(e1[2], 0, -e1[0]);
                        for (int k = 0; k < poly.Count; k++)
                        {
                            double[] q = poly[k];
                            double d0 = Geo.Dot(q, in0), d1 = Geo.Dot(q, in1);
                            if (d0 < gap / 2) q = Geo.Add(q, Geo.Mul(in0, gap / 2 - d0));
                            if (Geo.Dot(q, in1) < gap / 2) q = Geo.Add(q, Geo.Mul(in1, gap / 2 - Geo.Dot(q, in1)));
                            poly[k] = q;
                        }
                        double rimR = Geo.Len(RimPoint(loop, am));
                        var p = new TubePiece
                        {
                            Name = "petal" + i, Pivot = Geo.Add(Geo.Mul(dir, rimR), Geo.V(0, L + ht / 2, 0)), Axis = Geo.Cross(Y, dir), Angle = 105,
                        };
                        Func<double[], double[]> uv = q => UV(RegPetal, Geo.Dot(q, tan) / (2 * rimR * Math.Tan(Math.PI / n) + 1e-9) + 0.5, Geo.Dot(q, dir) / rimR);
                        Prism(p.Mesh, poly, L + 0.001, L + ht, uv, RegDark, RegTrim);
                        M.Hatch.Add(p);
                    }
                    break;
                }
                case TubeHatch.Cap:
                {
                    var p = new TubePiece { Name = "cap", BlowsOff = true, Pivot = Geo.V(0, L, 0) };
                    double rc = rh + 0.25 * t, hd = Math.Max(0.3 * rc, 2 * ht), skirt = ht * 0.8;
                    var c0 = Section(square, rc, segs);
                    Band(p.Mesh, c0, L, L + skirt, RegTrim, Perimeter(square, rc) / 8, 1e9);
                    Disc(p.Mesh, c0, L + 0.001, false, RegDark, rc);
                    int rings = 6;
                    var prev = c0; double py = L + skirt;
                    for (int j = 1; j <= rings; j++)
                    {
                        double phi = Math.PI / 2 * j / rings, s = Math.Cos(phi) * 0.92 + 0.08 * (j == rings ? 0 : 1);
                        if (j == rings) s = 0.12;
                        var cur = Section(square, rc * s, segs);
                        double y = L + skirt + hd * Math.Sin(phi);
                        DomeBand(p.Mesh, prev, py, cur, y, RegCap, rc);
                        prev = cur; py = y;
                    }
                    Disc(p.Mesh, prev, py, true, RegCap, rc);
                    M.Hatch.Add(p);
                    break;
                }
            }
        }

        static bool Between(double a, double a0, double a1)
        {
            double d = Angle(Geo.V(Math.Cos(a), 0, Math.Sin(a)), a0);
            return d > 1e-6 && d < (a1 - a0) - 1e-6;
        }

        /// <summary>The angle of a point round the axis, measured on from a0 (0 to 2 pi).</summary>
        static double Angle(double[] p, double a0)
        {
            double a = Math.Atan2(p[2], p[0]) - a0;
            while (a < -1e-9) a += 2 * Math.PI;
            while (a >= 2 * Math.PI - 1e-9) a -= 2 * Math.PI;
            return a;
        }

        /// <summary>Where a ray from the axis at angle a crosses the loop.</summary>
        static double[] RimPoint(List<Pt[]> loop, double a)
        {
            double dx = Math.Cos(a), dz = Math.Sin(a);
            double best = 0;
            foreach (Pt[] e in loop)
            {
                double ex = e[1].X - e[0].X, ez = e[1].Z - e[0].Z;
                double den = dx * ez - dz * ex;
                if (Math.Abs(den) < 1e-12) continue;
                double tRay = (e[0].X * ez - e[0].Z * ex) / den, s = (e[0].X * dz - e[0].Z * dx) / den;
                if (tRay > 0 && s >= -1e-9 && s <= 1 + 1e-9) { best = tRay; break; }
            }
            return Geo.V(dx * best, 0, dz * best);
        }

        /// <summary>A slab: the loop filled top and bottom with a band round its edge.</summary>
        static void Slab(MeshData m, List<Pt[]> loop, double y0, double y1, double[] top, double span)
        {
            Disc(m, loop, y1, true, top, span);
            Disc(m, loop, y0, false, RegDark, span);
            double per = 0; foreach (Pt[] e in loop) per += Math.Sqrt(Math.Pow(e[1].X - e[0].X, 2) + Math.Pow(e[1].Z - e[0].Z, 2));
            Band(m, loop, y0, y1, RegTrim, per / 6, 1e9);
        }

        /// <summary>A polygon (in order round the axis) extruded between two heights: top mapped by uv, bottom and sides plain.</summary>
        static void Prism(MeshData m, List<double[]> poly, double y0, double y1, Func<double[], double[]> uv, double[] bottom, double[] side)
        {
            var top = new List<double[]>(); var bot = new List<double[]>();
            foreach (double[] q in poly) { top.Add(Geo.V(q[0], y1, q[2])); bot.Add(Geo.V(q[0], y0, q[2])); }
            m.Polygon(top, Geo.V(0, 1, 0), uv);
            m.Polygon(bot, Geo.V(0, -1, 0), q => uv(q));
            // centroid, to point the side faces out
            double[] c = Geo.V(0, 0, 0); foreach (double[] q in poly) c = Geo.Add(c, q); c = Geo.Mul(c, 1.0 / poly.Count);
            for (int i = 0; i < poly.Count; i++)
            {
                double[] a = poly[i], b = poly[(i + 1) % poly.Count];
                double[] ed = Geo.Sub(b, a);
                if (Geo.Len(ed) < 1e-9) continue;
                double[] n = Geo.Norm(Geo.V(ed[2], 0, -ed[0]));
                if (Geo.Dot(n, Geo.Sub(Geo.Mul(Geo.Add(a, b), 0.5), c)) < 0) n = Geo.Mul(n, -1);
                int i0 = m.Vert(Geo.V(a[0], y0, a[2]), n, U(side, 0), Vv(side, 0)), i1 = m.Vert(Geo.V(b[0], y0, b[2]), n, U(side, 1), Vv(side, 0));
                int i2 = m.Vert(Geo.V(b[0], y1, b[2]), n, U(side, 1), Vv(side, 1)), i3 = m.Vert(Geo.V(a[0], y1, a[2]), n, U(side, 0), Vv(side, 1));
                m.Quad(i0, i1, i2, i3);
            }
        }

        /// <summary>One ring of the cap's dome, mapped from above (so the region's round design lies on it).</summary>
        static void DomeBand(MeshData m, List<Pt[]> lo, double ylo, List<Pt[]> hi, double yhi, double[] reg, double span)
        {
            for (int i = 0; i < lo.Count; i++)
            {
                Pt[] a = lo[i], b = hi[i];
                double[] p0 = Geo.V(a[0].X, ylo, a[0].Z), p1 = Geo.V(a[1].X, ylo, a[1].Z), p2 = Geo.V(b[1].X, yhi, b[1].Z), p3 = Geo.V(b[0].X, yhi, b[0].Z);
                double[] n = Geo.Norm(Geo.Cross(Geo.Sub(p3, p0), Geo.Sub(p1, p0)));
                double[] outw = Geo.V(a[0].Nx + a[1].Nx, 0.5, a[0].Nz + a[1].Nz);
                if (Geo.Dot(n, outw) < 0) n = Geo.Mul(n, -1);
                Func<double[], int> vtx = q => m.Vert(q, n, U(reg, q[0] / (2 * span) + 0.5), Vv(reg, q[2] / (2 * span) + 0.5));
                m.Quad(vtx(p0), vtx(p1), vtx(p2), vtx(p3));
            }
        }

        // ---------------------------------------------------------------- colliders

        static void Colliders(TubeModel M, bool square, double r, double outer, double f, double L)
        {
            M.Colliders.Add(new TubeBox { Centre = Geo.V(0, f / 2, 0), Size = Geo.V(2 * outer, f, 2 * outer), Yaw = 0 });
            double th = outer - r;
            if (square)
            {
                for (int i = 0; i < 4; i++)
                {
                    double a = Math.PI / 2 * i;
                    double cx = Math.Round(Math.Cos(a)), cz = Math.Round(Math.Sin(a));
                    M.Colliders.Add(new TubeBox
                    {
                        Centre = Geo.V(cx * (r + th / 2), L / 2, cz * (r + th / 2)), Size = Geo.V(2 * outer, L, th),
                        Yaw = Math.Atan2(cx, cz) * 180 / Math.PI,
                    });
                }
                return;
            }
            const int n = 12;
            double w = 2 * outer * Math.Tan(Math.PI / n);
            for (int i = 0; i < n; i++)
            {
                double a = 2 * Math.PI * i / n, cx = Math.Cos(a), cz = Math.Sin(a), rc = r + th / 2;
                M.Colliders.Add(new TubeBox { Centre = Geo.V(cx * rc, L / 2, cz * rc), Size = Geo.V(w, L, th), Yaw = Math.Atan2(cx, cz) * 180 / Math.PI });
            }
        }

        /// <summary>The model as an OBJ (Blender's axes: Unity's x, z, y), for previews: body then each hatch piece.</summary>
        public static string Obj(TubeModel M)
        {
            var sb = new System.Text.StringBuilder();
            int b = 1;
            void Write(string name, MeshData m)
            {
                sb.Append("o ").Append(name).Append('\n');
                var ci = System.Globalization.CultureInfo.InvariantCulture;
                for (int i = 0; i < m.Count; i++)
                    sb.Append(string.Format(ci, "v {0} {1} {2}\n", m.V[3 * i], m.V[3 * i + 2], m.V[3 * i + 1]));
                for (int i = 0; i < m.Count; i++) sb.Append(string.Format(ci, "vt {0} {1}\n", m.UV[2 * i], m.UV[2 * i + 1]));
                for (int i = 0; i < m.T.Count; i += 3)
                {
                    int x = m.T[i] + b, y = m.T[i + 1] + b, z = m.T[i + 2] + b;
                    sb.Append($"f {x}/{x} {z}/{z} {y}/{y}\n");      // (reversed: swapping y and z mirrors it)
                }
                b += m.Count;
            }
            Write("body", M.Body);
            foreach (TubePiece p in M.Hatch) Write(p.Name, p.Mesh);
            return sb.ToString();
        }
    }
}
