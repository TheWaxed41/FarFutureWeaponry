using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace FarFutureWeaponry
{
    /// <summary>
    /// Power links made by touching ends: a free stack node of a power conduit, a capacitor bank (its ports, ends) or a
    /// beam generator (its sockets) that sits against another power part's free stack node (within
    /// <see cref="Reach"/> m, facing it) is linked to it as if attached. So more than one conduit can run between the same
    /// two parts, which KSP's tree of attachments can't do.
    /// </summary>
    internal static class PowerLinks
    {
        public const float Reach = 0.25f;           // m between the two nodes
        const float Facing = -0.94f;                // they must face each other within about 20 degrees

        /// <summary>A part on this network: "power" (conduits, capacitor banks, generators) or "thermal" (thermal
        /// conduits, power modulators, ionization chambers).</summary>
        public static bool IsLinkPart(Part p, string net)
        {
            if (p == null) return false;
            ModuleFFWConduit c = p.FindModuleImplementing<ModuleFFWConduit>();
            if (c != null) return c.network == net;
            if (net == "thermal") return p.FindModuleImplementing<ModuleFFWModulator>() != null || p.FindModuleImplementing<ModuleFFWIonizer>() != null
                                         || p.FindModuleImplementing<ModuleFFWReflector>() != null;
            return p.FindModuleImplementing<ModuleFFWCapacitor>() != null || p.FindModuleImplementing<ModuleFFWBeamGenerator>() is ModuleFFWBeamGenerator g && !(g is ModuleFFWAccumulator);
        }


        public static List<Part> ShipParts(Part p)
        {
            if (HighLogic.LoadedSceneIsEditor) return EditorLogic.fetch != null && EditorLogic.fetch.ship != null ? EditorLogic.fetch.ship.parts : null;
            return p != null && p.vessel != null ? p.vessel.parts : null;
        }

        sealed class Cache { public object Ship; public int Frame = -1; public readonly List<Part> Parts = new List<Part>(); }
        static readonly Dictionary<string, Cache> caches = new Dictionary<string, Cache>();

        /// <summary>The ship's parts on a network (worked out once a frame).</summary>
        static List<Part> LinkParts(Part p, string net)
        {
            List<Part> parts = ShipParts(p);
            if (parts == null) return null;
            if (!caches.TryGetValue(net, out Cache c)) caches[net] = c = new Cache();
            if (!ReferenceEquals(parts, c.Ship) || c.Frame != Time.frameCount)
            {
                c.Parts.Clear();
                foreach (Part q in parts) if (IsLinkPart(q, net)) c.Parts.Add(q);
                c.Ship = parts; c.Frame = Time.frameCount;
            }
            return c.Parts;
        }

        /// <summary>The part on the network whose free stack node touches this free node of p, or null.</summary>
        public static Part Touching(Part p, AttachNode n, string net = "power")
        {
            if (p == null || n == null || n.attachedPart != null || n.nodeType != AttachNode.NodeType.Stack) return null;
            List<Part> parts = LinkParts(p, net);
            if (parts == null) return null;
            Vector3 at = p.transform.TransformPoint(n.position), dir = p.transform.TransformDirection(n.orientation).normalized;
            foreach (Part q in parts)
            {
                if (q == null || q == p) continue;
                if ((q.transform.position - at).sqrMagnitude > 100) continue;       // (nowhere near: its nodes are within a few m of it)
                foreach (AttachNode m in q.attachNodes)
                {
                    if (m.nodeType != AttachNode.NodeType.Stack || m.attachedPart != null) continue;
                    if ((q.transform.TransformPoint(m.position) - at).sqrMagnitude > Reach * Reach) continue;
                    if (Vector3.Dot(q.transform.TransformDirection(m.orientation).normalized, dir) > Facing) continue;
                    return q;
                }
            }
            return null;
        }

        /// <summary>The parts p is linked to: attached (parent and children) or touching.</summary>
        public static IEnumerable<Part> Neighbours(Part p, string net = "power")
        {
            if (p.parent != null) yield return p.parent;
            foreach (Part c in p.children) yield return c;
            foreach (AttachNode n in p.attachNodes)
            {
                Part t = Touching(p, n, net);
                if (t != null) yield return t;
            }
        }

        /// <summary>The parts with module T that p reaches through attached or touching conduits of this network.</summary>
        public static List<T> Reached<T>(Part p, string net) where T : PartModule
        {
            var found = new List<T>();
            var seen = new HashSet<Part> { p };
            var queue = new Queue<Part>();
            queue.Enqueue(p);
            while (queue.Count > 0)
            {
                Part q = queue.Dequeue();
                foreach (Part n in Neighbours(q, net))
                {
                    if (n == null || !seen.Add(n)) continue;
                    T t = n.FindModuleImplementing<T>();
                    if (t != null) found.Add(t);
                    ModuleFFWConduit c = n.FindModuleImplementing<ModuleFFWConduit>();
                    if (c != null && c.network == net) queue.Enqueue(n);
                }
            }
            return found;
        }
    }

    /// <summary>
    /// The colour the superlaser's glowing strips take: the colour of the amplification crystal in it. A generator
    /// claims the parts its beam runs through and the conduits and banks that feed it, for its own crystal's colour;
    /// any other superlaser part takes the colour of the first crystal sitting in a chamber on the ship. With no crystal
    /// in a chamber, they're a pale grey.
    /// </summary>
    internal static class SuperlaserTint
    {
        public static readonly Color Idle = new Color(0.74f, 0.76f, 0.8f, 1);
        static readonly Dictionary<Part, KeyValuePair<Color, float>> claims = new Dictionary<Part, KeyValuePair<Color, float>>();

        public static void Claim(Part p, Color c) { if (p != null) claims[p] = new KeyValuePair<Color, float>(c, Time.time + 1.5f); }

        public static Color Of(Part p)
        {
            if (p == null) return Idle;
            if (claims.TryGetValue(p, out var k))
            {
                if (k.Value >= Time.time) return k.Key;
                claims.Remove(p);
            }
            return ShipColour(p);
        }

        static Color ShipColour(Part p)
        {
            // (kept a second for the ship: hundreds of glowing parts ask)
            ShipIndex ix = ShipIndex.Of(PowerLinks.ShipParts(p));
            if (ix == null) return Idle;
            if (Time.time < ix.TintUntil) return ix.Tint;
            Color c = Idle;
            foreach (ModuleFFWCrystalChamber ch in ix.Chambers)
            {
                ModuleFFWCrystal x = ch != null ? ch.Holds : null;
                if (x != null) { c = x.Colour; break; }
            }
            ix.Tint = c; ix.TintUntil = Time.time + 1;
            return c;
        }

    }

    /// <summary>A module that sets how hot a part looks (0..1), for ModuleFFWHeatGlow, instead of its temperature.</summary>
    public interface IFFWHeatLevel { float HeatLevel { get; } }

    /// <summary>
    /// A part glowing with heat from the inside out (the beam shaft): its hull drawn over again, additive, each vertex
    /// coloured by how hot it is there. As the part's temperature climbs past <see cref="startShare"/> of its maximum,
    /// the bore (nearest the beam's axis, <see cref="ModuleFFWBeamPart"/>'s bore) heats first, dull red, and the heat
    /// works outwards through the structure, hottest along the middle and patchy, turning orange, yellow and nearly
    /// white at the bore as it nears melting.
    /// </summary>
    public class ModuleFFWHeatGlow : PartModule
    {
        [KSPField] public float startShare = 0.3f;        // of maxTemp: no glow below this
        [KSPField] public float inward = 1.3f;            // how much cooler the outside stays than the bore
        [KSPField] public float brightness = 1.4f;
        [KSPField] public float lift = 0.02f;             // m off the hull
        [KSPField] public Vector3 centre = Vector3.zero;  // with no beam bore: the axis it glows out from (part-local, along +Y) ...
        [KSPField] public float halfLength = 1;           // ... and how far along it the middle's heat reaches
        IFFWHeatLevel source; bool looked;

        /// <summary>
        /// The mesh's normals averaged over vertices at the same place, so pushing each vertex out along its own keeps
        /// hard edges closed (split normals would open cracks along them).
        /// </summary>
        static Vector3[] Smoothed(Mesh m)
        {
            Vector3[] v = m.vertices, n = m.normals;
            if (n == null || n.Length != v.Length)
            {
                var tmp = Instantiate(m); tmp.RecalculateNormals(); n = tmp.normals; Destroy(tmp);
            }
            var sum = new Dictionary<Vector3Int, Vector3>();
            Vector3Int Key(Vector3 p) => new Vector3Int(Mathf.RoundToInt(p.x * 1000), Mathf.RoundToInt(p.y * 1000), Mathf.RoundToInt(p.z * 1000));
            for (int i = 0; i < v.Length; i++) { var k = Key(v[i]); sum.TryGetValue(k, out Vector3 a); sum[k] = a + n[i]; }
            var o = new Vector3[v.Length];
            for (int i = 0; i < v.Length; i++) { Vector3 a = sum[Key(v[i])]; o[i] = a.sqrMagnitude > 1e-8f ? a.normalized : n[i]; }
            return o;
        }

        readonly List<Mesh> meshes = new List<Mesh>();
        readonly List<float[]> depth = new List<float[]>();
        readonly List<Color[]> colours = new List<Color[]>();
        readonly List<MeshRenderer> renderers = new List<MeshRenderer>();
        Material mat;
        float shown = -1, next;

        public override void OnStart(StartState state)
        {
            if (!HighLogic.LoadedSceneIsFlight) return;
            ModuleFFWBeamPart bp = part.FindModuleImplementing<ModuleFFWBeamPart>();
            Vector3 c = bp != null ? bp.boreCentre : centre, axis = bp != null ? bp.boreAxis.normalized : Vector3.up;
            float half = bp != null ? bp.boreLength * 0.5f : halfLength;
            mat = Visuals.Additive(Visuals.White, new Color(0.5f, 0.5f, 0.5f, 1));
            var all = new List<KeyValuePair<MeshFilter, Vector3[]>>();
            float rMin = float.MaxValue, rMax = 0;
            foreach (MeshFilter mf in part.FindModelComponents<MeshFilter>())
            {
                MeshRenderer src = mf != null ? mf.GetComponent<MeshRenderer>() : null;
                if (src == null || mf.sharedMesh == null || !mf.sharedMesh.isReadable || mf.name.StartsWith("FFW ") || mf.name.StartsWith("collider")) continue;
                Vector3[] v = mf.sharedMesh.vertices;
                var local = new Vector3[v.Length];
                for (int i = 0; i < v.Length; i++)
                {
                    local[i] = part.transform.InverseTransformPoint(mf.transform.TransformPoint(v[i])) - c;
                    float r = (local[i] - axis * Vector3.Dot(local[i], axis)).magnitude;
                    rMin = Mathf.Min(rMin, r); rMax = Mathf.Max(rMax, r);
                }
                all.Add(new KeyValuePair<MeshFilter, Vector3[]>(mf, local));
            }
            foreach (var kv in all)
            {
                MeshFilter mf = kv.Key; Mesh src = mf.sharedMesh; Vector3[] local = kv.Value;
                Vector3[] v = src.vertices, n = Smoothed(src);
                var d = new float[v.Length];
                for (int i = 0; i < v.Length; i++)
                {
                    float r = (local[i] - axis * Vector3.Dot(local[i], axis)).magnitude;
                    float radial = rMax > rMin ? (r - rMin) / (rMax - rMin) : 0;
                    float along = Mathf.Clamp01(Mathf.Abs(Vector3.Dot(local[i], axis)) / Mathf.Max(half, 0.1f));
                    // (patchy: a smooth noise over the part, so it doesn't heat in perfect rings)
                    Vector3 q = local[i] * 1.7f;
                    float patch = Mathf.PerlinNoise(q.x + q.z * 0.6f + 11, q.y + 3) * 0.6f + Mathf.PerlinNoise(q.y * 2.3f + 5, q.z * 2.3f - q.x) * 0.4f;
                    d[i] = radial * inward + along * along * 0.35f + (patch - 0.5f) * 0.45f;
                    v[i] += n[i] * lift;      // (off its surface, so it never fights the hull for depth)
                }
                var m = new Mesh { name = "FFW heat glow" };
                m.vertices = v;
                m.normals = n;
                var tris = new List<int>();
                for (int s = 0; s < src.subMeshCount; s++) tris.AddRange(src.GetTriangles(s));
                m.SetTriangles(tris, 0);
                var cols = new Color[v.Length];
                m.colors = cols;
                m.RecalculateBounds();
                var go = new GameObject("FFW heat glow");
                go.transform.SetParent(mf.transform, false);
                go.layer = mf.gameObject.layer;
                go.AddComponent<MeshFilter>().sharedMesh = m;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;
                mr.enabled = false;
                meshes.Add(m); depth.Add(d); colours.Add(cols); renderers.Add(mr);
            }
        }

        void Update()
        {
            if (meshes.Count == 0 || Time.time < next) return;
            next = Time.time + 0.1f;
            if (source == null && !looked) { looked = true; foreach (PartModule m in part.Modules) if (m is IFFWHeatLevel h) { source = h; break; } }
            float level = source != null ? Mathf.Clamp01(source.HeatLevel)
                : Mathf.Clamp01(((float)(part.temperature / Math.Max(part.maxTemp, 1)) - startShare) / Mathf.Max(1 - startShare, 0.01f));
            if (Mathf.Abs(level - shown) < 0.004f) return;
            shown = level;
            bool on = level > 0;
            float flicker = 1 + 0.04f * Mathf.Sin(Time.time * 13);
            for (int k = 0; k < meshes.Count; k++)
            {
                renderers[k].enabled = on;
                if (!on) continue;
                float[] d = depth[k]; Color[] cols = colours[k];
                for (int i = 0; i < d.Length; i++) cols[i] = Blackbody(level * 2.1f - d[i]) * (brightness * flicker);
                meshes[k].colors = cols;
            }
        }

        /// <summary>Glowing metal by heat (0: not glowing; 1: nearly white).</summary>
        public static Color Blackbody(float h)
        {
            if (h <= 0) return Color.clear;
            h = Mathf.Min(h, 1.2f);
            Color c;
            if (h < 0.3f) c = Color.Lerp(new Color(0, 0, 0), new Color(0.45f, 0.03f, 0), h / 0.3f);
            else if (h < 0.6f) c = Color.Lerp(new Color(0.45f, 0.03f, 0), new Color(1, 0.3f, 0.03f), (h - 0.3f) / 0.3f);
            else if (h < 0.9f) c = Color.Lerp(new Color(1, 0.3f, 0.03f), new Color(1, 0.72f, 0.28f), (h - 0.6f) / 0.3f);
            else c = Color.Lerp(new Color(1, 0.72f, 0.28f), new Color(1, 0.95f, 0.82f), (h - 0.9f) / 0.3f);
            c.a = 1;
            return c;
        }

        void OnDestroy()
        {
            foreach (Mesh m in meshes) if (m != null) Destroy(m);
            if (mat != null) Destroy(mat);
        }
    }
}

namespace FarFutureWeaponry
{
    /// <summary>
    /// A part's SystemHeat module (ModuleSystemHeat, by reflection: SystemHeat is optional): heat put into its loop, and
    /// the loop's temperature.
    /// </summary>
    internal sealed class SystemHeatLink
    {
        static System.Reflection.MethodInfo addFlux;
        static System.Reflection.FieldInfo loopTemperature, moduleIdField;
        readonly PartModule module;
        readonly string id;

        SystemHeatLink(PartModule m, string fluxId) { module = m; id = fluxId; }

        public static SystemHeatLink Find(Part p, string moduleID)
        {
            foreach (PartModule m in p.Modules)
            {
                Type t = m.GetType();
                if (t.Name != "ModuleSystemHeat") continue;
                if (addFlux == null)
                {
                    addFlux = t.GetMethod("AddFlux", new[] { typeof(string), typeof(float), typeof(float), typeof(bool) });
                    loopTemperature = t.GetField("currentLoopTemperature");
                    moduleIdField = t.GetField("moduleID");
                    if (addFlux == null || loopTemperature == null) { Log.Warn("SystemHeat's ModuleSystemHeat has no AddFlux/currentLoopTemperature: the superlaser uses its own heat."); addFlux = null; return null; }
                }
                if (moduleIdField != null && !string.IsNullOrEmpty(moduleID) && moduleIdField.GetValue(m) as string != moduleID) continue;
                return new SystemHeatLink(m, "ffwSuperlaser" + p.flightID);
            }
            return null;
        }

        public float Temperature => module != null ? (float)loopTemperature.GetValue(module) : 0;

        public void AddFlux(float outletK, float kw, bool nominal)
        {
            if (module == null) return;
            try { addFlux.Invoke(module, new object[] { id, outletK, kw, nominal }); }
            catch (Exception e) { Log.Warn("SystemHeat AddFlux failed: " + (e.InnerException ?? e).Message); }
        }
    }

    /// <summary>
    /// The burn the superlaser leaves on the ground: a ribbon following the beam's hit point, conforming to the ground
    /// (where the beam jumps further than a step between frames, the gap is filled with points dropped onto the terrain,
    /// so it never breaks into pieces). Each point glows white-hot (tinted by the beam) when the beam is on it and cools
    /// through orange and dull red over several seconds; under the glow the ground stays scorched dark for a few
    /// minutes. Kept on the body (the ribbon moves and turns with it).
    /// </summary>
    internal sealed class Scorches : MonoBehaviour
    {
        const float GlowSeconds = 7, DarkSeconds = 180, FadeSeconds = 40;
        const int MaxPoints = 1200;          // per ribbon (a longer burn carries on in a new one)
        const float Jump = 80;               // m: a hit further than this from the last starts a new ribbon
        const int TerrainMask = 1 << 15;

        sealed class Pt { public Vector3 P, N; public float Born, Heated, W, Along; public Color Tint; }

        sealed class Ribbon
        {
            public object Key;
            public GameObject Go;
            public Mesh Dark, Hot;
            public readonly List<Pt> Pts = new List<Pt>();
            public float Last;               // when it was last added to
            public float Next;               // when it's next recoloured, once cold
            public bool Dirty;
            public Color[] DarkCols = new Color[0], HotCols = new Color[0];
        }

        static Scorches instance;
        static Material darkMat, hotMat;
        static Texture2D tex;
        readonly List<Ribbon> ribbons = new List<Ribbon>();

        /// <summary>The beam (key: whose beam) is burning the ground here; width in m.</summary>
        public static void Burn(object key, Vector3 at, Vector3 normal, float width, Color tint, CelestialBody body)
        {
            if (instance == null)
            {
                instance = new GameObject("FFW superlaser scorches").AddComponent<Scorches>();
                if (!hooked) { hooked = true; GameEvents.onGameSceneLoadRequested.Add(s => OnScene(s)); }   // (once: it's static; KSP takes no static method itself)
            }
            instance.Add(key, at, normal, width, tint, body);
        }

        static void OnScene(GameScenes s) { if (instance != null) instance.Clear(); }
        static bool hooked;

        static Texture2D Tex()
        {
            if (tex != null) return tex;
            // across the ribbon (u): solid in the middle, a ragged, soft edge; along it (v, repeating): patchy
            const int U = 64, V = 128;
            tex = new Texture2D(U, V, TextureFormat.RGBA32, true) { name = "FFW scorch", wrapModeU = TextureWrapMode.Clamp, wrapModeV = TextureWrapMode.Repeat };
            var px = new Color[U * V];
            for (int y = 0; y < V; y++)
                for (int x = 0; x < U; x++)
                {
                    float u = Mathf.Abs((x + 0.5f) / U * 2 - 1);
                    float edge = 0.72f + 0.2f * Mathf.PerlinNoise(y * 0.11f, 3.7f) - 0.1f * Mathf.PerlinNoise(y * 0.37f + 9, x * 0.2f);
                    float a = Mathf.Clamp01((edge - u) / 0.3f);
                    a *= 0.7f + 0.3f * Mathf.PerlinNoise(x * 0.13f + 5, y * 0.13f);
                    px[y * U + x] = new Color(1, 1, 1, a);
                }
            tex.SetPixels(px); tex.Apply(true);
            return tex;
        }

        void Add(object key, Vector3 at, Vector3 normal, float width, Color tint, CelestialBody body)
        {
            float now = Time.time;
            Ribbon r = null;
            for (int i = ribbons.Count - 1; i >= 0; i--)
                if (ribbons[i].Key == key && ribbons[i].Go != null) { r = ribbons[i]; break; }
            Vector3 lastW = r != null && r.Pts.Count > 0 ? r.Go.transform.TransformPoint(r.Pts[r.Pts.Count - 1].P) : at;
            if (r == null || now - r.Last > 0.4f || (lastW - at).magnitude > Jump || r.Pts.Count >= MaxPoints) r = NewRibbon(key, body, at);
            r.Last = now;
            Transform t = r.Go.transform;
            float step = Mathf.Max(0.3f, width * 0.3f);
            if (r.Pts.Count > 0)
            {
                Pt last = r.Pts[r.Pts.Count - 1];
                float d = (lastW - at).magnitude;
                if (d < step)
                {
                    // the beam hasn't moved on: keep the end of the burn hot
                    for (int i = r.Pts.Count - 1; i >= 0 && i >= r.Pts.Count - 4; i--) { r.Pts[i].Heated = now; r.Pts[i].Tint = tint; }
                    return;
                }
                // fill the gap, each point dropped onto the ground between the last and this one
                int n = Mathf.Min(Mathf.CeilToInt(d / step), 200);
                Vector3 lastN = t.TransformDirection(last.N);
                for (int k = 1; k <= n; k++)
                {
                    float f = k / (float)n;
                    Vector3 p = Vector3.Lerp(lastW, at, f), nn = Vector3.Slerp(lastN, normal, f).normalized;
                    if (k < n && Physics.Raycast(p + nn * 20, -nn, out RaycastHit h, 40, TerrainMask, QueryTriggerInteraction.Ignore)) { p = h.point; nn = h.normal; }
                    AddPoint(r, p, k < n ? nn : normal, width, tint, now);
                }
            }
            else AddPoint(r, at, normal, width, tint, now);
            r.Dirty = true;
        }

        static void AddPoint(Ribbon r, Vector3 world, Vector3 normal, float width, Color tint, float now)
        {
            Transform t = r.Go.transform;
            float along = 0;
            if (r.Pts.Count > 0) { Pt l = r.Pts[r.Pts.Count - 1]; along = l.Along + (t.InverseTransformPoint(world) - l.P).magnitude; }
            r.Pts.Add(new Pt { P = t.InverseTransformPoint(world), N = t.InverseTransformDirection(normal).normalized, Born = now, Heated = now,
                               W = width * Random.Range(0.9f, 1.1f), Along = along, Tint = tint });
        }

        Ribbon NewRibbon(object key, CelestialBody body, Vector3 at)
        {
            if (darkMat == null)
            {
                darkMat = Visuals.AlphaBlended(Tex(), new Color(0.5f, 0.5f, 0.5f, 0.5f));
                hotMat = Visuals.Additive(Tex(), new Color(0.5f, 0.5f, 0.5f, 0.5f));
            }
            var r = new Ribbon { Key = key, Go = new GameObject("FFW scorch") };
            if (body != null) r.Go.transform.SetParent(body.transform, true);
            r.Go.transform.position = at;
            r.Go.transform.rotation = body != null ? body.transform.rotation : Quaternion.identity;
            r.Dark = Child(r.Go, "dark", darkMat); r.Hot = Child(r.Go, "hot", hotMat);
            ribbons.Add(r);
            return r;
        }

        static Mesh Child(GameObject parent, string name, Material m)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent.transform, false);
            var mesh = new Mesh { name = "FFW scorch " + name };
            mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = m;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;
            return mesh;
        }

        // The ribbon's shape: two vertices across each point (the hot one a little higher, so they never fight).
        static void Build(Ribbon r)
        {
            int n = r.Pts.Count;
            var dv = new Vector3[n * 2]; var hv = new Vector3[n * 2]; var uv = new Vector2[n * 2];
            for (int i = 0; i < n; i++)
            {
                Pt p = r.Pts[i];
                Vector3 a = r.Pts[Mathf.Max(0, i - 1)].P, b = r.Pts[Mathf.Min(n - 1, i + 1)].P;
                Vector3 along = b - a; along -= p.N * Vector3.Dot(along, p.N);
                Vector3 side = Vector3.Cross(p.N, along.sqrMagnitude > 1e-6f ? along.normalized : Vector3.Cross(p.N, Vector3.right).normalized).normalized * (p.W * 0.5f);
                float lift = 0.05f + p.W * 0.006f;
                dv[2 * i] = p.P - side + p.N * lift; dv[2 * i + 1] = p.P + side + p.N * lift;
                hv[2 * i] = dv[2 * i] + p.N * 0.03f; hv[2 * i + 1] = dv[2 * i + 1] + p.N * 0.03f;
                float v = p.Along / Mathf.Max(p.W * 2, 0.5f);
                uv[2 * i] = new Vector2(0, v); uv[2 * i + 1] = new Vector2(1, v);
            }
            var tris = new int[Mathf.Max(0, n - 1) * 6];
            for (int i = 0; i < n - 1; i++)
            {
                int o = i * 6, a = 2 * i;
                tris[o] = a; tris[o + 1] = a + 2; tris[o + 2] = a + 1; tris[o + 3] = a + 1; tris[o + 4] = a + 2; tris[o + 5] = a + 3;
            }
            foreach (var (mesh, verts) in new[] { (r.Dark, dv), (r.Hot, hv) })
            {
                mesh.Clear();
                mesh.vertices = verts; mesh.uv = uv; mesh.triangles = tris;
                mesh.RecalculateBounds();
            }
            if (r.DarkCols.Length != n * 2) { r.DarkCols = new Color[n * 2]; r.HotCols = new Color[n * 2]; }
        }

        void Update()
        {
            float now = Time.time;
            for (int k = ribbons.Count - 1; k >= 0; k--)
            {
                Ribbon r = ribbons[k];
                if (r.Go == null || r.Pts.Count == 0) { if (r.Go != null) Destroy(r.Go); ribbons.RemoveAt(k); continue; }
                if (now - r.Last > DarkSeconds + FadeSeconds) { Destroy(r.Go); ribbons.RemoveAt(k); continue; }
                if (r.Dirty) { Build(r); r.Dirty = false; }
                // (cold, it only fades, over minutes: twice a second does)
                if (now - r.Last > GlowSeconds && now < r.Next) continue;
                r.Next = now + 0.5f;
                int n = r.Pts.Count;
                float total = r.Pts[n - 1].Along;
                for (int i = 0; i < n; i++)
                {
                    Pt p = r.Pts[i];
                    float age = now - p.Born;
                    // (its two ends taper off over about a width)
                    float ends = Mathf.Clamp01(p.Along / Mathf.Max(p.W * 0.6f, 0.3f)) * Mathf.Clamp01((total - p.Along) / Mathf.Max(p.W * 0.6f, 0.3f) + 0.35f);
                    float dark = Mathf.Clamp01(age / 1.2f) * (1 - Mathf.Clamp01((age - DarkSeconds) / FadeSeconds)) * ends;
                    Color dc = new Color(0.03f, 0.022f, 0.015f, 0.85f * dark);
                    float h = 1 - Mathf.Clamp01((now - p.Heated) / GlowSeconds);
                    Color hc = Color.clear;
                    if (h > 0)
                    {
                        // white-hot (with the beam's tint) -> orange -> dull red -> gone
                        hc = ModuleFFWHeatGlow.Blackbody(h * 1.1f);
                        if (h > 0.85f) hc = Color.Lerp(hc, Color.Lerp(Color.white, p.Tint, 0.5f), (h - 0.85f) / 0.15f);
                        hc *= 1.2f * h * ends; hc.a = 1;
                    }
                    r.DarkCols[2 * i] = r.DarkCols[2 * i + 1] = dc;
                    r.HotCols[2 * i] = r.HotCols[2 * i + 1] = hc;
                }
                r.Dark.colors = r.DarkCols;
                r.Hot.colors = r.HotCols;
            }
        }

        void Clear()
        {
            foreach (Ribbon r in ribbons) if (r.Go != null) Destroy(r.Go);
            ribbons.Clear();
        }

        void OnDestroy() => Clear();
    }
}
