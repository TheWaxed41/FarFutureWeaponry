using System;
using System.Collections.Generic;
using FarFutureWeaponry.Core;
using UnityEngine;

namespace FarFutureWeaponry
{
    /// <summary>
    /// The craters blasts leave in planets they can't destroy, dug in their terrain itself (<see cref="PQSMod_FFWCrater"/>): KSP
    /// draws them, craft can land in them, and Parallax lays its rocks and textures over them. Which there are comes from
    /// <see cref="Blasts.scars"/> (kept in the save); each planet's terrain is made to match whenever that changes.
    /// </summary>
    internal static class Craters
    {
        static readonly Dictionary<string, PQSMod_FFWCrater> mods = new Dictionary<string, PQSMod_FFWCrater>();
        static float failed = -100;

        /// <summary>Every planet's craters as they should be now. Its terrain's made again if that changes them: not while impact
        /// frames play, unless at once (a save being loaded).</summary>
        internal static void Sync(bool now)
        {
            if (Time.realtimeSinceStartup - failed < 20 && !now) return;
            try
            {
                foreach (Blasts.Scar s in Blasts.scars)
                    if (!mods.TryGetValue(Key(s), out PQSMod_FFWCrater m) || m == null)
                        if (FlightGlobals.GetBodyByName(s.Body) is CelestialBody b && b.pqsController != null && Blasts.Shows(s, b)) mods[Key(s)] = Make(b, s.Chunk);
                foreach (var kv in mods) if (kv.Value != null) Match(kv.Value, now);
            }
            catch (Exception e) { failed = Time.realtimeSinceStartup; Log.Warn($"superlaser: craters: {e}"); }
        }

        // (Kerbin's fragment has its own, apart from whole Kerbin's)
        static string Key(Blasts.Scar s) => s.Chunk ? s.Body + ", fragment" : s.Body;

        /// <summary>Kerbin's about to be whole again: its fragment's go with it.</summary>
        internal static void FragmentGone(string body)
        {
            string key = body + ", fragment";
            if (mods.TryGetValue(key, out PQSMod_FFWCrater m) && m != null) { m.modEnabled = false; UnityEngine.Object.Destroy(m.gameObject); }
            mods.Remove(key);
        }

        /// <summary>Tells whether a place on this piece (m from its centre, the terrain's frame) is burnt bare by one; null if none is.
        /// (Asked away from KSP's main thread.)</summary>
        internal static Func<Vector3d, bool> Bare(CelestialBody b)
        {
            foreach (var kv in mods) if (kv.Value != null && kv.Value.Of == b && kv.Value.Piece && kv.Value.Holds.Count > 0) return kv.Value.Bare();
            return null;
        }

        static PQSMod_FFWCrater Make(CelestialBody b, bool fragment)
        {
            var go = new GameObject("FFW craters");
            go.transform.SetParent(b.pqsController.transform, false); go.layer = b.pqsController.gameObject.layer;
            var m = go.AddComponent<PQSMod_FFWCrater>();
            m.Of = b; m.Fragment = fragment; m.Look();
            m.sphere = b.pqsController; m.order = int.MaxValue - (m.Piece ? 9 : 12); m.modEnabled = true;       // (after the planet's own, or its piece's; before Parallax's)
            return m;
        }

        static readonly List<Blasts.Scar> want = new List<Blasts.Scar>();
        static void Match(PQSMod_FFWCrater m, bool now)
        {
            CelestialBody b = m.Of; string body = b != null ? b.bodyName : null;
            if (b == null || !m.Here) return;
            m.Stale |= m.Look();       // (its piece's shape is another)
            want.Clear();
            foreach (Blasts.Scar s in Blasts.scars) if (s.Body == body && s.Chunk == m.Fragment && s.Radius > 200) want.Add(s);     // (smaller: too small to dig, or be seen)
            if (want.Count == 0 && m.Holds.Count == 0) return;
            bool same = want.Count == m.Holds.Count && !m.Stale;
            for (int i = 0; same && i < want.Count; i++) same = want[i].Lat == m.Holds[i].Lat && want[i].Lon == m.Holds[i].Lon && want[i].Radius == m.Holds[i].Radius;      // (a scene later they're the same, loaded again)
            if (same) { for (int i = 0; i < want.Count; i++) m.Holds[i] = want[i]; return; }
            // (a new one: once its flash is up and the impact frames are over)
            if (!now && (ScreenFx.Busy || (want.Count > 0 && Time.time - want[want.Count - 1].Made < 0.15f))) return;
            PQS pqs = b.pqsController;
            // craft down on its ground: raised or lowered with it
            var were = new List<KeyValuePair<Vessel, double>>();
            if (!now && HighLogic.LoadedSceneIsFlight && pqs.isStarted)
                foreach (Vessel v in FlightGlobals.VesselsLoaded)
                    if (v != null && v.mainBody == b && !v.Splashed) were.Add(new KeyValuePair<Vessel, double>(v, Height(b, v)));
            m.Holds.Clear(); m.Holds.AddRange(want);
            m.Lay(b); m.Stale = false;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            if (!pqs.isActive || !pqs.gameObject.activeInHierarchy)
            {
                // (nobody there: it's made with them when somebody is; but KSP asks it how high the ground is meanwhile)
                if (!GroundSource.HasMods(pqs)) return;
                pqs.ResetSphere();
                typeof(PQS).GetMethod("SetupMods", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic, null, Type.EmptyTypes, null)?.Invoke(pqs, null);
                Log.Info($"superlaser: {body}'s ground has {want.Count} craters now, seen when a ship's near");
                return;
            }
            pqs.RebuildSphere();
            Log.Info($"superlaser: {body}'s ground has {want.Count} craters now; made again in {sw.ElapsedMilliseconds} ms");
            foreach (var kv in were)
            {
                Vessel v = kv.Key; double up = Height(b, v) - kv.Value, over = v.heightFromTerrain;
                if (Math.Abs(up) < 0.05 || !(v.LandedOrSplashed || v.situation == Vessel.Situations.PRELAUNCH || (up > 0 && over >= 0 && over < up + 30))) continue;
                v.IgnoreGForces(20);
                v.SetPosition(v.transform.position + (Vector3)((v.GetWorldPos3D() - b.position).normalized * (up + 0.3)));
                Log.Info($"superlaser: {v.vesselName} moved {up:+0;-0} m with the ground");
            }
        }

        static double Height(CelestialBody b, Vessel v) => b.pqsController.GetSurfaceHeight(b.GetRelSurfaceNVector(b.GetLatitude(v.GetWorldPos3D()), b.GetLongitude(v.GetWorldPos3D())));

        /// <summary>Just before the flight camera draws: the molten rock in the fresh ones.</summary>
        internal static void Draw(Camera cam)
        {
            foreach (var kv in mods)
                if (kv.Value != null && kv.Value.Holds.Count > 0 && kv.Value.Of != null && kv.Value.Here) kv.Value.Glow(kv.Value.Of, cam);
        }

        /// <summary>How molten its middle still is (1 fresh; cold in about an hour and a half).</summary>
        internal static float Molten(Blasts.Scar s) => (float)Math.Exp(-Math.Max(0, Planetarium.GetUniversalTime() - s.At) / 900);
    }

    /// <summary>The terrain mod that digs a planet's craters (after all of the planet's own).</summary>
    public class PQSMod_FFWCrater : PQSMod
    {
        sealed class Dug
        {
            public CraterShape Shape; public CraterSpot Spot; public int Of; public Vector3d Dir, U, V; public double Near;     // (the cosine of how far it goes)
            public readonly List<Vector4> Level = new List<Vector4>();       // sites kept as they are: where (m from its middle), level to, the crater full from
            public Material Glow; public bool Known, Wet;
        }
        internal readonly List<Blasts.Scar> Holds = new List<Blasts.Scar>();
        List<Dug> dug = new List<Dug>();       // (a new one each time: others may still be reading the last)
        internal CelestialBody Of; internal bool Fragment, Stale;       // (Fragment: Kerbin's)
        PQSMod_FFWChunk chunk; ChunkField field;
        /// <summary>It's on a planet's piece: its ground isn't round, and is coloured in another way.</summary>
        internal bool Piece => field != null;
        /// <summary>Its body is now as it was made for.</summary>
        internal bool Here => PlanetKill.IsDestroyed(Of) ? Fragment && KerbinChunk.Active : !Fragment;

        /// <summary>Looks what it's on; true if that's another shape than it was.</summary>
        internal bool Look()
        {
            if (Of.pqsController == null || (Of.bodyName == PlanetKill.Home && !Fragment)) return false;
            if (chunk == null && !Fragment && !ChunkBodies.IsPiece(Of)) return false;
            if (chunk == null) chunk = Of.pqsController.GetComponentInChildren<PQSMod_FFWChunk>(true);
            if (chunk != null && chunk.material != null) chunk.material.SetFloat("_Scorched", dug.Count > 0 ? 1 : 0);
            ChunkField f = chunk != null ? chunk.field : null;
            if (f == field) return false;
            field = f; return true;
        }

        internal Func<Vector3d, bool> Bare()
        {
            List<Dug> now = dug;
            return p =>
            {
                double high = p.magnitude; Vector3d d = p / high;
                foreach (Dug c in now)
                {
                    if (c.Spot == null || Vector3d.Dot(d, c.Dir) < c.Near) continue;
                    c.Spot.Where(d.x, d.y, d.z, high, out double x, out double y, out _);
                    if (c.Shape.Scorch(x, y, out _) > 0.4) return true;
                }
                return false;
            };
        }
        readonly HashSet<PQ> quads = new HashSet<PQ>();      // (those with some of a crater's bowl)
        double deepest, highest, burnt; bool stopped, allowed;
        /// <summary>While the planet's own ground is asked for (its pieces' maps, and its marks seen from afar): none.</summary>
        internal static bool Off;

        void OnDestroy() { foreach (Dug d in dug) if (d.Glow != null) Destroy(d.Glow); }

        internal void Lay(CelestialBody b)
        {
            foreach (Dug d in dug) if (d.Glow != null) Destroy(d.Glow);
            dug = new List<Dug>(); deepest = highest = 0;
            var sites = new List<KeyValuePair<Vector3d, double>>();
            foreach (PQSCity c in sphere.GetComponentsInChildren<PQSCity>(true))
                if (c != null && c.repositionRadial.sqrMagnitude > 1e-6 && (field == null || c.gameObject.activeSelf)) sites.Add(new KeyValuePair<Vector3d, double>(((Vector3d)c.repositionRadial).normalized, c.name == "KSC" ? 4000 : 1200));
            foreach (PQSCity2 c in sphere.GetComponentsInChildren<PQSCity2>(true))
                if (c != null && (field == null || c.gameObject.activeSelf)) sites.Add(new KeyValuePair<Vector3d, double>(b.GetRelSurfaceNVector(c.lat, c.lon), 1200));
            for (int i = 0; i < Holds.Count; i++)
            {
                Blasts.Scar s = Holds[i];
                var d = new Dug { Of = i, Dir = ((Vector3d)b.GetRelSurfaceNVector(s.Lat, s.Lon)).normalized };
                d.Shape = new CraterShape(s.Radius, sphere.radius, b.ocean && field == null, (uint)Math.Abs((int)(s.Lat * 7919) + (int)(s.Lon * 104729)));
                d.U = Vector3d.Cross(d.Dir, Math.Abs(d.Dir.y) < 0.9 ? Vector3d.up : Vector3d.right).normalized; d.V = Vector3d.Cross(d.Dir, d.U);
                d.Near = Math.Cos(Math.Min(Math.PI, d.Shape.Reach / sphere.radius));
                if (field != null)
                {
                    d.Spot = new CraterSpot(d.Dir.x, d.Dir.y, d.Dir.z, (x, y, z) => field.At(x, y, z).Height, d.Shape.Radius);
                    d.U = new Vector3d(d.Spot.U[0], d.Spot.U[1], d.Spot.U[2]); d.V = new Vector3d(d.Spot.V[0], d.Spot.V[1], d.Spot.V[2]);
                    d.Near = Math.Cos(d.Spot.Angle(d.Shape.Reach));
                }
                foreach (var kv in sites)
                {
                    double x, y;
                    if (d.Spot != null) d.Spot.Where(kv.Key.x, kv.Key.y, kv.Key.z, field.At(kv.Key.x, kv.Key.y, kv.Key.z).Height, out x, out y, out _); else Where(d, kv.Key, out x, out y);
                    if (x * x + y * y < Math.Pow(2.6 * 1.1 * d.Shape.Radius + 3 * kv.Value, 2))
                        d.Level.Add(new Vector4((float)x, (float)y, (float)kv.Value, (float)(kv.Value * 2.2)));
                }
                d.Level.Sort((p, q) => (Math.Sqrt(p.x * p.x + p.y * p.y) - p.w).CompareTo(Math.Sqrt(q.x * q.x + q.y * q.y) - q.w));      // (nearest first: the shader has room for a dozen)
                double most = d.Spot != null ? 1 / 0.45 : 1;
                deepest = Math.Max(deepest, d.Shape.Depth * 1.1 * most); highest += d.Shape.Rim * 1.6 * most;
                dug.Add(d);
            }
        }

        // Where this way (unit, the terrain's frame) is from its middle (m along the ground); false if it's out of its reach.
        bool Where(Dug d, Vector3d dir, out double x, out double y)
        {
            double u = Vector3d.Dot(dir, d.U), v = Vector3d.Dot(dir, d.V), c = Vector3d.Dot(dir, d.Dir), s = Math.Sqrt(u * u + v * v);
            double far = Math.Atan2(s, c) * sphere.radius / Math.Max(s, 1e-12);
            x = u * far; y = v * far;
            return c >= d.Near;
        }

        public override void OnSetup() { requirements = PQS.ModiferRequirements.MeshColorChannel; }
        public override double GetVertexMinHeight() => -deepest * 1.3;
        public override double GetVertexMaxHeight() => highest;

        public override void OnVertexBuildHeight(PQS.VertexBuildData data)
        {
            burnt = 0;
            if (stopped) { data.allowScatter = allowed; stopped = false; }      // (it holds for the rest of the quad, else)
            if (Off || dug.Count == 0) return;
            double grey = 0;
            foreach (Dug d in dug)
            {
                Vector3d dir = data.directionFromCenter; double x, y, each = 1;
                if (Vector3d.Dot(dir, d.Dir) < d.Near) continue;
                if (d.Spot != null) d.Spot.Where(dir.x, dir.y, dir.z, data.vertHeight, out x, out y, out each);
                else if (!Where(d, dir, out x, out y)) continue;
                double was = data.vertHeight - sphere.radius, up = d.Shape.Up(x, y, was) * each;
                foreach (Vector4 l in d.Level)
                {
                    double k = Math.Max(0, Math.Min(1, (Math.Sqrt((x - l.x) * (x - l.x) + (y - l.y) * (y - l.y)) - l.z) / (l.w - l.z)));
                    up *= k * k * (3 - 2 * k);
                }
                data.vertHeight += up;
                double a = d.Shape.Scorch(x, y, out double g);
                if (a > 0) { grey = burnt <= 0 ? g : grey * (1 - a) + g * a; burnt = 1 - (1 - burnt) * (1 - a); }
            }
            // (no burn on a sea bed: the water over it stays as it was)
            if (burnt > 0 && field == null && sphere.ChildSpheres != null && sphere.ChildSpheres.Length > 0) burnt *= Mathf.Clamp01((float)(data.vertHeight - sphere.radius + 3) / 6);
            burntGrey = grey;
            // no trees or grass on it (before the planet's own put any there, and Parallax)
            if (burnt > 0.3) { allowed = data.allowScatter; data.allowScatter = false; stopped = true; }
        }
        double burntGrey;

        public override void OnVertexBuild(PQS.VertexBuildData data)
        {
            if (field != null && dug.Count > 0 && chunk != null && chunk.ours)
            {
                // (its shader's: how burnt it is, where it says how molten, which it only goes by without its map)
                if (!Off) data.vertColor.a = Mathf.Clamp01((float)(burnt * (1.15 - 2.5 * burntGrey)));
                return;
            }
            if (burnt <= 0) return;
            float g = (float)burntGrey, a = (float)burnt;
            data.vertColor = Color.Lerp(data.vertColor, new Color(g * 1.12f, g, g * 0.88f, data.vertColor.a), a);
            if (stopped) data.allowScatter = false;
        }

        // ---- The molten rock ----

        double Bowl(Dug d) => d.Spot != null ? d.Spot.Angle(1.3 * d.Shape.Radius) : 1.3 * d.Shape.Radius / sphere.radius;
        public override void OnQuadBuilt(PQ quad)
        {
            foreach (Dug d in dug)
            {
                // (within its bowl, or its edge is: a quad's no wider than this)
                double wide = sphere.radius * Math.PI / 2 / Math.Pow(2, quad.subdivision);
                if (Vector3d.Angle(quad.positionPlanetRelative, d.Dir) * Math.PI / 180 < Bowl(d) + wide / sphere.radius) { quads.Add(quad); return; }
            }
        }
        public override void OnQuadDestroy(PQ quad) { quads.Remove(quad); }
        public override void OnSphereReset() { quads.Clear(); }

        static readonly int Centre = Shader.PropertyToID("_Centre"), UId = Shader.PropertyToID("_U"), VId = Shader.PropertyToID("_V"), RadiusId = Shader.PropertyToID("_Radius"), MoltenId = Shader.PropertyToID("_Molten"), LevelId = Shader.PropertyToID("_Level"), LevelsId = Shader.PropertyToID("_Levels");
        static readonly Vector4[] levels = new Vector4[12];
        internal void Glow(CelestialBody b, Camera cam)
        {
            if (FfwShaders.CraterGlow == null || quads.Count == 0 || sphere == null || !sphere.isActive) return;
            foreach (Dug d in dug)
            {
                float molten = Craters.Molten(Holds[d.Of]);
                if (molten < 0.012f || d.Shape.Depth < 1) continue;
                // (under the sea: it's put out)
                if (!d.Known) { d.Known = true; d.Wet = b.ocean && sphere.GetSurfaceHeight(d.Dir) < sphere.radius; }
                if (d.Wet) continue;
                // (over the solid scene, before the air's drawn over that)
                if (d.Glow == null) d.Glow = new Material(FfwShaders.CraterGlow) { renderQueue = 2490 };
                Transform t = sphere.transform;
                d.Glow.SetVector(Centre, (Vector3)b.GetWorldSurfacePosition(Holds[d.Of].Lat, Holds[d.Of].Lon, d.Spot != null ? d.Spot.High - b.Radius : 0));
                d.Glow.SetVector(UId, t.TransformDirection((Vector3)d.U) / (float)d.Shape.Radius); d.Glow.SetVector(VId, t.TransformDirection((Vector3)d.V) / (float)d.Shape.Radius);
                d.Glow.SetFloat(RadiusId, (float)d.Shape.Radius); d.Glow.SetFloat(MoltenId, molten);
                // (none where the ground's kept as it is: it's not dug there, and the KSC's own lies over it in slabs)
                int n = Math.Min(d.Level.Count, levels.Length);
                for (int i = 0; i < n; i++) levels[i] = d.Level[i];
                d.Glow.SetVectorArray(LevelId, levels); d.Glow.SetFloat(LevelsId, n);
                double reach = Bowl(d);
                foreach (PQ q in quads)
                {
                    if (q == null || !q.isVisible || q.meshFilter == null || q.meshFilter.sharedMesh == null || q.meshRenderer == null || !q.meshRenderer.enabled) continue;
                    double wide = Math.PI / 2 / Math.Pow(2, q.subdivision);
                    if (Vector3d.Angle(q.positionPlanetRelative, d.Dir) * Math.PI / 180 > reach + wide) continue;
                    // (the very mesh that's drawn there, Parallax's finer one included)
                    Graphics.DrawMesh(q.meshFilter.sharedMesh, q.meshRenderer.localToWorldMatrix, d.Glow, q.gameObject.layer, cam, 0, null, UnityEngine.Rendering.ShadowCastingMode.Off, false);
                }
            }
        }
    }
}
