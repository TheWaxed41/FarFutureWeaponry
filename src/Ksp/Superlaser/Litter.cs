using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using FarFutureWeaponry.Core;
using UnityEngine;
using Random = System.Random;

namespace FarFutureWeaponry
{
    /// <summary>
    /// What lies on a planet's piece close up: broken rock, and on Kerbin's old ground burnt trees, standing in what's left of
    /// woods and fallen (<see cref="ScatterKind"/>). The meshes are Parallax's own, from the player's install (none of them
    /// come with FFW); without it the rocks are ours and there are no trees. (Parallax's own scattering goes by its planets'
    /// biomes, so it can't do these.) Placed on each of the terrain's finest squares as KSP makes it, on the mesh that's drawn
    /// there, always the same; drawn many at once. Only to be seen: nothing to run into.
    /// </summary>
    internal sealed class Litter
    {
        static readonly List<Litter> all = new List<Litter>();
        sealed class Model { public Mesh Mesh; public Matrix4x4 Own = Matrix4x4.identity; }
        static Model[][] models; static bool parallax;

        struct Thing { public Matrix4x4 M; public Vector3 P; public bool Hidden; }
        sealed class Batch
        {
            public PQ Quad; public Vector3d At; public Task<Thing[][]> Making; public Thing[][] Things;
            public float Born, Wide, Look = -1; public bool Bases;
        }
        readonly List<Batch> batches = new List<Batch>();
        readonly CelestialBody body; readonly PQS pqs; readonly ChunkField field; readonly bool trees;
        readonly Func<Texture> map; readonly Action<Material> dress;
        readonly Vector3d old;          // from its old centre to its own (the terrain's frame)
        Material rock, tree; Texture dressed; bool failed;

        internal Litter(CelestialBody b, PQS pqs, ChunkField f, bool trees, Func<Texture> map, Action<Material> dress)
        {
            body = b; this.pqs = pqs; field = f; this.trees = trees; this.map = map; this.dress = dress;
            old = (Vector3d)(Vector3)KerbinChunk.FromOldCentre(f).GetColumn(3);
            all.Add(this);
        }

        internal void Add(PQ q)
        {
            if (q == null || q.subdivision < pqs.maxLevel) return;
            Remove(q);
            batches.Add(new Batch { Quad = q, At = q.positionPlanetRelative });
        }
        internal void Remove(PQ q) { for (int i = batches.Count - 1; i >= 0; i--) if (ReferenceEquals(batches[i].Quad, q)) batches.RemoveAt(i); }
        internal void Clear() { batches.Clear(); cities = null; }
        internal void Drop()
        {
            Clear(); all.Remove(this);
            if (rock != null) UnityEngine.Object.Destroy(rock);
            if (tree != null) UnityEngine.Object.Destroy(tree);
        }

        // ---- What there is to lay ----

        static void Load(ChunkField f)
        {
            if (models != null) return;
            models = new Model[ScatterKind.All.Length][];
            var rnd = new Random(11); int found = 0; Model[] ours = null;
            for (int k = 0; k < models.Length; k++)
            {
                ScatterKind kind = ScatterKind.All[k];
                var m = new Model[kind.Models.Length]; bool there = true;
                for (int i = 0; i < m.Length; i++) there &= (m[i] = Find(kind.Models[i])) != null;
                if (there) { models[k] = m; found++; continue; }
                if (kind.Tree) continue;
                // (one rock of ours, about as big as its patch's are)
                if (ours == null) ours = new[] { new Model { Mesh = KerbinChunk.RockMesh(f, rnd, Vector3d.down, true) } };
                models[k] = new Model[m.Length];
                for (int i = 0; i < m.Length; i++) models[k][i] = new Model { Mesh = ours[0].Mesh, Own = Matrix4x4.Scale(Vector3.one * 7) };
            }
            parallax = found == models.Length;
            Log.Info($"superlaser: {found} of {models.Length} kinds of rocks and burnt trees from Parallax{(parallax ? "" : ": the other rocks are FFW's own")}");
        }

        static Model Find(string path)
        {
            GameObject g = GameDatabase.Instance != null ? GameDatabase.Instance.GetModelPrefab(path) : null;
            if (g == null) return null;
            MeshFilter best = null;
            foreach (MeshFilter f in g.GetComponentsInChildren<MeshFilter>(true))
                if (f.sharedMesh != null && (best == null || f.sharedMesh.vertexCount > best.sharedMesh.vertexCount)) best = f;
            return best == null ? null : new Model { Mesh = best.sharedMesh, Own = g.transform.worldToLocalMatrix * best.transform.localToWorldMatrix };
        }

        // ---- Where it lies ----

        const int Side = 15;      // (a square of KSP's terrain is this many points each way)

        // (away from KSP's main thread: numbers alone)
        Thing[][] Lay(Vector3[] v, Vector3d at, Quaternion turn, int seed, Func<Vector3d, bool> bare)
        {
            var rnd = new Random(seed); var all_ = new List<Thing>[ScatterKind.All.Length];
            for (int k = 0; k < all_.Length; k++) all_[k] = new List<Thing>();
            Quaternion back = Quaternion.Inverse(turn);
            for (int j = 0; j < Side - 1; j++)
                for (int i = 0; i < Side - 1; i++)
                {
                    int a = j * Side + i; Vector3 p0 = v[a], p1 = v[a + 1], p2 = v[a + Side], p3 = v[a + Side + 1];
                    Vector3d mid = at + (Vector3d)(turn * ((p0 + p1 + p2 + p3) * 0.25f)), from = mid + old, dir = mid.normalized;
                    ChunkField.Sample s = field.At(dir.x, dir.y, dir.z);
                    Vector3 up = back * (Vector3)dir, grew = back * (Vector3)from.normalized;
                    double area = (Vector3.Cross(p1 - p0, p2 - p0).magnitude + Vector3.Cross(p1 - p3, p2 - p3).magnitude) / 2;
                    double woods = trees && s.OnCap && s.Sea < 0.3 ? ScatterKind.Woods(field.Fbm(from.x / 420, from.y / 420, from.z / 420, 3, 91)) : 0;
                    double stony = (s.OnCap ? 0.5 + 1.2 * field.Fbm(from.x / 160, from.y / 160, from.z / 160, 2, 92) : 0.7) * (s.Glow > 0.08 ? 0 : 1);
                    if (s.Glow > 0.02 || (woods > 0 && bare != null && bare(mid))) woods = 0;       // (no trees left where a blast was)
                    for (int k = 0; k < all_.Length; k++)
                    {
                        ScatterKind kind = ScatterKind.All[k];
                        int n = kind.Count(area, kind.Tree ? woods : stony, rnd.NextDouble());
                        for (int c = 0; c < n; c++)
                        {
                            float x = (float)rnd.NextDouble(), y = (float)rnd.NextDouble(), spin = (float)rnd.NextDouble() * 360, big = (float)(kind.Least + (kind.Most - kind.Least) * Math.Pow(rnd.NextDouble(), 1.8)), e = (float)rnd.NextDouble(), g = (float)rnd.NextDouble();
                            // (on whichever of its two triangles that's in)
                            bool first = x + y <= 1;
                            Vector3 p = first ? p0 + (p1 - p0) * x + (p2 - p0) * y : p3 + (p2 - p3) * (1 - x) + (p1 - p3) * (1 - y);
                            Vector3 flat = (first ? Vector3.Cross(p1 - p0, p2 - p0) : Vector3.Cross(p2 - p3, p1 - p3)).normalized;
                            if (Vector3.Dot(flat, up) < 0) flat = -flat;
                            float level = Vector3.Dot(flat, up);
                            if (level < (kind.Tree ? 0.85f : 0.76f)) continue;
                            Quaternion q; Vector3 size = Vector3.one * big; float sink;
                            if (kind.Fallen)
                            {
                                // (along the ground, a little into it)
                                Vector3 along = Quaternion.AngleAxis(spin, flat) * Vector3.ProjectOnPlane(Mathf.Abs(flat.y) < 0.9f ? Vector3.up : Vector3.right, flat).normalized;
                                q = Quaternion.FromToRotation(Vector3.up, along) * Quaternion.AngleAxis(e * 360, Vector3.up); sink = -0.06f * big;
                            }
                            else if (kind.Tree)
                            {
                                // (most upright, some leaning over; broken off lower or higher)
                                q = Quaternion.AngleAxis(spin, grew) * Quaternion.FromToRotation(Vector3.up, grew) * Quaternion.AngleAxis(e * e * e * 24, Vector3.right);
                                size.y *= 0.75f + 0.5f * g; sink = 0.25f * big;
                            }
                            else
                            {
                                q = Quaternion.AngleAxis(spin, flat) * Quaternion.FromToRotation(Vector3.up, flat);
                                if (kind.Models[0].Contains("large")) { q *= Quaternion.AngleAxis(e * 28 - 14, Vector3.right); size.y *= 0.8f + 0.6f * g; }
                                sink = 0.4f * big;
                            }
                            p -= flat * sink;
                            all_[k].Add(new Thing { M = Matrix4x4.TRS(p, q, size), P = p });
                        }
                    }
                }
            return Array.ConvertAll(all_, l => l.ToArray());
        }

        // Nothing where there's a building, or ground of the KSC's or another base's.
        static readonly Collider[] hits = new Collider[24];
        static void Clear(Batch b, Matrix4x4 to)
        {
            for (int k = 0; k < b.Things.Length; k++)
            {
                Thing[] t = b.Things[k]; float r = (float)ScatterKind.All[k].Clear;
                for (int i = 0; i < t.Length; i++)
                {
                    int n = Physics.OverlapSphereNonAlloc(to.MultiplyPoint3x4(t[i].P), r, hits, 1 << 15, QueryTriggerInteraction.Ignore);
                    bool built = false;
                    for (int h = 0; h < n && !built; h++) built = hits[h] != null && hits[h].GetComponent<PQ>() == null;
                    t[i].Hidden = built;
                }
            }
        }

        // ---- Drawn ----

        internal static void Draw(Camera cam)
        {
            if (FfwShaders.ChunkScatter == null || MapView.MapIsEnabled) return;
            for (int i = 0; i < all.Count; i++)
            {
                Litter l = all[i];
                if (l.failed || l.batches.Count == 0 || l.pqs == null || !l.pqs.isActive || FlightGlobals.currentMainBody != l.body) continue;
                try { l.Show(cam); } catch (Exception e) { l.failed = true; Log.Warn($"superlaser: rocks and trees on {l.body.bodyName}: {e}"); }
            }
        }

        static readonly Matrix4x4[][] many = NewMany();
        static Matrix4x4[][] NewMany() { var m = new Matrix4x4[4][]; for (int i = 0; i < m.Length; i++) m[i] = new Matrix4x4[1023]; return m; }
        static readonly int[] count = new int[4];

        void Show(Camera cam)
        {
            Load(field);
            Texture m = map();
            if (rock == null || tree == null) { rock = new Material(FfwShaders.ChunkScatter) { enableInstancing = true }; tree = new Material(FfwShaders.ChunkScatter) { enableInstancing = true }; dress(rock); dress(tree); tree.SetFloat("_Tree", 1); dressed = m; }
            else if (m != dressed) { dress(rock); dress(tree); dressed = m; }
            KerbinChunk.Frame(rock, body, pqs, field);
            PlanetKill.Wreck w = PlanetKill.wrecks.Find(x => x.Name == ChunkPiece.PlanetOf(body.bodyName) || x.Name == body.bodyName);
            tree.SetFloat("_Embers", w != null ? (float)Math.Exp(-Math.Max(0, Planetarium.GetUniversalTime() - w.At) / 21600) : 0);

            Vector3 eye = cam.transform.position, ahead = cam.transform.forward;
            float t = Time.time; bool looked = false; int starting = 0;
            foreach (Batch b in batches)
            {
                if (b.Things != null) continue;
                if (b.Making == null)
                {
                    if (starting >= 2 || b.Quad == null || b.Quad.mesh == null || b.Quad.mesh.vertexCount < Side * Side || (b.Quad.transform.position - eye).sqrMagnitude > 4000f * 4000) continue;
                    starting++;
                    Transform q = b.Quad.transform; Vector3[] v = b.Quad.mesh.vertices;
                    Vector3d at = (Vector3d)pqs.transform.InverseTransformPoint(q.position); Quaternion turn = Quaternion.Inverse(pqs.transform.rotation) * q.rotation;
                    int seed = GroundSeed(b.At);
                    b.Wide = (v[0] - v[Side * Side - 1]).magnitude * 0.75f;
                    Func<Vector3d, bool> bare = Craters.Bare(body);
                    b.Making = Task.Run(() => Lay(v, at, turn, seed, bare));
                }
                else if (b.Making.IsCompleted) { b.Things = b.Making.Result; b.Making = null; b.Born = -1; }      // (a fault there comes out here)
            }
            for (int k = 0; k < models.Length; k++)
            {
                if (models[k] == null) continue;
                ScatterKind kind = ScatterKind.All[k];
                if (kind.Tree && !trees) continue;
                Array.Clear(count, 0, count.Length);
                foreach (Batch b in batches)
                {
                    if (b.Things == null || b.Quad == null || !b.Quad.isVisible || b.Quad.positionPlanetRelative != b.At) continue;
                    Vector3 to = b.Quad.transform.position - eye;
                    if (to.magnitude - b.Wide > 2900) continue;
                    Matrix4x4 l2w = b.Quad.transform.localToWorldMatrix;
                    // (buildings turn up a while after the ground does)
                    if (t > b.Look && !looked) { looked = true; b.Bases = Bases(b.Quad.transform.position); if (b.Bases) Clear(b, l2w); b.Look = t + (b.Bases ? 8 + b.Quad.GetInstanceID() % 16 * 0.25f : 120); if (b.Born < 0) b.Born = t; }
                    if (b.Born < 0 || to.magnitude - b.Wide > kind.Range || Vector3.Dot(to, ahead) < -b.Wide - 120) continue;
                    float grow = Mathf.Clamp01((t - b.Born) / 1.2f);
                    Thing[] things = b.Things[k];
                    for (int i = 0; i < things.Length; i++)
                    {
                        if (things[i].Hidden) continue;
                        Vector3 d = l2w.MultiplyPoint3x4(things[i].P) - eye; float far = d.magnitude;
                        if (far > kind.Range || Vector3.Dot(d, ahead) < -100) continue;
                        float show = ScatterKind.Shows(far / kind.Range) * grow;
                        if (show <= 0.02f) continue;
                        int lod = 0; while (lod < kind.To.Length && far > kind.To[lod]) lod++;
                        Matrix4x4 x = l2w * things[i].M;
                        if (show < 1) for (int c = 0; c < 3; c++) x.SetColumn(c, x.GetColumn(c) * show);
                        many[lod][count[lod]++] = x * models[k][lod].Own;
                        if (count[lod] == 1023) Flush(cam, kind, k, lod);
                    }
                }
                for (int lod = 0; lod <= kind.To.Length; lod++) Flush(cam, kind, k, lod);
            }
        }

        void Flush(Camera cam, ScatterKind kind, int k, int lod)
        {
            if (count[lod] == 0) return;
            Graphics.DrawMeshInstanced(models[k][lod].Mesh, 0, kind.Tree ? tree : rock, many[lod], count[lod], null,
                lod < 2 && kind.Range > 300 ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off, true, 15, cam);
            count[lod] = 0;
        }

        bool Bases(Vector3 at)
        {
            if (!trees) return false;
            if (cities == null || Time.time > citiesAt) { cities = pqs.GetComponentsInChildren<PQSCity>(true); citiesAt = Time.time + 30; }      // (Kerbal Konstructs adds its own)
            foreach (PQSCity c in cities)
                if (c != null && c.gameObject.activeInHierarchy && (c.transform.position - at).sqrMagnitude < 9000f * 9000) return true;
            return false;
        }
        PQSCity[] cities; float citiesAt;

        static int GroundSeed(Vector3d d) { unchecked { return ((int)Math.Round(d.x * 2e6) * 73856093) ^ ((int)Math.Round(d.y * 2e6) * 19349663) ^ ((int)Math.Round(d.z * 2e6) * 83492791); } }
    }
}
