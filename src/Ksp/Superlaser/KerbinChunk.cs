using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using FarFutureWeaponry.Core;
using UnityEngine;

namespace FarFutureWeaponry
{
    /// <summary>
    /// What's left of Kerbin after the superlaser: a fragment, about a tenth of it, round the KSC (<see cref="ChunkField"/>).
    /// <para>Its terrain is reshaped by a terrain mod (<see cref="PQSMod_FFWChunk"/>, run last of all of Kerbin's), and
    /// drawn grey and black with glowing cracks (the FFW chunk shader, in place of Kerbin's own, Parallax's included). In
    /// scaled space (from far off and on the map) it's a mesh of the same shape, with textures made from the same field
    /// (made once, in the background, and kept in PluginData).</para>
    /// <para>Its water, air, clouds and other places to land go: every site but the KSC, stock ones and other mods'.</para>
    /// <para><see cref="Apply"/> on the explosion and on every load of a save where it happened; <see cref="Restore"/>
    /// on reverting to before (or loading another save).</para>
    /// </summary>
    internal static class KerbinChunk
    {
        internal static ChunkField Field;           // (while Kerbin is a chunk)
        static CelestialBody body;
        static PQSMod_FFWChunk mod;
        static Material terrainMat, ownSurface;

        // what we change, to put back
        static readonly List<KeyValuePair<GameObject, bool>> hidden = new List<KeyValuePair<GameObject, bool>>();
        static readonly List<PQSMod> modsOff = new List<PQSMod>();
        static PQSLandControl landControl; static bool landScatter;
        static Mesh scaledMesh, ownMesh; static Material scaledMat; static Material[] ownScaledMats;

        public static bool Active => Field != null;

        internal const double ClearRadians = 0.03;      // sites further than this from the KSC go (about 18 km)

        /// <summary>The KSC's direction from Kerbin's centre in its terrain's frame.</summary>
        internal static Vector3d KscDirection(CelestialBody b)
        {
            if (b.pqsController != null)
                foreach (PQSCity c in b.pqsController.GetComponentsInChildren<PQSCity>(true))
                    if (c != null && c.name == "KSC" && c.repositionRadial.sqrMagnitude > 1e-6) return ((Vector3d)c.repositionRadial).normalized;
            return b.GetRelSurfaceNVector(-0.0972, -74.5577).normalized;
        }

        internal static ChunkField FieldFor(CelestialBody b)
        {
            Vector3d d = KscDirection(b);
            double r = b.pqsController != null ? b.pqsController.radius : b.Radius;
            return new ChunkField(r, d.x, d.y, d.z);
        }

        /// <summary>Whether this world position is over the chunk's KSC face (not off its broken sides or past them).</summary>
        internal static bool OverCap(CelestialBody b, ChunkField f, Vector3d world)
        {
            Vector3d rel = b.GetRelSurfaceNVector(b.GetLatitude(world), b.GetLongitude(world));
            return f.OnCap(rel.x, rel.y, rel.z);
        }

        // ---- Applying it ----

        internal static void Apply(CelestialBody b)
        {
            if (b == null) return;
            if (Active) { if (body == b) Refresh(); return; }
            body = b;
            Field = FieldFor(b);
            try { Terrain(b); } catch (Exception e) { Log.Warn($"superlaser: Kerbin's terrain: {e}"); }
            try { WaterAndAir(b); } catch (Exception e) { Log.Warn($"superlaser: Kerbin's water and air: {e}"); }
            try { Sites(b); } catch (Exception e) { Log.Warn($"superlaser: Kerbin's sites: {e}"); }
            try { OtherMods.Off(b); } catch (Exception e) { Log.Warn($"superlaser: other mods on Kerbin: {e}"); }
            try { Scaled(b); } catch (Exception e) { Log.Warn($"superlaser: Kerbin's scaled body: {e}"); }
            Rebuild(b.pqsController);
            Log.Info("superlaser: Kerbin is now a fragment round the KSC");
        }

        /// <summary>After a scene change: what other mods (and KSP) set up again.</summary>
        internal static void Refresh()
        {
            if (!Active || body == null) return;
            try { WaterAndAir(body); } catch (Exception e) { Log.Warn($"superlaser: Kerbin's water and air: {e}"); }
            try { OtherMods.Off(body); } catch (Exception e) { Log.Warn($"superlaser: other mods on Kerbin: {e}"); }
            try { LaunchSitesOff(); } catch (Exception e) { Log.Warn($"superlaser: Kerbin's launch sites: {e}"); }
            if (ScaledReady != null) Swap();
        }

        static void Terrain(CelestialBody b)
        {
            PQS pqs = b.pqsController;
            if (pqs == null) return;
            var go = new GameObject("FFW chunk");
            go.transform.SetParent(pqs.transform, false);
            go.layer = pqs.gameObject.layer;
            mod = go.AddComponent<PQSMod_FFWChunk>();
            mod.sphere = pqs; mod.field = Field; mod.order = int.MaxValue - 10; mod.modEnabled = true;
            if (FfwShaders.ChunkTerrain != null)
            {
                terrainMat = new Material(FfwShaders.ChunkTerrain);
                terrainMat.SetFloat("_PlanetOpacity", 1);
                mod.material = terrainMat;
                // (new quads get it from the start; and Parallax reads it)
                ownSurface = pqs.surfaceMaterial; pqs.surfaceMaterial = terrainMat;
            }
            else Log.Warn("superlaser: no chunk terrain shader (the shader bundle): Kerbin's own terrain look, greyed");
            mod.glowInAlpha = terrainMat != null;
            // no trees or rocks
            landControl = pqs.GetComponentInChildren<PQSLandControl>(true);
            if (landControl != null) { landScatter = landControl.createScatter; landControl.createScatter = false; }
        }

        // The terrain made again (with its mods as they are now); if it isn't running, it'll pick them up when it starts.
        static void Rebuild(PQS pqs)
        {
            if (pqs == null) return;
            try
            {
                if (pqs.gameObject.activeInHierarchy) pqs.RebuildSphere();
                else pqs.ResetSphere();
            }
            catch (Exception e) { Log.Warn($"superlaser: rebuilding Kerbin's terrain: {e}"); }
        }

        static void WaterAndAir(CelestialBody b)
        {
            b.atmosphere = false; b.ocean = false;
            if (b.afg != null) Hide(b.afg.gameObject);
            if (b.pqsController != null)
                foreach (PQS child in b.pqsController.ChildSpheres)
                    if (child != null) Hide(child.gameObject);
        }

        internal static void Hide(GameObject go)
        {
            if (go == null) return;
            if (!hidden.Exists(kv => kv.Key == go)) hidden.Add(new KeyValuePair<GameObject, bool>(go, go.activeSelf));
            if (go.activeSelf) go.SetActive(false);
        }

        /// <summary>Everything that isn't the KSC: towns, airfields, monuments, launch sites (stock and Making History's),
        /// and their flattened ground.</summary>
        static void Sites(CelestialBody b)
        {
            PQS pqs = b.pqsController;
            if (pqs == null) return;
            Vector3d ksc = KscDirection(b);
            bool Far(Vector3d d) => d.sqrMagnitude > 1e-9 && Vector3d.Angle(ksc, d) * Math.PI / 180 > ClearRadians;
            foreach (PQSCity c in pqs.GetComponentsInChildren<PQSCity>(true))
            {
                if (c == null || c.name == "KSC" || !Far(c.repositionRadial)) continue;
                Off(c);
            }
            foreach (PQSCity2 c in pqs.GetComponentsInChildren<PQSCity2>(true))
            {
                if (c == null) continue;
                if (!Far(b.GetRelSurfaceNVector(c.lat, c.lon))) continue;
                Off(c);
            }
            foreach (PQSMod_MapDecal d in pqs.GetComponentsInChildren<PQSMod_MapDecal>(true))
                if (d != null && d.modEnabled && Far(d.position)) { d.modEnabled = false; modsOff.Add(d); }
            foreach (PQSMod_MapDecalTangent d in pqs.GetComponentsInChildren<PQSMod_MapDecalTangent>(true))
                if (d != null && d.modEnabled && Far(d.position)) { d.modEnabled = false; modsOff.Add(d); }
            LaunchSitesOff();
        }

        static void Off(PQSMod m)
        {
            Log.Info($"superlaser: {m.name} on Kerbin is gone");
            if (m.modEnabled) { m.modEnabled = false; modsOff.Add(m); }
            Hide(m.gameObject);
        }

        // ---- Launch sites ----

        static readonly List<LaunchSite> sitesOff = new List<LaunchSite>();

        /// <summary>Takes every launch site but the KSC's (the runway and the pad) out of KSP's list.</summary>
        static void LaunchSitesOff()
        {
            if (PSystemSetup.Instance == null || body == null) return;
            List<LaunchSite> list = PSystemSetup.Instance.LaunchSites;
            if (list == null) return;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                LaunchSite s = list[i];
                if (s == null || s.Body != body) continue;
                if (s.name == "LaunchPad" || s.name == "Runway") continue;
                Log.Info($"superlaser: the {s.name} launch site is gone");
                sitesOff.Add(s); list.RemoveAt(i);
            }
            OtherMods.LaunchSitesOff();
        }

        // ---- Scaled space ----

        const int FaceVerts = 81, FaceTex = 512;
        const string CacheVersion = "2";
        static volatile ScaledData ScaledReady;
        static Thread worker;

        sealed class ScaledData
        {
            public Vector3[] Verts, Normals; public Vector2[] Uv; public int[] Tris;
            public Color32[] Main, Glow;
        }

        static void Scaled(CelestialBody b)
        {
            if (b.scaledBody == null) return;
            MeshFilter mf = b.scaledBody.GetComponent<MeshFilter>();
            MeshRenderer mr = b.scaledBody.GetComponent<MeshRenderer>();
            if (mf == null || mr == null) return;
            if (ownMesh == null) { ownMesh = mf.sharedMesh; ownScaledMats = mr.sharedMaterials; }
            // the mesh's radius in its own units (stock: 1000)
            float meshR = 1000;
            if (ownMesh != null && ownMesh.vertexCount > 0) { Vector3[] v = ownMesh.vertices; double s = 0; int n = Math.Min(v.Length, 400); for (int i = 0; i < n; i++) s += v[i * v.Length / n].magnitude; meshR = (float)(s / n); }
            // its frame: the body's (ScaledMovement turns it as the body); the terrain's within that
            Quaternion toScaled = Quaternion.Inverse(b.transform.rotation) * b.pqsController.transform.rotation;
            try { Rocks(b, meshR, toScaled); } catch (Exception e) { Log.Warn($"superlaser: the rocks round Kerbin's fragment: {e}"); }
            ChunkField f = Field;
            string cache = CachePath(f);
            ScaledReady = null;
            worker = new Thread(() =>
            {
                try { ScaledReady = Build(f, meshR, toScaled, cache); }
                catch (Exception e) { Log.Warn($"superlaser: making Kerbin's scaled body: {e}"); }
            }) { IsBackground = true, Priority = System.Threading.ThreadPriority.BelowNormal };
            worker.Start();
        }

        // ---- Rocks round it ----
        // Pieces broken off with it, drifting round it (for now part of its look: no gravity of their own, nothing to touch).
        // Each drawn twice: in scaled space (far off, the map) and in the local scene (close up, over the terrain).

        const int RockCount = 46;
        static readonly List<GameObject> rocks = new List<GameObject>();
        static readonly List<Mesh> rockMeshes = new List<Mesh>();
        static Material rockMat;

        static void Rocks(CelestialBody b, float meshR, Quaternion toScaled)
        {
            ChunkField f = Field;
            var rnd = new System.Random(7351);
            double R = f.Radius;
            Shader sh = FfwShaders.ChunkTerrain ?? Shader.Find("KSP/Diffuse");
            rockMat = terrainMat != null ? terrainMat : new Material(sh);
            int made = 0;
            for (int tries = 0; made < RockCount && tries < RockCount * 40; tries++)
            {
                // a direction away from the KSC's face (round the broken sides and the end), a distance off the rock
                double z = rnd.NextDouble() * 2 - 1, a = rnd.NextDouble() * Math.PI * 2, s = Math.Sqrt(1 - z * z);
                double x = s * Math.Cos(a), y = s * Math.Sin(a);
                if (f.Angle(x, y, z) < f.Cap * 0.75) continue;
                double size = R * Math.Exp(Math.Log(0.002) + (Math.Log(0.035) - Math.Log(0.002)) * Math.Pow(rnd.NextDouble(), 2.2));
                double r = R * (0.25 + 1.0 * rnd.NextDouble());
                if (r < f.At(x, y, z, R).Height + size * 2.5) continue;
                Mesh m = RockMesh(f, rnd, new Vector3d(-x, -y, -z));
                rockMeshes.Add(m);
                Vector3 at = new Vector3((float)(x * r), (float)(y * r), (float)(z * r));
                Quaternion turn = Quaternion.Euler((float)(rnd.NextDouble() * 360), (float)(rnd.NextDouble() * 360), (float)(rnd.NextDouble() * 360));
                Vector3 shape = new Vector3(1, (float)(0.55 + 0.45 * rnd.NextDouble()), (float)(0.45 + 0.4 * rnd.NextDouble())) * (float)size;
                // close up
                if (b.pqsController != null)
                {
                    var g = new GameObject("FFW rock " + made) { layer = 15 };
                    g.transform.SetParent(b.pqsController.transform, false);
                    g.transform.localPosition = at; g.transform.localRotation = turn; g.transform.localScale = shape;
                    g.AddComponent<MeshFilter>().sharedMesh = m;
                    var mr = g.AddComponent<MeshRenderer>(); mr.sharedMaterial = rockMat;
                    rocks.Add(g);
                }
                // far off
                if (b.scaledBody != null)
                {
                    var g = new GameObject("FFW rock " + made + " (far)") { layer = 10 };
                    g.transform.SetParent(b.scaledBody.transform, false);
                    g.transform.localPosition = toScaled * (at * (float)(meshR / R));
                    g.transform.localRotation = toScaled * turn; g.transform.localScale = shape * (float)(meshR / R);
                    g.AddComponent<MeshFilter>().sharedMesh = m;
                    var mr = g.AddComponent<MeshRenderer>(); mr.sharedMaterial = rockMat;
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    rocks.Add(g);
                }
                made++;
            }
            Log.Info($"superlaser: {made} rocks round Kerbin's fragment");
        }

        // A lumpy, broken rock (unit size): an icosphere pushed in and out, in blocks; grey, glowing molten on the side
        // that faced the core.
        static Mesh RockMesh(ChunkField f, System.Random rnd, Vector3d inward)
        {
            var verts = new List<Vector3>(); var tris = new List<int>();
            float p = (1 + Mathf.Sqrt(5)) / 2;
            foreach (Vector3 v in new[] { new Vector3(-1, p, 0), new Vector3(1, p, 0), new Vector3(-1, -p, 0), new Vector3(1, -p, 0), new Vector3(0, -1, p), new Vector3(0, 1, p),
                                          new Vector3(0, -1, -p), new Vector3(0, 1, -p), new Vector3(p, 0, -1), new Vector3(p, 0, 1), new Vector3(-p, 0, -1), new Vector3(-p, 0, 1) })
                verts.Add(v.normalized);
            tris.AddRange(new[] { 0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
                                  3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1 });
            for (int level = 0; level < 2; level++)
            {
                var mid = new Dictionary<long, int>(); var nt = new List<int>();
                int Mid(int i, int j)
                {
                    long k = i < j ? ((long)i << 32) | (uint)j : ((long)j << 32) | (uint)i;
                    if (mid.TryGetValue(k, out int at)) return at;
                    verts.Add(((verts[i] + verts[j]) * 0.5f).normalized); mid[k] = verts.Count - 1; return verts.Count - 1;
                }
                for (int i = 0; i < tris.Count; i += 3)
                {
                    int a = tris[i], b = tris[i + 1], c = tris[i + 2], ab = Mid(a, b), bc = Mid(b, c), ca = Mid(c, a);
                    nt.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
                }
                tris = nt;
            }
            double o = rnd.NextDouble() * 100;
            var cols = new Color[verts.Count];
            Vector3 inw = ((Vector3)inward).normalized;
            for (int i = 0; i < verts.Count; i++)
            {
                Vector3 v = verts[i];
                double bump = 0.35 * (f.Fbm(v.x * 1.8 + o, v.y * 1.8, v.z * 1.8, 3, 40) - 0.5) + 0.25 * (f.Block(v.x * 2.2 + o, v.y * 2.2, v.z * 2.2, 41) - 0.5);
                verts[i] = v * (float)(1 + bump);
                float g = 0.17f + 0.12f * (float)f.Fbm(v.x * 6 + o, v.y * 6, v.z * 6, 2, 42);
                float molten = Mathf.Clamp01((Vector3.Dot(v, inw) - 0.35f) / 0.65f) * (float)(0.5 + 0.5 * f.Fbm(v.x * 5 + o, v.y * 5, v.z * 5, 2, 43));
                cols[i] = new Color(g, g * 0.98f, g * 0.95f, terrainMat != null ? molten : 1);
            }
            // (unshared corners for a faceted, broken look)
            var fv = new Vector3[tris.Count]; var fc = new Color[tris.Count]; var ft = new int[tris.Count];
            for (int i = 0; i < tris.Count; i++) { fv[i] = verts[tris[i]]; fc[i] = cols[tris[i]]; ft[i] = i; }
            for (int i = 0; i < ft.Length; i += 3)
            {
                // outward winding (Unity: the face points along Cross(b - a, c - a))
                Vector3 n = Vector3.Cross(fv[i + 1] - fv[i], fv[i + 2] - fv[i]);
                if (Vector3.Dot(n, fv[i] + fv[i + 1] + fv[i + 2]) < 0) { ft[i + 1] = i + 2; ft[i + 2] = i + 1; }
            }
            var m = new Mesh { name = "FFW rock" };
            m.vertices = fv; m.colors = fc; m.triangles = ft;
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        static void DropRocks()
        {
            foreach (GameObject g in rocks) if (g != null) UnityEngine.Object.Destroy(g);
            rocks.Clear();
            foreach (Mesh m in rockMeshes) if (m != null) UnityEngine.Object.Destroy(m);
            rockMeshes.Clear();
            if (rockMat != null && rockMat != terrainMat) UnityEngine.Object.Destroy(rockMat);
            rockMat = null;
        }

        static string CachePath(ChunkField f)
        {
            string dir = Path.Combine(KSPUtil.ApplicationRootPath, "GameData/FarFutureWeaponry/PluginData");
            Directory.CreateDirectory(dir);
            int key = (f.Radius.ToString("R") + KscDirection(body).ToString("R")).GetHashCode();
            return Path.Combine(dir, $"KerbinChunk-{CacheVersion}-{key:X8}.bin");
        }

        /// <summary>Every frame while Kerbin's a chunk: puts the scaled body in place when it's made.</summary>
        internal static void Update()
        {
            if (!Active || body == null) return;
            OtherMods.Tick();
            if (ScaledReady != null && body.scaledBody != null && (scaledMesh == null || !Swapped())) Swap();
        }

        // (Scatterer puts Kerbin's own mesh back when it unloads, and adds a material when it loads)
        static bool Swapped()
        {
            MeshFilter mf = body.scaledBody.GetComponent<MeshFilter>();
            MeshRenderer mr = body.scaledBody.GetComponent<MeshRenderer>();
            if (mf == null || mr == null) return true;
            if (mf.sharedMesh != scaledMesh) return false;
            swapMats.Clear(); mr.GetSharedMaterials(swapMats);
            return swapMats.Count == 1 && swapMats[0] == scaledMat;
        }
        static bool saidSwapped;
        static readonly List<Material> swapMats = new List<Material>();

        static void Swap()
        {
            ScaledData d = ScaledReady;
            if (d == null || body == null || body.scaledBody == null) return;
            MeshFilter mf = body.scaledBody.GetComponent<MeshFilter>();
            MeshRenderer mr = body.scaledBody.GetComponent<MeshRenderer>();
            if (mf == null || mr == null) return;
            if (scaledMesh == null)
            {
                scaledMesh = new Mesh { name = "FFW Kerbin chunk" };
                scaledMesh.vertices = d.Verts; scaledMesh.normals = d.Normals; scaledMesh.uv = d.Uv; scaledMesh.triangles = d.Tris;
                scaledMesh.RecalculateBounds(); scaledMesh.RecalculateTangents();
                var main = new Texture2D(FaceTex * 3, FaceTex * 2, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, name = "FFW Kerbin chunk" };
                main.SetPixels32(d.Main); main.Apply(true, true);
                var glow = new Texture2D(FaceTex * 3, FaceTex * 2, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, name = "FFW Kerbin chunk glow" };
                glow.SetPixels32(d.Glow); glow.Apply(true, true);
                Shader sh = Shader.Find("KSP/Emissive/Diffuse") ?? Shader.Find("KSP/Diffuse") ?? Shader.Find("Diffuse");
                scaledMat = new Material(sh);
                scaledMat.SetTexture("_MainTex", main);
                if (scaledMat.HasProperty("_Emissive")) scaledMat.SetTexture("_Emissive", glow);
                if (scaledMat.HasProperty("_EmissiveColor")) scaledMat.SetColor("_EmissiveColor", Color.white);
            }
            if (mf.sharedMesh != scaledMesh) mf.sharedMesh = scaledMesh;
            // (all of them: Scatterer adds one of its own)
            mr.sharedMaterials = new[] { scaledMat };
            if (!saidSwapped) { saidSwapped = true; Log.Info("superlaser: Kerbin's scaled body is now the fragment"); }
        }

        // (in the background) the scaled mesh and its textures: a cube-sphere in six faces, each face's texture a tile of a
        // 3×2 atlas, every vertex and texel from the field; kept on disk (it takes a while to make)
        static ScaledData Build(ChunkField f, float meshR, Quaternion toScaled, string cache)
        {
            var d = new ScaledData();
            int vn = FaceVerts * FaceVerts * 6;
            d.Verts = new Vector3[vn]; d.Normals = new Vector3[vn]; d.Uv = new Vector2[vn];
            d.Tris = new int[(FaceVerts - 1) * (FaceVerts - 1) * 6 * 6];
            int W = FaceTex * 3, H = FaceTex * 2;
            bool cached = LoadCache(cache, W * H, out d.Main, out d.Glow);
            if (!cached) { d.Main = new Color32[W * H]; d.Glow = new Color32[W * H]; }
            int threads = Math.Max(1, Math.Min(6, Environment.ProcessorCount - 1));
            var done = new CountdownEvent(threads);
            for (int th = 0; th < threads; th++)
            {
                int me = th;
                new Thread(() =>
                {
                    try
                    {
                        for (int face = 0; face < 6; face++)
                        {
                            // vertices
                            for (int j = me; j < FaceVerts; j += threads)
                                for (int i = 0; i < FaceVerts; i++)
                                {
                                    int k = face * FaceVerts * FaceVerts + j * FaceVerts + i;
                                    double a = -1 + 2.0 * i / (FaceVerts - 1), c = -1 + 2.0 * j / (FaceVerts - 1);
                                    Dir(face, a, c, out double x, out double y, out double z);
                                    double h = f.At(x, y, z, f.Radius).Height / f.Radius;
                                    Vector3 p = new Vector3((float)(x * h), (float)(y * h), (float)(z * h));
                                    d.Verts[k] = toScaled * (p * meshR);
                                    d.Normals[k] = toScaled * Normal(f, x, y, z);
                                    float tu = (face % 3) * FaceTex + 0.5f + (float)(i / (double)(FaceVerts - 1)) * (FaceTex - 1);
                                    float tv = (face / 3) * FaceTex + 0.5f + (float)(j / (double)(FaceVerts - 1)) * (FaceTex - 1);
                                    d.Uv[k] = new Vector2(tu / W, tv / H);
                                }
                            if (cached) continue;
                            // texels
                            for (int j = me; j < FaceTex; j += threads)
                                for (int i = 0; i < FaceTex; i++)
                                {
                                    double a = -1 + 2.0 * i / (FaceTex - 1), c = -1 + 2.0 * j / (FaceTex - 1);
                                    Dir(face, a, c, out double x, out double y, out double z);
                                    ChunkField.Sample s = f.At(x, y, z, f.Radius);
                                    int px = (face % 3) * FaceTex + i, py = (face / 3) * FaceTex + j;
                                    byte g = (byte)Math.Max(0, Math.Min(255, s.Grey * 255));
                                    d.Main[py * W + px] = new Color32(g, (byte)(g * 0.98), (byte)(g * 0.95), 255);
                                    double gl = s.Glow * s.Glow;
                                    d.Glow[py * W + px] = new Color32((byte)(255 * Math.Min(1, gl * 1.6)), (byte)(255 * Math.Min(1, gl * 0.65)), (byte)(255 * Math.Min(1, gl * 0.12)), 255);
                                }
                        }
                    }
                    catch (Exception e) { Log.Warn($"superlaser: making Kerbin's scaled body: {e.Message}"); }
                    finally { done.Signal(); }
                }) { IsBackground = true, Priority = System.Threading.ThreadPriority.BelowNormal }.Start();
            }
            done.Wait();
            // the triangles (clockwise seen from outside, Unity's front faces)
            int t = 0;
            for (int face = 0; face < 6; face++)
                for (int j = 0; j < FaceVerts - 1; j++)
                    for (int i = 0; i < FaceVerts - 1; i++)
                    {
                        int k = face * FaceVerts * FaceVerts + j * FaceVerts + i;
                        int a = k, b = k + 1, c = k + FaceVerts, e = k + FaceVerts + 1;
                        // (Unity: a triangle faces the way Cross(b - a, c - a) points; outwards here)
                        Vector3 n = Vector3.Cross(d.Verts[b] - d.Verts[a], d.Verts[c] - d.Verts[a]);
                        bool flip = Vector3.Dot(n, d.Verts[a]) < 0;
                        if (!flip) { d.Tris[t++] = a; d.Tris[t++] = b; d.Tris[t++] = c; d.Tris[t++] = b; d.Tris[t++] = e; d.Tris[t++] = c; }
                        else { d.Tris[t++] = a; d.Tris[t++] = c; d.Tris[t++] = b; d.Tris[t++] = b; d.Tris[t++] = c; d.Tris[t++] = e; }
                    }
            if (!cached) SaveCache(cache, d.Main, d.Glow);
            return d;
        }

        // A point on a cube face (a, c in -1..1) to a direction on the sphere.
        static void Dir(int face, double a, double c, out double x, out double y, out double z)
        {
            switch (face)
            {
                case 0: x = 1; y = c; z = -a; break;
                case 1: x = -1; y = c; z = a; break;
                case 2: x = a; y = 1; z = -c; break;
                case 3: x = a; y = -1; z = c; break;
                case 4: x = a; y = c; z = 1; break;
                default: x = -a; y = c; z = -1; break;
            }
            double l = Math.Sqrt(x * x + y * y + z * z); x /= l; y /= l; z /= l;
        }

        static Vector3 Normal(ChunkField f, double x, double y, double z)
        {
            double ax = Math.Abs(y) < 0.9 ? 0 : 1, ay = Math.Abs(y) < 0.9 ? 1 : 0;
            double t1x = ay * z, t1y = -ax * z, t1z = ax * y - ay * x;
            double l = Math.Sqrt(t1x * t1x + t1y * t1y + t1z * t1z); t1x /= l; t1y /= l; t1z /= l;
            double t2x = y * t1z - z * t1y, t2y = z * t1x - x * t1z, t2z = x * t1y - y * t1x;
            const double e = 0.004;
            Vector3d P(double px, double py, double pz) { double q = Math.Sqrt(px * px + py * py + pz * pz); px /= q; py /= q; pz /= q; double h = f.At(px, py, pz, f.Radius).Height; return new Vector3d(px * h, py * h, pz * h); }
            Vector3d p1 = P(x + t1x * e, y + t1y * e, z + t1z * e) - P(x - t1x * e, y - t1y * e, z - t1z * e);
            Vector3d p2 = P(x + t2x * e, y + t2y * e, z + t2z * e) - P(x - t2x * e, y - t2y * e, z - t2z * e);
            Vector3d n = Vector3d.Cross(p1, p2).normalized;
            if (n.x * x + n.y * y + n.z * z < 0) n = -n;
            return (Vector3)n;
        }

        static bool LoadCache(string path, int n, out Color32[] main, out Color32[] glow)
        {
            main = glow = null;
            try
            {
                if (!File.Exists(path)) return false;
                byte[] b = File.ReadAllBytes(path);
                if (b.Length != n * 8) return false;
                main = new Color32[n]; glow = new Color32[n];
                for (int i = 0; i < n; i++)
                {
                    main[i] = new Color32(b[i * 4], b[i * 4 + 1], b[i * 4 + 2], b[i * 4 + 3]);
                    int o = n * 4 + i * 4;
                    glow[i] = new Color32(b[o], b[o + 1], b[o + 2], b[o + 3]);
                }
                return true;
            }
            catch { main = glow = null; return false; }
        }

        static void SaveCache(string path, Color32[] main, Color32[] glow)
        {
            try
            {
                int n = main.Length; var b = new byte[n * 8];
                for (int i = 0; i < n; i++)
                {
                    b[i * 4] = main[i].r; b[i * 4 + 1] = main[i].g; b[i * 4 + 2] = main[i].b; b[i * 4 + 3] = main[i].a;
                    int o = n * 4 + i * 4;
                    b[o] = glow[i].r; b[o + 1] = glow[i].g; b[o + 2] = glow[i].b; b[o + 3] = glow[i].a;
                }
                File.WriteAllBytes(path, b);
            }
            catch (Exception e) { Log.Warn($"superlaser: keeping Kerbin's scaled textures: {e.Message}"); }
        }

        // ---- Putting it back ----

        internal static void Restore(CelestialBody b)
        {
            if (!Active) return;
            Log.Info("superlaser: Kerbin restored from a fragment");
            try
            {
                DropRocks();
                if (mod != null) { mod.modEnabled = false; UnityEngine.Object.Destroy(mod.gameObject); }
                mod = null;
                if (terrainMat != null) UnityEngine.Object.Destroy(terrainMat);
                terrainMat = null;
                if (landControl != null) landControl.createScatter = landScatter;
                landControl = null;
                foreach (PQSMod m in modsOff) if (m != null) m.modEnabled = true;
                modsOff.Clear();
                foreach (var kv in hidden) if (kv.Key != null) kv.Key.SetActive(kv.Value);
                hidden.Clear();
                if (PSystemSetup.Instance != null && PSystemSetup.Instance.LaunchSites != null)
                    foreach (LaunchSite s in sitesOff) if (s != null && !PSystemSetup.Instance.LaunchSites.Contains(s)) PSystemSetup.Instance.LaunchSites.Add(s);
                sitesOff.Clear();
                OtherMods.On();
                if (b.scaledBody != null)
                {
                    MeshFilter mf = b.scaledBody.GetComponent<MeshFilter>();
                    MeshRenderer mr = b.scaledBody.GetComponent<MeshRenderer>();
                    if (mf != null && ownMesh != null) mf.sharedMesh = ownMesh;
                    if (mr != null && ownScaledMats != null) mr.sharedMaterials = ownScaledMats;
                }
                if (scaledMesh != null) UnityEngine.Object.Destroy(scaledMesh);
                if (scaledMat != null)
                {
                    UnityEngine.Object.Destroy(scaledMat.GetTexture("_MainTex"));
                    if (scaledMat.HasProperty("_Emissive")) UnityEngine.Object.Destroy(scaledMat.GetTexture("_Emissive"));
                    UnityEngine.Object.Destroy(scaledMat);
                }
                scaledMesh = null; scaledMat = null; ownMesh = null; ownScaledMats = null; ScaledReady = null;
                Field = null; body = null;
                if (b.pqsController != null && ownSurface != null) b.pqsController.surfaceMaterial = ownSurface;
                ownSurface = null;
                Rebuild(b.pqsController);
            }
            catch (Exception e) { Log.Warn($"superlaser: restoring Kerbin: {e}"); Field = null; body = null; }
        }
    }

    /// <summary>The terrain mod that makes Kerbin's terrain the fragment (last of all its terrain mods).</summary>
    public class PQSMod_FFWChunk : PQSMod
    {
        internal ChunkField field;
        internal Material material;
        internal bool glowInAlpha;
        double lx = 2, ly, lz; ChunkField.Sample last;

        public override void OnSetup()
        {
            requirements = PQS.ModiferRequirements.Default;
        }

        ChunkField.Sample Sample(PQS.VertexBuildData data)
        {
            Vector3d d = data.directionFromCenter;
            if (d.x == lx && d.y == ly && d.z == lz) return last;
            last = field.At(d.x, d.y, d.z, data.vertHeight);
            lx = d.x; ly = d.y; lz = d.z;
            return last;
        }

        public override void OnVertexBuildHeight(PQS.VertexBuildData data)
        {
            if (field == null) return;
            lx = 2;     // (a new vertex: its height before ours is new too)
            data.vertHeight = Sample(data).Height;
        }

        public override void OnVertexBuild(PQS.VertexBuildData data)
        {
            if (field == null) return;
            ChunkField.Sample s = Sample(data);
            float g = (float)s.Grey;
            data.vertColor = new Color(g, g * 0.98f, g * 0.95f, glowInAlpha ? (float)s.Glow : 1f);
        }

        public override double GetVertexMinHeight() => field != null ? -(field.Radius - field.CoreRadius * 0.5) : 0;

        public override void OnQuadCreate(PQ quad) { Paint(quad); }
        public override void OnQuadBuilt(PQ quad) { Paint(quad); }

        void Paint(PQ quad)
        {
            if (material != null && quad != null && quad.meshRenderer != null && quad.meshRenderer.sharedMaterial != material)
                quad.meshRenderer.sharedMaterial = material;
        }
    }
}
