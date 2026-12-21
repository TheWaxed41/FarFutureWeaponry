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
    /// scaled space (from far off and on the map) it's a mesh of the same shape with the same shader. The look of its KSC
    /// face is a map of the field's craters and cracks, drawn per pixel by both, so they match (made once, in the
    /// background, from the moment Kerbin's hit, and kept in PluginData).</para>
    /// <para>Its water, air, clouds and other places to land go: every site but the KSC, stock ones and other mods'.</para>
    /// <para><see cref="Apply"/> on the explosion and on every load of a save where it happened; <see cref="Restore"/>
    /// on reverting to before (or loading another save).</para>
    /// </summary>
    internal static class KerbinChunk
    {
        internal static ChunkField Field;           // (while Kerbin is a chunk)
        static CelestialBody body;
        static PQSMod_FFWChunk mod;
        static Material terrainMat, looseMat, ownSurface;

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
            Prepare(b);
            body = b;
            Field = prepared;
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
                Dress(terrainMat, Field, 0);
                // (rocks: vertex colours alone)
                looseMat = new Material(terrainMat); looseMat.SetFloat("_HasMap", 0);
                mod.material = terrainMat;
                // (new quads get it from the start; and Parallax reads it)
                ownSurface = pqs.surfaceMaterial; pqs.surfaceMaterial = terrainMat;
            }
            else Log.Warn("superlaser: no chunk terrain shader (the shader bundle): Kerbin's own terrain look, greyed");
            mod.ours = terrainMat != null;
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

        // ---- The map of its KSC face ----

        const string CacheVersion = "3";
        sealed class MapData { public int N; public byte[] Px; }
        static ChunkField prepared; static string preparedFor;
        static volatile MapData mapReady;
        static Texture2D map;

        /// <summary>Starts making what the fragment needs, in the background: as soon as Kerbin's hit, so it's ready when
        /// it breaks.</summary>
        internal static void Prepare(CelestialBody b)
        {
            string key = b.bodyName + KscDirection(b).ToString("R");
            if (prepared != null && preparedFor == key) return;
            ChunkField f = prepared = FieldFor(b); preparedFor = key;
            mapReady = null;
            if (map != null) { UnityEngine.Object.Destroy(map); map = null; }
            if (FfwShaders.ChunkTerrain == null) return;
            int n = SystemInfo.graphicsMemorySize >= 5000 && SystemInfo.maxTextureSize >= 4096 ? 4096 : 2048;
            string dir = Path.Combine(KSPUtil.ApplicationRootPath, "GameData/FarFutureWeaponry/PluginData");
            string path = Path.Combine(dir, $"KerbinChunk-{CacheVersion}-{Stable(f.Radius.ToString("R") + key):X8}-{n}.bin");
            new Thread(() =>
            {
                try
                {
                    byte[] px = null;
                    try { if (File.Exists(path)) px = File.ReadAllBytes(path); } catch (Exception) { }
                    if (px == null || px.Length != n * n * 4)
                    {
                        px = f.Bake(n, Math.Max(1, Math.Min(6, Environment.ProcessorCount - 2)));
                        try
                        {
                            Directory.CreateDirectory(dir);
                            foreach (string old in Directory.GetFiles(dir, "KerbinChunk-*.bin")) if (!Path.GetFileName(old).StartsWith($"KerbinChunk-{CacheVersion}-")) File.Delete(old);
                            File.WriteAllBytes(path, px);
                        }
                        catch (Exception e) { Log.Warn($"superlaser: keeping the fragment's map: {e.Message}"); }
                    }
                    if (prepared == f) mapReady = new MapData { N = n, Px = px };
                }
                catch (Exception e) { Log.Warn($"superlaser: making the fragment's map: {e}"); }
            }) { IsBackground = true, Priority = System.Threading.ThreadPriority.BelowNormal }.Start();
        }

        static uint Stable(string s) { unchecked { uint h = 2166136261; foreach (char c in s) h = (h ^ c) * 16777619; return h; } }

        // The shader's settings for this fragment (slope 1: its slopes from the map at any distance, for the scaled body).
        static void Dress(Material m, ChunkField f, float slope)
        {
            var u = new double[3]; var v = new double[3]; var c = new double[3];
            f.Axes(u, v, c);
            Vector4 V(double[] a) => new Vector4((float)a[0], (float)a[1], (float)a[2], 0);
            m.SetVector("_MapU", V(u)); m.SetVector("_MapV", V(v)); m.SetVector("_MapC", V(c));
            m.SetFloat("_MapScale", (float)(0.5 / ChunkField.MapReach)); m.SetFloat("_Slope", slope);
            m.SetFloat("_HasMap", map != null ? 1 : 0);
            if (map != null) m.SetTexture("_Map", map);
        }

        static void MapIn()
        {
            MapData d = mapReady;
            if (d == null || map != null) return;
            mapReady = null;
            map = new Texture2D(d.N, d.N, TextureFormat.RGBA32, true, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 8, name = "FFW fragment map" };
            var all = new byte[MipBytes(d.N)];
            Buffer.BlockCopy(d.Px, 0, all, 0, d.Px.Length);
            map.LoadRawTextureData(all);
            map.Apply(true, true);
            if (terrainMat != null) Dress(terrainMat, Field, 0);
            if (scaledMat != null) Dress(scaledMat, Field, 1);
            Log.Info($"superlaser: the fragment's map is in ({d.N} x {d.N})");
        }
        static int MipBytes(int n) { int s = 0; for (; ; n /= 2) { s += n * n * 4; if (n <= 1) return s; } }

        /// <summary>Just before each camera draws: where the planet's own frame is, for the shader.</summary>
        internal static void BeforeDraw()
        {
            if (!Active || body == null || terrainMat == null) return;
            if (body.pqsController != null) terrainMat.SetMatrix("_ToPlanet", body.pqsController.transform.worldToLocalMatrix);
            if (scaledMat != null && body.scaledBody != null)
                scaledMat.SetMatrix("_ToPlanet", Matrix4x4.TRS(Vector3.zero, Quaternion.Inverse(scaledTurn), Vector3.one * (float)(Field.Radius / scaledRadius)) * body.scaledBody.transform.worldToLocalMatrix);
            if (looseMat != null) looseMat.SetMatrix("_ToPlanet", terrainMat.GetMatrix("_ToPlanet"));
        }

        // ---- Scaled space ----

        const int FaceVerts = 129;
        static float scaledRadius = 1000; static Quaternion scaledTurn = Quaternion.identity;
        static volatile ScaledData ScaledReady;
        static Thread worker;

        sealed class ScaledData
        {
            public Vector3[] Verts, Normals; public Color32[] Cols; public int[] Tris;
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
            scaledRadius = meshR; scaledTurn = toScaled;
            try { Rocks(b, meshR, toScaled); } catch (Exception e) { Log.Warn($"superlaser: the rocks round Kerbin's fragment: {e}"); }
            ChunkField f = Field;
            ScaledReady = null;
            worker = new Thread(() =>
            {
                try { ScaledData d = Build(f, meshR, toScaled); if (Field == f) ScaledReady = d; }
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
            rockMat = looseMat != null ? looseMat : new Material(sh);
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
                cols[i] = looseMat != null ? new Color(g, 0, 0, molten) : new Color(g, g * 0.98f, g * 0.95f, 1);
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
            if (rockMat != null && rockMat != looseMat) UnityEngine.Object.Destroy(rockMat);
            rockMat = null;
        }

        /// <summary>Every frame while Kerbin's a chunk: puts the scaled body in place when it's made.</summary>
        internal static void Update()
        {
            if (!Active || body == null) return;
            OtherMods.Tick();
            MapIn();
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
                scaledMesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                scaledMesh.vertices = d.Verts; scaledMesh.normals = d.Normals; scaledMesh.colors32 = d.Cols; scaledMesh.triangles = d.Tris;
                scaledMesh.RecalculateBounds();
                if (FfwShaders.ChunkTerrain != null) { scaledMat = new Material(FfwShaders.ChunkTerrain); Dress(scaledMat, Field, 1); }
                else scaledMat = new Material(Shader.Find("KSP/Diffuse") ?? Shader.Find("Diffuse")) { color = new Color(0.3f, 0.3f, 0.29f) };
                BeforeDraw();
            }
            if (mf.sharedMesh != scaledMesh) mf.sharedMesh = scaledMesh;
            // (all of them: Scatterer adds one of its own)
            mr.sharedMaterials = new[] { scaledMat };
            if (!saidSwapped) { saidSwapped = true; Log.Info("superlaser: Kerbin's scaled body is now the fragment"); }
        }

        // (in the background) the scaled mesh: a cube puffed into a sphere, every vertex from the field
        static ScaledData Build(ChunkField f, float meshR, Quaternion toScaled)
        {
            var d = new ScaledData();
            int vn = FaceVerts * FaceVerts * 6;
            d.Verts = new Vector3[vn]; d.Normals = new Vector3[vn]; d.Cols = new Color32[vn];
            d.Tris = new int[(FaceVerts - 1) * (FaceVerts - 1) * 6 * 6];
            var how = new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Math.Min(6, Environment.ProcessorCount - 2)) };
            System.Threading.Tasks.Parallel.For(0, 6 * FaceVerts, how, row =>
            {
                int face = row / FaceVerts, j = row % FaceVerts;
                for (int i = 0; i < FaceVerts; i++)
                {
                    int k = row * FaceVerts + i;
                    double a = -1 + 2.0 * i / (FaceVerts - 1), c = -1 + 2.0 * j / (FaceVerts - 1);
                    Dir(face, a, c, out double x, out double y, out double z);
                    ChunkField.Sample s = f.At(x, y, z, f.Radius);
                    double h = s.Height / f.Radius;
                    d.Verts[k] = toScaled * (new Vector3((float)(x * h), (float)(y * h), (float)(z * h)) * meshR);
                    d.Normals[k] = toScaled * Normal(f, x, y, z);
                    d.Cols[k] = Paint(s);
                }
            });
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
            return d;
        }

        /// <summary>A vertex's colour for the shader: brightness, on the KSC face, its edge's crumbling, molten.</summary>
        internal static Color32 Paint(ChunkField.Sample s)
        {
            byte B(double v) => (byte)Math.Max(0, Math.Min(255, v * 255 + 0.5));
            return new Color32(B(s.Grey), (byte)(s.OnCap ? 255 : 0), B(s.Crumble), B(s.Glow));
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
                if (looseMat != null) UnityEngine.Object.Destroy(looseMat);
                terrainMat = looseMat = null;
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
                if (scaledMat != null) UnityEngine.Object.Destroy(scaledMat);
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
        internal bool ours;       // (our shader draws it)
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
            data.vertColor = ours ? (Color)KerbinChunk.Paint(s) : new Color(g, g * 0.98f, g * 0.95f, 1f);
        }

        public override double GetVertexMinHeight() => field != null ? -(field.Radius - field.CoreRadius * 0.5) : 0;

        // How far KSP looks for the horizon comes from the lowest ground there is: here nearly the planet's middle, so the
        // whole fragment counted as in view from anywhere, and all of its terrain was drawn all the time. Low over the KSC's
        // face, its own ground is all that's in view.
        double deepMin, deepChord; bool narrowed;
        public override void OnPreUpdate()
        {
            if (field == null || sphere == null || sphere.target == null) return;
            if (!narrowed) { deepMin = sphere.radiusMin; deepChord = sphere.halfChord; }
            Vector3d at = sphere.transform.InverseTransformPoint(sphere.target.position);
            double r = at.magnitude;
            bool over = r > field.Radius - 3000 && r < field.Radius + 80000 && field.Angle(at.x / r, at.y / r, at.z / r) < field.Cap * 0.9;
            if (over)
            {
                double min = field.Radius - 6000, max = Math.Max(sphere.radiusMax, field.Radius + 1000);
                sphere.radiusMin = min; sphere.halfChord = Math.Sqrt(max * max - min * min); narrowed = true;
            }
            else if (narrowed) { sphere.radiusMin = deepMin; sphere.halfChord = deepChord; narrowed = false; }
        }

        public override void OnQuadCreate(PQ quad) { Paint(quad); }
        public override void OnQuadBuilt(PQ quad) { Paint(quad); }

        void Paint(PQ quad)
        {
            if (material != null && quad != null && quad.meshRenderer != null && quad.meshRenderer.sharedMaterial != material)
                quad.meshRenderer.sharedMaterial = material;
        }
    }
}
